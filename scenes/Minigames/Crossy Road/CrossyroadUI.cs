using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

public class CrossyroadUI
{
    private const string AssetDir = "scenes/Minigames/Crossy Road/Assets/";
    private const string SharedChipDir = "scenes/Minigames/Blackjack/Assets/Chips/";

    //light theme palette
    private static readonly Color BgFallback = new(245, 246, 248, 255);
    private static readonly Color CardBg = Color.White;
    private static readonly Color BorderColor = new(210, 214, 220, 255);
    private static readonly Color SubtleBorder = new(230, 233, 238, 255);
    private static readonly Color BurntOrange = new(220, 102, 38, 255);
    private static readonly Color TextDark = new(30, 35, 45, 255);
    private static readonly Color TextMuted = new(115, 122, 135, 255);
    private static readonly Color WinGreen = new(22, 163, 74, 255);
    private static readonly Color LossRed = new(220, 38, 38, 255);
    private static readonly Color Dimmed = new(255, 255, 255, 95);

    private Texture2D _playerSheet;
    private Texture2D _explosionSheet;
    private Texture2D _car;
    private readonly Dictionary<int, Texture2D> _chips = new();

    public readonly int[] ChipValues = { 1, 5, 25, 50, 100, 500, 1000 };

    //2-column layout constants (1920x1080)
    public static readonly Rectangle RoadCardRect = new(40, 105, 1320, 940);
    public static readonly Rectangle SidePanelRect = new(1385, 105, 495, 940);

    //right column action buttons
    public static readonly Rectangle BtnStart = new(1415, 135, 435, 95);
    public static readonly Rectangle BtnClear = new(1415, 242, 435, 48);

    public static readonly Rectangle BtnStep = new(1415, 135, 435, 85);
    public static readonly Rectangle BtnCashOut = new(1415, 232, 435, 70);

    public static readonly Rectangle BtnPlayAgain = new(1415, 135, 435, 105);

    //difficulty buttons
    public static readonly Rectangle BtnEasy = new(1415, 365, 138, 52);
    public static readonly Rectangle BtnMedium = new(1563, 365, 139, 52);
    public static readonly Rectangle BtnHard = new(1712, 365, 138, 52);

    public static Rectangle GetChipBounds(int i, int total)
    {
        int col = i % 4;
        int row = i / 4;
        float startX = 1425f + (row == 1 ? 54f : 0f);
        float startY = 545f;
        return new Rectangle(startX + col * 108f, startY + row * 94f, 82f, 82f);
    }

    private static Texture2D Load(string file, bool smooth = false)
    {
        string primaryPath = AssetDir + file;
        string? path = File.Exists(primaryPath) ? primaryPath : null;

        if (path == null && file.StartsWith("Chips/"))
        {
            string chipFileName = Path.GetFileName(file);
            string sharedPath = SharedChipDir + chipFileName;
            if (File.Exists(sharedPath)) path = sharedPath;
        }

        if (path == null) return default;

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
        _playerSheet = Load("player_sheet.png", smooth: true);
        _explosionSheet = UiImageButton.LoadTexture("scenes/UI/assets/explosion_sheet.png");
        _car = Load("car.png", smooth: true);

        foreach (int v in ChipValues)
            _chips[v] = Load($"Chips/Chip_{v}.png");
    }

    public void UnloadAssets()
    {
        if (_playerSheet.Id != 0) Raylib.UnloadTexture(_playerSheet);
        if (_car.Id != 0) Raylib.UnloadTexture(_car);

        foreach (var t in _chips.Values)
            if (t.Id != 0) Raylib.UnloadTexture(t);

        _chips.Clear();
        _playerSheet = _car = default;
    }

    public void DrawBackground()
    {
        CasinoArt.DrawBgNinePatch(default);

        Raylib.DrawRectangleRec(RoadCardRect, CardBg);
        Raylib.DrawRectangleLinesEx(RoadCardRect, 2f, BorderColor);

        Raylib.DrawRectangleRec(SidePanelRect, CardBg);
        Raylib.DrawRectangleLinesEx(SidePanelRect, 2f, BorderColor);
    }

