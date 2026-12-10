# Casino 3.1.0 Phase 1

Development snapshot, 10 December 2026. Open the source in Unity 6000.6.9f1 and select **Casino → Play Lobby**, or run `Play-Casino.cmd` from the project root. The local Phase 1 source archive is `Casino-3.1.0-source.zip`. The project-root `Casino-Portable.exe` runs the packaged 3.0.0 milestone.

## Changes since 3.0.0

- LAN text fields use a gold caret and focus border with an amber selection highlight. Empty chat fields show **输入消息，Enter 发送…**.
- Selecting the equipped BGM track in the Collection Hall ends any other audition and shows **当前播放中** on the disabled audition button.
- Purchase **专业四色牌** in the store and equip it in the Collection Hall to use four-color faces at the table. Existing `preferences.json` files still load the legacy `fourColorDeck` value. The account's equipped card face controls table styling.
- The solo avatar menu and table tips omit the in-game rules guide. Short rules tips remain available at the table. The [Chinese gameplay reference](../../Docs/GAMEPLAY.md) covers the full rules.

## Verification

Windows 11 x64, Unity 6000.6.9f1 and .NET SDK 11.0.100.

- `Tools/TestCore.ps1` passed all 36 suites.
- `Tools/TestFloor.ps1` passed all 13 suites, including the equipped BGM audition states, legacy preferences, and the ownership and equip checks for four-color card faces.
- The Unity lobby entry point opened `Lobby.unity` in batch-mode Play Mode and logged `Casino 3.1.0 main menu ready.`
- Visual verification of focused LAN inputs and a two-client Play Mode check remain pending.
