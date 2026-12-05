using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

public sealed class BaccaratMinigame : IMinigame, IDepositRequester
{
    private static readonly int[] ChipValues = [1, 5, 25, 50, 100, 500, 1000];

    //top panel rectangles
    private static readonly Rectangle ShoeBoxRect = new(66, 122, 504, 108);
    private static readonly Rectangle FastToggleRect = new(588, 143, 207, 66);
    private static readonly Rectangle RoadmapRect = new(1170, 122, 684, 108);

    //betting zone rectangles on felt
    private static readonly Rectangle SpotPlayerPairRect = new(78, 576, 273, 222);
    private static readonly Rectangle SpotPlayerRect = new(372, 564, 399, 240);
    private static readonly Rectangle SpotTieRect = new(792, 564, 336, 240);
    private static readonly Rectangle SpotBankerRect = new(1149, 564, 399, 240);
    private static readonly Rectangle SpotBankerPairRect = new(1569, 576, 273, 222);

    //bottom control bar rectangles
    private static readonly Rectangle ControlBarRect = new(36, 840, 1848, 213);
    private static readonly Rectangle ClearBtnRect = new(1143, 867, 156, 69);
    private static readonly Rectangle DoubleBtnRect = new(1311, 867, 156, 69);
    private static readonly Rectangle RebetBtnRect = new(1143, 951, 324, 69);
    private static readonly Rectangle DealBtnRect = new(1491, 867, 360, 153);

    //out of coins modal
    private static readonly Rectangle ModalBoxRect = new(585, 330, 750, 420);
    private static readonly Rectangle ModalDepositBtnRect = new(630, 638, 308, 72);
    private static readonly Rectangle ModalLobbyBtnRect = new(983, 638, 308, 72);
    private static readonly Rectangle ModalCloseBtnRect = new(1281, 348, 39, 39);

    private enum BaccaratState
    {
        Betting,
        Dealing,
        Result
    }

    private readonly CurrencyManager _currency;
    private readonly BaccaratShoe _shoe = new();
    private readonly Random _rand = new();

    private BaccaratState _state = BaccaratState.Betting;
    private int _selectedChipIndex = 2; //default 25 (auto-clamped on start)
    private bool _fastMode;
    private bool _showOutOfCoinsModal;
    private bool _consumedEscapeThisFrame;

    //bets
    private readonly Dictionary<BaccaratBetSpot, decimal> _bets = new();
    private readonly Dictionary<BaccaratBetSpot, decimal> _lastBets = new();
    private decimal _activeRoundStake;
    private decimal _lastRoundReturn;
    private decimal _lastRoundProfit;

    //hands & dealing animation queue
    private readonly List<DealtCardVisual> _playerCards = [];
    private readonly List<DealtCardVisual> _bankerCards = [];
    private readonly List<DealStep> _dealQueue = [];
    private int _dealStepIndex;
    private float _dealStepTimer;

    //predetermined round result (settled at end of dealing or immediately on exit)
    private List<Card> _plannedPlayerCards = [];
    private List<Card> _plannedBankerCards = [];
    private BaccaratOutcome _roundOutcome;
    private bool _roundIsNatural;
    private bool _roundPlayerPair;
    private bool _roundBankerPair;
    private bool _roundSettled;
    private string _resultHeadline = "";
    private string _resultSubtext = "";
    private Color _resultColor = Color.Gold;
    private float _resultPulse;
    private string _shuffleNotice = "";
    private float _shuffleNoticeTimer;

    //history & fx
    private readonly List<BaccaratRoundRecord> _history = [];
    private readonly List<BaccaratSpark> _sparks = [];

    public string Name => "Baccarat";
    public bool IsFinished { get; private set; }
    public bool WantsDeposit { get; private set; }

    public BaccaratMinigame(CurrencyManager currency)
    {
        _currency = currency ?? throw new ArgumentNullException(nameof(currency));
        ResetBetsDict(_bets);
        ResetBetsDict(_lastBets);
    }

    private static void ResetBetsDict(Dictionary<BaccaratBetSpot, decimal> dict)
    {
        dict[BaccaratBetSpot.Player] = 0m;
        dict[BaccaratBetSpot.Banker] = 0m;
        dict[BaccaratBetSpot.Tie] = 0m;
        dict[BaccaratBetSpot.PlayerPair] = 0m;
        dict[BaccaratBetSpot.BankerPair] = 0m;
    }

    private decimal GetTotalBet(Dictionary<BaccaratBetSpot, decimal> dict)
    {
        decimal total = 0m;
        foreach (var v in dict.Values) total += v;
        return total;
    }

    public void Start()
    {
        IsFinished = false;
        WantsDeposit = false;
        _showOutOfCoinsModal = false;
        _consumedEscapeThisFrame = false;
        _state = BaccaratState.Betting;
        _playerCards.Clear();
        _bankerCards.Clear();
        _dealQueue.Clear();
        _sparks.Clear();
        ResetBetsDict(_bets);
        _roundSettled = true;
        _lastRoundReturn = 0m;
        _lastRoundProfit = 0m;
        _resultHeadline = "";
        _resultSubtext = "";

        //pick a sensible initial chip for player's balance
        _selectedChipIndex = _currency.Balance >= 25m ? 2 : _currency.Balance >= 5m ? 1 : 0;

        LoadAudio();
    }

    public void Stop()
    {
        //if player exits mid-deal, immediately settle the already-paid round so coins are never lost
        if (_state == BaccaratState.Dealing && !_roundSettled)
        {
            SettleRound(silent: true);
        }
        _sparks.Clear();
        UnloadAudio();
    }

    private static void LoadAudio() => CasinoSfx.InitGlobal();
    private static void UnloadAudio() { }
    private static void PlaySnd(Sfx sfx, float volume = 0.7f, float pitch = 1f) => CasinoSfx.PlayGlobal(sfx, volume, pitch);

    private static Rectangle GetSpotRect(BaccaratBetSpot spot) => spot switch
    {
        BaccaratBetSpot.PlayerPair => SpotPlayerPairRect,
        BaccaratBetSpot.Player => SpotPlayerRect,
        BaccaratBetSpot.Tie => SpotTieRect,
        BaccaratBetSpot.Banker => SpotBankerRect,
        BaccaratBetSpot.BankerPair => SpotBankerPairRect,
        _ => SpotPlayerRect
    };

