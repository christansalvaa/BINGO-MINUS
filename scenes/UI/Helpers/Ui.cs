using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace BINGO_MINUS;

//screen constants & input

internal static class GameCanvas
{
    public const int Width = 1920;
    public const int Height = 1080;

    private static RenderTexture2D _target;

    public static void Init()
    {
        if (_target.Id != 0) return;
        _target = Raylib.LoadRenderTexture(Width, Height);
        if (_target.Id != 0)
        {
            Raylib.SetTextureFilter(_target.Texture, TextureFilter.Bilinear);
        }
    }

    public static void Begin()
    {
        if (_target.Id != 0)
        {
            Raylib.BeginTextureMode(_target);
        }
        else
        {
            Raylib.BeginDrawing();
        }
    }

    public static void End()
    {
        if (_target.Id == 0)
        {
            Raylib.EndDrawing();
            return;
        }

        Raylib.EndTextureMode();

        Raylib.BeginDrawing();
        Raylib.ClearBackground(Color.Black);

        Rectangle src = new(0, 0, _target.Texture.Width, -_target.Texture.Height);
        Raylib.DrawTexturePro(_target.Texture, src, GetDestRect(), Vector2.Zero, 0f, Color.White);

        Raylib.EndDrawing();
    }

    public static void Unload()
    {
        if (_target.Id != 0)
        {
            Raylib.UnloadRenderTexture(_target);
            _target = default;
        }
    }

    public static Vector2 GetMousePosition()
    {
        Vector2 raw = Raylib.GetMousePosition();
        if (_target.Id == 0) return raw;

        Rectangle dest = GetDestRect();
        if (dest.Width <= 0f || dest.Height <= 0f) return raw;

        float x = (raw.X - dest.X) * Width / dest.Width;
        float y = (raw.Y - dest.Y) * Height / dest.Height;
        return new Vector2(Math.Clamp(x, 0f, Width), Math.Clamp(y, 0f, Height));
    }

    private static Rectangle GetDestRect()
    {
        float screenW = Raylib.GetScreenWidth();
        float screenH = Raylib.GetScreenHeight();
        if (screenW <= 0f || screenH <= 0f) return new Rectangle(0, 0, Width, Height);

        float scale = Math.Min(screenW / Width, screenH / Height);
        float w = Width * scale;
        float h = Height * scale;
        return new Rectangle((screenW - w) * 0.5f, (screenH - h) * 0.5f, w, h);
    }
}

//buttons & 9-patch

internal static class UiButton
{
    private static Texture2D _btnTex;
    private static bool _loaded;

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _btnTex = UiImageButton.LoadTexture("scenes/UI/assets/btn_resizable.png");
        _loaded = true;
    }

    public static void DrawNinePatch(Rectangle bounds, Color tint, Color? borderColor = null, float borderThickness = 2f)
    {
        EnsureLoaded();
        if (_btnTex.Id != 0)
        {
            var patch = new NPatchInfo
            {
                Source = new Rectangle(0, 0, _btnTex.Width, _btnTex.Height),
                Left = 12,
                Top = 12,
                Right = 12,
                Bottom = 12,
                Layout = NPatchLayout.NinePatch
            };
            Raylib.DrawTextureNPatch(_btnTex, patch, bounds, Vector2.Zero, 0f, tint);
        }
        else
        {
            Raylib.DrawRectangleRec(bounds, tint);
        }

        if (borderColor is Color border)
        {
            Raylib.DrawRectangleLinesEx(bounds, borderThickness, border);
        }
    }

    public static void Draw(Rectangle bounds, string label, Color fillColor)
    {
        EnsureLoaded();
        Vector2 mousePosition = GameCanvas.GetMousePosition();
        bool isHovered = Raylib.CheckCollisionPointRec(mousePosition, bounds);

        Color color = isHovered
            ? new Color(
                (byte)Math.Min(fillColor.R + 20, 255),
                (byte)Math.Min(fillColor.G + 20, 255),
                (byte)Math.Min(fillColor.B + 20, 255),
                fillColor.A)
            : fillColor;

        DrawNinePatch(bounds, color, new Color(255, 255, 255, 45), 3f);

        UiFont.DrawCenteredInRect(label, bounds, 30, Color.RayWhite, isBold: true);
    }

    public static bool WasClicked(Rectangle bounds)
    {
        Vector2 mousePosition = GameCanvas.GetMousePosition();
        return Raylib.CheckCollisionPointRec(mousePosition, bounds) && Raylib.IsMouseButtonPressed(MouseButton.Left);
    }
}

