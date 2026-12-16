using System.IO;
using System.Windows.Media;
using QuickUpload.Models;

namespace QuickUpload.Services;

public static class SoundService
{
    private static readonly string SoundsDir = Path.Combine(AppSettings.SettingsDirectory, "sounds");
    private static double _cachedVolume = -1;
    private static DateTime _lastHoverUtc = DateTime.MinValue;

    private static readonly MediaPlayer[] HoverPlayers = { new(), new(), new() };
    private static int _hoverSlot = 0;
    private static readonly MediaPlayer ClickPlayer = new();
    private static readonly MediaPlayer OpenPlayer = new();
    private static bool _initialized = false;

    public static void PlayHover(AppSettings settings)
    {
        if (!settings.EnableSounds || !settings.HoverSound) return;

        var now = DateTime.UtcNow;
        if ((now - _lastHoverUtc).TotalMilliseconds < 65) return;
        _lastHoverUtc = now;

        EnsureSounds(settings.SoundVolume);
        try
        {
            var player = HoverPlayers[_hoverSlot];
            _hoverSlot = (_hoverSlot + 1) % HoverPlayers.Length;
            player.Position = TimeSpan.Zero;
            player.Play();
        }
        catch { }
    }

    public static void PlayClick(AppSettings settings)
    {
        if (!settings.EnableSounds || !settings.ClickSound) return;

        EnsureSounds(settings.SoundVolume);
        try
        {
            ClickPlayer.Position = TimeSpan.Zero;
            ClickPlayer.Play();
        }
        catch { }
    }

    public static void PlayPopupOpen(AppSettings settings)
    {
        if (!settings.EnableSounds || !settings.ClickSound) return;

        EnsureSounds(settings.SoundVolume);
        try
        {
            OpenPlayer.Position = TimeSpan.Zero;
            OpenPlayer.Play();
        }
        catch { }
    }

    private static void EnsureSounds(double volume)
    {
        if (!_initialized)
        {
            Directory.CreateDirectory(SoundsDir);
            string hoverPath = Path.Combine(SoundsDir, "hover.wav");
            string clickPath = Path.Combine(SoundsDir, "click.wav");
            string openPath = Path.Combine(SoundsDir, "open.wav");

            if (!File.Exists(hoverPath))
                File.WriteAllBytes(hoverPath, BuildSweepWav(900, 1180, 32, 0.35));
            if (!File.Exists(clickPath))
                File.WriteAllBytes(clickPath, BuildTwoNoteWav(660, 990, 45, 80, 0.45));
            if (!File.Exists(openPath))
                File.WriteAllBytes(openPath, BuildSweepWav(480, 720, 50, 0.35));

            foreach (var p in HoverPlayers)
                p.Open(new Uri(hoverPath, UriKind.Absolute));
            ClickPlayer.Open(new Uri(clickPath, UriKind.Absolute));
            OpenPlayer.Open(new Uri(openPath, UriKind.Absolute));

            _initialized = true;
        }

        if (Math.Abs(_cachedVolume - volume) > 0.01)
        {
            _cachedVolume = volume;
            foreach (var p in HoverPlayers)
                p.Volume = volume;
            ClickPlayer.Volume = volume;
            OpenPlayer.Volume = volume;
        }
    }

    private static byte[] BuildSweepWav(double startHz, double endHz, int durationMs, double amplitude)
    {
        const int sampleRate = 44100;
        int sampleCount = sampleRate * durationMs / 1000;
        var samples = new short[sampleCount];

        double phase = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            double t = (double)i / sampleCount;
            double freq = startHz + (endHz - startHz) * t;
            double env = Math.Sin(Math.PI * t) * (1.0 - t * 0.3);
            phase += 2.0 * Math.PI * freq / sampleRate;
            samples[i] = (short)(Math.Sin(phase) * env * amplitude * short.MaxValue);
        }

        return EncodePcm16Wav(samples, sampleRate);
    }

    private static byte[] BuildTwoNoteWav(double hz1, double hz2, int ms1, int ms2, double amplitude)
    {
        const int sampleRate = 44100;
        int n1 = sampleRate * ms1 / 1000;
        int n2 = sampleRate * ms2 / 1000;
        var samples = new short[n1 + n2];

        double phase = 0;
        for (int i = 0; i < n1; i++)
        {
            double t = (double)i / n1;
            double env = Math.Sin(Math.PI * t);
            phase += 2.0 * Math.PI * hz1 / sampleRate;
            samples[i] = (short)(Math.Sin(phase) * env * amplitude * short.MaxValue);
        }

        phase = 0;
        for (int i = 0; i < n2; i++)
        {
            double t = (double)i / n2;
            double env = (1.0 - t) * Math.Min(1.0, t * 8.0);
            phase += 2.0 * Math.PI * hz2 / sampleRate;
            samples[n1 + i] = (short)(Math.Sin(phase) * env * amplitude * short.MaxValue);
        }

        return EncodePcm16Wav(samples, sampleRate);
    }

    private static byte[] EncodePcm16Wav(short[] samples, int sampleRate)
    {
        int dataBytes = samples.Length * 2;
        using var ms = new MemoryStream(44 + dataBytes);
        using var bw = new BinaryWriter(ms);

        bw.Write("RIFF"u8.ToArray());
        bw.Write(36 + dataBytes);
        bw.Write("WAVE"u8.ToArray());
        bw.Write("fmt "u8.ToArray());
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)1);
        bw.Write(sampleRate);
        bw.Write(sampleRate * 2);
        bw.Write((short)2);
        bw.Write((short)16);
        bw.Write("data"u8.ToArray());
        bw.Write(dataBytes);

        foreach (var s in samples)
        {
            bw.Write(s);
        }

        return ms.ToArray();
    }
}
