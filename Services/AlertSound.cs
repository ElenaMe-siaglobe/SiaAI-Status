/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SiaAIStatus.Services;

/// Звук приёмника: короткий сигнал «работает» и низкий «пропал».
/// Волна собирается в памяти, PlaySound играет её без файлов и без пакетов.
public static class AlertSound
{
    private const uint SndAsync = 0x0001;
    private const uint SndMemory = 0x0004;
    private const uint SndNoDefault = 0x0002;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern bool PlaySound(IntPtr data, IntPtr module, uint flags);

    /// DeepSeek начал работать: два светлых тона вверх.
    public static void Alive() => Play(new[] { (880.0, 110), (1320.0, 140) });

    /// DeepSeek перестал работать или связь потеряна: низкий тон вниз.
    public static void Down() => Play(new[] { (520.0, 160), (330.0, 240) });

    private static void Play((double Hz, int Ms)[] notes)
    {
        try
        {
            var wav = Build(notes);
            var handle = GCHandle.Alloc(wav, GCHandleType.Pinned);
            PlaySound(handle.AddrOfPinnedObject(), IntPtr.Zero, SndMemory | SndAsync | SndNoDefault);
            // Буфер освобождает сборщик после окончания звука: PlaySound копирует данные.
            System.Threading.Tasks.Task.Delay(1500).ContinueWith(_ =>
            {
                try { handle.Free(); } catch { }
            });
        }
        catch (Exception ex)
        {
            Program.Log("звук: " + ex.Message);
        }
    }

    private static byte[] Build((double Hz, int Ms)[] notes)
    {
        const int rate = 22050;
        var total = 0;
        foreach (var (_, ms) in notes) total += rate * ms / 1000;

        using var ms2 = new MemoryStream(44 + total * 2);
        using var w = new BinaryWriter(ms2);
        var dataBytes = total * 2;

        w.Write("RIFF"u8.ToArray());
        w.Write(36 + dataBytes);
        w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray());
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(rate);
        w.Write(rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8.ToArray());
        w.Write(dataBytes);

        foreach (var (hz, ms) in notes)
        {
            var count = rate * ms / 1000;
            for (var i = 0; i < count; i++)
            {
                // Плавное окно, чтобы сигнал не щёлкал по краям.
                var t = (double)i / count;
                var fade = Math.Min(1.0, Math.Min(t * 12, (1 - t) * 12));
                var v = Math.Sin(2 * Math.PI * hz * i / rate) * 0.35 * fade;
                w.Write((short)(v * short.MaxValue));
            }
        }

        w.Flush();
        return ms2.ToArray();
    }
}
