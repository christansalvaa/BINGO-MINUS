// Shared "OUT OF COINS" popup used across minigames.
// Usage: call Update() while the popup is open and react to the result, then Draw() on top of the scene.

using Raylib_cs;

namespace BINGO_MINUS;

internal enum OutOfCoinsResult
{
    None,
    Dismissed,
    Deposit,
    Lobby
}

internal static class OutOfCoinsModal
{
    private static readonly Rectangle BoxRect = new(585, 330, 750, 420);
    private static readonly Rectangle DepositBtnRect = new(630, 638, 308, 72);
    private static readonly Rectangle LobbyBtnRect = new(983, 638, 308, 72);
    private static readonly Rectangle CloseBtnRect = new(1281, 348, 39, 39);

    public static void LoadArt()
    {
        // Kept for compatibility with existing minigame LoadArt() calls; uses shared UiButton 9-patch.
    }

    public static OutOfCoinsResult Update()
    {
        if (UiImageButton.WasClicked(CloseBtnRect) || Raylib.IsKeyPressed(KeyboardKey.Escape))
            return OutOfCoinsResult.Dismissed;
        if (UiImageButton.WasClicked(DepositBtnRect))
            return OutOfCoinsResult.Deposit;
        if (UiImageButton.WasClicked(LobbyBtnRect))
            return OutOfCoinsResult.Lobby;
        return OutOfCoinsResult.None;
    }

    public static void Draw(decimal neededCoins, decimal balance, string action)
    {
        Raylib.DrawRectangle(0, 0, GameCanvas.Width, GameCanvas.Height, new Color(0, 0, 0, 175));

        Raylib.DrawRectangleRec(BoxRect, Color.White);
        Raylib.DrawRectangleLinesEx(BoxRect, 3f, new Color(220, 102, 38, 255));

        bool closeHov = UiImageButton.IsHovered(CloseBtnRect);
        Raylib.DrawRectangleRec(CloseBtnRect, closeHov ? new Color(220, 38, 38, 255) : new Color(238, 240, 244, 255));
        Raylib.DrawRectangleLinesEx(CloseBtnRect, 1.5f, closeHov ? Color.Red : new Color(190, 195, 205, 255));
        UiFont.DrawCenteredInRect("X", CloseBtnRect, 21, closeHov ? Color.White : new Color(60, 65, 75, 255), isBold: true);

        Rectangle titleRect = new(BoxRect.X, BoxRect.Y + 42, BoxRect.Width, 51);
        UiFont.DrawCenteredInRect("! OUT OF COINS !", titleRect, 36, new Color(220, 102, 38, 255), isBold: true);

        Rectangle msg1 = new(BoxRect.X + 30, BoxRect.Y + 120, BoxRect.Width - 60, 42);
        UiFont.DrawCenteredInRect($"You need at least {neededCoins:N2} coins to {action}.", msg1, 27, new Color(30, 34, 42, 255));

        Rectangle msg2 = new(BoxRect.X + 30, BoxRect.Y + 172, BoxRect.Width - 60, 39);
        UiFont.DrawCenteredInRect($"Your current balance: {balance:N2} coins", msg2, 24, new Color(90, 95, 105, 255));

        Rectangle hint = new(BoxRect.X + 30, BoxRect.Y + 228, BoxRect.Width - 60, 33);
        UiFont.DrawCenteredInRect("Deposit coins now or return to the main lobby.", hint, 21, new Color(120, 125, 135, 255));

        bool depHov = UiImageButton.IsHovered(DepositBtnRect);
        Rectangle drawDep = depHov
            ? new Rectangle(DepositBtnRect.X - 3f, DepositBtnRect.Y - 4f, DepositBtnRect.Width + 6f, DepositBtnRect.Height + 8f)
            : DepositBtnRect;
        UiButton.DrawNinePatch(drawDep, depHov ? new Color(210, 210, 210, 255) : Color.White);
        UiFont.DrawCenteredInRect("DEPOSIT MORE", drawDep, 24, Color.White, isBold: true);

        bool lobHov = UiImageButton.IsHovered(LobbyBtnRect);
        Rectangle drawLob = lobHov
            ? new Rectangle(LobbyBtnRect.X - 3f, LobbyBtnRect.Y - 4f, LobbyBtnRect.Width + 6f, LobbyBtnRect.Height + 8f)
            : LobbyBtnRect;
        Raylib.DrawRectangleRec(drawLob, lobHov ? new Color(215, 218, 224, 255) : new Color(238, 240, 244, 255));
        Raylib.DrawRectangleLinesEx(drawLob, 1.5f, new Color(185, 190, 200, 255));
        UiFont.DrawCenteredInRect("RETURN TO LOBBY", drawLob, 22, new Color(45, 50, 60, 255), isBold: true);
    }
}
