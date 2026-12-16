/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using Avalonia;
using SiaAIStatus.Services;

namespace SiaAIStatus;

/// Вход в программу. Одна копия на ПК: вторая просит первую показать окно и уходит.
internal static class Program
{
    public const string ProgramId = "SiaAI-Status";
    private const string MutexName = @"Local\SiaAI-Status_SingleInstance";
    private static Mutex? _mutex;

    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log("ОШИБКА: " + e.ExceptionObject);

        _mutex = new Mutex(true, MutexName, out var created);

        if (!created)
        {
            AskShowWindow();
            return;
        }

        // Токен пишем до окна: вторая копия должна найти его сразу.
        ApiServer.EnsureToken();

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            Log("СТАРТ: " + ex);
            throw;
        }
        finally
        {
            try { _mutex.ReleaseMutex(); } catch { }
            _mutex.Dispose();
        }

        GC.KeepAlive(_mutex);
    }

    /// Вторая копия: просит первую развернуть окно. Токен берём самый свежий.
    private static void AskShowWindow()
    {
        var port = AppConfig.Load().Port;

        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                var token = File.Exists(ApiServer.TokenPath)
                    ? File.ReadAllText(ApiServer.TokenPath).Trim()
                    : "";

                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
                var url = "http://127.0.0.1:" + port + "/api/window?token=" + Uri.EscapeDataString(token);
                using var content = new StringContent("{}", Encoding.UTF8, "application/json");
                http.PostAsync(url, content).GetAwaiter().GetResult();
                return;
            }
            catch
            {
                Thread.Sleep(300);
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

    /// Один журнал программы: <Program>.log рядом с exe, иначе в LOCALAPPDATA.
    public static void Log(string message)
    {
        var line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + message + Environment.NewLine;

        try
        {
            File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.log"), line);
            return;
        }
        catch { }

        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SiaGlobe", "SiaAI-Status");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "SiaAI-Status.log"), line);
        }
        catch { }
    }
}
