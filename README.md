# Casino

Casino is a 2D, Chinese-language simulation of a Macau-style casino. **Play Texas Hold'em with 2–8 players over LAN**, or explore the full casino in single-player. Casino uses virtual QM chips, and the in-game shop simulates purchases at USD 0.00.

**Current version** 2.2.1 · **Unity** 6000.6.9f1 · **Desktop build** Windows x64

## Download and play

[**Download Casino 2.2.1 for Windows x64**](https://github.com/howtocreat/Casino/releases/download/v2.2.1/Casino-2.2.1-Windows-x64.exe) · [Release notes](https://github.com/howtocreat/Casino/releases/tag/v2.2.1) · [Usage and rights](USAGE.md)

Double-click the downloaded EXE. The portable package includes the game runtime and prepares it automatically on first launch. Select **单人畅玩** to enter the solo casino or follow the steps below to join a friend.

## LAN quick start

1. **Connect to the same local network.** Run **Casino 2.2.1** on every PC. Wi-Fi and Ethernet can share the same router.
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

- Explore **86 tables and machines with 346 seats** across four areas on a live, interactive floor map. The simulation starts with 30 AI patrons and supports up to 519.
- Play baccarat, European roulette, blackjack, sic bo, fan-tan, craps, Caribbean stud, casino war, three-reel slots, and no-limit Texas Hold'em. The game includes optional odds and strategy hints.
- Follow staged reveals, animated chips, procedural audio, and Macau baccarat roadmaps. Enable reduced animations to reveal results immediately.
- Browse 32 single-player honors and nine LAN honors, monitor the floor's wealth rankings, and adjust the patron population. New solo sessions start with 10,000 QM and can restore a saved checkpoint.

Version 2.0.2 restores proportional UI scaling and native borderless fullscreen on Windows. Use **Alt + Enter** or the in-game fullscreen toggle. See the [2.0.2 release notes](Versions/2.0.2/README.md), [version index](Versions/README.md), and [gameplay rules in Chinese](Docs/GAMEPLAY.md).

On Windows, preferences, checkpoints, achievement progress, and exported records are stored under **%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino**.

## LAN Texas Hold'em

- The host configures the buy-in, blinds, optional blind increases, planned hands, and action timer. Chip inputs accept positive integers such as `1375` and `1,000,000`. Room connections default to **27777/TCP**, and discovery uses **27778/UDP**.
- The host deals each subsequent hand. Click an avatar for that player's name card and six free props. Eight quick phrases are available at the table, including from spectator seats. Props and phrases share a two-second cooldown. **屏蔽整蛊动效** in settings keeps egg, ice-water, and fan interactions as silent text.
- When the planned hands end or only one eligible stack remains, the standings show each player's final stack and net result. **发起加赛 +3 局** opens a 15-second vote. Every seated, connected player with chips must agree, and at least two must remain eligible. A player who declines can select **离座观战** and keep their existing stack frozen for the match. The next hand carries forward the stack values, dealer rotation, and blind schedule. **返回房间准备厅** recalls everyone to the same room and lets the host set up a fresh match. When one player holds every chip, the room can start a fresh match.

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

The launcher accepts slots **1–8**. Each slot has its own career, last 30 hands, and **联机雅局** medals under **Multiplayer/**. Career stats are hidden by default. A public name card displays career totals, rates, and the equipped medal. Recent hand records go only to the player who played the hand. The host deals and settles each hand and sends each seat its own view. LAN play uses plain TCP and UDP discovery and assumes a trusted private network and host. Existing 2.1.0 and 2.2.0 profiles load directly. Use 2.2.1 for both the host and guests because the LAN protocol changed.

## Tests

Run these from the project root. Core tests require the .NET 11 SDK and run independently of Unity. Close the Unity editor for this project before running the floor smoke test.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestCore.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestFloor.ps1
```

The core suites cover chip conservation, eight-player side pots, per-recipient wire privacy, transport deadlines, spectator interactions and cooldown, vote expiry and repeated extensions, blind continuity, room reset, and per-profile medals. The floor smoke test writes to **Logs/floor-smoke.log**. Run `Play-Casino.cmd -casino-smoke solo` to verify Unity Play Mode. Run `Tools/LaunchDualLanTest.ps1 -Smoke` for an automated match between two Windows processes using profiles 1 and 2. Add `-Direct` to exercise IPv4 loopback instead of discovery. Both runs check closing a guest during their turn and reusing the room port. Automated launch checks use isolated saves under **Logs/**.

## Project layout

- **Assets/Casino/Scripts/Core/** contains the engine-independent rules, odds, AI decisions, settlement, and simulation.
- **Assets/Casino/Scripts/Core/Multiplayer/** contains the authoritative party, physical stacks, protocol, LAN discovery, and transport implementations.
- **Assets/Casino/Scripts/** contains Unity UI Toolkit views, graphics, sound, persistence, and controllers.
- **Tests/Casino.Core.Tests/** contains the standalone rules and simulation tests.
- **Tools/** contains the Windows packager and test entry points.
- **Versions/** records release notes and local artifact names. Version tags contain the available Git source history. See the [maintenance conventions](AGENTS.md).

## Licensing

The official Windows builds listed in [Usage and rights](USAGE.md) may be downloaded and run for personal, non-commercial use. The source is available for inspection and reference. The bundled Noto Sans CJK SC font follows the [SIL Open Font License 1.1](Assets/Casino/Resources/Fonts/OFL.txt).
