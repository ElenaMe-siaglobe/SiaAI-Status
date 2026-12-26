/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using SiaAIStatus.Models;

namespace SiaAIStatus.Services;

/// <summary>Applies the selected theme from themes/*.json to application resources.</summary>
public static class ThemeManager
{
    private static ThemeCatalog _catalog = new ThemeCatalog(Array.Empty<ThemePalette>());

    public static ThemePalette Current { get; private set; } = ThemePalette.Empty;
    public static IReadOnlyList<ThemePalette> Themes => _catalog.Themes;
    public static event Action<ThemePalette>? ThemeApplied;

    public static void Initialize(ThemeCatalog catalog)
    {
        _catalog = catalog;
        if (Current.Id.Length == 0)
        {
            Current = catalog.Default;
        }
    }

    public static ThemePalette Resolve(string? idOrAlias) => _catalog.Resolve(idOrAlias);

    public static void Apply(ThemePalette palette)
    {
        Current = palette;
        if (Application.Current is not { } app)
        {
            return;
        }

        var r = app.Resources;
        r["FlBgBrush"] = Brush(palette.Bg);
        r["FlPanelBrush"] = Brush(palette.Panel);
        r["FlPanelAltBrush"] = Brush(palette.PanelAlt);
        r["FlSliderTrackBrush"] = Brush(palette.SliderTrack);
        r["FlLineBrush"] = Brush(palette.Line);
        r["FlLineStrongBrush"] = Brush(palette.LineStrong);
        r["FlTextBrush"] = Brush(palette.Text);
        r["FlMutedBrush"] = Brush(palette.Muted);
        r["FlAccentBrush"] = Brush(palette.Accent);
        r["FlAccentHoverBrush"] = Brush(palette.AccentHover);
        r["FlAccentSoftBrush"] = Brush(palette.AccentSoft);
        r["FlAccentTextBrush"] = Brush(palette.AccentText);
        r["FlBlueBrush"] = Brush(palette.Blue);
        r["FlGreenBrush"] = Brush(palette.Green);
        r["FlGreenSoftBrush"] = Brush(palette.GreenSoft);
        r["FlWarnBrush"] = Brush(palette.Warn);
        r["FlAlarmBrush"] = Brush(palette.Alarm);
        r["FlAlarmSoftBrush"] = Brush(palette.AlarmSoft);
        r["FlChannelLocalBgBrush"] = Brush(palette.ChannelLocalBg);
        r["FlChannelLocalFgBrush"] = Brush(palette.ChannelLocalFg);
        r["FlChannelPaidBgBrush"] = Brush(palette.ChannelPaidBg);
        r["FlChannelPaidFgBrush"] = Brush(palette.ChannelPaidFg);
        r["FlChannelIdleBgBrush"] = Brush(palette.ChannelIdleBg);
        r["FlChannelIdleFgBrush"] = Brush(palette.ChannelIdleFg);
        r["FlHeaderBrush"] = Brush(palette.Header);
        r["FlHeaderTextBrush"] = Brush(palette.HeaderText);
        r["FlInputBgBrush"] = Brush(palette.InputBg);
        r["FlSelectionBrush"] = Brush(palette.Selection);
        r["FlGridLineBrush"] = Brush(palette.GridLine);
        r["FlGridStep"] = palette.GridStep;
        r["FlPrimaryBgBrush"] = Brush(palette.PrimaryBg);
        r["FlPrimaryFgBrush"] = Brush(palette.PrimaryFg);
        r["FlPrimaryBorderBrush"] = Brush(palette.PrimaryBorder);
        r["FlPrimaryHoverBgBrush"] = Brush(palette.PrimaryHoverBg);
        r["FlPrimaryHoverBorderBrush"] = Brush(palette.PrimaryHoverBorder);
        r["FlLogoTextBrush"] = Brush(palette.LogoFg);
        // Канонический токен галочек/значков на акценте — тот же logo_fg.
        r["FlLogoFgBrush"] = Brush(palette.LogoFg);
        r["FlCardShadowBrush"] = string.IsNullOrWhiteSpace(palette.CardShadow)
            ? new SolidColorBrush(Colors.Transparent)
            : Brush(palette.CardShadow);
        r["FlProgressGradStartBrush"] = Brush(palette.ProgressGradientStart);
        r["FlProgressGradEndBrush"] = Brush(palette.ProgressGradientEnd);
        r["FlMonoFont"] = new FontFamily(palette.Monospace);
        r["FlUiFont"] = new FontFamily(palette.UiFont);
        r["FlCardRadius"] = new CornerRadius(palette.CardRadius);
        r["FlButtonRadius"] = new CornerRadius(palette.ButtonRadius);
        r["FlSliderTrackThick"] = palette.SliderTrackThickness;
        r["FlSliderThumbSize"] = palette.SliderThumbSize;
        r["FlCardBorderThickness"] = palette.CardBorderThickness;
        r["FlHudMode"] = palette.IsHud;

        app.RequestedThemeVariant = palette.IsHud ? ThemeVariant.Dark : ThemeVariant.Light;
        ThemeApplied?.Invoke(palette);
    }

    private static SolidColorBrush Brush(string hex) => new(Color.Parse(hex));
}
