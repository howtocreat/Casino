# Casino 3.1.1

Casino is a 2D, Chinese-language simulation of a Macau-style casino. Play **Texas Hold'em with 2–8 players over LAN** or explore **10 casino games across 86 tables and machines** in single-player. QM chips and JinCan are virtual currencies. The in-game shop simulates purchases at USD 0.00.

**Latest release** 3.1.1 · **Platform** Windows x64 · **Unity** 6000.6.9f1

See the [3.1.1 release notes](Versions/3.1.1/README.md), [3.1.0 release notes](Versions/3.1.0/README.md), and the [3.0.0 local build record](Versions/3.0.0/README.md).

## Download and play

[**Download Casino 3.1.1 for Windows x64**](https://github.com/howtocreat/Casino/releases/download/v3.1.1/Casino-3.1.1-Windows-x64.exe) · [GitHub release notes](https://github.com/howtocreat/Casino/releases/tag/v3.1.1) · [Usage and rights](USAGE.md)

Double-click the downloaded EXE. The portable package includes the game runtime and prepares it automatically on first launch. Select **单人畅玩** to enter the solo casino or follow the steps below to join a friend.

## Windows gameplay screenshots

Captured in v3.1.1 with fresh test profiles. The Hold’em images show two local Windows players connected over loopback.

![The Macau Table Club lobby with solo and LAN play options](Docs/screenshots/casino-macau-lobby.webp)

| Solo casino floor and table browser | LAN Texas Hold’em table |
| --- | --- |
| ![Solo casino floor and table browser](Docs/screenshots/casino-floor.webp) | ![LAN Texas Hold’em table](Docs/screenshots/casino-lan-holdem.webp) |

![End-of-match results and chip history](Docs/screenshots/casino-lan-showdown.webp)

## LAN quick start

1. **Connect to the same local network.** Run the same Casino build on every PC. Wi-Fi and Ethernet can share the same router.
2. **Host a room.** Select **多人联机 → 创建德州房间** and leave the room open while players join.
3. **Join a room.** On each guest PC, open **多人联机** and choose the host's room under **附近的德州扑克房间**. If discovery does not list it, enter the host's LAN IPv4 address and the port shown in the room under **手动直连**, for example `192.168.1.20:27777`, then select **加入房间**.
4. **Start the match.** Everyone selects **我已准备**, then the host selects **开始第一手**.

Players on separate networks need a shared virtual LAN. See [LAN table settings and rules](#lan-texas-holdem) for blinds, turn timers, and match extensions.

![Macau Table Club lobby artwork from Casino](Assets/Casino/Resources/Art/Lobby.png)

## Build from source

1. Install Unity **6000.6.9f1** through Unity Hub and open this repository's root folder as a project.
2. In the Unity editor, select **Casino → Play Lobby**. On Windows, double-clicking **Play-Casino.cmd** from the project root opens the same scene in Play Mode. Select **单人畅玩** on the main menu to enter the casino. Set **UNITY_EDITOR_PATH** if Unity is installed in a custom location.
3. For a standalone Windows build, select **Casino → Build Windows x64**. The player is written to **Builds/Windows/**. Use the command below to package it as a single executable.

```powershell
New-Item -ItemType Directory -Force .\Logs\ReleaseCheck
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\BuildPortable.ps1 -OutputPath Logs\ReleaseCheck\Casino-Portable.exe
```

To run an existing local build, open the project-root **Casino-Portable.exe**. To test a new package, copy it into an empty folder and run it. The first launch extracts Unity's runtime to a local cache. For a new release, archive the verified executable and source snapshot under **Versions/<version>/** before replacing the project-root executable. The editor launcher writes its log to **Logs/play-casino.log**.

Windows executables, Android test APKs, and local archive ZIPs are stored outside Git. The 2.0.2 Android test build was packaged in landscape mode for ARM64 phones running Android 8.0 or newer. Its APK signature was verified. Device launch remains untested.

## Gameplay

- Choose a game and take a seat from the solo lobby. Explore **86 tables and machines with 346 seats** across 主厅综合区, 贵宾扑克厅, 传统骰轮厅, and 电子机台廊. Switch between the hall maps, full-floor overview, and table list. Use the table inspector to preview seats, AI bankrolls and personas, and recent trends. The simulation starts with 30 AI patrons and supports up to 519.
- Play baccarat, European roulette, blackjack, sic bo, fan-tan, craps, Caribbean stud, casino war, three-reel slots, and no-limit Texas Hold'em. The game includes optional odds and strategy hints.
- Follow staged reveals, animated chips, and Macau baccarat roadmaps. Choose from three original procedural Macau jazz tracks (葡京雅韵, 路氹夜色, 南湾爵士) and adjust master, BGM, and SFX volume separately. Enable reduced animations for immediate reveals.
- Browse 32 solo honors and nine LAN honors by 青铜, 白银, 鎏金, or 黑金. Preview and equip cosmetics across seven slots in the Collection Hall. Equip **专业四色牌** there to use four-color card faces. Selecting the equipped BGM track ends an audition and disables its preview button. Use the shared avatar dropdown to open your profile, settings, honors, collection, or shop over the current view.
- Open **个人名片 → 单机战绩** for your current profile's career, the permanent solo QM chart, recent 300-round ledger, and JSON export. The chart starts from the 10,000 QM baseline and adds the net result of each settled round. It excludes gift credits and JinCan exchanges. The **专注** page shares the chart. Select a patron on the wealth leaderboard or roster to see their current table and join or watch it.
- At a solo table, press **Space** to play, repeat the previous bet on a communal table, or start the next Hold'em hand when available. Press **Esc** to remove the latest uncommitted chip. If your QM is below the table minimum, use **快捷领礼金** or **金灿兑换 QM** in the betting area.

Use **Alt + Enter** or the in-game fullscreen toggle to enter native borderless fullscreen on Windows. See the [version index](Versions/README.md) and [gameplay rules in Chinese](Docs/GAMEPLAY.md).

## Wallet and saves

On Windows, preferences, checkpoints, achievement progress, and exported records are stored under **%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino**.

First-time solo launches start with **10,000 QM**, and your solo QM balance, unclaimed table winnings, and latest **300** solo rounds are saved and restored automatically across restarts. Exchange **1 JinCan for 10 QM** using the top-right QM `+` button. **商店 → 金灿充值** offers **一键快捷到账** with a simulated receipt at **USD 0.00**. Select an item in **精品直售** to preview, buy, or equip it. In **藏宝阁祈愿**, browse the pool via rarity-grouped thumbnail cards and choose single, five, or ten pulls. Legendary odds rise from pull 45 and guarantee a Legendary by pull 60. An Epic or better arrives within ten pulls. Set a Legendary wish, redeem Starlight, and review the latest 50 rewards.

The separate **account.json** ledger keeps your JinCan, owned and equipped cosmetics, draw guarantee progress, and honor reward receipts between sessions. A progress reset clears solo and LAN honors and preserves those receipts. See the [account and economy reference](Docs/ACCOUNT-ECONOMY.md).

## LAN Texas Hold'em

- The host configures the buy-in, blinds, optional blind increases, planned hands, action timer, and next-hand cadence (`5 秒（默认）` / `8 秒` / `手动`). Chip inputs accept positive integers such as `1375` and `1,000,000`. Room connections default to **27777/TCP**, and discovery uses **27778/UDP**.
- The preparation room shows its room ID and a **一键复制直连地址** button. At the table, press **F** to fold, **C** to check or call, and **R** to focus a legal raise. Between hands, select **下一手** or press **Space** to confirm. These shortcuts pause while editing text. Unanimous confirmation deals immediately, and timed rooms also deal when the countdown ends. Open **上一手** to review the latest settled board, key actions, and payouts.
- Select another player's avatar for 12 interaction props and the room-scoped **屏蔽此玩家动效** toggle. Switch between **单发 ×1** and **10 连发 ×10**. Hosts and guests use their own local **account.json** JinCan balance and owned props equally: base props are free, permanent buyout props unlock once with JinCan for free reuse, and premium consumables spend JinCan directly per single or ten-shot batch (with automatic refund if a send is rejected). Reduced animations display one instant badge per batch.
- Open the chat drawer with **T** or the handle. Type a message of up to 80 characters and press **Enter** to send. The drawer also includes quick phrases, blind and pot updates, and unread counts. Seat chat bubbles can be turned off in LAN settings. Free-text chat has its own 1.2-second cooldown, and props and quick phrases share a two-second cooldown. Custom image avatars and room-enabled cosmetics synchronize across seats.
- When the planned hands end or only one eligible stack remains, the standings show each player's final stack and net result. Hover over the chip history chart to inspect all stacks for one hand and click to pin that hand. **发起加赛 +3 局** opens a 15-second vote. Every seated, connected player with chips must agree, and at least two must remain eligible. A player who declines can select **离座观战** and keep their existing stack frozen for the match. The next hand carries forward the stack values, dealer rotation, and blind schedule. **返回房间准备厅** recalls everyone to the same room and lets the host set up a fresh match. When one player holds every chip, the room can start a fresh match.
- Join a match underway as a spectator. Spectators can view the public state and use chat and interactions. They can take an open seat when the room returns to preparation. Rejoin the same room from the same running client and profile to reclaim a disconnected seat and restore the match's stack history.

At the table, hover over a physical chip column for denomination and count. When raising is legal, a chip click adds its denomination to the current raise target. The pot presets calculate the increment from the pot after calling. The slider and amount field fine-tune the target, and **加注到** submits it.

### Two windows on one Windows PC

From the project root, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\LaunchDualLanTest.ps1
```

The script uses the root portable executable, or builds and packages it when the file is missing. It places profile **1** on the left and profile **2** on the right. Create a room on the left and join it on the right through discovery or **127.0.0.1:27777**. Use the port displayed by the host if it differs. Use **个人名片** to change your nickname, badge, frame, title, and career visibility. For other slots, launch the executable with a distinct slot in each process:

```powershell
.\Casino-Portable.exe -profile 1
.\Casino-Portable.exe -profile 2
```

The launcher accepts slots **1–8**. Each slot has its own solo and LAN careers, last 30 LAN hands, and **联机雅局** medals under **Multiplayer/**. Use **公开联机战绩** and **公开单机战绩** in your name card or LAN settings to share each career independently. In a room, you can change privacy and cosmetics. Slot switching is available after you leave. Existing profiles retain their LAN visibility setting and start with empty, private solo stats. Recent hand records go only to the player who played the hand. The host deals and settles each hand and sends each seat its own view. LAN play uses plain TCP and UDP discovery on a trusted private network. Use 3.1.1 on every PC for protocol v5.

## Tests

Run these from the project root. Core tests require the .NET 11 SDK and run independently of Unity. Close the Unity editor for this project before running the floor smoke test.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestCore.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestFloor.ps1
```

The core suites cover game rules, chip conservation, privacy, equal local-account prop purchases and receipts, cosmetic broadcasts, spectators, paginated reconnect history, showdown, and account migrations. The floor smoke test writes to **Logs/floor-smoke.log**. Use `Play-Casino.cmd -casino-smoke solo` for the Unity Play Mode regression. Run `Tools/LaunchDualLanTest.ps1 -Smoke` for a two-process Windows match or add `-Direct` for a direct IPv4 join. Pass `-PortablePath` to test a candidate package before promoting it. Both LAN runs check closing a guest during their turn and reusing the room port. Launch checks use isolated saves under **Logs/**.

## Project layout

- **Assets/Casino/Scripts/Core/** contains the engine-independent rules, odds, AI decisions, settlement, and simulation.
- **Assets/Casino/Scripts/Core/Multiplayer/** contains the authoritative party, physical stacks, protocol, LAN discovery, and transport implementations.
- **Assets/Casino/Scripts/** contains Unity UI Toolkit views, graphics, sound, persistence, and controllers.
- **Tests/Casino.Core.Tests/** contains the standalone rules and simulation tests.
- **Tools/** contains the Windows packager and test entry points.
- **Versions/** records release notes and local artifact names. Version tags contain the available Git source history. See the [maintenance conventions](AGENTS.md).

## Licensing

The official Windows builds listed in [Usage and rights](USAGE.md) may be downloaded and run for personal, non-commercial use. The source is available for inspection and reference. The bundled Noto Sans CJK SC font follows the [SIL Open Font License 1.1](Assets/Casino/Resources/Fonts/OFL.txt).
