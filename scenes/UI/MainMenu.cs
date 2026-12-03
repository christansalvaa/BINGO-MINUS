using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

internal readonly record struct MainMenuResult(IMinigame? Game = null, bool OpenPaywall = false);

internal sealed record GameRegistryItem(
    string CardAssetPath,
    Func<CurrencyManager, IMinigame> CreateGame
);

internal sealed class MainMenuScene
{
    private enum SidebarTab
    {
        Games,
        Funds,
        About
    }

    // Fixed Left Sidebar (1920x1080)
    private const float SidebarWidth = 300f;
    private static readonly Rectangle LogoBoxRect = new(25, 30, 250, 92);
    private static readonly Rectangle BalanceRect = new(25, 148, 250, 100);
    private static readonly Rectangle NavGamesRect = new(50, 286, 200, 70);
    private static readonly Rectangle NavFundsRect = new(50, 372, 200, 70);
    private static readonly Rectangle NavAboutRect = new(50, 458, 200, 70);
    private static readonly Rectangle MuteBtnRect = new(50, 936, 200, 70);

    // Right Content Area (X = 300..1920, Width = 1620)
    private const float ContentX = 360f;
    private const float ContentWidth = 1500f;
    private const float BannerTopY = 54f;
    private const float BannerHeight = 360f;
    private const float GridStartY = 460f;
    private const int Columns = 4;
    private const float CardWidth = 345f;
    private const float CardHeight = 415f;
    private const float GapX = 40f;
    private const float GapY = 36f;
    private const float BottomPadding = 48f;

    private readonly CurrencyManager _currency;

    private Texture2D _logo;
    private Texture2D _heroBanner;
    private Texture2D _sidebarBg;
    private Texture2D _rightBg;
    private Texture2D _balanceBg;
    private Texture2D _crashoutLogo;
    private Texture2D _gcashQrTex;
    private readonly Texture2D[] _packIdle = new Texture2D[3];
    private readonly Texture2D[] _packHover = new Texture2D[3];
    private readonly Texture2D[] _packActive = new Texture2D[3];
    private readonly CasinoSfx _sfx = new();
    private int _pendingPackIndex = -1;

    private sealed record CoinPack(decimal Amount, string Label, string Subtitle, string MemePrice, Color Accent, string Key);

    private static readonly CoinPack[] CoinPacks =
    [
        new(100m, "+100", "STARTER PACK", "PHP 10.00", new Color(220, 102, 38, 255), "shop_100"),
        new(250m, "+250", "POPULAR PACK", "PHP 25.00", new Color(0, 149, 218, 255),  "shop_250"),
        new(500m, "+500", "HIGH ROLLER",  "PHP 50.00", new Color(217, 119, 6, 255),  "shop_500"),
    ];
    private Texture2D _btnGamesIdle, _btnGamesHover, _btnGamesActive;
    private Texture2D _btnFundsIdle, _btnFundsHover, _btnFundsActive;
    private Texture2D _btnAboutIdle, _btnAboutHover, _btnAboutActive;
    private Texture2D _btnSoundIdle, _btnSoundHover, _btnSoundActive;
    private readonly Dictionary<string, Texture2D> _cardTextures = new(StringComparer.OrdinalIgnoreCase);

    private SidebarTab _activeTab = SidebarTab.Games;
    private float _scrollY;
    private float _targetScrollY;
    private float _payConfirmedTimer;

    // Game Registry: add a new minigame in a single line here.
    private static readonly List<GameRegistryItem> Games =
    [
        new("scenes/UI/assets/card_crash.png",      c => new CrashMinigame(c)),
        new("scenes/UI/assets/card_slots.png",      c => new SlotsMinigame(c)),
        new("scenes/UI/assets/card_blackjack.png",  c => new Blackjack(c)),
        new("scenes/UI/assets/card_crossyroad.png", c => new Crossyroad(c)),
        new("scenes/UI/assets/card_mines.png",      c => new MinesMinigame(c)),
        new("scenes/UI/assets/card_roulette.png",   c => new RouletteMinigame(c)),
        new("scenes/UI/assets/card_colorgame.png",  c => new ColorGameMinigame(c)),
        new("scenes/UI/assets/card_baccarat.png",   c => new BaccaratMinigame(c)),
        new("scenes/UI/assets/card_plinko.png",     c => new PlinkoMinigame(c)),
    ];