    private static Vector2 GetChipCenter(int index)
    {
        float startX = 372f;
        float spacing = 111f;
        return new Vector2(startX + index * spacing, 951f);
    }

    //update
    public void Update(float deltaTime)
    {
        if (IsFinished) return;
        _consumedEscapeThisFrame = false;

        float dt = Math.Min(deltaTime, 0.05f);

        if (_showOutOfCoinsModal)
        {
            UpdateOutOfCoinsModal();
            return;
        }

        if (_shuffleNoticeTimer > 0f) _shuffleNoticeTimer = Math.Max(0f, _shuffleNoticeTimer - dt);
        _resultPulse += dt * 4.5f;

        //fast mode toggle available anytime
        if (UiImageButton.WasClicked(FastToggleRect))
        {
            _fastMode = !_fastMode;
            PlaySnd(Sfx.Chip, 0.45f, _fastMode ? 1.18f : 0.88f);
        }

        UpdateCardAnimations(dt);
        UpdateSparks(dt);

        switch (_state)
        {
            case BaccaratState.Betting:
                UpdateBetting();
                break;
            case BaccaratState.Dealing:
                UpdateDealing(dt);
                break;
            case BaccaratState.Result:
                UpdateResult();
                break;
        }
    }

    private void UpdateBetting()
    {
        Vector2 mouse = GameCanvas.GetMousePosition();

        //1. chip rack selection
        for (int i = 0; i < ChipValues.Length; i++)
        {
            Vector2 c = GetChipCenter(i);
            if (Vector2.Distance(mouse, c) <= 45f && Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                _selectedChipIndex = i;
                PlaySnd(Sfx.Chip, 0.55f, 0.9f + i * 0.04f);
            }
        }

        //2. betting spot clicks (left-click adds chip, right-click clears that spot)
        decimal chipVal = ChipValues[_selectedChipIndex];
        decimal totalBet = GetTotalBet(_bets);

        foreach (BaccaratBetSpot spot in Enum.GetValues(typeof(BaccaratBetSpot)))
        {
            Rectangle r = GetSpotRect(spot);
            if (!Raylib.CheckCollisionPointRec(mouse, r)) continue;

            if (Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                if (totalBet + chipVal <= _currency.Balance)
                {
                    _bets[spot] += chipVal;
                    PlaySnd(Sfx.Chip, 0.6f, 1.0f + (float)_rand.NextDouble() * 0.08f);
                }
                else
                {
                    _showOutOfCoinsModal = true;
                    PlaySnd(Sfx.Error, 0.7f);
                }
            }
            else if (Raylib.IsMouseButtonPressed(MouseButton.Right))
            {
                if (_bets[spot] > 0m)
                {
                    _bets[spot] = 0m;
                    PlaySnd(Sfx.Chip, 0.4f, 0.78f);
                }
            }
        }

        //3. control buttons: clear, 2x, rebet, deal
        if (UiImageButton.WasClicked(ClearBtnRect) && totalBet > 0m)
        {
            ResetBetsDict(_bets);
            PlaySnd(Sfx.Chip, 0.45f, 0.75f);
        }

        if (UiImageButton.WasClicked(DoubleBtnRect) && totalBet > 0m)
        {
            if (totalBet * 2m <= _currency.Balance)
            {
                foreach (BaccaratBetSpot spot in Enum.GetValues(typeof(BaccaratBetSpot)))
                {
                    _bets[spot] *= 2m;
                }
                PlaySnd(Sfx.Chip, 0.65f, 1.15f);
            }
            else
            {
                _showOutOfCoinsModal = true;
                PlaySnd(Sfx.Error, 0.7f);
            }
        }

        decimal lastTotal = GetTotalBet(_lastBets);
        if (UiImageButton.WasClicked(RebetBtnRect) && lastTotal > 0m)
        {
            if (lastTotal <= _currency.Balance)
            {
                foreach (var kvp in _lastBets) _bets[kvp.Key] = kvp.Value;
                PlaySnd(Sfx.Chip, 0.6f, 1.05f);
            }
            else
            {
                _showOutOfCoinsModal = true;
                PlaySnd(Sfx.Error, 0.7f);
            }
        }

        //deal cta or spacebar
        if (UiImageButton.WasClicked(DealBtnRect) || Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            if (GetTotalBet(_bets) <= 0m && lastTotal > 0m && lastTotal <= _currency.Balance)
            {
                //convenience: space/deal with empty table automatically re-bets previous layout
                foreach (var kvp in _lastBets) _bets[kvp.Key] = kvp.Value;
            }
            TryStartDeal();
        }
    }

    private void UpdateResult()
    {
        Vector2 mouse = GameCanvas.GetMousePosition();

        //clicking any chip or betting zone transitions smoothly into betting for a fresh hand
        for (int i = 0; i < ChipValues.Length; i++)
        {
            Vector2 c = GetChipCenter(i);
            if (Vector2.Distance(mouse, c) <= 30f && Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                _selectedChipIndex = i;
                EnterFreshBetting();
                PlaySnd(Sfx.Chip, 0.55f, 0.9f + i * 0.04f);
                return;
            }
        }

        foreach (BaccaratBetSpot spot in Enum.GetValues(typeof(BaccaratBetSpot)))
        {
            if (Raylib.CheckCollisionPointRec(mouse, GetSpotRect(spot)) && Raylib.IsMouseButtonPressed(MouseButton.Left))
            {
                EnterFreshBetting();
                decimal chipVal = ChipValues[_selectedChipIndex];
                if (chipVal <= _currency.Balance)
                {
                    _bets[spot] = chipVal;
                    PlaySnd(Sfx.Chip, 0.6f, 1.0f);
                }
                else
                {
                    _showOutOfCoinsModal = true;
                    PlaySnd(Sfx.Error, 0.7f);
                }
                return;
            }
        }

        //clear -> new bet
        if (UiImageButton.WasClicked(ClearBtnRect))
        {
            EnterFreshBetting();
            PlaySnd(Sfx.Chip, 0.45f, 0.8f);
            return;
        }

        //2x -> rebet doubled and enter betting
        decimal lastTotal = GetTotalBet(_lastBets);
        if (UiImageButton.WasClicked(DoubleBtnRect) && lastTotal > 0m)
        {
            if (lastTotal * 2m <= _currency.Balance)
            {
                EnterFreshBetting();
                foreach (var kvp in _lastBets) _bets[kvp.Key] = kvp.Value * 2m;
                PlaySnd(Sfx.Chip, 0.6f, 1.15f);
            }
            else
            {
                _showOutOfCoinsModal = true;
                PlaySnd(Sfx.Error, 0.7f);
            }
            return;
        }

        //rebet -> put last bets on felt in betting state
        if (UiImageButton.WasClicked(RebetBtnRect) && lastTotal > 0m)
        {
            if (lastTotal <= _currency.Balance)
            {
                EnterFreshBetting();
                foreach (var kvp in _lastBets) _bets[kvp.Key] = kvp.Value;
                PlaySnd(Sfx.Chip, 0.6f, 1.02f);
            }
            else
            {
                _showOutOfCoinsModal = true;
                PlaySnd(Sfx.Error, 0.7f);
            }
            return;
        }

        //rebet & deal (big cta or spacebar)
        if (UiImageButton.WasClicked(DealBtnRect) || Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            if (lastTotal > 0m)
            {
                if (lastTotal <= _currency.Balance)
                {
                    foreach (var kvp in _lastBets) _bets[kvp.Key] = kvp.Value;
                    TryStartDeal();
                }
                else
                {
                    _showOutOfCoinsModal = true;
                    PlaySnd(Sfx.Error, 0.7f);
                }
            }
            else
            {
                EnterFreshBetting();
            }
        }
    }

