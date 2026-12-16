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
    private const double ToastWidth = 560;
    private const double ToastHeight = 170;

    private readonly TextBlock _title = new();
    private readonly TextBlock _detail = new();
    private readonly TextBlock _role = new();
    private readonly Border _card = new();

    private readonly DispatcherTimer _slide = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly DispatcherTimer _hide = new();

    private PixelRect _area;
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

        var body = new StackPanel { Spacing = 0 };
        body.Children.Add(_role);
        body.Children.Add(_title);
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

    public void ShowStatus(string title, string detail, string accent)
    {
        _title.Text = TwoLines(title);
        _detail.Text = detail;
        _detail.IsVisible = !string.IsNullOrWhiteSpace(detail);
        _title.Foreground = new SolidColorBrush(Color.Parse(accent));
        _card.BorderBrush = new SolidColorBrush(Color.Parse(accent));

        _area = (Screens.Primary?.WorkingArea) ?? new PixelRect(0, 0, 1920, 1080);
        _targetY = _area.Y + _area.Height - (int)ToastHeight - 24;
        _currentY = _targetY + SlidePixels;
        _step = 0;

        Position = new PixelPoint(_area.X + _area.Width - (int)ToastWidth - 24, _currentY);

        if (!IsVisible) Show();
        Activate();

        _slide.Start();
        _hide.Stop();
        _hide.Interval = TimeSpan.FromSeconds(7);
        _hide.Start();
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

        Position = new PixelPoint(Position.X, _currentY);

        if (done)
        {
            _slide.Stop();
            if (!up) Hide();
        }
    }
}
