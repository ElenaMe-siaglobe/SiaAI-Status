/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace SiaAIStatus;

/// Иконка программы рисуется сама: тёмный круг, белое кольцо и цветной круг статуса —
/// как круглый индикатор в виджете активности. Набор значков кита не используется.
public static class StatusIcon
{
    private static readonly Dictionary<string, WindowIcon> Cache = new();

    /// Иконка под цвет статуса: зелёный — работает, синий — ответ готов и т. д.
    public static WindowIcon? Create(string color, int size = 64)
    {
        try
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(color + "/" + size, out var cached)) return cached;
            }

            var icon = Draw(color, size);
            if (icon is null) return null;

            lock (Cache)
            {
                Cache[color + "/" + size] = icon;
            }

            return icon;
        }
        catch (Exception ex)
        {
            Program.Log("иконка: " + ex.Message);
            return null;
        }
    }

    private static WindowIcon? Draw(string color, int size)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            var center = new Point(size / 2.0, size / 2.0);
            var outer = size * 0.47;
            var ring = size * 0.295;
            var inner = size * 0.235;

            context.DrawEllipse(new SolidColorBrush(Color.Parse("#0B1220")), null, center, outer, outer);
            context.DrawEllipse(Brushes.White, null, center, ring, ring);
            context.DrawEllipse(new SolidColorBrush(Color.Parse(color)), null, center, inner, inner);
        }

        using var png = new MemoryStream();
        bitmap.Save(png);
        var bytes = Ico(png.ToArray(), size);
        return new WindowIcon(new MemoryStream(bytes));
    }

    /// ICO с одной PNG-картинкой: так Windows показывает значок и в окне, и в трее.
    private static byte[] Ico(byte[] png, int size)
    {
        using var result = new MemoryStream();
        using var writer = new BinaryWriter(result);

        writer.Write((short)0);          // зарезервировано
        writer.Write((short)1);          // тип: значок
        writer.Write((short)1);          // одна картинка

        writer.Write((byte)size);
        writer.Write((byte)size);
        writer.Write((byte)0);           // цветов нет
        writer.Write((byte)0);           // зарезервировано
        writer.Write((short)1);          // плоскостей
        writer.Write((short)32);         // бит на точку
        writer.Write(png.Length);
        writer.Write(22);                // смещение данных
        writer.Write(png);

        writer.Flush();
        return result.ToArray();
    }
}