    public MainMenuScene(CurrencyManager currency)
    {
        _currency = currency;
        LoadAssets();
    }

    private void LoadAssets()
    {
        _logo = UiImageButton.LoadTexture("scenes/UI/assets/logo.png");
        _heroBanner = UiImageButton.LoadTexture("scenes/UI/assets/banner.png");
        _sidebarBg = UiImageButton.LoadTexture("scenes/UI/assets/sidebar.png");
        _rightBg = UiImageButton.LoadTexture("scenes/UI/assets/bg_resizable.png");
        _balanceBg = UiImageButton.LoadTexture("scenes/UI/assets/balance.png");
        _crashoutLogo = UiImageButton.LoadTexture("scenes/UI/assets/crashout_logo.png");
        _sfx.Load();

        _gcashQrTex = TryLoadOptionalTexture("scenes/UI/assets/funds/gcash_qr.png");
        for (int i = 0; i < CoinPacks.Length; i++)
        {
            string key = CoinPacks[i].Key;
            _packIdle[i] = TryLoadOptionalTexture($"scenes/UI/assets/funds/idle_{key}.png");
            _packHover[i] = TryLoadOptionalTexture($"scenes/UI/assets/funds/hover_{key}.png");
            _packActive[i] = TryLoadOptionalTexture($"scenes/UI/assets/funds/active_{key}.png");
        }

        _btnGamesIdle = UiImageButton.LoadTexture("scenes/UI/assets/buttons/idle_games.png");
        _btnGamesHover = UiImageButton.LoadTexture("scenes/UI/assets/buttons/hover_games.png");
        _btnGamesActive = UiImageButton.LoadTexture("scenes/UI/assets/buttons/active_games.png");

        _btnFundsIdle = UiImageButton.LoadTexture("scenes/UI/assets/buttons/idle_funds.png");
        _btnFundsHover = UiImageButton.LoadTexture("scenes/UI/assets/buttons/hover_funds.png");
        _btnFundsActive = UiImageButton.LoadTexture("scenes/UI/assets/buttons/active_funds.png");

        _btnAboutIdle = UiImageButton.LoadTexture("scenes/UI/assets/buttons/idle_about.png");
        _btnAboutHover = UiImageButton.LoadTexture("scenes/UI/assets/buttons/hover_about.png");
        _btnAboutActive = UiImageButton.LoadTexture("scenes/UI/assets/buttons/active_about.png");

        _btnSoundIdle = UiImageButton.LoadTexture("scenes/UI/assets/buttons/idle_sound.png");
        _btnSoundHover = UiImageButton.LoadTexture("scenes/UI/assets/buttons/hover_sound.png");
        _btnSoundActive = UiImageButton.LoadTexture("scenes/UI/assets/buttons/active_sound.png");

        foreach (var game in Games)
        {
            if (!_cardTextures.ContainsKey(game.CardAssetPath))
            {
                _cardTextures[game.CardAssetPath] = UiImageButton.LoadTexture(game.CardAssetPath);
            }
        }
    }

