/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SiaAIStatus.Services;
using SiaAIStatus.Views;

namespace SiaAIStatus;

public partial class App : Application
{
    private TrayIcon? _tray;
    private MainWindow? _window;
    private readonly DateTime _startedAt = DateTime.UtcNow;

    public static IAppLogger? Logger { get; private set; }
    public static bool IsExiting { get; private set; }

    /// <summary>Обновить значок окна и трея (цвет статуса). Вызывает окно при смене статуса.</summary>
    public static Action<WindowIcon?>? ApplyStatusIcon;

    /// <summary>Обновить подсказку в трее единственными словами состояния: «Работает» / «Не работает».</summary>
    public static Action<string>? ApplyStatusText;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }

        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Logger = new StatusLogger();

        // Внешний вид и язык — по стандарту SiaPLC-Flasher: themes/*.json и lang/*.json.
        var cfg = AppConfig.Load();
        try
        {
            Localization.Load(Path.Combine(AppContext.BaseDirectory, "lang"), cfg.Language, Logger);
            cfg.Language = Localization.Language;
            var catalog = ThemeCatalog.Load(Path.Combine(AppContext.BaseDirectory, "themes"), Logger);
            ThemeManager.Initialize(catalog);
            ThemeManager.Apply(ThemeManager.Resolve(cfg.Theme));
            UiTypography.Apply(cfg.FontSize);
        }
        catch (Exception ex)
        {
            Logger.Warn("темы/язык не загружены: " + ex.Message);
        }

        // Настройки связи читаем один раз и отдаём службе ДО окна.
        StatusService.Current.Start(cfg);

        _window = new MainWindow();
        _window.Icon = StatusIcon.Create("#64748B");
        desktop.MainWindow = null;

        ApplyStatusIcon = icon =>
        {
            if (icon is null) return;
            if (_window is not null) _window.Icon = icon;
            if (_tray is null) return;

            _tray.Icon = icon;
            // Windows кэширует значок по GUID: снимаем и ставим заново.
            try
            {
                _tray.IsVisible = false;
                _tray.IsVisible = true;
            }
            catch { }
        };

        ApplyStatusText = label =>
        {
            if (_tray is not null) _tray.ToolTipText = "SiaAI-Status — " + label;
        };

        var menu = new NativeMenu();
        var open = new NativeMenuItem(Localization.T("tray.open"));
        open.Click += (_, _) => ShowMainWindow();
        menu.Add(open);
        menu.Add(new NativeMenuItemSeparator());
        var exit = new NativeMenuItem(Localization.T("tray.exit"));
        exit.Click += (_, _) => ExitApplication();
        menu.Add(exit);

        _tray = new TrayIcon
        {
            Icon = StatusIcon.Create("#64748B"),
            ToolTipText = Localization.T("app.name"),
            IsVisible = true,
            Menu = menu
        };
        _tray.Clicked += (_, _) =>
        {
            if ((DateTime.UtcNow - _startedAt).TotalSeconds < 3) return;
            ShowMainWindow();
        };

        var icons = new TrayIcons();
        TrayIcon.SetIcons(this, icons);
        icons.Add(_tray);

        // Сервер и слежение стартуют до показа окна: статус живёт и в трее.
        ApiServer.Start(cfg.Port, ShowMainWindow);

        desktop.Exit += (_, _) =>
        {
            StatusService.Current.Stop();
            _tray?.Dispose();
            _tray = null;
        };

        if (!cfg.StartInTray)
        {
            ShowMainWindow();
        }
        else
        {
            _window.ShowInTaskbar = false;
        }

        // Тихая проверка обновления через 8 секунд после старта — как в SiaPLC-Flasher.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            UpdateService.Start(silent: true, Logger);
        };
        timer.Start();

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Показать окно первой копии, при необходимости развёрнутым, и передать фокус.</summary>
    public void ShowMainWindow()
    {
        if (_window is null) return;

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
            d.MainWindow = _window;

        _window.ShowInTaskbar = true;
        if (!_window.IsVisible) _window.Show();
        _window.WindowState = StatusService.Current.Config.OpenMaximized ? WindowState.Maximized : WindowState.Normal;
        _window.Activate();
        _window.Focus();
    }

    /// <summary>Открыть отдельное окно настроек (кнопка-шестерёнка или /api/settings).</summary>
    public void ShowSettingsWindow()
    {
        _window?.ShowSettings();
    }

    /// <summary>Применить тему/масштаб/скрытие адресов после изменения конфигурации через API или настройки.</summary>
    public void ApplyAppearanceFromConfig()
    {
        var cfg = StatusService.Current.Config;
        ThemeManager.Apply(ThemeManager.Resolve(cfg.Theme));
        _window?.ApplyScale();
        _window?.RefreshHideIp();
    }

    public static void ExitApplication()
    {
        IsExiting = true;
        StatusService.Current.Stop();
        if (Application.Current is App app) app._window?.AllowClose();
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }
}