    public void DrawRoadGrid(int totalLanes, int currentLane, int crashedLane, CrossyDifficulty difficulty, float explosionTimer = -1f)
    {
        int roadX = (int)RoadCardRect.X + 30;
        int roadWidth = (int)RoadCardRect.Width - 60;
        int gridTopY = (int)RoadCardRect.Y + 26;
        int totalRows = totalLanes + 2; //finish (0) + 8 lanes + start (9)
        int laneHeight = ((int)RoadCardRect.Height - 52) / totalRows;

        //1. finish line (row 0)
        Rectangle goalRect = new(roadX, gridTopY, roadWidth, laneHeight - 4);
        Raylib.DrawRectangleRec(goalRect, new Color(236, 253, 245, 255));
        Raylib.DrawRectangleLinesEx(goalRect, 2f, WinGreen);
        UiFont.DrawText("FINISH LINE  |  SAFETY GOAL", roadX + 24, gridTopY + 26, 24, WinGreen, isBold: true);
        string maxMultStr = $"{Crossyroad.GetMultiplier(difficulty, totalLanes):0.00}x JACKPOT";
        float maxW = UiFont.MeasureText(maxMultStr, 24, isBold: true).X;
        UiFont.DrawText(maxMultStr, roadX + roadWidth - 24 - maxW, gridTopY + 26, 24, WinGreen, isBold: true);

        //2. road lanes (totallanes down to 1)
        for (int lane = totalLanes; lane >= 1; lane--)
        {
            int rowIndex = totalLanes - lane + 1;
            int laneY = gridTopY + rowIndex * laneHeight;
            Rectangle laneRect = new(roadX, laneY, roadWidth, laneHeight - 4);

            bool isCleared = lane < currentLane || (lane == currentLane && crashedLane != lane && currentLane > 0);
            bool isCrashed = lane == crashedLane;

            Color laneBg = isCrashed
                ? new Color(254, 242, 242, 255)
                : isCleared
                    ? new Color(240, 253, 244, 255)
                    : (lane % 2 == 0 ? new Color(246, 247, 250, 255) : new Color(239, 241, 245, 255));

            Color laneBorder = isCrashed ? LossRed : isCleared ? new Color(134, 239, 172, 255) : SubtleBorder;

            Raylib.DrawRectangleRec(laneRect, laneBg);
            Raylib.DrawRectangleLinesEx(laneRect, 1.5f, laneBorder);

            //dashed road divider
            for (int dashX = roadX + 200; dashX < roadX + roadWidth - 220; dashX += 64)
            {
                Raylib.DrawRectangle(dashX, laneY + (laneHeight - 4) / 2 - 2, 30, 3, new Color(205, 210, 220, 255));
            }

            UiFont.DrawText($"LANE {lane}", roadX + 24, laneY + 26, 22, TextMuted, isBold: true);

            //multiplier badge on right
            decimal laneMult = Crossyroad.GetMultiplier(difficulty, lane);
            Rectangle badgeRect = new(roadX + roadWidth - 185, laneY + 18, 160, laneHeight - 40);
            if (isCrashed)
            {
                Raylib.DrawRectangleRec(badgeRect, LossRed);
                UiFont.DrawCenteredInRect("CRASHED", badgeRect, 20, Color.White, isBold: true);
            }
            else if (lane == currentLane && currentLane > 0)
            {
                Raylib.DrawRectangleRec(badgeRect, BurntOrange);
                UiFont.DrawCenteredInRect($"{laneMult:0.00}x", badgeRect, 22, Color.White, isBold: true);
            }
            else if (lane < currentLane)
            {
                Raylib.DrawRectangleRec(badgeRect, WinGreen);
                UiFont.DrawCenteredInRect($"{laneMult:0.00}x OK", badgeRect, 20, Color.White, isBold: true);
            }
            else
            {
                Raylib.DrawRectangleRec(badgeRect, CardBg);
                Raylib.DrawRectangleLinesEx(badgeRect, 1.5f, BorderColor);
                UiFont.DrawCenteredInRect($"{laneMult:0.00}x", badgeRect, 21, TextDark, isBold: true);
            }

            //player or car marker in center of lane
            int markerCx = roadX + roadWidth / 2;
            int markerCy = laneY + (laneHeight - 4) / 2;
            if (lane == crashedLane)
            {
                DrawCarMarker(markerCx, markerCy, explosionTimer);
            }
            else if (lane == currentLane)
            {
                DrawPlayerMarker(markerCx, markerCy);
            }
        }

        //3. start curb (row totallanes + 1)
        int startY = gridTopY + (totalLanes + 1) * laneHeight;
        Rectangle startRect = new(roadX, startY, roadWidth, laneHeight - 4);
        Raylib.DrawRectangleRec(startRect, new Color(255, 247, 237, 255));
        Raylib.DrawRectangleLinesEx(startRect, 2f, BurntOrange);
        UiFont.DrawText("START CURB", roadX + 24, startY + 26, 22, BurntOrange, isBold: true);

        if (currentLane == 0 && crashedLane == -1)
        {
            DrawPlayerMarker(roadX + roadWidth / 2, startY + (laneHeight - 4) / 2);
        }
    }

