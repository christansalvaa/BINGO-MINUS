namespace BINGO_MINUS.Mines
{
    /// <summary>
    /// Mines audio wrapper delegating to the global 13-SFX + 2-BGM CasinoSfx bank.
    /// </summary>
    public static class AudioManager
    {
        public static void Init() => CasinoSfx.InitGlobal();
        public static void LoadEffects() { }

        public static void PlayLoadingMusic() => CasinoSfx.PlayBgm(Bgm.Game);
        public static void StopMusic() => CasinoSfx.PlayBgm(Bgm.Lobby);
        public static void PlayMenuMusicOnce() => CasinoSfx.PlayBgm(Bgm.Game);
        public static void Update() { /* Global BGM updated in Program.cs */ }

        public static void PlayFlip()    => CasinoSfx.PlayGlobal(Sfx.Card, 0.7f);
        public static void PlayDiamond() => CasinoSfx.PlayGlobal(Sfx.Win, 0.9f);
        public static void PlayBomb()    => CasinoSfx.PlayGlobal(Sfx.Boom, 1.0f);
        public static void StopBomb()    => CasinoSfx.StopGlobal(Sfx.Boom);

        public static void Unload()
        {
            StopBomb();
            CasinoSfx.PlayBgm(Bgm.Lobby);
        }
    }
}
