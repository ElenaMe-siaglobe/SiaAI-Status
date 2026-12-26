/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using SiaAIStatus.Controls;
using SiaAIStatus.Models;
using SiaAIStatus.Services;

namespace SiaAIStatus.Views;

/// <summary>Отдельное немодальное окно настроек по стандарту SiaPLC-Flasher:
/// карточки «Общее», «Оформление», «Трей и окно», «О программе» без вкладок.</summary>
public partial class SettingsWindow : Window
{
    private const string MaskedValue = "••••••••••••";
    private const double TitleBarHeight = 56;
    private readonly MainWindow _owner;
    private readonly string _apiAddress;
    private readonly double _heightAtScaleOne;
    private bool _loading = true;

    public SettingsWindow(MainWindow owner)
    {
        InitializeComponent();
        WindowChrome.ApplyWorkAreaFit(this, 940, 760, 760, 600);
        _heightAtScaleOne = Height;
        WindowChrome.AttachDrag(this, TitleBar);
        _owner = owner;

        var cfg = StatusService.Current.Config;
        UpdateStatusText.Text = Localization.T("settings.update_note");
        ThemeText.Text = ThemeManager.Current.DisplayName;
        _apiAddress = "http://127.0.0.1:" + cfg.Port + "/api/state";
        AboutVersionText.Text = "v" + AppInfo.Version;

        FontSlider.Value = cfg.FontSize;
        ZoomSlider.Value = cfg.Zoom;
        StartInTrayCheck.IsChecked = cfg.StartInTray;
        OpenMaximizedCheck.IsChecked = cfg.OpenMaximized;
        HideIpCheck.IsChecked = cfg.HideIp;
        UpdateLabels();
        RefreshSensitiveValues();

        FontSlider.ValueChanged += (_, _) => OnScaleChanged();
        ZoomSlider.ValueChanged += (_, _) => OnScaleChanged();
        StartInTrayCheck.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty) OnOptionChanged(); };
        OpenMaximizedCheck.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty) OnOptionChanged(); };
        HideIpCheck.PropertyChanged += (_, e) => { if (e.Property == ToggleButton.IsCheckedProperty) OnHideIpChanged(); };
        PropertyChanged += OnWindowPropertyChanged;
        ThemeManager.ThemeApplied += OnThemeApplied;
        Localization.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) =>
        {
            ThemeManager.ThemeApplied -= OnThemeApplied;
            Localization.LanguageChanged -= OnLanguageChanged;
        };
        Opened += (_, _) => { Loc.Apply(this); ApplyScale(); };
        _loading = false;
        ApplyScale();
    }

    private void OnLanguageChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
    {
        Loc.Apply(this);
        UpdateStatusText.Text = Localization.T("settings.update_note");
        UpdateLabels();
    });

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowStateProperty)
            SettingsMaximizeGlyph.Text = WindowState == WindowState.Maximized ? "❐" : "□";
    }

    private void OnThemeApplied(ThemePalette palette)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ThemeText.Text = palette.DisplayName);
    }

    private void ApplyScale()
    {
        var cfg = StatusService.Current.Config;
        UiTypography.Apply(cfg.FontSize);
        var scale = cfg.UiScale;
        var zoom = cfg.UiZoom;
        SettingsScaleHost.LayoutTransform = Math.Abs(zoom - 1.0) < 0.001
            ? null
            : new ScaleTransform(zoom, zoom);

        // UI scale меняет только содержимое ниже заголовка. Высоту окна ведём за ним:
        // при 80% не остаётся вытянутого пустого низа, а на 100–140% форма не вылезает за экран.
        if (WindowState == WindowState.Normal)
        {
            var contentAtScaleOne = Math.Max(0, _heightAtScaleOne - TitleBarHeight);
            var desired = TitleBarHeight + contentAtScaleOne * scale;
            var max = Math.Max(MinHeight, WindowChrome.WorkAreaHeightLimit(this));
            var target = Math.Clamp(desired, MinHeight, max);
            var oldHeight = Height;
            if (Math.Abs(target - oldHeight) > 0.5)
            {
                Height = target;
                // Окно уже на экране (двигаем слайдер): сохраняем вертикальный центр,
                // чтобы при увеличении масштаба низ не уползал вниз за рабочую область.
                if (IsVisible)
                {
                    var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary ?? Screens.All.FirstOrDefault();
                    var scaling = screen?.Scaling is > 0 ? screen.Scaling : 1.0;
                    var shift = (int)Math.Round((target - oldHeight) * scaling / 2.0);
                    Position = new PixelPoint(Position.X, Position.Y - shift);
                }
            }
        }
    }

    private void UpdateLabels()
    {
        var cfg = StatusService.Current.Config;
        FontValueText.Text = Localization.F("settings.px_fmt", cfg.FontSize);
        ZoomValueText.Text = Localization.F("settings.percent_fmt", Math.Round(cfg.Zoom * 100));
    }

    private void OnScaleChanged()
    {
        if (_loading) return;
        var cfg = StatusService.Current.Config;
        cfg.FontSize = Math.Clamp((int)Math.Round(FontSlider.Value), 14, 32);
        cfg.Zoom = Math.Clamp(Math.Round(ZoomSlider.Value / 0.05) * 0.05, 0.8, 1.4);
        cfg.Save();
        UpdateLabels();
        _owner.ApplyScale();
        ApplyScale();
    }

    private void OnOptionChanged()
    {
        if (_loading) return;
        var cfg = StatusService.Current.Config;
        cfg.StartInTray = StartInTrayCheck.IsChecked == true;
        cfg.OpenMaximized = OpenMaximizedCheck.IsChecked == true;
        cfg.Save();
    }

    private void OnHideIpChanged()
    {
        if (_loading) return;
        var cfg = StatusService.Current.Config;
        cfg.HideIp = HideIpCheck.IsChecked == true;
        cfg.Save();
        _owner.RefreshHideIp();
        RefreshSensitiveValues();
    }

    /// <summary>Как в SiaUpdater: скрытые пути и адрес показываем точками, открытый конфиг — полностью.</summary>
    public void RefreshSensitiveValues()
    {
        var hide = StatusService.Current.Config.HideIp;
        if ((HideIpCheck.IsChecked == true) != hide)
        {
            var wasLoading = _loading;
            _loading = true;
            HideIpCheck.IsChecked = hide;
            _loading = wasLoading;
        }
        ApiText.Text = hide ? MaskedValue : _apiAddress;
        ConfigPathText.Text = hide ? MaskedValue : AppConfig.PathFile;
        LogPathText.Text = hide ? MaskedValue : Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.log");
    }

    private void OnUpdateClick(object? sender, RoutedEventArgs e)
    {
        UpdateStatusText.Text = Localization.T("settings.update_started");
        UpdateService.Start(silent: false);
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
}
