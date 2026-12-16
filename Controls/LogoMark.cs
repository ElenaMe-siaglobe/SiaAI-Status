/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SiaAIStatus.Controls;

/// <summary>
/// Знак программы: скруглённый квадрат и молния внутри. Цвета не зашиты в контрол —
/// квадрат и символ берут кисти из темы (accent / logo_fg), меняя палитру в themes/*.json.
/// </summary>
public sealed class LogoMark : Control
{
    public static readonly StyledProperty<IBrush?> PlateProperty =
        AvaloniaProperty.Register<LogoMark, IBrush?>(nameof(Plate));

    public static readonly StyledProperty<IBrush?> GlyphProperty =
        AvaloniaProperty.Register<LogoMark, IBrush?>(nameof(Glyph));

    static LogoMark()
    {
        AffectsRender<LogoMark>(PlateProperty, GlyphProperty);
    }

    public IBrush? Plate
    {
        get => GetValue(PlateProperty);
        set => SetValue(PlateProperty, value);
    }

    public IBrush? Glyph
    {
        get => GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        Draw(context, new Rect(Bounds.Size), Plate, Glyph);
    }

    /// <summary>Рисует знак в заданном прямоугольнике — используется и окном, и иконкой трея.</summary>
    public static void Draw(DrawingContext context, Rect bounds, IBrush? plate, IBrush? glyph)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0 || plate is null || glyph is null)
        {
            return;
        }

        var side = Math.Min(bounds.Width, bounds.Height);
        var square = new Rect(
            bounds.X + (bounds.Width - side) / 2,
            bounds.Y + (bounds.Height - side) / 2,
            side,
            side);
        var radius = Math.Max(1.5, side * 0.28);
        context.DrawRectangle(plate, null, new RoundedRect(square, new CornerRadius(radius)));

        var scale = side * 0.72 / 24.0;
        var offsetX = square.X + (side - 24.0 * scale) / 2;
        var offsetY = square.Y + (side - 24.0 * scale) / 2;
        Point Map(double x, double y) => new(offsetX + x * scale, offsetY + y * scale);

        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(Map(13.2, 1.7), true);
            g.LineTo(Map(4.6, 13.2));
            g.LineTo(Map(10.7, 13.2));
            g.LineTo(Map(9.7, 22.3));
            g.LineTo(Map(19.4, 9.4));
            g.LineTo(Map(13.3, 9.4));
            g.EndFigure(true);
        }

        context.DrawGeometry(glyph, null, geometry);
    }
}
