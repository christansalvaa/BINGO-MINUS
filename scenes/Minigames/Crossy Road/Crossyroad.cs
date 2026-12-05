using System;
using Raylib_cs;

namespace BINGO_MINUS;

public enum CrossyDifficulty
{
    Easy,
    Medium,
    Hard
}

public enum CrossyState
{
    Betting,
    Playing,
    GameOver
}

public class Crossyroad : IMinigame
{
    public const int TotalLanes = 8;

    private readonly CurrencyManager _currency;
    private readonly CrossyroadUI _ui = new();
    private readonly Random _rng = new();

    public string Name => "Crossy Road";
    public bool IsFinished { get; private set; }
    public bool WantsDeposit { get; private set; }

    private CrossyState _currentState = CrossyState.Betting;
    private CrossyDifficulty _difficulty = CrossyDifficulty.Easy;

    private decimal _currentBet;
    private int _currentLane;
    private int _crashedLane = -1;
    private decimal _currentMultiplier = 1.00m;
    private decimal _nextMultiplier = 1.02m;
    private string _resultMessage = "";
    private bool _isWin;
    private float _explosionTimer = -1f;

    private int _roundsPlayed;
    private int _winsCount;
    private decimal _netProfit;

    private bool _showOutOfCoinsModal;
    private decimal _outOfCoinsNeeded;
    private string _outOfCoinsAction = "place a bet";

    public Crossyroad(CurrencyManager currency)
    {
        _currency = currency;
    }

    public void Start()
    {
        IsFinished = false;
        WantsDeposit = false;
        _showOutOfCoinsModal = false;
        _roundsPlayed = 0;
        _winsCount = 0;
        _netProfit = 0m;
        _ui.LoadAssets();
        ResetRound();
    }

    private void ResetRound()
    {
        _currentState = CrossyState.Betting;
        _currentBet = 0m;
        _currentLane = 0;
        _crashedLane = -1;
        _currentMultiplier = 1.00m;
        _nextMultiplier = GetMultiplier(_difficulty, 1);
        _resultMessage = "";
        _isWin = false;
        _explosionTimer = -1f;
    }

    public void Update(float deltaTime)
    {
        if (_explosionTimer >= 0f && _explosionTimer < 0.56f)
            _explosionTimer += deltaTime;
        if (_showOutOfCoinsModal)
        {
            switch (OutOfCoinsModal.Update())
            {
                case OutOfCoinsResult.Dismissed:
                    _showOutOfCoinsModal = false;
                    CasinoSfx.PlayGlobal(Sfx.Click);
                    break;
                case OutOfCoinsResult.Deposit:
                    _showOutOfCoinsModal = false;
                    WantsDeposit = true;
                    IsFinished = true;
                    CasinoSfx.PlayGlobal(Sfx.Click);
                    break;
                case OutOfCoinsResult.Lobby:
                    _showOutOfCoinsModal = false;
                    WantsDeposit = false;
                    IsFinished = true;
                    CasinoSfx.PlayGlobal(Sfx.Click);
                    break;
            }
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            CasinoSfx.PlayGlobal(Sfx.Click);
            IsFinished = true;
            return;
        }

        switch (_currentState)
        {
            case CrossyState.Betting:
                UpdateBettingPhase();
                break;
            case CrossyState.Playing:
                UpdatePlayingPhase();
                break;
            case CrossyState.GameOver:
                UpdateGameOverPhase();
                break;
        }
    }

    private void UpdateBettingPhase()
    {
        if (UiButton.WasClicked(CrossyroadUI.BtnEasy))
        {
            _difficulty = CrossyDifficulty.Easy;
            _nextMultiplier = GetMultiplier(_difficulty, 1);
            CasinoSfx.PlayGlobal(Sfx.Click);
        }
        else if (UiButton.WasClicked(CrossyroadUI.BtnMedium))
        {
            _difficulty = CrossyDifficulty.Medium;
            _nextMultiplier = GetMultiplier(_difficulty, 1);
            CasinoSfx.PlayGlobal(Sfx.Click);
        }
        else if (UiButton.WasClicked(CrossyroadUI.BtnHard))
        {
            _difficulty = CrossyDifficulty.Hard;
            _nextMultiplier = GetMultiplier(_difficulty, 1);
            CasinoSfx.PlayGlobal(Sfx.Click);
        }

        for (int i = 0; i < _ui.ChipValues.Length; i++)
        {
            int chipValue = _ui.ChipValues[i];
            if (UiButton.WasClicked(CrossyroadUI.GetChipBounds(i, _ui.ChipValues.Length)))
            {
                if (_currentBet + chipValue <= _currency.Balance)
                {
                    _currentBet += chipValue;
                    CasinoSfx.PlayGlobal(Sfx.Chip);
                }
                else
                {
                    CasinoSfx.PlayGlobal(Sfx.Error);
                    if (_currency.Balance <= 0m)
                        TriggerOutOfCoins(chipValue, "place a bet");
                }
            }
        }

        if (_currentBet > 0)
        {
            if (UiButton.WasClicked(CrossyroadUI.BtnClear))
            {
                _currentBet = 0m;
                CasinoSfx.PlayGlobal(Sfx.Click);
            }

            if (UiButton.WasClicked(CrossyroadUI.BtnStart))
            {
                if (_currency.TrySpend(_currentBet))
                {
                    _currentLane = 0;
                    _crashedLane = -1;
                    _currentMultiplier = 1.00m;
                    _nextMultiplier = GetMultiplier(_difficulty, 1);
                    _roundsPlayed++;
                    _currentState = CrossyState.Playing;
                    CasinoSfx.PlayGlobal(Sfx.Launch);
                }
                else
                {
                    CasinoSfx.PlayGlobal(Sfx.Error);
                    TriggerOutOfCoins(_currentBet, "start crossing");
                }
            }
        }
        else if (UiButton.WasClicked(CrossyroadUI.BtnStart))
        {
            CasinoSfx.PlayGlobal(Sfx.Error);
        }
    }

