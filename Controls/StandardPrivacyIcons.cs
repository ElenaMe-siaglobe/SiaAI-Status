/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: https://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using Avalonia.Media;

namespace SiaAIStatus.Controls;

/// <summary>
/// Пара кнопки приватности SiaGlobe.UI.Standard (ICON-004-1 / ICON-004-2):
/// перечёркнутый глаз — данные скрыты; открытый — показаны. Контуры дословно
/// из реестра стандарта, поле 24×24, штрих 1.75.
/// </summary>
public static class StandardPrivacyIcons
{
    public const string HiddenCode = "ICON-004-1";
    public const string ShownCode = "ICON-004-2";

    private static readonly string HiddenPath = string.Join(" ",
        "M3 3l18 18",
        "M10.6 5.2A10.8 10.8 0 0 1 12 5c4.4 0 8 3.3 10 7-0.9 1.6-2.2 3.2-3.8 4.4",
        "M6.3 6.3C4.2 7.8 2.8 10 2 12c2 3.7 5.6 7 10 7 1.5 0 3-.4 4.3-1",
        "M9.9 9.9a3 3 0 0 0 4.2 4.2");

    private static readonly string ShownPath = string.Join(" ",
        "M 2.88,12 C 5.16,7.44 8.35,5.61 12,5.61 C 15.65,5.61 18.84,7.44 21.12,12 C 18.84,16.56 15.65,18.39 12,18.39 C 8.35,18.39 5.16,16.56 2.88,12",
        "M 14.74,12 A 2.74,2.74 0 1,1 9.26,12 A 2.74,2.74 0 0,1 14.74,12");

    public static string Code(bool hidden) => hidden ? HiddenCode : ShownCode;
    public static string PathData(bool hidden) => hidden ? HiddenPath : ShownPath;
    public static Geometry Geometry(bool hidden) => StreamGeometry.Parse(PathData(hidden));
}
