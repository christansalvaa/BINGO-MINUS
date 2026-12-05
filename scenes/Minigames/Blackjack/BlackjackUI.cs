using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

public class BlackjackUI
{
    private const string AssetDir = "scenes/Minigames/Blackjack/Assets/";
    private const int CardWidth = 107;
    private const int CardOverlap = 45;

    private static readonly string[] Suits = { "Spades", "Hearts", "Diamonds", "Clubs" };
    private static readonly string[] RankNames = { "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Jack", "Queen", "King", "Ace" };
    private static readonly string[] RankCodes = { "02", "03", "04", "05", "06", "07", "08", "09", "10", "J", "Q", "K", "A" };

    //light theme palette
    private static readonly Color BgFallback = new(245, 246, 248, 255);
    private static readonly Color CardBg = Color.White;
    private static readonly Color TableMatBg = new(248, 249, 251, 255);
    private static readonly Color BorderColor = new(210, 214, 220, 255);
    private static readonly Color SubtleBorder = new(230, 233, 238, 255);
    private static readonly Color BurntOrange = new(220, 102, 38, 255);
    private static readonly Color TextDark = new(30, 35, 45, 255);
    private static readonly Color TextMuted = new(115, 122, 135, 255);
    private static readonly Color WinGreen = new(22, 163, 74, 255);
    private static readonly Color LossRed = new(220, 38, 38, 255);
    private static readonly Color Dimmed = new(255, 255, 255, 95);

    private Texture2D _cardBack;
    private readonly Dictionary<int, Texture2D> _chips = new();
    private readonly Dictionary<string, Texture2D> _cards = new(StringComparer.OrdinalIgnoreCase);

    public readonly int[] ChipValues = { 1, 5, 25, 50, 100, 500, 1000, 5000 };

    //2-column layout constants (1920x1080)
    public static readonly Rectangle TableCardRect = new(40, 105, 1320, 940);
    public static readonly Rectangle SidePanelRect = new(1385, 105, 495, 940);

    //right column action buttons
    public static readonly Rectangle BtnDeal = new(1415, 135, 435, 95);
    public static readonly Rectangle BtnClear = new(1415, 245, 435, 56);

    public static readonly Rectangle BtnHit = new(1415, 135, 210, 86);
    public static readonly Rectangle BtnStand = new(1640, 135, 210, 86);
    public static readonly Rectangle BtnDouble = new(1415, 235, 210, 66);
    public static readonly Rectangle BtnSplit = new(1640, 235, 210, 66);

    public static readonly Rectangle BtnPlayAgain = new(1415, 135, 435, 110);

    public static Rectangle GetChipBounds(int i, int total)
    {
        int col = i % 4;
        int row = i / 4;
        float startX = 1425f;
        float startY = 470f;
        return new Rectangle(startX + col * 108f, startY + row * 108f, 88f, 88f);
    }

    private static Texture2D Load(string file, bool smooth = false)
    {
        string path = AssetDir + file;
        if (!File.Exists(path)) return default;

        var tex = Raylib.LoadTexture(path);
        if (tex.Id == 0) return default;

        if (smooth)
        {
            Raylib.GenTextureMipmaps(ref tex);
            Raylib.SetTextureFilter(tex, TextureFilter.Trilinear);
        }
        return tex;
    }

    public void LoadAssets()
    {
        _cardBack = Load("Cards/card_back.png");

        foreach (int v in ChipValues) _chips[v] = Load($"Chips/chip_{v}.png");

        foreach (string suit in Suits)
            for (int r = 0; r < RankNames.Length; r++)
                _cards[$"{RankNames[r]} of {suit}"] = Load($"Cards/card_{suit.ToLower()}_{RankCodes[r]}.png");
    }

    public void UnloadAssets()
    {
        if (_cardBack.Id != 0) Raylib.UnloadTexture(_cardBack);
        foreach (var t in _chips.Values) if (t.Id != 0) Raylib.UnloadTexture(t);
        foreach (var t in _cards.Values) if (t.Id != 0) Raylib.UnloadTexture(t);
        _cardBack = default;
        _chips.Clear();
        _cards.Clear();
    }

