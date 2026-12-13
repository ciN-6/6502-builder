// PROTOTYPE, jetable.
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL3;

namespace Spike;

/// <summary>Our own declaration of MIX_LoadRawAudio: the C function takes <c>const SDL_AudioSpec *</c>.</summary>
public static unsafe partial class MixNative
{
    [LibraryImport("SDL3_mixer", EntryPoint = "MIX_LoadRawAudio")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    public static unsafe partial IntPtr LoadRawAudio(IntPtr mixer, IntPtr data, nuint datalen, SDL.AudioSpec* spec);
}

public static class Sound
{
    public const int Rate = 48000;

    public static SDL.AudioSpec MonoFloat => new() { Format = SDL.AudioFormat.AudioF32LE, Channels = 1, Freq = Rate };
    public static SDL.AudioSpec StereoFloat => new() { Format = SDL.AudioFormat.AudioF32LE, Channels = 2, Freq = Rate };

    /// <summary>A square-wave beep with a short attack and release, like a piezo buzzer.</summary>
    public static float[] Beep(double hz, int ms, float amplitude = 0.4f)
    {
        var n = Rate * ms / 1000;
        var samples = new float[n];
        var ramp = Rate / 200; // 5 ms
        for (var i = 0; i < n; i++)
        {
            var phase = (i * hz / Rate) % 1.0;
            var env = Math.Min(1f, Math.Min(i, n - 1 - i) / (float)ramp);
            samples[i] = (phase < 0.5 ? amplitude : -amplitude) * env;
        }
        return samples;
    }

    /// <summary>Loads float PCM through our own MIX_LoadRawAudio declaration (SDL_mixer copies the data).</summary>
    public static unsafe IntPtr LoadRaw(IntPtr mixer, float[] samples)
    {
        var spec = MonoFloat;
        fixed (float* p = samples)
            return MixNative.LoadRawAudio(mixer, (IntPtr)p, (nuint)(samples.Length * sizeof(float)), &spec);
    }

    /// <summary>The other workaround: wrap the PCM in an in-memory WAV (IEEE float) and use MIX_LoadAudioIO.</summary>
    public static unsafe IntPtr LoadAsWav(IntPtr mixer, float[] samples)
    {
        var wav = Wav(samples);
        fixed (byte* p = wav)
        {
            var io = SDL.IOFromConstMem((IntPtr)p, (nuint)wav.Length);
            return Mixer.LoadAudioIO(mixer, io, predecode: true, closeio: true);
        }
    }

    public static byte[] Wav(float[] samples)
    {
        var data = samples.Length * 4;
        using var ms = new MemoryStream(44 + data);
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + data); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)3); w.Write((short)1); // IEEE float, mono
        w.Write(Rate); w.Write(Rate * 4); w.Write((short)4); w.Write((short)32);
        w.Write("data"u8); w.Write(data);
        foreach (var s in samples) w.Write(s);
        return ms.ToArray();
    }

    /// <summary>Pulls <paramref name="frames"/> stereo frames out of a memory mixer.</summary>
    public static unsafe float[] Generate(IntPtr mixer, int frames)
    {
        var buf = new float[frames * 2];
        fixed (float* p = buf)
        {
            var got = Mixer.Generate(mixer, (IntPtr)p, buf.Length * sizeof(float));
            if (got < 0) throw new InvalidOperationException("MIX_Generate: " + SDL.GetError());
        }
        return buf;
    }

    public static double Rms(ReadOnlySpan<float> s)
    {
        double sum = 0;
        foreach (var x in s) sum += x * x;
        return s.Length == 0 ? 0 : Math.Sqrt(sum / s.Length);
    }

    public static unsafe IntPtr CreateMemoryMixer()
    {
        var spec = StereoFloat;
        return Mixer.CreateMixer((IntPtr)(&spec));
    }

    public static string Decoders()
    {
        var names = new List<string>();
        for (var i = 0; i < Mixer.GetNumAudioDecoders(); i++) names.Add(Mixer.GetAudioDecoder(i) ?? "?");
        return string.Join(", ", names);
    }
}