    private void DrawPlayerMarker(int cx, int cy)
    {
        if (_playerSheet.Id != 0)
        {
            int frame = ((int)(Raylib.GetTime() * 4.0)) % 2;
            CasinoArt.DrawSpriteFrame(_playerSheet, 2, frame, new Vector2(cx, cy), 140f, 140f);
            return;
        }

        Raylib.DrawCircle(cx, cy, 24, BurntOrange);
        Raylib.DrawCircleLines(cx, cy, 24, Color.White);
        UiFont.DrawCenteredInRect("YOU", new Rectangle(cx - 24, cy - 24, 48, 48), 18, Color.White, isBold: true);
    }

    private void DrawCarMarker(int cx, int cy, float explosionTimer)
    {
        if (_explosionSheet.Id != 0 && explosionTimer >= 0f && explosionTimer < 0.56f)
        {
            int frame = Math.Clamp((int)(explosionTimer / 0.07f), 0, 7);
            CasinoArt.DrawSpriteFrame(_explosionSheet, 8, frame, new Vector2(cx, cy), 96f, 94f);
            return;
        }

        if (_car.Id != 0)
        {
            Rectangle dst = new(cx - 34, cy - 24, 68, 48);
            Raylib.DrawTexturePro(_car, new Rectangle(0, 0, _car.Width, _car.Height), dst, Vector2.Zero, 0f, Color.White);
            return;
        }

        Rectangle carRect = new(cx - 38, cy - 20, 76, 40);
        Raylib.DrawRectangleRec(carRect, LossRed);
        Raylib.DrawRectangleLinesEx(carRect, 2f, Color.White);
        UiFont.DrawCenteredInRect("HIT!", carRect, 18, Color.White, isBold: true);
    }

    public void DrawSidePanelBase(decimal currentBet, decimal balance, CrossyDifficulty difficulty, int rounds, int wins, decimal netProfit, bool canChangeDifficulty)
    {
        Raylib.DrawLineEx(new Vector2(1415, 315), new Vector2(1850, 315), 2f, SubtleBorder);

        UiFont.DrawText("DIFFICULTY (CRASH CHANCE)", 1415, 334, 17, TextMuted, isBold: true);
        DrawDifficultyButton(BtnEasy, "EASY 4%", difficulty == CrossyDifficulty.Easy, canChangeDifficulty);
        DrawDifficultyButton(BtnMedium, "MED 12%", difficulty == CrossyDifficulty.Medium, canChangeDifficulty);
        DrawDifficultyButton(BtnHard, "HARD 20%", difficulty == CrossyDifficulty.Hard, canChangeDifficulty);

        UiFont.DrawText("CURRENT BET", 1415, 440, 17, TextMuted, isBold: true);
        UiFont.DrawText($"{currentBet:N2}", 1415, 464, 34, BurntOrange, isBold: true);

        UiFont.DrawText("AVAILABLE BALANCE", 1640, 440, 17, TextMuted, isBold: true);
        UiFont.DrawText($"{balance:N2}", 1640, 468, 24, TextDark, isBold: true);

        UiFont.DrawText("TAP CHIPS TO BET", 1415, 516, 17, TextMuted, isBold: true);

        //session stats
        Raylib.DrawLineEx(new Vector2(1415, 760), new Vector2(1850, 760), 2f, SubtleBorder);
        UiFont.DrawText("SESSION STATS", 1415, 780, 18, TextMuted, isBold: true);
        DrawStatRow("RUNS PLAYED", rounds.ToString(), 816, TextDark);
        DrawStatRow("RUNS WON", wins.ToString(), 856, TextDark);
        string netStr = netProfit >= 0 ? $"+{netProfit:N2}" : $"{netProfit:N2}";
        Color netColor = netProfit > 0 ? WinGreen : netProfit < 0 ? LossRed : TextDark;
        DrawStatRow("NET PROFIT", netStr, 896, netColor);
    }