//texture cache, hover & cards

internal static class UiImageButton
{
    private static readonly Dictionary<string, Texture2D> TextureCache = new(StringComparer.OrdinalIgnoreCase);

    public static Texture2D LoadTexture(string relativePath)
    {
        if (TextureCache.TryGetValue(relativePath, out var cached))
        {
            return cached;
        }

        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string fullPath = Path.Combine(baseDir, relativePath);
        if (!File.Exists(fullPath))
        {
            fullPath = Path.Combine(Directory.GetCurrentDirectory(), relativePath);
        }
        if (!File.Exists(fullPath))
        {
            fullPath = relativePath;
        }

        if (!File.Exists(fullPath))
        {
            Console.WriteLine($"[UiImageButton] Warning: Texture not found at '{fullPath}'");
            return default;
        }

        var tex = Raylib.LoadTexture(fullPath);
        if (tex.Id != 0)
        {
            Raylib.GenTextureMipmaps(ref tex);
            Raylib.SetTextureFilter(tex, TextureFilter.Bilinear);
            TextureCache[relativePath] = tex;
        }
        else
        {
            Console.WriteLine($"[UiImageButton] Warning: Failed to decode texture '{fullPath}'");
        }

        return tex;
    }

    public static void UnloadAll()
    {
        foreach (var kvp in TextureCache)
        {
            if (kvp.Value.Id != 0)
            {
                Raylib.UnloadTexture(kvp.Value);
            }
        }
        TextureCache.Clear();
    }

    public static bool IsHovered(Rectangle bounds)
    {
        return Raylib.CheckCollisionPointRec(GameCanvas.GetMousePosition(), bounds);
    }

    public static bool WasClicked(Rectangle bounds)
    {
        return IsHovered(bounds) && Raylib.IsMouseButtonPressed(MouseButton.Left);
    }

    public static void Draw(Texture2D texture, Rectangle destRect, bool enabled = true)
    {
        if (texture.Id == 0)
        {
            Raylib.DrawRectangleRec(destRect, new Color(40, 50, 70, 255));
            Raylib.DrawRectangleLinesEx(destRect, 1, Color.Gold);
            return;
        }

        bool hovered = enabled && IsHovered(destRect);
        Color tint = !enabled
            ? new Color(130, 130, 130, 180)
            : hovered
                ? new Color(210, 210, 210, 255)
                : Color.White;

        Rectangle srcRect = new(0, 0, texture.Width, texture.Height);
        Raylib.DrawTexturePro(texture, srcRect, destRect, Vector2.Zero, 0f, tint);
    }

    public static void DrawCard(Texture2D texture, Rectangle destRect, bool enabled = true)
    {
        if (texture.Id == 0)
        {
            Raylib.DrawRectangleRec(destRect, new Color(25, 30, 45, 255));
            Raylib.DrawRectangleLinesEx(destRect, 2, Color.Gold);
            return;
        }

        bool hovered = enabled && IsHovered(destRect);
        Rectangle drawRect = hovered
            ? new Rectangle(destRect.X - 4.5f, destRect.Y - 6f, destRect.Width + 9f, destRect.Height + 12f)
            : destRect;

        Color tint = hovered ? new Color(210, 210, 210, 255) : Color.White;
        Rectangle srcRect = new(0, 0, texture.Width, texture.Height);
        Raylib.DrawTexturePro(texture, srcRect, drawRect, Vector2.Zero, 0f, tint);
    }

