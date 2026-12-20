/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SiaAIStatus.Services;

/// Снимок статуса для окна и API.
public sealed record StatusSnapshot(
    string Mode,
    string State,
    string Detail,
    DateTime StateAt,
    DateTime LastFrom,
    DateTime LastSend,
    string SendNote,
    string FromMachine,
    int IntervalSec,
    string Resolved,
    DateTime ResolveAt,
    string MyExternal,
    DateTime LastPull,
    string PullFrom,
    string Agent,
    DateTime LastTest,
    string TestFrom,
    string TestText,
    int NotifyHoldSec,
    string SettledState,
    bool HoldPending,
    int HoldRemainSec,
    string Provider,
    string Model,
    string ProgramId,
    string ProgramLabel);

/// Одна служба на две роли.
/// Источник: следит за DeepSeek и отправляет «Работает» / «Не работает» на приёмник.
/// Приёмник: принимает статус, показывает его и подаёт звук.
public sealed class StatusService
{
    public static StatusService Current { get; } = new();

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly object _sync = new();
    private Timer? _timer;
    private AppConfig _cfg = new();

    private string _state = "off";       // running | off | offline
    private string _detail = "ещё не проверяли";
    private DateTime _stateAt = DateTime.Now;
    private DateTime _lastFrom = DateTime.MinValue;
    private DateTime _lastSend = DateTime.MinValue;
    private string _sendNote = "";
    private string _fromMachine = "";

    /// Найденный в доверенной сети приёмник (когда точный адрес не задан).
    private string _resolved = "";
    private DateTime _resolvedAt = DateTime.MinValue;
    private string _myExternal = "";
    private string _myPublic = "";
    private DateTime _publicAt = DateTime.MinValue;
    private string _sourceExternal = "";
    private const string AgentCode = "deepseek";
    private string _agent = AgentCode;
    private string _settledState = "";
    private string _pendingState = "";
    private DateTime _pendingSince = DateTime.MinValue;
    private bool _holdPending;
    private string _pullPeer = "";
    private DateTime _lastPull = DateTime.MinValue;
    private string _pullFrom = "";
    private DateTime _lastTest = DateTime.MinValue;
    private string _testFrom = "";
    private string _lastTestText = "";
    private string _provider = "";
    private string _model = "";
    private string _programId = "";
    private string _programLabel = "";
    private int _busy;

    /// Текст проверочного сообщения по умолчанию — из языкового пакета lang/*.json.
    public static string DefaultTestMessage => Localization.T("test.default");

    /// Что-то изменилось — окно перерисовывает статус.
    public event Action? Changed;

    public AppConfig Config
    {
        get { lock (_sync) return _cfg; }
    }

