/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SiaAIStatus.Services;

/// <summary>Один адрес приёмника в таблице мест источника: Работа, Дом и т. д.</summary>
public sealed class ReceiverAddress
{
    /// <summary>Понятное имя места, например «Работа» или «Дом».</summary>
    [JsonPropertyName("place")]
    public string Place { get; set; } = "";

    /// <summary>Полный адрес приёмника, например http://192.0.2.10:48850.</summary>
    [JsonPropertyName("url")]
    public string Url { get; set; } = "";

    /// <summary>Отправлять ли статус на этот адрес. Можно включить несколько мест.</summary>
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;
}

/// Рабочие настройки программы: порт, роль, адрес приёмника, интервал и звук.
/// Имя программы и версия здесь не живут — они свойства сборки (exe и csproj).
public sealed class AppConfig
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    /// Порт своего API: один порт — одна программа.
    public int Port { get; set; } = 48850;

    /// Роль: source — на работе, receiver — дома.
    public string Mode { get; set; } = "source";

    /// Куда источник отправляет статус (адрес приёмника), например http://192.0.2.10:48850.
    /// Пусто — приёмник ищется сам в доверенной сети.
    public string ReceiverUrl { get; set; } = "";

    /// <summary>Таблица адресов приёмника: несколько мест (работа, дом) с портами.
    /// Старый одиночный receiver_url при загрузке становится первой строкой.</summary>
    public List<ReceiverAddress> ReceiverAddresses { get; set; } = new();

    /// Адрес источника, который знает приёмник: сюда дом сообщает свой внешний адрес
    /// и отсюда может спрашивать статус сам.
    public string SourceUrl { get; set; } = "";

    /// Доверенная сеть: откуда принимать весть и где искать приёмник.
    /// Варианты записи: 192.168.1.0/24, 192.168.1, 192.168.1.10-50, 10.0.0.7.
    public string TrustedNetwork { get; set; } = "";

    /// Внешний адрес приёмника, который тот сам сообщил источнику.
    /// Источник шлёт статус сюда, когда точный адрес не задан руками.
    public string ReceiverExternal { get; set; } = "";

    /// Как часто источник отправляет статус и как часто приёмник ждёт весть.
    public int IntervalSec { get; set; } = 5;

    /// Сколько секунд состояние должно продержаться, прежде чем уйдёт оповещение.
    /// 0 — отправлять сразу, максимум 10.
    public int NotifyHoldSec { get; set; } = 3;

    /// Подавать звук на приёмнике при смене статуса.
    public bool Sound { get; set; } = true;

    /// Внешний вид и поведение окна — тот же стандарт, что у SiaPLC-Flasher:
    /// палитра из themes/*.json, масштаб (шрифт × зум), старт в трей и развёрнутое окно.
    public string Theme { get; set; } = "kiber-7";
    public string Language { get; set; } = "ru";
    public int FontSize { get; set; } = 20;
    public double Zoom { get; set; } = 1.0;
    public bool StartInTray { get; set; } = true;
    public bool OpenMaximized { get; set; } = false;

    /// Прятать адреса и имена по умолчанию (как hide_ip в SiaPLC-Flasher).
    public bool HideIp { get; set; } = true;

    [JsonIgnore]
    public double UiScale => Math.Clamp(Zoom * (FontSize / 20.0), 0.7, 1.7);

    /// <summary>K = выбранный шрифт / 20. От K масштабируется вся типографика.</summary>
    [JsonIgnore]
    public double FontScale => Math.Clamp(FontSize, 14, 32) / 20.0;

    /// <summary>Только геометрический масштаб окна из «Масштаб, %». Шрифт им не управляется.</summary>
    [JsonIgnore]
    public double UiZoom => Math.Clamp(Zoom, 0.8, 1.4);

    /// Имя этого места — его видно на другом конце.
    public string Machine { get; set; } = "Работа";

    /// Адрес плагина активности DeepSeek — того же, что питает виджет DshActivityWidget.
    /// Пусто — берётся из файла-подсказки %LOCALAPPDATA%\dsh-activity\endpoint.json,
    /// который пишет сам плагин при каждом запуске Харнеса.
    public string DeepSeekActivityUrl { get; set; } = "";

    public static string PathFile => System.IO.Path.Combine(AppContext.BaseDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(PathFile))
            {
                var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(PathFile), Json);
                if (cfg is not null)
                {
                    if (cfg.IntervalSec < 1) cfg.IntervalSec = 1;
                    if (cfg.IntervalSec > 600) cfg.IntervalSec = 600;
                    cfg.NotifyHoldSec = Math.Clamp(cfg.NotifyHoldSec, 0, 10);
                    if (cfg.Port <= 0 || cfg.Port > 65535) cfg.Port = 48850;
                    cfg.Mode = cfg.Mode == "receiver" ? "receiver" : "source";
                    if (string.IsNullOrWhiteSpace(cfg.Theme)) cfg.Theme = "kiber-7";
                    if (string.IsNullOrWhiteSpace(cfg.Language)) cfg.Language = "ru";
                    cfg.FontSize = Math.Clamp(cfg.FontSize <= 0 ? 20 : cfg.FontSize, 14, 32);
                    if (double.IsNaN(cfg.Zoom) || double.IsInfinity(cfg.Zoom) || cfg.Zoom <= 0) cfg.Zoom = 1.0;
                    cfg.Zoom = Math.Clamp(cfg.Zoom, 0.8, 1.4);
                    cfg.NormalizeReceiverAddresses();
                    return cfg;
                }
            }
        }
        catch (Exception ex)
        {
            Program.Log("config: " + ex.Message);
        }

        return new AppConfig();
    }

    /// <summary>Привести таблицу адресов в порядок и поддержать совместимость со старым
    /// одиночным receiver_url. ReceiverUrl всегда указывает на первый включённый адрес;
    /// пустые строки не сохраняются.</summary>
    public void NormalizeReceiverAddresses()
    {
        ReceiverAddresses ??= new List<ReceiverAddress>();
        ReceiverAddresses.RemoveAll(a => a is null);
        foreach (var address in ReceiverAddresses)
        {
            address.Place = (address.Place ?? "").Trim();
            address.Url = (address.Url ?? "").Trim();
        }
        ReceiverAddresses.RemoveAll(a => string.IsNullOrWhiteSpace(a.Url));

        // Старый config.json с одним receiver_url: одна строка таблицы, включённая.
        if (ReceiverAddresses.Count == 0 && !string.IsNullOrWhiteSpace(ReceiverUrl))
        {
            ReceiverAddresses.Add(new ReceiverAddress { Url = ReceiverUrl.Trim(), Enabled = true });
        }

        var firstEnabled = ReceiverAddresses.FirstOrDefault(a => a.Enabled && !string.IsNullOrWhiteSpace(a.Url));
        ReceiverUrl = firstEnabled?.Url ?? "";
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(PathFile, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception ex)
        {
            Program.Log("config save: " + ex.Message);
        }
    }
}