    public void DrawBackground()
    {
        CasinoArt.DrawBgNinePatch(default);

        //left table card
        Raylib.DrawRectangleRec(TableCardRect, CardBg);
        Raylib.DrawRectangleLinesEx(TableCardRect, 2f, BorderColor);

        Rectangle innerMat = new(TableCardRect.X + 24, TableCardRect.Y + 24, TableCardRect.Width - 48, TableCardRect.Height - 48);
        Raylib.DrawRectangleRec(innerMat, TableMatBg);
        Raylib.DrawRectangleLinesEx(innerMat, 2f, SubtleBorder);

        //right side panel card
        Raylib.DrawRectangleRec(SidePanelRect, CardBg);
        Raylib.DrawRectangleLinesEx(SidePanelRect, 2f, BorderColor);
    }

    public void DrawSidePanelInfo(decimal currentBet, decimal balance, int rounds, int wins, decimal netProfit)
    {
        //divider above bet/chips section
        Raylib.DrawLineEx(new Vector2(1415, 325), new Vector2(1850, 325), 2f, SubtleBorder);

        UiFont.DrawText("CURRENT BET", 1415, 345, 18, TextMuted, isBold: true);
        UiFont.DrawText($"{currentBet:N2}", 1415, 370, 38, BurntOrange, isBold: true);

        UiFont.DrawText("AVAILABLE BALANCE", 1640, 345, 18, TextMuted, isBold: true);
        UiFont.DrawText($"{balance:N2}", 1640, 376, 26, TextDark, isBold: true);

        UiFont.DrawText("TAP CHIPS TO BET", 1415, 435, 18, TextMuted, isBold: true);

        //divider above session stats
        Raylib.DrawLineEx(new Vector2(1415, 725), new Vector2(1850, 725), 2f, SubtleBorder);
        UiFont.DrawText("SESSION STATS", 1415, 748, 18, TextMuted, isBold: true);

        DrawStatRow("ROUNDS PLAYED", rounds.ToString(), 785, TextDark);
        DrawStatRow("HANDS WON", wins.ToString(), 830, TextDark);
        string netStr = netProfit >= 0 ? $"+{netProfit:N2}" : $"{netProfit:N2}";
        Color netColor = netProfit > 0 ? WinGreen : netProfit < 0 ? LossRed : TextDark;
        DrawStatRow("NET PROFIT", netStr, 875, netColor);

        UiFont.DrawText("BLACKJACK PAYS 3:2  |  DEALER STANDS ON 17", 1415, 995, 16, TextMuted);
    }

    private static void DrawStatRow(string label, string value, int y, Color valueColor)
    {
        UiFont.DrawText(label, 1415, y, 20, TextMuted);
        float vw = UiFont.MeasureText(value, 22, isBold: true).X;
        UiFont.DrawText(value, 1850 - vw, y - 1, 22, valueColor, isBold: true);
    }

    public void DrawBettingPhase(decimal bet, decimal balance)
    {
        int tableCx = (int)(TableCardRect.X + TableCardRect.Width / 2f);
        int tableCy = (int)(TableCardRect.Y + TableCardRect.Height / 2f);

        UiFont.DrawCenteredInRect("PLACE YOUR BET", new Rectangle(TableCardRect.X, tableCy - 80, TableCardRect.Width, 50), 42, TextDark, isBold: true);
        UiFont.DrawCenteredInRect("Select chips on the right panel, then click DEAL", new Rectangle(TableCardRect.X, tableCy - 22, TableCardRect.Width, 30), 22, TextMuted);

        Rectangle betPill = new(tableCx - 180, tableCy + 35, 360, 76);
        Raylib.DrawRectangleRec(betPill, CardBg);
        Raylib.DrawRectangleLinesEx(betPill, 2f, bet > 0 ? BurntOrange : BorderColor);
        UiFont.DrawCenteredInRect($"BET: {bet:N2}", betPill, 30, bet > 0 ? BurntOrange : TextMuted, isBold: true);

        //right-panel primary action
        if (bet > 0)
        {
            DrawPrimaryButton(BtnDeal, "DEAL CARDS", 30);
            DrawSecondaryButton(BtnClear, "CLEAR BET", 22);
        }
        else
        {
            DrawDisabledButton(BtnDeal, "PLACE BET TO DEAL", 24);
            DrawDisabledButton(BtnClear, "CLEAR BET", 22);
        }

        DrawChipsGrid(bet, balance, interactive: true);
    }

