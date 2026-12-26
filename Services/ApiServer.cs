/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace SiaAIStatus.Services;

/// Свой HTTP/JSON API на своём порту.
/// GET  /api/ping    — жив ли
/// GET  /api/version — версия и режим сборки
/// GET  /api/state   — роль, статус, время вестей
/// GET  /api/status  — тот же статус (для проверки источником)
/// POST /api/status  — приём вести от источника (работает и по сети)
/// POST /api/window  — показать окно первой копии (только локально, по токену)
/// Сервер на TcpListener: не требует прав администратора на URL-префиксы
/// и принимает весть с другого ПК, а не только с этого.
public static class ApiServer
{
    private static TcpListener? _listener;
    private static Action? _show;
    private static int _port;

    public static string TokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SiaGlobe", "SiaAI-Status", "api.token");

    /// Запуск сервера. Порт — из config.json, токен — в LOCALAPPDATA.
    public static void Start(int port, Action show)
    {
        _show = show;
        _port = port;

        var thread = new Thread(Loop) { IsBackground = true, Name = "siaai-status-api" };
        thread.Start();
    }

    public static string EnsureToken()
    {
        try
        {
            var dir = Path.GetDirectoryName(TokenPath)!;
            Directory.CreateDirectory(dir);

            if (File.Exists(TokenPath))
            {
                var old = File.ReadAllText(TokenPath).Trim();
                if (old.Length >= 16) return old;
            }

            var token = Guid.NewGuid().ToString("N");
            File.WriteAllText(TokenPath, token);
            return token;
        }
        catch (Exception ex)
        {
            Program.Log("токен: " + ex.Message);
            return "";
        }
    }

    private static void Loop()
    {
        try
        {
            _listener = new TcpListener(IPAddress.Any, _port);
            _listener.Start();
            Program.Log("API: http://127.0.0.1:" + _port + "/ (токен: " + TokenPath + ")");
        }
        catch (Exception ex)
        {
            Program.Log("API не поднят: " + ex.Message);
            return;
        }

        while (true)
        {
            TcpClient client;
            try { client = _listener.AcceptTcpClient(); }
            catch { return; }

            ThreadPool.QueueUserWorkItem(_ => Handle(client));
        }
    }

    private static void Handle(TcpClient client)
    {
        try
        {
            using var _ = client;
            client.ReceiveTimeout = 5000;

            using var stream = client.GetStream();
            var raw = ReadRequest(stream, out var body);
            if (raw.Length == 0) return;

            var request = Encoding.UTF8.GetString(raw);
            var first = request.Split(' ')[0];
            var method = request.Split(' ')[0];
            var target = request.Split(' ').Length > 1 ? request.Split(' ')[1] : "/";
            var path = target.Split('?')[0];
            var query = target.Contains('?') ? target[(target.IndexOf('?') + 1)..] : "";

            var remote = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            var local = remote is not null && IPAddress.IsLoopback(remote);
            var remoteIp = remote?.ToString() ?? "";

            var json = Route(path, query, method, body, local, remoteIp, HeaderValue(request, "X-Sia-Token"), out var code);
            Write(stream, code, json, path);

            GC.KeepAlive(first);
        }
        catch (Exception ex)
        {
            Program.Log("API запрос: " + ex.Message);
        }
    }

