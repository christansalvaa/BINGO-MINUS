using System.Collections.Generic;
using Raylib_cs;

namespace BINGO_MINUS;

public class Blackjack : IMinigame
{
    private enum GameState { Betting, PlayerTurn, DealerTurn, GameOver }

    private readonly CurrencyManager _currency;
    public string Name => "Blackjack";
    public bool IsFinished { get; private set; }
    public bool WantsDeposit { get; private set; }

    private Deck _deck = new();
    private Hand _dealerHand = new();
    private List<Hand> _playerHands = new();
    private List<decimal> _playerBets = new();

    private BlackjackUI _ui = new();
    private GameState _currentState;
    private int _currentHandIndex;
    private decimal _currentBet;
    private string _resultMessage = "";

    private int _roundsPlayed;
    private int _winsCount;
    private decimal _netProfit;
    private bool _showOutOfCoinsModal;
    private decimal _outOfCoinsNeeded;
    private string _outOfCoinsAction = "place a bet";

    public Blackjack(CurrencyManager currency) { _currency = currency; }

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
        _playerHands.Clear();
        _playerBets.Clear();
        _dealerHand.Clear();
        _currentHandIndex = 0;
        _currentBet = 0m;
        _resultMessage = "";
        _currentState = GameState.Betting;
    }

    public void Update(float deltaTime)
    {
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
            case GameState.Betting: UpdateBettingPhase(); break;
            case GameState.PlayerTurn: UpdatePlayerTurn(); break;
            case GameState.DealerTurn: ExecuteDealerTurn(); break;
            case GameState.GameOver:
                if (UiButton.WasClicked(BlackjackUI.BtnPlayAgain))
                {
                    CasinoSfx.PlayGlobal(Sfx.Click);
                    ResetRound();
                }
                break;
        }
    }

    private void UpdateBettingPhase()
    {
        for (int i = 0; i < _ui.ChipValues.Length; i++)
        {
            if (UiButton.WasClicked(BlackjackUI.GetChipBounds(i, _ui.ChipValues.Length)))
            {
                if (_currentBet + _ui.ChipValues[i] <= _currency.Balance)
                {
                    _currentBet += _ui.ChipValues[i];
                    CasinoSfx.PlayGlobal(Sfx.Chip);
                }
                else
                {
                    CasinoSfx.PlayGlobal(Sfx.Error);
                    if (_currency.Balance <= 0m)
                        TriggerOutOfCoins(_ui.ChipValues[i], "place a bet");
                }
            }
        }

        if (_currentBet > 0)
        {
            if (UiButton.WasClicked(BlackjackUI.BtnDeal))
            {
                if (_currency.TrySpend(_currentBet))
                {
                    DealInitialCards();
                }
                else
                {
                    CasinoSfx.PlayGlobal(Sfx.Error);
                    TriggerOutOfCoins(_currentBet, "deal a hand");
                }
            }

            if (UiButton.WasClicked(BlackjackUI.BtnClear))
            {
                _currentBet = 0m;
                CasinoSfx.PlayGlobal(Sfx.Click);
            }
        }
        else if (UiButton.WasClicked(BlackjackUI.BtnDeal))
        {
            CasinoSfx.PlayGlobal(Sfx.Error);
        }
    }

    private void DealInitialCards()
    {
        _deck.ResetAndShuffle();
        CasinoSfx.PlayGlobal(Sfx.Shuffle);
        CasinoSfx.PlayGlobal(Sfx.Card);

        Hand initialHand = new Hand();
        initialHand.AddCard(_deck.DrawCard());
        _dealerHand.AddCard(_deck.DrawCard());
        initialHand.AddCard(_deck.DrawCard());
        _dealerHand.AddCard(_deck.DrawCard());

        _playerHands.Add(initialHand);
        _playerBets.Add(_currentBet);
        _currentHandIndex = 0;
        _roundsPlayed++;

        if (initialHand.GetScore() == 21)
        {
            if (_dealerHand.GetScore() == 21)
            {
                _resultMessage = "Push";
                _currency.Add(_currentBet);
                CasinoSfx.PlayGlobal(Sfx.Chip);
            }
            else
            {
                decimal payout = _currentBet + (_currentBet * 1.5m);
                _resultMessage = "Blackjack!";
                _currency.Add(payout);
                _winsCount++;
                _netProfit += _currentBet * 1.5m;
                CasinoSfx.PlayGlobal(Sfx.BigWin);
            }
            _currentState = GameState.GameOver;
        }
        else
        {
            _currentState = GameState.PlayerTurn;
        }
    }

    private void UpdatePlayerTurn()
    {
        Hand currentHand = _playerHands[_currentHandIndex];
        decimal currentHandBet = _playerBets[_currentHandIndex];
        bool isInitialTwoCards = currentHand.Cards.Count == 2;

        if (UiButton.WasClicked(BlackjackUI.BtnHit))
        {
            currentHand.AddCard(_deck.DrawCard());
            CasinoSfx.PlayGlobal(Sfx.Card);
            if (currentHand.GetScore() >= 21) AdvanceHand();
        }
        else if (UiButton.WasClicked(BlackjackUI.BtnStand))
        {
            CasinoSfx.PlayGlobal(Sfx.Click);
            AdvanceHand();
        }
        else if (isInitialTwoCards && UiButton.WasClicked(BlackjackUI.BtnDouble))
        {
            if (_currency.TrySpend(currentHandBet))
            {
                _playerBets[_currentHandIndex] *= 2;
                currentHand.AddCard(_deck.DrawCard());
                CasinoSfx.PlayGlobal(Sfx.Chip);
                CasinoSfx.PlayGlobal(Sfx.Card);
                AdvanceHand();
            }
            else
            {
                CasinoSfx.PlayGlobal(Sfx.Error);
                TriggerOutOfCoins(currentHandBet, "double down");
            }
        }
        else if (isInitialTwoCards && currentHand.Cards[0].GetValue() == currentHand.Cards[1].GetValue() && 
                 UiButton.WasClicked(BlackjackUI.BtnSplit))
        {
            if (_currency.TrySpend(currentHandBet))
            {
                Hand splitHand = new Hand();
                splitHand.AddCard(currentHand.Cards[1]);
                currentHand.Cards.RemoveAt(1);
                currentHand.AddCard(_deck.DrawCard());
                splitHand.AddCard(_deck.DrawCard());

                _playerHands.Insert(_currentHandIndex + 1, splitHand);
                _playerBets.Insert(_currentHandIndex + 1, currentHandBet);

                CasinoSfx.PlayGlobal(Sfx.Chip);
                CasinoSfx.PlayGlobal(Sfx.Card);

                if (currentHand.Cards[0].Rank == Rank.Ace)
                {
                    AdvanceHand();
                    AdvanceHand();
                }
                else if (currentHand.GetScore() >= 21) AdvanceHand();
            }
            else
            {
                CasinoSfx.PlayGlobal(Sfx.Error);
                TriggerOutOfCoins(currentHandBet, "split hand");
            }
        }
    }

    private void AdvanceHand()
    {
        _currentHandIndex++;
        if (_currentHandIndex >= _playerHands.Count) _currentState = GameState.DealerTurn;
    }

    private void ExecuteDealerTurn()
    {
        bool allBusted = true;
        foreach (var hand in _playerHands) if (hand.GetScore() <= 21) allBusted = false;

        if (!allBusted)
        {
            bool drew = false;
            while (_dealerHand.GetScore() < 17)
            {
                _dealerHand.AddCard(_deck.DrawCard());
                drew = true;
            }
            if (drew) CasinoSfx.PlayGlobal(Sfx.Card);
        }

        DetermineWinner();
        _currentState = GameState.GameOver;
    }

    private void DetermineWinner()
    {
        int dealerScore = _dealerHand.GetScore();
        _resultMessage = dealerScore > 21 ? "Dealer Busts" : "Dealer Wins";

        bool playerWonAny = false;
        bool pushedAny = false;
        decimal totalStaked = 0m;
        decimal totalReturned = 0m;

        for (int i = 0; i < _playerHands.Count; i++)
        {
            int playerScore = _playerHands[i].GetScore();
            decimal bet = _playerBets[i];
            totalStaked += bet;

            if (playerScore > 21) continue;

            if (dealerScore > 21 || playerScore > dealerScore)
            {
                decimal payout = bet * 2m;
                _currency.Add(payout);
                totalReturned += payout;
                playerWonAny = true;
            }
            else if (playerScore == dealerScore)
            {
                _currency.Add(bet);
                totalReturned += bet;
                pushedAny = true;
            }
        }

        _netProfit += (totalReturned - totalStaked);

        if (playerWonAny)
        {
            _winsCount++;
            _resultMessage = dealerScore > 21 ? "Dealer Busts" : "You Won";
            CasinoSfx.PlayGlobal(Sfx.Win);
        }
        else if (pushedAny)
        {
            _resultMessage = "Push";
            CasinoSfx.PlayGlobal(Sfx.Chip);
        }
        else
        {
            CasinoSfx.PlayGlobal(Sfx.Loss);
        }
    }

    public void Draw()
    {
        _ui.DrawBackground();
        if (BingoPlusHeader.Draw("BLACKJACK 21", _currency))
        {
            CasinoSfx.PlayGlobal(Sfx.Click);
            IsFinished = true;
        }

        _ui.DrawSidePanelInfo(_currentBet, _currency.Balance, _roundsPlayed, _winsCount, _netProfit);

        if (_currentState == GameState.Betting)
        {
            _ui.DrawBettingPhase(_currentBet, _currency.Balance);
            if (_showOutOfCoinsModal)
                OutOfCoinsModal.Draw(_outOfCoinsNeeded, _currency.Balance, _outOfCoinsAction);
            return;
        }

        bool isPlayerTurn = _currentState == GameState.PlayerTurn;
        int activeIndex = isPlayerTurn ? _currentHandIndex : -1;
        _ui.DrawHands(_dealerHand, _playerHands, _playerBets, isPlayerTurn, activeIndex);

        if (isPlayerTurn)
        {
            Hand current = _playerHands[_currentHandIndex];
            bool firstMove = current.Cards.Count == 2;
            bool canSplit = firstMove && current.Cards[0].GetValue() == current.Cards[1].GetValue();

            _ui.DrawPlayerControls(canSplit, firstMove, _currency.Balance, _playerBets[_currentHandIndex]);
        }
        else if (_currentState == GameState.GameOver)
        {
            _ui.DrawGameOver(_resultMessage);
        }

        if (_showOutOfCoinsModal)
            OutOfCoinsModal.Draw(_outOfCoinsNeeded, _currency.Balance, _outOfCoinsAction);
    }

    private void TriggerOutOfCoins(decimal needed, string action)
    {
        _outOfCoinsNeeded = needed;
        _outOfCoinsAction = action;
        _showOutOfCoinsModal = true;
    }

    public void Stop()
    {
        _playerHands.Clear();
        _dealerHand.Clear();
        _ui.UnloadAssets();
    }
}