    public void DrawChipsGrid(decimal bet, decimal balance, bool interactive)
    {
        Vector2 mouse = GameCanvas.GetMousePosition();
        for (int i = 0; i < ChipValues.Length; i++)
        {
            var b = GetChipBounds(i, ChipValues.Length);
            bool affordable = interactive && (bet + ChipValues[i] <= balance);
            bool hovered = affordable && Raylib.CheckCollisionPointRec(mouse, b);

            Rectangle drawRect = hovered
                ? new Rectangle(b.X - 3f, b.Y - 4f, b.Width + 6f, b.Height + 6f)
                : b;

            if (_chips.TryGetValue(ChipValues[i], out var tex) && tex.Id != 0)
            {
                Raylib.DrawTexturePro(
                    tex,
                    new Rectangle(0, 0, tex.Width, tex.Height),
                    drawRect,
                    Vector2.Zero, 0f, affordable ? Color.White : Dimmed);
            }
        }
    }

    public void DrawHands(Hand dealer, List<Hand> hands, List<decimal> bets, bool hideDealerCard, int activeHandIndex)
    {
        int tableCx = (int)(TableCardRect.X + TableCardRect.Width / 2f);

        //dealer section
        UiFont.DrawCenteredInRect("DEALER", new Rectangle(tableCx - 120, 146, 240, 28), 20, TextMuted, isBold: true);
        int dealerScore = hideDealerCard && dealer.Cards.Count > 0 ? dealer.Cards[0].GetValue() : dealer.GetScore();
        DrawScoreBubble(tableCx, 202, dealerScore, isActive: false);
        DrawHandCards(dealer, tableCx, 245, hideDealerCard);

        //player hands section
        int spacing = hands.Count > 1 ? 300 : 0;
        int firstX = tableCx - (hands.Count - 1) * (spacing / 2);

        for (int i = 0; i < hands.Count; i++)
        {
            int x = firstX + i * spacing;
            bool isActive = (i == activeHandIndex);

            if (isActive && _cardBack.Id != 0)
            {
                int n = hands[i].Cards.Count;
                int w = CardWidth + Math.Max(0, n - 1) * CardOverlap + 26;
                int h = (int)(_cardBack.Height * 1.5f) + 24;
                Rectangle hlBounds = new(x - w / 2f, 640 - 12, w, h);
                Raylib.DrawRectangleRec(hlBounds, new Color(220, 102, 38, 22));
                Raylib.DrawRectangleLinesEx(hlBounds, 3f, BurntOrange);
            }

            UiFont.DrawCenteredInRect(hands.Count > 1 ? $"HAND {i + 1}" : "PLAYER", new Rectangle(x - 120, 546, 240, 28), 20, isActive ? BurntOrange : TextMuted, isBold: true);
            DrawScoreBubble(x, 598, hands[i].GetScore(), isActive);
            DrawHandCards(hands[i], x, 640, false);

            Rectangle betBadge = new(x - 95, 845, 190, 40);
            Raylib.DrawRectangleRec(betBadge, CardBg);
            Raylib.DrawRectangleLinesEx(betBadge, 2f, isActive ? BurntOrange : BorderColor);
            UiFont.DrawCenteredInRect($"BET: {bets[i]:N0}", betBadge, 20, TextDark, isBold: true);
        }
    }

    public void DrawPlayerControls(bool canSplit, bool firstMove, decimal currentBalance, decimal currentBet)
    {
        DrawPrimaryButton(BtnHit, "HIT", 28);
        DrawSecondaryButton(BtnStand, "STAND", 26);

        if (firstMove && currentBalance >= currentBet)
            DrawSecondaryButton(BtnDouble, "DOUBLE", 22);
        else
            DrawDisabledButton(BtnDouble, "DOUBLE", 22);

        if (firstMove && canSplit && currentBalance >= currentBet)
            DrawSecondaryButton(BtnSplit, "SPLIT", 22);
        else
            DrawDisabledButton(BtnSplit, "SPLIT", 22);

        DrawChipsGrid(0, 0, interactive: false);
    }

