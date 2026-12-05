//all roulette drawing + button/chip layout.

//artwork: every visual below can be replaced by a png in scenes/minigames/roulette/assets/ (see assets.md for
//names and sizes). if a file is missing, the same visual is drawn with raylib shapes instead, so assets can be
//added one at a time. dynamic things (chip amounts, labels, highlights, the ball path) are always drawn by code.

using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

internal static class RouletteUI
{
    //layout
    public static readonly Vector2 WheelCenter = new(338f, 357f);

    private const float ChipCenterY = 758f;
    private const float ChipRadius = 45f;

    public static readonly Rectangle BtnUndo = new(593, 855, 180, 84);
    public static readonly Rectangle BtnClear = new(788, 855, 180, 84);
    public static readonly Rectangle BtnRebet = new(983, 855, 180, 84);
    public static readonly Rectangle BtnSpin = new(1200, 855, 659, 84);

    private static readonly Rectangle InfoPanel = new(90, 608, 480, 345);
    private static readonly Rectangle HistoryPanel = new(593, 597, 1266, 60);
    private static readonly Rectangle PayoutPanel = new(1245, 672, 614, 156);

    public static Vector2 ChipCenter(int index) => new(647f + index * 108f, ChipCenterY);

    public static Rectangle ChipBounds(int index)
    {
        Vector2 c = ChipCenter(index);
        return new Rectangle(c.X - ChipRadius, c.Y - ChipRadius, ChipRadius * 2, ChipRadius * 2);
    }

    //wheel ring radii (pixels, for a 450x450 wheel)
    private const float RimR = 225f;
    private const float PocketOuterR = 189f;
    private const float PocketInnerR = 138f;
    private const float NumberR = 163.5f;
    public const float BallPocketR = 177f;
    public const float BallTrackR = 201f;
    private const float BallDrawSize = 24f;

    private static readonly Color Felt = new(12, 92, 56, 255);
    private static readonly Color PanelBg = new(248, 249, 251, 255);
    private static readonly Color CardBg = Color.White;
    private static readonly Color BorderColor = new(210, 214, 220, 255);
    private static readonly Color BurntOrange = new(220, 102, 38, 255);
    private static readonly Color TextDark = new(30, 35, 45, 255);
    private static readonly Color TextMuted = new(115, 122, 135, 255);

    //optional artwork
    private const string ArtDir = "scenes/Minigames/Roulette/assets/";

    private static Texture2D _texBg, _texWheelRim, _texWheelDisc, _texBall, _texBoard, _texWinFrame;
    private static Texture2D _texPocketRed, _texPocketBlack, _texPocketGreen;

    public static void LoadArt()
    {
        _texBg = CasinoArt.Load("scenes/UI/assets/bg_resizable.png");
        _texWheelRim = CasinoArt.Load(ArtDir + "wheel_rim.png");
        _texWheelDisc = CasinoArt.Load(ArtDir + "wheel_disc.png");
        _texBall = CasinoArt.Load(ArtDir + "ball.png");
        _texBoard = CasinoArt.Load(ArtDir + "table_board.png");
        _texWinFrame = CasinoArt.Load(ArtDir + "cell_win.png");
        _texPocketRed = CasinoArt.Load(ArtDir + "pocket_red.png");
        _texPocketBlack = CasinoArt.Load(ArtDir + "pocket_black.png");
        _texPocketGreen = CasinoArt.Load(ArtDir + "pocket_green.png");

        CasinoChips.LoadTextures();
        OutOfCoinsModal.LoadArt();
    }

    private static Color PocketColor(int number) => RouletteRules.ColorOf(number) switch
    {
        RouletteColor.Green => new Color(0, 128, 64, 255),
        RouletteColor.Red => new Color(176, 28, 38, 255),
        _ => new Color(22, 22, 28, 255)
    };

