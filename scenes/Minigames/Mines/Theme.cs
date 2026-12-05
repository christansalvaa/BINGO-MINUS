using Raylib_cs;

namespace BINGO_MINUS.Mines
{
    //window size + every colour used by the game, in one place (light white/orange theme).
    public static class Theme
    {
        public const int WindowWidth = BINGO_MINUS.GameCanvas.Width;
        public const int WindowHeight = BINGO_MINUS.GameCanvas.Height;

        public static readonly Color BgTop       = new(245, 246, 248, 255);
        public static readonly Color BgBottom    = new(238, 240, 244, 255);
        public static readonly Color Panel       = Color.White;
        public static readonly Color PanelEdge   = new(210, 214, 220, 255);
        public static readonly Color Field       = new(248, 249, 251, 255);
        public static readonly Color FieldOff    = new(236, 238, 242, 255);
        public static readonly Color FieldEdge   = new(210, 214, 220, 255);
        public static readonly Color Button      = new(244, 246, 249, 255);
        public static readonly Color ButtonHover = new(255, 245, 238, 255);
        public static readonly Color ButtonOff   = new(235, 237, 240, 255);
        public static readonly Color Accent      = new(220, 102, 38, 255);

        public static readonly Color Text   = new(30, 35, 45, 255);
        public static readonly Color Muted  = new(115, 122, 135, 255);
        public static readonly Color Green  = new(22, 163, 74, 255);
        public static readonly Color GreenHover = new(34, 197, 94, 255);
        public static readonly Color GreenOff   = new(225, 228, 234, 255);
        public static readonly Color Gold   = new(217, 119, 6, 255);
        public static readonly Color Orange = new(220, 102, 38, 255);
        public static readonly Color Red    = new(220, 38, 38, 255);
        public static readonly Color Cyan   = new(220, 102, 38, 255);

        //same colour with a different opacity (0..1).
        public static Color Alpha(Color c, float a)
        {
            a = Math.Clamp(a, 0f, 1f);
            return new Color((int)c.R, (int)c.G, (int)c.B, (int)(a * 255f));
        }
    }
}
