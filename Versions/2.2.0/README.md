# Casino 2.2.0

The LAN Texas Hold'em table now seats up to eight players around brass-trimmed green felt. Each client sees its own seat at the bottom with the rest of the table clockwise around it. The table shows the current hand, blind level, next increase, and denomination counts. The raise editor includes clickable chips, a slider, pot fractions, and an all-in preset. Change-making and pot awards have ceramic chip cues and their own animations.

- Open a name card from an avatar in either the ready room or the game. Public cards show career stats and equipped honors. Private cards show the player's identity and privacy setting.
- Send six free props and eight preset table phrases. Seated spectators can send and receive them. Each player has a two-second shared cooldown. The prank-block setting replaces eggs, ice water, and fan swats with silent text.
- Review the podium, final stacks, net results, and per-match titles. Each +3 extension needs the agreement of every eligible player before the 15-second clock expires. At least two must remain, and players can decline and step away to spectate. Extensions preserve the chip stacks, dealer rotation, and blind schedule. Return everyone to the existing ready room to start a fresh match with new settings.
- Unlock nine LAN honors, including achievements for an eight-player championship, a comeback below 20% of starting chips, a table sweep, and two accepted extensions. Match honors are evaluated whenever the standings appear at a completed hand limit or a chip sweep. Tied chip leaders share first place.

## Saves and launch

Version 2.1.0 profiles and solo saves load directly. New LAN achievement progress is stored per slot in `Multiplayer/honors-<slot>/achievements.json`. The prank filter is stored in the existing settings file. The 2.2.0 LAN protocol requires 2.2.0 on every computer.

Start `Casino-Portable.exe` on Windows x64. Use `Tools/LaunchDualLanTest.ps1` to open profiles 1 and 2 side by side. In Unity 6000.6.9f1, use `Play-Casino.cmd` or **Casino → Play Lobby**. See the [LAN setup instructions](../../README.md#lan-texas-holdem) for discovery and manual join.

## Local artifacts

- `Casino-2.2.0-source.zip`
- `Casino-2.2.0-Windows-x64.exe`

## Verification

- `Tools/TestCore.ps1` passed all 22 suites. Coverage includes matches with two to eight players, recipient privacy, spectator interactions, the shared cooldown, vote expiration, refusal and departure, two consecutive extensions, blind and dealer continuity, chip conservation, room reset, and per-profile medals.
- `Tools/TestFloor.ps1` passed all nine Unity suites. `Play-Casino.cmd -casino-smoke solo` entered Play Mode and checked profiles, settings, honors, and the casino lobby with 10 games and 86 tables.
- Unity built the Windows x64 player. The portable package launched from a directory containing only the executable and passed the solo launch checks.
- `Tools/LaunchDualLanTest.ps1 -Smoke` passed with UDP room discovery and again with direct IPv4 TCP join. Both Windows clients opened side by side. Each completed five hands including one +3 extension, saw the blind rise and synchronized interactions, preserved all 10,000 chips, saved its own history and honors, and returned to the same ready room.

The Windows tests used two processes on one PC. Discovery and joining across separate devices and network configurations remain to be verified.
