# Casino 3.0.0

Local Windows x64 milestone, 9 December 2026. The public download remains Casino 2.2.1. Use `Casino-3.0.0-Windows-x64.exe` or the project-root `Casino-Portable.exe` to play. To open the source snapshot, extract it into its own directory and run `Play-Casino.cmd` with Unity 6000.6.9f1 installed. [Public download](https://github.com/howtocreat/Casino/releases/tag/v2.2.1)

## Upgrades since 2.2.1

- The main menu and solo lobby share settings, honors, Collection Hall, the store, and profile editing. General, single-player, and LAN preferences have their own tabs. The single-player lobby offers four game filters and omits the old resume prompt. Nicknames, vector badges or cropped image avatars, frames, and titles follow the active profile across play modes.
- New solo sessions start at 10,000 QM. The independent JinCan ledger stores the permanent wallet, cosmetics and equipped items, Treasure pity progress, and honor reward receipts. Exchange 1 JinCan for 10 QM, simulate a recharge at USD 0.00, buy cosmetics directly, or draw one or five prizes. Treasure guarantees a legendary theme after nine consecutive pulls without one. Unowned legendary themes have priority, and duplicates return JinCan. The honors page groups 32 solo and nine LAN honors into 青铜, 白银, 鎏金, and 黑金.
- The solo floor covers 86 tables and machines across four Macau halls. It opens on a zoomed hall view, with a full-floor overview, list mode, game and availability filters, and an inspector for AI players, stacks, and trends. The Collection Hall previews and equips 25 cosmetics across seven slots. The soundtrack adds 葡京雅韵, 路氹夜色, and 南湾爵士 with separate master, music, and effects controls.
- LAN protocol v4 adds five-second, eight-second, and manual next-hand cadence, unanimous confirmation, and automatic recalculation after a disconnect. It adds card-flip effects, reduced animations, free-text chat with its own cooldown, unread counts and optional seat bubbles, custom avatar transfers, room-visible card backs, felts, frames and props, and individual effect muting.

Historical development notes are available for [2.4.0](../2.4.0/README.md), [2.4.1](../2.4.1/README.md), [2.5.0](../2.5.0/README.md), [2.6.0](../2.6.0/README.md), and [2.6.1](../2.6.1/README.md). Phase 1 is present in the 3.0.0 source. The local history has no standalone 2.3.0 snapshot or tag.

## Acceptance fixes

- Corrected the malformed folder GUID in `Assets/Casino/Scripts/Core/Economy.meta`. Audited the Unity asset tree for missing metadata, invalid GUIDs, orphaned metadata, and duplicates. The only added Unity package is the built-in image conversion module used by avatar import and display.
- The exchange dialog now ignores a second confirmation after it closes, and the two Treasure buttons share a short submission guard. The Unity smoke test exercises duplicate requests and checks the wallet and draw revision. `CasinoView.cs`, `CasinoShopView.cs`, `Diagnostics/FloorSmoke.cs`.
- Room effect muting now follows a room-specific token derived from the player's internal ID. A replacement with the same nickname, badge, and seat does not inherit the mute. An older v4 host can still use the display-based fallback. Muting suppresses pending impact sounds, and expired incoming effects can be shown again when the target regains focus. The core and dual-client regressions cover identity, active play, showdown, standings, mute, and focus return. `Core/Multiplayer/HoldemPartyServer.cs`, `Core/Multiplayer/PartyData.cs`, `CasinoPartyStage.cs`, `CasinoMenu.cs`, `Diagnostics/CasinoLaunchSmoke.cs`, `Tests/Casino.Core.Tests/MultiplayerTests.cs`.
- The chat drawer now reserves space for the room controls, ignores pointer events when closed, and relinquishes input focus on close. The input and bubble preview preserve supplementary Unicode characters, and a delayed frame can no longer leave the send button stuck in cooldown. The dual-client smoke checks drawer bounds and pointer targeting. `CasinoPartyStage.cs`, `Assets/Casino/Resources/Casino.uss`, `Diagnostics/CasinoLaunchSmoke.cs`.
- The floor marks the selected table with its outer border and keeps seat indicators clear of the table text. Poker stake ranges wrap in the overview cards. Replaced two unsupported USS alignment values. The Windows launch test checks the selection border, stake wrapping, and the inspector bounds in three display modes. `Floor/CasinoFloorView.cs`, `Assets/Casino/Resources/Casino.uss`, `Diagnostics/CasinoLaunchSmoke.cs`.
- Audio disposal now stops and releases the four managed sources, owned listener, cached clips, and pending crossfade. Remote avatars leave the native texture cache when their seat leaves. Avatar import and badge switching now report profile save errors to the user. The launch smoke covers repeated mode switches, profile identity, imported images, and remote texture loading. `CasinoAudio.cs`, `CasinoMenu.cs`, `CasinoProfileMenu.cs`, `Core/Multiplayer/PartySession.cs`.
- The honors reset uses the active profile store once. The existing reset and account tests verify that prior honor reward receipts survive the reset. Updated the Unity launch smoke to use the supported object lookup API. `CasinoEconomy.cs`, `Diagnostics/CasinoLaunchSmoke.cs`.

## Saves and protocol

Preferences, checkpoints, achievement progress, avatars, and LAN profiles remain under `%USERPROFILE%\AppData\LocalLow\MacauTableLab\Casino`. Retain `account.json` and `account.json.bak` together when backing up permanent assets. If the primary account file becomes unreadable, the last valid backup is used. Solo QM and permanent JinCan are saved independently. A full honor reset clears solo and LAN honor progress while preserving the account balance and reward receipts. [Account and economy reference](../../Docs/ACCOUNT-ECONOMY.md)

Use protocol v4 builds on both sides of a room. The 2.6.0 and 2.6.1 development builds use v4. The 3.0.0 room identity is an optional wire field, and 3.0.0 supports the previous v4 snapshot shape. The published 2.2.1 client uses an earlier protocol. An avatar snapshot carries its hash, and a separate `AvatarBlob` frame carries up to 12 KiB of validated PNG data. Existing profile files can be opened by 3.0.0.

## Local verification

Windows 11 x64, Unity 6000.6.9f1 and .NET SDK 11.0.100.

- `Tools/TestCore.ps1` passed 36 suites. Coverage includes casino and poker rules, two- through eight-seat loopback, v4 timing and replay protection, avatar and chat validation, private wire data, account corruption recovery, parallel writers, exchange and purchase validation, reward deduplication, and Treasure guarantee and refunds.
- `Tools/TestFloor.ps1` passed 13 suites, including shell navigation, account operations, the four hall layouts and list filters, avatar processing, card presentation, and the three BGM waveforms. The final check produced no C# compiler or USS import warnings. Unity logged an access-token refresh diagnostic from its licensing client during editor startup.
- The Windows x64 portable player launched from a directory containing only the EXE. The smoke entered the main menu and solo lobby, visited profile, settings, and honors pages, and cycled modes 12 times. The four halls, full-floor overview, list mode, and inspector passed at 1440×900 and 840×900 in windows and at 2560×1600 in native borderless fullscreen.
- Two real Windows player processes used profiles 1 and 2 over loopback TCP, both with direct join and UDP discovery. They verified the five-second auto-deal, manual unanimous confirmation, free-text chat and drawer picking, guest avatar and cosmetics, host prop visuals and sound dispatch during play, showdown and standings, per-player mute, extension and disconnect settlement, and TCP port reuse. The focus-return smoke drove the focus state through the host's presentation routine. It verified visual replay and sound dispatch after expiry.
- `Play-Casino.cmd -casino-smoke solo` opened the lobby scene and passed the Unity Play Mode checks. The real save directory retained the same 15 files and SHA-256 fingerprints across the release tests. Temporary test saves were isolated under `Logs/`.
- Remaining manual checks include listening for audible hum or clicks, switching windows with Alt+Tab while receiving props, rendering complex emoji sequences with Unity's fallback text segmentation, and playing across two physical PCs. The eight-second cadence and disconnect recalculation during the next-hand wait passed in the standalone core tests.

## Local artifacts and SHA-256

- `Casino-3.0.0-Windows-x64.exe` and the root `Casino-Portable.exe` share one SHA-256. `94f4435ebf8f12c8284dba2017ca364b0059663257c61e41320766850e0904be`
- `Casino-3.0.0-source.zip` contains the tagged Unity project and tools at the archive root. Its SHA-256 is `d126952d7cb34dfae835b2592258c4fb1778a96fbc837b8d0b66cd2432acec09`.

The release notes inside the ZIP omit the ZIP's own digest. The local release notes record it after the archive is finalized.
