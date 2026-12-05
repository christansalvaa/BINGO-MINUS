using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS.Mines
{
    //delegates mines text & box outlines to the shared uifont and sharp-card theme.
    public static class UI
    {
        public static void LoadFonts(string _) { }
        public static void UnloadFonts() { }

        public static Vector2 Measure(string text, float size) =>
            BINGO_MINUS.UiFont.MeasureText(text, size);

        public static void Text(string text, float x, float y, float size, Color color) =>
            BINGO_MINUS.UiFont.DrawText(text, x, y, size, color);

        public static void TextCenter(string text, float centerX, float y, float size, Color color)
        {
            float w = BINGO_MINUS.UiFont.MeasureText(text, size, isBold: true).X;
            BINGO_MINUS.UiFont.DrawText(text, centerX - w / 2f, y, size, color, isBold: true);
        }

        public static void TextRight(string text, float rightX, float y, float size, Color color)
        {
            float w = BINGO_MINUS.UiFont.MeasureText(text, size).X;
            BINGO_MINUS.UiFont.DrawText(text, rightX - w, y, size, color);
        }

        public static void TextIn(Rectangle r, string text, float size, Color color) =>
            BINGO_MINUS.UiFont.DrawCenteredInRect(text, r, size, color, isBold: true);

        public static void RoundedOutline(Rectangle r, float _roundness, float thickness, Color color) =>
            Raylib.DrawRectangleLinesEx(r, thickness, color);
    }
}
