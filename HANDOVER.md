# BINGO-MINUS — Agent & Developer Handover

## 1. Project Overview & Goal
`BINGO-MINUS` is a C# / .NET 10 (`Raylib-cs`) desktop casino & minigame suite rendered on a fixed `1920 x 1080` virtual canvas (`GameCanvas.Width` / `GameCanvas.Height`).

**Current Initiative:**
Unify the entire application—UI chrome, modals, minigames, and audio lifecycle—under the clean light theme established in `MainMenu` (`scenes/UI/MainMenu.cs`) and eliminate duplicated per-scene boilerplate.

---

## 2. Locked-In UI & Theme Conventions

All redesigned screens and minigames follow these visual rules:

- **Background:** Draw `scenes/UI/assets/bg_resizable.png` across `(0, 0, GameCanvas.Width, GameCanvas.Height)` using `NPatchInfo` (`Left = 12, Top = 12, Right = 12, Bottom = 12, Layout = NPatchLayout.NinePatch`). Fallback background color: `new Color(236, 238, 242, 255)`.
- **Cards & Containers:** Crisp white (`Color.White`) with subtle light-gray borders (`new Color(210, 214, 220, 255)`).
- **Inner Value Pills / Stat Boxes:** Soft off-white (`new Color(245, 247, 250, 255)`).
- **Primary Accent:** Burnt-orange (`new Color(220, 102, 38, 255)`).
- **Text Hierarchy:**
  - Dark charcoal (`new Color(28, 33, 42, 255)`) for primary numbers/titles on white.
  - Muted slate (`new Color(95, 103, 115, 255)`) for section labels.
  - Emerald green (`new Color(22, 163, 74, 255)`) for positive wins / `ON` badges.
- **Buttons (`UiButton.DrawNinePatch`):**
  - All standard buttons use `UiButton.DrawNinePatch` (`scenes/UI/assets/btn_resizable.png`) with `Color.White` text.
  - **Hover behavior:** Lift & pop by `(-3f, -4f, +6f, +8f)` and apply a slight gray tint (`new Color(210, 210, 210, 255)`).
  - **No hover border tint.** Only use a border highlight (e.g. `new Color(255, 220, 140, 255)`) to indicate an active selection/toggle state, never for hover.
- **Shared Chrome & Modals:**
  - Always use `BingoPlusHeader.Draw(...)` (`scenes/UI/Helpers/Ui.cs`) for the top bar.
  - Always use the shared `OutOfCoinsModal` (`scenes/UI/Helpers/OutOfCoinsModal.cs`) for insufficient-balance prompts (`OutOfCoinsModal.Update()` / `OutOfCoinsModal.Draw(...)`); do not build per-minigame out-of-coins popups.

---

## 3. Code & Audio Best Practices

### Layout Constants (Single Source of Truth)
- Define `private static readonly Rectangle` constants once per minigame and share them between `Update*()` hitboxes (`UiImageButton.WasClicked(...)`) and `Draw*()` (`UiImageButton.IsHovered(...)` / drawing). Never hardcode separate rectangles in `Update` vs `Draw`.
- Follow the 2-column terminal layout used in `Crash.cs` and `Slots.cs`:
  - Left column (`X: 75, W: 1210`) for the primary game viewport (and optional bottom stats/auto bar).
  - Right column (`X: 1315, W: 530`) for the primary action button on top and bet/mode controls below.

### Unified Audio Architecture (`scenes/UI/Helpers/CasinoSfx.cs`)
All game audio is consolidated into **13 reusable SFX + 2 BGM `.mp3` tracks** in `scenes/UI/assets/audio/`, loaded once globally via `CasinoSfx.InitGlobal()` in `Program.cs` (and updated every frame via `CasinoSfx.UpdateBgm()`).

- **Use `CasinoSfx.PlayGlobal(Sfx.<Id>, volume, pitch)`** (or an instance `CasinoSfx` wrapper) for all SFX. Use `pitch` variation (`0.85f–1.35f`) for variety across cascades, peg bounces, and hops instead of adding new sound files.
- **Music:** `Program.cs` automatically plays `Bgm.Lobby` in menus and switches to `Bgm.Game` while any minigame is active.
- **Mute:** `CasinoSfx.IsMuted`, `CasinoSfx.SetMuted(...)`, `CasinoSfx.ToggleMute()`.
- **No fallbacks:** All legacy per-minigame audio folders have been removed. Placeholder `.mp3` files live in `scenes/UI/assets/audio/` — replace them in-place with final `.mp3` files of the same names.

### Temporary Assets to Replace (Images, SFX & Music)

#### Ready for Artist Pass (UI Revamped)
- **Crash** (`scenes/Minigames/Crash/assets/`):
  - `btn_crash_action.png` — **`530 x 500 px`** (RGBA PNG, transparent rounded corners; single dynamic button for `BET` / `CASH OUT` / `IN FLIGHT`, leave center blank)
  - `plane.png` — **`140 x 90 px`** (RGBA)
  - `propeller.png` — **`30 x 60 px`** (RGBA)
  - `smoke_particle.png` — **`32 x 32 px`** (RGBA)
  - *(Deprecated/unused after redesign: `btn_launch.png` `240 x 68 px`, `btn_cashout.png` `240 x 68 px`)*
