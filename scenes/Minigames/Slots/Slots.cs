using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

public enum SlotSymbolType
{
    Yellow,
    Blue,
    Orange,
    Cyan,
    Green,
    Purple,
    Heart,
    Swirl,
    Star,
    Bomb,
    Scatter
}

public sealed class SlotCell
{
    public SlotSymbolType Symbol;
    public float Y;
    public float TargetY;
    public float VelocityY;
    public bool IsWinning;
    public float Scale = 1f;
    public int BombMultiplier = 1;
    public bool IsEmpty;
}

public sealed class SlotsMinigame : IMinigame, IDepositRequester
{
    public const int Cols = 6;
    public const int Rows = 5;
    private const float CellSize = 136f;
    private const float CellGap = 14f;

    // Grid Coordinates (Centered inside 1210 x 945 Slots Window)
    public const float GridStartX = 237f;
    public const float GridStartY = 242f;

    // 2-Column Wireframe Layout Constants (1920 x 1080)
    private static readonly Rectangle SlotsWindowRect = new(75, 105, 1210, 945);
    private static readonly Rectangle SpinBtnRect = new(1405, 105, 350, 350);
    private static readonly Rectangle ControlCardRect = new(1315, 485, 530, 565);

    private static readonly Rectangle TurboBtnRect = new(1345, 540, 225, 72);
    private static readonly Rectangle AutoBtnRect = new(1590, 540, 225, 72);
    private static readonly Rectangle BetMinusRect = new(1345, 674, 72, 72);
    private static readonly Rectangle BetPillRect = new(1429, 674, 302, 72);
    private static readonly Rectangle BetPlusRect = new(1743, 674, 72, 72);
    private static Rectangle GetBetPresetRect(int index) => new(1345 + (index % 3) * 161.5f, 772 + (index / 3) * 74f, 147, 62);

    private readonly CurrencyManager _currency;
    private readonly Random _rand = new();
    private readonly SlotsFX _fx = new();

    // Textures
    private readonly Dictionary<SlotSymbolType, Texture2D> _symbolTextures = [];
    private Texture2D _texBg;
    private Texture2D _texBtnSpin;
    private Texture2D _texBannerBigWin;
    private Texture2D _texBannerMegaWin;
    private Texture2D _texBannerSensational;

    // Audio SFX
    private Sound _sndSpin;
    private Sound _sndReelDrop;
    private Sound _sndMatchPop;
    private Sound _sndTumble;
    private Sound _sndBombExplode;
    private Sound _sndWinChime;
    private Sound _sndBigWin;
    private Sound _sndUiClick;
    private Sound _sndError;
    private bool _isAudioLoaded;

    // Grid Data
    private readonly SlotCell[,] _grid = new SlotCell[Cols, Rows];

    // Betting
    private static readonly decimal[] BetPresets = [1m, 2m, 5m, 10m, 20m, 50m, 100m, 250m, 500m];
    private int _betIndex = 3; // Default 10m
    private decimal CurrentBet => BetPresets[_betIndex];

    // Game State
    private enum SlotsState
    {
        Idle,
        DroppingNewSpin,
        Evaluating,
        ExplodingWins,
        Tumbling,
        DetonatingBombs,
        WinCelebration
    }

    private SlotsState _state = SlotsState.Idle;
    private float _stateTimer;

    // Tumble & Wins
    private decimal _roundWin;
    private decimal _displayWin;
    private int _tumbleCombo = 1;
    private int _accumulatedBombMultiplier = 0;
    private readonly List<SlotCell> _activeBombs = [];

    // Celebration
    private string _winTierName = "";
    private Texture2D _winBanner;
    private float _celebrationTimer;

    // Options
    private bool _turboMode = false;
    private bool _autoSpin = false;
    private float _autoSpinDelay;

    public string Name => "Slots";
    public bool IsFinished { get; private set; }
    public bool WantsDeposit { get; private set; }
    private bool _showOutOfCoinsModal = false;

    private static readonly SlotSymbolType[] RegularCandies =
    [
        SlotSymbolType.Yellow,
        SlotSymbolType.Blue,
        SlotSymbolType.Orange,
        SlotSymbolType.Cyan,
        SlotSymbolType.Green,
        SlotSymbolType.Purple,
        SlotSymbolType.Heart,
        SlotSymbolType.Swirl,
        SlotSymbolType.Star
    ];

    private SlotSymbolType _favoredSymbolA = SlotSymbolType.Yellow;
    private SlotSymbolType _favoredSymbolB = SlotSymbolType.Blue;

    private void PickFavoredSymbols()
    {
        int idxA = _rand.Next(RegularCandies.Length);
        int idxB = (_rand.Next(RegularCandies.Length - 1) + idxA + 1) % RegularCandies.Length;
        _favoredSymbolA = RegularCandies[idxA];
        _favoredSymbolB = RegularCandies[idxB];
    }

    public SlotsMinigame(CurrencyManager currency)
    {
        _currency = currency ?? throw new ArgumentNullException(nameof(currency));
        InitGrid();
        LoadAssets();
    }

