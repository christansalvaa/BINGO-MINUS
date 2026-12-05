//all color game drawing + button/tile/chip layout.

//artwork: every visual below can be replaced by a png in scenes/minigames/colorgame/assets/ (see assets.md for
//names and sizes). if a file is missing, the same visual is drawn with raylib shapes instead, so assets can be
//added one at a time. dynamic things (chip amounts, x1/x2/x3 values, labels, highlights) are always drawn by code.

using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

internal static class ColorGameUI
{
    //layout
    private const float DiceSize = 225f;
    private const float ChipCenterY = 795f;
    private const float ChipRadius = 42f;

    public static readonly Rectangle BtnUndo = new(98, 870, 195, 84);
    public static readonly Rectangle BtnClear = new(308, 870, 195, 84);
    public static readonly Rectangle BtnRebet = new(518, 870, 195, 84);
    public static readonly Rectangle BtnRoll = new(743, 870, 1080, 84);

    public static Rectangle DieRect(int index) => new(548f + index * 300f, 143f, DiceSize, DiceSize);

    public static Rectangle TileBounds(int colorIndex) => new(98f + colorIndex * 291f, 483f, 270f, 222f);

    public static Vector2 ChipCenter(int index) => new(143f + index * 102f, ChipCenterY);

    public static Rectangle ChipBounds(int index)
    {
        Vector2 c = ChipCenter(index);
        return new Rectangle(c.X - ChipRadius, c.Y - ChipRadius, ChipRadius * 2, ChipRadius * 2);
    }

    private static readonly Color PanelBg = new(248, 249, 251, 255);
    private static readonly Color CardBg = Color.White;
    private static readonly Color BorderColor = new(210, 214, 220, 255);
    private static readonly Color BurntOrange = new(220, 102, 38, 255);
    private static readonly Color TextDark = new(30, 35, 45, 255);
    private static readonly Color TextMuted = new(115, 122, 135, 255);

    public static Color ColorOf(DiceColor color) => color switch
    {
        DiceColor.Yellow => new Color(250, 204, 21, 255),
        DiceColor.White => new Color(240, 240, 245, 255),
        DiceColor.Pink => new Color(244, 114, 182, 255),
        DiceColor.Blue => new Color(59, 130, 246, 255),
        DiceColor.Red => new Color(239, 68, 68, 255),
        _ => new Color(34, 197, 94, 255)
    };

    //dark text on light colours, white text on dark ones.
    private static Color TextOn(DiceColor color) =>
        color is DiceColor.Yellow or DiceColor.White or DiceColor.Pink ? new Color(30, 30, 40, 255) : Color.White;

    //optional artwork
    private const string ArtDir = "scenes/Minigames/ColorGame/assets/";

    private static Texture2D _texBg, _texMatchBadge;
    private static readonly Texture2D[] DieTextures = new Texture2D[ColorGameRules.All.Length];
    private static readonly Texture2D[] TileTextures = new Texture2D[ColorGameRules.All.Length];

    public static void LoadArt()
    {
        _texBg = CasinoArt.Load("scenes/UI/assets/bg_resizable.png");
        _texMatchBadge = CasinoArt.Load(ArtDir + "match_badge.png");

        foreach (DiceColor color in ColorGameRules.All)
        {
            string name = color.ToString().ToLowerInvariant();
            DieTextures[(int)color] = CasinoArt.Load($"{ArtDir}die_{name}.png");
            TileTextures[(int)color] = CasinoArt.Load($"{ArtDir}tile_{name}.png");
        }

        CasinoChips.LoadTextures();
        OutOfCoinsModal.LoadArt();
    }

    //background
    public static void DrawBackground()
    {
        CasinoArt.DrawBgNinePatch(_texBg);

        //main white board card
        Rectangle mainCard = new(48, 112, 1824, 938);
        Raylib.DrawRectangleRec(mainCard, CardBg);
        Raylib.DrawRectangleLinesEx(mainCard, 2f, BorderColor);

        //subtle dice stage
        Rectangle diceStage = new(490, 128, 940, 255);
        Raylib.DrawRectangleRounded(diceStage, 0.08f, 8, PanelBg);
        Raylib.DrawRectangleRoundedLinesEx(diceStage, 0.08f, 8, 1.5f, new Color(230, 233, 238, 255));
    }

