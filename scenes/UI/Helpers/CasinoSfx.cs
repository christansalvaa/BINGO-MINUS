// Shared audio bank for the entire BINGO-MINUS project.
// Consolidates all game audio into 13 reusable SFX + 2 BGM .mp3 tracks in scenes/UI/assets/audio/.

using Raylib_cs;

namespace BINGO_MINUS;

internal enum Sfx
{
    Click,
    Error,
    Chip,
    Win,
    BigWin,
    Loss,
    Card,
    Shuffle,
    Spin,
    Pop,
    Launch,
    Boom,
    EngineLoop
}

internal enum Bgm
{
    Lobby,
    Game
}

internal sealed class CasinoSfx
{
    private const string SharedAudioDir = "scenes/UI/assets/audio/";

    private static readonly Dictionary<Sfx, Sound> GlobalSounds = new();
    private static readonly Dictionary<Bgm, Music> GlobalMusic = new();
    private static Bgm? _activeBgm;
    private static bool _globalLoaded;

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

    public static void InitGlobal()
    {
        if (_globalLoaded || !Raylib.IsAudioDeviceReady()) return;

        // 13 Shared SFX (.mp3 in scenes/UI/assets/audio/)
        LoadGlobalSfx(Sfx.Click, "sfx_click.mp3");
        LoadGlobalSfx(Sfx.Error, "sfx_error.mp3");
        LoadGlobalSfx(Sfx.Chip, "sfx_chip.mp3");
        LoadGlobalSfx(Sfx.Win, "sfx_win.mp3");
        LoadGlobalSfx(Sfx.BigWin, "sfx_bigwin.mp3");
        LoadGlobalSfx(Sfx.Loss, "sfx_loss.mp3");
        LoadGlobalSfx(Sfx.Card, "sfx_card.mp3");
        LoadGlobalSfx(Sfx.Shuffle, "sfx_shuffle.mp3");
        LoadGlobalSfx(Sfx.Spin, "sfx_spin.mp3");
        LoadGlobalSfx(Sfx.Pop, "sfx_pop.mp3");
        LoadGlobalSfx(Sfx.Launch, "sfx_launch.mp3");
        LoadGlobalSfx(Sfx.Boom, "sfx_boom.mp3");
        LoadGlobalSfx(Sfx.EngineLoop, "sfx_engine_loop.mp3");

        // 2 Shared BGM tracks (.mp3 in scenes/UI/assets/audio/)
        LoadGlobalBgm(Bgm.Lobby, 0.45f, "bgm_lobby.mp3");
        LoadGlobalBgm(Bgm.Game, 0.55f, "bgm_game.mp3");

        _globalLoaded = true;
    }

    public static void UnloadGlobal()
    {
        StopBgm();

        foreach (Sound sound in GlobalSounds.Values)
        {
            if (sound.FrameCount > 0)
            {
                if (Raylib.IsAudioDeviceReady() && Raylib.IsSoundPlaying(sound))
                {
                    Raylib.StopSound(sound);
                }
                Raylib.UnloadSound(sound);
            }
        }
        GlobalSounds.Clear();

        foreach (Music music in GlobalMusic.Values)
        {
            if (music.FrameCount > 0)
            {
                Raylib.UnloadMusicStream(music);
            }
        }
        GlobalMusic.Clear();

        _activeBgm = null;
        _globalLoaded = false;
    }

    public static void PlayGlobal(Sfx id, float volume = 1f, float pitch = 1f)
    {
        if (!_globalLoaded) InitGlobal();
        if (GlobalSounds.TryGetValue(id, out Sound sound))
        {
            PlaySound(sound, volume, pitch);
        }
    }

    public static void StopGlobal(Sfx id)
    {
        if (GlobalSounds.TryGetValue(id, out Sound sound))
        {
            StopSound(sound);
        }
    }

    public static bool IsPlayingGlobal(Sfx id)
    {
        return Raylib.IsAudioDeviceReady()
            && GlobalSounds.TryGetValue(id, out Sound sound)
            && sound.FrameCount > 0
            && Raylib.IsSoundPlaying(sound);
    }

    public static void SetPitchGlobal(Sfx id, float pitch)
    {
        if (Raylib.IsAudioDeviceReady()
            && GlobalSounds.TryGetValue(id, out Sound sound)
            && sound.FrameCount > 0)
        {
            Raylib.SetSoundPitch(sound, pitch);
        }
    }

    public static void PlayBgm(Bgm id, bool loop = true)
    {
        if (!_globalLoaded) InitGlobal();
        if (!Raylib.IsAudioDeviceReady()) return;

        if (_activeBgm == id && GlobalMusic.TryGetValue(id, out Music current) && Raylib.IsMusicStreamPlaying(current))
        {
            return;
        }

        StopBgm();

        if (GlobalMusic.TryGetValue(id, out Music music) && music.FrameCount > 0)
        {
            music.Looping = loop;
            Raylib.PlayMusicStream(music);
            _activeBgm = id;
        }
    }

    public static void StopBgm()
    {
        if (_activeBgm is Bgm id && GlobalMusic.TryGetValue(id, out Music music) && music.FrameCount > 0)
        {
            if (Raylib.IsAudioDeviceReady() && Raylib.IsMusicStreamPlaying(music))
            {
                Raylib.StopMusicStream(music);
            }
        }
        _activeBgm = null;
    }

    public static void UpdateBgm()
    {
        if (!Raylib.IsAudioDeviceReady()) return;
        if (_activeBgm is Bgm id && GlobalMusic.TryGetValue(id, out Music music) && music.FrameCount > 0)
        {
            Raylib.UpdateMusicStream(music);
        }
    }

    // Instance wrappers kept for MainMenu, ColorGame, and Roulette compatibility
    public void Load() => InitGlobal();
    public void Play(Sfx id, float volume = 1f, float pitch = 1f) => PlayGlobal(id, volume, pitch);
    public void Stop(Sfx id) => StopGlobal(id);
    public void Unload() { /* Lifetime managed globally in Program.cs */ }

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

    private static void LoadGlobalSfx(Sfx id, string fileName)
    {
        Sound sound = LoadSound(SharedAudioDir + fileName);
        if (sound.FrameCount > 0)
        {
            GlobalSounds[id] = sound;
        }
    }

    private static void LoadGlobalBgm(Bgm id, float volume, string fileName)
    {
        Music music = LoadMusic(SharedAudioDir + fileName, volume);
        if (music.FrameCount > 0)
        {
            GlobalMusic[id] = music;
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
