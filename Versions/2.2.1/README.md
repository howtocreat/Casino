# Casino 2.2.1

## LAN fixes

- The host shuffles with the operating system's cryptographic random number generator. Game rules remain in the engine-independent `Casino.Core` assembly. The party session continues to use `IMultiplayerTransport` for game traffic.
- Network name cards use a separate data type from saved profiles. Each client gets its own hole cards during play. Showdown reveals only contestants' cards, and each recipient's hand history travels in a separate private reply. Clients validate snapshots and events before drawing the table or saving a record.
- Actions and deals carry a match number. Extension votes also carry a poll number. Delayed commands from a previous match or an expired poll cannot apply to the new state.
- An unseated connection has nine seconds to join. TCP queues and the discovery list have bounds, and a closed link cannot wait indefinitely for its outgoing queue.
- Buy-ins and raises accept correctly grouped integers such as `1,000,000`. Narrow LAN windows use a compact table layout with larger text and controls. Solo and LAN effects respect the current view, and pending solo wagers settle in their original session.

## Compatibility and launch

The LAN protocol is now version 3. Run 2.2.1 on the host and every guest. Existing solo saves, LAN profiles, hand records, and medals use their existing file formats.

On Windows x64, start `Casino-Portable.exe`. Use `Tools/LaunchDualLanTest.ps1` to place profiles 1 and 2 side by side, or enter the room's IPv4 address and displayed TCP port manually. In Unity 6000.6.9f1, use `Play-Casino.cmd` or **Casino → Play Lobby**.

## Local artifacts

- `Casino-2.2.1-Windows-x64.exe`
- `Casino-2.2.1-source.zip`

## Verification

- `Tools/TestCore.ps1` passed 25 suites. The suite checked all four betting streets at the UTF-8 message boundary, folded cards, public and private profiles, per-player records, timeouts, stale commands, disconnects, eight-player all-ins, short blinds, zero-rake side pots, and odd-chip payouts. Forty-eight seeded eight-player matches reconciled every physical chip stack with the ledger at buy-ins of 1, 1,375, 1,000,000, and 2,147,483,647.
- `Tools/TestFloor.ps1` passed nine Unity suites. `Play-Casino.cmd -casino-smoke solo` entered Play Mode and passed. The Windows x64 portable opened from a folder containing only the executable and passed the same solo smoke run, including 12 solo/menu/LAN cycles with stable UI root and audio-source counts and no retained room endpoints.
- Two real Windows processes used profiles 1 and 2. UDP discovery and `127.0.0.1` joining each passed a five-hand match with an actual raise, calls, flowers, eggs, recorded histories, medals, and a +3 extension that preserved the dealer and blind schedule. Both runs conserved 2,750 chips. The second match settled when the guest closed on their turn. The host reopened TCP port 27777 and returned to the same solo floor and wallet.
- At 833×971 pixels the compact table rendered at 0.947 scale. Screenshots cover the table, name card privacy, social effects, blind increase, voting, and final leaderboard.
- The project history contained no tracked EXE, ZIP, Library, or Builds artifacts. The largest historical blob was the 16,437,364-byte Noto font. All 14 Unity scripts added by the two LAN versions had tracked metadata.

The host is authoritative and can see the deck. LAN play uses plain TCP and UDP discovery and assumes a trusted private network. Discovery across separate PCs, a fully occupied eight-window layout, and long-duration memory profiling require separate acceptance. The short Windows smoke run sampled managed memory at 9,502,720 and 10,895,360 bytes before and after its 12 cycles.