    private void InitGrid()
    {
        PickFavoredSymbols();
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                float targetY = GridStartY + r * (CellSize + CellGap);
                _grid[c, r] = new SlotCell
                {
                    Symbol = GetRandomSymbol(),
                    Y = targetY,
                    TargetY = targetY,
                    IsEmpty = false
                };
            }
        }
    }

    private void LoadAssets()
    {
        _fx.LoadAssets();

        _symbolTextures[SlotSymbolType.Yellow] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_yellow.png");
        _symbolTextures[SlotSymbolType.Blue] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_blue.png");
        _symbolTextures[SlotSymbolType.Orange] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_orange.png");
        _symbolTextures[SlotSymbolType.Cyan] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_cyan.png");
        _symbolTextures[SlotSymbolType.Green] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_green.png");
        _symbolTextures[SlotSymbolType.Purple] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_purple.png");
        _symbolTextures[SlotSymbolType.Heart] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_heart.png");
        _symbolTextures[SlotSymbolType.Swirl] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_swirl.png");
        _symbolTextures[SlotSymbolType.Star] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_star.png");
        _symbolTextures[SlotSymbolType.Bomb] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_bomb.png");
        _symbolTextures[SlotSymbolType.Scatter] = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/sym_scatter.png");

        _texBg = UiImageButton.LoadTexture("scenes/UI/assets/bg_resizable.png");
        _texBtnSpin = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/btn_slots_spin.png");

        _texBannerBigWin = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/banner_bigwin.png");
        _texBannerMegaWin = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/banner_megawin.png");
        _texBannerSensational = UiImageButton.LoadTexture("scenes/Minigames/Slots/assets/banner_sensational.png");

        LoadAudio();
    }

    private void LoadAudio()
    {
        if (_isAudioLoaded || !Raylib.IsAudioDeviceReady()) return;

        _sndSpin = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_spin.wav");
        _sndReelDrop = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_reel_drop.wav");
        _sndMatchPop = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_match_pop.wav");
        _sndTumble = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_tumble.wav");
        _sndBombExplode = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_bomb_explode.wav");
        _sndWinChime = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_win_chime.wav");
        _sndBigWin = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_bigwin.wav");
        _sndUiClick = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_ui_click.wav");
        _sndError = CasinoSfx.LoadSound("scenes/Minigames/Slots/assets/audio/sfx_error.wav");
        _isAudioLoaded = true;
    }

    private void UnloadAudio()
    {
        if (!_isAudioLoaded) return;

        CasinoSfx.UnloadSound(ref _sndSpin);
        CasinoSfx.UnloadSound(ref _sndReelDrop);
        CasinoSfx.UnloadSound(ref _sndMatchPop);
        CasinoSfx.UnloadSound(ref _sndTumble);
        CasinoSfx.UnloadSound(ref _sndBombExplode);
        CasinoSfx.UnloadSound(ref _sndWinChime);
        CasinoSfx.UnloadSound(ref _sndBigWin);
        CasinoSfx.UnloadSound(ref _sndUiClick);
        CasinoSfx.UnloadSound(ref _sndError);
        _isAudioLoaded = false;
    }

    private void PlaySnd(Sound sound, float volume = 1f, float pitch = 1f)
    {
        if (!_isAudioLoaded) return;
        CasinoSfx.PlaySound(sound, volume, pitch);
    }

    public void Start()
    {
        LoadAudio();
        IsFinished = false;
        WantsDeposit = false;
        _showOutOfCoinsModal = false;
        _state = SlotsState.Idle;
        _roundWin = 0m;
        _displayWin = 0m;
        _tumbleCombo = 1;
        _accumulatedBombMultiplier = 0;
        _activeBombs.Clear();
        _fx.Clear();
    }

    public void Stop()
    {
        IsFinished = true;
        _autoSpin = false;
        _fx.Clear();
        UnloadAudio();
    }

    private SlotSymbolType GetRandomSymbol(bool isTumble = false, int combo = 1)
    {
        int roll = _rand.Next(1000);

        if (!isTumble)
        {
            // Initial Spin: Moderate Clustered Reel Weighting (Realistic Casino Hit Rate ~20-24%)
            // Favored Symbol A has 16.0% chance (160)
            // Favored Symbol B has 13.5% chance (135)
            // Scatter has 1.5% chance (15)
            // The remaining 7 regular candies share the remaining 690 (~98-99 each)
            if (roll < 160) return _favoredSymbolA;
            if (roll < 295) return _favoredSymbolB;
            if (roll < 310) return SlotSymbolType.Scatter;

            int normRoll = roll - 310;
            int otherIndex = 0;
            for (int i = 0; i < RegularCandies.Length; i++)
            {
                if (RegularCandies[i] == _favoredSymbolA || RegularCandies[i] == _favoredSymbolB)
                    continue;

                if (normRoll < (otherIndex + 1) * 98)
                    return RegularCandies[i];

                otherIndex++;
            }
            return SlotSymbolType.Star;
        }
        else
        {
            // Cascades / Tumbles:
            // Multiplier Bombs unlock on Cascade 2+ (combo >= 2):
            // Combo 2: 2.5% (25 / 1000) per tumbling cell
            // Combo 3: 4.5% (45 / 1000) per tumbling cell
            // Combo 4+: 7.5% (75 / 1000) per tumbling cell
            int bombChance = combo < 2 ? 0 : Math.Min(75, 25 + (combo - 2) * 20);
            if (roll < bombChance)
            {
                return SlotSymbolType.Bomb;
            }

            int remainingRoll = roll - bombChance;
            int totalPool = 1000 - bombChance;

            // In tumbles, distribute cleanly across all candies with 1% scatter
            int scatterPool = (int)(totalPool * 0.01f);
            if (remainingRoll < scatterPool) return SlotSymbolType.Scatter;

            int candyRoll = remainingRoll - scatterPool;
            int candyPool = totalPool - scatterPool;
            int slice = Math.Max(1, candyPool / RegularCandies.Length);

            int candyIndex = Math.Min(RegularCandies.Length - 1, candyRoll / slice);
            return RegularCandies[candyIndex];
        }
    }

    private Color GetSymbolColor(SlotSymbolType sym) => sym switch
    {
        SlotSymbolType.Yellow => new Color(255, 230, 40, 255),
        SlotSymbolType.Blue => new Color(50, 180, 255, 255),
        SlotSymbolType.Orange => new Color(255, 140, 0, 255),
        SlotSymbolType.Cyan => new Color(0, 230, 240, 255),
        SlotSymbolType.Green => new Color(40, 240, 100, 255),
        SlotSymbolType.Purple => new Color(190, 60, 240, 255),
        SlotSymbolType.Heart => new Color(255, 60, 80, 255),
        SlotSymbolType.Swirl => new Color(255, 100, 180, 255),
        SlotSymbolType.Star => new Color(255, 215, 0, 255),
        SlotSymbolType.Bomb => new Color(255, 80, 0, 255),
        SlotSymbolType.Scatter => new Color(255, 120, 200, 255),
        _ => Color.White
    };

    public void Update(float deltaTime)
    {
        if (IsFinished) return;

        if (_showOutOfCoinsModal)
        {
            switch (OutOfCoinsModal.Update())
            {
                case OutOfCoinsResult.Dismissed:
                    _showOutOfCoinsModal = false;
                    break;
                case OutOfCoinsResult.Deposit:
                    _showOutOfCoinsModal = false;
                    WantsDeposit = true;
                    IsFinished = true;
                    break;
                case OutOfCoinsResult.Lobby:
                    _showOutOfCoinsModal = false;
                    WantsDeposit = false;
                    IsFinished = true;
                    break;
            }
            return;
        }

        _fx.Update(deltaTime);

        // Win rolling number lerp
        if (_displayWin < _roundWin)
        {
            decimal step = Math.Max(0.5m, (_roundWin - _displayWin) * (decimal)(deltaTime * 8f));
            _displayWin = Math.Min(_roundWin, _displayWin + step);
        }

        // Global UI Toggles (Can be clicked at ANY time, even while spinning/tumbling!)
        if (UiImageButton.WasClicked(TurboBtnRect))
        {
            _turboMode = !_turboMode;
            PlaySnd(_sndUiClick, 0.65f);
        }

        if (UiImageButton.WasClicked(AutoBtnRect))
        {
            _autoSpin = !_autoSpin;
            PlaySnd(_sndUiClick, 0.65f);
            if (_autoSpin && _state == SlotsState.Idle)
            {
                TryTriggerSpin();
            }
        }
        else if (_autoSpin && UiImageButton.WasClicked(SpinBtnRect))
        {
            // Clicking STOP while Auto is running immediately stops Auto!
            _autoSpin = false;
            PlaySnd(_sndUiClick, 0.65f);
        }

        // State Machine
        switch (_state)
        {
            case SlotsState.Idle:
                UpdateIdle(deltaTime);
                break;
            case SlotsState.DroppingNewSpin:
                UpdateDropping(deltaTime);
                break;
            case SlotsState.Evaluating:
                UpdateEvaluating();
                break;
            case SlotsState.ExplodingWins:
                UpdateExploding(deltaTime);
                break;
            case SlotsState.Tumbling:
                UpdateTumbling(deltaTime);
                break;
            case SlotsState.DetonatingBombs:
                UpdateDetonatingBombs(deltaTime);
                break;
            case SlotsState.WinCelebration:
                UpdateCelebration(deltaTime);
                break;
        }
    }

    private void UpdateIdle(float deltaTime)
    {
        // Auto-spin delay check
        if (_autoSpin)
        {
            _autoSpinDelay += deltaTime;
            if (_autoSpinDelay >= (_turboMode ? 0.2f : 0.45f))
            {
                _autoSpinDelay = 0f;
                TryTriggerSpin();
            }
        }

        // Manual Spin Button (when auto is not active)
        if (!_autoSpin && (UiImageButton.WasClicked(SpinBtnRect) || Raylib.IsKeyPressed(KeyboardKey.Space)))
        {
            TryTriggerSpin();
        }

        // Bet Minus
        if (UiImageButton.WasClicked(BetMinusRect))
        {
            if (_betIndex > 0)
            {
                _betIndex--;
                PlaySnd(_sndUiClick, 0.65f);
            }
        }

        // Bet Plus
        if (UiImageButton.WasClicked(BetPlusRect))
        {
            if (_betIndex < BetPresets.Length - 1)
            {
                _betIndex++;
                PlaySnd(_sndUiClick, 0.65f);
            }
        }

        // Quick Bet Presets
        for (int i = 0; i < BetPresets.Length; i++)
        {
            if (UiImageButton.WasClicked(GetBetPresetRect(i)))
            {
                _betIndex = i;
                PlaySnd(_sndUiClick, 0.65f);
            }
        }
    }

    private void TryTriggerSpin()
    {
        if (_currency.Balance < CurrentBet || !_currency.TrySpend(CurrentBet))
        {
            _autoSpin = false;
            _showOutOfCoinsModal = true;
            PlaySnd(_sndError, 0.9f);
            return;
        }

        // Begin Spin
        PickFavoredSymbols();
        _roundWin = 0m;
        _displayWin = 0m;
        _tumbleCombo = 1;
        _accumulatedBombMultiplier = 0;
        _activeBombs.Clear();

        // Launch drop animation
        float dropSpeed = _turboMode ? 2800f : 1600f;
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                float targetY = GridStartY + r * (CellSize + CellGap);
                float startY = -CellSize * (Rows - r + 1) - c * 60f;

                var sym = GetRandomSymbol(isTumble: false, combo: 1);
                int bombMult = sym == SlotSymbolType.Bomb ? GetRandomBombMultiplier() : 1;

                _grid[c, r] = new SlotCell
                {
                    Symbol = sym,
                    Y = startY,
                    TargetY = targetY,
                    VelocityY = dropSpeed,
                    IsEmpty = false,
                    IsWinning = false,
                    Scale = 1f,
                    BombMultiplier = bombMult
                };
            }
        }

        _state = SlotsState.DroppingNewSpin;
        PlaySnd(_sndSpin, 0.85f);
    }

    private int GetRandomBombMultiplier()
    {
        int roll = _rand.Next(100);
        if (roll < 60) return 2;   // 60% -> 2x
        if (roll < 85) return 3;   // 25% -> 3x
        if (roll < 95) return 5;   // 10% -> 5x
        if (roll < 99) return 10;  //  4% -> 10x
        return 25;                 //  1% -> 25x Jackpot Bomb!
    }

    private void UpdateDropping(float deltaTime)
    {
        bool allLanded = true;
        float speed = _turboMode ? 2800f : 1600f;

        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                var cell = _grid[c, r];
                if (cell.Y < cell.TargetY)
                {
                    cell.Y += speed * deltaTime;
                    if (cell.Y >= cell.TargetY)
                    {
                        cell.Y = cell.TargetY;
                        // Landing bounce shake
                        if (r == Rows - 1) _fx.AddTrauma(0.06f);
                    }
                    else
                    {
                        allLanded = false;
                    }
                }
            }
        }

        if (allLanded)
        {
            PlaySnd(_sndReelDrop, 0.85f);
            _state = SlotsState.Evaluating;
        }
    }

    private void UpdateEvaluating()
    {
        // 1. Count symbols across all 30 cells (excluding Scatter and Bomb)
        Dictionary<SlotSymbolType, int> counts = [];
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                var cell = _grid[c, r];
                if (cell.IsEmpty) continue;

                if (!counts.ContainsKey(cell.Symbol)) counts[cell.Symbol] = 0;
                counts[cell.Symbol]++;

                // Track bombs
                if (cell.Symbol == SlotSymbolType.Bomb && !_activeBombs.Contains(cell))
                {
                    _activeBombs.Add(cell);
                }
            }
        }

        // 2. Check cluster wins (8+ of any regular symbol)
        bool hasWin = false;
        decimal cascadeWin = 0m;

        foreach (var (sym, count) in counts)
        {
            if (sym == SlotSymbolType.Bomb) continue;

            if (sym == SlotSymbolType.Scatter)
            {
                // 4+ Scatters pay balanced casino bonus
                if (count >= 4)
                {
                    hasWin = true;
                    decimal mult = count >= 6 ? 40m : count == 5 ? 15m : 5m;
                    cascadeWin += CurrentBet * mult;
                    MarkWinningSymbol(sym);
                }
                continue;
            }

            if (count >= 8)
            {
                hasWin = true;
                decimal basePayout = GetSymbolPayout(sym, count) * CurrentBet;
                cascadeWin += basePayout;
                MarkWinningSymbol(sym);
            }
        }

        if (hasWin)
        {
            _roundWin += cascadeWin;
            _stateTimer = _turboMode ? 0.35f : 0.65f;
            _state = SlotsState.ExplodingWins;
            float pitch = Math.Min(1.8f, 1.0f + (_tumbleCombo - 1) * 0.08f);
            PlaySnd(_sndMatchPop, 0.85f, pitch);
        }
        else
        {
            // No more cluster wins
            if (_activeBombs.Count > 0 && _roundWin > 0)
            {
                _stateTimer = 0.5f;
                _state = SlotsState.DetonatingBombs;
            }
            else
            {
                FinishRound();
            }
        }
    }

    private void MarkWinningSymbol(SlotSymbolType sym)
    {
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                if (_grid[c, r].Symbol == sym && !_grid[c, r].IsEmpty)
                {
                    _grid[c, r].IsWinning = true;
                }
            }
        }
    }

    private decimal GetSymbolPayout(SlotSymbolType sym, int count)
    {
        // Balanced Casino Paytable (Authentic Sweet Bonanza RTP ~96%):
        // 8-9 matching symbols provide teaser / partial return (0.5x to 8x)
        // 10-11 steps up to solid payout (1.2x to 16x)
        // 12+ awards strong jackpot tier base payouts (2.5x to 60x)!
        (decimal p8, decimal p10, decimal p12) = sym switch
        {
            SlotSymbolType.Yellow => (0.50m, 1.20m, 2.50m),
            SlotSymbolType.Blue => (0.65m, 1.50m, 3.50m),
            SlotSymbolType.Orange => (0.90m, 2.00m, 5.00m),
            SlotSymbolType.Cyan => (1.25m, 2.75m, 7.00m),
            SlotSymbolType.Green => (1.75m, 3.75m, 10.0m),
            SlotSymbolType.Purple => (2.50m, 5.00m, 15.0m),
            SlotSymbolType.Heart => (3.50m, 7.00m, 22.0m),
            SlotSymbolType.Swirl => (5.00m, 10.0m, 35.0m),
            SlotSymbolType.Star => (8.00m, 16.0m, 60.0m),
            _ => (0.50m, 1.00m, 2.50m)
        };

        if (count >= 12) return p12;
        if (count >= 10) return p10;
        return p8;
    }

    private void UpdateExploding(float deltaTime)
    {
        _stateTimer -= deltaTime;

        // Animate exploding scale/pulse
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                var cell = _grid[c, r];
                if (cell.IsWinning)
                {
                    cell.Scale = Math.Max(0f, cell.Scale - deltaTime * 2.5f);
                }
            }
        }

        if (_stateTimer <= 0f)
        {
            // Shatter winning symbols into explosion particles!
            for (int c = 0; c < Cols; c++)
            {
                for (int r = 0; r < Rows; r++)
                {
                    var cell = _grid[c, r];
                    if (cell.IsWinning)
                    {
                        float cellX = GridStartX + c * (CellSize + CellGap) + CellSize / 2f;
                        float cellY = GridStartY + r * (CellSize + CellGap) + CellSize / 2f;
                        _fx.TriggerExplosion(new Vector2(cellX, cellY), GetSymbolColor(cell.Symbol), 28);

                        cell.IsEmpty = true;
                        cell.IsWinning = false;
                        cell.Scale = 1f;
                    }
                }
            }

            _tumbleCombo++;
            StartTumble();
        }
    }

    private void StartTumble()
    {
        float fallSpeed = _turboMode ? 2600f : 1400f;

        // For each column, collapse existing symbols down
        for (int c = 0; c < Cols; c++)
        {
            int writeRow = Rows - 1;
            for (int r = Rows - 1; r >= 0; r--)
            {
                if (!_grid[c, r].IsEmpty)
                {
                    if (writeRow != r)
                    {
                        _grid[c, writeRow] = _grid[c, r];
                        _grid[c, writeRow].TargetY = GridStartY + writeRow * (CellSize + CellGap);
                        _grid[c, writeRow].VelocityY = fallSpeed;
                        _grid[c, r] = new SlotCell { IsEmpty = true };
                    }
                    writeRow--;
                }
            }

            // Fill empty slots from top
            int spawnIndex = 1;
            for (int r = writeRow; r >= 0; r--)
            {
                float targetY = GridStartY + r * (CellSize + CellGap);
                float startY = GridStartY - (spawnIndex * (CellSize + CellGap));

                var sym = GetRandomSymbol(isTumble: true, combo: _tumbleCombo);
                int bombMult = sym == SlotSymbolType.Bomb ? GetRandomBombMultiplier() : 1;

                _grid[c, r] = new SlotCell
                {
                    Symbol = sym,
                    Y = startY,
                    TargetY = targetY,
                    VelocityY = fallSpeed,
                    IsEmpty = false,
                    IsWinning = false,
                    Scale = 1f,
                    BombMultiplier = bombMult
                };
                spawnIndex++;
            }
        }

        _state = SlotsState.Tumbling;
        float tumblePitch = Math.Min(1.6f, 1.0f + (_tumbleCombo - 1) * 0.06f);
        PlaySnd(_sndTumble, 0.75f, tumblePitch);
    }

    private void UpdateTumbling(float deltaTime)
    {
        bool allSettled = true;
        float speed = _turboMode ? 2600f : 1400f;

        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                var cell = _grid[c, r];
                if (!cell.IsEmpty && cell.Y < cell.TargetY)
                {
                    cell.Y += speed * deltaTime;
                    if (cell.Y >= cell.TargetY)
                    {
                        cell.Y = cell.TargetY;
                    }
                    else
                    {
                        allSettled = false;
                    }
                }
            }
        }

        if (allSettled)
        {
            _fx.AddTrauma(0.08f);
            _state = SlotsState.Evaluating;
        }
    }

    private void UpdateDetonatingBombs(float deltaTime)
    {
        _stateTimer -= deltaTime;
        if (_stateTimer <= 0f)
        {
            PlaySnd(_sndBombExplode, 0.95f);

            // Detonate active bombs!
            int totalBombMult = 0;
            foreach (var bomb in _activeBombs)
            {
                float cellX = bomb.TargetY; // placeholder
                for (int c = 0; c < Cols; c++)
                {
                    for (int r = 0; r < Rows; r++)
                    {
                        if (_grid[c, r] == bomb)
                        {
                            Vector2 pos = new(
                                GridStartX + c * (CellSize + CellGap) + CellSize / 2f,
                                GridStartY + r * (CellSize + CellGap) + CellSize / 2f);
                            _fx.TriggerBombBlast(pos);
                        }
                    }
                }

                totalBombMult += bomb.BombMultiplier;
            }

            _accumulatedBombMultiplier = Math.Max(1, totalBombMult);
            _roundWin *= _accumulatedBombMultiplier;

            FinishRound();
        }
    }

    private void FinishRound()
    {
        if (_roundWin > 0m)
        {
            _currency.Add(_roundWin);

            // Win celebration check
            if (_roundWin >= CurrentBet * 10m)
            {
                PlaySnd(_sndBigWin, 0.95f);
                _state = SlotsState.WinCelebration;
                _celebrationTimer = 3.0f;

                if (_roundWin >= CurrentBet * 50m)
                {
                    _winTierName = "SENSATIONAL WIN!";
                    _winBanner = _texBannerSensational;
                }
                else if (_roundWin >= CurrentBet * 25m)
                {
                    _winTierName = "MEGA WIN!";
                    _winBanner = _texBannerMegaWin;
                }
                else
                {
                    _winTierName = "BIG WIN!";
                    _winBanner = _texBannerBigWin;
                }

                _fx.AddTrauma(0.9f);
                return;
            }
            else
            {
                PlaySnd(_sndWinChime, 0.85f);
            }
        }

        _state = SlotsState.Idle;
    }

    private void UpdateCelebration(float deltaTime)
    {
        _celebrationTimer -= deltaTime;

        // Fountain coins
        _fx.SpawnCoinFountain(5);

        if (_celebrationTimer <= 0f || Raylib.IsMouseButtonPressed(MouseButton.Left))
        {
            _state = SlotsState.Idle;
        }
    }

    public void Draw()
    {
        if (_texBg.Id != 0)
        {
            NPatchInfo bgPatch = new()
            {
                Source = new Rectangle(0, 0, _texBg.Width, _texBg.Height),
                Left = 12,
                Top = 12,
                Right = 12,
                Bottom = 12,
                Layout = NPatchLayout.NinePatch
            };
            Raylib.DrawTextureNPatch(_texBg, bgPatch, new Rectangle(0, 0, GameCanvas.Width, GameCanvas.Height), Vector2.Zero, 0f, Color.White);
        }
        else
        {
            Raylib.ClearBackground(new Color(236, 238, 242, 255));
        }

        // Screen Shake offset
        Vector2 shake = _fx.ShakeOffset;

        // 1. Casino Header
        if (BingoPlusHeader.Draw("CANDY BONANZA SLOTS", _currency, allowEscape: !_showOutOfCoinsModal))
        {
            IsFinished = true;
        }

        // 2. Left Column: Full-Height Slots Window Card
        Rectangle cabinetRect = new(SlotsWindowRect.X + shake.X, SlotsWindowRect.Y + shake.Y, SlotsWindowRect.Width, SlotsWindowRect.Height);
        Raylib.DrawRectangleRec(cabinetRect, Color.White);
        Raylib.DrawRectangleLinesEx(cabinetRect, 2f, new Color(210, 214, 220, 255));

        DrawSlotsStatusStrip(shake);

        // Subtle vertical reel separators
        for (int c = 1; c < Cols; c++)
        {
            float lineX = GridStartX + c * (CellSize + CellGap) - CellGap / 2f + shake.X;
            Raylib.DrawLine((int)lineX, (int)(GridStartY + shake.Y), (int)lineX, (int)(GridStartY + Rows * (CellSize + CellGap) - CellGap + shake.Y), new Color(228, 232, 238, 255));
        }

        // 3. Draw 6x5 Grid Symbols
        Color orangeAccent = new(220, 102, 38, 255);
        for (int c = 0; c < Cols; c++)
        {
            for (int r = 0; r < Rows; r++)
            {
                var cell = _grid[c, r];
                if (cell.IsEmpty) continue;

                // Cull if above visible window
                if (cell.Y + CellSize < GridStartY - 30) continue;

                float drawX = GridStartX + c * (CellSize + CellGap) + shake.X;
                float drawY = cell.Y + shake.Y;

                Rectangle cellBox = new(drawX, drawY, CellSize, CellSize);
                Color cellBg = cell.IsWinning ? new Color(255, 243, 235, 255) : new Color(245, 247, 250, 255);
                Color cellBorder = cell.IsWinning ? orangeAccent : new Color(220, 224, 232, 255);
                Raylib.DrawRectangleRec(cellBox, cellBg);
                Raylib.DrawRectangleLinesEx(cellBox, cell.IsWinning ? 3.5f : 1.5f, cellBorder);

                if (_symbolTextures.TryGetValue(cell.Symbol, out var tex) && tex.Id != 0)
                {
                    float sz = CellSize * 0.86f * cell.Scale;
                    float ox = (CellSize - sz) / 2f;
                    float oy = (CellSize - sz) / 2f;
                    Rectangle src = new(0, 0, tex.Width, tex.Height);
                    Rectangle dest = new(drawX + ox, drawY + oy, sz, sz);

                    Raylib.DrawTexturePro(tex, src, dest, Vector2.Zero, 0f, Color.White);

                    if (cell.Symbol == SlotSymbolType.Bomb)
                    {
                        string multStr = $"{cell.BombMultiplier}x";
                        UiFont.DrawCenteredInRect(multStr, cellBox, 24, orangeAccent, isBold: true);
                    }
                }
            }
        }

        // 4. Right Column: Big Spin Button + Turbo, Auto & Adjust Bet Size
        DrawRightColumnControls();

        // 5. Particles & Explosions
        _fx.Draw();

        // 6. Win Celebration Modal Banner
        if (_state == SlotsState.WinCelebration)
        {
            DrawCelebrationPopup();
        }

        // 7. Out of Coins Modal Popup
        if (_showOutOfCoinsModal)
        {
            OutOfCoinsModal.Draw(CurrentBet, _currency.Balance, "spin");
        }
    }

    private void DrawSlotsStatusStrip(Vector2 shake)
    {
        Color pillBg = new(245, 247, 250, 255);
        Color borderCol = new(215, 220, 228, 255);
        Color orangeAccent = new(220, 102, 38, 255);
        Color labelCol = new(100, 108, 120, 255);

        int collectedMult = 0;
        foreach (var bomb in _activeBombs)
        {
            collectedMult += bomb.BombMultiplier;
        }

        float y = SlotsWindowRect.Y + 22 + shake.Y;

        // 1. Multiplier Vault Box
        Rectangle vaultRect = new(SlotsWindowRect.X + 28 + shake.X, y, 360, 82);
        Raylib.DrawRectangleRec(vaultRect, collectedMult > 0 ? new Color(255, 243, 235, 255) : pillBg);
        Raylib.DrawRectangleLinesEx(vaultRect, 2f, collectedMult > 0 ? orangeAccent : borderCol);

        if (_symbolTextures.TryGetValue(SlotSymbolType.Bomb, out var bombTex) && bombTex.Id != 0)
        {
            Rectangle src = new(0, 0, bombTex.Width, bombTex.Height);
            Rectangle dest = new(vaultRect.X + 16, vaultRect.Y + 13, 56, 56);
            Raylib.DrawTexturePro(bombTex, src, dest, Vector2.Zero, 0f, collectedMult > 0 ? Color.White : new Color(160, 165, 175, 200));
        }

        UiFont.DrawText("MULTIPLIER VAULT", vaultRect.X + 86, vaultRect.Y + 14, 14, labelCol, isBold: true);
        string vaultVal = collectedMult > 0 ? $"{collectedMult}x BOOST" : "EMPTY (CASCADE 2+)";
        UiFont.DrawText(vaultVal, vaultRect.X + 86, vaultRect.Y + 38, 22, collectedMult > 0 ? orangeAccent : new Color(80, 88, 100, 255), isBold: true);

        // 2. Center Round Win Box
        Rectangle winRect = new(SlotsWindowRect.X + 410 + shake.X, y, 390, 82);
        Raylib.DrawRectangleRec(winRect, pillBg);
        Raylib.DrawRectangleLinesEx(winRect, 2f, _displayWin > 0 ? orangeAccent : borderCol);
        UiFont.DrawCenteredInRect("ROUND WIN", new Rectangle(winRect.X, winRect.Y + 10, winRect.Width, 22), 14, labelCol, isBold: true);
        Color winCol = _displayWin > 0 ? new Color(22, 163, 74, 255) : new Color(90, 98, 110, 255);
        UiFont.DrawCenteredInRect($"{_displayWin:N2} COINS", new Rectangle(winRect.X, winRect.Y + 34, winRect.Width, 38), 28, winCol, isBold: true);

        // 3. Cascade Streak Box
        Rectangle streakRect = new(SlotsWindowRect.X + 822 + shake.X, y, 360, 82);
        Raylib.DrawRectangleRec(streakRect, pillBg);
        Raylib.DrawRectangleLinesEx(streakRect, 2f, _tumbleCombo > 1 ? new Color(22, 163, 74, 255) : borderCol);
        UiFont.DrawCenteredInRect("CASCADE STREAK", new Rectangle(streakRect.X, streakRect.Y + 10, streakRect.Width, 22), 14, labelCol, isBold: true);
        string streakStr = _tumbleCombo > 1 ? $"CASCADE {_tumbleCombo}" : "BASE SPIN";
        Color streakCol = _tumbleCombo > 1 ? new Color(22, 163, 74, 255) : new Color(80, 88, 100, 255);
        UiFont.DrawCenteredInRect(streakStr, new Rectangle(streakRect.X, streakRect.Y + 34, streakRect.Width, 38), 24, streakCol, isBold: true);
    }

    private static Rectangle DrawOrangeButton(Rectangle rect, string label, float fontSize, bool active = false)
    {
        bool hovered = UiImageButton.IsHovered(rect);
        Rectangle drawRect = hovered ? new Rectangle(rect.X - 3f, rect.Y - 4f, rect.Width + 6f, rect.Height + 8f) : rect;
        Color tint = hovered ? new Color(210, 210, 210, 255) : Color.White;

        UiButton.DrawNinePatch(drawRect, tint, borderColor: active ? new Color(255, 220, 140, 255) : null, borderThickness: 3f);
        if (!string.IsNullOrEmpty(label))
        {
            UiFont.DrawCenteredInRect(label, drawRect, fontSize, Color.White, isBold: true);
        }
        return drawRect;
    }

    private void DrawToggleButton(Rectangle rect, string label, bool enabled)
    {
        Rectangle drawRect = DrawOrangeButton(rect, "", 0, active: enabled);
        UiFont.DrawText(label, drawRect.X + 20, drawRect.Y + 24, 20, Color.White, isBold: true);

        Rectangle badgeRect = new(drawRect.X + drawRect.Width - 78, drawRect.Y + 15, 62, 42);
        Color badgeBg = enabled ? new Color(22, 163, 74, 255) : new Color(65, 72, 85, 255);
        Raylib.DrawRectangleRec(badgeRect, badgeBg);
        Raylib.DrawRectangleLinesEx(badgeRect, 1.5f, Color.White);
        UiFont.DrawCenteredInRect(enabled ? "ON" : "OFF", badgeRect, 18, Color.White, isBold: true);
    }

    private void DrawRightColumnControls()
    {
        // 1. Top-Right: Big Spin Button (Centered square 350 x 350 px canvas size)
        bool canClickSpin = _autoSpin || _state == SlotsState.Idle;
        bool spinHovered = canClickSpin && UiImageButton.IsHovered(SpinBtnRect);
        Rectangle drawSpin = spinHovered
            ? new Rectangle(SpinBtnRect.X - 3f, SpinBtnRect.Y - 4f, SpinBtnRect.Width + 6f, SpinBtnRect.Height + 8f)
            : SpinBtnRect;

        Color spinTint = !canClickSpin
            ? new Color(175, 180, 188, 255)
            : (spinHovered ? new Color(210, 210, 210, 255) : Color.White);

        if (_texBtnSpin.Id != 0)
        {
            Rectangle src = new(0, 0, _texBtnSpin.Width, _texBtnSpin.Height);
            Raylib.DrawTexturePro(_texBtnSpin, src, drawSpin, Vector2.Zero, 0f, spinTint);
        }
        else
        {
            UiButton.DrawNinePatch(drawSpin, spinTint);
        }

        if (_autoSpin)
        {
            UiFont.DrawCenteredInRect("STOP AUTO", new Rectangle(drawSpin.X, drawSpin.Y + 115, drawSpin.Width, 64), 42, Color.White, isBold: true);
            UiFont.DrawCenteredInRect("AUTO ACTIVE", new Rectangle(drawSpin.X, drawSpin.Y + 190, drawSpin.Width, 34), 20, new Color(255, 255, 255, 225), isBold: true);
        }
        else if (_state == SlotsState.Idle)
        {
            UiFont.DrawCenteredInRect("SPIN", new Rectangle(drawSpin.X, drawSpin.Y + 95, drawSpin.Width, 76), 58, Color.White, isBold: true);
            UiFont.DrawCenteredInRect($"{CurrentBet:N2} COINS", new Rectangle(drawSpin.X, drawSpin.Y + 185, drawSpin.Width, 38), 26, Color.White, isBold: true);
            UiFont.DrawCenteredInRect("[SPACE] SPIN", new Rectangle(drawSpin.X, drawSpin.Y + 245, drawSpin.Width, 26), 16, new Color(255, 255, 255, 215), isBold: false);
        }
        else
        {
            UiFont.DrawCenteredInRect("SPINNING...", drawSpin, 36, Color.White, isBold: true);
        }

        // 2. Bottom-Right Card: Turbo, Auto & Adjust Bet Size
        Color labelColor = new(95, 103, 115, 255);
        Color orangeAccent = new(220, 102, 38, 255);
        Color pillBg = new(245, 247, 250, 255);

        Raylib.DrawRectangleRec(ControlCardRect, Color.White);
        Raylib.DrawRectangleLinesEx(ControlCardRect, 2f, new Color(210, 214, 220, 255));

        UiFont.DrawText("SPIN MODES", 1345, 506, 16.5f, labelColor, isBold: true);
        DrawToggleButton(TurboBtnRect, "TURBO", _turboMode);
        DrawToggleButton(AutoBtnRect, "AUTO", _autoSpin);

        UiFont.DrawText("ADJUST BET SIZE", 1345, 640, 16.5f, labelColor, isBold: true);

        DrawOrangeButton(BetMinusRect, "-", 34);

        Raylib.DrawRectangleRec(BetPillRect, pillBg);
        Raylib.DrawRectangleLinesEx(BetPillRect, 2f, orangeAccent);
        UiFont.DrawCenteredInRect($"{CurrentBet:N2}", BetPillRect, 28, orangeAccent, isBold: true);

        DrawOrangeButton(BetPlusRect, "+", 34);

        for (int i = 0; i < BetPresets.Length; i++)
        {
            DrawOrangeButton(GetBetPresetRect(i), $"{BetPresets[i]:0}", 18, active: i == _betIndex);
        }

        UiFont.DrawCenteredInRect("MIN BET: 1.00  |  MAX BET: 500.00", new Rectangle(ControlCardRect.X, 1002, ControlCardRect.Width, 26), 15, new Color(130, 138, 150, 255), isBold: false);
    }

    private void DrawCelebrationPopup()
    {
        // Dark backdrop overlay
        Raylib.DrawRectangle(0, 0, GameCanvas.Width, GameCanvas.Height, new Color(0, 0, 0, 180));

        // Draw Win Banner
        if (_winBanner.Id != 0)
        {
            float bannerW = 810;
            float bannerH = 225;
            Rectangle src = new(0, 0, _winBanner.Width, _winBanner.Height);
            Rectangle dest = new((GameCanvas.Width - bannerW) / 2f, 270, bannerW, bannerH);
            Raylib.DrawTexturePro(_winBanner, src, dest, Vector2.Zero, 0f, Color.White);
        }
        else
        {
            UiFont.DrawCenteredText(_winTierName, 270, 78, Color.Gold, isBold: true);
        }

        // Win Amount
        string winAmountStr = $"{_roundWin:N2} COINS!";
        UiFont.DrawCenteredText(winAmountStr, 525, 72, Color.Gold, isBold: true);
        UiFont.DrawCenteredText("CLICK ANYWHERE TO CONTINUE", 645, 24, Color.LightGray, isBold: false);
    }
}
