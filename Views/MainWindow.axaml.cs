/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Diagnostics;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SiaAIStatus.Controls;
using SiaAIStatus.Models;
using SiaAIStatus.Services;

namespace SiaAIStatus.Views;

/// <summary>Главное окно SiaAI-Status по стандарту SiaPLC-Flasher: XAML, темы, своё окно настроек.</summary>
public partial class MainWindow : Window
{
    private static readonly Regex SecretUrl = new(
        @"\bhttps?://[^\s,;·)]+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex SecretIp = new(
        @"\b\d{1,3}(?:\.\d{1,3}){3}(?:/\d{1,2})?(?::\d{1,5})?\b",
        RegexOptions.Compiled);

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<string> _lines = new();
    private readonly StatusToast _toast = new();
    private SettingsWindow? _settingsWindow;
    private string? _lastToastKey;
    private DateTime _lastTestSeen = DateTime.MinValue;
    private string _iconColor = "";
    private string _shownMode = "";
    private bool _loading = true;
    private bool _allowClose;
    private string _lastDefaultMessage = "";
    private bool _syncingRoleCombo;
    private string _roleComboPlace = "";
    private string _roleComboLanguage = "";
    private readonly List<ReceiverAddressEditor> _receiverAddressRows = new();

    /// <summary>Контролы одной строки таблицы адресов приёмника.</summary>
    private sealed class ReceiverAddressEditor
    {
        public Grid Root { get; set; } = null!;
        public TextBox PlaceBox { get; set; } = null!;
        public TextBox HostBox { get; set; } = null!;
        public TextBox PortBox { get; set; } = null!;
        public CheckBox EnabledBox { get; set; } = null!;
    }

    public MainWindow()
    {
        InitializeComponent();
        WindowChrome.ApplyWorkAreaFit(this, 1280, 900, 1040, 700);
        WindowChrome.AttachDrag(this, HeaderBar);

        LoadConfigIntoForm();
        UpdateThemeButtons();
        UpdateHideIpButton();
        ApplySecrets();
        ApplyScale();
        FooterVersionText.Text = "v" + AppInfo.Version;
        HoldSlider.ValueChanged += (_, _) => UpdateHoldLabel();
        StatusService.Current.Changed += OnServiceChanged;
        ThemeManager.ThemeApplied += OnThemeApplied;
        Localization.LanguageChanged += OnLanguageChanged;
        PropertyChanged += OnWindowPropertyChanged;
        Opened += (_, _) => { Loc.Apply(this); UpdateLanguageButtons(); ApplyScale(); Refresh(); };
        Closing += OnWindowClosing;
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        _loading = false;
        Refresh();
    }

    private void OnServiceChanged() => Dispatcher.UIThread.Post(Refresh);

    private void OnThemeApplied(ThemePalette palette) => Dispatcher.UIThread.Post(() =>
    {
        UpdateThemeButtons();
        UpdateHideIpButton();
        Refresh();
    });

    private void OnLanguageChanged() => Dispatcher.UIThread.Post(() =>
    {
        Loc.Apply(this);
        UpdateLanguageButtons();
        UpdateThemeButtons();
        PopulateRoleCombo(StatusService.Current.Config);
        UpdateHideIpButton();
        ApplySecrets();
        UpdateHoldLabel();
        var newDefault = Localization.T("test.default");
        if (TestMessageBox.Text == _lastDefaultMessage) TestMessageBox.Text = newDefault;
        _lastDefaultMessage = newDefault;
        Refresh();
    });