    private void EnterFreshBetting()
    {
        _state = BaccaratState.Betting;
        _playerCards.Clear();
        _bankerCards.Clear();
        ResetBetsDict(_bets);
        _resultHeadline = "";
        _resultSubtext = "";
    }

    private void TryStartDeal()
    {
        decimal totalBet = GetTotalBet(_bets);
        if (totalBet <= 0m)
        {
            PlaySnd(Sfx.Error, 0.55f);
            return;
        }

        if (_currency.Balance < totalBet || !_currency.TrySpend(totalBet))
        {
            _showOutOfCoinsModal = true;
            PlaySnd(Sfx.Error, 0.75f);
            return;
        }

        //snapshot last bets for rebet
        foreach (var kvp in _bets) _lastBets[kvp.Key] = kvp.Value;
        _activeRoundStake = totalBet;
        _roundSettled = false;

        //reshuffle shoe automatically at cut card
        if (_shoe.NeedsReshuffle)
        {
            _shoe.ResetAndShuffle();
            _shuffleNotice = "NEW 8-DECK SHOE SHUFFLED";
            _shuffleNoticeTimer = 2.6f;
            PlaySnd(Sfx.Shuffle, 0.7f);
        }

        //draw authentic punto banco hands
        Card p1 = _shoe.Draw();
        Card b1 = _shoe.Draw();
        Card p2 = _shoe.Draw();
        Card b2 = _shoe.Draw();

        _plannedPlayerCards = [p1, p2];
        _plannedBankerCards = [b1, b2];

        _roundPlayerPair = p1.Rank == p2.Rank;
        _roundBankerPair = b1.Rank == b2.Rank;
        _roundIsNatural = BaccaratRules.IsNatural(_plannedPlayerCards, _plannedBankerCards);

        if (!_roundIsNatural)
        {
            int pTwo = BaccaratRules.GetHandScore(_plannedPlayerCards);
            int bTwo = BaccaratRules.GetHandScore(_plannedBankerCards);

            int? pThirdVal = null;
            if (BaccaratRules.ShouldPlayerDraw(pTwo))
            {
                Card p3 = _shoe.Draw();
                _plannedPlayerCards.Add(p3);
                pThirdVal = BaccaratRules.GetCardValue(p3);
            }

            if (BaccaratRules.ShouldBankerDraw(bTwo, pThirdVal))
            {
                Card b3 = _shoe.Draw();
                _plannedBankerCards.Add(b3);
            }
        }

        int finalPlayerScore = BaccaratRules.GetHandScore(_plannedPlayerCards);
        int finalBankerScore = BaccaratRules.GetHandScore(_plannedBankerCards);
        _roundOutcome = BaccaratRules.DetermineOutcome(finalPlayerScore, finalBankerScore);

        //build timed dealing sequence: p1 -> b1 -> p2 -> b2 -> (p3) -> (b3)
        _playerCards.Clear();
        _bankerCards.Clear();
        _dealQueue.Clear();

        _dealQueue.Add(new DealStep(true, _plannedPlayerCards[0], GetPlayerCardTarget(0), false));
        _dealQueue.Add(new DealStep(false, _plannedBankerCards[0], GetBankerCardTarget(0), false));
        _dealQueue.Add(new DealStep(true, _plannedPlayerCards[1], GetPlayerCardTarget(1), false));
        _dealQueue.Add(new DealStep(false, _plannedBankerCards[1], GetBankerCardTarget(1), false));

        if (_plannedPlayerCards.Count == 3)
        {
            _dealQueue.Add(new DealStep(true, _plannedPlayerCards[2], GetPlayerCardTarget(2), true));
        }
        if (_plannedBankerCards.Count == 3)
        {
            _dealQueue.Add(new DealStep(false, _plannedBankerCards[2], GetBankerCardTarget(2), true));
        }

        _dealStepIndex = 0;
        _dealStepTimer = 0.05f;
        _state = BaccaratState.Dealing;
    }

    private static Vector2 GetPlayerCardTarget(int index) => index switch
    {
        0 => new Vector2(543, 405),
        1 => new Vector2(699, 405),
        2 => new Vector2(354, 405), //sideways 3rd card on outer left
        _ => new Vector2(543, 405)
    };

    private static Vector2 GetBankerCardTarget(int index) => index switch
    {
        0 => new Vector2(1221, 405),
        1 => new Vector2(1377, 405),
        2 => new Vector2(1566, 405), //sideways 3rd card on outer right
        _ => new Vector2(1221, 405)
    };

