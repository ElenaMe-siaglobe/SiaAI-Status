/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace SiaAIStatus;

/// Маленькое окно-плашка: выезжает снизу справа, когда статус изменился.
/// Живёт отдельно от главного окна, поэтому видно и тогда, когда окно спрятано в трей.
public sealed class StatusToast : Window
{
    private const double ToastWidth = 640;
    private const double ToastHeight = 188;

    private readonly TextBlock _title = new();
    private readonly TextBlock _detail = new();
    private readonly TextBlock _role = new();
    private readonly Border _badge = new();
    private readonly TextBlock _badgeProgram = new();
    private readonly TextBlock _badgeModel = new();
    private readonly Border _card = new();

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

        _role.Text = "SiaAI-Status";
        _role.FontSize = 12;
        _role.FontWeight = FontWeight.Black;
        _role.Foreground = new SolidColorBrush(Color.Parse("#93C5FD"));

        _title.FontSize = 22;
        _title.FontWeight = FontWeight.Black;
        _title.TextWrapping = TextWrapping.Wrap;
        _title.MaxWidth = ToastWidth - 40;
        _title.Margin = new Thickness(0, 4, 0, 0);

        _detail.FontSize = 13;
        _detail.TextWrapping = TextWrapping.Wrap;
        _detail.Foreground = new SolidColorBrush(Color.Parse("#CBD5E1"));
        _detail.Margin = new Thickness(0, 4, 0, 0);

        _badgeProgram.FontSize = 19;
        _badgeProgram.FontWeight = FontWeight.Black;
        _badgeProgram.TextWrapping = TextWrapping.Wrap;
        _badgeProgram.MaxWidth = 400;

        _badgeModel.FontSize = 15;
        _badgeModel.FontWeight = FontWeight.Bold;
        _badgeModel.TextWrapping = TextWrapping.Wrap;
        _badgeModel.MaxWidth = 400;
        _badgeModel.Margin = new Thickness(0, 1, 0, 0);

        var badgeLines = new StackPanel { Spacing = 0 };
        badgeLines.Children.Add(_badgeProgram);
        badgeLines.Children.Add(_badgeModel);
        _badge.Child = badgeLines;
        _badge.Padding = new Thickness(12, 5);
        _badge.CornerRadius = new CornerRadius(10);
        _badge.VerticalAlignment = VerticalAlignment.Center;
        _badge.HorizontalAlignment = HorizontalAlignment.Right;
        _badge.Margin = new Thickness(12, 4, 0, 0);
        _badge.IsVisible = false;

        var topLine = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_badge, Dock.Right);
        topLine.Children.Add(_badge);
        topLine.Children.Add(_title);

        var body = new StackPanel { Spacing = 0 };
        body.Children.Add(_role);
        body.Children.Add(topLine);
        body.Children.Add(_detail);

        _card.Child = body;
        _card.Padding = new Thickness(18, 14, 18, 14);
        _card.CornerRadius = new CornerRadius(16);
        _card.BorderThickness = new Thickness(2);
        _card.Background = new SolidColorBrush(Color.Parse("#0F172A"));
        Content = _card;

        _slide.Tick += (_, _) => SlideStep();
        _hide.Tick += (_, _) =>
        {
            _hide.Stop();
            _slide.Start();
        };
    }

    /// Показать плашку: снизу выезжает, держится и уезжает обратно.
    /// <summary>Длинный текст — ровно в две строки по границе слова, чтобы не обрезался справа.</summary>
    private static string TwoLines(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length < 28 || text.Contains('\n')) return text;
        var mid = text.Length / 2;
        var cut = -1;
        for (var d = 0; d <= mid; d++)
        {
            if (mid - d > 0 && text[mid - d] == ' ') { cut = mid - d; break; }
            if (mid + d < text.Length && text[mid + d] == ' ') { cut = mid + d; break; }
        }

        if (cut <= 0) return text;
        return text[..cut] + "\n" + text[(cut + 1)..].TrimStart();
    }

    public void ShowStatus(string title, string detail, string accent, string badgeProgram = "", string badgeModel = "", string badgeBackground = "", string badgeForeground = "", string badgeHint = "")
    {
        _title.Text = TwoLines(title);
        _detail.Text = detail;
        _detail.IsVisible = !string.IsNullOrWhiteSpace(detail);
        _title.Foreground = new SolidColorBrush(Color.Parse(accent));
        _card.BorderBrush = new SolidColorBrush(Color.Parse(accent));
        _badge.IsVisible = !string.IsNullOrWhiteSpace(badgeProgram) || !string.IsNullOrWhiteSpace(badgeModel);
        if (_badge.IsVisible)
        {
            _badgeProgram.Text = badgeProgram;
            _badgeProgram.IsVisible = !string.IsNullOrWhiteSpace(badgeProgram);
            _badgeModel.Text = badgeModel;
            _badgeModel.IsVisible = !string.IsNullOrWhiteSpace(badgeModel);
            _badge.Background = new SolidColorBrush(Color.Parse(badgeBackground));
            var foreground = new SolidColorBrush(Color.Parse(badgeForeground));
            _badgeProgram.Foreground = foreground;
            _badgeModel.Foreground = foreground;
            ToolTip.SetTip(_badge, badgeHint);
        }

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