    public static void DrawStateButton(Texture2D idle, Texture2D hover, Texture2D active, Rectangle destRect, bool isActive)
    {
        Texture2D tex = isActive
            ? (active.Id != 0 ? active : idle)
            : (IsHovered(destRect) && hover.Id != 0 ? hover : idle);

        if (tex.Id == 0)
        {
            Raylib.DrawRectangleRec(destRect, isActive ? new Color(150, 62, 42, 255) : new Color(230, 120, 45, 255));
            Raylib.DrawRectangleLinesEx(destRect, 1.5f, Color.White);
            return;
        }

        Rectangle srcRect = new(0, 0, tex.Width, tex.Height);
        Raylib.DrawTexturePro(tex, srcRect, destRect, Vector2.Zero, 0f, Color.White);
    }
}

//optional casino artwork

internal static class CasinoArt
{
    public static Texture2D Load(string relativePath) => UiImageButton.LoadTexture(relativePath);

    public static bool Has(Texture2D texture) => texture.Id != 0;

    public static void DrawBgNinePatch(Texture2D texture, Rectangle? dest = null)
    {
        if (dest is Rectangle target)
        {
            Raylib.DrawRectangleRec(target, new Color(236, 238, 242, 255));
        }
        else
        {
            Raylib.ClearBackground(new Color(236, 238, 242, 255));
        }
    }

    public static void Draw(Texture2D texture, Rectangle dest, Color? tint = null)
    {
        Raylib.DrawTexturePro(
            texture,
            new Rectangle(0, 0, texture.Width, texture.Height),
            dest,
            Vector2.Zero,
            0f,
            tint ?? Color.White);
    }

    public static void DrawCentered(Texture2D texture, Vector2 center, float size, float rotationDegrees = 0f, Color? tint = null)
    {
        Raylib.DrawTexturePro(
            texture,
            new Rectangle(0, 0, texture.Width, texture.Height),
            new Rectangle(center.X, center.Y, size, size),
            new Vector2(size / 2f, size / 2f),
            rotationDegrees,
            tint ?? Color.White);
    }

    public static void DrawSpriteFrame(Texture2D sheet, int frameCount, int frameIndex, Vector2 center, float width, float height, Color? tint = null)
    {
        if (sheet.Id == 0 || frameCount <= 0) return;
        int idx = Math.Clamp(frameIndex, 0, frameCount - 1);
        float fw = (float)sheet.Width / frameCount;
        Rectangle src = new(idx * fw, 0, fw, sheet.Height);
        Rectangle dst = new(center.X, center.Y, width, height);
        Raylib.DrawTexturePro(sheet, src, dst, new Vector2(width * 0.5f, height * 0.5f), 0f, tint ?? Color.White);
    }

    public static void DrawButton(Texture2D plate, Rectangle bounds, string label, bool enabled, Color fallbackFill, float fontSize = 20f)
    {
        if (!Has(plate))
        {
            UiButton.Draw(bounds, label, fallbackFill);
            return;
        }

        UiImageButton.Draw(plate, bounds, enabled);
        UiFont.DrawCenteredInRect(label, bounds, fontSize, enabled ? Color.White : new Color(170, 170, 170, 255), isBold: true);
    }

    public static void DrawPanel(Texture2D texture, Rectangle bounds, Color fill, Color outline)
    {
        if (Has(texture))
        {
            Draw(texture, bounds);
            return;
        }

        Raylib.DrawRectangleRec(bounds, fill);
        Raylib.DrawRectangleLinesEx(bounds, 1, outline);
    }
}

//shared minigame header

