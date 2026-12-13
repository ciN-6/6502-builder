// PROTOTYPE, jetable.
using SDL3;
using Spike;
using Xunit;

namespace Spike.Tests;

public sealed class SdlFixture : IDisposable
{
    public SdlFixture()
    {
        // The dummy driver is demand-only: ask for it before SDL initialises audio.
        SDL.SetHint("SDL_AUDIO_DRIVER", "dummy");
        if (!Mixer.Init()) throw new InvalidOperationException("MIX_Init: " + SDL.GetError());
    }

    public void Dispose()
    {
        Mixer.Quit();
        SDL.Quit();
    }
}

[CollectionDefinition(nameof(Sdl))]
public sealed class Sdl : ICollectionFixture<SdlFixture>;

[Collection(nameof(Sdl))]
public sealed class MixerTests
{
    [Fact]
    public void Memory_mixer_renders_a_synthesised_beep_as_non_silent_pcm()
    {
        var mixer = Sound.CreateMemoryMixer();
        Assert.NotEqual(IntPtr.Zero, mixer);
        try
        {
            Assert.Equal(0, Sound.Rms(Sound.Generate(mixer, 4800)));

            var audio = Sound.LoadRaw(mixer, Sound.Beep(1000, 100));
            Assert.NotEqual(IntPtr.Zero, audio);
            Assert.True(Mixer.PlayAudio(mixer, audio));

            var during = Sound.Rms(Sound.Generate(mixer, 4800)); // the 100 ms beep
            var after = Sound.Rms(Sound.Generate(mixer, 4800));
            Assert.InRange(during, 0.3, 0.45); // square wave at 0.4, ramps aside
            Assert.Equal(0, after);
        }
        finally { Mixer.DestroyMixer(mixer); }
    }

    [Fact]
    public void Tag_gain_scales_a_tagged_track()
    {
        var mixer = Sound.CreateMemoryMixer();
        try
        {
            var audio = Sound.LoadRaw(mixer, Sound.Beep(500, 200));
            var track = Mixer.CreateTrack(mixer);
            Mixer.SetTrackAudio(track, audio);
            Mixer.TagTrack(track, "sfx");
            Mixer.SetTagGain(mixer, "sfx", 0.5f);
            Mixer.PlayTrack(track, 0);
            Sound.Generate(mixer, 960); // skip the attack ramp
            Assert.InRange(Sound.Rms(Sound.Generate(mixer, 4800)), 0.19, 0.21);
        }
        finally { Mixer.DestroyMixer(mixer); }
    }

    [Fact]
    public void Device_mixer_opens_on_the_dummy_driver()
    {
        var mixer = Mixer.CreateMixerDevice(SDL.AudioDeviceDefaultPlayback, IntPtr.Zero);
        try
        {
            Assert.True(mixer != IntPtr.Zero, SDL.GetError());
            Assert.Equal("dummy", SDL.GetCurrentAudioDriver());
            Assert.True(Mixer.PlayAudio(mixer, Sound.LoadRaw(mixer, Sound.Beep(880, 50))));
        }
        finally { if (mixer != IntPtr.Zero) Mixer.DestroyMixer(mixer); }
    }

    [Fact]
    public void Built_in_decoders_need_no_codec_library()
    {
        var decoders = Sound.Decoders().Split(", ");
        Assert.Superset(new HashSet<string> { "WAV", "STBVORBIS", "DRFLAC", "DRMP3", "RAW" }, decoders.ToHashSet());
    }
}