    //round coloured disc behind a number (result badge, history). number text is drawn by the caller.
    private static void DrawPocketDisc(Vector2 center, float radius, int number)
    {
        Texture2D tex = RouletteRules.ColorOf(number) switch
        {
            RouletteColor.Green => _texPocketGreen,
            RouletteColor.Red => _texPocketRed,
            _ => _texPocketBlack
        };

        if (CasinoArt.Has(tex)) CasinoArt.DrawCentered(tex, center, radius * 2f);
        else Raylib.DrawCircleV(center, radius, PocketColor(number));
    }

    //background
    public static void DrawBackground()
    {
        CasinoArt.DrawBgNinePatch(_texBg);

        //main white container card
        Rectangle mainCard = new(48, 108, 1824, 942);
        Raylib.DrawRectangleRec(mainCard, CardBg);
        Raylib.DrawRectangleLinesEx(mainCard, 2f, BorderColor);
    }

    //wheel
    //wheelangle / ballangle are in degrees (0 = 3 o'clock, increasing clockwise on screen).
    public static void DrawWheel(float wheelAngle, float ballAngle, float ballRadius, bool showBall)
    {
        Vector2 c = WheelCenter;
        float step = 360f / RouletteRules.PocketCount;

        //static rim + ball track
        if (CasinoArt.Has(_texWheelRim))
        {
            CasinoArt.DrawCentered(_texWheelRim, c, RimR * 2f);
        }
        else
        {
            Raylib.DrawCircleV(c, RimR, new Color(92, 56, 30, 255));
            Raylib.DrawCircleV(c, RimR - 6f, new Color(140, 92, 50, 255));
            Raylib.DrawRing(c, RimR - 12f, RimR - 6f, 0f, 360f, 72, new Color(255, 200, 80, 140));
            Raylib.DrawCircleV(c, RimR - 18f, new Color(28, 18, 12, 255));
        }

        //rotating disc: pockets, spokes, hub
        if (CasinoArt.Has(_texWheelDisc))
        {
            CasinoArt.DrawCentered(_texWheelDisc, c, RimR * 2f, wheelAngle);
        }
        else
        {
            for (int i = 0; i < RouletteRules.PocketCount; i++)
            {
                float start = wheelAngle + i * step;
                Raylib.DrawCircleSector(c, PocketOuterR, start, start + step, 4, PocketColor(RouletteRules.WheelOrder[i]));
            }

            for (int i = 0; i < RouletteRules.PocketCount; i++)
            {
                float a = (wheelAngle + i * step) * MathF.PI / 180f;
                Vector2 dir = new(MathF.Cos(a), MathF.Sin(a));
                Raylib.DrawLineEx(c + dir * PocketInnerR, c + dir * PocketOuterR, 2.25f, new Color(230, 200, 120, 190));
            }

            Raylib.DrawCircleV(c, PocketInnerR, new Color(60, 38, 20, 255));
            Raylib.DrawCircleV(c, PocketInnerR - 12f, new Color(110, 72, 38, 255));
            for (int i = 0; i < 4; i++)
            {
                float a = (wheelAngle + i * 90f) * MathF.PI / 180f;
                Vector2 dir = new(MathF.Cos(a), MathF.Sin(a));
                Raylib.DrawLineEx(c + dir * 27f, c + dir * (PocketInnerR - 15f), 9f, new Color(230, 190, 70, 255));
            }

            Raylib.DrawCircleV(c, 33f, new Color(230, 190, 70, 255));
            Raylib.DrawCircleV(c, 15f, new Color(250, 232, 160, 255));

            for (int i = 0; i < RouletteRules.PocketCount; i++)
            {
                float a = (wheelAngle + (i + 0.5f) * step) * MathF.PI / 180f;
                Vector2 pos = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * NumberR;
                UiFont.DrawCenteredInRect(
                    RouletteRules.WheelOrder[i].ToString(),
                    new Rectangle(pos.X - 18f, pos.Y - 12f, 36f, 24f),
                    16.5f,
                    Color.White,
                    isBold: true,
                    spacing: 0f);
            }
        }

        //ball
        if (showBall)
        {
            float a = ballAngle * MathF.PI / 180f;
            Vector2 ballPos = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * ballRadius;
            if (CasinoArt.Has(_texBall))
            {
                CasinoArt.DrawCentered(_texBall, ballPos, BallDrawSize);
            }
            else
            {
                Raylib.DrawCircleV(new Vector2(ballPos.X + 2.25f, ballPos.Y + 3f), 9.75f, new Color(0, 0, 0, 110));
                Raylib.DrawCircleV(ballPos, 9.75f, new Color(245, 245, 245, 255));
                Raylib.DrawCircleV(new Vector2(ballPos.X - 3f, ballPos.Y - 3f), 3f, Color.White);
            }
        }
    }