    //dice
    //shake: 0..1 (how much the die is still tumbling). time: animation clock in seconds.
    public static void DrawDie(int index, DiceColor face, float shake, float time)
    {
        Rectangle home = DieRect(index);
        Rectangle r = home;
        r.X += MathF.Sin(time * 31f + index * 2.3f) * 9f * shake;
        r.Y += MathF.Abs(MathF.Sin(time * 17f + index * 1.7f)) * -24f * shake;

        //shadow stays on the table while the die hops
        Raylib.DrawRectangleRounded(new Rectangle(home.X + 9, home.Y + 18, DiceSize, DiceSize), 0.18f, 8, new Color(0, 0, 0, 90));

        Texture2D art = DieTextures[(int)face];
        if (CasinoArt.Has(art))
        {
            //the die face (colour, name/symbol) comes entirely from the texture.
            CasinoArt.Draw(art, r);
            return;
        }

        Raylib.DrawRectangleRounded(new Rectangle(r.X - 6, r.Y - 6, r.Width + 12, r.Height + 12), 0.18f, 8, new Color(255, 255, 255, 230));
        Raylib.DrawRectangleRounded(r, 0.18f, 8, ColorOf(face));

        //glossy highlight + inner bevel
        Raylib.DrawRectangleRounded(new Rectangle(r.X + 18, r.Y + 15, r.Width - 36, 39), 0.5f, 8, new Color(255, 255, 255, 60));
        Raylib.DrawRectangleLinesEx(new Rectangle(r.X + 21, r.Y + 21, r.Width - 42, r.Height - 42), 4.5f, new Color(0, 0, 0, 45));

        UiFont.DrawCenteredInRect(ColorGameRules.NameOf(face), r, 39, TextOn(face), isBold: true);
    }

    //betting board
    //matches: per-colour match count from the last roll (null while betting/rolling).
    public static void DrawBoard(ColorGameBetBook book, int[]? matches, bool interactive)
    {
        for (int i = 0; i < ColorGameRules.All.Length; i++)
        {
            DiceColor color = ColorGameRules.All[i];
            Rectangle tile = TileBounds(i);
            decimal stake = book.StakeOn(color);

            bool hovered = interactive && UiImageButton.IsHovered(tile);
            int matched = matches?[i] ?? 0;
            bool hasResult = matches != null;
            bool lostBet = hasResult && stake > 0m && matched == 0;
            bool dimmed = hasResult && stake == 0m;

            Texture2D art = TileTextures[i];
            bool textured = CasinoArt.Has(art);

            if (textured)
            {
                //tile art (colour, name, "1 to 1 per die") comes from the texture; state is shown with a tint.
                Color tint = lostBet ? new Color(80, 80, 80, 255)
                    : dimmed ? new Color(140, 140, 140, 255)
                    : hovered ? Color.White
                    : new Color(235, 235, 235, 255);
                CasinoArt.Draw(art, tile, tint);
            }
            else
            {
                Color fill = ColorOf(color);
                if (lostBet) fill = new Color(fill.R / 3, fill.G / 3, fill.B / 3, 255);
                else if (dimmed) fill = new Color(fill.R / 2, fill.G / 2, fill.B / 2, 255);
                else if (hovered) fill = new Color(Math.Min(fill.R + 25, 255), Math.Min(fill.G + 25, 255), Math.Min(fill.B + 25, 255), 255);

                Raylib.DrawRectangleRounded(tile, 0.08f, 8, fill);
            }

            Color outline = hasResult && matched > 0 ? Color.Gold : new Color(255, 255, 255, hovered ? 230 : 90);
            Raylib.DrawRectangleLinesEx(tile, hasResult && matched > 0 ? 6 : 3, outline);

            if (!textured)
            {
                Color text = TextOn(color);
                UiFont.DrawCenteredInRect(ColorGameRules.NameOf(color), new Rectangle(tile.X, tile.Y + 12, tile.Width, 45), 33, text, isBold: true);
                UiFont.DrawCenteredInRect("1 TO 1 PER DIE", new Rectangle(tile.X, tile.Y + 54, tile.Width, 27), 16.5f, text, isBold: false);
            }

            if (stake > 0m)
            {
                CasinoChips.DrawChip(new Vector2(tile.X + tile.Width / 2f, tile.Y + 144f), 39f, stake, CasinoChips.Format(stake));
            }

            if (hasResult && matched > 0)
            {
                //match badge in the corner (x1 / x2 / x3)
                Rectangle badge = new(tile.X + tile.Width - 72, tile.Y + 9, 63, 36);
                if (CasinoArt.Has(_texMatchBadge)) CasinoArt.Draw(_texMatchBadge, badge);
                else Raylib.DrawRectangleRounded(badge, 0.4f, 6, Color.Gold);
                UiFont.DrawCenteredInRect($"x{matched}", badge, 24, Color.Black, isBold: true);

                if (stake > 0m)
                {
                    UiFont.DrawCenteredInRect($"+{stake * matched:N0}", new Rectangle(tile.X, tile.Y + tile.Height - 33, tile.Width, 30), 22.5f, Color.Black, isBold: true);
                }
            }
            else if (lostBet)
            {
                UiFont.DrawCenteredInRect($"-{stake:N0}", new Rectangle(tile.X, tile.Y + tile.Height - 33, tile.Width, 30), 22.5f, new Color(255, 160, 160, 255), isBold: true);
            }
        }
    }

