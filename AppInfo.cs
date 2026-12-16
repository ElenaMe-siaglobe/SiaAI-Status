/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Diagnostics;

namespace SiaAIStatus;

/// <summary>Идентичность программы читается из метаданных собственного exe (как в SiaPLC-Flasher).</summary>
public static class AppInfo
{
    private static FileVersionInfo? _info;

    public static string ExePath =>
        Environment.ProcessPath
        ?? Path.Combine(AppContext.BaseDirectory, AppDomain.CurrentDomain.FriendlyName + ".exe");

    private static FileVersionInfo Info
    {
        get
        {
            if (_info is not null) return _info;
            try { _info = FileVersionInfo.GetVersionInfo(ExePath); }
            catch { _info = null!; }
            return _info!;
        }
    }

    public static string Name
    {
        get
        {
            var name = Info?.ProductName;
            return !string.IsNullOrWhiteSpace(name) ? name! : Path.GetFileNameWithoutExtension(ExePath);
        }
    }

    public static string Version
    {
        get
        {
            var version = Info?.ProductVersion;
            if (string.IsNullOrWhiteSpace(version)) version = Info?.FileVersion;
            if (string.IsNullOrWhiteSpace(version)) return "0.0.0";
            var plus = version!.IndexOf('+');
            return plus > 0 ? version.Substring(0, plus) : version;
        }
    }

    public static string BuildMode
    {
        get
        {
            var version = Info?.ProductVersion ?? "";
            var plus = version.IndexOf('+');
            if (plus < 0 || plus + 1 >= version.Length) return Mode;
            var tail = version.Substring(plus + 1).Trim().ToLowerInvariant();
            return tail.Contains("debug") ? "debug" : tail.Contains("release") ? "release" : Mode;
        }
    }

    public static string Description => Info?.FileDescription ?? "";

    public static string Mode
    {
        get
        {
#if DEBUG
            return "debug";
#else
            return "release";
#endif
        }
    }

    public static bool IsDebug => Mode == "debug";
}
