# Casino · 澳门雅局

Casino is a 2D, Chinese-language Unity simulation of a Macau-style casino floor. It uses virtual QM chips and runs offline. The in-game shop simulates purchases at USD 0.00.

**Current version** 2.0.2 · **Unity** 6000.6.9f1 · **Desktop build** Windows x64

## Download and play

**[Download Casino 2.0.2 for Windows x64](https://github.com/howtocreat/Casino/releases/download/v2.0.2/Casino-2.0.2-Windows-x64-Portable.exe)**

Double-click the downloaded EXE to open the game. It runs as a single portable file and comes with the Unity runtime. Pick a table in the lobby to start with 10,000 virtual QM chips. [Version 2.0.2 release notes](https://github.com/howtocreat/Casino/releases/tag/v2.0.2)

![Macau Table Club lobby artwork from Casino](Assets/Casino/Resources/Art/Lobby.png)

## Build from source

1. Install Unity **6000.6.9f1** through Unity Hub and open this repository's root folder as a project.
2. In the Unity editor, select **Casino → Play Lobby**. On Windows, double-clicking **Play-Casino.cmd** from the project root also opens the lobby in Play Mode. Set **UNITY_EDITOR_PATH** if Unity is installed in a custom location.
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

## Tests

Run these from the project root. Core tests require the .NET 11 SDK and run independently of Unity. Close the Unity editor for this project before running the floor smoke test.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestCore.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\TestFloor.ps1
```

The floor smoke test writes to **Logs/floor-smoke.log**. It exercises the lobby, floor simulation, table settlement, animations, achievements, and display settings.

## Project layout

- **Assets/Casino/Scripts/Core/** contains the engine-independent rules, odds, AI decisions, settlement, and simulation.
- **Assets/Casino/Scripts/** contains Unity UI Toolkit views, graphics, sound, persistence, and controllers.
- **Tests/Casino.Core.Tests/** contains the standalone rules and simulation tests.
- **Tools/** contains the Windows packager and test entry points.
- **Versions/** records release notes and local artifact names. Version tags contain the available Git source history. See the [maintenance conventions](AGENTS.md).

## Licensing

The repository has no project-wide license. The bundled Noto Sans CJK SC font carries its original [SIL Open Font License](Assets/Casino/Resources/Fonts/OFL.txt).
