# Casino 2.1.0

The Macau Table Club main menu opens the single-player casino, LAN multiplayer, player profiles, honors, and settings. The single-player casino retains all ten games, 86 tables and machines, the simulated shop, and checkpoint recovery.

- Play 2–8 player, zero-rake Texas Hold'em on a local IPv4 network. Join from the automatically discovered rooms or enter the host's IP and port.
- Set starting stacks, starting blinds, fixed or escalating blinds, planned hands, and the action timer. The host can remove a player in the waiting room and deals the next hand after each result.
- Stacks contain individually counted denominations from 1 to 25,000. The table makes exact change automatically and settles main and side pots independently.
- Choose one of 12 vector badges and four frames, equip an unlocked achievement title, and choose whether to publish your career summary in a room. The latest 30 hand records stay local to your own profile.

## Saves and launch

No migration is required for solo preferences, checkpoints, or achievements. The multiplayer profiles use separate JSON files under `Multiplayer/` in the Unity save directory. The profile screen exposes slots 1–4. To run several local Windows windows, pass `-profile <1..8>` with a different slot per process.

Start `Casino-Portable.exe` on Windows x64. For Unity 6000.6.9f1, run `Play-Casino.cmd` or select **Casino → Play Lobby**, then choose a mode from the main menu. A LAN host uses TCP port 27777 by default and advertises rooms over UDP port 27778.

## Local artifacts

- `Casino-2.1.0-source.zip`
- `Casino-2.1.0-Windows-x64.exe`

## Verification

- `Tools/TestCore.ps1` passed all 19 suites, including seven full two-hand LoopbackTransport matches spanning 2–8 players.
- `Tools/TestFloor.ps1` passed all nine Unity suites. The regressions cover the original casino, shop, saves, gameplay, and UI.
- `Play-Casino.cmd -casino-smoke solo` entered Unity Play Mode and verified startup, profile switching, the return to the main menu, settings, honors, and the single-player lobby with all 10 games and 86 tables.
- The Windows x64 player built successfully. The packaged EXE ran from a directory containing only the executable and passed the same menu and single-player checks.
- Two Windows processes with profile slots 7 and 8 completed two UDP discovery tests and one IPv4 TCP direct join test. Both processes reached showdown, saved independent records, and accounted for all 10,000 starting chips in each test.

Testing used two game processes on one physical Windows PC. Discovery and joining across separate devices and network configurations remain to be tested.
