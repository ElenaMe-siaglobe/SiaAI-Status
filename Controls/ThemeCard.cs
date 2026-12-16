/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SiaAIStatus.Controls;

/// <summary>Карточка темы: мягкая тень и скругление по палитре или техно-уголки в HUD-режиме.</summary>
public sealed class ThemeCard : Decorator
{
    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<ThemeCard, IBrush?>(nameof(Fill));

    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<ThemeCard, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> AccentProperty =
        AvaloniaProperty.Register<ThemeCard, IBrush?>(nameof(Accent));

    public static readonly StyledProperty<IBrush?> ShadowBrushProperty =
        AvaloniaProperty.Register<ThemeCard, IBrush?>(nameof(ShadowBrush));

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<ThemeCard, double>(nameof(StrokeThickness), 2);

    public static readonly StyledProperty<CornerRadius> RadiusProperty =
        AvaloniaProperty.Register<ThemeCard, CornerRadius>(nameof(Radius), new CornerRadius(14));

    public static readonly StyledProperty<bool> HudModeProperty =
        AvaloniaProperty.Register<ThemeCard, bool>(nameof(HudMode));

    static ThemeCard()
    {
        AffectsRender<ThemeCard>(
            FillProperty,
            StrokeProperty,
            AccentProperty,
            ShadowBrushProperty,
            StrokeThicknessProperty,
            RadiusProperty,
            HudModeProperty);
    }

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public IBrush? ShadowBrush
    {
        get => GetValue(ShadowBrushProperty);
        set => SetValue(ShadowBrushProperty, value);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public CornerRadius Radius
    {
        get => GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    public bool HudMode
    {
        get => GetValue(HudModeProperty);
        set => SetValue(HudModeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var r = Radius;
        var rect = bounds.Deflate(1);
        if (Fill is not null)
        {
            if (!HudMode && ShadowBrush is ISolidColorBrush shadowColor && shadowColor.Color.A > 0)
            {
                for (var i = 3; i >= 1; i--)
                {
                    var shadow = rect.Translate(new Vector(0, i + 1)).Deflate(i * 0.4);
                    context.DrawRectangle(ShadowBrush, null, new RoundedRect(shadow, r));
                }
            }

            context.DrawRectangle(Fill, null, new RoundedRect(rect, r));
        }

        if (Stroke is not null && StrokeThickness > 0)
        {
            var pen = new Pen(Stroke, StrokeThickness);
            context.DrawRectangle(null, pen, new RoundedRect(rect, r));
        }

        if (HudMode)
        {
            var accent = Accent ?? Stroke ?? Brushes.Gray;
            var accentPen = new Pen(accent, 2);
            var linePen = new Pen(Stroke ?? Brushes.Gray, 2);
            var b = bounds;
            const double len = 12;
            // верхний левый угол — акцент
            context.DrawLine(accentPen, new Point(1, len + 1), new Point(1, 1));
            context.DrawLine(accentPen, new Point(1, 1), new Point(len + 1, 1));
            // нижний правый — линия
            context.DrawLine(linePen, new Point(b.Width - len - 1, b.Height - 1), new Point(b.Width - 1, b.Height - 1));
            context.DrawLine(linePen, new Point(b.Width - 1, b.Height - 1), new Point(b.Width - 1, b.Height - len - 1));
        }

        base.Render(context);
    }
}