    //table
    public static void DrawTable(RouletteBetBook book, RouletteBetSpot? hover, int? winningNumber)
    {
        Rectangle bounds = RouletteTable.TableBounds;
        Rectangle frame = new(bounds.X - 9, bounds.Y - 9, bounds.Width + 18, bounds.Height + 18);

        if (CasinoArt.Has(_texBoard))
        {
            //the whole board (frame, felt, cells, numbers, labels) comes from the texture.
            CasinoArt.Draw(_texBoard, frame);
        }
        else
        {
            DrawTableFallback(bounds, frame);
        }

        //hover highlight (shows every number the clicked bet would cover)
        if (hover != null)
        {
            foreach (int n in hover.Numbers)
            {
                Raylib.DrawRectangleRec(RouletteTable.CellRect(n), new Color(255, 255, 255, 55));
            }

            foreach (var (rect, spot) in RouletteTable.OutsideSpots)
            {
                if (spot.Key == hover.Key)
                {
                    Raylib.DrawRectangleRec(rect, new Color(255, 255, 255, 55));
                }
            }

            Raylib.DrawRing(hover.Anchor, 19.5f, 24f, 0f, 360f, 24, Color.Gold);
        }

        //winning number marker
        if (winningNumber is int win)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin((float)Raylib.GetTime() * 7f);
            int alpha = (int)(150 + 105 * pulse);
            Rectangle r = RouletteTable.CellRect(win);
            if (CasinoArt.Has(_texWinFrame))
            {
                CasinoArt.Draw(_texWinFrame, r, new Color(255, 255, 255, alpha));
            }
            else
            {
                Raylib.DrawRectangleLinesEx(new Rectangle(r.X + 1.5f, r.Y + 1.5f, r.Width - 3, r.Height - 3), 6, new Color(255, 215, 0, alpha));
            }
        }