    //chip rack
    public static void DrawChipRack(int selectedIndex, bool enabled)
    {
        UiFont.DrawText("SELECT CHIP", 98, 711, 19.5f, TextMuted, isBold: true);

        for (int i = 0; i < CasinoChips.Values.Length; i++)
        {
            Vector2 center = ChipCenter(i);
            bool selected = i == selectedIndex;
            if (selected) center.Y -= 7.5f;

            CasinoChips.DrawChip(center, ChipRadius, CasinoChips.Values[i], selected: selected && enabled);
        }
    }

    //buttons
    public static void DrawButtons(bool canEdit, bool canRoll, string rollLabel)
    {
        DrawSecondaryBtn(BtnUndo, "UNDO", canEdit);
        DrawSecondaryBtn(BtnClear, "CLEAR", canEdit);
        DrawSecondaryBtn(BtnRebet, "REBET", canEdit);

        if (canRoll)
        {
            bool hov = UiImageButton.IsHovered(BtnRoll);
            Rectangle drawRoll = hov
                ? new Rectangle(BtnRoll.X - 3f, BtnRoll.Y - 4f, BtnRoll.Width + 6f, BtnRoll.Height + 8f)
                : BtnRoll;
            UiButton.DrawNinePatch(drawRoll, hov ? new Color(210, 210, 210, 255) : Color.White);
            UiFont.DrawCenteredInRect(rollLabel, drawRoll, 30, Color.White, isBold: true);
        }
        else
        {
            Raylib.DrawRectangleRec(BtnRoll, new Color(235, 237, 240, 255));
            Raylib.DrawRectangleLinesEx(BtnRoll, 2f, BorderColor);
            UiFont.DrawCenteredInRect(rollLabel, BtnRoll, 30, TextMuted, isBold: true);
        }
    }

    private static void DrawSecondaryBtn(Rectangle rect, string label, bool enabled)
    {
        bool hov = enabled && UiImageButton.IsHovered(rect);
        Raylib.DrawRectangleRec(rect, !enabled ? new Color(235, 237, 240, 255) : hov ? new Color(255, 245, 238, 255) : CardBg);
        Raylib.DrawRectangleLinesEx(rect, 2f, !enabled ? new Color(225, 228, 234, 255) : hov ? BurntOrange : BorderColor);
        UiFont.DrawCenteredInRect(label, rect, 22, !enabled ? TextMuted : hov ? BurntOrange : TextDark, isBold: true);
    }

    //info panels
    public static void DrawInfoPanels(decimal totalBet, decimal lastWin, IReadOnlyList<DiceColor[]> history)
    {
        DrawValuePanel(new Rectangle(750, 732, 360, 105), "TOTAL BET", $"{totalBet:N2}", BurntOrange);
        DrawValuePanel(new Rectangle(1140, 732, 360, 105), "LAST WIN", $"{lastWin:N2}", lastWin > 0m ? new Color(22, 163, 74, 255) : TextMuted);

        //last rolls (newest on top)
        Rectangle panel = new(1530, 732, 293, 105);
        Raylib.DrawRectangleRec(panel, PanelBg);
        Raylib.DrawRectangleLinesEx(panel, 1.5f, BorderColor);
        UiFont.DrawText("LAST ROLLS", panel.X + 18, panel.Y + 8, 16.5f, TextMuted, isBold: true);

        for (int row = 0; row < Math.Min(history.Count, 3); row++)
        {
            for (int d = 0; d < ColorGameRules.DiceCount; d++)
            {
                Rectangle sq = new(panel.X + 21 + d * 30, panel.Y + 33 + row * 22.5f, 24, 18);
                Raylib.DrawRectangleRec(sq, ColorOf(history[row][d]));
                Raylib.DrawRectangleLinesEx(sq, 1.5f, BorderColor);
            }
        }

        if (history.Count == 0)
        {
            UiFont.DrawText("No rolls yet", panel.X + 18, panel.Y + 51, 18, TextMuted);
        }
    }

    private static void DrawValuePanel(Rectangle rect, string label, string value, Color valueColor)
    {
        Raylib.DrawRectangleRec(rect, PanelBg);
        Raylib.DrawRectangleLinesEx(rect, 1.5f, BorderColor);
        UiFont.DrawText(label, rect.X + 21, rect.Y + 12, 16.5f, TextMuted, isBold: true);
        UiFont.DrawText(value, rect.X + 21, rect.Y + 42, 39, valueColor, isBold: true);
    }

    public static void DrawStatusLine(string text, Color color)
    {
        bool isLight = color.R > 210 && color.G > 210 && color.B > 210;
        UiFont.DrawCenteredInRect(text, new Rectangle(0, 393, GameCanvas.Width, 60), 36, isLight ? TextDark : color, isBold: true);
    }

    public static void DrawFooterHint()
    {
        UiFont.DrawText(
            "Left click a colour: place chip   |   Right click: remove bet   |   Each die that matches your colour pays 1 to 1 (stake back + win)",
            98, 983, 19.5f, TextMuted);
        UiFont.DrawText("Example: 10 on RED and two dice land RED = 10 stake back + 20 win = 30 returned. Triple RED returns 40.", 98, 1016, 18, TextMuted);
    }
}
