/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Text;
using System.Text.Json;
using Avalonia.Media;
using SiaAIStatus.Models;

namespace SiaAIStatus.Services;

/// <summary>Visual theme catalog loaded from themes/*.json next to the executable.</summary>
public sealed class ThemeCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public ThemeCatalog(IReadOnlyList<ThemePalette> themes)
    {
        var list = themes.Count > 0 ? themes : new[] { CreateFallback() };
        Themes = list;
        Default = list[0];
    }

    public IReadOnlyList<ThemePalette> Themes { get; }
    public ThemePalette Default { get; }

    public ThemePalette Resolve(string? idOrAlias)
    {
        var key = (idOrAlias ?? "").Trim();
        if (key.Length > 0)
        {
            foreach (var theme in Themes)
            {
                if (theme.Id.Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    return theme;
                }

                foreach (var alias in theme.Aliases)
                {
                    if (alias.Equals(key, StringComparison.OrdinalIgnoreCase))
                    {
                        return theme;
                    }
                }
            }
        }

        return Default;
    }

    public static ThemeCatalog Load(string themesDir, IAppLogger log)
    {
        var themes = new List<ThemePalette>();
        if (Directory.Exists(themesDir))
        {
            var files = Directory.GetFiles(themesDir, "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                try
                {
                    var json = File.ReadAllText(file, Encoding.UTF8);
                    var dto = JsonSerializer.Deserialize<ThemeFileDto>(json, JsonOptions)
                        ?? throw new InvalidOperationException("empty theme file");
                    var palette = Map(dto, Path.GetFileName(file));
                    if (themes.Any(t => t.Id.Equals(palette.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        log.Warn($"theme {Path.GetFileName(file)} skipped: duplicate id '{palette.Id}'");
                        continue;
                    }

                    themes.Add(palette);
                }
                catch (Exception ex)
                {
                    log.Warn($"theme {Path.GetFileName(file)} not loaded: {ex.Message}");
                }
            }
        }
        else
        {
            log.Warn("themes folder not found: " + themesDir);
        }

        if (themes.Count == 0)
        {
            log.Warn("no valid themes in themes folder - neutral fallback palette enabled");
            themes.Add(CreateFallback());
        }

        var ordered = themes
            .OrderBy(t => t.Order)
            .ThenBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        log.Info("themes loaded: " + string.Join(", ", ordered.Select(t => $"{t.DisplayName} ({t.Id})")));
        return new ThemeCatalog(ordered);
    }

    private static ThemePalette Map(ThemeFileDto dto, string fileName)
    {
        var id = RequireText(dto.Id, "id", fileName);
        var displayName = RequireText(dto.DisplayName, "display_name", fileName);
        var colors = dto.Colors ?? throw new InvalidOperationException($"{fileName}: missing colors block");
        var geometry = dto.Geometry ?? new GeometryDto();
        var fonts = dto.Fonts ?? new FontsDto();
        var progress = dto.Progress ?? new ProgressDto();

        var labelsByLanguage = new Dictionary<string, ThemeLabels>(StringComparer.OrdinalIgnoreCase);
        if (dto.Labels is not null)
        {
            foreach (var pair in dto.Labels)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null)
                {
                    continue;
                }

                labelsByLanguage[pair.Key.Trim().ToLowerInvariant()] = MapLabels(pair.Value);
            }
        }

        return new ThemePalette
        {
            Id = id,
            DisplayName = displayName,
            Order = dto.Order,
            Aliases = (dto.Aliases ?? new List<string>())
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim())
                .ToArray(),
            IsHud = dto.Hud,
            Bg = RequireColor(colors.Bg, "colors.bg", fileName),
            Panel = RequireColor(colors.Panel, "colors.panel", fileName),
            PanelAlt = RequireColor(colors.PanelAlt, "colors.panel_alt", fileName),
            Line = RequireColor(colors.Line, "colors.line", fileName),
            LineStrong = RequireColor(colors.LineStrong, "colors.line_strong", fileName),
            Text = RequireColor(colors.Text, "colors.text", fileName),
            Muted = RequireColor(colors.Muted, "colors.muted", fileName),
            Accent = RequireColor(colors.Accent, "colors.accent", fileName),
            AccentHover = RequireColor(colors.AccentHover, "colors.accent_hover", fileName),
            AccentSoft = RequireColor(colors.AccentSoft, "colors.accent_soft", fileName),
            AccentText = RequireColor(colors.AccentText, "colors.accent_text", fileName),
            Blue = RequireColor(colors.Blue, "colors.blue", fileName),
            Green = RequireColor(colors.Green, "colors.green", fileName),
            GreenSoft = RequireColor(colors.GreenSoft, "colors.green_soft", fileName),
            Warn = RequireColor(colors.Warn, "colors.warn", fileName),
            Alarm = RequireColor(colors.Alarm, "colors.alarm", fileName),
            AlarmSoft = RequireColor(colors.AlarmSoft, "colors.alarm_soft", fileName),
            ChannelLocalBg = RequireColor(colors.ChannelLocalBg, "colors.channel_local_bg", fileName),
            ChannelLocalFg = RequireColor(colors.ChannelLocalFg, "colors.channel_local_fg", fileName),
            ChannelPaidBg = RequireColor(colors.ChannelPaidBg, "colors.channel_paid_bg", fileName),
            ChannelPaidFg = RequireColor(colors.ChannelPaidFg, "colors.channel_paid_fg", fileName),
            ChannelIdleBg = RequireColor(colors.ChannelIdleBg, "colors.channel_idle_bg", fileName),
            ChannelIdleFg = RequireColor(colors.ChannelIdleFg, "colors.channel_idle_fg", fileName),
            Header = RequireColor(colors.Header, "colors.header", fileName),
            HeaderText = RequireColor(colors.HeaderText, "colors.header_text", fileName),
            InputBg = RequireColor(colors.InputBg, "colors.input_bg", fileName),
            SliderTrack = RequireColor(colors.SliderTrack, "colors.slider_track", fileName),
            Selection = RequireColor(colors.Selection, "colors.selection", fileName),
            GridLine = RequireColor(colors.GridLine, "colors.grid_line", fileName),
            PrimaryBg = RequireColor(colors.PrimaryBg, "colors.primary_bg", fileName),
            PrimaryFg = RequireColor(colors.PrimaryFg, "colors.primary_fg", fileName),
            PrimaryBorder = RequireColor(colors.PrimaryBorder, "colors.primary_border", fileName),
            PrimaryHoverBg = RequireColor(colors.PrimaryHoverBg, "colors.primary_hover_bg", fileName),
            PrimaryHoverBorder = RequireColor(colors.PrimaryHoverBorder, "colors.primary_hover_border", fileName),
            LogoFg = RequireColor(colors.LogoFg, "colors.logo_fg", fileName),
            CardShadow = string.IsNullOrWhiteSpace(colors.CardShadow)
                ? ""
                : RequireColor(colors.CardShadow, "colors.card_shadow", fileName),
            ProgressGradientStart = RequireColor(progress.GradientStart, "progress.gradient_start", fileName),
            ProgressGradientEnd = RequireColor(progress.GradientEnd, "progress.gradient_end", fileName),
            Monospace = RequireText(fonts.Monospace, "fonts.monospace", fileName),
            UiFont = RequireText(fonts.Ui, "fonts.ui", fileName),
            // 0 — допустимый радиус: VECTRA-9 по стандарту строго прямоугольная (карточки, кнопки, бегунки).
            CardRadius = RequireNonNegative(geometry.CardRadius, "geometry.card_radius", fileName),
            ButtonRadius = RequireNonNegative(geometry.ButtonRadius, "geometry.button_radius", fileName),
            SliderTrackThickness = RequirePositive(geometry.SliderTrackThickness, "geometry.slider_track_thickness", fileName),
            SliderThumbSize = RequirePositive(geometry.SliderThumbSize, "geometry.slider_thumb_size", fileName),
            CardBorderThickness = RequireNonNegative(geometry.CardBorderThickness, "geometry.card_border_thickness", fileName),
            GridStep = RequirePositive(geometry.GridStep, "geometry.grid_step", fileName),
            LabelsByLanguage = labelsByLanguage,
        };
    }

    private static ThemeLabels MapLabels(LabelsDto dto) => new()
    {
        HeaderSubtitle = Clean(dto.HeaderSubtitle),
        ProgressCaption = Clean(dto.ProgressCaption),
        IpCaption = Clean(dto.IpCaption),
        WifiCaption = Clean(dto.WifiCaption),
        LogTitle = Clean(dto.LogTitle),
        SerialCaption = Clean(dto.SerialCaption),
        ThemeTooltip = Clean(dto.ThemeTooltip),
        HideIpOn = Clean(dto.HideIpOn),
        HideIpOff = Clean(dto.HideIpOff),
        HideIpTooltip = Clean(dto.HideIpTooltip),
    };

    private static ThemePalette CreateFallback() => new()
    {
        Id = "fallback",
        DisplayName = "FLASHER",
        Order = int.MaxValue,
        Aliases = Array.Empty<string>(),
        IsHud = false,
        Bg = "#F5F5F5",
        Panel = "#FFFFFF",
        PanelAlt = "#EFEFEF",
        Line = "#D0D0D0",
        LineStrong = "#A8A8A8",
        Text = "#1A1A1A",
        Muted = "#555555",
        Accent = "#2563EB",
        AccentHover = "#1D4ED8",
        AccentSoft = "#E0EAFF",
        AccentText = "#FFFFFF",
        Blue = "#2563EB",
        Green = "#15803D",
        GreenSoft = "#E6F5EC",
        Warn = "#9A6700",
        Alarm = "#B42318",
        AlarmSoft = "#FDECEA",
        ChannelLocalBg = "#10B981",
        ChannelLocalFg = "#043D31",
        ChannelPaidBg = "#FF9F1C",
        ChannelPaidFg = "#3B1700",
        ChannelIdleBg = "#DCE5F0",
        ChannelIdleFg = "#42546B",
        Header = "#FFFFFF",
        HeaderText = "#1A1A1A",
        InputBg = "#F5F5F5",
        SliderTrack = "#EFEFEF",
        Selection = "#552563EB",
        GridLine = "#E8E8E8",
        PrimaryBg = "#2563EB",
        PrimaryFg = "#FFFFFF",
        PrimaryBorder = "#2563EB",
        PrimaryHoverBg = "#1D4ED8",
        PrimaryHoverBorder = "#1D4ED8",
        LogoFg = "#FFFFFF",
        CardShadow = "#1A000000",
        ProgressGradientStart = "#2563EB",
        ProgressGradientEnd = "#1D4ED8",
        Monospace = "Consolas",
        UiFont = "Segoe UI",
        CardRadius = 12,
        ButtonRadius = 10,
        SliderTrackThickness = 14,
        SliderThumbSize = 26,
        CardBorderThickness = 2,
        GridStep = 24,
        LabelsByLanguage = new Dictionary<string, ThemeLabels>(StringComparer.OrdinalIgnoreCase),
    };

    private static string RequireText(string? value, string field, string fileName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"{fileName}: missing field {field}");
        }

        return value.Trim();
    }

    private static string RequireColor(string? value, string field, string fileName)
    {
        var text = RequireText(value, field, fileName);
        try
        {
            Color.Parse(text);
        }
        catch
        {
            throw new InvalidOperationException($"{fileName}: color {field} '{text}' is not valid");
        }

        return text;
    }

    private static double RequirePositive(double value, string field, string fileName)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
        {
            throw new InvalidOperationException($"{fileName}: field {field} must be positive");
        }

        return value;
    }

    private static double RequireNonNegative(double value, string field, string fileName)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
        {
            throw new InvalidOperationException($"{fileName}: field {field} cannot be negative");
        }

        return value;
    }

    private static string Clean(string? value) => string.IsNullOrWhiteSpace(value) ? "" : value.Trim();

    private sealed class ThemeFileDto
    {
        public string Schema { get; set; } = "";
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public int Order { get; set; }
        public List<string>? Aliases { get; set; }
        public bool Hud { get; set; }
        public ColorsDto? Colors { get; set; }
        public FontsDto? Fonts { get; set; }
        public GeometryDto? Geometry { get; set; }
        public ProgressDto? Progress { get; set; }
        public Dictionary<string, LabelsDto>? Labels { get; set; }
    }

    private sealed class ColorsDto
    {
        public string? Bg { get; set; }
        public string? Panel { get; set; }
        public string? PanelAlt { get; set; }
        public string? Line { get; set; }
        public string? LineStrong { get; set; }
        public string? Text { get; set; }
        public string? Muted { get; set; }
        public string? Accent { get; set; }
        public string? AccentHover { get; set; }
        public string? AccentSoft { get; set; }
        public string? AccentText { get; set; }
        public string? Blue { get; set; }
        public string? Green { get; set; }
        public string? GreenSoft { get; set; }
        public string? Warn { get; set; }
        public string? Alarm { get; set; }
        public string? AlarmSoft { get; set; }
        public string? ChannelLocalBg { get; set; }
        public string? ChannelLocalFg { get; set; }
        public string? ChannelPaidBg { get; set; }
        public string? ChannelPaidFg { get; set; }
        public string? ChannelIdleBg { get; set; }
        public string? ChannelIdleFg { get; set; }
        public string? Header { get; set; }
        public string? HeaderText { get; set; }
        public string? InputBg { get; set; }
        public string? SliderTrack { get; set; }
        public string? Selection { get; set; }
        public string? GridLine { get; set; }
        public string? PrimaryBg { get; set; }
        public string? PrimaryFg { get; set; }
        public string? PrimaryBorder { get; set; }
        public string? PrimaryHoverBg { get; set; }
        public string? PrimaryHoverBorder { get; set; }
        public string? LogoFg { get; set; }
        public string? CardShadow { get; set; }
    }

    private sealed class FontsDto
    {
        public string? Monospace { get; set; }
        public string? Ui { get; set; }
    }

    private sealed class GeometryDto
    {
        public double CardRadius { get; set; } = 12;
        public double ButtonRadius { get; set; } = 10;
        public double SliderTrackThickness { get; set; } = 14;
        public double SliderThumbSize { get; set; } = 26;
        public double CardBorderThickness { get; set; } = 2;
        public double GridStep { get; set; } = 24;
    }

    private sealed class ProgressDto
    {
        public string? GradientStart { get; set; }
        public string? GradientEnd { get; set; }
    }

    private sealed class LabelsDto
    {
        public string? HeaderSubtitle { get; set; }
        public string? ProgressCaption { get; set; }
        public string? IpCaption { get; set; }
        public string? WifiCaption { get; set; }
        public string? LogTitle { get; set; }
        public string? SerialCaption { get; set; }
        public string? ThemeTooltip { get; set; }
        public string? HideIpOn { get; set; }
        public string? HideIpOff { get; set; }
        public string? HideIpTooltip { get; set; }
    }
}
