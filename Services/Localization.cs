/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SiaAIStatus.Services;

/// <summary>Language pack loaded from lang/*.json next to the executable.</summary>
public sealed class LangPack
{
    public string Language { get; init; } = "";
    public string Name { get; init; } = "";
    public IReadOnlyDictionary<string, string> Strings { get; init; } = new Dictionary<string, string>();
}

/// <summary>Runtime lookup of UI strings by key; no user-facing text lives in code.</summary>
public static class Localization
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly Dictionary<string, LangPack> Packs = new(StringComparer.OrdinalIgnoreCase);
    private static IReadOnlyDictionary<string, string> _strings = new Dictionary<string, string>();

    public static string Language { get; private set; } = "en";
    public static string LanguageName { get; private set; } = "English";
    public static IReadOnlyList<LangPack> Languages => Packs.Values.OrderBy(p => p.Language, StringComparer.OrdinalIgnoreCase).ToList();

    public static void Load(string langDir, string? requestedLanguage, IAppLogger? log = null)
    {
        Packs.Clear();
        if (Directory.Exists(langDir))
        {
            foreach (var file in Directory.GetFiles(langDir, "*.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var dto = JsonSerializer.Deserialize<LangFileDto>(File.ReadAllText(file, Encoding.UTF8), JsonOptions);
                    if (dto?.Strings is null)
                    {
                        log?.Warn($"lang: {Path.GetFileName(file)} skipped: no strings block");
                        continue;
                    }

                    var code = Normalize(string.IsNullOrWhiteSpace(dto.Language) ? Path.GetFileNameWithoutExtension(file) : dto.Language);
                    if (code.Length == 0)
                    {
                        continue;
                    }

                    Packs[code] = new LangPack
                    {
                        Language = code,
                        Name = string.IsNullOrWhiteSpace(dto.Name) ? code : dto.Name.Trim(),
                        Strings = new Dictionary<string, string>(dto.Strings, StringComparer.Ordinal),
                    };
                }
                catch (Exception ex)
                {
                    log?.Warn($"lang: {Path.GetFileName(file)} failed: {ex.Message}");
                }
            }
        }
        else
        {
            log?.Warn("lang: folder not found: " + langDir);
        }

        var wanted = Normalize(requestedLanguage);
        if (wanted.Length > 0 && Packs.ContainsKey(wanted))
        {
            SetLanguage(wanted);
        }
        else if (Packs.ContainsKey("ru"))
        {
            SetLanguage("ru");
        }
        else if (Packs.Count > 0)
        {
            SetLanguage(Packs.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).First());
        }
        else
        {
            Language = wanted.Length > 0 ? wanted : "en";
            LanguageName = Language;
            _strings = new Dictionary<string, string>();
        }

        log?.Info($"lang: loaded {Packs.Count} pack(s), active {Language}");
    }

    public static bool SetLanguage(string? code)
    {
        var normalized = Normalize(code);
        if (normalized.Length == 0 || !Packs.TryGetValue(normalized, out var pack))
        {
            return false;
        }

        Language = pack.Language;
        LanguageName = pack.Name;
        _strings = pack.Strings;
        LanguageChanged?.Invoke();
        return true;
    }

    public static event Action? LanguageChanged;

    public static string T(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return "";
        }

        if (_strings.TryGetValue(key, out var value))
        {
            return value;
        }

        if (Packs.TryGetValue("en", out var english) && english.Strings.TryGetValue(key, out var fallback))
        {
            return fallback;
        }

        return key;
    }

    public static string F(string key, params object?[] args)
    {
        var template = T(key);
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    private static string Normalize(string? code) =>
        (code ?? "").Trim().ToLowerInvariant().Replace('_', '-');

    private sealed class LangFileDto
    {
        public string Schema { get; set; } = "";
        public string Language { get; set; } = "";
        public string Name { get; set; } = "";
        public Dictionary<string, string>? Strings { get; set; }
    }
}
