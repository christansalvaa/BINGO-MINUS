using BINGO_MINUS.Mines;

namespace BINGO_MINUS;

public sealed class MinesMinigame : IMinigame
{
    private readonly CurrencyManager _currency;

    public string Name => "Mines";
    public bool IsFinished { get; private set; }
    public bool WantsDeposit { get; private set; }

    public MinesMinigame(CurrencyManager currency)
    {
        _currency = currency;
    }

    public void Start()
    {
        IsFinished = false;
        WantsDeposit = false;
        AudioManager.Init();
        AssetManager.Init();
        AudioManager.PlayMenuMusicOnce();
        GameManager.Start(_currency);
    }

    public void Update(float deltaTime)
    {
        if (GameManager.ShowOutOfCoinsModal)
        {
            switch (OutOfCoinsModal.Update())
            {
                case OutOfCoinsResult.Dismissed:
                    GameManager.ShowOutOfCoinsModal = false;
                    CasinoSfx.PlayGlobal(Sfx.Click);
                    break;
                case OutOfCoinsResult.Deposit:
                    GameManager.ShowOutOfCoinsModal = false;
                    WantsDeposit = true;
                    IsFinished = true;
                    CasinoSfx.PlayGlobal(Sfx.Click);
                    break;
                case OutOfCoinsResult.Lobby:
                    GameManager.ShowOutOfCoinsModal = false;
                    WantsDeposit = false;
                    IsFinished = true;
                    CasinoSfx.PlayGlobal(Sfx.Click);
                    break;
            }
            return;
        }

        GameManager.Update(deltaTime);
    }

    public void Draw()
    {
        Renderer.Draw();

        if (BingoPlusHeader.Draw("MINES", _currency) && !GameManager.ShowOutOfCoinsModal)
        {
            CasinoSfx.PlayGlobal(Sfx.Click);
            IsFinished = true;
        }

        if (GameManager.ShowOutOfCoinsModal)
        {
            OutOfCoinsModal.Draw(GameManager.OutOfCoinsNeeded, _currency.Balance, "place a bet");
        }
    }

    public void Stop()
    {
        AudioManager.Unload();
        AssetManager.Unload();
    }
}