- **Slots** (`scenes/Minigames/Slots/assets/`):
  - `btn_slots_spin.png` — **`350 x 350 px`** (RGBA PNG, transparent rounded corners; single dynamic button for `SPIN` / `STOP AUTO` / `SPINNING...`, leave center blank)
  - `sym_*.png` (`yellow`, `blue`, `orange`, `cyan`, `green`, `purple`, `heart`, `swirl`, `star`, `bomb`, `scatter`) — **`90 x 90 px`** (RGBA)
  - `banner_bigwin.png` — **`440 x 130 px`** (RGBA), `banner_megawin.png` — **`500 x 140 px`** (RGBA), `banner_sensational.png` — **`560 x 150 px`** (RGBA)
  - `coin_particle.png` — **`36 x 36 px`** (RGBA), `sparkle.png` — **`48 x 48 px`** (RGBA)
  - *(Deprecated/unused after redesign: `btn_spin.png` `96 x 96 px`, `btn_auto.png` `84 x 36 px`, `btn_turbo.png` `84 x 36 px`, `btn_minus.png` `46 x 46 px`, `btn_plus.png` `46 x 46 px`)*
- **Shared UI (`scenes/UI/assets/`):**
  - `banner.png` — **`1400 x 450 px`** (hero banner)
  - `card_*.png` — **`350 x 467 px`** / **`349 x 466 px`** (game cards)
  - `logo.png` — **`250 x 92 px`**, `crashout_logo.png` — **`180 x 261 px`**, `balance.png` — **`250 x 100 px`**, `bg_resizable.png` — **`100 x 100 px`**, `btn_resizable.png` — **`100 x 100 px`**
  - `funds/gcash_qr.png` — **`536 x 536 px`** (demo GCash QR)

#### On Hold — Pending UI Revamp First
Do **not** commission/finalize art for these minigames until their UI/layout redesigns are complete (canvas sizes and layouts may change):
- `Mines`, `Baccarat`, `Plinko`, `Blackjack`, `ColorGame`, `Roulette`, `Crossy Road`

#### Audio & Music (Consolidated 13-SFX + 2-BGM `.mp3` Pack in `scenes/UI/assets/audio/`)
All 15 files currently exist as generated `.mp3` placeholders ready for direct 1:1 replacement:
- **2 Music Loops (`.mp3`):**
  1. `bgm_lobby.mp3` — Main Menu & lobby loop
  2. `bgm_game.mp3` — Active minigame loop
- **13 Shared SFX (`.mp3`, `44100 Hz`):**
  1. `sfx_click.mp3` — UI buttons & toggles
  2. `sfx_error.mp3` — Insufficient coins / invalid action
  3. `sfx_chip.mp3` — Placing bets, chips, coin pickup
  4. `sfx_win.mp3` — Standard win, Crash cashout, Mines diamond
  5. `sfx_bigwin.mp3` — Big win / jackpot / high multiplier
  6. `sfx_loss.mp3` — Round lost / bust / miss
  7. `sfx_card.mp3` — Card deal/flip (`Blackjack`, `Baccarat`), tile flip (`Mines`)
  8. `sfx_shuffle.mp3` — Deck shuffle (`Blackjack`, `Baccarat`)
  9. `sfx_spin.mp3` — Reel spin (`Slots`), wheel spin (`Roulette`), dice roll (`ColorGame`)
  10. `sfx_pop.mp3` — Plinko peg bounce, Slots match pop/reel drop, Crossy Road hop
  11. `sfx_launch.mp3` — Crash takeoff, Plinko ball drop, Slots tumble
  12. `sfx_boom.mp3` — Crash explosion, Mines bomb, Slots bomb, Crossy Road crash
  13. `sfx_engine_loop.mp3` — Crash propeller loop (pitch-shifted in flight)

---

## 4. Current Status & Roadmap

### Completed
- `scenes/UI/MainMenu.cs` & `scenes/UI/Helpers/OutOfCoinsModal.cs`: Light theme + `UiButton.DrawNinePatch` hover conventions.
- `scenes/Minigames/Crash/Crash.cs`: 2-column light-theme redesign, shared `OutOfCoinsModal`, `530 x 500 px` dynamic action button, session stats, hybrid `CasinoSfx` lifecycle.
- `scenes/Minigames/Slots/Slots.cs`: 2-column light-theme redesign, `350 x 350 px` dynamic spin button, 3x3 bet presets, unified layout constants, hybrid `CasinoSfx` lifecycle.
- `scenes/UI/Helpers/CasinoSfx.cs` & `BaccaratMinigame.cs`, `PlinkoMinigame.cs`, `Mines/AudioManager.cs`: Migrated to shared `CasinoSfx` load/play/unload helpers.

### Remaining Minigames to Redesign (Light Theme + Layout Consistency)
- `Mines` (`scenes/Minigames/Mines/`)
- `Baccarat` (`scenes/Minigames/Baccarat/BaccaratMinigame.cs`)
- `Plinko` (`scenes/Minigames/Plinko/PlinkoMinigame.cs`)
- `Blackjack` (`scenes/Minigames/Blackjack/`) — also has no SFX yet
- `ColorGame` (`scenes/Minigames/ColorGame/ColorGame.cs`)
- `Roulette` (`scenes/Minigames/Roulette/Roulette.cs`)
- `Crossy Road` (`scenes/Minigames/Crossy Road/`) — also has no SFX yet

### Build & Verification
Run from the repo root after every change:
```powershell
dotnet build --no-restore
```
Ensure **0 warnings** and **0 errors** before finishing.
