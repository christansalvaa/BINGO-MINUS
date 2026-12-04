// Small shared sound helper for betting games.
// It reuses the existing sound effects in Slots/assets/audio, so no new audio files are required.
// If a file or the audio device is missing, every call silently does nothing (the game never crashes over sound).

using Raylib_cs;

namespace BINGO_MINUS;

internal enum Sfx
{
    Click,
    Spin,
    Win,
    BigWin,
    Error,
    Pop
}

internal sealed class CasinoSfx
{
    public static bool IsMuted { get; private set; }

    public static void SetMuted(bool muted)
    {
        IsMuted = muted;
        if (Raylib.IsAudioDeviceReady())
        {
            Raylib.SetMasterVolume(muted ? 0f : 1f);
        }
    }

    public static void ToggleMute() => SetMuted(!IsMuted);

    private const string AudioDir = "scenes/Minigames/Slots/assets/audio/";

    private readonly Dictionary<Sfx, Sound> _sounds = new();

    public void Load()
    {
        if (_sounds.Count > 0 || !Raylib.IsAudioDeviceReady()) return;

        TryLoad(Sfx.Click, "sfx_ui_click.wav");
        TryLoad(Sfx.Spin, "sfx_spin.wav");
        TryLoad(Sfx.Win, "sfx_win_chime.wav");
        TryLoad(Sfx.BigWin, "sfx_bigwin.wav");
        TryLoad(Sfx.Error, "sfx_error.wav");
        TryLoad(Sfx.Pop, "sfx_match_pop.wav");
    }

    public void Play(Sfx id, float volume = 1f, float pitch = 1f)
    {
        if (_sounds.TryGetValue(id, out Sound sound))
        {
            PlaySound(sound, volume, pitch);
        }
    }

    public void Stop(Sfx id)
    {
        if (_sounds.TryGetValue(id, out Sound sound))
        {
            StopSound(sound);
        }
    }

    public void Unload()
    {
        foreach (Sound sound in _sounds.Values)
        {
            if (sound.FrameCount > 0)
            {
                Raylib.UnloadSound(sound);
            }
        }

        _sounds.Clear();
    }

    public static Sound LoadSound(string relativePath)
    {
        if (!Raylib.IsAudioDeviceReady()) return default;

        string? path = ResolvePath(relativePath);
        if (path is null) return default;

        try
        {
            return Raylib.LoadSound(path);
        }
        catch
        {
            return default;
        }
    }

    public static void UnloadSound(ref Sound sound)
    {
        if (sound.FrameCount > 0)
        {
            if (Raylib.IsAudioDeviceReady() && Raylib.IsSoundPlaying(sound))
            {
                Raylib.StopSound(sound);
            }
            Raylib.UnloadSound(sound);
        }

        sound = default;
    }

    public static void PlaySound(Sound sound, float volume = 1f, float pitch = 1f)
    {
        if (!Raylib.IsAudioDeviceReady() || sound.FrameCount == 0) return;

        Raylib.SetSoundVolume(sound, volume);
        Raylib.SetSoundPitch(sound, pitch);
        Raylib.PlaySound(sound);
    }

    public static void StopSound(Sound sound)
    {
        if (!Raylib.IsAudioDeviceReady() || sound.FrameCount == 0) return;

        if (Raylib.IsSoundPlaying(sound))
        {
            Raylib.StopSound(sound);
        }
    }

    public static Music LoadMusic(string relativePath, float volume = 1f)
    {
        if (!Raylib.IsAudioDeviceReady()) return default;

        string? path = ResolvePath(relativePath);
        if (path is null) return default;

        try
        {
            Music music = Raylib.LoadMusicStream(path);
            Raylib.SetMusicVolume(music, volume);
            return music;
        }
        catch
        {
            return default;
        }
    }

    public static void UnloadMusic(ref Music music)
    {
        if (music.FrameCount > 0)
        {
            if (Raylib.IsAudioDeviceReady() && Raylib.IsMusicStreamPlaying(music))
            {
                Raylib.StopMusicStream(music);
            }
            Raylib.UnloadMusicStream(music);
        }

        music = default;
    }

    private void TryLoad(Sfx id, string fileName)
    {
        Sound sound = LoadSound(AudioDir + fileName);
        if (sound.FrameCount > 0)
        {
            _sounds[id] = sound;
        }
    }

    public static string? ResolvePath(string relativePath)
    {
        string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);
        if (File.Exists(p)) return p;

        p = Path.Combine(Directory.GetCurrentDirectory(), relativePath);
        if (File.Exists(p)) return p;

        return File.Exists(relativePath) ? relativePath : null;
    }
}
