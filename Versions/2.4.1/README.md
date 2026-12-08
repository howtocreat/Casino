# Casino 2.4.1 · Phase 2B

This update completes Phase 2B on top of `2.4.0`, connecting the Unity UI Toolkit frontend, vector graphics, and procedural audio directly to the `Casino.Core` permanent JinCan ledger, cosmetic catalog, and Treasure draw engine.

## User-Visible Changes

- **Dual-currency top bar & quick exchange modal (`CasinoView.cs`, `CasinoMenu.cs`)**:
  - Top-right bar displays side-by-side currency capsules: `✦ 金灿 [余额] [+]` (jumps directly to Store **金灿充值**) and `◈ QM 币 [余额] [+]` (opens the modal **金灿兑换 QM 币** dialog with fixed `1 金灿 = 10 QM 币` rate, `10 / 50 / 100 / 500` presets, custom positive integer input, and live arrival preview).
  - Confirming an exchange with insufficient JinCan automatically closes the modal and jumps to Store **金灿充值** with a clear notice.
  - Main menu also displays the permanent JinCan capsule and adds direct top-level links to **收藏室** and **商店**.
  - Solo and LAN achievement unlock toasts and Hall of Honors cards display the awarded `✦ +XX 金灿` reward.
- **Upgraded 3-tab Store (`CasinoShopView.cs`, `CasinoEconomy.cs`)**:
  - **金灿充值**: Retains the USD 0.00 simulated checkout flow and `JC-SIM-XXXX` order receipt while converting all 7 packs to permanent JinCan top-ups (`JincanShop.Packs`).
  - **精品直售**: Category-filterable showcase of all direct-sale cosmetics (card backs, table theme, chip styles, card faces, luminous avatar frames, LAN effects, and BGM vinyl tracks) with live `Painter2D` thumbnails, pricing, owned/equipped status, and one-click buy/equip (auto-redirects to **金灿充值** when JinCan is insufficient).
  - **藏宝阁祈愿**: Live vector preview of the 3 Legendary and 1 Epic table themes, transparent probability disclosure (`TreasureEngine.BaseOdds`), 10-pull hard-pity progress bar (`距必得传说还差 X 抽`), single (60 JinCan) and five-pull (270 JinCan) draws, staggered reveal respecting Compact Animations, duplicate JinCan conversion display (`+120` / `+45`), and insufficient-JinCan auto-redirect.
- **Top-level Collection Hall (`CasinoCollectionView.cs`)**:
  - Reachable from both the main menu and solo top bar, organized into 7 category tabs (`卡背皮肤`, `牌局背景`, `筹码外观`, `牌面风格`, `头像框`, `互动特效`, `大堂唱片`).
  - Displays all 25 cosmetics with owned items highlighted for one-click equip (`使用中`) and unowned items in dark-gold locked state with source labels and direct **前往商店 / 前往祈愿** jump buttons.
  - Features a large real-time preview stage supporting live vector rendering, interactive party effect demonstrations, and BGM track auditioning.
- **Full-game `Painter2D` vector skins & 3 procedural Macau jazz BGM tracks**:
  - `VectorPlayingCard`: Full vector artwork for 4 card backs (`雅局绛红`, `翡翠莲印`, `葡京金殿`, `海丝青花`) and 3 card face styles (`经典象牙`, `专业四色牌`, `黑金尊享`), shared across all single-player card games and LAN Texas Hold'em (`CasinoRoomMenu.cs`).
  - Single-player `.table-stage` (`CasinoTableFeltArt`) and LAN `PartyFelt`: All 5 table themes (`传统翠绿呢绒`, `青玉茶轩`, `金殿夜宴`, `琉璃幻海`, `黑金贵宾厅`) with ornate felt motifs and restrained shimmer sweeps on Legendary themes (static when Compact Animations is enabled).
  - Single-player `CasinoChipGraphic` and LAN `PartyChipColumn`: All 4 chip styles (`经典陶瓷`, `剔透水晶`, `黑金曜石`, `翡翠玉牌`).
  - `CasinoAvatar` & `PartyMotion`: Luminous limited avatar frames (`限定流光·灯海`, `限定流光·月珠`) and LAN celebration effects (`金龙贺岁`, `香槟雨`).
  - `CasinoAudio`: 3 distinct original procedural Macau jazz compositions (`葡京雅韵`, `路氹夜色`, `南湾爵士`) with cached clips and smooth crossfade track switching.

## Save & Run Notes

- Single-player QM coins continue to reset to `10,000` on each launch; permanent JinCan balance, owned/equipped cosmetics, Treasure pity counter, and claimed honor rewards persist in `account.json` at the save root (`%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino`).
- Source snapshot archive: `Versions/2.4.1/Casino-2.4.1-source.zip`. Extract and open in Unity **6000.6.9f1** or launch via `Play-Casino.cmd`.

## Verification

- **Windows · .NET SDK 11.0.100**: `Tools/TestCore.ps1` passed all **33 / 33** `Casino.Core` suites (including all 8 economy, cosmetic, honor-reward, and Treasure suites).
- **Unity 6000.6.9f1 (batchmode)**: `Tools/TestFloor.ps1` passed all **11 / 11** `FloorSmoke` suites, including the new `TestV241DualCurrencyShopCollectionAndCosmetics` suite verifying dual-currency capsules, 1:10 modal exchange, insufficient-JinCan auto-redirect (exchange, direct sale, and Treasure), USD 0.00 JinCan recharge, direct-sale purchases, Treasure single & five-pull draws, Collection Hall 7-tab rendering and live equip propagation, restart persistence (`account.json` vs solo QM 10,000 reset), honor toast `+XX 金灿` display, and all 3 procedural Macau jazz BGM tracks.
- **Pending**: Rebuilding and packaging a standalone Windows x64 `Casino-Portable.exe` for `2.4.1` and running interactive visual Play Mode / Dual-LAN manual checks remain pending per Phase 2B scope (no `git push` performed).
