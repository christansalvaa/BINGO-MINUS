using System;
using System.Globalization;
using Raylib_cs;

namespace BINGO_MINUS;

internal static class Program
{
    private static void Main()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        Raylib.SetConfigFlags(ConfigFlags.Msaa4xHint | ConfigFlags.FullscreenMode);
        Raylib.InitWindow(GameCanvas.Width, GameCanvas.Height, "BINGO MINUS");
        Raylib.SetTargetFPS(60);
        Raylib.SetExitKey(KeyboardKey.Null);

        Raylib.InitAudioDevice();
        CasinoSfx.InitGlobal();
        CasinoSfx.PlayBgm(Bgm.Lobby);
        GameCanvas.Init();
        UiFont.Initialize();

        var currency = new CurrencyManager(1000m);
        var mainMenu = new MainMenuScene(currency);
        IMinigame? activeGame = null;

        while (!Raylib.WindowShouldClose())
        {
            float dt = Raylib.GetFrameTime();
            CasinoSfx.UpdateBgm();

            if (activeGame != null)
            {
                activeGame.Update(dt);

                bool wantsDeposit = activeGame is IDepositRequester deposit && deposit.WantsDeposit;

                if (wantsDeposit)
                {
                    activeGame.Stop();
                    activeGame = null;
                    CasinoSfx.PlayBgm(Bgm.Lobby);
                    mainMenu.OpenFunds();
                }
                else if (activeGame.IsFinished)
                {
                    activeGame.Stop();
                    activeGame = null;
                    CasinoSfx.PlayBgm(Bgm.Lobby);
                }
            }
            else
            {
                MainMenuResult result = mainMenu.Update();
                if (result.Game != null)
                {
                    activeGame = result.Game;
                    CasinoSfx.PlayBgm(Bgm.Game);
                    activeGame.Start();
                }
            }

            GameCanvas.Begin();
            Raylib.ClearBackground(Color.Black);

            if (activeGame != null)
            {
                activeGame.Draw();
            }
            else
            {
                mainMenu.Draw();
            }

            GameCanvas.End();
        }

        activeGame?.Stop();
        CasinoSfx.UnloadGlobal();
        GameCanvas.Unload();
        UiFont.Unload();
        if (Raylib.IsAudioDeviceReady())
        {
            Raylib.CloseAudioDevice();
        }
        Raylib.CloseWindow();
    }
}
