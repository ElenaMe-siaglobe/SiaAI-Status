/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace SiaAIStatus.Services;

/// Проверка второй стороны: ICMP-пинг и открытость порта.
/// Пинг отвечает на вопрос «виден ли адрес», порт — «пустит ли программа».
public static class NetCheck
{
    /// Разобрать «http://192.168.1.7:48850» на адрес и порт.
    public static (string Host, int Port) Split(string url, int defaultPort)
    {
        var text = (url ?? "").Trim();
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) text = text[7..];
        if (text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) text = text[8..];

        var slash = text.IndexOf('/');
        if (slash >= 0) text = text[..slash];

        var colon = text.LastIndexOf(':');
        if (colon > 0 && int.TryParse(text[(colon + 1)..], out var port) && port > 0 && port <= 65535)
        {
            return (text[..colon], port);
        }

        return (text, defaultPort);
    }

    /// Пинг и порт одной строкой — для журнала и окна.
    public static string Check(string url, int defaultPort)
    {
        var (host, port) = Split(url, defaultPort);
        if (host.Length == 0) return "адрес второй стороны не задан";

        // Свой собственный адрес: ICMP к себе может ругаться, а порт всё равно виден.
        if (NetScan.IsLocal(host))
        {
            return "этот же ПК · порт " + port + ": " + PortPart(host, port);
        }

        var ping = PingPart(host);
        var portText = PortPart(host, port);
        return "пинг " + host + ": " + ping + " · порт " + port + ": " + portText;
    }

    private static string PingPart(string host)
    {
        try
        {
            using var ping = new Ping();
            var ok = 0;
            long total = 0;
            var errors = "";

            for (var i = 0; i < 3; i++)
            {
                var reply = ping.Send(host, 1200);
                if (reply.Status == IPStatus.Success)
                {
                    ok++;
                    total += reply.RoundtripTime;
                }
                else
                {
                    errors = reply.Status.ToString();
                }
            }

            if (ok == 0) return "нет ответа (" + (errors.Length > 0 ? errors : "тишина") + ")";
            return ok + " из 3, " + (total / ok) + " мс";
        }
        catch (Exception ex)
        {
            return "ошибка: " + Short(ex.Message);
        }
    }

    private static string PortPart(string host, int port)
    {
        try
        {
            using var client = new TcpClient();
            var task = client.ConnectAsync(host, port);
            if (!task.Wait(TimeSpan.FromSeconds(2)))
                return "не ответил";

            return client.Connected ? "открыт" : "закрыт";
        }
        catch (Exception ex)
        {
            return "закрыт (" + Short(ex.Message) + ")";
        }
    }

    private static string Short(string text)
    {
        var line = (text ?? "").Trim().Replace(Environment.NewLine, " ");
        return line.Length > 80 ? line[..80] : line;
    }
}
