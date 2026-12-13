// PROTOTYPE, jetable : dotnet run -- [info|play|rawbug|gen]...
using System.Runtime.CompilerServices;
using SDL3;
using Spike;

var modes = args.Length == 0 ? ["info", "rawbug", "gen", "play"] : args;
Console.WriteLine($"OS {Environment.OSVersion}, RID {System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier}, SDL_AUDIO_DRIVER={Environment.GetEnvironmentVariable("SDL_AUDIO_DRIVER") ?? "(unset)"}");
Console.WriteLine($"SDL {V(SDL.GetVersion())}, SDL_mixer {V(Mixer.Version())}");
if (!Mixer.Init()) { Console.WriteLine("MIX_Init failed: " + SDL.GetError()); return 1; }
var exit = 0;
foreach (var mode in modes)
{
    Console.WriteLine($"== {mode}");
    switch (mode)
    {
        case "info": Info(); break;
        case "rawbug": RawBug(); break;
        case "gen": exit |= Gen(); break;
        case "play": exit |= Play(); break;
    }
}
Mixer.Quit();
SDL.Quit();
return exit;

static string V(int v) => $"{v / 1000000}.{v / 1000 % 1000}.{v % 1000}";

static void Info()
{
    var drivers = new List<string>();
    for (var i = 0; i < SDL.GetNumAudioDrivers(); i++) drivers.Add(SDL.GetAudioDriver(i) ?? "?");
    Console.WriteLine("audio drivers compiled in: " + string.Join(", ", drivers));
    Console.WriteLine("decoders: " + Sound.Decoders());
}

static unsafe void RawBug()
{
    var mixer = Sound.CreateMemoryMixer();
    var beep = Sound.Beep(1000, 100);
    var spec = Sound.MonoFloat;
    var specPtr = (IntPtr)(&spec);
    fixed (float* p = beep)
    {
        var len = (nuint)(beep.Length * 4);
        // 1. As SDL3-CS declares it: the natural call passes a pointer to the spec pointer.
        var a = Mixer.LoadRawAudio(mixer, (IntPtr)p, len, in specPtr);
        Console.WriteLine($"binding, in IntPtr(&spec): {(a == 0 ? "NULL, " + SDL.GetError() : "audio " + Describe(mixer, a))}");
        // 2. Same binding, but passing the spec itself reinterpreted as an IntPtr (works only by accident of layout).
        var b = Mixer.LoadRawAudio(mixer, (IntPtr)p, len, in Unsafe.As<SDL.AudioSpec, IntPtr>(ref spec));
        Console.WriteLine($"binding, in spec-as-IntPtr: {(b == 0 ? "NULL, " + SDL.GetError() : "audio " + Describe(mixer, b))}");
        // 3. Our own LibraryImport.
        var c = Sound.LoadRaw(mixer, beep);
        Console.WriteLine($"our LibraryImport: {(c == 0 ? "NULL, " + SDL.GetError() : "audio " + Describe(mixer, c))}");
        // 4. In-memory WAV through LoadAudioIO.
        var d = Sound.LoadAsWav(mixer, beep);
        Console.WriteLine($"in-memory WAV: {(d == 0 ? "NULL, " + SDL.GetError() : "audio " + Describe(mixer, d))}");
    }
    Mixer.DestroyMixer(mixer);
}

static unsafe string Describe(IntPtr mixer, IntPtr audio)
{
    SDL.AudioSpec s;
    Mixer.GetAudioFormat(audio, (IntPtr)(&s));
    var ms = Mixer.AudioFramesToMS(audio, Mixer.GetAudioDuration(audio));
    return $"{s.Format}/{s.Channels}ch/{s.Freq}Hz, {ms} ms";
}

static int Gen()
{
    var mixer = Sound.CreateMemoryMixer();
    if (mixer == 0) { Console.WriteLine("MIX_CreateMixer failed: " + SDL.GetError()); return 2; }
    var silent = Sound.Rms(Sound.Generate(mixer, 4800));
    var audio = Sound.LoadRaw(mixer, Sound.Beep(1000, 100));
    Mixer.PlayAudio(mixer, audio);
    var playing = Sound.Rms(Sound.Generate(mixer, 4800));
    var after = Sound.Rms(Sound.Generate(mixer, 4800));
    Console.WriteLine($"memory mixer RMS: before {silent:F4}, during beep {playing:F4}, after {after:F4}");
    Mixer.DestroyMixer(mixer);
    return playing > 0.1 && silent == 0 && after == 0 ? 0 : 4;
}

static unsafe int Play()
{
    var mixer = Mixer.CreateMixerDevice(SDL.AudioDeviceDefaultPlayback, IntPtr.Zero);
    if (mixer == 0)
    {
        Console.WriteLine($"MIX_CreateMixerDevice: NULL, \"{SDL.GetError()}\" (driver {SDL.GetCurrentAudioDriver() ?? "none"}) -> the view would stay silent");
        return 0;
    }
    SDL.AudioSpec s;
    Mixer.GetMixerFormat(mixer, (IntPtr)(&s));
    Console.WriteLine($"device mixer open on driver {SDL.GetCurrentAudioDriver()}, {s.Format}/{s.Channels}ch/{s.Freq}Hz");

    var beep = Sound.LoadRaw(mixer, Sound.Beep(880, 150));
    var click = Sound.LoadAsWav(mixer, Sound.Beep(2000, 20));
    var hum = Sound.LoadRaw(mixer, Sound.Beep(60, 1000, 0.15f));

    // A looping hum on a tagged track, fire-and-forget effects over it.
    var track = Mixer.CreateTrack(mixer);
    Mixer.SetTrackAudio(track, hum);
    Mixer.TagTrack(track, "ambience");
    // MIX_PlayTrack takes its loop count from the options; SetTrackLoops before it is overwritten.
    var options = SDL.CreateProperties();
    SDL.SetNumberProperty(options, Mixer.Props.PlayLoopsNumber, -1);
    Mixer.PlayTrack(track, options);
    SDL.DestroyProperties(options);
    for (var i = 0; i < 4; i++)
    {
        Mixer.PlayAudio(mixer, beep);
        Thread.Sleep(80);
        Mixer.PlayAudio(mixer, click); // overlaps the beep
        Thread.Sleep(220);
    }
    Mixer.SetTagGain(mixer, "ambience", 0.2f);
    Thread.Sleep(400);
    Console.WriteLine($"track still playing: {Mixer.TrackPlaying(track)}");
    Mixer.DestroyMixer(mixer);
    return 0;
}