    private void OnLanguageClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string code }) return;
        if (!Localization.SetLanguage(code)) return;
        var cfg = StatusService.Current.Config;
        cfg.Language = Localization.Language;
        cfg.Save();
    }

    private void UpdateLanguageButtons()
    {
        var current = Localization.Language;
        foreach (var (button, code) in new[]
                 {
                     (LangRuButton, "ru"), (LangEnButton, "en"), (LangZhButton, "zh")
                 })
        {
            button.Classes.Set("active", string.Equals(code, current, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowStateProperty)
        {
        MaximizeGlyph.Data = StreamGeometry.Parse(
            WindowState == WindowState.Maximized ? "M9 9h10v10H9z M5 15V5h10" : "M5 5h14v14H5z");
        }
    }

    /// <summary>Пересчитать масштаб после смены шрифта/зума в окне настроек.</summary>
    public void ApplyScale()
    {
        var cfg = StatusService.Current.Config;
        // Типографика живёт в динамических ресурсах FlFont* от FontSize/20;
        // LayoutTransform здесь — только геометрический масштаб Zoom.
        UiTypography.Apply(cfg.FontSize);
        var zoom = cfg.UiZoom;
        ScaleHost.LayoutTransform = Math.Abs(zoom - 1.0) < 0.001
            ? null
            : new ScaleTransform(zoom, zoom);
    }

    private void LoadConfigIntoForm()
    {
        var cfg = StatusService.Current.Config;
        cfg.NormalizeReceiverAddresses();
        RebuildReceiverRows(cfg);
        SourceUrlBox.Text = cfg.SourceUrl;
        TrustedBox.Text = cfg.TrustedNetwork;
        IntervalBox.Text = cfg.IntervalSec.ToString();
        MachineBox.Text = cfg.Machine;
        PopulateRoleCombo(cfg);
        _lastDefaultMessage = Localization.T("test.default");
        TestMessageBox.Text = _lastDefaultMessage;
        HoldSlider.Value = Math.Clamp(cfg.NotifyHoldSec, 0, 10);
        UpdateHoldLabel();
        ApplySecrets();
    }

    /// <summary>Показать таблицу адресов: место, IP/имя и порт. Старый одиночный
    /// адрес уже превращён AppConfig в первую строку и потому ничего не теряется.</summary>
    private void RebuildReceiverRows(AppConfig cfg)
    {
        ReceiverRowsPanel.Children.Clear();
        _receiverAddressRows.Clear();
        var addresses = cfg.ReceiverAddresses;
        if (addresses.Count == 0)
        {
            // Пустая таблица всегда начинается с одной готовой строки для ввода.
            AddReceiverRow(new ReceiverAddress { Url = "", Enabled = true });
            return;
        }
        foreach (var address in addresses) AddReceiverRow(address);
    }

    private ReceiverAddressEditor AddReceiverRow(ReceiverAddress address)
    {
        var (host, port) = SplitReceiverAddress(address.Url);
        var placeBox = new TextBox
        {
            Text = address.Place ?? "",
            MaxLength = 80,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        Loc.SetPlaceholder(placeBox, "source.receiver_place_ph");
        var hostBox = new TextBox
        {
            Text = host,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        Loc.SetPlaceholder(hostBox, "source.receiver_host_ph");
        var portBox = new TextBox
        {
            Text = port,
            MaxLength = 5,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        Loc.SetPlaceholder(portBox, "source.receiver_port_ph");
        var enabledBox = new CheckBox
        {
            IsChecked = address.Enabled,
            IsThreeState = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Loc.SetTip(enabledBox, "source.receiver_enabled_tip");

        var row = new ReceiverAddressEditor
        {
            PlaceBox = placeBox,
            HostBox = hostBox,
            PortBox = portBox,
            EnabledBox = enabledBox
        };
        var removeButton = new Button { Content = "×", Tag = row };
        removeButton.Classes.Add("tool");
        removeButton.Classes.Add("addrRemove");
        removeButton.Click += OnRemoveReceiverClick;
        Loc.SetTip(removeButton, "source.remove_receiver_tip");

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("2*,3*,90,88,42"),
            ColumnSpacing = 8
        };
        Grid.SetColumn(placeBox, 0);
        Grid.SetColumn(hostBox, 1);
        Grid.SetColumn(portBox, 2);
        Grid.SetColumn(enabledBox, 3);
        Grid.SetColumn(removeButton, 4);
        grid.Children.Add(placeBox);
        grid.Children.Add(hostBox);
        grid.Children.Add(portBox);
        grid.Children.Add(enabledBox);
        grid.Children.Add(removeButton);
        row.Root = grid;
        _receiverAddressRows.Add(row);
        ReceiverRowsPanel.Children.Add(grid);
        // Локализуем новую строку сразу; при смене языка Loc.Apply обновит её снова.
        Loc.Apply(this);
        return row;
    }

    private void OnAddReceiverClick(object? sender, RoutedEventArgs e)
    {
        var row = AddReceiverRow(new ReceiverAddress { Url = "", Enabled = true });
        row.PlaceBox.Focus();
    }

    private void OnRemoveReceiverClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ReceiverAddressEditor row }) return;
        _receiverAddressRows.Remove(row);
        ReceiverRowsPanel.Children.Remove(row.Root);
    }

    /// <summary>Показать сохранённый адрес приёмника в трёх понятных частях:
    /// фиксированный http://, отдельное поле IP/хоста и отдельное поле порта.</summary>
    private static (string Host, string Port) SplitReceiverAddress(string? raw)
    {
        var text = (raw ?? "").Trim();
        if (text.Length == 0)
        {
            return ("", "48850");
        }

        var url = text.Contains("://", StringComparison.Ordinal) ? text : "http://" + text;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
        {
            // Нестандартная запись: не теряем её молча, показываем как есть в поле IP.
            return (text, "48850");
        }

        var authority = url[(url.IndexOf("://", StringComparison.Ordinal) + 3)..].Split('/', '?', '#')[0];
        var colon = authority.LastIndexOf(':');
        var port = colon > 0 && int.TryParse(authority[(colon + 1)..], out var parsed) && parsed is >= 1 and <= 65535
            ? parsed.ToString()
            : "48850";
        return (uri.Host, port);
    }

    /// <summary>Собрать адрес для StatusService из трёх частей. Пользователь вводит
    /// только IP/имя и порт; схему http:// программа добавляет сама. В поле IP
    /// на всякий случай понимаем и вставленный целиком старый формат URL.</summary>
    private static string ReceiverUrlFromFields(ReceiverAddressEditor row)
    {
        var host = (row.HostBox.Text ?? "").Trim();
        var portText = (row.PortBox.Text ?? "").Trim();
        if (host.Length == 0) return "";

        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) host = host[7..];
        else if (host.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) host = host[8..];
        host = host.Split('/', '?', '#')[0].Trim();
        int port = int.TryParse(portText, out var value) && value is >= 1 and <= 65535 ? value : 48850;

        // Если вставили старый формат «IP:порт» целиком в поле IP — разделим сами.
        var colon = host.LastIndexOf(':');
        if (colon > 0 && host.IndexOf(':') == colon &&
            int.TryParse(host[(colon + 1)..], out var embedded) && embedded is >= 1 and <= 65535)
        {
            host = host[..colon];
            if (portText.Length == 0) port = embedded;
        }

        return host.Length == 0 ? "" : "http://" + host + ":" + port;
    }

    /// <summary>Прочитать таблицу адресов из полей формы. Пустые строки не сохраняются;
    /// выключенные строки остаются в таблице, чтобы их можно было включить позже.</summary>
    private List<ReceiverAddress> CollectReceiverAddresses()
    {
        var list = new List<ReceiverAddress>();
        foreach (var row in _receiverAddressRows)
        {
            var url = ReceiverUrlFromFields(row);
            if (url.Length == 0) continue;
            list.Add(new ReceiverAddress
            {
                Place = (row.PlaceBox.Text ?? "").Trim(),
                Url = url,
                Enabled = row.EnabledBox.IsChecked == true
            });
        }
        return list;
    }

    private void UpdateHoldLabel()
    {
        var sec = (int)Math.Round(HoldSlider.Value);
        HoldValueText.Text = sec <= 0 ? Localization.T("hold.instant") : Localization.F("hold.sec_fmt", sec);
    }

    /// <summary>Прочитать форму в config.json и сразу применить (как сохранение настроек).</summary>
    private void ApplyConfig(bool verifyReceiverAfterSave = false)
    {
        var cfg = StatusService.Current.Config;
        cfg.ReceiverAddresses = CollectReceiverAddresses();
        cfg.NormalizeReceiverAddresses();
        cfg.SourceUrl = (SourceUrlBox.Text ?? "").Trim();
        cfg.TrustedNetwork = (TrustedBox.Text ?? "").Trim();
        cfg.Machine = (MachineBox.Text ?? "").Trim();
        cfg.IntervalSec = int.TryParse((IntervalBox.Text ?? "").Trim(), out var sec) ? Math.Clamp(sec, 1, 600) : 5;
        cfg.NotifyHoldSec = Math.Clamp((int)Math.Round(HoldSlider.Value), 0, 10);
        cfg.Save();

        RebuildReceiverRows(cfg);
        ApplySecrets();
        IntervalBox.Text = cfg.IntervalSec.ToString();
        PopulateRoleCombo(cfg);
        UpdateHoldLabel();
        StatusService.Current.Start(cfg);
        Say(cfg.Mode == "receiver" ? Localization.T("settings.saved_receiver")
            : Localization.F("settings.saved_source_fmt", cfg.IntervalSec));
        Refresh();

        // Понятный сценарий для новичка: только что введённый адрес сразу
        // попадает в журнал, затем выполняется ровно одна проверочная отправка.
        // Автоматические тики и простое переключение роли тест не запускают.
        if (verifyReceiverAfterSave && cfg.Mode == "source")
        {
            var enabled = cfg.ReceiverAddresses.Where(a => a.Enabled && !string.IsNullOrWhiteSpace(a.Url))
                .Select(a => a.Url).ToList();
            if (enabled.Count == 0)
            {
                var missing = Localization.T("source.address_missing");
                Say(missing);
                SetResult(missing, error: true);
                return;
            }

            Say(Localization.F("source.address_saved_fmt", string.Join(", ", enabled)));
            SendTestMessageNow();
        }
    }

    private void SetMode(string mode)
    {
        if (_loading) return;
        var cfg = StatusService.Current.Config;
        cfg.Mode = mode == "receiver" ? "receiver" : "source";
        ApplyConfig();
    }

    /// <summary>Один крупный ComboBox роли вместо двух кнопок. Показывает только
    /// активный режим и имя этого места: «Источник · Работа» / «Приёмник · Дом».</summary>
    private void PopulateRoleCombo(AppConfig cfg)
    {
        _syncingRoleCombo = true;
        try
        {
            var place = (cfg.Machine ?? "").Trim();
            string Label(string key)
            {
                var role = Localization.T(key);
                return place.Length > 0 ? role + " · " + place : role;
            }
            // Обновляем подписи на месте: Clear() внутри SelectionChanged сбрасывает
            // выбранное значение и показывает пустой ComboBox.
            if (RoleCombo.ItemCount == 2 &&
                RoleCombo.Items[0] is ComboBoxItem sourceItem && RoleCombo.Items[1] is ComboBoxItem receiverItem)
            {
                sourceItem.Content = Label("role.source");
                receiverItem.Content = Label("role.receiver");
            }
            else
            {
                RoleCombo.Items.Clear();
                RoleCombo.Items.Add(new ComboBoxItem { Content = Label("role.source"), Tag = "source", FontWeight = FontWeight.SemiBold });
                RoleCombo.Items.Add(new ComboBoxItem { Content = Label("role.receiver"), Tag = "receiver", FontWeight = FontWeight.SemiBold });
            }
            RoleCombo.SelectedIndex = cfg.Mode == "receiver" ? 1 : 0;
            _roleComboPlace = cfg.Machine ?? "";
            _roleComboLanguage = Localization.Language;
        }
        finally
        {
            _syncingRoleCombo = false;
        }
    }

    private void OnRoleSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading || _syncingRoleCombo) return;
        var mode = RoleCombo.SelectedIndex == 1 ? "receiver" : "source";
        if (mode == StatusService.Current.Config.Mode) return;
        SetMode(mode);
    }

    private void OnApplyClick(object? sender, RoutedEventArgs e) => ApplyConfig(verifyReceiverAfterSave: true);

    private void OnThemeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string id }) return;
        var cfg = StatusService.Current.Config;
        cfg.Theme = ThemeManager.Resolve(id).Id;
        cfg.Save();
        ThemeManager.Apply(ThemeManager.Resolve(cfg.Theme));
        UpdateThemeButtons();
    }

    private void UpdateThemeButtons()
    {
        var current = ThemeManager.Current.Id;
        foreach (var (button, id) in new[]
                 {
                     (ThemeLumaButton, "luma-1"), (ThemeVectraButton, "vectra-9"), (ThemeKiberButton, "kiber-7")
                 })
        {
            var palette = ThemeManager.Resolve(id);
            button.Content = palette.DisplayName.Length > 0 ? palette.DisplayName : id.ToUpperInvariant();
            button.Classes.Set("active", string.Equals(palette.Id, current, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void OnHideIpClick(object? sender, RoutedEventArgs e)
    {
        var cfg = StatusService.Current.Config;
        cfg.HideIp = !cfg.HideIp;
        cfg.Save();
        UpdateHideIpButton();
        ApplySecrets();
        Refresh();
    }

    /// <summary>Окно настроек поменяло «скрывать адреса» — обновить форму и журнал.</summary>
    public void RefreshHideIp()
    {
        UpdateHideIpButton();
        ApplySecrets();
        Refresh();
        _settingsWindow?.RefreshSensitiveValues();
    }

    private void UpdateHideIpButton()
    {
        var hidden = StatusService.Current.Config.HideIp;
        HideIpButton.Classes.Set("active", hidden);
        PrivacyGlyph.Data = StandardPrivacyIcons.Geometry(hidden);
        PrivacyGlyph.Stroke = Application.Current?.Resources[hidden ? "FlAccentBrush" : "FlHeaderTextBrush"] as IBrush ?? Brushes.Transparent;
        ToolTip.SetTip(HideIpButton, Localization.T(hidden ? "header.hide_ip_tip_on" : "header.hide_ip_tip_off"));
    }

    /// <summary>Поля с адресами: скрыты — звёздочки и только чтение; показаны — можно править.</summary>
    private void ApplySecrets()
    {
        var hidden = StatusService.Current.Config.HideIp;
        foreach (var box in new[] { SourceUrlBox, TrustedBox })
        {
            box.PasswordChar = hidden ? '*' : '\0';
            box.IsReadOnly = hidden;
            ToolTip.SetTip(box, hidden
                ? Localization.T("header.hide_ip_tip_on")
                : Localization.T("header.hide_ip_tip_off"));
        }
        // Поля таблицы адресов приёмника: имена мест остаются видимыми,
        // IP/имя и порт при «скрывать адреса» превращаются в звёздочки.
        foreach (var row in _receiverAddressRows)
        {
            foreach (var box in new[] { row.HostBox, row.PortBox })
            {
                box.PasswordChar = hidden ? '*' : '\0';
                box.IsReadOnly = hidden;
                ToolTip.SetTip(box, hidden
                    ? Localization.T("header.hide_ip_tip_on")
                    : Localization.T("header.hide_ip_tip_off"));
            }
        }
    }

    private string Mask(string text)
    {
        if (!StatusService.Current.Config.HideIp || string.IsNullOrEmpty(text)) return text;
        return SecretIp.Replace(SecretUrl.Replace(text, "********"), "********");
    }

    private void ShowToast(string title, string detail, string accent)
    {
        var s = StatusService.Current.Snapshot();
        var code = AgentStatus.Normalize(s.State);
        var provider = (s.Provider ?? "").Trim();
        var model = (s.Model ?? "").Trim();
        var channel = provider.Length > 0 && model.Length > 0
            ? provider + " - " + model
            : provider.Length > 0 ? provider : model.Length > 0 ? model : "—";
        // Всегда одна строка: слева только состояние, справа провайдер и модель.
        // Текст события (если он есть) остаётся в подсказке и в основном окне.
        _toast.ShowStatus(AgentStatus.Label(code), channel, code == "working", string.IsNullOrWhiteSpace(title) ? detail : title + (string.IsNullOrWhiteSpace(detail) ? "" : " · " + detail));
    }

    private void OnSendNowClick(object? sender, RoutedEventArgs e)
    {
        if (StatusService.Current.Config.Mode == "receiver")
        {
            Say(Localization.T("source.receiver_only"));
            return;
        }

        SendTestMessageNow();
    }

    /// <summary>Одна проверочная отправка текущего текста сообщения. Общий путь
    /// для кнопки «Отправить сообщение» и автоматической проверки после сохранения.</summary>
    private void SendTestMessageNow()
    {
        var message = (TestMessageBox.Text ?? "").Trim();
        if (message.Length == 0)
        {
            message = Localization.T("test.default");
            TestMessageBox.Text = message;
        }

        // В журнале видно точный текст, который уходит на приёмник.
        Say(Localization.F("source.send_started_fmt", message));
        SendResultText.Text = Localization.F("source.send_started_fmt", message);
        SendResultText.Classes.Set("ok", false);
        SendResultText.Classes.Set("error", false);

        Task.Run(() => StatusService.Current.SendNow(true, message)).ContinueWith(task =>
            Dispatcher.UIThread.Post(() =>
            {
                if (task.IsFaulted)
                {
                    var error = task.Exception?.GetBaseException().Message ?? Localization.T("common.unknown_error");
                    SetResult(Localization.F("source.not_sent_simple_fmt", error), error: true);
                    Say(Localization.F("source.not_sent_simple_fmt", error));
                    return;
                }

                var note = task.Result;
                var stamp = DateTime.Now.ToString("HH:mm:ss");
                if (note.StartsWith("ok", StringComparison.Ordinal))
                {
                    var who = note.Length > 3 ? Localization.F("source.accepted_fmt", note[3..]) : "";
                    var text = Localization.F("source.send_ok_fmt", stamp, who);
                    SetResult(text, ok: true);
                    ShowToast(Localization.T("toast.send_ok_title"), text, "#22C55E");
                    Say(text);
                }
                else
                {
                    var text = Localization.F("source.not_sent_fmt", stamp, note);
                    SetResult(text, error: true);
                    ShowToast(Localization.T("toast.send_fail_title"), text, "#EF4444");
                    Say(text);
                }
            }));
    }

    private void SetResult(string text, bool ok = false, bool error = false)
    {
        SendResultText.Text = text;
        SendResultText.Classes.Set("ok", ok);
        SendResultText.Classes.Set("error", error);
    }

    private void OnCheckPingClick(object? sender, RoutedEventArgs e)
    {
        var url = StatusService.Current.PeerUrl();
        if (string.IsNullOrWhiteSpace(url))
        {
            Say(Localization.T("ping.need_peer"));
            return;
        }

        var port = StatusService.Current.Config.Port;
        Say(Localization.F("ping.checking_fmt", url));
        Task.Run(() => NetCheck.Check(url, port)).ContinueWith(task =>
            Dispatcher.UIThread.Post(() => Say(task.IsFaulted
                ? Localization.F("ping.failed_fmt", task.Exception?.GetBaseException().Message ?? "")
                : task.Result)));
    }

    private void OnSendExternalIpClick(object? sender, RoutedEventArgs e)
    {
        if (StatusService.Current.Config.Mode != "receiver")
        {
            Say(Localization.T("ip.receiver_only"));
            return;
        }

        Say(Localization.T("ip.learning"));
        Task.Run(() =>
        {
            var ip = NetScan.ExternalIp();
            if (ip.Length == 0) return Localization.T("ip.learn_failed");

            var result = StatusService.Current.ReportExternalIp(ip);
            return result == "ok"
                ? Localization.F("ip.sent_fmt", ip)
                : Localization.F("ip.not_delivered_fmt", ip, result);
        }).ContinueWith(task =>
            Dispatcher.UIThread.Post(() => Say(task.IsFaulted
                ? Localization.F("ip.error_fmt", task.Exception?.GetBaseException().Message ?? "")
            : task.Result)));
    }

    /// <summary>
    /// Приёмник: сама записывает адрес реально стучавшегося источника в доверенную
    /// сеть, убирает ошибочный self-URL и ждёт первую весть для проверочного сообщения.
    /// </summary>
    private void OnAutoSetupClick(object? sender, RoutedEventArgs e)
    {
        var text = StatusService.Current.AutoConfigureReceiver();
        LoadConfigIntoForm();
        Refresh();
        Say(text);
    }

    private async void OnOpenPortClick(object? sender, RoutedEventArgs e)
    {
        var port = StatusService.Current.Config.Port;
        FirewallStatusText.Text = Localization.F("firewall.opening_fmt", port);
        var text = await Firewall.AllowPortAsync(port);
        FirewallStatusText.Text = text;
        Say(text);
    }

    private async void OnAllowProgramClick(object? sender, RoutedEventArgs e)
    {
        var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.exe");
        FirewallStatusText.Text = Localization.T("firewall.allowing");
        var text = await Firewall.AllowExeAsync(exe);
        FirewallStatusText.Text = text;
        Say(text);
    }

    private void OnUpdateClick(object? sender, RoutedEventArgs e)
    {
        Say(Localization.T("source.update_checking"));
        UpdateService.Start(silent: false);
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e) => ShowSettings();

    /// <summary>Отдельное немодальное окно настроек — как в SiaPLC-Flasher.</summary>
    public void ShowSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        var window = new SettingsWindow(this);
        _settingsWindow = window;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_settingsWindow, window)) _settingsWindow = null;
        };
        window.Show();
        window.Activate();
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => WindowChrome.ToggleMaximize(this);

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnOpenSiteClick(object? sender, RoutedEventArgs e) => OpenUrl("https://siaplc.ru");
    private void OnOpenAuthorClick(object? sender, RoutedEventArgs e) => OpenUrl("https://vk.ru/siaplc");

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* ссылка не критична для работы */ }
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            _settingsWindow?.Hide();
            Hide();
            ShowInTaskbar = false;
            Say(Localization.T("tray.hidden_log"));
            return;
        }

        _timer.Stop();
        StatusService.Current.Changed -= OnServiceChanged;
        ThemeManager.ThemeApplied -= OnThemeApplied;
        Localization.LanguageChanged -= OnLanguageChanged;
    }

    public void AllowClose()
    {
        _allowClose = true;
        _settingsWindow?.Close();
    }

    /// <summary>Один кадр статуса: только «Работает» / «Не работает» + тема, роли и журнал.</summary>
    private void Refresh()
    {
        if (_loading) return;

        var s = StatusService.Current.Snapshot();
        var code = AgentStatus.Normalize(s.State);
        var working = code == "working";
        var title = AgentStatus.Label(code);
        var color = AgentStatus.Color(code);
        var holdPending = s.Mode == "source" && s.HoldPending;
        var badge = AgentChannel.Badge(code, s.Provider, s.Model, s.ProgramId, s.ProgramLabel);

        if (_shownMode != s.Mode)
        {
            _shownMode = s.Mode;
            Program.Log(Localization.T(s.Mode == "receiver" ? "log.role_receiver_fmt" : "log.role_source_fmt"));
        }

        StatusText.Text = title;
        StatusText.Classes.Set("working", working);
        ChannelBadgeLine.Text = badge.Text;
        ChannelBadge.Background = new SolidColorBrush(Color.Parse(badge.Background));
        ChannelBadge.BorderBrush = new SolidColorBrush(Color.Parse(badge.Foreground));
        // В покое — основной текст темы (тёмный, контрастный), в работе — цвет канала.
        var badgeForeground = new SolidColorBrush(Color.Parse(
            badge.Kind == AgentChannelKind.Idle ? ThemeManager.Current.Text : badge.Foreground));
        ChannelBadgeLine.Foreground = badgeForeground;
        ToolTip.SetTip(ChannelBadge, badge.Hint);

        var cfgNow = StatusService.Current.Config;
        if (_roleComboPlace != (cfgNow.Machine ?? "") || _roleComboLanguage != Localization.Language)
            PopulateRoleCombo(cfgNow);
        var wantedRoleIndex = s.Mode == "receiver" ? 1 : 0;
        if (RoleCombo.SelectedIndex != wantedRoleIndex)
        {
            _syncingRoleCombo = true;
            try { RoleCombo.SelectedIndex = wantedRoleIndex; }
            finally { _syncingRoleCombo = false; }
        }
        SourcePanel.IsVisible = s.Mode == "source";
        ReceiverPanel.IsVisible = s.Mode == "receiver";
        ModeCaption.Text = Localization.T(s.Mode == "receiver" ? "mode.receiver_caption" : "mode.source_caption");
        HeaderSubtitleText.Text = Localization.T(s.Mode == "receiver" ? "app.subtitle_receiver" : "app.subtitle_source");
        var header = Localization.T("app.name") + " · "
                     + Localization.T(s.Mode == "receiver" ? "role.receiver" : "role.source");
        if (Title != header) Title = header;
        FooterStateText.Text = Localization.T(s.Mode == "receiver" ? "footer.state_receiver" : "footer.state_source");

        // Плашка — только при переходе в работу или при завершении хода, после таймера стабильности.
        var toastKey = s.Mode + "|" + code;
        if (_lastToastKey is null)
        {
            _lastToastKey = toastKey;
        }
        else if (_lastToastKey != toastKey)
        {
            if (AgentStatus.IsNotifyState(code))
            {
                if (!holdPending)
                {
                    _lastToastKey = toastKey;
                    ShowToast(title, "", color);
                }
            }
            else
            {
                _lastToastKey = toastKey;
            }
        }

        // Тестовое сообщение приёмник показывает дословно — отдельной карточкой и плашкой,
        // независимо от того, что источник сейчас «Не работает».
        var showTestMessage = s.Mode == "receiver" && !string.IsNullOrWhiteSpace(s.TestText);
        TestMessageCard.IsVisible = showTestMessage;
        if (showTestMessage)
        {
            TestMessageText.Text = s.TestText;
            TestMessageMeta.Text = Localization.F("message.meta_fmt", s.FromMachine,
                s.LastTest.ToString("HH:mm:ss"), title);
        }

        if (s.LastTest != DateTime.MinValue && s.LastTest != _lastTestSeen)
        {
            _lastTestSeen = s.LastTest;
            if (s.Mode == "receiver")
            {
                var testText = string.IsNullOrWhiteSpace(s.TestText) ? title : s.TestText;
                ShowToast(testText,
                    s.FromMachine + " · " + s.LastTest.ToString("HH:mm:ss"), color);
                Say(Localization.F("log.received_fmt", s.FromMachine, testText));
            }
        }

        if (_iconColor != color && App.ApplyStatusIcon is not null)
        {
            _iconColor = color;
            App.ApplyStatusIcon(StatusIcon.Create(color));
        }
        App.ApplyStatusText?.Invoke(title);

        LogBox.Text = Mask(string.Join(Environment.NewLine, _lines));
    }

    private void Say(string line)
    {
        var role = Localization.T(StatusService.Current.Config.Mode == "receiver" ? "log.role_receiver" : "log.role_source");
        _lines.Insert(0, "[" + DateTime.Now.ToString("HH:mm:ss") + "] [" + role + "] " + line);
        if (_lines.Count > 200) _lines.RemoveAt(_lines.Count - 1);
        LogBox.Text = Mask(string.Join(Environment.NewLine, _lines));
        Program.Log("[" + role + "] " + line);
    }

    private void OnClearLogClick(object? sender, RoutedEventArgs e)
    {
        _lines.Clear();
        LogBox.Text = "";
        Say(Localization.T("log.cleared"));
    }
}
