using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

public sealed class CrashMinigame : IMinigame, IDepositRequester
{
    private const decimal MinimumBet = 1m;
    private const decimal DefaultStartingBet = 10m;

    // Viewport coordinates (1920 x 1080) - 2-column wireframe layout
    private const float ArenaX = 75f;
    private const float ArenaY = 105f;
    private const float ArenaWidth = 1210f;
    private const float ArenaHeight = 615f;

    private readonly CurrencyManager _currency;
    private readonly Random _rand = new();

    // Textures
    private Texture2D _texBg;
    private Texture2D _texPlane;
    private Texture2D _texPropeller;
    private Texture2D _texSmoke;
    private Texture2D _texBtnAction;

    // Audio SFX
    private Sound _sndPropeller;
    private Sound _sndTakeoff;
    private Sound _sndCashout;
    private Sound _sndCrash;
    private Sound _sndError;
    private bool _isAudioLoaded;

    // Game States
    private enum FlightState
    {
        Idle,       // Waiting on runway for player to click BET / LAUNCH
        TakingOff,  // Quick launch rev-up (0.35s)
        InFlight,   // Climbing smoothly along exponential flight path
        Crashed     // Flew away / exploded
    }

    private FlightState _state = FlightState.Idle;
    private float _flightTime;
    private decimal _multiplier = 1.00m;
    private decimal _crashPoint = 1.00m;

    // Betting & Winnings
    private decimal _bet = DefaultStartingBet;
    private bool _hasActiveBet;
    private bool _hasCashedOut;
    private decimal _cashedOutMultiplier;
    private decimal _roundWinnings;
    private bool _isMaxBet = false;
    private bool _showOutOfCoinsModal = false;
    private string _lastRoundOutcomeText = "";
    private Color _lastRoundOutcomeColor = Color.Lime;

    // Auto-Cashout Settings
    private bool _autoCashoutEnabled = false;
    private decimal _autoCashoutTarget = 2.00m;

    // History Strip (Last 8 rounds) & Session Stats
    private readonly List<decimal> _history = [1.84m, 1.00m, 3.42m, 1.25m, 12.50m, 1.10m, 2.05m];
    private int _roundsPlayed;
    private decimal _bestWinMultiplier;
    private decimal _netProfit;

    // Visual FX & Animation
    private float _propellerAngle;
    private float _screenShake;
    private readonly List<CrashParticle> _particles = [];
    private readonly List<Vector2> _trailPoints = [];

    // Flight plane screen position
    private Vector2 _planePos = new(ArenaX + 120f, ArenaY + ArenaHeight - 90f);
    private float _planeRotation = 0f;

    public string Name => "Aviator Crash";
    public bool IsFinished { get; private set; }
    public bool WantsDeposit { get; private set; }

    public CrashMinigame(CurrencyManager currency)
    {
        _currency = currency ?? throw new ArgumentNullException(nameof(currency));
        LoadAssets();
    }

    private void LoadAssets()
    {
        _texBg = UiImageButton.LoadTexture("scenes/UI/assets/bg_resizable.png");
        _texPlane = UiImageButton.LoadTexture("scenes/Minigames/Crash/assets/plane.png");
        _texPropeller = UiImageButton.LoadTexture("scenes/Minigames/Crash/assets/propeller.png");
        _texSmoke = UiImageButton.LoadTexture("scenes/Minigames/Crash/assets/smoke_particle.png");
        _texBtnAction = UiImageButton.LoadTexture("scenes/Minigames/Crash/assets/btn_crash_action.png");

        LoadAudio();
    }

    private void LoadAudio()
    {
        if (_isAudioLoaded || !Raylib.IsAudioDeviceReady()) return;

        _sndPropeller = CasinoSfx.LoadSound("scenes/Minigames/Crash/assets/audio/sfx_propeller.wav");
        _sndTakeoff = CasinoSfx.LoadSound("scenes/Minigames/Crash/assets/audio/sfx_takeoff.wav");
        _sndCashout = CasinoSfx.LoadSound("scenes/Minigames/Crash/assets/audio/sfx_cashout.wav");
        _sndCrash = CasinoSfx.LoadSound("scenes/Minigames/Crash/assets/audio/sfx_crash.wav");
        _sndError = CasinoSfx.LoadSound("scenes/Minigames/Crash/assets/audio/sfx_error.wav");
        _isAudioLoaded = true;
    }

    private void UnloadAudio()
    {
        if (!_isAudioLoaded) return;

        CasinoSfx.UnloadSound(ref _sndPropeller);
        CasinoSfx.UnloadSound(ref _sndTakeoff);
        CasinoSfx.UnloadSound(ref _sndCashout);
        CasinoSfx.UnloadSound(ref _sndCrash);
        CasinoSfx.UnloadSound(ref _sndError);
        _isAudioLoaded = false;
    }

