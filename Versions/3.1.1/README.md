# Casino 3.1.1

Windows x64 release, 10 December 2026. Download the single portable EXE from the [v3.1.1 GitHub Release](https://github.com/howtocreat/Casino/releases/tag/v3.1.1) and double-click it to play. From the project root, run **Casino-Portable.exe**. In Unity 6000.6.9f1, use **Casino → Play Lobby** or run **Play-Casino.cmd**.

## Changes since 3.1.0

1. **Global overlay stylesheet & modal layering fix**:
   - Loaded `Casino.uss` directly on `UIDocument.rootVisualElement` (with a fallback guard in `CasinoMenu`), eliminating unstyled black text, gray dead zones, and unstyled confirmation/store dialogs (`leaveConfirmation`, `profileDraftConfirmation`, `storeDialog`).
   - Positioned `.global-overlay` cleanly below the 56 px top bar (`top: 56px`), fully covering the underlying solo announcement ticker and view while presenting a compact horizontal 5-tab bar (`个人名片` / `商店` / `收藏室` / `成就馆` / `设置`) paired with `✕ 关闭 (Esc)` and a full-height scrollable content area.
   - Hoisted the active top-bar avatar dropdown and QM exchange modal into a dedicated `GlobalDropdownLayer` strictly above `GlobalOverlayRoot`, ensuring the avatar dropdown is never occluded or clipped when any global overlay is open.
   - Updated `CasinoOverlayShell.KeepModalFocus` and solo top-bar navigation so the top bar remains interactive while overlays are open, and clicking `大厅` / `赌场` / `专注` automatically closes the overlay (with unsaved-draft protection) and switches cleanly.

2. **Macau Emerald & Dark-Gold VIP Lounge aesthetic unification**:
   - Replaced the cold blue-gray 3.1.0 palette (`#0A0D12` / `#131822` / `#1A202D` / `#212938`) in `Casino.uss` and vector widgets with the signature deep Macau emerald and warm champagne-gold palette (`#08120e` / `#0f1f18` / `#162b22` / `#1d372c` with warm brass borders), plus matching dark-emerald brass-bordered Toggle checkboxes.
   - Redesigned the main menu (`BuildLounge` & `CasinoLoungeArt`): full-bleed `Art/Lobby` background artwork with a cinematic deep-emerald vignette scrim, subtle Painter2D floating gold dust (respecting reduced animations), a translucent floating top bar, asymmetric editorial branding (`MACAU TABLE CLUB · 澳门雅局` + version + live profile/QM status bar), two emerald-glass mode cards (`单人畅玩` / `多人联机`) with clean typography and gold/jade CTAs, and a restrained bottom-right `退出游戏` button.

3. **Permanent solo data persistence (no restart reset)**:
   - `Session` now automatically restores `checkpoint.json` on startup, preserving solo QM balance, unclaimed table winnings across all 86 tables, and the latest **300** solo rounds. Fresh save directories still start at **10,000 QM**.
   - Removed the split `CanResumeSession` / `ResumeSavedSession` workflow, the misleading **清空记录** button, and outdated session-reset copy across Settings, Lobby, Exchange Modal, Net-Worth Chart, and Solo Records (`单机对局记录（永久自动保存）`, with JSON export preserved).

4. **Equal LAN interactive props & UI polish**:
   - Removed the guest lockout (`待房主授权`) and host-grant workflow (`GrantCatalogProp` / `PropGrants`). Both hosts and guests now use their own local `account.json` JinCan balance and owned props equally: free base props are open to all, permanent buyout props unlock permanently with JinCan for free reuse, and premium single-use consumables charge locally for single or ten-shot batches with automatic receipt-based refund if rejected.
   - Fixed prop tile lock-badge layout (`position: absolute` in the top-right corner inside a vertical flex tile) so icons never shift or collide.
   - Upgraded Treasure Pavilion's **奖池外观预览** from a plain `DropdownField` to rarity-grouped (`传说` / `史诗` / `稀有`) clickable thumbnail cards that update the large live preview stage immediately.
   - Polished **个人名片**: clarified **基础边框风格** vs **收藏室流光框**, upgraded the latest 30 LAN hands into structured cards with green/red net profit coloring, and replaced the nested `CasinoView` in solo records with direct shared rendering to eliminate tab-switch flicker.

## Save and LAN compatibility

- Existing `checkpoint.json` files (schema 1) load automatically on launch; solo round history is capped at the latest 300 entries to prevent unbounded JSON growth while lifetime solo totals remain in `Multiplayer/profile-*.json`.
- Existing `account.json` (schema 1 or 2), `achievements.json`, `preferences.json`, and `Multiplayer/profile-*.json` files remain fully compatible without migration loss.
- LAN uses PartyWire v5; use Casino 3.1.1 on all participating PCs so hosts and guests share the unified local-account prop flow.

## Automated checks

Windows 11 x64, Unity 6000.6.9f1, and .NET SDK 11.0.100.

- `Tools/TestCore.ps1` passed all **48 suites** (`CASINO_CORE_TESTS PASS: 48 suites.`), including updated `PartyV5InteractionAuthorization` tests verifying equal host/guest permanent buyouts, atomic 10-shot consumable charges, cooldown error receipts, and automatic refunds.
- `Tools/TestFloor.ps1` passed all **13 suites** (`CASINO_FLOOR_SMOKE PASS: 3.1.1 verified, 13 suites.`), verifying fresh 10,000 QM initialization, automatic solo balance/unclaimed-winnings/records persistence across restarts, the 300-round cap, and the Treasure Pavilion thumbnail preview strip.
- `Play-Casino.cmd -casino-smoke solo` passed in Unity Play Mode (`CASINO_LAUNCH_SMOKE PASS: 3.1.1`), verifying styled global overlays, dropdown layering above overlays, top-bar solo navigation auto-closing overlays, profile switching, settings, honors, 10 games on 86 tables, and 12 leak-free mode cycles.
- Unity built the Windows x64 Player (`Builds/Windows/Casino.exe`) and `Tools/BuildPortable.ps1` packaged the candidate portable EXE. Launching the candidate from an isolated directory containing only `Casino-Portable.exe` passed both `-casino-smoke menu` (1440×900) and `-casino-smoke solo` (1440×900, 840×900, and native borderless fullscreen).
- `Tools/LaunchDualLanTest.ps1 -Smoke` and `Tools/LaunchDualLanTest.ps1 -Smoke -Direct` both passed for host and guest processes against the candidate EXE via `-PortablePath`.
- Rendered screenshots (`main-menu`, `profile`, `lan-card`, `floor-window-mainconcourse`) were visually inspected to confirm Macau emerald-gold styling, overlay layering, checkbox styling, and prop lock-badge alignment.

## Manual checks

1. Open the avatar dropdown while any global overlay (`个人名片` / `商店` / `收藏室` / `成就馆` / `设置`) is open and verify it floats cleanly above the overlay and switches tabs smoothly.
2. Play a few solo rounds, close and relaunch the game, and confirm QM balance, net-worth chart, and recent solo records are automatically preserved.
3. On two LAN PCs, test guest-side permanent buyout props and single/10-shot premium consumables using the guest's own JinCan balance, including insufficient-balance jump to the Store Recharge overlay.

## Local artifacts

- `Casino-3.1.1-Windows-x64.exe` and the project-root `Casino-Portable.exe` share SHA-256 `674bbd4290b7c444cecc7ffe55fec80cda8debf60ec65d3afad3d4ba4d6297a7`.
- `Casino-3.1.1-source.zip` contains the tagged `v3.1.1` Unity project at the archive root.
- The 3.1.0 archive remains untouched in [Versions/3.1.0/](../3.1.0/README.md) (`Casino-3.1.0-Windows-x64.exe` SHA-256 `d9c63cf3b37d505dd59a4f4264b9cf145c73f26f84457f87824d805bd503d219`).
