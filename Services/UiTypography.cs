/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;

namespace SiaAIStatus.Services;

/// <summary>
/// Единая типографика SiaAI-Status от базового размера настроек. K = FontSize / 20:
/// все токены — проектное значение при базе 20 px, умноженное на K. Поэтому
/// основной текст, подписи, поля, кнопки и журнал растут одной пропорцией,
/// а не остаются захардкоженными 12–13 px. Сетка окна масштабируется отдельно
/// только значением Zoom.
/// </summary>
public static class UiTypography
{
    public const double Reference = 20.0;

    public static double BaseSize => Math.Clamp(StatusService.Current.Config.FontSize, 14, 32);
    public static double K => BaseSize / Reference;

    public static double Px(double designPxAt20) => Math.Round(designPxAt20 * K * 100, MidpointRounding.AwayFromZero) / 100;

    /// <summary>Пересчитать динамические ресурсы шрифтов окна от cfg.FontSize.</summary>
    public static void Apply(double fontSize)
    {
        if (Application.Current is not { } app) return;
        var k = Math.Clamp(fontSize, 14, 32) / Reference;
        double P(double designAt20) => Math.Round(designAt20 * k * 100, MidpointRounding.AwayFromZero) / 100;
        var r = app.Resources;
        r["FlFontBase"] = P(20);       // основной рабочий текст, роль-комбобокс
        r["FlFontControl"] = P(18);    // поля, кнопки, список и таблица
        r["FlFontSmall"] = P(18);      // пояснения и строки журнала
        r["FlFontCaption"] = P(16);    // тёмные жирные подписи полей и колонок
        r["FlFontH1"] = P(24);         // крупный заголовок/текст сообщения
        r["FlFontH2"] = P(20);         // заголовки карточек
        r["FlFontStatus"] = P(42);     // крупное состояние
        r["FlFontBadge"] = P(20);      // программа · модель одной строкой
        r["FlFontLog"] = P(18);        // строки журнала, моно
        r["FlFontHeaderTitle"] = P(18); // название в шапке
        r["FlFontHeaderSub"] = P(13);  // подзаголовок/вкладки/языки
        r["FlFontFooter"] = P(16);     // подвал и служебные значения
    }
}
