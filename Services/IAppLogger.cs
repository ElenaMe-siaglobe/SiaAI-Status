/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaAIStatus.Services;

/// <summary>Единый маленький журнал для сервисов (тот же контракт, что в SiaPLC-Flasher).</summary>
public interface IAppLogger
{
    string FilePath { get; }
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? exception = null);
}

public sealed class StatusLogger : IAppLogger
{
    public string FilePath => Path.Combine(AppContext.BaseDirectory, "SiaAI-Status.log");

    public void Info(string message) => Program.Log(message);
    public void Warn(string message) => Program.Log("ВНИМАНИЕ: " + message);
    public void Error(string message, Exception? exception = null)
        => Program.Log("ОШИБКА: " + message + (exception is null ? "" : " — " + exception.Message));
}
