using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS.Mines
{
    //clean, snappy bomb feedback: a brief 0.25s subtle shake without over-the-top smoke or fog.
    public static class Effects
    {
        public const float BombDuration = 0.25f;

        public static float BombTimer = -1f;
        public static bool BombActive => BombTimer >= 0f;
        public static Vector2 ShakeOffset;

        public static void TriggerBomb(Vector2 origin)
        {
            BombTimer = 0f;
            ShakeOffset = Vector2.Zero;
        }

        public static void Update(float dt)
        {
            if (!BombActive) return;

            BombTimer += dt;
            float env = MathF.Max(0f, 1f - BombTimer / BombDuration);
            float amp = 6f * env * env;
            ShakeOffset = new Vector2(
                MathF.Sin(BombTimer * 75f) * amp,
                MathF.Cos(BombTimer * 63f) * amp * 0.7f);

            if (BombTimer >= BombDuration)
            {
                BombTimer = -1f;
                ShakeOffset = Vector2.Zero;
            }
        }
    }
}
