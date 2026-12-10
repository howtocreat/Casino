# Casino 3.1.0

Local Windows x64 release, 10 December 2026. From the project root, run **Casino-Portable.exe** to play. In Unity 6000.6.9f1, use **Casino → Play Lobby** or run **Play-Casino.cmd**.

## Changes since 3.0.0

- The asymmetric dark-gold lobby and shared avatar dropdown open Profile, Store, Collection, Honors, and Settings over the current view. LAN turns continue underneath and the overlay shows a return-to-table prompt. LAN text fields use a gold caret, a focus border, and a persistent empty-chat hint. The equipped BGM track disables audition. The Collection Hall controls four-color faces. The written gameplay guide is in [Docs](../../Docs/GAMEPLAY.md).
- Name cards show separate solo and LAN careers and privacy controls. While connected, the current profile slot is locked. In solo play, **专注** follows an AI patron and links to their table. The profile and focus views show session net worth. Solo betting adds quick gift and exchange actions and **Space** / **Esc** table shortcuts.
- The Collection Hall and Store share vector previews. Treasure Pavilion adds one, five, and ten-pull batches, Epic and Legendary guarantees, rising Legendary odds, a Legendary wish, Starlight redemption, and the latest 50 draws. Quick recharge issues a simulated USD 0.00 receipt.
- PartyWire v5 adds 12 vector props across three price tiers, single and ten-shot batches, live cosmetic updates, the starting-buy-in-to-settlement stack chart, private live hand ranks, exact showdown highlights, all-in feedback, replay, and direct address copy. Mid-match spectators receive public table state and recent chat and interactions. A reconnect with the original client's credential restores the seat and paginated chart through all completed hands and extensions.

## Integration fixes

- Kept both career tabs and the scrollable 12-prop grid in the LAN name card. The card preserves scroll position and named control focus across state updates. Chat scrolling coalesces scheduled work and cancels on detach. Reduced animations apply to the chat drawer while it is open.
- When a text field is focused, game shortcuts are suspended and Escape first releases text focus. Windows builds respect the shell's Alt+Enter handler. The lobby wordmark has room for its full text.
- The host verifies paid prop entitlements and counts. The host can purchase and send paid props from the local ledger or grant an unlock or consumable uses from the recipient's card. Guests use room grants. Grants go only to their owner and reconnect with the seat. Sender cooldown tracks the host's accepted event. Reconnecting applies the returning player's latest valid cosmetics.
- Updated the solo and LAN launch tests for the shared overlay and name card. Added a packaged menu-only check with isolated saves and verification that both main entries fit the viewport.

## Save and LAN compatibility

The v3.0.0 preferences file retains its legacy four-color field. The equipped face determines card colors. A schema 1 account retains JinCan, owned and equipped cosmetics, the existing Legendary counter, and honor receipts when read by v3.1.0. New economy fields start with their defaults and the next successful ledger write stores schema 2. Existing profiles retain the LAN career and visibility flag and gain an empty, private solo career. Protocol v5 requires Casino 3.1.0 on each PC.

## Automated checks

Windows 11 x64 26H2 (build 26300.10248), Unity 6000.6.9f1, and .NET SDK 11.0.100. The Windows Player ran on an RTX 5060 Laptop GPU with Direct3D 12.

- `Tools/TestCore.ps1` passed all 48 suites. Coverage included rejected prop counts, room grants and atomic consumption, spectator action rejection, cosmetic categories, private career filtering, history paging and reconnect after an extension, and legacy account/profile fixtures.
- `Tools/TestFloor.ps1` passed all 13 suites, including the legacy preferences file, Collection Hall audition state, solo chip undo, patron and net-worth controls, quick recharge, and Treasure controls.
- `Play-Casino.cmd -casino-smoke solo` passed in Unity Play Mode. It exercised the menu, profile switching, text-input focus, settings, honors, 10 games on 86 tables, and 12 mode cycles.
- `Tools/LaunchDualLanTest.ps1 -Smoke` and `Tools/LaunchDualLanTest.ps1 -Smoke -Direct` each passed for both processes against the candidate via `-PortablePath`. The tests covered discovery or direct IPv4, 833×971 compact tables, overlay turn continuity, avatars and cosmetics, chat, props and mute, timed and manual next-hand cadence, a +3 extension, 2,750-chip conservation, a disconnect on the guest's turn, and TCP port reuse.
- Unity built the Windows x64 Player and `Tools/BuildPortable.ps1` produced the EXE. The candidate launched from a directory containing only the EXE and rendered the main menu at 1280×720 and 1920×1080. Unity logged fallback diagnostics for ICU text segmentation and Direct3D instrumentation. The launch and match checks reported no game exceptions.

## Manual checks

1. At 1280×720 and 1920×1080, open the avatar dropdown and every shared page with a long nickname. Check Chinese wrapping, truncation, modal focus and scroll, and verify that ordinary text entry leaves game actions untouched.
2. Follow a seated AI patron, visit their table, and compare the net-worth plot with settled results. Exercise the quick funding prompts and the compact-animation Treasure ten-pull while swapping or closing pages.
3. On two PCs, open an overlay during a LAN turn. Try a ten-shot paid prop grant and mute, switch cosmetics, and check the all-in cue, five-card highlight, and previous-hand panel.
4. Join mid-hand as a spectator, then reconnect a seated player and compare the full stack chart. Verify clipboard paste and LAN discovery on the two physical PCs.

## Local artifacts

- `Casino-3.1.0-Windows-x64.exe` and the root `Casino-Portable.exe` share SHA-256 `d9c63cf3b37d505dd59a4f4264b9cf145c73f26f84457f87824d805bd503d219`.
- `Casino-3.1.0-source.zip` contains the tagged Unity project at the archive root.
- The 3.0.0 ZIP and EXE remain available in the [3.0.0 archive](../3.0.0/README.md).
