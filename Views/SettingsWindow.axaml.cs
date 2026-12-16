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
    private readonly MainWindow _owner;
    private bool _loading = true;

    public SettingsWindow(MainWindow owner)
    {
        InitializeComponent();
        WindowChrome.ApplyWorkAreaFit(this, 940, 880, 760, 620);
        WindowChrome.AttachDrag(this, TitleBar);
        _owner = owner;

        var cfg = StatusService.Current.Config;
        UpdateStatusText.Text = Localization.T("settings.update_note");
        ThemeText.Text = ThemeManager.Current.DisplayName;
        ApiText.Text = "http://127.0.0.1:" + cfg.Port + "/api/state";
        ConfigPathText.Text = AppConfig.PathFile;
        LogPathText.Text = Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.log");
        AboutVersionText.Text = "v" + AppInfo.Version;

        FontSlider.Value = cfg.FontSize;
        ZoomSlider.Value = cfg.Zoom;
        StartInTrayCheck.IsChecked = cfg.StartInTray;
        OpenMaximizedCheck.IsChecked = cfg.OpenMaximized;
        HideIpCheck.IsChecked = cfg.HideIp;
        UpdateLabels();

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
        var scale = StatusService.Current.Config.UiScale;
        SettingsScaleHost.LayoutTransform = Math.Abs(scale - 1.0) < 0.001
            ? null
            : new ScaleTransform(scale, scale);
    }

    private void UpdateLabels()
    {
        var cfg = StatusService.Current.Config;
        FontValueText.Text = Localization.F("settings.px_fmt", cfg.FontSize);
        ZoomValueText.Text = Localization.F("settings.percent_fmt", Math.Round(cfg.Zoom * 100));
        ScaleValueText.Text = Localization.F("settings.scale_effective_fmt", Math.Round(cfg.UiScale * 100));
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