    /// Запустить (или перезапустить) слежение по новым настройкам.
    public void Start(AppConfig cfg)
    {
        lock (_sync)
        {
            _cfg = cfg;
            _agent = AgentCode;
            _detail = cfg.Mode == "receiver"
                ? "ждём весть с источника"
                : "проверяем DeepSeek";
            _state = cfg.Mode == "receiver" ? "offline" : "off";
            _stateAt = DateTime.Now;
            _settledState = "";
            _pendingState = "";
            _pendingSince = DateTime.MinValue;
            _holdPending = false;
            _provider = "";
            _model = "";
            _programId = "";
            _programLabel = "";
        }

        _timer?.Dispose();
        var period = TimeSpan.FromSeconds(Math.Clamp(cfg.IntervalSec, 1, 600));
        _timer = new Timer(_ => SafeTick(), null, TimeSpan.Zero, period);
        Program.Log("служба: " + cfg.Mode + ", следим за DeepSeek, интервал " + cfg.IntervalSec + " с");
        Changed?.Invoke();
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    public StatusSnapshot Snapshot()
    {
        lock (_sync)
        {
            var hold = Math.Clamp(_cfg.NotifyHoldSec, 0, 10);
            var remain = _holdPending && hold > 0
                ? Math.Max(0, (int)Math.Ceiling(hold - (DateTime.Now - _pendingSince).TotalSeconds))
                : 0;
            return new StatusSnapshot(
                _cfg.Mode, _state, _detail, _stateAt, _lastFrom, _lastSend, _sendNote, _fromMachine, _cfg.IntervalSec, _resolved, _resolvedAt, _myExternal, _lastPull, _pullFrom, _agent, _lastTest, _testFrom, _lastTestText,
                hold, _settledState, _holdPending, remain, _provider, _model, _programId, _programLabel);
        }
    }

    /// Приёмник: пришла весть от источника (POST /api/status).
    public void Accept(string json)
    {
        string state = "off", note = "", machine = "", external = "", message = "";
        string provider = "", model = "";
        string programId = "", programLabel = "";
        var test = false;
        var minor = false;
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            var root = doc.RootElement;
            if (root.TryGetProperty("state", out var s)) state = s.GetString() ?? "off";
            if (root.TryGetProperty("note", out var n)) note = n.GetString() ?? "";
            if (note.Length == 0 && root.TryGetProperty("detail", out var d)) note = d.GetString() ?? "";
            if (root.TryGetProperty("machine", out var m)) machine = m.GetString() ?? "";
            if (root.TryGetProperty("external_ip", out var e)) external = e.GetString() ?? "";
            if (root.TryGetProperty("message", out var msg)) message = msg.GetString() ?? "";
            if (root.TryGetProperty("provider", out var pv) && pv.ValueKind == JsonValueKind.String) provider = (pv.GetString() ?? "").Trim();
            if (root.TryGetProperty("model", out var mv) && mv.ValueKind == JsonValueKind.String) model = (mv.GetString() ?? "").Trim();
            if (root.TryGetProperty("program", out var pg) && pg.ValueKind == JsonValueKind.String) programId = (pg.GetString() ?? "").Trim();
            if (root.TryGetProperty("program_label", out var pl) && pl.ValueKind == JsonValueKind.String) programLabel = (pl.GetString() ?? "").Trim();
            if (root.TryGetProperty("test", out var t) &&
                (t.ValueKind == JsonValueKind.True || t.ValueKind == JsonValueKind.False))
            {
                test = t.GetBoolean();
            }
            if (root.TryGetProperty("minor", out var mn) &&
                (mn.ValueKind == JsonValueKind.True || mn.ValueKind == JsonValueKind.False))
            {
                minor = mn.GetBoolean();
            }
        }
        catch (Exception ex)
        {
            Program.Log("приём: " + ex.Message);
        }

        state = AgentStatus.Normalize(state);
        // Старый источник не присылал имя программы. Его вести могли прийти только от DeepSeek Harness.
        if (programId.Length == 0 && programLabel.Length == 0 && (provider.Length > 0 || model.Length > 0))
        {
            programId = AgentChannel.DeepSeekHarnessId;
            programLabel = AgentChannel.DeepSeekHarnessLabel;
        }
        var changed = false;
        var beep = false;

        lock (_sync)
        {
            if (_cfg.Mode != "receiver") return;
            changed = _state != state;
            _state = state;
            _detail = string.IsNullOrWhiteSpace(note) ? AgentStatus.Label(state) : note;
            _stateAt = DateTime.Now;
            _lastFrom = DateTime.Now;
            _fromMachine = string.IsNullOrWhiteSpace(machine) ? "источник" : machine;
            _provider = provider;
            _model = model;
            _programId = programId;
            _programLabel = programLabel;
            if (external.Length > 0) _sourceExternal = external;
            if (test)
            {
                // Проверка связи: пришла по кнопке. Отвечаем на неё всегда, даже если
                // состояние не изменилось, — иначе на приёмнике не видно, что весть дошла.
                _lastTest = DateTime.Now;
                _testFrom = string.IsNullOrWhiteSpace(machine) ? "источник" : machine;
                _lastFrom = DateTime.Now;
                _lastTestText = string.IsNullOrWhiteSpace(message)
                    ? (string.IsNullOrWhiteSpace(note) ? DefaultTestMessage : note.Trim())
                    : message.Trim();
                if (note.Length == 0) _detail = AgentStatus.Label(state);
                Program.Log("приёмник: тестовое сообщение от " + _testFrom + ": «" + _lastTestText + "»");
            }

            // Оповещение (звук и плашка) — только о начале работы или о завершении хода.
            // На экране в обоих случаях только два слова: «Работает» / «Не работает».
            beep = _cfg.Sound && (test || (!minor && changed && AgentStatus.IsNotifyState(state)));
        }

        if (beep)
        {
            // Светлый сигнал — работа идёт или ответ готов; низкий — пропало.
            if (state is "working" or "finished" or "waiting" or "idle") AlertSound.Alive();
            else AlertSound.Down();
        }

        if (changed && !minor) Program.Log("приёмник: статус " + state + " от " + machine);
        Changed?.Invoke();
    }

