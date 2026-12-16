/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SiaAIStatus.Services;

namespace SiaAIStatus.Controls;

/// <summary>Attached localization keys for static XAML texts, tooltips and placeholders.</summary>
public sealed class Loc
{
    public static readonly AttachedProperty<string?> KeyProperty =
        AvaloniaProperty.RegisterAttached<Loc, Control, string?>("Key");

    public static readonly AttachedProperty<string?> TipProperty =
        AvaloniaProperty.RegisterAttached<Loc, Control, string?>("Tip");

    public static readonly AttachedProperty<string?> PlaceholderProperty =
        AvaloniaProperty.RegisterAttached<Loc, Control, string?>("Placeholder");

    public static string? GetKey(Control control) => control.GetValue(KeyProperty);
    public static void SetKey(Control control, string? value) => control.SetValue(KeyProperty, value);

    public static string? GetTip(Control control) => control.GetValue(TipProperty);
    public static void SetTip(Control control, string? value) => control.SetValue(TipProperty, value);

    public static string? GetPlaceholder(Control control) => control.GetValue(PlaceholderProperty);
    public static void SetPlaceholder(Control control, string? value) => control.SetValue(PlaceholderProperty, value);

    public static void Apply(Visual root)
    {
        foreach (var element in root.GetVisualDescendants().Prepend(root).OfType<Control>())
        {
            var key = element.GetValue(KeyProperty);
            if (!string.IsNullOrWhiteSpace(key))
            {
                var text = Localization.T(key!);
                switch (element)
                {
                    case Window window:
                        window.Title = text;
                        break;
                    case TextBlock textBlock:
                        textBlock.Text = text;
                        break;
                    case ContentControl contentControl:
                        contentControl.Content = text;
                        break;
                }
            }

            var tip = element.GetValue(TipProperty);
            if (!string.IsNullOrWhiteSpace(tip))
            {
                ToolTip.SetTip(element, Localization.T(tip!));
            }

            var placeholder = element.GetValue(PlaceholderProperty);
            if (!string.IsNullOrWhiteSpace(placeholder))
            {
                var text = Localization.T(placeholder!);
                if (element is TextBox textBox)
                {
                    textBox.PlaceholderText = text;
                }
                else if (element is ComboBox comboBox)
                {
                    comboBox.PlaceholderText = text;
                }
            }
        }
    }
}
