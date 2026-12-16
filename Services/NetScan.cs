/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SiaAIStatus.Services;

/// Доверенная сеть: разбор записи вида «192.168.1.0/24», «192.168.1»,
/// «192.168.1.10-50», «10.0.0.7» и поиск приёмника в этой сети.
/// Одна запись — один диапазон; список пишется через запятую.
public static class NetScan
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMilliseconds(700) };

    /// Диапазон адресов сети — от первого до последнего.
    public sealed record Range(uint Start, uint End);

    /// Разобрать запись в список диапазонов. Мусор пропускаем молча.
    public static List<Range> Parse(string spec)
    {
        var result = new List<Range>();
        if (string.IsNullOrWhiteSpace(spec)) return result;

        foreach (var raw in spec.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var token = raw.Trim();
            if (token.Length == 0) continue;

            // 192.168.1.0/24
            if (token.Contains('/'))
            {
                var parts = token.Split('/');
                if (!TryIp(parts[0], out var ip)) continue;
                if (!int.TryParse(parts[1], out var bits) || bits < 0 || bits > 32) continue;

                var mask = bits == 0 ? 0u : 0xFFFFFFFFu << (32 - bits);
                var start = ip & mask;
                var end = start | ~mask;
                result.Add(new Range(start, end));
                continue;
            }

            // 192.168.1.10-192.168.1.50 или 192.168.1.10-50
            if (token.Contains('-'))
            {
                var parts = token.Split('-', 2);
                if (!TryIp(parts[0], out var left)) continue;

                if (TryIp(parts[1], out var right))
                {
                    result.Add(new Range(Math.Min(left, right), Math.Max(left, right)));
                    continue;
                }

                if (uint.TryParse(parts[1], out var last))
                {
                    var baseIp = left & 0xFFFFFF00u;
                    var from = baseIp | Math.Min(left & 0xFF, Math.Min(last, 255));
                    var to = baseIp | Math.Min(Math.Max(left & 0xFF, last), 255);
                    result.Add(new Range(from, to));
                }

                continue;
            }

            // 192.168.1 или 192.168.1.* — вся сеть /24
            var dots = token.Count(c => c == '.');
            var clean = token.Replace("*", "0");

            if (!TryIp(clean, out var single)) continue;

            if (dots < 3 || token.Contains('*'))
            {
                var start = single & 0xFFFFFF00u;
                result.Add(new Range(start, start | 0xFFu));
                continue;
            }

            result.Add(new Range(single, single));
        }

        return result;
    }

    /// Лежит ли адрес в доверенной сети.
    public static bool Contains(string spec, IPAddress address)
    {
        var ranges = Parse(spec);
        if (ranges.Count == 0) return false;

        var value = ToUInt(address);
        return ranges.Any(r => value >= r.Start && value <= r.End);
    }

    /// Запись вообще задана и что-то значит.
    public static bool HasAny(string spec) => Parse(spec).Count > 0;

    /// Найти вторую сторону в доверенной сети: короткий опрос /api/ping по всем адресам.
    /// wantMode — какую роль ищем: receiver (источник ищет приёмник) или source (приёмник ищет источник).
    /// Возвращает адрес вида http://192.168.1.7:48850 или пустую строку.
    public static string FindPeer(string spec, int port, string wantMode, CancellationToken token = default)
    {
        var ranges = Parse(spec);
        if (ranges.Count == 0) return "";

        var hosts = new List<IPAddress>();
        foreach (var range in ranges)
        {
            // В широкой сети смотрим только первые 1024 адреса — этого хватает дому и офису.
            var end = Math.Min(range.End, range.Start + 1023);
            for (var value = range.Start; value <= end; value++)
            {
                var ip = FromUInt(value);
                if (IsLoopbackOrZero(ip)) continue;
                hosts.Add(ip);
                if (value == uint.MaxValue) break;
            }
            if (hosts.Count >= 2048) break;
        }

        if (hosts.Count == 0) return "";

        using var limit = new SemaphoreSlim(48);
        var found = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = hosts.Select(async ip =>
        {
            if (found.Task.IsCompleted) return;
            await limit.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (found.Task.IsCompleted) return;

                var url = "http://" + ip + ":" + port + "/api/ping";
                using var response = await Http.GetAsync(url, token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) return;

                var text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                if (!text.Contains("SiaAI-Status", StringComparison.Ordinal)) return;
                if (!text.Contains("\"" + wantMode + "\"", StringComparison.Ordinal)) return;

                found.TrySetResult("http://" + ip + ":" + port);
            }
            catch
            {
                // адрес молчит — это нормально, идём дальше
            }
            finally
            {
                limit.Release();
            }
        }).ToArray();

        try
        {
            Task.WaitAny(new[] { found.Task, Task.WhenAll(tasks) }, TimeSpan.FromSeconds(12));
        }
        catch
        {
            // время вышло — считаем, что не нашли
        }

        return found.Task.IsCompletedSuccessfully ? found.Task.Result ?? "" : "";
    }

    /// Для журнала: человеческая подпись сети.
    public static string Describe(string spec)
    {
        var ranges = Parse(spec);
        return ranges.Count == 0 ? "не задана" : spec.Trim();
    }

    /// Привести адрес к рабочему виду: без схемы — http, без порта — свой порт.
    /// Люди пишут «192.168.100.128» — программа должна понимать и так.
    public static string Normalize(string url, int port)
    {
        var text = (url ?? "").Trim();
        if (text.Length == 0) return "";

        if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            text = "http://" + text;
        }

        var schemeEnd = text.IndexOf("://", StringComparison.Ordinal) + 3;
        var rest = text[schemeEnd..];
        var slash = rest.IndexOf('/');
        var hostPart = slash >= 0 ? rest[..slash] : rest;
        var tail = slash >= 0 ? rest[slash..] : "";

        if (!hostPart.Contains(':')) hostPart += ":" + port;

        return text[..schemeEnd] + hostPart + tail;
    }

    /// Это адрес этого же ПК? Тогда опрашивать себя бессмысленно.
    public static bool IsLocal(string host)
    {
        if (!IPAddress.TryParse((host ?? "").Trim(), out var ip)) return false;
        if (IPAddress.IsLoopback(ip)) return true;

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                foreach (var addr in nic.GetIPProperties().UnicastAddresses)
                {
                    if (addr.Address.Equals(ip)) return true;
                }
            }
        }
        catch
        {
            // не смогли прочитать интерфейсы — считаем, что адрес чужой
        }

        return false;
    }

    /// Свой внешний адрес: спрашиваем у службы определения IP, запасная — вторая.
    /// Нужен приёмнику, чтобы сообщить источнику, куда слать статус.
    public static string ExternalIp()
    {
        var services = new[]
        {
            "https://api.ipify.org",
            "https://ifconfig.me/ip",
            "https://icanhazip.com"
        };

        foreach (var service in services)
        {
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                var text = client.GetStringAsync(service).GetAwaiter().GetResult().Trim();
                if (IPAddress.TryParse(text, out var ip) &&
                    ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    return text;
                }
            }
            catch
            {
                // служба не ответила — пробуем следующую
            }
        }

        return "";
    }

    private static bool TryIp(string text, out uint value)
    {
        value = 0;
        if (!IPAddress.TryParse((text ?? "").Trim(), out var ip)) return false;
        if (ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        value = ToUInt(ip);
        return true;
    }

    private static uint ToUInt(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    private static IPAddress FromUInt(uint value) => new(new[]
    {
        (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value
    });

    private static bool IsLoopbackOrZero(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        return (bytes[0] == 127) || (bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0 && bytes[3] == 0);
    }
}