    private void UpdateDealing(float dt)
    {
        //spacebar skips remaining deal delay
        if (Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            while (_dealStepIndex < _dealQueue.Count)
            {
                SpawnDealStep(_dealQueue[_dealStepIndex++], instant: true);
            }
            SettleRound(silent: false);
            _state = BaccaratState.Result;
            return;
        }

        _dealStepTimer -= dt;
        if (_dealStepTimer <= 0f)
        {
            if (_dealStepIndex < _dealQueue.Count)
            {
                var step = _dealQueue[_dealStepIndex++];
                SpawnDealStep(step, instant: false);

                bool pauseBeforeThird = _dealStepIndex == 4 && _dealQueue.Count > 4;
                float baseDelay = _fastMode ? 0.16f : 0.42f;
                _dealStepTimer = pauseBeforeThird ? baseDelay * 1.55f : baseDelay;
            }
            else
            {
                //all cards dealt — wait until last card flip finishes
                bool allRevealed = true;
                foreach (var c in _playerCards) if (c.FlipProgress < 0.98f) allRevealed = false;
                foreach (var c in _bankerCards) if (c.FlipProgress < 0.98f) allRevealed = false;

                if (allRevealed)
                {
                    SettleRound(silent: false);
                    _state = BaccaratState.Result;
                }
            }
        }
    }

    private void SpawnDealStep(DealStep step, bool instant)
    {
        Vector2 shoeOrigin = new(1180, 128);
        var visual = new DealtCardVisual
        {
            Card = step.Card,
            StartPos = shoeOrigin,
            TargetPos = step.TargetPos,
            Position = instant ? step.TargetPos : shoeOrigin,
            SlideProgress = instant ? 1f : 0f,
            FlipProgress = instant ? 1f : 0f,
            RotatedSideways = step.Sideways
        };

        if (step.IsPlayer) _playerCards.Add(visual);
        else _bankerCards.Add(visual);

        if (!instant)
        {
            PlaySnd(Sfx.Card, 0.72f, 0.94f + (float)_rand.NextDouble() * 0.14f);
        }
    }

    private void UpdateCardAnimations(float dt)
    {
        float slideSpeed = _fastMode ? 7.5f : 4.2f;
        float flipSpeed = _fastMode ? 6.5f : 3.6f;

        void AdvanceList(List<DealtCardVisual> list)
        {
            foreach (var c in list)
            {
                if (c.SlideProgress < 1f)
                {
                    c.SlideProgress = Math.Min(1f, c.SlideProgress + dt * slideSpeed);
                    float ease = 1f - MathF.Pow(1f - c.SlideProgress, 3f);
                    c.Position = Vector2.Lerp(c.StartPos, c.TargetPos, ease);
                }
                else if (c.FlipProgress < 1f)
                {
                    c.FlipProgress = Math.Min(1f, c.FlipProgress + dt * flipSpeed);
                }
            }
        }

        AdvanceList(_playerCards);
        AdvanceList(_bankerCards);
    }

    private void SettleRound(bool silent)
    {
        if (_roundSettled) return;
        _roundSettled = true;

        int pScore = BaccaratRules.GetHandScore(_plannedPlayerCards);
        int bScore = BaccaratRules.GetHandScore(_plannedBankerCards);

        decimal totalReturn = 0m;
        bool wonBigSideOrTie = false;

        foreach (BaccaratBetSpot spot in Enum.GetValues(typeof(BaccaratBetSpot)))
        {
            decimal wager = _bets[spot];
            if (wager <= 0m) continue;

            decimal ret = BaccaratRules.CalculateSpotReturn(spot, wager, _roundOutcome, _roundPlayerPair, _roundBankerPair);
            totalReturn += ret;

            if (ret > wager && spot is BaccaratBetSpot.Tie or BaccaratBetSpot.PlayerPair or BaccaratBetSpot.BankerPair)
            {
                wonBigSideOrTie = true;
            }
        }

        if (totalReturn > 0m)
        {
            _currency.Add(totalReturn);
        }

        _lastRoundReturn = totalReturn;
        _lastRoundProfit = totalReturn - _activeRoundStake;

        //record to bead road history
        _history.Add(new BaccaratRoundRecord(_roundOutcome, pScore, bScore, _roundPlayerPair, _roundBankerPair, _roundIsNatural));

        //build headline text
        string natPrefix = _roundIsNatural ? "NATURAL " : "";
        _resultHeadline = _roundOutcome switch
        {
            BaccaratOutcome.PlayerWin => $"{natPrefix}PLAYER WINS!",
            BaccaratOutcome.BankerWin => $"{natPrefix}BANKER WINS!",
            _ => "TIE HAND!"
        };

        _resultColor = _roundOutcome switch
        {
            BaccaratOutcome.PlayerWin => new Color(96, 165, 250, 255),
            BaccaratOutcome.BankerWin => new Color(248, 113, 113, 255),
            _ => new Color(74, 222, 128, 255)
        };

        if (_lastRoundProfit > 0m)
        {
            _resultSubtext = $"WON {totalReturn:N2} COINS (+{_lastRoundProfit:N2})";
        }
        else if (_lastRoundProfit == 0m && totalReturn > 0m)
        {
            _resultSubtext = $"PUSH — RETURNED {totalReturn:N2} COINS";
        }
        else if (totalReturn > 0m)
        {
            _resultSubtext = $"RETURNED {totalReturn:N2} COINS ({_lastRoundProfit:N2})";
        }
        else
        {
            _resultSubtext = $"NO WIN THIS HAND (-{_activeRoundStake:N2})";
        }

        if (silent) return;

        //audio + celebration sparks
        if (wonBigSideOrTie)
        {
            PlaySnd(Sfx.BigWin, 0.85f);
            SpawnCelebrationSparks(42, Color.Gold);
        }
        else if (_lastRoundProfit > 0m)
        {
            PlaySnd(Sfx.Win, 0.78f);
            SpawnCelebrationSparks(24, _resultColor);
        }
        else if (_roundOutcome == BaccaratOutcome.Tie && totalReturn > 0m)
        {
            PlaySnd(Sfx.Win, 0.7f, 0.9f);
        }
        else
        {
            PlaySnd(Sfx.Loss, 0.65f);
        }
    }