internal static class BingoPlusHeader
{
    private static Texture2D _sndIdle;
    private static Texture2D _sndHover;
    private static Texture2D _sndActive;
    private static Texture2D _balanceBg;
    private static bool _artLoaded;

    private static void EnsureArtLoaded()
    {
        if (_artLoaded) return;
        _sndIdle = UiImageButton.LoadTexture("scenes/UI/assets/buttons/idle_sound.png");
        _sndHover = UiImageButton.LoadTexture("scenes/UI/assets/buttons/hover_sound.png");
        _sndActive = UiImageButton.LoadTexture("scenes/UI/assets/buttons/active_sound.png");
        _balanceBg = UiImageButton.LoadTexture("scenes/UI/assets/balance.png");
        _artLoaded = true;
    }

    public static bool Draw(string gameTitle, CurrencyManager currency, bool allowEscape = true)
    {
        EnsureArtLoaded();

        Raylib.DrawRectangle(0, 0, GameCanvas.Width, 93, Color.White);
        Raylib.DrawLine(0, 92, GameCanvas.Width, 92, new Color(220, 102, 38, 180));

        Rectangle backRect = new(30, 17, 195, 60);
        bool backHovered = UiImageButton.IsHovered(backRect);
        bool backClicked = UiImageButton.WasClicked(backRect) || (allowEscape && Raylib.IsKeyPressed(KeyboardKey.Escape));
        Rectangle drawBack = backHovered
            ? new Rectangle(backRect.X - 3f, backRect.Y - 4f, backRect.Width + 6f, backRect.Height + 8f)
            : backRect;
        UiButton.DrawNinePatch(
            drawBack,
            backHovered ? new Color(210, 210, 210, 255) : Color.White);
        UiFont.DrawCenteredInRect("< BACK", drawBack, 22, Color.White, isBold: true);

        UiFont.DrawCenteredText(gameTitle, 26, 33, new Color(30, 34, 42, 255), isBold: true);

        Rectangle balanceRect = new(GameCanvas.Width - 240, 5, 210, 84);
        Rectangle muteRect = new(balanceRect.X - 216, 12, 200, 70);
        if (UiImageButton.WasClicked(muteRect))
        {
            CasinoSfx.ToggleMute();
        }
        UiImageButton.DrawStateButton(_sndIdle, _sndHover, _sndActive, muteRect, CasinoSfx.IsMuted);

        string balStr = $"{currency.Balance:N2}";
        if (_balanceBg.Id != 0)
        {
            Raylib.DrawTexturePro(_balanceBg, new Rectangle(0, 0, _balanceBg.Width, _balanceBg.Height), balanceRect, Vector2.Zero, 0f, Color.White);
            UiFont.DrawText("COINS", balanceRect.X + balanceRect.Width * 0.36f, balanceRect.Y + balanceRect.Height * 0.24f, 14, new Color(100, 105, 115, 255), isBold: true);
            UiFont.DrawText(balStr, balanceRect.X + balanceRect.Width * 0.36f, balanceRect.Y + balanceRect.Height * 0.44f, 22, new Color(200, 82, 24, 255), isBold: true);
        }
        else
        {
            Raylib.DrawRectangleRec(balanceRect, new Color(248, 248, 250, 255));
            Raylib.DrawRectangleLinesEx(balanceRect, 1.5f, new Color(220, 102, 38, 200));

            Raylib.DrawCircle((int)balanceRect.X + 33, 47, 16.5f, new Color(220, 102, 38, 255));
            UiFont.DrawText("$", (int)balanceRect.X + 27, 35, 21, Color.White, isBold: true);

            UiFont.DrawText("COINS", (int)balanceRect.X + 66, 23, 15, new Color(100, 105, 115, 255), isBold: true);
            UiFont.DrawText(balStr, (int)balanceRect.X + 66, 39, 24, new Color(200, 82, 24, 255), isBold: true);
        }

        return backClicked;
    }
}
