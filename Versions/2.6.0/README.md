# Casino 2.6.0 · Phase 4A

The LAN Hold'em core now uses protocol v4 for TCP and room discovery. Host and guests need v4 builds. Existing local profiles, account data, and save formats are compatible. The Unity room and table controls retain their existing layout and inputs in this phase.

Extract `Casino-2.6.0-source.zip` and run `Play-Casino.cmd` or open the project in Unity 6000.6.9f1. This is a source delivery. The existing portable executable is from an earlier build.

## Room configuration and next hand

- `PartySettings.NextHandSeconds` is an `int` broadcast in `PartySnapshot.Settings` and `LanRoomSummary.Settings`. Use `5` (default), `8`, or `0` (manual).
- Send `PartyMessageKind.Next` with the current `Match` and `Hand` while the snapshot is in `BetweenHands`. Any connected seat can confirm, including a seat that is watching. The host deals at the timer deadline or as soon as all connected seats confirm. Disconnects immediately change who needs to confirm. At least two eligible players still need chips to deal.
- Read each `PartySeatView.NextReady` (`bool`) and `PartySnapshot.NextHandCountdown` (`double`). The countdown is `-1` in manual mode or outside `BetweenHands`. For timed mode, subtract the elapsed time since `PartyClient.SnapshotAt` using the clock passed to `Pump` and clamp the displayed value to zero. The host sends a new snapshot on state changes.

## Chat

- Send `PartyMessageKind.Chat` with `PartyMessage.Text` using `PartyClient.SendChat(string text)`. The host cleans the text, trims empty space, and caps it at 80 Unicode scalar values and 320 UTF-8 bytes. Empty or rate-limited messages are dropped. Accepted chat starts a 1.2-second cooldown per seat, independent of props and quick phrases.
- Subscribe to `event Action<PartyChatEvent> Chat`. The `PartyReply.Chat` event payload contains `int From`, `string Nickname`, `string TimeUtc` (ISO 8601 UTC), `string Text`, and `bool IsSystem`. The host supplies sender metadata. Player messages set `IsSystem` to `false`. The schema reserves `From = -1` for system events. Render `Text` as plain text.

## Cosmetics and custom avatars

- Construct the client with `PartyClient(IMultiplayerTransport transport, PartyProfile profile, string ownerKey = null, IReadOnlyDictionary<CosmeticCategory, string> equipped = null, byte[] avatarPng = null)`. Pass the equipped cosmetic dictionary and avatar bytes selected for this room. The client copies the selected PNG.
- The join card and snapshots carry `string AvatarHash`, `CardBackId`, `TableThemeId`, `AvatarFrameId`, and `PartyEffectId`. The host checks each cosmetic ID against its catalog category. Use the existing style when an ID is absent. An accepted avatar hash is the first 12 bytes of SHA-256 as 24 lowercase hexadecimal characters.
- After its first accepted snapshot, a client with a valid image sends one `AvatarUpload` with `PartyMessage.Avatar`. The host verifies it against the hash declared at Join, publishes the hash in the seat card, and sends the separate `AvatarBlob` reply to peers that need the image, including late joiners. Both payloads use `PartyAvatarBlob` with `string AvatarHash` and `string PngBase64Url` (padded Base64URL).
- Supply a plain, static non-interlaced 8-bit RGB or RGBA PNG, at most 128×128 pixels and 12,288 bytes. The host checks its structure, checksums, decoded dimensions, and content hash. An invalid upload is dropped. Use the card's vector badge while the hash is absent or no image is cached for it. Images are held in memory while a connected seat uses them.
- Subscribe to `event Action<string, byte[]> AvatarReceived` for newly received images. Call `bool TryGetAvatar(string avatarHash, out byte[] png)` for an existing cache entry or the accepted local avatar. Event and lookup results are copies.

## Verification

- `Tools/TestCore.ps1` passed all 36 suites on Windows with .NET SDK 11.0.100. The run covered two through eight clients, v3 rejection, countdown boundaries, unanimous and manual confirmation, disconnects, stale requests, chat filtering and cooldown, and independent avatar transfer up to the 12 KiB limit.
- `Tools/TestFloor.ps1` passed all 12 suites in Unity 6000.6.9f1 batch mode and reported version 2.6.0. Live testing between Windows PCs and testing a new portable build are outside this source handoff.