    public void DrawGameOver(string message)
    {
        int tableCx = (int)(TableCardRect.X + TableCardRect.Width / 2f);
        bool isWin = message.Contains("Won", StringComparison.OrdinalIgnoreCase)
                  || message.Contains("Blackjack", StringComparison.OrdinalIgnoreCase)
                  || message.Contains("Busts", StringComparison.OrdinalIgnoreCase);
        bool isPush = message.Contains("Push", StringComparison.OrdinalIgnoreCase);

        Color badgeColor = isWin ? WinGreen : isPush ? BurntOrange : LossRed;
        Rectangle banner = new(tableCx - 220, 445, 440, 74);
        Raylib.DrawRectangleRec(banner, badgeColor);
        UiFont.DrawCenteredInRect(message.ToUpperInvariant(), banner, 34, Color.White, isBold: true);

        DrawPrimaryButton(BtnPlayAgain, "PLAY AGAIN", 30);
        DrawChipsGrid(0, 0, interactive: false);
    }

    private void DrawHandCards(Hand hand, int centerX, int y, bool hideSecond)
    {
        int n = hand.Cards.Count;
        if (n == 0) return;

        int x = centerX - (CardWidth + (n - 1) * CardOverlap) / 2;

        for (int i = 0; i < n; i++)
        {
            var tex = (i == 1 && hideSecond) || !_cards.TryGetValue(hand.Cards[i].ToString(), out var t) ? _cardBack : t;
            DrawTex(tex, x + i * CardOverlap, y, Color.White);
        }
    }

    private static void DrawTex(Texture2D tex, int x, int y, Color tint)
    {
        if (tex.Id != 0) Raylib.DrawTextureEx(tex, new Vector2(x, y), 0f, 1.5f, tint);
    }

    private static void DrawScoreBubble(int cx, int y, int score, bool isActive)
    {
        Color bgColor = isActive ? BurntOrange : CardBg;
        Color borderColor = isActive ? BurntOrange : BorderColor;
        Color textColor = isActive ? Color.White : TextDark;

        Raylib.DrawCircle(cx, y, 26, bgColor);
        Raylib.DrawCircleLines(cx, y, 26, borderColor);

        string s = score.ToString();
        UiFont.DrawCenteredInRect(s, new Rectangle(cx - 26, y - 26, 52, 52), 26, textColor, isBold: true);
    }

    private static void DrawPrimaryButton(Rectangle bounds, string label, int fontSize)
    {
        bool hovered = Raylib.CheckCollisionPointRec(GameCanvas.GetMousePosition(), bounds);
        Rectangle rect = hovered
            ? new Rectangle(bounds.X - 3f, bounds.Y - 4f, bounds.Width + 6f, bounds.Height + 8f)
            : bounds;
        Color tint = hovered ? new Color(210, 210, 210, 255) : Color.White;
        UiButton.DrawNinePatch(rect, tint);
        UiFont.DrawCenteredInRect(label, rect, fontSize, Color.White, isBold: true);
    }

    private static void DrawSecondaryButton(Rectangle bounds, string label, int fontSize)
    {
        bool hovered = Raylib.CheckCollisionPointRec(GameCanvas.GetMousePosition(), bounds);
        Rectangle rect = hovered
            ? new Rectangle(bounds.X - 2f, bounds.Y - 2f, bounds.Width + 4f, bounds.Height + 4f)
            : bounds;
        Raylib.DrawRectangleRec(rect, hovered ? new Color(248, 249, 251, 255) : CardBg);
        Raylib.DrawRectangleLinesEx(rect, 2f, hovered ? BurntOrange : BorderColor);
        UiFont.DrawCenteredInRect(label, rect, fontSize, hovered ? BurntOrange : TextDark, isBold: true);
    }

    private static void DrawDisabledButton(Rectangle bounds, string label, int fontSize)
    {
        Raylib.DrawRectangleRec(bounds, new Color(235, 237, 240, 255));
        Raylib.DrawRectangleLinesEx(bounds, 2f, SubtleBorder);
        UiFont.DrawCenteredInRect(label, bounds, fontSize, TextMuted, isBold: true);
    }
}