    private void SpawnCelebrationSparks(int count, Color primary)
    {
        Vector2 origin = new(GameCanvas.Width * 0.5f, 260f);
        for (int i = 0; i < count; i++)
        {
            float ang = (float)_rand.NextDouble() * MathF.PI * 2f;
            float spd = 90f + (float)_rand.NextDouble() * 220f;
            Color c = i % 2 == 0 ? Color.Gold : primary;
            _sparks.Add(new BaccaratSpark(origin, new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 60f), c, 0.65f + (float)_rand.NextDouble() * 0.5f));
        }
    }

    private void UpdateSparks(float dt)
    {
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.Velocity.Y += 290f * dt;
            s.Position += s.Velocity * dt;
            s.Life -= dt;
            if (s.Life <= 0f) _sparks.RemoveAt(i);
        }
    }

    //draw
    public void Draw()
    {
        BaccaratRenderer.DrawTableBackground();

        DrawTopStrip();
        DrawHandZones();
        DrawBettingSpots();
        DrawControlBar();

        //draw sparks above table
        foreach (var s in _sparks)
        {
            float a = Math.Clamp(s.Life / s.MaxLife, 0f, 1f);
            Raylib.DrawCircleV(s.Position, 6.3f * a, new Color(s.Color.R, s.Color.G, s.Color.B, (byte)(255 * a)));
        }

        //shuffle toast
        if (_shuffleNoticeTimer > 0f)
        {
            float a = Math.Min(1f, _shuffleNoticeTimer);
            Rectangle toast = new(705, 261, 510, 51);
            Raylib.DrawRectangleRounded(toast, 0.4f, 6, new Color(255, 255, 255, (int)(245 * a)));
            Raylib.DrawRectangleRoundedLinesEx(toast, 0.4f, 6, 2f, new Color(220, 102, 38, (int)(255 * a)));
            UiFont.DrawCenteredInRect(_shuffleNotice, toast, 19.5f, new Color(220, 102, 38, (int)(255 * a)), isBold: true);
        }

        bool backClicked = BingoPlusHeader.Draw("BACCARAT", _currency);
        if (backClicked && !_showOutOfCoinsModal && !_consumedEscapeThisFrame)
        {
            IsFinished = true;
        }

        if (_showOutOfCoinsModal)
        {
            DrawOutOfCoinsModal();
        }
    }

    private void DrawTopStrip()
    {
        //left: 8-deck shoe status panel
        Raylib.DrawRectangleRounded(ShoeBoxRect, 0.14f, 6, Color.White);
        Raylib.DrawRectangleRoundedLinesEx(ShoeBoxRect, 0.14f, 6, 2f, new Color(210, 214, 220, 255));

        UiFont.DrawText("8-DECK CASINO SHOE", ShoeBoxRect.X + 21, ShoeBoxRect.Y + 15, 16.5f, new Color(220, 102, 38, 255), isBold: true);
        UiFont.DrawText($"{_shoe.Remaining} / {BaccaratShoe.TotalCards} CARDS LEFT", ShoeBoxRect.X + 21, ShoeBoxRect.Y + 39, 21, new Color(30, 35, 45, 255), isBold: true);

        //shoe progress bar
        Rectangle barBg = new(ShoeBoxRect.X + 21, ShoeBoxRect.Y + 75, ShoeBoxRect.Width - 42, 15);
        Raylib.DrawRectangleRounded(barBg, 0.5f, 4, new Color(230, 233, 238, 255));
        float pct = _shoe.Remaining / (float)BaccaratShoe.TotalCards;
        Raylib.DrawRectangleRounded(new Rectangle(barBg.X, barBg.Y, barBg.Width * pct, barBg.Height), 0.5f, 4,
            pct < 0.15f ? new Color(220, 38, 38, 255) : new Color(220, 102, 38, 255));

        //fast deal toggle
        bool fastHov = UiImageButton.IsHovered(FastToggleRect);
        Color fastBg = _fastMode ? new Color(220, 102, 38, 255) : Color.White;
        Color fastBorder = _fastMode ? new Color(220, 102, 38, 255) : (fastHov ? new Color(220, 102, 38, 255) : new Color(210, 214, 220, 255));
        Raylib.DrawRectangleRounded(FastToggleRect, 0.25f, 6, fastBg);
        Raylib.DrawRectangleRoundedLinesEx(FastToggleRect, 0.25f, 6, 2f, fastBorder);
        UiFont.DrawCenteredInRect(_fastMode ? "FAST: ON" : "FAST: OFF", FastToggleRect, 19.5f, _fastMode ? Color.White : new Color(30, 35, 45, 255), isBold: true);

        //right: authentic bead plate roadmap
        BaccaratRenderer.DrawRoadmapPanel(RoadmapRect, _history);
    }

    private void DrawHandZones()
    {
        //live visible scores (only count cards that have flipped past 0.5!)
        int visiblePlayerScore = ComputeVisibleScore(_playerCards);
        int visibleBankerScore = ComputeVisibleScore(_bankerCards);
        bool hasPlayerCards = _playerCards.Count > 0;
        bool hasBankerCards = _bankerCards.Count > 0;

        bool playerWon = _state == BaccaratState.Result && _roundOutcome == BaccaratOutcome.PlayerWin;
        bool bankerWon = _state == BaccaratState.Result && _roundOutcome == BaccaratOutcome.BankerWin;

        //player header & score bubble
        DrawSideHeader("PLAYER", 579, 262, new Color(59, 130, 246, 255), hasPlayerCards ? visiblePlayerScore : null, playerWon);

        //banker header & score bubble
        DrawSideHeader("BANKER", 1341, 262, new Color(239, 68, 68, 255), hasBankerCards ? visibleBankerScore : null, bankerWon);

        //card slot outlines when table is waiting for bets
        if (_state == BaccaratState.Betting)
        {
            DrawCardPlaceholder(GetPlayerCardTarget(0));
            DrawCardPlaceholder(GetPlayerCardTarget(1));
            DrawCardPlaceholder(GetBankerCardTarget(0));
            DrawCardPlaceholder(GetBankerCardTarget(1));

            UiFont.DrawCenteredInRect("PLACE YOUR BETS", new Rectangle(778, 345, 364, 42), 26, new Color(220, 102, 38, 255), isBold: true);
            UiFont.DrawCenteredInRect("Select a chip below,", new Rectangle(778, 392, 364, 28), 18, new Color(115, 122, 135, 255));
            UiFont.DrawCenteredInRect("then click a bet spot", new Rectangle(778, 418, 364, 28), 18, new Color(115, 122, 135, 255));
        }

        //draw player cards
        for (int i = 0; i < _playerCards.Count; i++)
        {
            var c = _playerCards[i];
            BaccaratRenderer.DrawAnimatedCard(c.Card, c.Position, c.FlipProgress, c.RotatedSideways, highlightGold: playerWon);
        }

        //draw banker cards
        for (int i = 0; i < _bankerCards.Count; i++)
        {
            var c = _bankerCards[i];
            BaccaratRenderer.DrawAnimatedCard(c.Card, c.Position, c.FlipProgress, c.RotatedSideways, highlightGold: bankerWon);
        }

        //center vs or result banner
        if (_state == BaccaratState.Dealing)
        {
            Raylib.DrawCircle(960, 399, 39, Color.White);
            Raylib.DrawCircleLines(960, 399, 39, new Color(220, 102, 38, 255));
            UiFont.DrawCenteredInRect("VS", new Rectangle(921, 360, 78, 78), 27, new Color(220, 102, 38, 255), isBold: true);
        }
        else if (_state == BaccaratState.Result)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(_resultPulse);
            Rectangle banner = new(705, 327, 510, 144);
            Raylib.DrawRectangleRounded(banner, 0.2f, 8, Color.White);
            Raylib.DrawRectangleRoundedLinesEx(banner, 0.2f, 8, 3f,
                new Color(_resultColor.R, _resultColor.G, _resultColor.B, (byte)(180 + 75 * pulse)));

            UiFont.DrawCenteredInRect(_resultHeadline, new Rectangle(banner.X, banner.Y + 18, banner.Width, 51), 36, _resultColor, isBold: true);

            Color subCol = _lastRoundProfit > 0m ? new Color(22, 163, 74, 255) : _lastRoundProfit == 0m && _lastRoundReturn > 0m ? new Color(220, 102, 38, 255) : new Color(115, 122, 135, 255);
            UiFont.DrawCenteredInRect(_resultSubtext, new Rectangle(banner.X, banner.Y + 72, banner.Width, 36), 22.5f, subCol, isBold: true);

            //show pair hit callouts if any
            if (_roundPlayerPair || _roundBankerPair)
            {
                string pairTag = (_roundPlayerPair, _roundBankerPair) switch
                {
                    (true, true) => "PLAYER PAIR & BANKER PAIR!",
                    (true, false) => "PLAYER PAIR HIT! (11:1)",
                    _ => "BANKER PAIR HIT! (11:1)"
                };
                UiFont.DrawCenteredInRect(pairTag, new Rectangle(banner.X, banner.Y + 109.5f, banner.Width, 27), 16.5f, new Color(220, 102, 38, 255), isBold: true);
            }
        }
    }

    private static int ComputeVisibleScore(List<DealtCardVisual> cards)
    {
        int sum = 0;
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i].FlipProgress >= 0.5f)
            {
                sum += BaccaratRules.GetCardValue(cards[i].Card);
            }
        }
        return sum % 10;
    }

    private static void DrawSideHeader(string label, float centerX, float y, Color accent, int? score, bool isWinner)
    {
        Rectangle pill = new(centerX - 153, y - 24, 306, 51);
        Raylib.DrawRectangleRounded(pill, 0.5f, 8, Color.White);
        Raylib.DrawRectangleRoundedLinesEx(pill, 0.5f, 8, isWinner ? 3f : 2f, isWinner ? new Color(220, 102, 38, 255) : accent);

        UiFont.DrawText(label, pill.X + 30, pill.Y + 10.5f, 25.5f, accent, isBold: true);

        //score circle on right end of pill
        Vector2 sc = new(pill.X + pill.Width - 33, pill.Y + pill.Height * 0.5f);
        Raylib.DrawCircleV(sc, 22.5f, isWinner ? new Color(220, 102, 38, 255) : accent);
        string scoreStr = score.HasValue ? score.Value.ToString() : "-";
        UiFont.DrawCenteredInRect(scoreStr, new Rectangle(sc.X - 22.5f, sc.Y - 22.5f, 45, 45), 25.5f,
            Color.White, isBold: true);
    }

    private static void DrawCardPlaceholder(Vector2 center)
    {
        Rectangle r = new(center.X - BaccaratRenderer.CardWidth * 0.5f, center.Y - BaccaratRenderer.CardHeight * 0.5f, BaccaratRenderer.CardWidth, BaccaratRenderer.CardHeight);
        Raylib.DrawRectangleRounded(r, 0.12f, 8, new Color(240, 242, 246, 255));
        Raylib.DrawRectangleRoundedLinesEx(r, 0.12f, 8, 2f, new Color(210, 214, 220, 255));
    }

    private void DrawBettingSpots()
    {
        DrawSingleSpot(BaccaratBetSpot.PlayerPair, "PLAYER PAIR", "PAYS 11 : 1", new Color(37, 99, 235, 255),
            isWinningSpot: _state == BaccaratState.Result && _roundPlayerPair);

        DrawSingleSpot(BaccaratBetSpot.Player, "PLAYER", "PAYS 1 : 1", new Color(37, 99, 235, 255),
            isWinningSpot: _state == BaccaratState.Result && _roundOutcome == BaccaratOutcome.PlayerWin);

        DrawSingleSpot(BaccaratBetSpot.Tie, "TIE", "PAYS 8 : 1", new Color(22, 163, 74, 255),
            isWinningSpot: _state == BaccaratState.Result && _roundOutcome == BaccaratOutcome.Tie);

        DrawSingleSpot(BaccaratBetSpot.Banker, "BANKER", "PAYS 0.95 : 1", new Color(220, 38, 38, 255),
            isWinningSpot: _state == BaccaratState.Result && _roundOutcome == BaccaratOutcome.BankerWin);

        DrawSingleSpot(BaccaratBetSpot.BankerPair, "BANKER PAIR", "PAYS 11 : 1", new Color(220, 38, 38, 255),
            isWinningSpot: _state == BaccaratState.Result && _roundBankerPair);
    }

    private void DrawSingleSpot(BaccaratBetSpot spot, string title, string odds, Color accent, bool isWinningSpot)
    {
        Rectangle rect = GetSpotRect(spot);
        bool interactive = _state is BaccaratState.Betting or BaccaratState.Result;
        bool hovered = interactive && UiImageButton.IsHovered(rect);
        decimal bet = _bets[spot];

        float pulse = isWinningSpot ? (0.5f + 0.5f * MathF.Sin(_resultPulse * 1.4f)) : 0f;

        Color fill = isWinningSpot
            ? new Color(255, 245, 238, 255)
            : hovered
                ? new Color(248, 249, 252, 255)
                : Color.White;

        Color border = isWinningSpot
            ? new Color(220, 102, 38, 255)
            : hovered
                ? new Color(220, 102, 38, 255)
                : bet > 0m
                    ? accent
                    : new Color(210, 214, 220, 255);

        Raylib.DrawRectangleRounded(rect, 0.12f, 8, fill);
        Raylib.DrawRectangleRoundedLinesEx(rect, 0.12f, 8, isWinningSpot || hovered || bet > 0m ? 2.5f : 1.5f, border);

        //title & odds
        float titleSize = spot is BaccaratBetSpot.PlayerPair or BaccaratBetSpot.BankerPair ? 24f : 31.5f;
        UiFont.DrawCenteredInRect(title, new Rectangle(rect.X, rect.Y + 18, rect.Width, 39), titleSize,
            isWinningSpot ? new Color(220, 102, 38, 255) : accent, isBold: true);
        UiFont.DrawCenteredInRect(odds, new Rectangle(rect.X, rect.Y + 57, rect.Width, 27), 18,
            new Color(115, 122, 135, 255), isBold: true);

        //chip stack if wager placed
        if (bet > 0m)
        {
            BaccaratRenderer.DrawBetStack(new Vector2(rect.X + rect.Width * 0.5f, rect.Y + rect.Height - 81f), bet);
        }
        else if (hovered && _state == BaccaratState.Betting)
        {
            UiFont.DrawCenteredInRect($"+ {ChipValues[_selectedChipIndex]} COINS", new Rectangle(rect.X, rect.Y + rect.Height - 66, rect.Width, 36),
                18, new Color(220, 102, 38, 255), isBold: true);
        }
    }

    private void DrawControlBar()
    {
        Raylib.DrawRectangleRec(ControlBarRect, Color.White);
        Raylib.DrawRectangleLinesEx(ControlBarRect, 2f, new Color(210, 214, 220, 255));

        //left readout box (total bet + last payout)
        decimal totalBet = _state == BaccaratState.Betting ? GetTotalBet(_bets) : _activeRoundStake;
        Rectangle statPanel = new(60, 864, 249, 165);
        Raylib.DrawRectangleRounded(statPanel, 0.12f, 6, new Color(248, 249, 251, 255));
        Raylib.DrawRectangleRoundedLinesEx(statPanel, 0.12f, 6, 1.5f, new Color(210, 214, 220, 255));

        UiFont.DrawText("TOTAL BET", statPanel.X + 18, statPanel.Y + 15, 15, new Color(115, 122, 135, 255), isBold: true);
        UiFont.DrawText($"{totalBet:N2}", statPanel.X + 18, statPanel.Y + 34.5f, 27, new Color(220, 102, 38, 255), isBold: true);

        UiFont.DrawText("LAST RETURN", statPanel.X + 18, statPanel.Y + 81, 15, new Color(115, 122, 135, 255), isBold: true);
        Color retCol = _lastRoundReturn > 0m ? new Color(22, 163, 74, 255) : new Color(30, 35, 45, 255);
        UiFont.DrawText($"{_lastRoundReturn:N2}", statPanel.X + 18, statPanel.Y + 100.5f, 24, retCol, isBold: true);

        UiFont.DrawText("L-Click: Bet | R-Click: Undo", statPanel.X + 12, statPanel.Y + 138, 14.25f, new Color(115, 122, 135, 255));

        //center: interactive casino chip rack
        UiFont.DrawText("SELECT CHIP DENOMINATION", 561, 858, 16.5f, new Color(115, 122, 135, 255), isBold: true);

        decimal currentPending = _state == BaccaratState.Betting ? GetTotalBet(_bets) : 0m;
        for (int i = 0; i < ChipValues.Length; i++)
        {
            Vector2 c = GetChipCenter(i);
            bool selected = i == _selectedChipIndex;
            bool affordable = currentPending + ChipValues[i] <= _currency.Balance;
            if (selected) c.Y -= 12f;

            BaccaratRenderer.DrawCasinoChip(c, 42f, ChipValues[i], selected, affordable);
        }

        //right buttons: clear, 2x, rebet, deal
        bool isDealing = _state == BaccaratState.Dealing;
        bool hasBets = GetTotalBet(_bets) > 0m;
        bool hasLastBets = GetTotalBet(_lastBets) > 0m;

        DrawActionButton(ClearBtnRect, _state == BaccaratState.Result ? "NEW BET" : "CLEAR", 19.5f,
            new Color(245, 246, 248, 255), enabled: !isDealing && (hasBets || _state == BaccaratState.Result));

        DrawActionButton(DoubleBtnRect, "2X BET", 19.5f,
            new Color(245, 246, 248, 255), enabled: !isDealing && (hasBets || (_state == BaccaratState.Result && hasLastBets)));

        DrawActionButton(RebetBtnRect, "REBET PREVIOUS", 19.5f,
            new Color(245, 246, 248, 255), enabled: !isDealing && hasLastBets);

        //main deal / rebet & deal cta
        string dealTitle = _state switch
        {
            BaccaratState.Dealing => "DEALING...",
            BaccaratState.Result => hasLastBets ? "REBET & DEAL" : "NEW HAND",
            _ => "DEAL"
        };
        string dealSub = _state switch
        {
            BaccaratState.Dealing => "[SPACE] SKIP",
            BaccaratState.Result => hasLastBets ? $"{GetTotalBet(_lastBets):N2} COINS  |  [SPACE]" : "SELECT BET",
            _ => hasBets ? $"{totalBet:N2} COINS  |  [SPACE]" : "CLICK TABLE TO BET"
        };

        bool dealEnabled = _state == BaccaratState.Dealing || hasBets || hasLastBets;
        bool dealHov = dealEnabled && UiImageButton.IsHovered(DealBtnRect);
        if (dealEnabled)
        {
            Rectangle drawDeal = dealHov
                ? new Rectangle(DealBtnRect.X - 3f, DealBtnRect.Y - 4f, DealBtnRect.Width + 6f, DealBtnRect.Height + 8f)
                : DealBtnRect;
            UiButton.DrawNinePatch(drawDeal, dealHov ? new Color(210, 210, 210, 255) : Color.White);
            UiFont.DrawCenteredInRect(dealTitle, new Rectangle(drawDeal.X, drawDeal.Y + 30, drawDeal.Width, 48), 34.5f, Color.White, isBold: true);
            UiFont.DrawCenteredInRect(dealSub, new Rectangle(drawDeal.X, drawDeal.Y + 87, drawDeal.Width, 33), 18, Color.White, isBold: true);
        }
        else
        {
            Raylib.DrawRectangleRounded(DealBtnRect, 0.14f, 8, new Color(235, 237, 240, 255));
            Raylib.DrawRectangleRoundedLinesEx(DealBtnRect, 0.14f, 8, 2f, new Color(210, 214, 220, 255));
            UiFont.DrawCenteredInRect(dealTitle, new Rectangle(DealBtnRect.X, DealBtnRect.Y + 30, DealBtnRect.Width, 48), 34.5f, new Color(115, 122, 135, 255), isBold: true);
            UiFont.DrawCenteredInRect(dealSub, new Rectangle(DealBtnRect.X, DealBtnRect.Y + 87, DealBtnRect.Width, 33), 18, new Color(115, 122, 135, 255), isBold: true);
        }
    }

    private static void DrawActionButton(Rectangle rect, string label, float fontSize, Color baseBg, bool enabled)
    {
        bool hov = enabled && UiImageButton.IsHovered(rect);
        Color fill = !enabled
            ? new Color(235, 237, 240, 255)
            : hov
                ? new Color(255, 245, 238, 255)
                : Color.White;

        Raylib.DrawRectangleRounded(rect, 0.18f, 6, fill);
        Raylib.DrawRectangleRoundedLinesEx(rect, 0.18f, 6, 1.5f,
            !enabled ? new Color(210, 214, 220, 255) : hov ? new Color(220, 102, 38, 255) : new Color(210, 214, 220, 255));
        UiFont.DrawCenteredInRect(label, rect, fontSize, enabled ? (hov ? new Color(220, 102, 38, 255) : new Color(30, 35, 45, 255)) : new Color(145, 152, 165, 255), isBold: true);
    }

    //out of coins modal
    private void UpdateOutOfCoinsModal()
    {
        if (UiImageButton.WasClicked(ModalCloseBtnRect) || Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            _showOutOfCoinsModal = false;
            _consumedEscapeThisFrame = true;
            return;
        }

        if (UiImageButton.WasClicked(ModalDepositBtnRect))
        {
            _showOutOfCoinsModal = false;
            WantsDeposit = true;
            IsFinished = true;
            return;
        }

        if (UiImageButton.WasClicked(ModalLobbyBtnRect))
        {
            _showOutOfCoinsModal = false;
            WantsDeposit = false;
            IsFinished = true;
        }
    }

    private void DrawOutOfCoinsModal()
    {
        Raylib.DrawRectangle(0, 0, GameCanvas.Width, GameCanvas.Height, new Color(0, 0, 0, 210));
        Raylib.DrawRectangleRec(ModalBoxRect, new Color(18, 24, 38, 255));
        Raylib.DrawRectangleLinesEx(ModalBoxRect, 3, Color.Gold);

        bool closeHov = UiImageButton.IsHovered(ModalCloseBtnRect);
        Raylib.DrawRectangleRec(ModalCloseBtnRect, closeHov ? new Color(220, 38, 38, 200) : new Color(36, 44, 62, 255));
        Raylib.DrawRectangleLinesEx(ModalCloseBtnRect, 1.5f, closeHov ? Color.Red : Color.Gray);
        UiFont.DrawCenteredInRect("X", ModalCloseBtnRect, 21, Color.White, isBold: true);

        UiFont.DrawCenteredInRect("! OUT OF COINS !", new Rectangle(ModalBoxRect.X, ModalBoxRect.Y + 42, ModalBoxRect.Width, 51), 36, Color.Gold, isBold: true);
        UiFont.DrawCenteredInRect("Not enough coins for this wager.", new Rectangle(ModalBoxRect.X + 30, ModalBoxRect.Y + 120, ModalBoxRect.Width - 60, 42), 27, Color.White);
        UiFont.DrawCenteredInRect($"Your current balance: {_currency.Balance:N2} coins", new Rectangle(ModalBoxRect.X + 30, ModalBoxRect.Y + 172, ModalBoxRect.Width - 60, 39), 24, Color.LightGray);
        UiFont.DrawCenteredInRect("Deposit more coins or select a smaller chip.", new Rectangle(ModalBoxRect.X + 30, ModalBoxRect.Y + 228, ModalBoxRect.Width - 60, 33), 21, new Color(160, 174, 192, 255));

        bool depHov = UiImageButton.IsHovered(ModalDepositBtnRect);
        Raylib.DrawRectangleRec(ModalDepositBtnRect, depHov ? new Color(40, 200, 100, 255) : new Color(34, 160, 80, 255));
        Raylib.DrawRectangleLinesEx(ModalDepositBtnRect, 3, depHov ? Color.Lime : Color.Gold);
        UiFont.DrawCenteredInRect("DEPOSIT MORE", ModalDepositBtnRect, 24, Color.White, isBold: true);

        bool lobHov = UiImageButton.IsHovered(ModalLobbyBtnRect);
        Raylib.DrawRectangleRec(ModalLobbyBtnRect, lobHov ? new Color(71, 85, 105, 255) : new Color(51, 65, 85, 255));
        Raylib.DrawRectangleLinesEx(ModalLobbyBtnRect, 1.5f, lobHov ? Color.White : Color.Gray);
        UiFont.DrawCenteredInRect("RETURN TO LOBBY", ModalLobbyBtnRect, 22.5f, Color.LightGray, isBold: true);
    }

    //helper types
    private sealed class DealtCardVisual
    {
        public Card Card = null!;
        public Vector2 StartPos;
        public Vector2 TargetPos;
        public Vector2 Position;
        public float SlideProgress;
        public float FlipProgress;
        public bool RotatedSideways;
    }

    private sealed record DealStep(bool IsPlayer, Card Card, Vector2 TargetPos, bool Sideways);

    private sealed class BaccaratSpark
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public Color Color;
        public float Life;
        public float MaxLife;

        public BaccaratSpark(Vector2 pos, Vector2 vel, Color color, float life)
        {
            Position = pos;
            Velocity = vel;
            Color = color;
            Life = life;
            MaxLife = life;
        }
    }
}
