/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SiaAIStatus.Models;
using SiaAIStatus.Services;

namespace SiaAIStatus;

/// Маленькое окно-плашка: выезжает снизу справа, когда статус изменился.
/// Одна строка: слева только «Работает» / «Не работает», справа «Провайдер - Модель».
/// Цвета, шрифт, скругление и толщина рамки берутся из активной темы программы.
/// Живёт отдельно от главного окна, поэтому видно и тогда, когда окно спрятано в трей.
public sealed class StatusToast : Window
{
    private const double ToastWidth = 620;
    private const double ToastHeight = 76;

    private readonly TextBlock _status = new();
    private readonly TextBlock _channel = new();
    private readonly Border _card = new();
    private bool _working;

    private readonly DispatcherTimer _slide = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _hide = new();

    private PixelRect _area;
    private int _targetX;
    private int _targetY;
    private int _currentY;
    private int _step;
    private const int Steps = 14;
    private const int SlidePixels = 120;

    public StatusToast()
    {
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        Topmost = true;
        Width = ToastWidth;
        Height = ToastHeight;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };

        _status.FontWeight = FontWeight.Black;
        _status.TextWrapping = TextWrapping.NoWrap;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        _status.VerticalAlignment = VerticalAlignment.Center;

        _channel.FontWeight = FontWeight.Bold;
        _channel.TextWrapping = TextWrapping.NoWrap;
        _channel.TextTrimming = TextTrimming.CharacterEllipsis;
        _channel.TextAlignment = TextAlignment.Right;
        _channel.HorizontalAlignment = HorizontalAlignment.Right;
        _channel.VerticalAlignment = VerticalAlignment.Center;
        _channel.MaxWidth = 390;
        _channel.Margin = new Thickness(18, 0, 0, 0);

        var row = new DockPanel { LastChildFill = true, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(_channel, Dock.Right);
        row.Children.Add(_channel);
        row.Children.Add(_status);

        _card.Child = row;
        _card.Padding = new Thickness(18, 0, 18, 0);
        _card.BorderThickness = new Thickness(2);
        _card.Background = new SolidColorBrush(Color.Parse("#0F172A"));
        Content = _card;

        ApplyTheme();
        ThemeManager.ThemeApplied += OnThemeApplied;

        _slide.Tick += (_, _) => SlideStep();
        _hide.Tick += (_, _) =>
        {
            _hide.Stop();
            _slide.Start();
        };
    }

    private static Color Parse(string value, string fallback)
    {
        try { return Color.Parse(string.IsNullOrWhiteSpace(value) ? fallback : value); }
        catch { return Color.Parse(fallback); }
    }

    /// <summary>Оформление плашки следует действующей теме, включая её геометрию и шрифт.</summary>
    private void ApplyTheme()
    {
        var theme = ThemeManager.Current;
        // Тост — тоже часть интерфейса: его текст следует той же базе FontSize/20.
        _status.FontSize = UiTypography.Px(24);
        _channel.FontSize = UiTypography.Px(18);
        var semantic = _working ? theme.Green : theme.Alarm;
        var border = Parse(semantic, _working ? "#22C55E" : "#EF4444");
        _status.Foreground = new SolidColorBrush(border);
        _card.BorderBrush = new SolidColorBrush(border);
        _card.Background = new SolidColorBrush(Parse(theme.Panel, "#FFFFFF"));
        _channel.Foreground = new SolidColorBrush(Parse(theme.Text, "#1F2A3A"));
        _card.CornerRadius = new CornerRadius(Math.Max(0, theme.CardRadius));
        _card.BorderThickness = new Thickness(Math.Max(1, theme.CardBorderThickness));
        try
        {
            if (!string.IsNullOrWhiteSpace(theme.UiFont))
            {
                var font = new FontFamily(theme.UiFont);
                _status.FontFamily = font;
                _channel.FontFamily = font;
            }
        }
        catch { }
    }

    private void OnThemeApplied(ThemePalette palette) => ApplyTheme();

    /// <summary>Показать однострочную плашку: состояние слева, провайдер и модель справа.
    /// Подробности, если они есть, остаются в подсказке и не раздувают окно.</summary>
    public void ShowStatus(string status, string channel, bool working, string hint = "")
    {
        _status.Text = status;
        _channel.Text = channel;
        _working = working;
        ApplyTheme();
        ToolTip.SetTip(_card, string.IsNullOrWhiteSpace(hint) ? null : hint);

        if (!IsVisible) Show();
        // Как в SiaTaskRun: ждём фактическую раскладку окна и только потом ставим его по краю.
        Dispatcher.UIThread.Post(PlaceBottomRight, DispatcherPriority.Loaded);
        Activate();

        _hide.Stop();
        _hide.Interval = TimeSpan.FromSeconds(7);
        _hide.Start();
    }

    private void PlaceBottomRight()
    {
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary
                     ?? (Screens.All.Count > 0 ? Screens.All[0] : null);
        _area = screen?.WorkingArea ?? new PixelRect(0, 0, 1920, 1080);
        var scaling = screen?.Scaling ?? 1.0;
        var widthDip = Bounds.Width > 1 ? Bounds.Width : Width;
        var heightDip = Bounds.Height > 1 ? Bounds.Height : Height;
        var widthPx = (int)Math.Ceiling(widthDip * scaling);
        var heightPx = (int)Math.Ceiling(heightDip * scaling);
        var margin = (int)Math.Ceiling(16 * scaling);

        _targetX = _area.X + _area.Width - widthPx - margin;
        _targetY = _area.Y + _area.Height - heightPx - margin;
        _currentY = _targetY + SlidePixels;
        _step = 0;
        Position = new PixelPoint(_targetX, _currentY);
        _slide.Start();
    }

    private void SlideStep()
    {
        _step++;
        var up = _step <= Steps;
        var done = up ? _step >= Steps : _step >= Steps * 2;

        if (up)
        {
            _currentY = _targetY + SlidePixels - SlidePixels * _step / Steps;
        }
        else
        {
            _currentY = _targetY + SlidePixels * (_step - Steps) / Steps;
        }

        Position = new PixelPoint(_targetX, _currentY);

        if (done)
        {
            _slide.Stop();
            if (!up) Hide();
        }
    }
}