    public void Start()
    {
        LoadAudio();
        IsFinished = false;
        WantsDeposit = false;
        _showOutOfCoinsModal = false;
        _isMaxBet = false;
        _lastRoundOutcomeText = "";
        _state = FlightState.Idle;
        _multiplier = 1.00m;
        _flightTime = 0f;
        _hasActiveBet = false;
        _hasCashedOut = false;
        _bet = Math.Min(DefaultStartingBet, _currency.Balance);
        _particles.Clear();
        _trailPoints.Clear();
        ResetPlaneToRunway();
    }

    public void Stop()
    {
        IsFinished = true;
        StopEngineAudio();
        _particles.Clear();
        UnloadAudio();
    }

    private void ResetPlaneToRunway()
    {
        _planePos = new Vector2(ArenaX + 80f, ArenaY + ArenaHeight - 65f);
        _planeRotation = 0f;
        _trailPoints.Clear();
        _trailPoints.Add(_planePos);
    }

    private void PlaySnd(Sound sound, float volume = 1f, float pitch = 1f)
    {
        if (!_isAudioLoaded) return;
        CasinoSfx.PlaySound(sound, volume, pitch);
    }

    private void StopEngineAudio()
    {
        if (_isAudioLoaded)
        {
            CasinoSfx.StopSound(_sndPropeller);
        }
    }

    public void Update(float deltaTime)
    {
        if (IsFinished) return;

        // If Out of Coins modal is active, handle modal input and freeze background controls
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

        // Screen shake decay
        if (_screenShake > 0f)
        {
            _screenShake = Math.Max(0f, _screenShake - deltaTime * 2.5f);
        }

        // Update active particles
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            _particles[i].Update(deltaTime);
            if (_particles[i].IsDead)
            {
                _particles.RemoveAt(i);
            }
        }

        // Animated spinning propeller
        float propSpeed = _state == FlightState.InFlight ? 2800f : _state == FlightState.TakingOff ? 1600f : 500f;
        _propellerAngle = (_propellerAngle + propSpeed * deltaTime) % 360f;

        // State Machine
        switch (_state)
        {
            case FlightState.Idle:
                UpdateIdle();
                break;
            case FlightState.TakingOff:
                UpdateTakingOff(deltaTime);
                break;
            case FlightState.InFlight:
                UpdateInFlight(deltaTime);
                break;
            case FlightState.Crashed:
                UpdateCrashed();
                break;
        }