    /// Источник: отправить статус прямо сейчас (кнопка «Отправить сообщение»).
    /// test = true — это проверка связи: приёмник покажет сам текст message, даже если
    /// состояние источника сейчас «Не работает». message = null — текст по умолчанию.
    public string SendNow(bool test = true, string? message = null)
    {
        string state;
        string note;
        string machine;
        string provider;
        string model;
        string programId;
        string programLabel;
        AppConfig cfg;

        lock (_sync)
        {
            cfg = _cfg;
            state = _state;
            note = _detail;
            machine = cfg.Machine;
            provider = _provider;
            model = _model;
            programId = _programId;
            programLabel = _programLabel;
        }

        var text = string.IsNullOrWhiteSpace(message) ? DefaultTestMessage : message.Trim();
        var result = SendToKnownPeer(machine, state, note, test ? text : "", test, false, out var target, provider, model, programId, programLabel);
        if (target.Length == 0)
            return NetScan.HasAny(cfg.TrustedNetwork)
                ? "приёмник в сети " + cfg.TrustedNetwork.Trim() + " не найден"
                : "укажите адрес приёмника";

        return result;
    }

    /// Все известные адреса второй стороны: заданный руками → сообщённый ею внешний →
    /// тот, кто недавно сам забирал статус → найденный в сети. Без повторов.
    private List<string> PeerCandidates()
    {
        AppConfig cfg;
        string resolved;
        string pullPeer;
        DateTime lastPull;
        lock (_sync)
        {
            cfg = _cfg;
            resolved = _resolved;
            pullPeer = _pullPeer;
            lastPull = _lastPull;
        }

        var list = new List<string>();
        void Add(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            var url = NetScan.Normalize(raw, cfg.Port);
            if (url.Length > 0 && !list.Exists(x => string.Equals(x, url, StringComparison.OrdinalIgnoreCase))) list.Add(url);
        }

        if (cfg.Mode == "receiver")
        {
            Add(cfg.SourceUrl);
            Add(resolved);
            return list;
        }

        Add(cfg.ReceiverUrl);
        Add(cfg.ReceiverExternal);
        if (pullPeer.Length > 0 && (DateTime.Now - lastPull).TotalSeconds < 120) Add(pullPeer);
        Add(resolved);
        return list;
    }

    /// Отправить по первому живому адресу из известных. Старый заданный адрес может молчать,
    /// пока приёмник жив по сообщённому внешнему или по адресу, с которого он сам нас опрашивает.
    private string SendToKnownPeer(string machine, string state, string note, string message, bool test, bool minor, out string target, string provider, string model, string programId, string programLabel)
    {
        AppConfig cfg;
        lock (_sync) cfg = _cfg;
        var candidates = PeerCandidates();
        target = candidates.Count > 0 ? candidates[0] : "";
        if (candidates.Count == 0) return "";

        var last = "приёмник не ответил";
        foreach (var url in candidates)
        {
            last = Send(url, cfg.Port, machine, state, note, message, test, minor, provider, model, programId, programLabel);
            if (last.StartsWith("ok", StringComparison.Ordinal))
            {
                target = url;
                return last;
            }
        }

        return last;
    }