    private static string Route(string path, string query, string method, string body, bool local, string remoteIp, string headerToken, out int code)
    {
        code = 200;

        switch (path)
        {
            case "/api/ping":
                // Роль в ответе нужна источнику: он ищет приёмник в доверенной сети.
                return "{\"ok\":true,\"app\":\"SiaAI-Status\",\"mode\":\"" + StatusService.Current.Config.Mode + "\"}";

            case "/api/version":
                return "{\"ok\":true,\"version\":\"" + AppInfo.Version + "\",\"mode\":\""
                       + AppInfo.Mode + "\"}";

            case "/api/state":
                return StateJson();

            case "/api/status":
                if (method == "POST")
                {
                    // Запоминаем реальный адрес отправителя ДО проверки доверия:
                    // он нужен кнопке «Авто постановка» на приёмнике.
                    StatusService.Current.NoteIncomingSource(remoteIp, body);
                    // Доверенная сеть: весть принимаем только от своих —
                    // своей сети или внешнего адреса источника, который мы уже знаем.
                    if (!local && !StatusService.Current.PeerAllowed(remoteIp, Trusted))
                    {
                        // Один и тот же чужой адрес пишем в журнал не чаще раза в минуту.
                        if (remoteIp != _lastRejected || (DateTime.Now - _lastRejectedAt).TotalSeconds > 60)
                        {
                            _lastRejected = remoteIp;
                            _lastRejectedAt = DateTime.Now;
                            Program.Log("приём отклонён: " + remoteIp + " вне доверенной сети");
                        }

                        code = 403;
                        return "{\"ok\":false,\"error\":\"адрес вне доверенной сети\"}";
                    }

                    var autoProbe = StatusService.Current.Accept(body);

                    // В ответе — имя этого места: источник показывает, кто принял весть.
                    return "{\"ok\":true,\"machine\":\"" + Esc(StatusService.Current.Config.Machine) + "\""
                           + (autoProbe ? ",\"auto_probe\":true" : "") + "}";
                }

                // Кто-то спросил статус — значит, забирает его сам. Отмечаем.
                if (!local) StatusService.Current.MarkPulled(remoteIp);
                return StateJson();

            case "/api/peer":
                if (method == "POST")
                {
                    // Приёмник сам сообщает свой внешний адрес: источник узнаёт, куда слать.
                    // Принимаем только если адрес в вести совпадает с тем, откуда пришёл запрос,
                    // чтобы чужой не перевёл наш статус на себя.
                    var reported = JsonField(body, "external_ip");
                    var peerPort = JsonField(body, "port");
                    if (peerPort.Length == 0) peerPort = StatusService.Current.Config.Port.ToString();

                    if (reported.Length == 0)
                    {
                        code = 400;
                        return "{\"ok\":false,\"error\":\"нужен external_ip\"}";
                    }

                    // Дом за NAT: его локальный адрес не совпадает с внешним, поэтому
                    // проверяем не «откуда пришло», а «а там правда приёмник?».
                    var trustedConfigured = NetScan.HasAny(StatusService.Current.Config.TrustedNetwork);
                    var allowed = local
                                  || (trustedConfigured && Trusted(remoteIp))
                                  || VerifyReceiver(reported, peerPort);

                    if (!allowed)
                    {
                        Program.Log("внешний адрес отклонён: " + reported + " (запрос с " + remoteIp + ")");
                        code = 403;
                        return "{\"ok\":false,\"error\":\"адрес не подтвердился\"}";
                    }

                    StatusService.Current.LearnReceiver("http://" + reported + ":" + peerPort);
                    return "{\"ok\":true,\"target\":\"http://" + reported + ":" + peerPort + "\"}";
                }

                code = 405;
                return "{\"ok\":false,\"error\":\"метод не поддержан\"}";

            case "/api/config":
                if (!local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                if (method == "POST")
                {
                    ApplyConfig(body);
                    return StateJson();
                }

                return ConfigJson();

            case "/api/agents":
                if (!local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                return AgentsJson();

            case "/api/send":
                if (method != "POST" || !local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                var sendMessage = JsonField(body, "message");
                var sendResult = StatusService.Current.SendNow(TestRequested(body),
                    sendMessage.Length > 0 ? sendMessage : null);
                return "{\"ok\":true,\"result\":\"" + Esc(sendResult) + "\"}";

            case "/api/auto-setup":
                if (method != "POST" || !local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                var autoText = StatusService.Current.AutoConfigureReceiver();
                return "{\"ok\":true,\"result\":\"" + Esc(autoText) + "\"}";

            case "/api/pull":
                if (method != "POST" || !local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                return "{\"ok\":true,\"result\":\"" + Esc(StatusService.Current.PullNow()) + "\"}";

            case "/api/check":
                if (!local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                return "{\"ok\":true,\"result\":\"" + Esc(NetCheck.Check(StatusService.Current.PeerUrl(), StatusService.Current.Config.Port)) + "\"}";

            case "/api/firewall":
                if (method != "POST" || !local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                var target = JsonField(body, "target");
                var fw = StatusService.Current.Config;
                var fwResult = target == "program"
                    ? Firewall.AllowExeAsync(Environment.ProcessPath ?? "SiaAI-Status.exe").GetAwaiter().GetResult()
                    : Firewall.AllowPortAsync(fw.Port).GetAwaiter().GetResult();
                return "{\"ok\":true,\"result\":\"" + Esc(fwResult) + "\"}";

            case "/api/settings":
                if (!local || !TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                try
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        if (Avalonia.Application.Current is SiaAIStatus.App app) app.ShowSettingsWindow();
                    });
                }
                catch (Exception ex)
                {
                    Program.Log("показ настроек: " + ex.Message);
                }

                return "{\"ok\":true}";

            case "/api/window":
                if (!local)
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"только с этого ПК\"}";
                }

                if (!TokenOk(query, method, body, headerToken))
                {
                    code = 403;
                    return "{\"ok\":false,\"error\":\"нужен локальный токен\"}";
                }

                if (method == "POST" || method == "GET")
                {
                    // Окно живёт в UI-потоке: просьбу передаём туда, а не дёргаем напрямую.
                    try
                    {
                        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                        {
                            try { _show?.Invoke(); }
                            catch (Exception ex) { Program.Log("показ окна: " + ex.Message); }
                        });
                    }
                    catch (Exception ex)
                    {
                        Program.Log("показ окна: " + ex.Message);
                    }

                    return "{\"ok\":true}";
                }

                code = 405;
                return "{\"ok\":false,\"error\":\"метод не поддержан\"}";

            default:
                code = 404;
                return "{\"ok\":false,\"error\":\"нет такого метода\"}";
        }
    }

    /// Применить настройки из тела POST /api/config: роль, адреса, сеть, интервал, звук.
    private static bool ApplyConfig(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var root = doc.RootElement;
            var cfg = StatusService.Current.Config;

            if (root.TryGetProperty("mode", out var mode))
            {
                var value = mode.GetString();
                if (value is "source" or "receiver") cfg.Mode = value;
            }

            // Новая таблица адресов приёмника. Старый одиночный receiver_url
            // по-прежнему принимается и становится единственной включённой строкой.
            var hasAddressTable = root.TryGetProperty("receiver_addresses", out var addresses) &&
                                  addresses.ValueKind == JsonValueKind.Array;
            if (hasAddressTable)
            {
                cfg.ReceiverAddresses = new List<ReceiverAddress>();
                foreach (var item in addresses.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var place = item.TryGetProperty("place", out var p) ? p.GetString() ?? "" : "";
                    var url = item.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
                    var enabled = true;
                    if (item.TryGetProperty("enabled", out var e) &&
                        (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False))
                        enabled = e.GetBoolean();
                    cfg.ReceiverAddresses.Add(new ReceiverAddress { Place = place, Url = url, Enabled = enabled });
                }
            }
            else if (root.TryGetProperty("receiver_url", out var receiver))
            {
                cfg.ReceiverAddresses = string.IsNullOrWhiteSpace(receiver.GetString())
                    ? new List<ReceiverAddress>()
                    : new List<ReceiverAddress> { new() { Url = receiver.GetString() ?? "", Enabled = true } };
            }
            cfg.NormalizeReceiverAddresses();
            if (root.TryGetProperty("source_url", out var source)) cfg.SourceUrl = source.GetString() ?? "";
            if (root.TryGetProperty("trusted_network", out var net)) cfg.TrustedNetwork = net.GetString() ?? "";
            if (root.TryGetProperty("receiver_external", out var ext)) cfg.ReceiverExternal = ext.GetString() ?? "";
            if (root.TryGetProperty("machine", out var machine)) cfg.Machine = machine.GetString() ?? "";

            if (root.TryGetProperty("sound", out var sound) &&
                (sound.ValueKind == JsonValueKind.True || sound.ValueKind == JsonValueKind.False))
            {
                cfg.Sound = sound.GetBoolean();
            }

            if (root.TryGetProperty("interval_sec", out var interval) && interval.TryGetInt32(out var seconds))
            {
                cfg.IntervalSec = Math.Clamp(seconds, 1, 600);
            }

            if (root.TryGetProperty("notify_hold_sec", out var hold) && hold.TryGetInt32(out var holdSec))
            {
                cfg.NotifyHoldSec = Math.Clamp(holdSec, 0, 10);
            }

            if (root.TryGetProperty("deepseek_activity_url", out var activityUrl))
            {
                cfg.DeepSeekActivityUrl = activityUrl.GetString() ?? "";
            }

            if (root.TryGetProperty("theme", out var theme)) cfg.Theme = theme.GetString() ?? cfg.Theme;
            if (root.TryGetProperty("language", out var language))
            {
                cfg.Language = language.GetString() ?? cfg.Language;
                if (Localization.SetLanguage(cfg.Language)) cfg.Language = Localization.Language;
            }
            if (root.TryGetProperty("font_size", out var fontSize) && fontSize.TryGetInt32(out var fs))
                cfg.FontSize = Math.Clamp(fs, 14, 32);
            if (root.TryGetProperty("zoom", out var zoom) && zoom.TryGetDouble(out var z))
                cfg.Zoom = Math.Clamp(z, 0.8, 1.4);
            if (root.TryGetProperty("hide_ip", out var hideIp) &&
                (hideIp.ValueKind == JsonValueKind.True || hideIp.ValueKind == JsonValueKind.False))
                cfg.HideIp = hideIp.GetBoolean();

            cfg.Save();
            if (Avalonia.Application.Current is SiaAIStatus.App appearance)
            {
                // ApplyConfig идёт из потока API: всё, что трогает окно и ресурсы, — только в UI-поток.
                Avalonia.Threading.Dispatcher.UIThread.Post(appearance.ApplyAppearanceFromConfig);
            }
            StatusService.Current.Start(cfg);
            Program.Log("API: настройки применены — " + cfg.Mode + ", следим за DeepSeek, интервал " + cfg.IntervalSec + " с");
            return true;
        }
        catch (Exception ex)
        {
            Program.Log("API config: " + ex.Message);
            return false;
        }
    }

    /// Проверка связи по умолчанию включена: кнопка «Отправить сообщение» — это и есть
    /// проверка. Выключить можно телом {"test":false}.
    private static bool TestRequested(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            if (doc.RootElement.TryGetProperty("test", out var value) &&
                (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False))
            {
                return value.GetBoolean();
            }
        }
        catch (JsonException)
        {
            // Тело не разобралось — считаем, что это проверка связи.
        }

        return true;
    }

    private static bool VerifyReceiver(string ip, string port)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var text = http.GetStringAsync("http://" + ip + ":" + port + "/api/ping").GetAwaiter().GetResult();
            return text.Contains("SiaAI-Status", StringComparison.Ordinal)
                   && text.Contains("\"receiver\"", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static string JsonField(string body, string name)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            if (!doc.RootElement.TryGetProperty(name, out var value)) return "";

            return value.ValueKind == JsonValueKind.Number
                ? value.GetRawText()
                : value.GetString() ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static string _lastRejected = "";
    private static DateTime _lastRejectedAt = DateTime.MinValue;

    /// Последний адрес, которому отказали (для подсказки в окне).
    public static string LastRejected => _lastRejected;

    private static bool Trusted(string remoteIp)
    {
        var spec = StatusService.Current.Config.TrustedNetwork;
        if (!NetScan.HasAny(spec)) return true;           // сеть не задана — принимаем всех
        return IPAddress.TryParse(remoteIp, out var ip) && NetScan.Contains(spec, ip);
    }

    private static bool TokenOk(string query, string method, string body, string headerToken)
    {
        string token;
        try { token = File.ReadAllText(TokenPath).Trim(); }
        catch { return false; }
        if (token.Length < 16) return false;

        var fromQuery = query.Split('&')
            .Select(part => part.StartsWith("token=") ? part[6..] : "")
            .FirstOrDefault(v => v.Length > 0);

        // Токен принимаем в трёх видах: заголовком X-Sia-Token (как в остальных программах
        // экосистемы), строкой запроса ?token= и в теле запроса.
        return fromQuery == token
               || headerToken == token
               || body.Contains(token, StringComparison.Ordinal);
    }

    /// Значение заголовка из текста запроса (регистр имени не важен).
    private static string HeaderValue(string request, string name)
    {
        foreach (var line in request.Split("\r\n"))
        {
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            if (!line[..colon].Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            return line[(colon + 1)..].Trim();
        }

        return "";
    }

    private static string StateJson()
    {
        var s = StatusService.Current.Snapshot();
        var cfg = StatusService.Current.Config;
        var channelKind = AgentChannel.Kind(s.State, s.Provider, s.Model).ToString().ToLowerInvariant();

        return "{"
               + "\"ok\":true,"
               + "\"app\":\"SiaAI-Status\","
               + "\"version\":\"" + AppInfo.Version + "\","
               + "\"mode\":\"" + s.Mode + "\","
               + "\"state\":\"" + s.State + "\","
               + "\"detail\":\"" + Esc(s.Detail) + "\","
               + "\"since\":\"" + s.StateAt.ToString("yyyy-MM-dd HH:mm:ss") + "\","
               + "\"last_from\":\"" + (s.LastFrom == DateTime.MinValue ? "" : s.LastFrom.ToString("yyyy-MM-dd HH:mm:ss")) + "\","
               + "\"last_send\":\"" + (s.LastSend == DateTime.MinValue ? "" : s.LastSend.ToString("yyyy-MM-dd HH:mm:ss")) + "\","
               + "\"send_note\":\"" + Esc(s.SendNote) + "\","
               + "\"from_machine\":\"" + Esc(s.FromMachine) + "\","
                + "\"external_ip\":\"" + Esc(StatusService.Current.MyPublicIp) + "\","
                + "\"last_pull\":\"" + (s.LastPull == DateTime.MinValue ? "" : s.LastPull.ToString("yyyy-MM-dd HH:mm:ss")) + "\","
                + "\"pull_from\":\"" + Esc(s.PullFrom) + "\","
                + "\"last_test\":\"" + (s.LastTest == DateTime.MinValue ? "" : s.LastTest.ToString("yyyy-MM-dd HH:mm:ss")) + "\","
                + "\"test_from\":\"" + Esc(s.TestFrom) + "\","
               + "\"test_text\":\"" + Esc(s.TestText) + "\","
               + "\"machine\":\"" + Esc(cfg.Machine) + "\","
               + "\"receiver_url\":\"" + Esc(cfg.ReceiverUrl) + "\","
               + "\"receiver_addresses\":" + JsonSerializer.Serialize(cfg.ReceiverAddresses) + ","
               + "\"trusted_network\":\"" + Esc(cfg.TrustedNetwork) + "\","
               + "\"receiver_external\":\"" + Esc(cfg.ReceiverExternal) + "\","
               + "\"resolved\":\"" + Esc(s.Resolved) + "\","
               + "\"last_incoming_ip\":\"" + Esc(StatusService.Current.LastIncomingIp) + "\","
               + "\"last_incoming_source_port\":" + StatusService.Current.LastIncomingSourcePort + ","
               + "\"interval_sec\":" + s.IntervalSec + ","
               + "\"notify_hold_sec\":" + s.NotifyHoldSec + ","
               + "\"hold_pending\":" + (s.HoldPending ? "true" : "false") + ","
               + "\"hold_remain_sec\":" + s.HoldRemainSec + ","
               + "\"settled_state\":\"" + Esc(s.SettledState) + "\","
               + "\"sound\":" + (cfg.Sound ? "true" : "false") + ","
                + "\"agent\":\"deepseek\","
                + "\"agent_label\":\"DeepSeek Harness\","
                + "\"watch\":\"deepseek\","
                + "\"program\":\"" + Esc(s.ProgramId) + "\","
                + "\"program_label\":\"" + Esc(s.ProgramLabel) + "\","
                + "\"provider\":\"" + Esc(s.Provider) + "\","
                + "\"model\":\"" + Esc(s.Model) + "\","
                + "\"channel_kind\":\"" + channelKind + "\","
                + "\"channel_label\":\"" + Esc(AgentChannel.Label(s.Provider, s.Model, s.ProgramId, s.ProgramLabel)) + "\","
               + "\"port\":" + cfg.Port
               + "}";
    }

    /// Полная рабочая настройка: удобно читать и менять без открытия окна.
    private static string ConfigJson()
    {
        var cfg = StatusService.Current.Config;
        return "{"
               + "\"ok\":true,"
               + "\"port\":" + cfg.Port + ","
               + "\"mode\":\"" + Esc(cfg.Mode) + "\","
               + "\"watch\":\"deepseek\","
               + "\"agent_label\":\"DeepSeek Harness\","
               + "\"receiver_url\":\"" + Esc(cfg.ReceiverUrl) + "\","
               + "\"receiver_addresses\":" + JsonSerializer.Serialize(cfg.ReceiverAddresses) + ","
               + "\"source_url\":\"" + Esc(cfg.SourceUrl) + "\","
               + "\"trusted_network\":\"" + Esc(cfg.TrustedNetwork) + "\","
               + "\"receiver_external\":\"" + Esc(cfg.ReceiverExternal) + "\","
               + "\"interval_sec\":" + cfg.IntervalSec + ","
               + "\"notify_hold_sec\":" + cfg.NotifyHoldSec + ","
               + "\"sound\":" + (cfg.Sound ? "true" : "false") + ","
               + "\"machine\":\"" + Esc(cfg.Machine) + "\","
               + "\"deepseek_activity_url\":\"" + Esc(cfg.DeepSeekActivityUrl) + "\","
               + "\"deepseek_activity_resolved\":\"" + Esc(DshActivityProbe.ResolveUrl(cfg.DeepSeekActivityUrl)) + "\","
               + "\"theme\":\"" + Esc(cfg.Theme) + "\","
               + "\"language\":\"" + Esc(cfg.Language) + "\","
               + "\"font_size\":" + cfg.FontSize + ","
               + "\"zoom\":" + cfg.Zoom.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ","
               + "\"hide_ip\":" + (cfg.HideIp ? "true" : "false") + ","
               + "\"config_file\":\"" + Esc(AppConfig.PathFile) + "\""
               + "}";
    }

    /// Кто есть на этом ПК и что говорит единственный источник состояния DeepSeek —
    /// плагин активности (тот же GET /activity, что питает виджет DshActivityWidget).
    /// Время файла сессии здесь больше не используется: оно давало ложное «ответ готов».
    private static string AgentsJson()
    {
        var cfg = StatusService.Current.Config;
        var deepSeekProcesses = DeepSeekProbe.ProcessCount();
        var activity = DshActivityProbe.Read(cfg.DeepSeekActivityUrl);
        var state = DeepSeekProbe.Evaluate(activity, deepSeekProcesses, out var note);
        var code = AgentStatus.Code(state);
        var programId = activity.Ok ? AgentChannel.DeepSeekHarnessId : "";
        var programLabel = activity.Ok ? AgentChannel.DeepSeekHarnessLabel : "";

        return "{"
               + "\"ok\":true,"
               + "\"watch\":\"deepseek\","
               + "\"agents\":["
               + "{\"id\":\"deepseek\",\"label\":\"DeepSeek Harness\",\"processes\":" + deepSeekProcesses
               + ",\"running\":" + (deepSeekProcesses > 0 ? "true" : "false")
               + ",\"working\":" + (code == "working" ? "true" : "false")
               + ",\"status\":\"" + Esc(AgentStatus.Label(code)) + "\""
               + ",\"state\":\"" + code + "\""
               + ",\"note\":\"" + Esc(note) + "\""
               + ",\"provider\":\"" + Esc(activity.Provider) + "\""
               + ",\"model\":\"" + Esc(activity.Model) + "\""
               + ",\"program\":\"" + Esc(programId) + "\""
               + ",\"program_label\":\"" + Esc(programLabel) + "\""
               + ",\"activity\":{"
               + "\"ok\":" + (activity.Ok ? "true" : "false")
               + ",\"busy\":" + (activity.Busy ? "true" : "false")
               + ",\"phase\":\"" + Esc(activity.Phase) + "\""
               + ",\"running\":" + activity.RunningCount
               + ",\"sessions\":" + activity.SessionCount
               + ",\"url\":\"" + Esc(activity.Url) + "\""
               + (activity.Error.Length > 0 ? ",\"error\":\"" + Esc(activity.Error) + "\"" : "")
               + ",\"last_busy_ms\":" + (activity.LastBusyAt is null
                   ? "null"
                   : activity.LastBusyAt.Value.ToUnixTimeMilliseconds().ToString())
               + "}"
               + "}"
               + "]"
               + "}";
    }

    private static string Esc(string text)
    {
        return (text ?? "").Replace("\\", "\\\\").Replace("\"", "'").Replace("\r", " ").Replace("\n", " ");
    }

    private static byte[] ReadRequest(NetworkStream stream, out string body)
    {
        body = "";
        var buffer = new MemoryStream();
        var chunk = new byte[4096];
        var headEnd = -1;

        while (buffer.Length < 64 * 1024)
        {
            var read = stream.Read(chunk, 0, chunk.Length);
            if (read <= 0) break;
            buffer.Write(chunk, 0, read);

            var data = buffer.ToArray();
            var at = IndexOf(data, "\r\n\r\n"u8.ToArray());
            if (at >= 0)
            {
                headEnd = at + 4;

                var head = Encoding.UTF8.GetString(data, 0, at);
                var length = 0;
                foreach (var line in head.Split("\r\n"))
                {
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        int.TryParse(line[15..].Trim(), out length);
                }

                while (data.Length - headEnd < length)
                {
                    var more = stream.Read(chunk, 0, chunk.Length);
                    if (more <= 0) break;
                    buffer.Write(chunk, 0, more);
                    data = buffer.ToArray();
                }

                body = Encoding.UTF8.GetString(data, headEnd, Math.Min(length, Math.Max(0, data.Length - headEnd)));
                return data[..headEnd];
            }
        }

        return headEnd > 0 ? buffer.ToArray()[..headEnd] : Array.Empty<byte>();
    }

    private static void Write(NetworkStream stream, int code, string json, string path)
    {
        var status = code switch
        {
            200 => "200 OK",
            403 => "403 Forbidden",
            404 => "404 Not Found",
            405 => "405 Method Not Allowed",
            _ => "200 OK"
        };

        var bytes = Encoding.UTF8.GetBytes(json);
        var head = "HTTP/1.1 " + status + "\r\n"
                   + "Content-Type: application/json; charset=utf-8\r\n"
                   + "Access-Control-Allow-Origin: *\r\n"
                   + "Access-Control-Allow-Headers: X-Sia-Token, Content-Type\r\n"
                   + "Cache-Control: no-store\r\n"
                   + "Content-Length: " + bytes.Length + "\r\n"
                   + "Connection: close\r\n\r\n";

        var headBytes = Encoding.UTF8.GetBytes(head);
        stream.Write(headBytes, 0, headBytes.Length);
        stream.Write(bytes, 0, bytes.Length);
        GC.KeepAlive(path);
    }

    private static int IndexOf(byte[] data, byte[] pattern)
    {
        for (var i = 0; i <= data.Length - pattern.Length; i++)
        {
            var found = true;
            for (var j = 0; j < pattern.Length; j++)
            {
                if (data[i + j] == pattern[j]) continue;
                found = false;
                break;
            }
            if (found) return i;
        }
        return -1;
    }
}
