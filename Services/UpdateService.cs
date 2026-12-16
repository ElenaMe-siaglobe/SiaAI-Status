/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Diagnostics;

namespace SiaAIStatus.Services;

/// <summary>Запускает SiaUpdater.exe рядом с программой; сам архивы не скачивает.</summary>
public static class UpdateService
{
    public static bool Start(bool silent, IAppLogger? log = null)
    {
        try
        {
            var dir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            var updater = Path.Combine(dir, "SiaUpdater.exe");
            if (!File.Exists(updater))
            {
                log?.Warn("SiaUpdater.exe не найден рядом с программой");
                return false;
            }

            var exePath = Environment.ProcessPath ?? Path.Combine(dir, "SiaAI-Status.exe");
            var psi = new ProcessStartInfo
            {
                FileName = updater,
                WorkingDirectory = dir,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var arg in new[]
                     {
                         "--check", "--id", Program.ProgramId, "--dir", dir,
                         "--exe", exePath, "--pid", Environment.ProcessId.ToString(),
                         "--version", AppInfo.Version, "--mode", AppInfo.BuildMode,
                         "--name", "SiaAI-Status", "--kill", "SiaAI-Status.exe",
                         "--log", silent ? "--auto" : "--show",
                     })
            {
                psi.ArgumentList.Add(arg);
            }

            log?.Info(silent ? "проверка обновления (тихо)" : "проверка обновления по кнопке");
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            log?.Warn("проверка обновления не запущена: " + ex.Message);
            return false;
        }
    }
}