        // Process Dashboard UI clicks (Bet presets, Auto-cashout, etc.)
        UpdateDashboardControls();
    }

    private void UpdateIdle()
    {
        // Plane gently idles on runway
        float idleBob = MathF.Sin((float)Raylib.GetTime() * 3f) * 2f;
        _planePos = new Vector2(ArenaX + 80f, ArenaY + ArenaHeight - 65f + idleBob);
        _planeRotation = 0f;

        // Spacebar shortcut to launch
        if (Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            TriggerLaunch();
        }
    }

    private void TriggerLaunch()
    {
        if (_currency.Balance < _bet || _currency.Balance <= 0m)
        {
            _showOutOfCoinsModal = true;
            PlaySnd(_sndError, 0.9f);
            return;
        }

        if (!_currency.TrySpend(_bet))
        {
            _showOutOfCoinsModal = true;
            PlaySnd(_sndError, 0.9f);
            return;
        }

        _hasActiveBet = true;
        _hasCashedOut = false;
        _roundsPlayed++;
        _netProfit -= _bet;
        _roundWinnings = 0m;
        _cashedOutMultiplier = 1.00m;
        _multiplier = 1.00m;
        _flightTime = 0f;
        _trailPoints.Clear();
        _particles.Clear();

        // Calculate Crash Point with Aviator math (~94% RTP, 100.00x Maximum Cap):
        // 3.5% chance of instant blowup right off the runway (1.00x)
        int instantRoll = _rand.Next(1000);
        if (instantRoll < 35)
        {
            _crashPoint = 1.00m;
        }
        else
        {
            // Standard inverse crash distribution capped at 100.00x:
            double u = _rand.NextDouble();
            u = Math.Max(0.0001, u);
            double rawCrash = 0.94 / (1.0 - u * (1.0 - 0.94 / 100.0));
            _crashPoint = Math.Round((decimal)Math.Clamp(rawCrash, 1.01, 100.0), 2);
        }

        _state = FlightState.TakingOff;
        PlaySnd(_sndTakeoff, 0.85f);
    }

    private void UpdateTakingOff(float deltaTime)
    {
        _flightTime += deltaTime;
        if (_flightTime >= 0.35f)
        {
            _flightTime = 0f;
            _state = FlightState.InFlight;

            if (_isAudioLoaded)
            {
                Raylib.SetSoundVolume(_sndPropeller, 0.5f);
                Raylib.PlaySound(_sndPropeller);
            }

            // If crashed immediately at 1.00x ("Auto blowup at start")
            if (_crashPoint <= 1.00m)
            {
                TriggerCrash();
            }
        }
    }

    private void UpdateInFlight(float deltaTime)
    {
        _flightTime += deltaTime;

        // Fast Casino Aviator Multiplier Curve (~22.7s to 100.00x):
        // 1.5x at ~2.5s, 2.0x at ~3.5s, 10x at ~9s, 50x at ~17.5s, 100x at ~22.7s
        double t = _flightTime;
        double currentMult = 1.00 + 0.08 * t + 0.04 * t * t + 0.0065 * t * t * t;
        _multiplier = Math.Min(100.00m, Math.Round((decimal)currentMult, 2));

        // Propeller sound pitch shift with rising multiplier
        if (_isAudioLoaded)
        {
            float pitch = Math.Clamp(0.85f + (float)(_multiplier - 1.00m) * 0.035f, 0.85f, 2.5f);
            Raylib.SetSoundPitch(_sndPropeller, pitch);
            if (!Raylib.IsSoundPlaying(_sndPropeller))
            {
                Raylib.PlaySound(_sndPropeller);
            }
        }

        // Auto-Cashout Check
        if (_hasActiveBet && !_hasCashedOut && _autoCashoutEnabled && _multiplier >= _autoCashoutTarget)
        {
            PerformCashOut();
        }

        // Check Crash Hit
        if (_multiplier >= _crashPoint)
        {
            _multiplier = _crashPoint;
            TriggerCrash();
            return;
        }

        // Spacebar cash out shortcut
        if (_hasActiveBet && !_hasCashedOut && Raylib.IsKeyPressed(KeyboardKey.Space))
        {
            PerformCashOut();
        }

        // Calculate Plane Flight Coordinates across radar screen
        // Dynamic Logarithmic Climb: Maps trajectory smoothly from 1.00x at runway to 100.00x at ceiling
        // ln(1.00) = 0, ln(100.0) ~= 4.605
        float logProgress = Math.Clamp(MathF.Log(Math.Max(1.0001f, (float)_multiplier)) / 4.60517f, 0f, 1f);

        // Gentle easing for smooth takeoff and apex ceiling approach
        float easeX = MathF.Pow(logProgress, 0.85f);
        float easeY = MathF.Pow(logProgress, 0.95f);

        float targetX = ArenaX + 120f + easeX * (ArenaWidth - 330f);
        float targetY = (ArenaY + ArenaHeight - 97.5f) - easeY * (ArenaHeight - 165f);

        // Small turbulent vibration
        float turbulence = MathF.Sin(_flightTime * 14f) * 3.75f;
        _planePos = new Vector2(targetX, targetY + turbulence);

        // Tangent angle of climb
        _planeRotation = -16f - (1f - easeY) * 12f;

        // Record flight trail points
        if (_trailPoints.Count == 0 || Vector2.Distance(_trailPoints[^1], _planePos) > 18f)
        {
            _trailPoints.Add(_planePos);
        }

        // Emit exhaust smoke particles
        if (_rand.Next(10) < 6)
        {
            Vector2 exhaustPos = _planePos + new Vector2(-42f, 8f);
            _particles.Add(new CrashParticle(
                exhaustPos,
                new Vector2(-_rand.Next(40, 100), _rand.Next(-20, 20)),
                new Color(255, 60, 80, 210),
                lifetime: 0.65f,
                size: _rand.Next(16, 26)
            ));
        }
    }

    private void PerformCashOut()
    {
        if (!_hasActiveBet || _hasCashedOut) return;

        _hasCashedOut = true;
        _cashedOutMultiplier = _multiplier;
        _roundWinnings = decimal.Round(_bet * _cashedOutMultiplier, 2);
        _currency.Add(_roundWinnings);
        _netProfit += _roundWinnings;
        if (_cashedOutMultiplier > _bestWinMultiplier)
        {
            _bestWinMultiplier = _cashedOutMultiplier;
        }
        _lastRoundOutcomeText = $"LAST WIN: +{_roundWinnings:N2} ({_cashedOutMultiplier:0.00}x)";
        _lastRoundOutcomeColor = Color.Lime;

        if (_isMaxBet && _currency.Balance > 0m)
        {
            _bet = Math.Max(MinimumBet, _currency.Balance);
        }

        PlaySnd(_sndCashout, 0.95f);

        // Spawn gold victory sparkle fountain
        for (int i = 0; i < 24; i++)
        {
            float angle = (float)_rand.NextDouble() * MathF.PI * 2f;
            float speed = _rand.Next(80, 260);
            _particles.Add(new CrashParticle(
                _planePos,
                new Vector2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed),
                Color.Gold,
                lifetime: 0.9f,
                size: _rand.Next(12, 20)
            ));
        }
    }

    private void TriggerCrash()
    {
        _state = FlightState.Crashed;
        StopEngineAudio();
        PlaySnd(_sndCrash, 1.0f);
        _screenShake = 0.65f;

        if (!_hasCashedOut)
        {
            _lastRoundOutcomeText = $"LOST: -{_bet:N2} (Crashed at {_crashPoint:0.00}x)";
            _lastRoundOutcomeColor = new Color(255, 90, 100, 255);
        }

        if (_isMaxBet && _currency.Balance > 0m)
        {
            _bet = Math.Max(MinimumBet, _currency.Balance);
        }

        // Push to history ribbon (keep last 8)
        _history.Insert(0, _crashPoint);
        if (_history.Count > 8) _history.RemoveAt(_history.Count - 1);

        // Spawn crash explosion burst
        for (int i = 0; i < 40; i++)
        {
            float angle = (float)_rand.NextDouble() * MathF.PI * 2f;
            float speed = _rand.Next(60, 340);
            Color col = i % 2 == 0 ? new Color(255, 50, 60, 255) : new Color(255, 200, 30, 255);
            _particles.Add(new CrashParticle(
                _planePos,
                new Vector2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed),
                col,
                lifetime: 0.85f,
                size: _rand.Next(16, 36)
            ));
        }
    }

    private void UpdateCrashed()
    {
        // Plane rests in crashed state until player clicks BET or changes bet
    }

    // ==================== 2-COLUMN DASHBOARD LAYOUT CONSTANTS (1920 x 1080) ====================
    // Bottom-Left: History & Statistics + Auto Cash Out
    private static readonly Rectangle StatsAutoRect = new(75, 750, 1210, 300);

    // Top-Right: Big Bet / Cash Out Action Button (Exact 530 x 500 px canvas size)
    private static readonly Rectangle ActionBtnRect = new(1315, 105, 530, 500);

    // Bottom-Right: Adjust Bet Size Card
    private static readonly Rectangle BetDashRect = new(1315, 635, 530, 415);

    private static readonly Rectangle BetMinusRect = new(1345, 696, 72, 72);
    private static readonly Rectangle BetPillRect = new(1429, 696, 302, 72);
    private static readonly Rectangle BetPlusRect = new(1743, 696, 72, 72);

    private static readonly decimal[] ChipPresets = [10m, 50m, 100m, 500m];
    private static Rectangle GetChipRect(int index) => new(1345 + index * 121f, 792, 107, 68);
    private static readonly Rectangle HalfBetRect = new(1345, 880, 147, 68);
    private static readonly Rectangle DoubleBetRect = new(1506.5f, 880, 147, 68);
    private static readonly Rectangle MaxBetRect = new(1668, 880, 147, 68);

    // Bottom-Left Right Half: Auto Cashout Module
    private static readonly Rectangle AutoToggleBtnRect = new(710, 806, 235, 68);
    private static readonly Rectangle AutoMinusBtnRect = new(960, 806, 62, 68);
    private static readonly Rectangle AutoTargetPillRect = new(1032, 806, 150, 68);
    private static readonly Rectangle AutoPlusBtnRect = new(1192, 806, 62, 68);

    private static readonly decimal[] AutoPresets = [1.20m, 1.50m, 2.00m, 3.00m, 5.00m];
    private static Rectangle GetAutoPresetRect(int index) => new(710 + index * 111.5f, 894, 98, 58);

    private void UpdateDashboardControls()
    {
        // 1. Big Action Button: Launch / Cash Out
        if (UiImageButton.WasClicked(ActionBtnRect))
        {
            if (_state == FlightState.Idle || _state == FlightState.Crashed)
            {
                TriggerLaunch();
            }
            else if (_state == FlightState.InFlight && _hasActiveBet && !_hasCashedOut)
            {
                PerformCashOut();
            }
        }

        // 2. Bet Adjustments (Only allowed when not flying)
        if (_state == FlightState.Idle || _state == FlightState.Crashed)
        {
            // Minus Bet
            if (UiImageButton.WasClicked(BetMinusRect))
            {
                _isMaxBet = false;
                _bet = Math.Max(MinimumBet, _bet <= 10m ? _bet - 1m : _bet - 5m);
            }

            // Plus Bet
            if (UiImageButton.WasClicked(BetPlusRect))
            {
                _isMaxBet = false;
                _bet = Math.Min(_currency.Balance, _bet < 10m ? _bet + 1m : _bet + 5m);
            }

            // Chip presets: 10, 50, 100, 500
            for (int i = 0; i < ChipPresets.Length; i++)
            {
                if (UiImageButton.WasClicked(GetChipRect(i)))
                {
                    _isMaxBet = false;
                    _bet = Math.Min(_currency.Balance, ChipPresets[i]);
                }
            }

            // 1/2, 2X, MAX chips
            if (UiImageButton.WasClicked(HalfBetRect))
            {
                _isMaxBet = false;
                _bet = Math.Max(MinimumBet, Math.Round(_bet / 2m, 0));
            }

            if (UiImageButton.WasClicked(DoubleBetRect))
            {
                _isMaxBet = false;
                _bet = Math.Min(_currency.Balance, _bet * 2m);
            }

            if (UiImageButton.WasClicked(MaxBetRect))
            {
                _isMaxBet = true;
                if (_currency.Balance <= 0m)
                {
                    _showOutOfCoinsModal = true;
                    PlaySnd(_sndError, 0.9f);
                }
                else
                {
                    _bet = Math.Max(MinimumBet, _currency.Balance);
                }
            }
        }

        // 3. Auto-Cashout Controls (Always clickable, even in flight!)
        if (UiImageButton.WasClicked(AutoToggleBtnRect))
        {
            _autoCashoutEnabled = !_autoCashoutEnabled;
        }

        if (UiImageButton.WasClicked(AutoMinusBtnRect))
        {
            decimal step = _autoCashoutTarget > 20.00m ? 5.00m : _autoCashoutTarget > 5.00m ? 1.00m : 0.25m;
            _autoCashoutTarget = Math.Max(1.10m, _autoCashoutTarget - step);
        }

        if (UiImageButton.WasClicked(AutoPlusBtnRect))
        {
            decimal step = _autoCashoutTarget >= 20.00m ? 5.00m : _autoCashoutTarget >= 5.00m ? 1.00m : 0.50m;
            _autoCashoutTarget = Math.Min(100.00m, _autoCashoutTarget + step);
        }

        for (int i = 0; i < AutoPresets.Length; i++)
        {
            if (UiImageButton.WasClicked(GetAutoPresetRect(i)))
            {
                _autoCashoutTarget = AutoPresets[i];
            }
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

        // Screen Shake calculation
        Vector2 shakeOffset = Vector2.Zero;
        if (_screenShake > 0f)
        {
            shakeOffset = new Vector2(
                ((float)_rand.NextDouble() * 2f - 1f) * _screenShake * 24f,
                ((float)_rand.NextDouble() * 2f - 1f) * _screenShake * 24f
            );
        }

        // 1. Casino Header
        if (BingoPlusHeader.Draw("AVIATOR CRASH", _currency, allowEscape: !_showOutOfCoinsModal))
        {
            IsFinished = true;
        }

        // 2. Top-Left Flight Radar Viewport
        DrawFlightRadar(shakeOffset);

        // 3. Bottom-Left (History & Stats + Auto Cashout) & Right Column (Action Button + Adjust Bet Size)
        DrawDashboard();

        // 5. Out of Coins Modal Popup
        if (_showOutOfCoinsModal)
        {
            OutOfCoinsModal.Draw(_bet, _currency.Balance, "place this bet");
        }
    }

    private void DrawHistoryAndStats(Color labelColor, Color orangeAccent, Color pillBg)
    {
        UiFont.DrawText("HISTORY & STATISTICS", 103, 772, 16.5f, labelColor, isBold: true);

        // 2 rows of 4 history multiplier pills
        const float pillW = 126f;
        const float pillH = 44f;
        const float gapX = 14f;
        const float gapY = 12f;

        for (int i = 0; i < _history.Count && i < 8; i++)
        {
            int col = i % 4;
            int row = i / 4;
            Rectangle pillRect = new(103 + col * (pillW + gapX), 806 + row * (pillH + gapY), pillW, pillH);

            decimal mult = _history[i];
            Color bg;
            Color border;
            Color textCol;

            if (mult < 2.00m)
            {
                bg = new Color(239, 246, 255, 255);
                border = new Color(147, 197, 253, 255);
                textCol = new Color(29, 78, 216, 255);
            }
            else if (mult < 10.00m)
            {
                bg = new Color(245, 243, 255, 255);
                border = new Color(196, 181, 253, 255);
                textCol = new Color(109, 40, 217, 255);
            }
            else
            {
                bg = new Color(255, 243, 235, 255);
                border = orangeAccent;
                textCol = new Color(194, 78, 20, 255);
            }

            Raylib.DrawRectangleRec(pillRect, bg);
            Raylib.DrawRectangleLinesEx(pillRect, 1.5f, border);
            UiFont.DrawCenteredInRect($"{mult:0.00}x", pillRect, 18, textCol, isBold: true);
        }

        // Session Statistics Strip (3 cards)
        const float statW = 176f;
        const float statH = 92f;
        const float statGap = 14f;
        float statY = 930f;

        DrawStatBox(new Rectangle(103, statY, statW, statH), "ROUNDS", _roundsPlayed.ToString(), new Color(28, 33, 42, 255), pillBg);
        DrawStatBox(new Rectangle(103 + statW + statGap, statY, statW, statH), "BEST WIN", _bestWinMultiplier > 0m ? $"{_bestWinMultiplier:0.00}x" : "--", orangeAccent, pillBg);

        string profitText = _netProfit >= 0m ? $"+{_netProfit:N2}" : $"{_netProfit:N2}";
        Color profitColor = _netProfit > 0m ? new Color(22, 163, 74, 255) : (_netProfit < 0m ? new Color(200, 50, 40, 255) : new Color(95, 103, 115, 255));
        DrawStatBox(new Rectangle(103 + (statW + statGap) * 2, statY, statW, statH), "NET PROFIT", profitText, profitColor, pillBg);
    }

    private static void DrawStatBox(Rectangle rect, string title, string value, Color valueColor, Color bg)
    {
        Raylib.DrawRectangleRec(rect, bg);
        Raylib.DrawRectangleLinesEx(rect, 1.5f, new Color(210, 214, 220, 255));
        UiFont.DrawCenteredInRect(title, new Rectangle(rect.X, rect.Y + 12, rect.Width, 24), 14, new Color(110, 118, 130, 255), isBold: true);
        UiFont.DrawCenteredInRect(value, new Rectangle(rect.X, rect.Y + 42, rect.Width, 36), 24, valueColor, isBold: true);
    }

    private void DrawFlightRadar(Vector2 shake)
    {
        Rectangle radarRect = new(ArenaX + shake.X, ArenaY + shake.Y, ArenaWidth, ArenaHeight);

        // Clean white flight radar card matching MainMenu theme
        Raylib.DrawRectangleRec(radarRect, Color.White);
        Raylib.DrawRectangleLinesEx(radarRect, 2f, new Color(210, 214, 220, 255));

        // Subtle light-gray coordinate grid lines
        Color gridColor = new(228, 232, 238, 255);
        for (float x = ArenaX + 150; x < ArenaX + ArenaWidth; x += 180)
        {
            Raylib.DrawLine((int)(x + shake.X), (int)(ArenaY + shake.Y), (int)(x + shake.X), (int)(ArenaY + ArenaHeight + shake.Y), gridColor);
        }
        for (float y = ArenaY + 90; y < ArenaY + ArenaHeight; y += 90)
        {
            Raylib.DrawLine((int)(ArenaX + shake.X), (int)(y + shake.Y), (int)(ArenaX + ArenaWidth + shake.X), (int)(y + shake.Y), gridColor);
        }

        // Round Outcome Summary Badge (Top-left of radar)
        if (!string.IsNullOrEmpty(_lastRoundOutcomeText))
        {
            Rectangle outcomeRect = new(ArenaX + 24 + shake.X, ArenaY + 21 + shake.Y, 420, 39);
            Raylib.DrawRectangleRec(outcomeRect, new Color(32, 37, 46, 235));
            Raylib.DrawRectangleLinesEx(outcomeRect, 1.5f, _lastRoundOutcomeColor);
            UiFont.DrawCenteredInRect(_lastRoundOutcomeText, outcomeRect, 16.5f, _lastRoundOutcomeColor, isBold: true);
        }

        // Draw curved burnt-orange flight trajectory
        if (_trailPoints.Count > 1)
        {
            for (int i = 0; i < _trailPoints.Count - 1; i++)
            {
                Vector2 p1 = _trailPoints[i] + shake;
                Vector2 p2 = _trailPoints[i + 1] + shake;
                float bottomY = ArenaY + ArenaHeight + shake.Y;

                Vector2[] quad = [
                    new Vector2(p1.X, bottomY),
                    p1,
                    p2,
                    new Vector2(p2.X, bottomY)
                ];
                Raylib.DrawTriangle(quad[0], quad[1], quad[2], new Color(220, 102, 38, 32));
                Raylib.DrawTriangle(quad[0], quad[2], quad[3], new Color(220, 102, 38, 32));

                Raylib.DrawLineEx(p1, p2, 6f, new Color(220, 102, 38, 255));
            }
        }

        // Draw active smoke & explosion particles
        foreach (var p in _particles)
        {
            p.Draw(_texSmoke);
        }

        // Draw Aviator Monoplane (if not exploded)
        if (_state != FlightState.Crashed)
        {
            DrawPlane(shake);
        }

        // Draw Big Multiplier Display in Center
        DrawMultiplierOverlay();
    }

    private void DrawPlane(Vector2 shake)
    {
        if (_texPlane.Id == 0) return;

        Vector2 drawPos = _planePos + shake;
        float planeW = 165f;
        float planeH = 105f;

        Rectangle src = new(0, 0, _texPlane.Width, _texPlane.Height);
        Rectangle dest = new(drawPos.X, drawPos.Y, planeW, planeH);
        Vector2 origin = new(planeW * 0.5f, planeH * 0.5f);

        Raylib.DrawTexturePro(_texPlane, src, dest, origin, _planeRotation, Color.White);

        // Draw spinning propeller on the nose
        if (_texPropeller.Id != 0)
        {
            float propW = 21f;
            float propH = 69f;
            float rad = _planeRotation * MathF.PI / 180f;
            Vector2 noseOffset = new(MathF.Cos(rad) * 66f, MathF.Sin(rad) * 66f);
            Vector2 propPos = drawPos + noseOffset;

            Rectangle propSrc = new(0, 0, _texPropeller.Width, _texPropeller.Height);
            Rectangle propDest = new(propPos.X, propPos.Y, propW, propH);
            Vector2 propOrigin = new(propW * 0.5f, propH * 0.5f);

            Raylib.DrawTexturePro(_texPropeller, propSrc, propDest, propOrigin, _planeRotation + _propellerAngle, Color.White);
        }
    }

    private void DrawMultiplierOverlay()
    {
        Rectangle centerRect = new(ArenaX, ArenaY + 105, ArenaWidth, 180);

        if (_state == FlightState.Idle)
        {
            UiFont.DrawCenteredInRect("1.00x", centerRect, 102, new Color(110, 118, 130, 255), isBold: true);
            UiFont.DrawCenteredInRect("READY FOR TAKE OFF", new Rectangle(ArenaX, ArenaY + 240, ArenaWidth, 36), 24, new Color(140, 148, 160, 255), isBold: false);
        }
        else if (_state == FlightState.TakingOff)
        {
            UiFont.DrawCenteredInRect("1.00x", centerRect, 102, new Color(220, 102, 38, 255), isBold: true);
            UiFont.DrawCenteredInRect("STARTING ENGINES...", new Rectangle(ArenaX, ArenaY + 240, ArenaWidth, 36), 24, new Color(220, 102, 38, 255), isBold: true);
        }
        else if (_state == FlightState.InFlight)
        {
            string multText = $"{_multiplier:0.00}x";
            UiFont.DrawCenteredInRect(multText, centerRect, 114, new Color(28, 33, 42, 255), isBold: true);

            if (_hasCashedOut)
            {
                string wonText = $"CASHED OUT AT {_cashedOutMultiplier:0.00}x (+{_roundWinnings:N2} COINS)";
                UiFont.DrawCenteredInRect(wonText, new Rectangle(ArenaX, ArenaY + 248, ArenaWidth, 42), 27, new Color(22, 163, 74, 255), isBold: true);
            }
        }
        else if (_state == FlightState.Crashed)
        {
            UiFont.DrawCenteredInRect("FLEW AWAY!", centerRect, 108, new Color(220, 62, 38, 255), isBold: true);
            string crashResult = $"CRASHED AT {_crashPoint:0.00}x";
            Color resColor = _hasCashedOut ? new Color(22, 163, 74, 255) : new Color(195, 50, 40, 255);
            UiFont.DrawCenteredInRect(crashResult, new Rectangle(ArenaX, ArenaY + 248, ArenaWidth, 42), 27, resColor, isBold: true);
        }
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

    private void DrawActionButton()
    {
        bool canLaunch = _state == FlightState.Idle || _state == FlightState.Crashed;
        bool canCashOut = _state == FlightState.InFlight && _hasActiveBet && !_hasCashedOut;
        bool interactive = canLaunch || canCashOut;

        bool hovered = interactive && UiImageButton.IsHovered(ActionBtnRect);
        Rectangle drawRect = hovered
            ? new Rectangle(ActionBtnRect.X - 3f, ActionBtnRect.Y - 4f, ActionBtnRect.Width + 6f, ActionBtnRect.Height + 8f)
            : ActionBtnRect;

        Color tint = !interactive
            ? new Color(175, 180, 188, 255)
            : (hovered ? new Color(210, 210, 210, 255) : Color.White);

        if (_texBtnAction.Id != 0)
        {
            Rectangle src = new(0, 0, _texBtnAction.Width, _texBtnAction.Height);
            Raylib.DrawTexturePro(_texBtnAction, src, drawRect, Vector2.Zero, 0f, tint);
        }
        else
        {
            UiButton.DrawNinePatch(drawRect, tint);
        }

        if (canLaunch)
        {
            UiFont.DrawCenteredInRect("BET", new Rectangle(drawRect.X, drawRect.Y + 150, drawRect.Width, 80), 64, Color.White, isBold: true);
            UiFont.DrawCenteredInRect($"{_bet:N2} COINS", new Rectangle(drawRect.X, drawRect.Y + 245, drawRect.Width, 48), 30, Color.White, isBold: true);
            UiFont.DrawCenteredInRect("[SPACE] LAUNCH", new Rectangle(drawRect.X, drawRect.Y + 335, drawRect.Width, 32), 18, new Color(255, 255, 255, 215), isBold: false);
        }
        else if (canCashOut)
        {
            decimal liveWin = decimal.Round(_bet * _multiplier, 2);
            UiFont.DrawCenteredInRect("CASH OUT", new Rectangle(drawRect.X, drawRect.Y + 150, drawRect.Width, 80), 54, Color.White, isBold: true);
            UiFont.DrawCenteredInRect($"{liveWin:N2} COINS", new Rectangle(drawRect.X, drawRect.Y + 245, drawRect.Width, 48), 32, Color.White, isBold: true);
            UiFont.DrawCenteredInRect("[SPACE] CASH OUT", new Rectangle(drawRect.X, drawRect.Y + 335, drawRect.Width, 32), 18, new Color(255, 255, 255, 215), isBold: false);
        }
        else
        {
            string statusStr = _hasCashedOut ? "CASHED OUT" : "IN FLIGHT";
            UiFont.DrawCenteredInRect(statusStr, drawRect, 42, Color.White, isBold: true);
        }
    }

    private void DrawDashboard()
    {
        Color labelColor = new(95, 103, 115, 255);
        Color orangeAccent = new(220, 102, 38, 255);
        Color pillBg = new(245, 247, 250, 255);

        // 1. Top-Right: Big Bet / Cash Out Button
        DrawActionButton();

        // 2. Bottom-Left Card: History & Statistics (Left Half) + Auto Cash Out (Right Half)
        Raylib.DrawRectangleRec(StatsAutoRect, Color.White);
        Raylib.DrawRectangleLinesEx(StatsAutoRect, 2f, new Color(210, 214, 220, 255));
        Raylib.DrawLine(680, (int)StatsAutoRect.Y + 20, 680, (int)(StatsAutoRect.Y + StatsAutoRect.Height) - 20, new Color(224, 228, 234, 255));

        DrawHistoryAndStats(labelColor, orangeAccent, pillBg);

        // Bottom-Left Right Half: Auto-Cashout Module
        UiFont.DrawText("AUTO CASHOUT", 710, 772, 16.5f, labelColor, isBold: true);

        Rectangle drawToggle = DrawOrangeButton(AutoToggleBtnRect, "", 0, active: _autoCashoutEnabled);
        UiFont.DrawText("AUTO CASH", drawToggle.X + 18, drawToggle.Y + 22, 18, Color.White, isBold: true);

        Rectangle badgeRect = new(drawToggle.X + drawToggle.Width - 76, drawToggle.Y + 13, 62, 42);
        Color badgeBg = _autoCashoutEnabled ? new Color(22, 163, 74, 255) : new Color(65, 72, 85, 255);
        Raylib.DrawRectangleRec(badgeRect, badgeBg);
        Raylib.DrawRectangleLinesEx(badgeRect, 1.5f, Color.White);
        UiFont.DrawCenteredInRect(_autoCashoutEnabled ? "ON" : "OFF", badgeRect, 18, Color.White, isBold: true);

        DrawOrangeButton(AutoMinusBtnRect, "-", 33);

        Raylib.DrawRectangleRec(AutoTargetPillRect, pillBg);
        Color pillBorder = _autoCashoutEnabled ? new Color(22, 163, 74, 255) : orangeAccent;
        Raylib.DrawRectangleLinesEx(AutoTargetPillRect, _autoCashoutEnabled ? 2.5f : 2f, pillBorder);
        UiFont.DrawCenteredInRect($"{_autoCashoutTarget:0.00}x", AutoTargetPillRect, 26, orangeAccent, isBold: true);

        DrawOrangeButton(AutoPlusBtnRect, "+", 33);

        for (int i = 0; i < AutoPresets.Length; i++)
        {
            DrawOrangeButton(GetAutoPresetRect(i), $"{AutoPresets[i]:0.00}x", 17, active: _autoCashoutTarget == AutoPresets[i]);
        }

        UiFont.DrawText("Auto-cashes out once multiplier hits target.", 710, 976, 15, new Color(130, 138, 150, 255), isBold: false);

        // 3. Bottom-Right Card: Adjust Bet Size
        Raylib.DrawRectangleRec(BetDashRect, Color.White);
        Raylib.DrawRectangleLinesEx(BetDashRect, 2f, new Color(210, 214, 220, 255));

        UiFont.DrawText("ADJUST BET SIZE", 1345, 660, 16.5f, labelColor, isBold: true);

        DrawOrangeButton(BetMinusRect, "-", 34);

        Raylib.DrawRectangleRec(BetPillRect, pillBg);
        Raylib.DrawRectangleLinesEx(BetPillRect, 2f, orangeAccent);
        UiFont.DrawCenteredInRect($"{_bet:N2}", BetPillRect, 28, orangeAccent, isBold: true);

        DrawOrangeButton(BetPlusRect, "+", 34);

        for (int i = 0; i < ChipPresets.Length; i++)
        {
            DrawOrangeButton(GetChipRect(i), $"{ChipPresets[i]:0}", 18);
        }

        DrawOrangeButton(HalfBetRect, "1/2", 18);
        DrawOrangeButton(DoubleBetRect, "2X", 18);
        DrawOrangeButton(MaxBetRect, "MAX", 18, active: _isMaxBet);

        UiFont.DrawCenteredInRect("MIN BET: 1.00  |  MAX MULT: 100.00x", new Rectangle(BetDashRect.X, 982, BetDashRect.Width, 26), 15, new Color(130, 138, 150, 255), isBold: false);
    }
}

// Particle system for exhaust smoke, spark fountains, and crash explosions
public sealed class CrashParticle
{
    public Vector2 Position;
    public Vector2 Velocity;
    public Color ParticleColor;
    public float Lifetime;
    public float MaxLifetime;
    public float Size;

    public bool IsDead => Lifetime <= 0f;

    public CrashParticle(Vector2 pos, Vector2 vel, Color color, float lifetime, float size)
    {
        Position = pos;
        Velocity = vel;
        ParticleColor = color;
        Lifetime = lifetime;
        MaxLifetime = lifetime;
        Size = size;
    }

    public void Update(float deltaTime)
    {
        Position += Velocity * deltaTime;
        Velocity *= 0.96f; // drag
        Lifetime -= deltaTime;
    }

    public void Draw(Texture2D smokeTex)
    {
        float alpha = Math.Clamp(Lifetime / MaxLifetime, 0f, 1f);
        Color c = new(ParticleColor.R, ParticleColor.G, ParticleColor.B, (byte)(ParticleColor.A * alpha));

        if (smokeTex.Id != 0)
        {
            float s = Size * (1.2f - alpha * 0.2f);
            Rectangle src = new(0, 0, smokeTex.Width, smokeTex.Height);
            Rectangle dest = new(Position.X - s * 0.5f, Position.Y - s * 0.5f, s, s);
            Raylib.DrawTexturePro(smokeTex, src, dest, Vector2.Zero, 0f, c);
        }
        else
        {
            Raylib.DrawCircleV(Position, Size * 0.5f, c);
        }
    }
}
