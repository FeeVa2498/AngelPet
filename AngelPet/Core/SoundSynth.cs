using System;
using System.IO;

namespace AngelPet.Core;

/// <summary>
/// Tạo âm thanh bằng code (không cần file .wav): tiếng sủa, chuông leng keng, đệm nảy...
/// Trả về file WAV 16-bit mono dạng byte[].
/// </summary>
public static class SoundSynth
{
    const int Rate = 22050;

    public static byte[] Bark(double pitch = 1.0)
    {
        double dur = 0.22;
        var s = new double[(int)(Rate * dur)];
        var rnd = new Random(7);
        double phase = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = (double)i / s.Length;
            double f = (760 - 330 * t) * pitch;
            phase += 2 * Math.PI * f / Rate;
            double env = Math.Min(1, i / (Rate * 0.008)) * Math.Pow(1 - t, 1.8);
            double tone = 0.55 * Math.Sin(phase) + 0.3 * Math.Sin(2 * phase + 0.4) + 0.18 * Math.Sin(3 * phase);
            double noise = (rnd.NextDouble() * 2 - 1) * 0.25 * (1 - t);
            s[i] = (tone + noise) * env;
        }
        return Wav(LowPass(s, 0.45), 0.5);
    }

    public static byte[] Jingle()
    {
        double dur = 0.45;
        var s = new double[(int)(Rate * dur)];
        double[] hits = { 0, 0.07 };
        double[] freqs = { 2637, 3951, 5274 };
        foreach (var h in hits)
            for (int i = (int)(h * Rate); i < s.Length; i++)
            {
                double t = (i - h * Rate) / Rate;
                double env = Math.Exp(-t * 11);
                double v = 0;
                for (int k = 0; k < freqs.Length; k++) v += Math.Sin(2 * Math.PI * freqs[k] * t) / (k + 1.5);
                s[i] += v * env * 0.6;
            }
        return Wav(s, 0.28);
    }

    public static byte[] Boing()
    {
        double dur = 0.45;
        var s = new double[(int)(Rate * dur)];
        double phase = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = (double)i / Rate;
            double f = 150 + 330 * (t / dur) + 25 * Math.Sin(t * 60);
            phase += 2 * Math.PI * f / Rate;
            s[i] = Math.Sin(phase) * Math.Exp(-t * 5);
        }
        return Wav(s, 0.45);
    }

    public static byte[] Pop()
    {
        double dur = 0.09;
        var s = new double[(int)(Rate * dur)];
        double phase = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = (double)i / s.Length;
            phase += 2 * Math.PI * (1100 - 750 * t) / Rate;
            s[i] = Math.Sin(phase) * (1 - t);
        }
        return Wav(s, 0.4);
    }

    public static byte[] Chomp()
    {
        double dur = 0.26;
        var s = new double[(int)(Rate * dur)];
        var rnd = new Random(3);
        for (int i = 0; i < s.Length; i++)
        {
            double t = (double)i / Rate;
            double e1 = t < 0.06 ? Math.Exp(-t * 60) : 0;
            double t2 = t - 0.13;
            double e2 = t2 > 0 && t2 < 0.06 ? Math.Exp(-t2 * 60) : 0;
            s[i] = (rnd.NextDouble() * 2 - 1) * (e1 + e2);
        }
        return Wav(LowPass(LowPass(s, 0.3), 0.3), 0.6);
    }

    public static byte[] Sparkle()
    {
        double dur = 0.5;
        var s = new double[(int)(Rate * dur)];
        double[] notes = { 1568, 2093, 2637, 3136 };
        for (int n = 0; n < notes.Length; n++)
        {
            int start = (int)(n * 0.07 * Rate);
            for (int i = start; i < s.Length; i++)
            {
                double t = (double)(i - start) / Rate;
                s[i] += Math.Sin(2 * Math.PI * notes[n] * t) * Math.Exp(-t * 9) * 0.5;
            }
        }
        return Wav(s, 0.25);
    }

    public static byte[] Whine()
    {
        double dur = 0.5;
        var s = new double[(int)(Rate * dur)];
        double phase = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = (double)i / s.Length;
            double f = 900 + 250 * Math.Sin(t * Math.PI) - 200 * t;
            phase += 2 * Math.PI * f / Rate;
            double env = Math.Sin(Math.PI * t);
            s[i] = (Math.Sin(phase) + 0.2 * Math.Sin(2 * phase)) * env;
        }
        return Wav(s, 0.22);
    }

    static double[] LowPass(double[] s, double a)
    {
        var o = new double[s.Length];
        double y = 0;
        for (int i = 0; i < s.Length; i++) { y += a * (s[i] - y); o[i] = y; }
        return o;
    }

    static byte[] Wav(double[] samples, double volume)
    {
        double peak = 1e-6;
        foreach (var v in samples) peak = Math.Max(peak, Math.Abs(v));
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int dataLen = samples.Length * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + dataLen); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(dataLen);
        foreach (var v in samples)
            w.Write((short)Math.Clamp(v / peak * volume * 32767, -32767, 32767));
        w.Flush();
        return ms.ToArray();
    }
}
