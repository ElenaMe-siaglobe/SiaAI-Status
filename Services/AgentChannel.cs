/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;

namespace SiaAIStatus.Services;

/// <summary>Вид канала для цветового бейджа: активный локальный, активный платный или без сигнала.</summary>
public enum AgentChannelKind
{
    Idle,
    Local,
    Paid
}

/// <summary>Готовые строки и цвета бейджа: программа и модель выводятся одной строкой через ·.</summary>
public sealed record ChannelBadgeView(string Text, string Program, string Model, string Background, string Foreground, string Hint, AgentChannelKind Kind);

/// <summary>Бейдж активной программы. Имя программы берётся из источника активности,
/// а provider/model только показывают поставщика модели и маршрут канала.</summary>
public static class AgentChannel
{
    public const string DeepSeekHarnessId = "deepseek-harness";
    public const string DeepSeekHarnessLabel = "DeepSeek Harness";

    public static bool IsLocalProvider(string? provider)
    {
        var p = (provider ?? "").Trim().ToLowerInvariant();
        return p.Contains("opencode", StringComparison.Ordinal)
               || p.Contains("ollama", StringComparison.Ordinal)
               || p.Contains("lmstudio", StringComparison.Ordinal)
               || p.Contains("lm-studio", StringComparison.Ordinal)
               || p.Contains("local", StringComparison.Ordinal);
    }

    public static bool IsDeepSeekProvider(string? provider)
    {
        return (provider ?? "").Trim().ToLowerInvariant().Contains("deepseek", StringComparison.Ordinal);
    }

    public static AgentChannelKind Kind(string? state, string? provider, string? model)
    {
        if (AgentStatus.Normalize(state ?? "") != "working") return AgentChannelKind.Idle;
        if (string.IsNullOrWhiteSpace(provider) && string.IsNullOrWhiteSpace(model)) return AgentChannelKind.Idle;
        return IsLocalProvider(provider) ? AgentChannelKind.Local : AgentChannelKind.Paid;
    }

    /// <summary>Имя программы-источника сигнала. Провайдер opencode-go — это шлюз модели,
    /// а не OpenCode; поэтому имя программы никогда не выводится из provider.</summary>
    public static string ProgramLabel(string? programId, string? programLabel)
    {
        var id = (programId ?? "").Trim().ToLowerInvariant();
        var label = (programLabel ?? "").Trim();
        if (id == DeepSeekHarnessId) return DeepSeekHarnessLabel;
        return label.Length > 0 ? label : id;
    }

    /// <summary>Первая строка бейджа — имя программы. Для старых вестей без полей program
    /// считаем программой DeepSeek Harness: прежний источник умел следить только за ним.</summary>
    public static string ProgramName(string? provider, string? model, string? programId = null, string? programLabel = null)
    {
        var p = (provider ?? "").Trim();
        var m = (model ?? "").Trim();
        var program = ProgramLabel(programId, programLabel);
        if (program.Length == 0 && (p.Length > 0 || m.Length > 0)) program = DeepSeekHarnessLabel;
        return program.Length > 0 ? program : Localization.T("channel.none");
    }

    /// <summary>Вторая строка бейджа — только модель, без смешивания с именем программы.</summary>
    public static string ModelName(string? model) => (model ?? "").Trim();

    /// <summary>Однострочная форма для API и совместимости: «программа · модель».</summary>
    public static string Label(string? provider, string? model, string? programId = null, string? programLabel = null)
    {
        var program = ProgramName(provider, model, programId, programLabel);
        var m = ModelName(model);
        if (m.Length == 0) return program;
        return Localization.F("channel.label_fmt", program, m);
    }

    public static ChannelBadgeView Badge(string? state, string? provider, string? model, string? programId = null, string? programLabel = null)
    {
        var kind = Kind(state, provider, model);
        var theme = ThemeManager.Current;
        var (bg, fg) = kind switch
        {
            AgentChannelKind.Local => (theme.ChannelLocalBg, theme.ChannelLocalFg),
            AgentChannelKind.Paid => (theme.ChannelPaidBg, theme.ChannelPaidFg),
            _ => (theme.ChannelIdleBg, theme.ChannelIdleFg)
        };
        if (string.IsNullOrWhiteSpace(bg)) bg = theme.PanelAlt;
        if (string.IsNullOrWhiteSpace(fg)) fg = theme.Text;
        var hint = kind switch
        {
            AgentChannelKind.Local => Localization.T("channel.local_tip"),
            AgentChannelKind.Paid => Localization.T("channel.paid_tip"),
            _ => Localization.T("channel.idle_tip")
        };
        return new ChannelBadgeView(
            Label(provider, model, programId, programLabel),
            ProgramName(provider, model, programId, programLabel),
            ModelName(model),
            bg, fg, hint, kind);
    }
}
