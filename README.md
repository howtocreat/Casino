# Casino · 澳门雅局

Casino is a 2D, Chinese-language Unity simulation of a Macau-style casino floor. Play the full casino offline or host a 2–8 player Texas Hold'em match on your local network. Casino uses virtual QM chips, and the in-game shop simulates purchases at USD 0.00.

**Current version** 2.1.0 · **Unity** 6000.6.9f1 · **Desktop build** Windows x64

## Download and play

Open the project-root **Casino-Portable.exe** to start the local 2.1.0 build. The main menu opens single-player, LAN multiplayer, player profiles, achievements, and settings. Single-player starts with 10,000 virtual QM chips and can restore an existing checkpoint from the casino lobby.

The previous public portable build is available from the [2.0.2 GitHub release](https://github.com/howtocreat/Casino/releases/tag/v2.0.2).

![Macau Table Club lobby artwork from Casino](Assets/Casino/Resources/Art/Lobby.png)

## Build from source

1. Install Unity **6000.6.9f1** through Unity Hub and open this repository's root folder as a project.
2. In the Unity editor, select **Casino → Play Lobby**. On Windows, double-clicking **Play-Casino.cmd** from the project root opens the same scene in Play Mode. Select **单人畅玩** on the main menu to enter the casino. Set **UNITY_EDITOR_PATH** if Unity is installed in a custom location.
3. For a standalone Windows build, select **Casino → Build Windows x64**. The player is written to **Builds/Windows/**. Use the command below to package it as a single executable.

```powershell
New-Item -ItemType Directory -Force .\Logs\ReleaseCheck
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\BuildPortable.ps1 -OutputPath Logs\ReleaseCheck\Casino-Portable.exe
```

To test the packaged build, copy **Casino-Portable.exe** into an empty folder and run it. The first launch extracts Unity's runtime to a local cache. For a new release, archive the verified executable and source snapshot under **Versions/<version>/** before replacing the project-root executable. The editor launcher writes its log to **Logs/play-casino.log**.

Windows executables, Android test APKs, and local archive ZIPs are stored outside Git. The 2.0.2 Android test build was packaged in landscape mode for ARM64 phones running Android 8.0 or newer. Its APK signature was verified. Device launch remains untested.

## Gameplay

- Explore **86 tables and machines with 346 seats** across four areas on a live, interactive floor map. The simulation starts with 30 AI patrons and supports up to 519.
- Play baccarat, European roulette, blackjack, sic bo, fan-tan, craps, Caribbean stud, casino war, three-reel slots, and no-limit Texas Hold'em. The game includes optional odds and strategy hints.
- Follow staged reveals, animated chips, procedural audio, and Macau baccarat roadmaps. Enable reduced animations to reveal results immediately.
- Browse 32 achievements, monitor the floor's wealth rankings, and adjust the patron population. New sessions start with 10,000 QM. A saved checkpoint can restore the previous session, and achievement progress is stored separately.

Version 2.0.2 restores proportional UI scaling and native borderless fullscreen on Windows. Use **Alt + Enter** or the in-game fullscreen toggle. See the [2.0.2 release notes](Versions/2.0.2/README.md), [version index](Versions/README.md), and [gameplay rules in Chinese](Docs/GAMEPLAY.md).

On Windows, preferences, checkpoints, achievement progress, and exported records are stored under **%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino**.

## LAN Texas Hold'em

1. On the host, select **多人联机 → 创建德州房间**, configure the buy-in, blinds, optional blind increases, planned hands, and action timer, then apply the settings.
2. Players on the same IPv4 network can join from **附近的德州扑克房间**. If discovery is unavailable, enter the host's IPv4 address and the TCP port shown in the room. The default port is **27777/TCP**, and room discovery uses **27778/UDP**.
3. Each player selects **我已准备**. The host starts the hand and deals the next hand after each result. A match ends at the planned hand count or when one player holds every chip. A busted player keeps their seat and can watch the rest of the match.

Use **个人名片** to switch among four slots and customize a nickname, badge, frame, and unlocked achievement title. For multiple windows on one Windows PC, launch each with a different slot:

```powershell
.\Casino-Portable.exe -profile 1
.\Casino-Portable.exe -profile 2
```

The launcher accepts slots **1–8**. The solo save path is shared as before, and each multiplayer slot has a separate file under **Multiplayer/**. Multiplayer statistics are hidden by default. When enabled, other players in the room can view career totals and rates. The last 30 hand records remain available to their owner.

## Tests

Run these from the project root. Core tests require the .NET 11 SDK and run independently of Unity. Close the Unity editor for this project before running the floor smoke test.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestCore.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestFloor.ps1
```

The core suites include physical chip allocation, change-making, tournament levels, short blinds, eight-player side pots, visibility, profile persistence, and complete LoopbackTransport matches for every table size. The floor smoke test writes to **Logs/floor-smoke.log** and exercises the casino, table settlement, animations, achievements, and display settings. Run `Play-Casino.cmd -casino-smoke solo` to verify startup and main-menu navigation with an isolated test save.

## Project layout

- **Assets/Casino/Scripts/Core/** contains the engine-independent rules, odds, AI decisions, settlement, and simulation.
- **Assets/Casino/Scripts/Core/Multiplayer/** contains the authoritative party, physical stacks, protocol, LAN discovery, and transport implementations.
- **Assets/Casino/Scripts/** contains Unity UI Toolkit views, graphics, sound, persistence, and controllers.
- **Tests/Casino.Core.Tests/** contains the standalone rules and simulation tests.
- **Tools/** contains the Windows packager and test entry points.
- **Versions/** records release notes and local artifact names. Version tags contain the available Git source history. See the [maintenance conventions](AGENTS.md).

## Licensing

The repository has no project-wide license. The bundled Noto Sans CJK SC font carries its original [SIL Open Font License](Assets/Casino/Resources/Fonts/OFL.txt).
