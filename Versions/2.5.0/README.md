# Casino 2.5.0 · Phase 3

This update completes Phase 3 on top of `2.4.1`, refactoring the single-player Lobby and the 86-table Casino Floor UI for crisp readability, clear Macau-style information hierarchy, and responsive layout across `1440×900`, native borderless fullscreen, and narrow screens — without altering any gameplay rules or payout odds.

## User-Visible Changes

- **Compact Solo Lobby & 4-Category Game Filtering (`CasinoView.cs`, `CasinoFloorControl.cs`, `Casino.uss`)**:
  - Streamlined the Lobby Hero banner into a compact horizontal luxury layout (`min-height: 132px`) with primary **快速进入赌场** and one-click **快捷领礼金 (+777)** actions alongside an integrated translucent **礼券兑换** dock, bringing the main game grid directly into the first `1440×900` viewport.
  - Added Macau classic category filter tabs for all 10 games: **全部 (10)** · **扑克牌类 (5)**（德州扑克、百家乐、二十一点、加勒比扑克、娱乐场之战）· **骰轮传统 (4)**（单零轮盘、骰宝、花旗骰、番摊）· **电子机台 (1)**（经典老虎机）.
  - Redesigned game cards with category & live table/patron pills, high-contrast minimum/stakes footers, non-nested click targets (card body browses tables in the Casino Floor; **一键入座 ›** seats immediately at the best eligible table via `QuickSeatGame`).
- **86-Table Casino Floor Clarity Refactor (`FloorBlueprint.cs`, `CasinoFloorView.cs`, `Casino.uss`)**:
  - **Default 4-Hall Zoomed View**: Added top hall tabs (**主厅综合区 (28)**, **贵宾扑克厅 (10)**, **传统骰轮厅 (28)**, **电子机台廊 (20)**) plus a **全场总览 (86)** toggle. In zoomed single-hall mode, each table node expands to ~2.5–3×+ area with sharp typography showing table number, short game label, minimum bet / blinds, live occupancy (`3/5`), and color-coded status badges (**下注中** / **开牌中** / **待领赢款** / **空席**).
  - **One-Click Blueprint / List View Toggle**: Added a high-readability **列表视图** displaying filtered tables as clear horizontal rows (full table name, game & hall, limits/blinds, occupancy & queue badges, real-time status pill, and **旁观 / 一键入座** buttons).
  - **Filter Toolbar**: Supports filtering by any of the 10 games plus **仅看有空位** and **仅看活跃桌** quick toggles, live match count (`显示 X / 86 桌`), and **重置筛选**.
  - **Fixed Large-Font Right Inspector Panel**: Hovering any table node or list row previews it immediately (`悬停预览 · 点击桌台锁定`) and clicking locks it; displays full table name, stakes/seats/rounds metric cards, prominent **立即入座 / 预约下一局入座 / 领取赢款并入座** CTA, seated AI patrons with personality badges and live bankroll/chips, concise trend summary + Macau roadmaps, live table scene, and recent log.
  - **Decluttered Full Overview Mode**: Strips dense sub-text in **全场总览** down to high-contrast short codes, zone-tinted color blocks, status borders, unclaimed-winnings beacons, and bottom seat dots; clicking a zone header zooms directly into that hall.
- **Responsive Layout & Interaction Polish**:
  - Verified clean responsive breakpoints across `1440×900`, high-DPI native borderless fullscreen (`ScaleWithScreenSize 1440×900 Expand`), `.narrow` (`<1050px`), `.small` (`<760px`), and `.phone-width` (`<480px`), with `PickingMode.Ignore` on decorative labels inside buttons to prevent hover flicker or event penetration.

## Save & Run Notes

- Save formats (`account.json`, `achievements.json`, `preferences.json`, session checkpoints, and `Multiplayer/` profiles) are unchanged from `2.4.1`. Single-player QM coins reset to `10,000` on each launch while JinCan, cosmetics, and honors persist.
- Source snapshot archive: `Versions/2.5.0/Casino-2.5.0-source.zip`. Extract and open in Unity **6000.6.9f1** or launch via `Play-Casino.cmd`.

## Verification

- **Windows · .NET SDK**: `Tools/TestCore.ps1` passed all **33 / 33** `Casino.Core` suites (including updated `ClubFloorBlueprintPersonasAndWealthStanding` verifying the 4 Macau halls and 86-table placement integrity).
- **Unity 6000.6.9f1 (batchmode)**: `Tools/TestFloor.ps1` passed all **12 / 12** `FloorSmoke` suites, including the new `TestV250LobbyAndFloorClarityRefactor` suite verifying compact Lobby hero & 4-category filtering (10/5/4/1), `QuickSeatGame`, default 4-hall zoomed Floor view, hall switching, decluttered Full Overview mode, Blueprint / List view switching, game + open-seat + active-table filters, right-panel hover preview vs locked selection, seated AI bankroll display, and trend summaries, with zero new USS import warnings.
- **Pending**: Rebuilding and packaging a standalone Windows x64 `Casino-Portable.exe` for `2.5.0` and interactive visual inspection across desktop fullscreen and narrow window resizing remain pending (no `git push` performed).
