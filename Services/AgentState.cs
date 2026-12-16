/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
namespace SiaAIStatus.Services;

/// Внутреннее состояние DeepSeek. Наружу — на экран, в трей и в плашку — выходят
/// только два слова: «Работает» или «Не работает».
public enum AgentState
{
    Off,        // DeepSeek не запущен
    Idle,       // ход закрыт, ждёт новой задачи
    Working,    // идёт ход: чат работает (busy = true)
    Finished,   // ход только что закрыт (плагин отдаёт phase = done)
    Error       // DeepSeek запущен, но плагин активности не отвечает
}

/// Единые правила показа: код для сети, два слова для человека, цвет и звук.
public static class AgentStatus
{
    public static string Code(AgentState state) => state switch
    {
        AgentState.Off => "off",
        AgentState.Idle => "idle",
        AgentState.Working => "working",
        AgentState.Finished => "finished",
        _ => "error"
    };

    /// Код из строки (в том числе старые «running»/«offline» и прежние коды других помощников).
    /// Всё, что не «working», для человека означает одно: «Не работает».
    public static string Normalize(string code) => (code ?? "").Trim().ToLowerInvariant() switch
    {
        "running" => "working",
        "working" => "working",
        "finished" => "finished",
        _ => "idle"
    };

    /// Оповещения — о начале работы и о завершении хода.
    /// Оба показываются одной парой слов: «Работает» / «Не работает».
    public static bool IsNotifyState(string code) => Normalize(code) is "working" or "finished";

    /// Единственные надписи состояния в программе — из языкового пакета lang/*.json.
    public static string Label(string code) => Localization.T(Normalize(code) == "working" ? "status.working" : "status.not_working");

    public static string Color(string code) => Normalize(code) == "working" ? "#22C55E" : "#EF4444";

    public static string Soft(string code) => Normalize(code) == "working" ? "#E8F7EE" : "#FDECEC";
}