        //chips already on the table
        foreach (RouletteBet bet in book.Bets)
        {
            bool won = winningNumber is int w && bet.Spot.Covers(w);
            Vector2 anchor = bet.Spot.Anchor;
            CasinoChips.DrawChip(anchor, 22.5f, bet.Amount, CasinoChips.Format(bet.Amount));
            if (won)
            {
                Raylib.DrawRing(anchor, 24f, 28.5f, 0f, 360f, 24, Color.Gold);
            }
        }
    }

    private static void DrawTableFallback(Rectangle bounds, Rectangle frame)
    {
        Raylib.DrawRectangleRec(frame, new Color(92, 56, 30, 255));
        Raylib.DrawRectangleRec(bounds, Felt);

        Color line = new(255, 255, 255, 170);

        Rectangle zero = RouletteTable.ZeroRect;
        Raylib.DrawRectangleRec(zero, PocketColor(0));
        Raylib.DrawRectangleLinesEx(zero, 1.5f, line);
        UiFont.DrawCenteredInRect("0", zero, 42, Color.White, isBold: true);

        for (int n = 1; n <= 36; n++)
        {
            Rectangle r = RouletteTable.CellRect(n);
            Raylib.DrawRectangleRec(r, PocketColor(n));
            Raylib.DrawRectangleLinesEx(r, 1.5f, line);
            UiFont.DrawCenteredInRect(n.ToString(), r, 33, Color.White, isBold: true);
        }

        foreach (var (rect, spot) in RouletteTable.OutsideSpots)
        {
            Color fill = spot.Label switch
            {
                "RED" => PocketColor(1),
                "BLACK" => PocketColor(2),
                _ => Felt
            };

            Raylib.DrawRectangleRec(rect, fill);
            Raylib.DrawRectangleLinesEx(rect, 1.5f, line);

            string text = spot.Label.StartsWith("COLUMN") ? "2 to 1" : spot.Label;
            if (text.EndsWith("DOZEN")) text = text.Replace("DOZEN", "12");
            UiFont.DrawCenteredInRect(text, rect, spot.Label.StartsWith("COLUMN") ? 22.5f : 27, Color.White, isBold: true);
        }
    }

    //history strip
    public static void DrawHistory(IReadOnlyList<int> history)
    {
        Raylib.DrawRectangleRec(HistoryPanel, PanelBg);
        Raylib.DrawRectangleLinesEx(HistoryPanel, 1.5f, BorderColor);
        UiFont.DrawText("HISTORY", 612, 615, 19.5f, TextMuted, isBold: true);

        if (history.Count == 0)
        {
            UiFont.DrawText("No spins yet", 750, 616.5f, 19.5f, TextMuted);
            return;
        }

        for (int i = 0; i < history.Count; i++)
        {
            Vector2 center = new(768f + i * 54f, 627f);
            DrawPocketDisc(center, 21f, history[i]);
            Raylib.DrawRing(center, 21f, 23.25f, 0f, 360f, 24, i == 0 ? BurntOrange : BorderColor);
            UiFont.DrawCenteredInRect(history[i].ToString(), new Rectangle(center.X - 21, center.Y - 15, 42, 30), 18, Color.White, isBold: true, spacing: 0f);
        }
    }

    //chip rack
    public static void DrawChipRack(int selectedIndex, bool enabled)
    {
        UiFont.DrawText("SELECT CHIP", 593, 672, 19.5f, TextMuted, isBold: true);

        for (int i = 0; i < CasinoChips.Values.Length; i++)
        {
            Vector2 center = ChipCenter(i);
            bool selected = i == selectedIndex;
            if (selected) center.Y -= 7.5f;

            CasinoChips.DrawChip(center, ChipRadius, CasinoChips.Values[i], selected: selected && enabled);
        }
    }

    //buttons
    public static void DrawButtons(bool canEdit, bool canSpin, string spinLabel)
    {
        DrawSecondaryBtn(BtnUndo, "UNDO", canEdit);
        DrawSecondaryBtn(BtnClear, "CLEAR", canEdit);
        DrawSecondaryBtn(BtnRebet, "REBET", canEdit);

        if (canSpin)
        {
            bool hov = UiImageButton.IsHovered(BtnSpin);
            Rectangle drawSpin = hov
                ? new Rectangle(BtnSpin.X - 3f, BtnSpin.Y - 4f, BtnSpin.Width + 6f, BtnSpin.Height + 8f)
                : BtnSpin;
            UiButton.DrawNinePatch(drawSpin, hov ? new Color(210, 210, 210, 255) : Color.White);
            UiFont.DrawCenteredInRect(spinLabel, drawSpin, 30, Color.White, isBold: true);
        }
        else
        {
            Raylib.DrawRectangleRec(BtnSpin, new Color(235, 237, 240, 255));
            Raylib.DrawRectangleLinesEx(BtnSpin, 2f, BorderColor);
            UiFont.DrawCenteredInRect(spinLabel, BtnSpin, 30, TextMuted, isBold: true);
        }
    }

    private static void DrawSecondaryBtn(Rectangle rect, string label, bool enabled)
    {
        bool hov = enabled && UiImageButton.IsHovered(rect);
        Raylib.DrawRectangleRec(rect, !enabled ? new Color(235, 237, 240, 255) : hov ? new Color(255, 245, 238, 255) : CardBg);
        Raylib.DrawRectangleLinesEx(rect, 2f, !enabled ? new Color(225, 228, 234, 255) : hov ? BurntOrange : BorderColor);
        UiFont.DrawCenteredInRect(label, rect, 22, !enabled ? TextMuted : hov ? BurntOrange : TextDark, isBold: true);
    }

    //info panel under the wheel
    public static void DrawInfoPanel(decimal totalBet, decimal lastWin, int? lastNumber, string message, Color messageColor)
    {
        Raylib.DrawRectangleRec(InfoPanel, PanelBg);
        Raylib.DrawRectangleLinesEx(InfoPanel, 1.5f, BorderColor);

        UiFont.DrawText("WINNING NUMBER", 120, 630, 18, TextMuted, isBold: true);
        Vector2 badge = new(202.5f, 729f);
        if (lastNumber is int n)
        {
            DrawPocketDisc(badge, 60f, n);
            Raylib.DrawRing(badge, 60f, 64.5f, 0f, 360f, 36, BurntOrange);
            UiFont.DrawCenteredInRect(n.ToString(), new Rectangle(badge.X - 60, badge.Y - 42, 120, 84), 57, Color.White, isBold: true);
        }
        else
        {
            Raylib.DrawCircleV(badge, 60f, new Color(235, 237, 240, 255));
            Raylib.DrawRing(badge, 60f, 63f, 0f, 360f, 36, BorderColor);
            UiFont.DrawCenteredInRect("--", new Rectangle(badge.X - 60, badge.Y - 42, 120, 84), 48, TextMuted, isBold: true);
        }

        UiFont.DrawText("TOTAL BET", 315, 660, 16.5f, TextMuted, isBold: true);
        UiFont.DrawText($"{totalBet:N2}", 315, 682.5f, 33, BurntOrange, isBold: true);

        UiFont.DrawText("LAST WIN", 315, 745.5f, 16.5f, TextMuted, isBold: true);
        UiFont.DrawText($"{lastWin:N2}", 315, 768, 33, lastWin > 0m ? new Color(22, 163, 74, 255) : TextMuted, isBold: true);

        bool isLightMsg = messageColor.R > 210 && messageColor.G > 210 && messageColor.B > 210;
        UiFont.DrawWrappedText(message, 120, 847.5f, 420, 22.5f, isLightMsg ? TextDark : messageColor, isBold: true, lineSpacing: 4.5f);
    }

    //payout hint + footer
    public static void DrawPayoutTable()
    {
        Raylib.DrawRectangleRec(PayoutPanel, PanelBg);
        Raylib.DrawRectangleLinesEx(PayoutPanel, 1.5f, BorderColor);
        UiFont.DrawText("PAYOUTS (TO 1)", 1266, 684, 18, BurntOrange, isBold: true);

        string[] left = ["Straight (1 number)  35", "Split (2)  17", "Street / Trio (3)  11", "Corner (4)  8"];
        string[] right = ["Six line (6)  5", "Dozen / Column  2", "Red/Black, Odd/Even,", "1-18 / 19-36  1"];
        for (int i = 0; i < 4; i++)
        {
            UiFont.DrawText(left[i], 1266, 712.5f + i * 25.5f, 18, TextDark);
            UiFont.DrawText(right[i], 1545, 712.5f + i * 25.5f, 18, TextDark);
        }
    }

    public static void DrawFooterHint(RouletteBetSpot? hover, bool bettingOpen)
    {
        if (hover != null && bettingOpen)
        {
            UiFont.DrawText($"{hover.Label}  -  pays {hover.PayoutRatio} to 1", 593, 972, 22.5f, BurntOrange, isBold: true);
            return;
        }

        UiFont.DrawText(
            "Left click: place chip   |   Right click: remove bet   |   Click near edges or corners for split, street and corner bets",
            593, 972, 19.5f, TextMuted);
        UiFont.DrawText("Single zero (European). Zero loses all outside bets.", 593, 1005, 18, TextMuted);
    }
}