    private void SafeTick()
    {
        // Сканирование сети длится секунды: второй тик не пускаем, он подождёт.
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;

        try
        {
            Tick();
        }
        catch (Exception ex)
        {
            Program.Log("тик: " + ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void Tick()
    {
        AppConfig cfg;
        lock (_sync) cfg = _cfg;
        var now = DateTime.Now;

        if (cfg.Mode == "receiver")
        {
            // Приёмник умеет сам спрашивать источник. Это единственный путь,
            // когда домой из рабочей сети не достучаться (дом за NAT).
            var peer = cfg.SourceUrl.Trim();
            if (peer.Length == 0) peer = ResolvePeer(cfg);

            // Адрес этого же ПК — опрашивать себя нет смысла: статус «перетирал» бы сам себя.
            if (peer.Length > 0)
            {
                var (peerHost, _) = NetCheck.Split(peer, cfg.Port);
                if (NetScan.IsLocal(peerHost)) peer = "";
            }

            if (peer.Length > 0)
            {
                var json = Pull(peer, cfg.Port);
                if (json is not null)
                {
                    Accept(json);
                }
                else
                {
                    lock (_sync) _sendNote = "источник не ответил: " + peer;
                }
            }

            // Приёмник: если вестей нет дольше четырёх интервалов — связь потеряна.
            var changed = false;
            lock (_sync)
            {
                var silent = _lastFrom == DateTime.MinValue
                    ? (now - _stateAt).TotalSeconds
                    : (now - _lastFrom).TotalSeconds;

                if (silent > Math.Max(20, cfg.IntervalSec * 4) && _state != "offline")
                {
                    _state = "offline";
                    _stateAt = now;
                    _detail = _lastFrom == DateTime.MinValue ? "источник ещё не выходил на связь" : "источник молчит";
                    changed = true;
                }
            }

            if (changed)
            {
                if (cfg.Sound) AlertSound.Down();
                Program.Log("приёмник: связь потеряна");
                Changed?.Invoke();
            }

            return;
        }

        // Источник: DeepSeek, без выбора помощника и без OpenCode.
        // Только плагин активности (@local/dsh-activity-api, тот же GET /activity, что у виджета
        // DshActivityWidget): busy=true — чат работает, busy=false — ход уже точно закрыт.
        var probe = DeepSeekProbe.Read(cfg.DeepSeekActivityUrl, out var note, out var provider, out var model, out var programId, out var programLabel);
        var next = AgentStatus.Code(probe);
        var flip = false;
        var eligible = AgentStatus.IsNotifyState(next);
        var holdSec = Math.Clamp(cfg.NotifyHoldSec, 0, 10);
        var shouldSend = false;
        var sendMinor = false;

        // Свой внешний адрес: узнаём при старте и обновляем раз в полчаса.
        // Он попадает в статус, чтобы дом знал, с какого адреса ждать весть.
        var needPublic = false;
        lock (_sync)
        {
            if ((DateTime.Now - _publicAt).TotalMinutes > 30)
            {
                _publicAt = DateTime.Now;
                needPublic = true;
            }
        }

        if (needPublic)
        {
            Task.Run(() =>
            {
                var ip = NetScan.ExternalIp();
                if (ip.Length == 0) return;
                lock (_sync) _myPublic = ip;
            });
        }

        lock (_sync)
        {
            if (_state != next)
            {
                _state = next;
                _stateAt = now;
                flip = true;
            }

            _detail = note;
            if (provider.Length > 0 || model.Length > 0)
            {
                _provider = provider;
                _model = model;
            }
            provider = _provider;
            model = _model;
            if (programId.Length > 0 || programLabel.Length > 0)
            {
                _programId = programId;
                _programLabel = programLabel;
            }
            programId = _programId;
            programLabel = _programLabel;

            if (!eligible)
            {
                // Прочие статусы — мелкой вестью, без звука и плашки.
                _pendingState = "";
                _pendingSince = DateTime.MinValue;
                _holdPending = false;
                _settledState = next;
                shouldSend = true;
                sendMinor = true;
            }
            else
            {
                // Начало работы или завершение хода: держим состояние holdSec секунд.
                // Не удержалось (модель продолжила/сменила статус) — сброс, не шлём.
                if (_pendingState != next)
                {
                    _pendingState = next;
                    _pendingSince = now;
                }

                var ready = holdSec <= 0 || (now - _pendingSince).TotalSeconds >= holdSec;
                _holdPending = !ready;
                if (ready)
                {
                    _settledState = next;
                    shouldSend = true;
                    sendMinor = false;
                }
            }
        }

        if (flip)
        {
            Program.Log("источник: DeepSeek Harness — " + AgentStatus.Label(next));
        }

        if (!shouldSend)
        {
            // Ждём таймер стабильности: оповещение пока не отправляем.
            lock (_sync)
            {
                _sendNote = "ждём «" + AgentStatus.Label(next) + "» " + holdSec + " с…";
            }
        }
        else
        {
            // Пробуем все известные адреса: заданный руками → сообщённый внешний → тот,
            // кто недавно сам забирал статус → найденный в сети. Старый адрес может молчать,
            // пока приёмник жив по другому, — тестовая кнопка обязана дойти.
            var result = SendToKnownPeer(cfg.Machine, next, note, "", false, sendMinor, out var target, provider, model, programId, programLabel);
            if (target.Length == 0)
            {
                result = NetScan.HasAny(cfg.TrustedNetwork)
                    ? "приёмник в сети " + cfg.TrustedNetwork.Trim() + " не найден"
                    : "укажите адрес приёмника или доверенную сеть";
            }

            if (!result.StartsWith("ok", StringComparison.Ordinal) && target.Length > 0 && cfg.ReceiverUrl.Trim().Length == 0 && cfg.ReceiverExternal.Trim().Length == 0)
            {
                // Найденный адрес перестал отвечать — в следующий раз ищем заново.
                lock (_sync)
                {
                    _resolved = "";
                }
            }

            lock (_sync)
            {
                if (result.StartsWith("ok", StringComparison.Ordinal))
                {
                    if (!sendMinor)
                    {
                        _lastSend = now;
                        var who = result.Length > 3 ? " (принял «" + result[3..] + "»)" : "";
                        var configured = NetScan.Normalize(cfg.ReceiverUrl.Trim(), cfg.Port);
                        var external = NetScan.Normalize(cfg.ReceiverExternal.Trim(), cfg.Port);
                        _sendNote = (cfg.ReceiverUrl.Trim().Length > 0
                                     && string.Equals(target, configured, StringComparison.OrdinalIgnoreCase)
                            ? "отправлено на " + target.Replace("http://", "")
                            : cfg.ReceiverExternal.Trim().Length > 0
                              && string.Equals(target, external, StringComparison.OrdinalIgnoreCase)
                                ? "отправлено на внешний адрес " + target.Replace("http://", "")
                                : "найден приёмник " + target.Replace("http://", "") + " — отправлено") + who;
                    }
                }
                else
                {
                    _sendNote = result;
                }
            }
        }

        Changed?.Invoke();
    }

    /// Строка отчёта в журнале: кто нас проверял.
    public void MarkPulled(string ip)
    {
        lock (_sync)
        {
            _lastPull = DateTime.Now;
            _pullFrom = ip;

            // Кто забирает статус — тот и приёмник: запоминаем его адрес,
            // чтобы «Отправить сообщение» работало без ручной настройки.
            if (!string.IsNullOrWhiteSpace(ip))
            {
                _pullPeer = "http://" + ip + ":" + _cfg.Port;
            }
        }
    }

    /// Свой внешний адрес источника и адрес, который сообщил приёмник.
    public string MyPublicIp
    {
        get { lock (_sync) return _myPublic; }
    }

    /// Внешний адрес источника, узнанный приёмником из его статуса.
    public string SourceExternalIp
    {
        get { lock (_sync) return _sourceExternal; }
    }

    /// Пришла весть с чужого адреса: принимаем, если это доверенная сеть
    /// или внешний адрес источника, который мы сами узнали.
    public bool PeerAllowed(string remoteIp, Func<string, bool> trusted)
    {
        string known;
        lock (_sync) known = _sourceExternal;
        if (known.Length > 0 && known == remoteIp) return true;
        return trusted(remoteIp);
    }

    /// Источник узнал внешний адрес приёмника — запоминаем и сохраняем.
    public void LearnReceiver(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;

        lock (_sync)
        {
            _cfg.ReceiverExternal = url.Trim();
            _resolved = "";
            _resolvedAt = DateTime.MinValue;
            _sendNote = "приёмник сообщил внешний адрес: " + url.Replace("http://", "");
        }

        _cfg.Save();
        Program.Log("приёмник сообщил внешний адрес: " + url);
        Changed?.Invoke();
    }

    /// Адрес второй стороны, который знает программа прямо сейчас.
    /// У источника — адрес приёмника (руками → сообщённый внешний → найденный).
    /// У приёмника — адрес источника (руками → найденный).
    public string PeerUrl()
    {
        AppConfig cfg;
        string resolved;
        lock (_sync)
        {
            cfg = _cfg;
            resolved = _resolved;
        }

        if (cfg.Mode == "receiver")
        {
            var source = cfg.SourceUrl.Trim();
            return NetScan.Normalize(source.Length > 0 ? source : resolved, cfg.Port);
        }

        var url = cfg.ReceiverUrl.Trim();
        if (url.Length > 0) return NetScan.Normalize(url, cfg.Port);
        if (cfg.ReceiverExternal.Trim().Length > 0) return NetScan.Normalize(cfg.ReceiverExternal, cfg.Port);

        // Адрес не задан руками — берём того, кто недавно сам забирал статус.
        lock (_sync)
        {
            if (_pullPeer.Length > 0 && (DateTime.Now - _lastPull).TotalSeconds < 120)
                return _pullPeer;
        }

        return NetScan.Normalize(resolved, cfg.Port);
    }

    /// Приёмник: сообщить источнику свой внешний адрес (кнопка «Отправить внешний IP»).
    /// Возвращает «ok» или причину отказа.
    public string ReportExternalIp(string externalIp)
    {
        AppConfig cfg;
        string machine;
        lock (_sync)
        {
            cfg = _cfg;
            machine = cfg.Machine;
            _myExternal = externalIp;
        }

        var peer = cfg.SourceUrl.Trim();
        if (peer.Length == 0) peer = ResolvePeer(cfg);
        if (peer.Length == 0) return "адрес источника не задан и в сети не найден";

        try
        {
            var url = NetScan.Normalize(peer, cfg.Port).TrimEnd('/');
            if (!url.EndsWith("/api/peer", StringComparison.OrdinalIgnoreCase)) url += "/api/peer";

            var body = JsonSerializer.Serialize(new
            {
                external_ip = externalIp,
                port = cfg.Port,
                machine
            });

            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = Http.PostAsync(url, content).GetAwaiter().GetResult();

            if (response.IsSuccessStatusCode)
            {
                Program.Log("внешний адрес отправлен на " + peer + ": " + externalIp);
                Changed?.Invoke();
                return "ok";
            }

            return "источник ответил " + (int)response.StatusCode;
        }
        catch (Exception ex)
        {
            return "нет связи: " + Short(ex.Message);
        }
    }

    /// Приёмник: спросить источник прямо сейчас (кнопка «Проверить связь»).
    public string PullNow()
    {
        AppConfig cfg;
        lock (_sync) cfg = _cfg;

        var peer = cfg.SourceUrl.Trim();
        if (peer.Length == 0) peer = ResolvePeer(cfg);
        if (peer.Length == 0) return "адрес источника не задан и в сети не найден";

        var json = Pull(peer, cfg.Port);
        if (json is null) return "источник не ответил: " + peer;

        Accept(json);
        return "ok";
    }

    /// Вторая сторона в доверенной сети: найденный адрес держим две минуты,
    /// чтобы не сканировать сеть каждые пять секунд.
    private string ResolvePeer(AppConfig cfg)
    {
        if (!NetScan.HasAny(cfg.TrustedNetwork)) return "";

        lock (_sync)
        {
            if (_resolved.Length > 0 && (DateTime.Now - _resolvedAt).TotalSeconds < 120)
                return _resolved;
        }

        var want = cfg.Mode == "receiver" ? "source" : "receiver";
        var found = NetScan.FindPeer(cfg.TrustedNetwork, cfg.Port, want);

        lock (_sync)
        {
            _resolved = found;
            _resolvedAt = DateTime.Now;
        }

        if (found.Length > 0) Program.Log("найдена вторая сторона: " + found);
        return found;
    }

    /// Приёмник спрашивает источник: GET /api/status второй стороны.
    /// Возвращает тело ответа или null, если не достучались.
    private static string? Pull(string peer, int port)
    {
        try
        {
            var url = NetScan.Normalize(peer, port).TrimEnd('/');
            if (!url.EndsWith("/api/status", StringComparison.OrdinalIgnoreCase))
                url += "/api/status";

            using var response = Http.GetAsync(url).GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode) return null;

            return response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Program.Log("опрос источника: " + Short(ex.Message));
            return null;
        }
    }

    private static string Send(string url, int port, string machine, string state, string note, string message, bool test = false, bool minor = false, string provider = "", string model = "", string programId = "", string programLabel = "")
    {
        if (string.IsNullOrWhiteSpace(url))
            return "адрес второй стороны не задан";

        try
        {
            var target = NetScan.Normalize(url, port).TrimEnd('/');
            if (!target.EndsWith("/api/status", StringComparison.OrdinalIgnoreCase))
                target += "/api/status";

            var body = JsonSerializer.Serialize(new
            {
                machine,
                state,
                note,
                message,
                agent = AgentCode,
                agent_label = "DeepSeek",
                provider,
                model,
                program = programId,
                program_label = programLabel,
                test,
                minor,
                ts = DateTimeOffset.Now.ToUnixTimeSeconds()
            });

            // Проверочное сообщение видно в журнале целиком: что именно ушло на приёмник.
            if (test)
            {
                Program.Log("отправка тестового сообщения → " + target
                    + ": message=\"" + message + "\"; state=" + state + "; note=" + note
                    + "; machine=" + machine + "; program=" + programLabel + " [" + programId + "]"
                    + "; provider=" + provider + "; model=" + model + "; test=true");
            }

            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = Http.PostAsync(target, content).GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode) return "приёмник ответил " + (int)response.StatusCode;

            // Приёмник называет себя: в ответе его имя места. Так видно, кто принял весть.
            var answer = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var receiver = "";
            try
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(answer) ? "{}" : answer);
                if (doc.RootElement.TryGetProperty("machine", out var m)) receiver = m.GetString() ?? "";
            }
            catch (JsonException)
            {
                // Ответ не разобрался — не беда: главное, что он успешный.
            }

            return receiver.Length > 0 ? "ok:" + receiver : "ok";
        }
        catch (Exception ex)
        {
            return "нет связи: " + Short(ex.Message);
        }
    }

    private static string Short(string text)
    {
        var line = (text ?? "").Trim().Replace(Environment.NewLine, " ");
        return line.Length > 120 ? line.Substring(0, 120) : line;
    }
}
