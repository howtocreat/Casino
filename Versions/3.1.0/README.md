# Casino 3.1.0 development

Development snapshot, 10 December 2026. Open the source in Unity 6000.6.9f1 and select **Casino → Play Lobby**, or run `Play-Casino.cmd` from the project root. The local Phase 1 source archive is `Casino-3.1.0-source.zip`. The project-root `Casino-Portable.exe` runs the packaged 3.0.0 milestone.

## Phase 3 and Phase 4 UI

- The global name card has separate LAN and solo career tabs and independent privacy toggles. The solo tab adds the permanent career, session QM chart, session details, and JSON export. Clearing session history resets the chart and session statistics. Permanent career totals remain in the profile.
- Room name cards update both career visibility settings during a match. Each hidden career shows a lock. The active profile slot stays locked until the player leaves the room. The editor previews the player's custom image and equipped frame, and confirms how to handle unsaved nickname and title edits.
- In **专注**, select a patron on the wealth leaderboard or roster to see their status and jump to their table. The solo betting area offers gift and exchange actions below the table minimum. **Space** plays or repeats a bet when available and **Esc** removes the latest unsettled chip.
- The shop and Collection Hall share full-size vector previews. Direct-sale items switch their purchase button to **立即穿戴** after payment. Quick recharge issues a simulated **USD 0.00** receipt. The Treasure Pavilion shows both pity meters, the legendary wish, Starlight balance and redemptions, odds, the latest 50 pulls, and up to ten draws per batch. Reduced-animation mode reveals results immediately.
- On Windows with .NET SDK 11.0.100 and Unity 6000.6.9f1, `Tools/TestCore.ps1` passed all 48 suites and `Tools/TestFloor.ps1` passed all 13 suites from the physical worktree path. The scripts covered live privacy updates on loopback, chip undo, the focus chart and patron controls, quick recharge, and the Treasure control layout structure. Desktop visual checks at 1280×720 and 1920×1080 and a physical LAN session remain pending.

## Phase 5 LAN UI

- Player cards group 12 vector props by free use, permanent purchase, and per-use price. Single shots and ten-shot batches share the sender's equipped flight trail. The room-scoped mute suppresses the batch's visuals, sound, and chat announcement for the recipient who set it. Reduced animations show a single instant badge.
- The standings chart tracks stacks from the starting buy-in through every settled hand and extension. Hover or click to inspect a hand, with markers for the champion's peak and each elimination.
- The table shows the local player's made hand, lifts the exact five showdown cards, and includes all-in feedback and a last-hand replay. Live cosmetic updates cover card backs, chip styles, avatar frames, and trails. The preparation room has a copyable direct address, and late spectators keep the social features and global overlays.
- Catalog interaction purchases use the sending client's local `account.json` in the trusted LAN. Permanent purchases reuse existing prop ownership. A host rejection refunds a per-use debit. If the connection closes before a receipt, the debit is retained because delivery may already have occurred.
- On Windows x64 with .NET SDK 11.0.100 and Unity 6000.6.9f1, `Tools/TestCore.ps1` passed all 48 suites and `Tools/TestFloor.ps1` passed all 13 suites. The two target resolutions, desktop keyboard and clipboard behavior, and live two-client visuals and audio still need interactive verification.

## Wave 1 integration

- The shared top bar opens profile, shop, collection, honors, and settings pages in one overlay. The merged shell retains LAN cosmetic updates and recording of solo rounds to each profile.
- The account ledger adds rare, epic, and legendary Treasure pools, new pity counters, a wish target, Starlight, and draw history.
- On Windows 11 x64 with Unity 6000.6.9f1 and .NET SDK 11.0.100, `Tools/TestCore.ps1` passed 48 suites and `Tools/TestFloor.ps1` passed 13 suites. The Unity lobby entry point also opened the merged main menu in batch-mode Play Mode.
- The scripted launch smoke still targets earlier menu controls. Interactive overlay checks and a two-machine v5 LAN run remain pending.

## Phase 3 Core and Phase 5 Core

- Solo results accumulate per profile from settled casino rounds. Wagers and net profit preserve fractional QM. The largest single win records net profit for one round. Existing profiles retain their LAN careers and visibility, and start with private, empty solo careers. Each name-card summary is filtered independently before broadcast.
- PartyWire v5 adds batches of one or ten props, server-side item ownership and consumption checks, and runtime updates to the four shared cosmetic slots. A host can use a paid effect owned by its local account. Remote paid effects and consumable inventory require a trusted host-side grant.
- Each match records pre-blind buy-ins at hand zero and stacks after each settlement, including every +3-hand extension. A reconnect with the original client's seat credential restores the full history. New spectators can join a live table without a buy-in, see the public state and recent chat and interactions, and take a free seat in the preparation room.
- The active hand's best made hand name is private to its player. Showdowns include five exact indices per revealed hand. The latest completed hand supplies a replay summary of its board, pot, key actions, and winners.
- `Tools/TestCore.ps1` passed 43 suites and `Tools/TestFloor.ps1` passed 13 suites on Windows with Unity 6000.6.9f1 and .NET SDK 11.0.100. Both final runs used the physical worktree path. Desktop Play Mode and a two-machine v5 LAN session remain to be verified.

## Phase 1

### Changes since 3.0.0

- LAN text fields use a gold caret and focus border with an amber selection highlight. Empty chat fields show **输入消息，Enter 发送…**.
- Selecting the equipped BGM track in the Collection Hall ends any other audition and shows **当前播放中** on the disabled audition button.
- Purchase **专业四色牌** in the store and equip it in the Collection Hall to use four-color faces at the table. Existing `preferences.json` files still load the legacy `fourColorDeck` value. The account's equipped card face controls table styling.
- The solo avatar menu and table tips omit the in-game rules guide. Short rules tips remain available at the table. The [Chinese gameplay reference](../../Docs/GAMEPLAY.md) covers the full rules.

### Verification

Windows 11 x64, Unity 6000.6.9f1 and .NET SDK 11.0.100.

- `Tools/TestCore.ps1` passed all 36 suites.
- `Tools/TestFloor.ps1` passed all 13 suites, including the equipped BGM audition states, legacy preferences, and the ownership and equip checks for four-color card faces.
- The Unity lobby entry point opened `Lobby.unity` in batch-mode Play Mode and logged `Casino 3.1.0 main menu ready.`
- Visual verification of focused LAN inputs and a two-client Play Mode check remain pending.
