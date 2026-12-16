/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SiaAIStatus.Controls;

/// <summary>Фоновая сетка с шагом из палитры темы, рисуется тонкими линиями без интерактива.</summary>
public sealed class GridBackgroundControl : Control
{
    public static readonly StyledProperty<IBrush?> GridLineProperty =
        AvaloniaProperty.Register<GridBackgroundControl, IBrush?>(nameof(GridLine));

    public static readonly StyledProperty<double> StepProperty =
        AvaloniaProperty.Register<GridBackgroundControl, double>(nameof(Step), 24);

    public IBrush? GridLine
    {
        get => GetValue(GridLineProperty);
        set => SetValue(GridLineProperty, value);
    }

    public double Step
    {
        get => GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    static GridBackgroundControl()
    {
        AffectsRender<GridBackgroundControl>(GridLineProperty, StepProperty);
    }

    public GridBackgroundControl()
    {
        IsHitTestVisible = false;
    }

    public override void Render(DrawingContext context)
    {
        if (GridLine is null || Step <= 0)
        {
            return;
        }

        var pen = new Pen(GridLine, 1);
        for (var x = Step; x < Bounds.Width; x += Step)
        {
            context.DrawLine(pen, new Point(x + 0.5, 0), new Point(x + 0.5, Bounds.Height));
        }

        for (var y = Step; y < Bounds.Height; y += Step)
        {
            context.DrawLine(pen, new Point(0, y + 0.5), new Point(Bounds.Width, y + 0.5));
        }
    }
}