    private static Texture2D TryLoadOptionalTexture(string relativePath)
    {
        string p1 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);
        string p2 = Path.Combine(Directory.GetCurrentDirectory(), relativePath);
        if (!File.Exists(p1) && !File.Exists(p2) && !File.Exists(relativePath))
        {
            return default;
        }
        return UiImageButton.LoadTexture(relativePath);
    }

    public void OpenFunds()
    {
        _activeTab = SidebarTab.Funds;
        _pendingPackIndex = -1;
        _payConfirmedTimer = 0f;
    }

    public MainMenuResult Update()
    {
        if (_pendingPackIndex >= 0)
        {
            UpdatePayNowModal();
            return default;
        }

        // Sidebar Navigation
        if (UiImageButton.WasClicked(NavGamesRect))
        {
            _activeTab = SidebarTab.Games;
            return default;
        }

        if (UiImageButton.WasClicked(NavFundsRect))
        {
            OpenFunds();
            return default;
        }

        if (UiImageButton.WasClicked(NavAboutRect))
        {
            _activeTab = SidebarTab.About;
            return default;
        }

        if (UiImageButton.WasClicked(MuteBtnRect))
        {
            CasinoSfx.ToggleMute();
            return default;
        }

        if (_activeTab == SidebarTab.Funds)
        {
            UpdateFundsContent();
            return default;
        }

        if (_activeTab != SidebarTab.Games)
        {
            return default;
        }

        // Scroll right content area
        float wheel = Raylib.GetMouseWheelMove();
        if (Math.Abs(wheel) > 0.01f)
        {
            _targetScrollY += wheel * 90f;
        }

        int rows = (Games.Count + Columns - 1) / Columns;
        float contentBottom = GridStartY + rows * CardHeight + Math.Max(0, rows - 1) * GapY + BottomPadding;
        float maxScroll = Math.Max(0f, contentBottom - GameCanvas.Height);
        _targetScrollY = Math.Clamp(_targetScrollY, -maxScroll, 0f);
        _scrollY += (_targetScrollY - _scrollY) * 0.2f;

        Vector2 mouse = GameCanvas.GetMousePosition();
        if (mouse.X >= SidebarWidth)
        {
            for (int i = 0; i < Games.Count; i++)
            {
                Rectangle cardRect = GetCardRect(i);
                if (UiImageButton.WasClicked(cardRect))
                {
                    return new MainMenuResult(Game: Games[i].CreateGame(_currency));
                }
            }
        }

        return default;
    }

    public void Draw()
    {
        Raylib.ClearBackground(new Color(14, 19, 34, 255));

        // Right-side resizable background
        Rectangle rightArea = new(SidebarWidth, 0, GameCanvas.Width - SidebarWidth, GameCanvas.Height);
        if (_rightBg.Id != 0)
        {
            var patch = new NPatchInfo
            {
                Source = new Rectangle(0, 0, _rightBg.Width, _rightBg.Height),
                Left = 12,
                Top = 12,
                Right = 12,
                Bottom = 12,
                Layout = NPatchLayout.NinePatch
            };
            Raylib.DrawTextureNPatch(_rightBg, patch, rightArea, Vector2.Zero, 0f, Color.White);
        }
        else
        {
            for (int x = (int)SidebarWidth; x < GameCanvas.Width; x += 90)
            {
                Raylib.DrawLine(x, 0, x, GameCanvas.Height, new Color(255, 255, 255, 4));
            }
        }

        if (_activeTab == SidebarTab.Games)
        {
            DrawGamesContent();
        }
        else if (_activeTab == SidebarTab.Funds)
        {
            DrawFundsContent();
        }
        else
        {
            DrawAboutContent();
        }

        DrawSidebar();

        if (_pendingPackIndex >= 0)
        {
            DrawPayNowModal();
        }
    }

    private static Rectangle GetCoinPackRect(int index)
    {
        const float gap = 56f;
        float startX = ContentX + (ContentWidth - (CoinPacks.Length * CardWidth + (CoinPacks.Length - 1) * gap)) * 0.5f;
        return new Rectangle(startX + index * (CardWidth + gap), 330f, CardWidth, CardHeight);
    }

    private void UpdateFundsContent()
    {
        for (int i = 0; i < CoinPacks.Length; i++)
        {
            if (UiImageButton.WasClicked(GetCoinPackRect(i)))
            {
                _pendingPackIndex = i;
                _payConfirmedTimer = 0f;
                _sfx.Play(Sfx.Click, 0.8f);
                return;
            }
        }
    }

    private void DrawFundsContent()
    {
        Rectangle panel = new(ContentX, 54, ContentWidth, GameCanvas.Height - 108);
        Raylib.DrawRectangleRec(panel, Color.White);
        Raylib.DrawRectangleLinesEx(panel, 2, new Color(210, 214, 220, 255));

        UiFont.DrawCenteredInRect("CASHIER & COIN SHOP", new Rectangle(panel.X, panel.Y + 64, panel.Width, 50), 42, new Color(30, 34, 42, 255), isBold: true);
        UiFont.DrawCenteredInRect("INSTANT COIN TOP UP", new Rectangle(panel.X, panel.Y + 128, panel.Width, 40), 32, new Color(220, 102, 38, 255), isBold: true);
        UiFont.DrawCenteredInRect("Pick a coin pack below to top up your coins.", new Rectangle(panel.X, panel.Y + 182, panel.Width, 34), 26, new Color(100, 108, 122, 255));

        // 3 Game-Card-Sized Coin Packs (+100, +250, +500)
        for (int i = 0; i < CoinPacks.Length; i++)
        {
            DrawPackCard(i, GetCoinPackRect(i));
        }
    }

    private void DrawPackCard(int index, Rectangle rect)
    {
        var pack = CoinPacks[index];
        bool hovered = _pendingPackIndex < 0 && UiImageButton.IsHovered(rect);
        bool isPressed = hovered && Raylib.IsMouseButtonDown(MouseButton.Left);
        bool isActive = _pendingPackIndex == index || isPressed;

        Texture2D idle = _packIdle[index];
        Texture2D hover = _packHover[index];
        Texture2D active = _packActive[index];

        Rectangle drawRect = hovered
            ? new Rectangle(rect.X - 4.5f, rect.Y - 6f, rect.Width + 9f, rect.Height + 12f)
            : rect;

        if (idle.Id != 0)
        {
            Texture2D tex = isActive && active.Id != 0
                ? active
                : hovered && hover.Id != 0
                    ? hover
                    : idle;
            Raylib.DrawTexturePro(tex, new Rectangle(0, 0, tex.Width, tex.Height), drawRect, Vector2.Zero, 0f, Color.White);
            return;
        }

        // Stylized fallback card matching 345x415 game card proportions
        Color bg = isActive
            ? new Color(255, 243, 232, 255)
            : hovered
                ? new Color(255, 250, 245, 255)
                : new Color(248, 250, 252, 255);
        Raylib.DrawRectangleRec(drawRect, bg);
        Raylib.DrawRectangle((int)drawRect.X, (int)drawRect.Y, (int)drawRect.Width, 12, pack.Accent);
        Raylib.DrawRectangleLinesEx(drawRect, hovered || isActive ? 3f : 2f, hovered || isActive ? pack.Accent : new Color(210, 214, 220, 255));

        // Coin emblem circle
        Vector2 emblemCenter = new(drawRect.X + drawRect.Width * 0.5f, drawRect.Y + 112f);
        Raylib.DrawCircleV(emblemCenter, 48f, pack.Accent);
        Raylib.DrawCircleLines((int)emblemCenter.X, (int)emblemCenter.Y, 48f, Color.Gold);
        UiFont.DrawCenteredInRect("$", new Rectangle(emblemCenter.X - 48f, emblemCenter.Y - 48f, 96f, 96f), 42, Color.White, isBold: true);

        UiFont.DrawCenteredInRect(pack.Label, new Rectangle(drawRect.X, drawRect.Y + 182f, drawRect.Width, 64f), 54, new Color(30, 34, 42, 255), isBold: true);
        UiFont.DrawCenteredInRect("COINS", new Rectangle(drawRect.X, drawRect.Y + 248f, drawRect.Width, 32f), 24, new Color(110, 118, 132, 255), isBold: true);
        UiFont.DrawCenteredInRect(pack.Subtitle, new Rectangle(drawRect.X, drawRect.Y + 286f, drawRect.Width, 32f), 22, pack.Accent, isBold: true);

        // Bottom CTA pill
        Rectangle ctaRect = new(drawRect.X + 42f, drawRect.Y + 338f, drawRect.Width - 84f, 52f);
        Raylib.DrawRectangleRec(ctaRect, hovered ? pack.Accent : new Color(30, 34, 42, 255));
        UiFont.DrawCenteredInRect("TOP UP", ctaRect, 24, Color.White, isBold: true);
    }

    private static readonly Rectangle PayModalRect = new(540, 110, 840, 860);
    private static readonly Rectangle PayModalCloseRect = new(1318, 130, 44, 44);
    private static readonly Rectangle PayModalOkayRect = new(710, 864, 500, 76);

    private void CompletePendingPack()
    {
        if (_pendingPackIndex < 0 || _pendingPackIndex >= CoinPacks.Length) return;

        var pack = CoinPacks[_pendingPackIndex];
        _currency.Add(pack.Amount);
        _sfx.Play(Sfx.Win, 0.85f);
        _payConfirmedTimer = 1.0f;
    }

    private void UpdatePayNowModal()
    {
        if (_payConfirmedTimer > 0f)
        {
            _payConfirmedTimer -= Raylib.GetFrameTime();
            if (_payConfirmedTimer <= 0f
                || Raylib.IsMouseButtonPressed(MouseButton.Left)
                || Raylib.IsKeyPressed(KeyboardKey.Escape))
            {
                _payConfirmedTimer = 0f;
                _pendingPackIndex = -1;
            }
            return;
        }

        if (UiImageButton.WasClicked(PayModalOkayRect))
        {
            CompletePendingPack();
            return;
        }

        if (UiImageButton.WasClicked(PayModalCloseRect) || Raylib.IsKeyPressed(KeyboardKey.Escape))
        {
            _pendingPackIndex = -1;
        }
    }

    private void DrawPayNowModal()
    {
        var pack = CoinPacks[_pendingPackIndex];
        bool isConfirmed = _payConfirmedTimer > 0f;

        Raylib.DrawRectangle(0, 0, GameCanvas.Width, GameCanvas.Height, new Color(0, 0, 0, 200));

        Color accentBlue = isConfirmed ? new Color(22, 163, 74, 255) : new Color(0, 125, 254, 255);
        Raylib.DrawRectangleRec(PayModalRect, Color.White);
        Raylib.DrawRectangleLinesEx(PayModalRect, 4f, accentBlue);

        // Header Strip
        Rectangle header = new(PayModalRect.X, PayModalRect.Y, PayModalRect.Width, 92);
        Raylib.DrawRectangleRec(header, accentBlue);
        UiFont.DrawCenteredInRect(isConfirmed ? "PAYMENT CONFIRMED!" : "PAY ME NOW", header, 38, Color.White, isBold: true);

        if (isConfirmed)
        {
            // Big Green Checkmark Badge
            Vector2 center = new(PayModalRect.X + PayModalRect.Width * 0.5f, PayModalRect.Y + 340f);
            Raylib.DrawCircleV(center, 96f, new Color(22, 163, 74, 255));
            Raylib.DrawCircleLines((int)center.X, (int)center.Y, 96f, new Color(187, 247, 208, 255));

            // Checkmark lines
            Vector2 p1 = new(center.X - 38f, center.Y + 4f);
            Vector2 p2 = new(center.X - 10f, center.Y + 34f);
            Vector2 p3 = new(center.X + 42f, center.Y - 28f);
            Raylib.DrawLineEx(p1, p2, 12f, Color.White);
            Raylib.DrawLineEx(p2, p3, 12f, Color.White);

            UiFont.DrawCenteredInRect(
                $"{pack.Label} COINS ADDED!",
                new Rectangle(PayModalRect.X, PayModalRect.Y + 490f, PayModalRect.Width, 54),
                40,
                new Color(22, 163, 74, 255),
                isBold: true);
            UiFont.DrawCenteredInRect(
                "THANK YOU FOR YOUR SERVICE",
                new Rectangle(PayModalRect.X, PayModalRect.Y + 560f, PayModalRect.Width, 36),
                24,
                new Color(100, 110, 125, 255),
                isBold: true);
            return;
        }

        // Close Button [X]
        bool closeHov = UiImageButton.IsHovered(PayModalCloseRect);
        Raylib.DrawRectangleRec(PayModalCloseRect, closeHov ? new Color(220, 38, 38, 255) : new Color(0, 95, 200, 255));
        UiFont.DrawCenteredInRect("X", PayModalCloseRect, 24, Color.White, isBold: true);

        // Pack Summary
        UiFont.DrawCenteredInRect(
            $"{pack.Label} COINS  |  {pack.MemePrice}",
            new Rectangle(PayModalRect.X, PayModalRect.Y + 114, PayModalRect.Width, 44),
            32,
            new Color(30, 34, 42, 255),
            isBold: true);

        // GCash QR Frame
        Rectangle qrFrame = new(PayModalRect.X + 200, PayModalRect.Y + 180, 440, 440);
        Raylib.DrawRectangleRec(qrFrame, new Color(245, 249, 255, 255));
        Raylib.DrawRectangleLinesEx(qrFrame, 2.5f, new Color(0, 125, 254, 180));

        if (_gcashQrTex.Id != 0)
        {
            float scale = Math.Min((qrFrame.Width - 24f) / _gcashQrTex.Width, (qrFrame.Height - 24f) / _gcashQrTex.Height);
            float w = _gcashQrTex.Width * scale;
            float h = _gcashQrTex.Height * scale;
            Rectangle qrDest = new(qrFrame.X + (qrFrame.Width - w) * 0.5f, qrFrame.Y + (qrFrame.Height - h) * 0.5f, w, h);
            Raylib.DrawTexturePro(_gcashQrTex, new Rectangle(0, 0, _gcashQrTex.Width, _gcashQrTex.Height), qrDest, Vector2.Zero, 0f, Color.White);
        }
        else
        {
            UiFont.DrawCenteredInRect("GCASH QR PLACEHOLDER", new Rectangle(qrFrame.X, qrFrame.Y + 165, qrFrame.Width, 44), 28, new Color(0, 125, 254, 255), isBold: true);
            UiFont.DrawCenteredInRect("Drop gcash_qr.png in #implem", new Rectangle(qrFrame.X, qrFrame.Y + 220, qrFrame.Width, 34), 22, new Color(100, 110, 125, 255));
        }

        // Forceful Prompt
        UiFont.DrawCenteredInRect(
            "SCAN THE QR RIGHT NOW",
            new Rectangle(PayModalRect.X, PayModalRect.Y + 650, PayModalRect.Width, 40),
            30,
            new Color(0, 125, 254, 255),
            isBold: true);

        // I PAID Confirmation Button
        bool okayHov = UiImageButton.IsHovered(PayModalOkayRect);
        Raylib.DrawRectangleRec(PayModalOkayRect, okayHov ? new Color(0, 105, 225, 255) : new Color(0, 125, 254, 255));
        Raylib.DrawRectangleLinesEx(PayModalOkayRect, 2.5f, okayHov ? Color.Gold : new Color(0, 95, 200, 255));
        UiFont.DrawCenteredInRect("I PAID", PayModalOkayRect, 32, Color.White, isBold: true);
    }

    private void DrawGamesContent()
    {
        // Single Hero Banner at full brightness
        Rectangle bannerRect = new(ContentX, BannerTopY + _scrollY, ContentWidth, BannerHeight);
        if (bannerRect.Y + bannerRect.Height > 0 && bannerRect.Y < GameCanvas.Height)
        {
            if (_heroBanner.Id != 0)
            {
                Raylib.DrawTexturePro(_heroBanner, new Rectangle(0, 0, _heroBanner.Width, _heroBanner.Height), bannerRect, Vector2.Zero, 0f, Color.White);
            }
            else
            {
                Raylib.DrawRectangleRec(bannerRect, new Color(40, 50, 70, 255));
                Raylib.DrawRectangleLinesEx(bannerRect, 2, Color.Gold);
            }
        }

        // 4-Column Game Grid
        for (int i = 0; i < Games.Count; i++)
        {
            Rectangle cardRect = GetCardRect(i);
            if (cardRect.Y + cardRect.Height > 0 && cardRect.Y < GameCanvas.Height)
            {
                _cardTextures.TryGetValue(Games[i].CardAssetPath, out var tex);
                UiImageButton.DrawCard(tex, cardRect);
            }
        }
    }

    private void DrawAboutContent()
    {
        Rectangle panel = new(ContentX, 54, ContentWidth, GameCanvas.Height - 108);
        Raylib.DrawRectangleRec(panel, Color.White);
        Raylib.DrawRectangleLinesEx(panel, 2, new Color(210, 214, 220, 255));

        // Centered BINGO MINUS Logo
        if (_logo.Id != 0)
        {
            float logoW = 340f;
            float logoH = 125f;
            Rectangle logoDest = new(panel.X + (panel.Width - logoW) * 0.5f, panel.Y + 64, logoW, logoH);
            Raylib.DrawTexturePro(_logo, new Rectangle(0, 0, _logo.Width, _logo.Height), logoDest, Vector2.Zero, 0f, Color.White);
        }
        else
        {
            UiFont.DrawCenteredInRect("BINGO MINUS", new Rectangle(panel.X, panel.Y + 80, panel.Width, 64), 52, new Color(220, 102, 38, 255), isBold: true);
        }

        // Larger Centered Tagline
        UiFont.DrawCenteredInRect(
            "A satirical arcade casino built with C#, .NET 10, and Raylib-cs.",
            new Rectangle(panel.X, panel.Y + 214, panel.Width, 38),
            26,
            new Color(100, 108, 122, 255));

        // Subtle Divider
        float divW = 720f;
        float divX = panel.X + (panel.Width - divW) * 0.5f;
        Raylib.DrawLine((int)divX, (int)panel.Y + 282, (int)(divX + divW), (int)panel.Y + 282, new Color(225, 229, 235, 255));

        // Centered Airy Group: [Crashout Studios Logo] + [Larger Credits]
        float groupX = panel.X + 220f;
        float contentTopY = panel.Y + 328f;

        if (_crashoutLogo.Id != 0)
        {
            float cW = 220f;
            float cH = 319f; // Exact 180:261 aspect ratio
            Rectangle cDest = new(groupX, contentTopY + 58f, cW, cH);
            Raylib.DrawTexturePro(_crashoutLogo, new Rectangle(0, 0, _crashoutLogo.Width, _crashoutLogo.Height), cDest, Vector2.Zero, 0f, Color.White);
        }

        float creditsX = _crashoutLogo.Id != 0 ? groupX + 310f : panel.X + panel.Width * 0.5f - 260f;
        UiFont.DrawText("CRASHOUT STUDIOS", creditsX, contentTopY, 32, new Color(220, 102, 38, 255), isBold: true);

        (string Name, string Role)[] credits =
        [
            ("christansalvaa",  "Project Manager"),
            ("Xclipsey",        "Project Developer"),
            ("Kennsama",        "Project Developer"),
            ("Bruce Verba",     "Project Developer"),
            ("Rubilry Gabiana", "Project Developer"),
            ("TheBiggestPig",   "Project Artist"),
            ("Proksy24",        "Project Artist / SFX Artist")
        ];

        float rowY = contentTopY + 64f;
        foreach (var (name, role) in credits)
        {
            UiFont.DrawText(name, creditsX, rowY, 28, new Color(35, 40, 52, 255), isBold: true);
            UiFont.DrawText(role, creditsX + 295f, rowY + 2f, 26, new Color(110, 118, 132, 255));
            rowY += 58f;
        }

        // Clean Bottom Disclaimer
        UiFont.DrawCenteredInRect(
            "NOT AFFILIATED WITH BINGOPLUS  |  SATIRICAL PARODY PROJECT",
            new Rectangle(panel.X, panel.Y + panel.Height - 72, panel.Width, 32),
            19,
            new Color(145, 152, 165, 255));
    }

    private void DrawSidebar()
    {
        // Sidebar panel background
        if (_sidebarBg.Id != 0)
        {
            Raylib.DrawTexturePro(_sidebarBg, new Rectangle(0, 0, _sidebarBg.Width, _sidebarBg.Height), new Rectangle(0, 0, SidebarWidth, GameCanvas.Height), Vector2.Zero, 0f, Color.White);
        }
        else
        {
            Raylib.DrawRectangle(0, 0, (int)SidebarWidth, GameCanvas.Height, Color.White);
        }
        Raylib.DrawLine((int)SidebarWidth - 1, 0, (int)SidebarWidth - 1, GameCanvas.Height, new Color(210, 214, 220, 255));

        // Logo box
        if (_logo.Id != 0)
        {
            float scale = Math.Min(LogoBoxRect.Width / _logo.Width, LogoBoxRect.Height / _logo.Height);
            float w = _logo.Width * scale;
            float h = _logo.Height * scale;
            Rectangle logoDest = new(
                LogoBoxRect.X + (LogoBoxRect.Width - w) / 2f,
                LogoBoxRect.Y + (LogoBoxRect.Height - h) / 2f,
                w,
                h);
            Raylib.DrawTexturePro(_logo, new Rectangle(0, 0, _logo.Width, _logo.Height), logoDest, Vector2.Zero, 0f, Color.White);
        }
        else
        {
            UiFont.DrawCenteredInRect("BINGO MINUS", LogoBoxRect, 30, new Color(220, 102, 38, 255), isBold: true);
        }

        // Coin Balance Pill
        if (_balanceBg.Id != 0)
        {
            Raylib.DrawTexturePro(_balanceBg, new Rectangle(0, 0, _balanceBg.Width, _balanceBg.Height), BalanceRect, Vector2.Zero, 0f, Color.White);
            UiFont.DrawText("COINS", BalanceRect.X + BalanceRect.Width * 0.36f, BalanceRect.Y + BalanceRect.Height * 0.24f, 15, new Color(100, 105, 115, 255), isBold: true);
            UiFont.DrawText($"{_currency.Balance:N2}", BalanceRect.X + BalanceRect.Width * 0.36f, BalanceRect.Y + BalanceRect.Height * 0.44f, 25, new Color(200, 82, 24, 255), isBold: true);
        }
        else
        {
            Raylib.DrawRectangleRec(BalanceRect, new Color(248, 248, 250, 255));
            Raylib.DrawRectangleLinesEx(BalanceRect, 1.5f, new Color(220, 102, 38, 200));

            Raylib.DrawCircle((int)BalanceRect.X + 34, (int)(BalanceRect.Y + BalanceRect.Height / 2f), 19f, new Color(220, 102, 38, 255));
            UiFont.DrawText("$", (int)BalanceRect.X + 27, (int)(BalanceRect.Y + BalanceRect.Height / 2f) - 12, 24, Color.White, isBold: true);

            UiFont.DrawText("COINS", BalanceRect.X + 66, BalanceRect.Y + 12, 14, new Color(100, 105, 115, 255), isBold: true);
            UiFont.DrawText($"{_currency.Balance:N2}", BalanceRect.X + 66, BalanceRect.Y + 32, 26, new Color(200, 82, 24, 255), isBold: true);
        }

        // Navigation Buttons
        UiImageButton.DrawStateButton(_btnGamesIdle, _btnGamesHover, _btnGamesActive, NavGamesRect, _activeTab == SidebarTab.Games);
        UiImageButton.DrawStateButton(_btnFundsIdle, _btnFundsHover, _btnFundsActive, NavFundsRect, _activeTab == SidebarTab.Funds);
        UiImageButton.DrawStateButton(_btnAboutIdle, _btnAboutHover, _btnAboutActive, NavAboutRect, _activeTab == SidebarTab.About);

        // Physical Audio Mute Button (Active = Muted)
        UiImageButton.DrawStateButton(_btnSoundIdle, _btnSoundHover, _btnSoundActive, MuteBtnRect, CasinoSfx.IsMuted);

        // Sidebar Footer
        UiFont.DrawCenteredInRect("NOT AFFILIATED WITH BINGOPLUS", new Rectangle(12, GameCanvas.Height - 54, SidebarWidth - 24, 24), 13, new Color(70, 80, 100, 255));
        UiFont.DrawCenteredInRect("BINGO MINUS LOBBY", new Rectangle(16, GameCanvas.Height - 32, SidebarWidth - 32, 22), 13, new Color(40, 50, 70, 255), isBold: true);
    }

    private Rectangle GetCardRect(int index)
    {
        float startY = GridStartY + _scrollY;
        int col = index % Columns;
        int row = index / Columns;
        return new Rectangle(ContentX + col * (CardWidth + GapX), startY + row * (CardHeight + GapY), CardWidth, CardHeight);
    }
}
