/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.Diagnostics;

namespace SiaAIStatus.Services;

/// Наблюдение за DeepSeek — только по плагину активности (@local/dsh-activity-api).
///
/// Плагин сам сверяет открытый ход каждой живой сессии DeepSeek Harness и отдаёт
/// в GET /activity готовые поля busy и phase. Это тот же источник, что у виджета
/// DshActivityWidget: busy=true — чат работает; busy=false — ход уже закрыт.
///
/// Файл сессии и время его изменения для определения состояния НЕ читаются: он
/// обновляется рывками, и во время долгих раздумий модели или инструментов старая
/// эвристика показывала «Ответ готов», пока Харнес ещё работал. Если плагин не
/// ответил, честное состояние — «Нет связи», а не догадка по времени файла.
public static class DeepSeekProbe
{
    /// Фазу done плагин держит 60 секунд после закрытия последнего хода.
    /// Нужна только как запасной вариант для ответа без поля phase.
    private static readonly TimeSpan FinishedWindow = TimeSpan.FromSeconds(60);

    private static DateTime _lastErrorReport = DateTime.MinValue;
    private static string _lastErrorText = "";

    /// Сколько процессов DeepSeek Harness сейчас живо (нужно только чтобы отличить
    /// «не запущен» от «запущен, но плагин активности молчит»).
    public static int ProcessCount()
    {
        var count = 0;
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (process.ProcessName.Contains("DeepSeek", StringComparison.OrdinalIgnoreCase)) count++;
            }
            catch
            {
                // Процесс мог закрыться, пока читали список.
            }
            finally
            {
                process.Dispose();
            }
        }

        return count;
    }

    /// Состояние по уже прочитанному ответу плагина.
    /// busy и phase — главные; lastBusyAt используется только для старого ответа без phase.
    /// updatedAt НЕ является временем остановки: он обновляется на каждом запросе.
    public static AgentState Evaluate(DshActivity activity, int processes, out string note)
    {
        if (activity.Ok)
        {
            var phase = (activity.Phase ?? "").Trim().ToLowerInvariant();

            if (activity.Busy || phase == "working")
            {
                note = "работает";
                return AgentState.Working;
            }

            // Ход закрыт: плагин отдаёт done в первые 60 секунд после конца, затем idle.
            // Внутри программы это разные поводы для звука, но на экране — «Не работает».
            if (phase == "done")
            {
                note = "не работает";
                return AgentState.Finished;
            }

            if (phase == "idle")
            {
                note = "не работает";
                return AgentState.Idle;
            }

            // Старый плагин без phase: верим только реальному времени конца хода.
            if (activity.LastBusyAt is { } stopped &&
                DateTimeOffset.UtcNow - stopped <= FinishedWindow)
            {
                note = "не работает";
                return AgentState.Finished;
            }

            note = "не работает";
            return AgentState.Idle;
        }

        // Плагина нет или он не ответил. По файлам сессий не гадаем.
        if (processes == 0)
        {
            note = "DeepSeek на этом ПК не запущен";
            return AgentState.Off;
        }

        note = "DeepSeek запущен, но плагин активности не отвечает"
               + (string.IsNullOrWhiteSpace(activity.Error) ? "" : ": " + activity.Error);
        return AgentState.Error;
    }

    /// Свежий опрос плагина активности.
    public static AgentState Read(string? activityUrl, out string note, out string provider, out string model,
        out string programId, out string programLabel)
    {
        var activity = DshActivityProbe.Read(activityUrl);
        provider = activity.Provider;
        model = activity.Model;
        // Источник сигнала — плагин DeepSeek Harness. Провайдер модели (например, opencode-go)
        // не является названием работающей программы и здесь для этого не используется.
        programId = activity.Ok ? AgentChannel.DeepSeekHarnessId : "";
        programLabel = activity.Ok ? AgentChannel.DeepSeekHarnessLabel : "";
        var state = Evaluate(activity, ProcessCount(), out note);
        if (state == AgentState.Error) Report(note);
        return state;
    }

    private static void Report(string text)
    {
        // Одна и та же беда в журнале — не чаще раза в 10 минут.
        if (text == _lastErrorText && DateTime.UtcNow - _lastErrorReport < TimeSpan.FromMinutes(10)) return;

        _lastErrorText = text;
        _lastErrorReport = DateTime.UtcNow;
        Program.Log("DeepSeek: " + text);
    }
}
