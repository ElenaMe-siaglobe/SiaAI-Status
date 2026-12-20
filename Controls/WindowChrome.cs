/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace SiaAIStatus.Controls;

/// <summary>Minimal themed window chrome helpers: drag to move, double-click maximize.</summary>
public static class WindowChrome
{
    public static void AttachDrag(Window window, Control dragArea)
    {
        dragArea.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(window).Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (e.Source is Visual source && IsInteractive(source, dragArea))
            {
                return;
            }

            if (e.ClickCount == 2)
            {
                ToggleMaximize(window);
                return;
            }

            window.BeginMoveDrag(e);
        };
    }

    public static void ToggleMaximize(Window window)
    {
        window.WindowState = window.WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    /// <summary>
    /// Подгоняет стартовое окно под рабочую область монитора с учётом масштаба Windows:
    /// база designWidth×designHeight, но не больше 94 % рабочей области; минимум тоже
    /// ограничивается экраном, чтобы окно помещалось при 125–150 % масштаба.
    /// </summary>
    public static void ApplyWorkAreaFit(Window window, double designWidth, double designHeight, double minWidth, double minHeight)
    {
        double logicalWidth = designWidth;
        double logicalHeight = designHeight;
        var screen = window.Screens.Primary ?? window.Screens.All.FirstOrDefault();
        if (screen is not null && screen.Scaling > 0)
        {
            var workWidth = screen.WorkingArea.Width / screen.Scaling;
            var workHeight = screen.WorkingArea.Height / screen.Scaling;

            logicalWidth = Math.Min(designWidth, Math.Floor(workWidth * 0.94));
            logicalHeight = Math.Min(designHeight, Math.Floor(workHeight * 0.94));
            window.MinWidth = Math.Min(minWidth, Math.Floor(workWidth * 0.72));
            window.MinHeight = Math.Min(minHeight, Math.Floor(workHeight * 0.66));
        }
        else
        {
            window.MinWidth = minWidth;
            window.MinHeight = minHeight;
        }

        window.Width = Math.Max(logicalWidth, window.MinWidth);
        window.Height = Math.Max(logicalHeight, window.MinHeight);
    }

    /// <summary>Максимальная логическая высота окна в рабочей области монитора с заданной долей запаса.</summary>
    public static double WorkAreaHeightLimit(Window window, double fraction = 0.94)
    {
        var screen = window.Screens.Primary ?? window.Screens.All.FirstOrDefault();
        if (screen is null || screen.Scaling <= 0) return double.PositiveInfinity;
        return Math.Floor(screen.WorkingArea.Height / screen.Scaling * fraction);
    }

    private static bool IsInteractive(Visual source, Control root)
    {
        for (Visual? current = source; current is not null && !ReferenceEquals(current, root); current = current.GetVisualParent())
        {
            if (current is Button || current is TextBox || current is ComboBox || current is Slider
                || current is ScrollBar || current is ListBox || current is ListBoxItem)
            {
                return true;
            }
        }

        return false;
    }
}