    private void UpdatePlayingPhase()
    {
        if (UiButton.WasClicked(CrossyroadUI.BtnStep))
        {
            StepForward();
        }
        else if (_currentLane > 0 && UiButton.WasClicked(CrossyroadUI.BtnCashOut))
        {
            CashOut();
        }
    }

    private void StepForward()
    {
        float roll = (float)_rng.NextDouble();
        float crashChance = GetCrashChance(_difficulty);

        if (roll < crashChance)
        {
            _crashedLane = _currentLane + 1;
            _currentLane = _crashedLane;
            _currentState = CrossyState.GameOver;
            _isWin = false;
            _netProfit -= _currentBet;
            _explosionTimer = 0f;
            _resultMessage = $"CRASH! Hit on Lane {_crashedLane}!";
            CasinoSfx.PlayGlobal(Sfx.Boom);
        }
        else
        {
            _currentLane++;
            _currentMultiplier = GetMultiplier(_difficulty, _currentLane);

            if (_currentLane >= TotalLanes)
            {
                decimal payout = Math.Round(_currentBet * _currentMultiplier, 2);
                _currency.Add(payout);
                _winsCount++;
                _netProfit += payout - _currentBet;
                _currentState = CrossyState.GameOver;
                _isWin = true;
                _resultMessage = $"ROAD CLEARED! Won {payout:N2} coins ({_currentMultiplier:0.00}x)!";
                CasinoSfx.PlayGlobal(Sfx.BigWin);
            }
            else
            {
                _nextMultiplier = GetMultiplier(_difficulty, _currentLane + 1);
                CasinoSfx.PlayGlobal(Sfx.Pop);
            }
        }
    }

    private void CashOut()
    {
        decimal payout = Math.Round(_currentBet * _currentMultiplier, 2);
        _currency.Add(payout);
        _winsCount++;
        _netProfit += payout - _currentBet;
        _currentState = CrossyState.GameOver;
        _isWin = true;
        _resultMessage = $"CASHED OUT! Won {payout:N2} coins ({_currentMultiplier:0.00}x)!";
        CasinoSfx.PlayGlobal(Sfx.Win);
    }

    private void UpdateGameOverPhase()
    {
        if (UiButton.WasClicked(CrossyroadUI.BtnPlayAgain))
        {
            CasinoSfx.PlayGlobal(Sfx.Click);
            ResetRound();
        }
    }

    public void Draw()
    {
        _ui.DrawBackground();
        if (BingoPlusHeader.Draw("CROSSROADS", _currency))
        {
            CasinoSfx.PlayGlobal(Sfx.Click);
            IsFinished = true;
        }

        _ui.DrawRoadGrid(TotalLanes, _currentLane, _crashedLane, _difficulty, _explosionTimer);
        _ui.DrawSidePanelBase(
            _currentBet,
            _currency.Balance,
            _difficulty,
            _roundsPlayed,
            _winsCount,
            _netProfit,
            canChangeDifficulty: _currentState == CrossyState.Betting);

        switch (_currentState)
        {
            case CrossyState.Betting:
                _ui.DrawBettingPhase(_currentBet, _currency.Balance);
                break;

            case CrossyState.Playing:
                _ui.DrawPlayingPhase(_currentBet, _currentMultiplier, _nextMultiplier, _currentLane, TotalLanes);
                break;

            case CrossyState.GameOver:
                _ui.DrawGameOverPhase(_resultMessage, _isWin);
                break;
        }

        if (_showOutOfCoinsModal)
            OutOfCoinsModal.Draw(_outOfCoinsNeeded, _currency.Balance, _outOfCoinsAction);
    }

    public void Stop()
    {
        _ui.UnloadAssets();
    }

    private void TriggerOutOfCoins(decimal needed, string action)
    {
        _outOfCoinsNeeded = needed;
        _outOfCoinsAction = action;
        _showOutOfCoinsModal = true;
    }

    public static float GetCrashChance(CrossyDifficulty difficulty) => difficulty switch
    {
        CrossyDifficulty.Easy => 0.04f,
        CrossyDifficulty.Medium => 0.12f,
        CrossyDifficulty.Hard => 0.20f,
        _ => 0.04f
    };

    public static decimal GetMultiplier(CrossyDifficulty difficulty, int lane)
    {
        if (lane <= 0) return 1.00m;
        float survival = 1.0f - GetCrashChance(difficulty);
        double mult = 0.98 / Math.Pow(survival, lane);
        return Math.Max(1.01m, (decimal)Math.Round(mult, 2));
    }
}
