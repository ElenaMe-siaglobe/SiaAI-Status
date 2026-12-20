/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace SiaAIStatus.Services;

/// Показания плагина активности DeepSeek: точный ответ на вопрос «чат работает прямо сейчас
/// или ход уже закрыт». Это тот же источник, что питает виджет DshActivityWidget.
/// Плагин пишет файл-подсказку с адресом своего эндпоинта, поэтому порт веб-интерфейса
/// менять руками не нужно.
public sealed record DshActivity(
    bool Ok,
    bool Busy,
    string Phase,
    int RunningCount,
    int SessionCount,
    DateTimeOffset? LastBusyAt,
    DateTimeOffset? UpdatedAt,
    string Url,
    string Error,
    string Provider,
    string Model);

public static class DshActivityProbe
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(2) };

    /// Адрес последнего известного эндпоинта: файл пишет сам плагин при каждом запуске.
    public static string EndpointFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "dsh-activity",
        "endpoint.json");

    /// Адрес для опроса: заданный руками, иначе из файла-подсказки плагина.
    public static string ResolveUrl(string? overrideUrl)
    {
        if (!string.IsNullOrWhiteSpace(overrideUrl))
        {
            return overrideUrl.Trim();
        }

        try
        {
            if (File.Exists(EndpointFile))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(EndpointFile));
                if (doc.RootElement.TryGetProperty("url", out var url) &&
                    url.GetString() is { Length: > 0 } value)
                {
                    return value;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Program.Log("плагин активности: файл адреса не прочитан — " + ex.Message);
        }

        return "";
    }

    /// Опрос эндпоинта. Любая беда — Ok = false и понятная причина. Другого источника
    /// состояния нет: по времени файла сессии «работает / остановился» не угадываем.
    public static DshActivity Read(string? overrideUrl)
    {
        var url = ResolveUrl(overrideUrl);
        if (url.Length == 0)
        {
            return new DshActivity(false, false, "", 0, 0, null, null, "", "адрес плагина не найден", "", "");
        }

        try
        {
            var text = Http.GetStringAsync(url).GetAwaiter().GetResult();
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True)
            {
                return new DshActivity(false, false, "", 0, 0, null, null, url, "плагин не подтвердил ответ ok=true", "", "");
            }

            var busy = root.TryGetProperty("busy", out var b) && b.ValueKind == JsonValueKind.True;
            var phase = root.TryGetProperty("phase", out var ph) && ph.ValueKind == JsonValueKind.String
                ? (ph.GetString() ?? "").Trim().ToLowerInvariant()
                : "";
            var running = root.TryGetProperty("runningCount", out var rc) && rc.TryGetInt32(out var r) ? r : 0;
            var sessions = root.TryGetProperty("sessionCount", out var sc) && sc.TryGetInt32(out var s) ? s : 0;
            var lastBusy = ReadEpoch(root, "lastBusyAt");
            var updated = ReadEpoch(root, "updatedAt");
            var provider = root.TryGetProperty("provider", out var pv) && pv.ValueKind == JsonValueKind.String
                ? (pv.GetString() ?? "").Trim()
                : "";
            var model = root.TryGetProperty("model", out var mv) && mv.ValueKind == JsonValueKind.String
                ? (mv.GetString() ?? "").Trim()
                : "";

            // busy — главный признак: плагин сам сверяет открытый ход каждой сессии Харнеса.
            if (busy)
            {
                phase = "working";
            }

            return new DshActivity(true, busy, phase, running, sessions, lastBusy, updated, url, "", provider, model);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException or InvalidOperationException)
        {
            return new DshActivity(false, false, "", 0, 0, null, null, url, "плагин не ответил: " + Short(ex.Message), "", "");
        }
    }

    private static DateTimeOffset? ReadEpoch(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value)) return null;

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var ms) && ms > 0)
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(ms);
        }

        return null;
    }

    private static string Short(string text)
    {
        var line = (text ?? "").Trim().Replace(Environment.NewLine, " ");
        return line.Length > 120 ? line.Substring(0, 120) : line;
    }
}