    private static void DrawStatRow(string label, string value, int y, Color valueColor)
    {
        UiFont.DrawText(label, 1415, y, 19, TextMuted);
        float vw = UiFont.MeasureText(value, 21, isBold: true).X;
        UiFont.DrawText(value, 1850 - vw, y - 1, 21, valueColor, isBold: true);
    }

    public void DrawBettingPhase(decimal currentBet, decimal balance)
    {
        if (currentBet > 0)
        {
            DrawPrimaryButton(BtnStart, "START CROSSING", 28);
            DrawSecondaryButton(BtnClear, "CLEAR BET", 20);
        }
        else
        {
            DrawDisabledButton(BtnStart, "PLACE BET TO START", 24);
            DrawDisabledButton(BtnClear, "CLEAR BET", 20);
        }

        DrawChipsGrid(currentBet, balance, interactive: true);
    }

    public void DrawPlayingPhase(decimal currentBet, decimal currentMult, decimal nextMult, int currentLane, int totalLanes)
    {
        DrawPrimaryButton(BtnStep, $"HOP TO LANE {currentLane + 1} ({nextMult:0.00}x)", 24);
        if (currentLane > 0)
        {
            decimal cashoutVal = Math.Round(currentBet * currentMult, 2);
            DrawSecondaryButton(BtnCashOut, $"CASH OUT {cashoutVal:N2} ({currentMult:0.00}x)", 22);
        }
        else
        {
            DrawDisabledButton(BtnCashOut, "HOP ONCE TO CASH OUT", 20);
        }

        DrawChipsGrid(0, 0, interactive: false);
    }

    public void DrawGameOverPhase(string message, bool isWin)
    {
        DrawPrimaryButton(BtnPlayAgain, "PLAY AGAIN", 28);
        DrawChipsGrid(0, 0, interactive: false);

        Rectangle toast = new(RoadCardRect.X + 160, RoadCardRect.Y + RoadCardRect.Height / 2f - 46, RoadCardRect.Width - 320, 92);
        Raylib.DrawRectangleRec(toast, isWin ? WinGreen : LossRed);
        Raylib.DrawRectangleLinesEx(toast, 3f, Color.White);
        UiFont.DrawCenteredInRect(message, toast, 26, Color.White, isBold: true);
    }

    private void DrawChipsGrid(decimal bet, decimal balance, bool interactive)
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

    private static void DrawDifficultyButton(Rectangle bounds, string label, bool selected, bool enabled)
    {
        if (selected)
        {
            Raylib.DrawRectangleRec(bounds, BurntOrange);
            UiFont.DrawCenteredInRect(label, bounds, 18, Color.White, isBold: true);
            return;
        }

        bool hovered = enabled && Raylib.CheckCollisionPointRec(GameCanvas.GetMousePosition(), bounds);
        Raylib.DrawRectangleRec(bounds, enabled ? CardBg : new Color(235, 237, 240, 255));
        Raylib.DrawRectangleLinesEx(bounds, 2f, hovered ? BurntOrange : BorderColor);
        UiFont.DrawCenteredInRect(label, bounds, 18, enabled ? (hovered ? BurntOrange : TextDark) : TextMuted, isBold: true);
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
