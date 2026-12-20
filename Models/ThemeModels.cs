/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaAIStatus.Models;

/// <summary>Палитра темы из themes/*.json — тот же стандарт, что у SiaPLC-Flasher.</summary>
public sealed class ThemePalette
{
    public static ThemePalette Empty { get; } = new();

    public string Id { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public int Order { get; init; }
    public IReadOnlyList<string> Aliases { get; init; } = Array.Empty<string>();
    public string Bg { get; init; } = "";
    public string Panel { get; init; } = "";
    public string PanelAlt { get; init; } = "";
    public string Line { get; init; } = "";
    public string LineStrong { get; init; } = "";
    public string Text { get; init; } = "";
    public string Muted { get; init; } = "";
    public string Accent { get; init; } = "";
    public string AccentHover { get; init; } = "";
    public string AccentSoft { get; init; } = "";
    public string AccentText { get; init; } = "";
    public string Blue { get; init; } = "";
    public string Green { get; init; } = "";
    public string GreenSoft { get; init; } = "";
    public string Warn { get; init; } = "";
    public string Alarm { get; init; } = "";
    public string AlarmSoft { get; init; } = "";
    public string ChannelLocalBg { get; init; } = "";
    public string ChannelLocalFg { get; init; } = "";
    public string ChannelPaidBg { get; init; } = "";
    public string ChannelPaidFg { get; init; } = "";
    public string ChannelIdleBg { get; init; } = "";
    public string ChannelIdleFg { get; init; } = "";
    public string Header { get; init; } = "";
    public string HeaderText { get; init; } = "";
    public string InputBg { get; init; } = "";
    public string SliderTrack { get; init; } = "";
    public string Selection { get; init; } = "";
    public string GridLine { get; init; } = "";
    public string PrimaryBg { get; init; } = "";
    public string PrimaryFg { get; init; } = "";
    public string PrimaryBorder { get; init; } = "";
    public string PrimaryHoverBg { get; init; } = "";
    public string PrimaryHoverBorder { get; init; } = "";
    public string LogoFg { get; init; } = "";
    public string CardShadow { get; init; } = "";
    public string ProgressGradientStart { get; init; } = "";
    public string ProgressGradientEnd { get; init; } = "";
    public string Monospace { get; init; } = "Consolas";
    public string UiFont { get; init; } = "Segoe UI";
    public double CardRadius { get; init; } = 12;
    public double ButtonRadius { get; init; } = 10;
    public double SliderTrackThickness { get; init; } = 14;
    public double SliderThumbSize { get; init; } = 26;
    public double CardBorderThickness { get; init; } = 2;
    public double GridStep { get; init; } = 24;
    public bool IsHud { get; init; }
    public IReadOnlyDictionary<string, ThemeLabels> LabelsByLanguage { get; init; } =
        new Dictionary<string, ThemeLabels>(StringComparer.OrdinalIgnoreCase);

    public ThemeLabels GetLabels(string? language)
    {
        var code = (language ?? "").Trim().ToLowerInvariant();
        if (code.Length > 0)
        {
            if (LabelsByLanguage.TryGetValue(code, out var exact)) return exact;
            var dash = code.IndexOf('-');
            if (dash > 0 && LabelsByLanguage.TryGetValue(code[..dash], out var prefix)) return prefix;
        }

        if (LabelsByLanguage.TryGetValue("en", out var english)) return english;
        if (LabelsByLanguage.TryGetValue("ru", out var russian)) return russian;
        return LabelsByLanguage.Values.FirstOrDefault() ?? new ThemeLabels();
    }
}

public sealed class ThemeLabels
{
    public string HeaderSubtitle { get; init; } = "";
    public string ProgressCaption { get; init; } = "";
    public string IpCaption { get; init; } = "";
    public string WifiCaption { get; init; } = "";
    public string LogTitle { get; init; } = "";
    public string SerialCaption { get; init; } = "";
    public string ThemeTooltip { get; init; } = "";
    public string HideIpOn { get; init; } = "";
    public string HideIpOff { get; init; } = "";
    public string HideIpTooltip { get; init; } = "";
}
