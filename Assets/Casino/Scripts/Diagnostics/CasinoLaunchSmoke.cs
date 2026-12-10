using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed partial class CasinoMenu
    {
        private bool? launchSmokeFocused;

        internal static string SmokeMode(string[] args)
        {
            int index = Array.IndexOf(args, "-casino-smoke");
            if (index < 0 || index + 1 >= args.Length)
                return null;
            string mode = args[index + 1];
            return mode is "menu" or "solo" or "lan-host" or "lan-guest" or "lan-direct" ? mode : null;
        }

        internal static string SmokeSavePath(string[] args)
        {
            int index = Array.IndexOf(args, "-logFile");
            string directory = index >= 0 && index + 1 < args.Length ? Path.GetDirectoryName(Path.GetFullPath(args[index + 1]))
                : Application.temporaryCachePath;
            return Path.Combine(directory, "CasinoLaunchSmoke");
        }

        internal IEnumerator RunLaunchSmoke(string mode)
        {
            Application.runInBackground = true;
            yield return null;
            yield return new WaitForEndOfFrame();
            RequireSmoke(menuRoot.name == "main-menu" && menuRoot.worldBound.width > 0 &&
                soloRoot.style.display.value == DisplayStyle.None, "The startup menu was not visibly mounted.");
            if (mode == "menu")
            {
                Rect viewport = menuRoot.worldBound;
                Rect soloEntry = menuRoot.Q<Button>("main-solo").worldBound;
                Rect lanEntry = menuRoot.Q<Button>("main-multiplayer").worldBound;
                RequireSmoke(soloEntry.width > 0 && lanEntry.width > 0 && !soloEntry.Overlaps(lanEntry) &&
                    viewport.Contains(soloEntry.center) && viewport.Contains(lanEntry.center),
                    "The main menu entries overlapped or fell outside the viewport.");
                yield return CaptureSmoke($"main-menu-{Screen.width}x{Screen.height}");
                ReportSmoke($"clean portable main menu at {Screen.width}×{Screen.height}");
                FinishSmoke();
                yield break;
            }
            if (mode == "solo")
            {
                yield return CaptureSmoke("main-menu");
                OpenMenuOverlay("profile");
                yield return new WaitForEndOfFrame();
                RequireSmoke(overlayPage == GlobalPage.Profile &&
                    overlayRoot.resolvedStyle.backgroundColor.a > 0.5f &&
                    root.IndexOf(dropdownLayer) > root.IndexOf(overlayRoot) &&
                    overlayRoot.Query<Button>(className: "party-avatar-option").ToList().Count == 12,
                    "The profile overlay did not style properly, layer below dropdown, or mount all twelve badges.");
                TextField nickname = overlayRoot.Q<TextField>("profile-nickname");
                nickname.Focus();
                nickname.Q(className: "unity-text-field__input")?.Focus();
                RequireSmoke(IsTextInputFocused(root), "The shell did not recognize the profile text input.");
                SendSmokeKey(KeyCode.Escape);
                RequireSmoke(overlayPage == GlobalPage.Profile && !IsTextInputFocused(root),
                    "Escape in a text field closed the overlay instead of releasing text focus.");
                yield return CaptureSmoke("profile");
                Click("profile-slot-2");
                RequireSmoke(slot == 2 && profile?.PlayerId != null, "Profile switching failed.");
                Click("global-overlay-close");
                Click("main-solo");
                RequireSmoke(soloRoot.style.display.value == DisplayStyle.Flex && root.Q("nav-lobby") != null &&
                    root.Q("nav-collection") != null && root.Q("nav-avatar-capsule") != null &&
                    controller.ActivePage == CasinoPage.Lobby && controller.Floor.Tables.Count == 86 &&
                    controller.Floor.Tables.Select(table => table.Game).Distinct().Count() == 10, "The single-player floor did not mount.");
                if (!Application.isEditor)
                {
                    yield return Until(() => Screen.width == 1440 && Screen.height == 900 && !Screen.fullScreen,
                        "The standalone layout check did not start in a 1440x900 window.");
                    yield return VerifySoloFloorLayout("floor-window");
                    Screen.SetResolution(840, 900, FullScreenMode.Windowed);
                    yield return Until(() => Screen.width == 840 && Screen.height == 900,
                        "The standalone layout check could not enter its narrow window.");
                    yield return VerifySoloFloorLayout("floor-narrow");
                    DisplayInfo display = Screen.mainWindowDisplayInfo;
                    controller.SetFullscreen(true);
                    yield return Until(() => Screen.fullScreenMode == FullScreenMode.FullScreenWindow &&
                        Screen.width == display.width && Screen.height == display.height,
                        "The standalone layout check did not enter native borderless fullscreen.");
                    yield return VerifySoloFloorLayout("floor-fullscreen");
                    controller.SetFullscreen(false);
                    yield return Until(() => !Screen.fullScreen, "The standalone layout check did not leave fullscreen.");
                }
                OpenMenuOverlay("store");
                RequireSmoke(overlayPage == GlobalPage.Shop, "Store overlay did not open over solo lobby.");
                Click("nav-floor");
                RequireSmoke(!overlayPage.HasValue && controller.ActivePage == CasinoPage.Floor,
                    "Clicking solo top-bar navigation while an overlay was open did not close the overlay and navigate.");
                Click("nav-lobby");
                Click("nav-avatar-capsule");
                RequireSmoke(root.Q("nav-rules") == null, "The avatar menu still links to the retired rules guide.");
                Click("nav-main-menu");
                RequireSmoke(menuRoot.name == "main-menu", "The floor could not return to the main menu.");
                OpenMenuOverlay("settings");
                RequireSmoke(overlayPage == GlobalPage.Settings && menuRoot.name == "main-menu" &&
                    overlayRoot.Q("toggle-pranks") == null && overlayRoot.Q("toggle-four-color") == null &&
                    overlayRoot.Q("settings-profile-banner") != null,
                    "Settings failed to open over the main menu.");
                Click("settings-tab-solo");
                Click("settings-tab-lan");
                bool chatBubbles = controller.ShowLanChatBubbles;
                Click("toggle-lan-chat-bubbles");
                RequireSmoke(controller.ShowLanChatBubbles != chatBubbles, "The LAN chat bubbles preference did not toggle.");
                Click("toggle-lan-chat-bubbles");
                Click("settings-tab-general");
                Click("global-overlay-close");
                RequireSmoke(menuRoot.name == "main-menu", "Settings did not return to the main menu.");
                OpenMenuOverlay("achievements");
                RequireSmoke(overlayPage == GlobalPage.Honors && menuRoot.name == "main-menu",
                    "The hall of honors failed to open over the main menu.");
                Click("honor-tier-bronzejade");
                Click("honor-tier-bronzejade");
                Click("global-overlay-close");
                RequireSmoke(menuRoot.name == "main-menu", "Hall of honors did not return to the main menu.");
                int audioSources = UnityEngine.Object.FindObjectsByType<AudioSource>().Length;
                long memoryBefore = GC.GetTotalMemory(forceFullCollection: true);
                for (int i = 0; i < 12; i++)
                {
                    Click("main-solo");
                    Click("nav-avatar-capsule");
                    Click("nav-main-menu");
                    Click("main-multiplayer");
                    Click("party-back");
                    yield return null;
                    RequireSmoke(root.childCount == 4 && client == null && host == null && beacon == null && discovery == null &&
                        displayed == null && pendingSocial.Count == 0 &&
                        UnityEngine.Object.FindObjectsByType<AudioSource>().Length == audioSources,
                        "Repeated mode changes retained a network endpoint, room view, or additional audio source.");
                }
                long memoryAfter = GC.GetTotalMemory(forceFullCollection: true);
                Debug.Log($"CASINO_LAUNCH_SMOKE 12 mode cycles: managed heap {memoryBefore:N0} → {memoryAfter:N0} bytes.");
                ReportSmoke("solo menu, profiles, 10 games, 86 tables, settings, honors and 12 mode cycles" +
                    (Application.isEditor ? string.Empty : ", 1440x900, 840x900, and native fullscreen floor layouts"));
                yield return null;
                FinishSmoke();
                yield break;
            }

            bool owner = mode == "lan-host";
            RequireSmoke(slot == (owner ? 1 : 2), "The launcher did not forward the requested profile slot.");
            Debug.Log("CASINO_LAUNCH_SMOKE player PID " + System.Diagnostics.Process.GetCurrentProcess().Id + " profile " + slot);
            Click("main-solo");
            var floor = controller.Floor;
            decimal soloBalance = controller.Balance;
            int soloHands = controller.RoundsPlayed;
            long soloHonors = controller.Achievements.TotalSettledRounds;
            if (!owner)
            {
                string fixture = Path.Combine(SmokeSavePath(Environment.GetCommandLineArgs()), "lan-avatar-fixture.png");
                Directory.CreateDirectory(Path.GetDirectoryName(fixture));
                var image = new Texture2D(36, 20, TextureFormat.RGBA32, false);
                try
                {
                    image.SetPixels32(Enumerable.Range(0, 720).Select(i =>
                        new Color32((byte)(i % 36 * 7), (byte)(i / 36 * 12), 170, 255)).ToArray());
                    image.Apply();
                    File.WriteAllBytes(fixture, image.EncodeToPNG());
                    RequireSmoke(ImportCustomAvatarFromPath(fixture, out string error), "Could not import test avatar: " + error);
                }
                finally
                {
                    UnityEngine.Object.Destroy(image);
                }
                RequireSmoke(controller.Account.SimulateRecharge("jincan-1280") == AccountResultCode.Success &&
                    controller.BuyCosmetic("frame-lantern") == AccountResultCode.Success &&
                    controller.EquipCosmetic("frame-lantern") == AccountResultCode.Success &&
                    controller.BuyCosmetic("party-effect-dragon") == AccountResultCode.Success &&
                    controller.EquipCosmetic("party-effect-dragon") == AccountResultCode.Success,
                    "Could not equip the guest's test cosmetics.");
            }
            Click("nav-avatar-capsule");
            Click("nav-main-menu");
            Click("main-multiplayer");
            int soloCues = controller.Audio.CueCount;
            controller.Audio.Play(CasinoSoundCue.HonorUnlock);
            RequireSmoke(controller.Audio.CueCount == soloCues, "A hidden solo achievement played audio in the LAN lobby.");
            int port = 0;
            if (owner)
            {
                Click("lan-host");
                port = host?.Port ?? 0;
                RequireSmoke(port > 0, "The host did not bind a TCP port.");
                Debug.Log("CASINO_LAUNCH_SMOKE listening at TCP " + port);
            }
            else
            {
                string[] args = Environment.GetCommandLineArgs();
                int index = Array.IndexOf(args, "-casino-lan-port");
                RequireSmoke(index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out port) &&
                    port > 0 && port <= 65535, "The launcher did not forward the host's test port.");
                if (mode == "lan-direct")
                {
                    root.Q<TextField>("lan-endpoint").value = "127.0.0.1:" + port;
                    Click("lan-join");
                    Debug.Log("CASINO_LAUNCH_SMOKE selected direct IPv4 loopback join.");
                }
                else
                {
                    bool IsHostRoom(LanDiscovery.Room room) => room.Summary.Name == "雅局玩家 1" &&
                        room.Summary.Port == port && room.Summary.Phase == PartyPhase.Waiting;
                    yield return Until(() => discovery?.Rooms.Any(IsHostRoom) == true, "No UDP announcement received from the host.");
                    LanDiscovery.Room room = discovery.Rooms.First(IsHostRoom);
                    Click("lan-discovered-" + room.Summary.Id);
                    Debug.Log("CASINO_LAUNCH_SMOKE received UDP announcement and selected the discovered room.");
                }
            }

            yield return Until(() => client?.Snapshot?.Seats.Count(seat => seat.Profile != null) == 2, "Two TCP clients did not seat.");
            yield return Until(() =>
            {
                PartyCard guest = client.Snapshot.Seats[1].Profile;
                return guest?.AvatarHash != null && guest.AvatarFrameId == "frame-lantern" &&
                    guest.PartyEffectId == "party-effect-dragon" && client.TryGetAvatar(guest.AvatarHash, out byte[] png) &&
                    png.Length <= PartyAvatar.MaxBytes && (!owner || GetRemoteAvatarTexture(guest.AvatarHash) != null);
            }, "The guest's custom avatar and equipped cosmetics did not reach the room.");
            if (owner)
            {
                var chips = root.Q<TextField>("party-starting-chips");
                chips.value = "1,000,000";
                RequireSmoke(root.Q<Button>("party-configure").enabledInHierarchy, "Grouped million-chip input was rejected.");
                chips.value = "1375";
                root.Q<TextField>("party-planned-hands").value = "2";
                root.Q<DropdownField>("party-blind-interval").index = 1;
                root.Q<DropdownField>("party-turn-seconds").index = 2;
                var nextHandDropdown = root.Q<DropdownField>("party-next-hand-seconds");
                RequireSmoke(nextHandDropdown != null && nextHandDropdown.choices.Count == 3 && nextHandDropdown.index == 0,
                    "Host room options did not expose the 5s/8s/manual next-hand dropdown.");
                Click("party-configure");
            }

            yield return Until(() => client?.Snapshot?.Settings.Hands == 2 && client.Snapshot.Settings.BlindInterval == 2 &&
                client.Snapshot.Settings.StartingChips == 1375 && client.Snapshot.Settings.TurnSeconds == 0,
                "The host's settings did not reach both clients.");
            bool flowers = false;
            bool egg = false;
            bool coffee = false;
            bool phrase = false;
            client.Social += evt =>
            {
                flowers |= !evt.Phrase && evt.Value == (int)PartyProp.Flowers && evt.From == 0 && evt.Target == 1;
                egg |= !evt.Phrase && evt.Value == (int)PartyProp.Egg && evt.From == 1 && evt.Target == 0;
                coffee |= !evt.Phrase && evt.Value == (int)PartyProp.Coffee && evt.From == 1 && evt.Target == 0;
                phrase |= evt.Phrase && evt.Value == 2 && evt.From == 1;
            };
            Click("party-ready");
            if (owner)
            {
                yield return Until(() => root.Q<Button>("party-start")?.enabledInHierarchy == true, "Both players did not become ready.");
                Click("party-start");
            }

            yield return Until(() => client?.Snapshot?.Phase == PartyPhase.Playing, "The first hand failed to deal.");
            RequireSmoke(root.Query<VisualElement>(className: "party-ring-seat").ToList().Count == 8 &&
                root.Q(className: "party-table-heading") != null,
                "The eight-seat ring or blind header was not present.");
            yield return new WaitForEndOfFrame();
            if (Screen.width >= 720 && Screen.width < 1000)
            {
                double scale = Screen.width / menuRoot.worldBound.width;
                RequireSmoke(menuRoot.ClassListContains("party-compact") && scale >= .8,
                    "The compact table was scaled down to fit the desktop-width layout.");
                Debug.Log($"CASINO_LAUNCH_SMOKE compact table UI scale {scale:F3} at {Screen.width} x {Screen.height}.");
            }

            if (owner)
            {
                yield return CaptureSmoke("lan-table");
                RequireSmoke(client.Snapshot.Me == 0 && root.Q<Slider>("party-raise-slider") != null, "Host raise controls are missing.");
                PartySnapshot live = client.Snapshot;
                OpenMenuOverlay("settings");
                RequireSmoke(overlayPage == GlobalPage.Settings && displayed == live &&
                    turnReminder.style.display.value == DisplayStyle.Flex, "Opening settings interrupted the live table or hid the turn reminder.");
                Click("global-overlay-turn");
                var amount = root.Q<TextField>("party-raise-amount");
                string minimum = amount.value;
                var chip = root.Query<Button>(className: "party-bet-chip").First();
                Click(chip.name);
                RequireSmoke(long.Parse(amount.value) > long.Parse(minimum), "Clicking a denomination did not stack the wager.");
                Click("party-all-in");
                RequireSmoke(long.Parse(amount.value) == client.Snapshot.MaximumRaiseTo, "All-in sizing disagrees with the legal maximum.");
                Click("party-seat-1");
                RequireSmoke(playerDetails.Q(className: "phase-privacy-lock") != null &&
                    playerDetails.Query<Button>(className: "party-prop-tile").ToList().Count == 12,
                    "The guest's private LAN career or the 12-prop grid did not mount.");
                Click("room-career-solo");
                RequireSmoke(playerDetails.Q(className: "phase-privacy-lock") != null,
                    "The guest's private solo career did not show its lock.");
                Click("party-mute-player-effects");
                RequireSmoke(IsPlayerEffectsMuted(client.Snapshot.Seats[1]), "Per-player effect mute toggle did not enable.");
                Click("party-mute-player-effects");
                RequireSmoke(!IsPlayerEffectsMuted(client.Snapshot.Seats[1]), "Per-player effect mute toggle did not disable.");
                yield return CaptureSmoke("lan-card");
                Click("party-prop-0");
            }
            else
            {
                Click("party-phrase-2");
                Click("party-chat-handle");
                var chatField = root.Q<TextField>("party-chat-input");
                RequireSmoke(chatField != null && string.IsNullOrEmpty(chatField.value) &&
                    chatField.textEdition.placeholder == "输入消息，Enter 发送…" && !chatField.textEdition.hidePlaceholderOnFocus,
                    "The empty chat field did not keep its send hint on focus.");
                chatField.value = "你好牌桌";
                Click("party-chat-send");
                Click("party-chat-close");
            }

            yield return Until(() => flowers && phrase && partyEffects.Q<Label>(className: "party-effect-bubble") != null &&
                chatHistory.Any(entry => entry.Kind == ChatEntryKind.Player && entry.Text == "你好牌桌"),
                "Both clients did not receive and mount the synchronized prop, phrase, and free-text chat.");
            if (owner)
            {
                launchSmokeFocused = false;
                RequireSmoke(unreadChatCount > 0, "Collapsed chat drawer did not track unread messages.");
                Click("party-chat-handle");
                RequireSmoke(chatDrawerOpen && unreadChatCount == 0, "Opening chat drawer did not clear unread badge.");
                yield return new WaitForSecondsRealtime(.28f);
                var chatPanel = chatDrawerWrap.Q(className: "party-chat-panel");
                Rect chatBounds = chatPanel.worldBound;
                Rect roomViewport = menuRoot.Q<ScrollView>(className: "party-scroll").worldBound;
                RequireSmoke(!chatBounds.Overlaps(roomViewport) &&
                    chatPanel.Contains(menuRoot.panel.Pick(chatBounds.center)),
                    "The expanded chat drawer overlaps the room viewport or passes pointer events through it.");
                yield return CaptureSmoke("lan-chat-open");
                root.Q<TextField>("party-chat-input").value = "欢迎光临";
                Click("party-chat-send");
                Click("party-chat-close");
                yield return CaptureSmoke("lan-social");
            }
            else
            {
                yield return Until(() => chatHistory.Any(entry => entry.Kind == ChatEntryKind.Player && entry.Text == "欢迎光临"),
                    "Guest did not receive host chat reply.");
                yield return Until(() => now >= nextSocialAt + .15, "The guest's prop cooldown did not expire.");
                Click("party-seat-0");
                Click("party-prop-3");
            }
            yield return Until(() => egg && (!owner || activeMotions.Count > 0 || HasPropBubble("扔鸡蛋")),
                "The egg prop from the guest was not delivered and rendered on both players.");
            if (owner)
            {
                yield return Until(() => controller.Audio.LastCue == CasinoSoundCue.PartyEgg,
                    "The live guest prop did not dispatch its sound on the host.");
                RequireSmoke(backgroundProp is { }, "The unfocused host did not retain the incoming effect.");
                double visibleUntil = backgroundProp.Value.VisibleUntil;
                yield return Until(() => now > visibleUntil && !HasPropBubble("扔鸡蛋"),
                    "The original presentation did not end before the focus-return check.");
                int beforeReplay = controller.Audio.CueCount;
                launchSmokeFocused = true;
                yield return Until(() => HasPropBubble("扔鸡蛋") && controller.Audio.CueCount > beforeReplay &&
                    controller.Audio.LastCue == CasinoSoundCue.PartyEgg && backgroundProp == null,
                    "The effect did not replay visually and dispatch sound when the host resumed focus.");
                launchSmokeFocused = null;
                root.Q<TextField>("party-raise-amount").value = (client.Snapshot.MinimumRaiseTo + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                Click("party-raise");
            }

            for (int hand = 1; hand <= 5; hand++)
            {
                int expectedHand = hand;
                yield return Until(() => client.Snapshot.Hand == expectedHand && client.Snapshot.Phase == PartyPhase.Playing,
                    "A new hand did not reach both clients.");
                if (hand == 3)
                {
                    PartySnapshot continued = client.Snapshot;
                    RequireSmoke(continued.PlannedHands == 5 && continued.Button == 0 &&
                        continued.BlindLevel == 2 && continued.SmallBlind == 8 && continued.BigBlind == 15 &&
                        continued.Seats.Sum(seat => seat.Stack) + continued.Pot == 2_750 &&
                        blink?.text.StartsWith("涨盲", StringComparison.Ordinal) == true,
                        "The extra game did not preserve the dealer, chips, and automatic blind counter.");
                    if (owner)
                        yield return CaptureSmoke("lan-blinds-up");
                }

                int actedRevision = -1;
                double actionDeadline = Time.realtimeSinceStartupAsDouble + 12;
                while (client.Snapshot.Phase == PartyPhase.Playing && Time.realtimeSinceStartupAsDouble < actionDeadline)
                {
                    PartySnapshot state = client.Snapshot;
                    RequireSmoke(state.Seats.Where(seat => seat.Hole != null).Select(seat => seat.Seat).SequenceEqual(new[] { state.Me }),
                        "A hidden opposing card arrived before showdown.");
                    if (state.Turn == state.Me && state.Revision != actedRevision)
                    {
                        actedRevision = state.Revision;
                        Click(state.ToCall > 0 ? "party-call" : "party-check");
                    }
                    yield return null;
                }

                PartySnapshot settled = client.Snapshot;
                RequireSmoke(settled.Phase != PartyPhase.Playing && settled.Showdown && settled.Board.Length == 5 &&
                    settled.Seats.Sum(seat => seat.Stack) == 2_750 && settled.Pot == settled.Pots.Sum(pot => pot.Amount) &&
                    profile.Recent.Any(record => record.Id.EndsWith("-" + expectedHand, StringComparison.Ordinal) && record.Board.Length == 5),
                    "The TCP hand did not reach a zero-rake showdown with a saved hand record.");

                if (hand == 1)
                {
                    double settledAt = now;
                    RequireSmoke(settled.Phase == PartyPhase.BetweenHands && settled.NextHandCountdown > 0,
                        "The first showdown did not open the timed next-hand interval.");
                    if (!owner)
                    {
                        yield return Until(() => now >= nextSocialAt + .1, "The guest prop cooldown did not expire after showdown.");
                        Click("party-seat-0");
                        Click("party-prop-4");
                    }
                    else
                        yield return Until(() => HasPropBubble("泼冰水桶") && controller.Audio.LastCue == CasinoSoundCue.PartyIce,
                            "The guest prop did not render and dispatch sound during the host showdown interval.");
                    yield return Until(() => client.Snapshot.Hand == 2, "The five-second timer did not deal without confirmations.");
                    RequireSmoke(now - settledAt >= 4.5, "The five-second timer dealt too early.");
                }
                else if (hand == 2)
                {
                    RequireSmoke(settled.Phase == PartyPhase.Finished && PartyHonors.IsUnlocked("lan_FirstMatch") &&
                        settled.Standings.Length == 2, "Settlement ledger or first-match medal was missing.");
                    if (owner)
                    {
                        yield return Until(() => HasPropBubble("送鲜花") && controller.Audio.LastCue == CasinoSoundCue.PartyFlowers,
                            "The guest prop did not render and dispatch sound on the host standings.");
                        Click("party-seat-1");
                        Click("party-mute-player-effects");
                        Click("party-card-close");
                        yield return Until(() => coffee, "The muted guest's prop did not reach the host.");
                        yield return new WaitForSecondsRealtime(.55f);
                        RequireSmoke(controller.Audio.LastCue != CasinoSoundCue.PartyCoffee &&
                            !combos.Any(combo => combo.Social.Value == (int)PartyProp.Coffee) && !HasPropBubble("热咖啡"),
                            "A muted prop still produced feedback on the host.");
                        Click("party-seat-1");
                        Click("party-mute-player-effects");
                        Click("party-card-close");
                        Click("party-vote-yes");
                        yield return Until(() => client.Snapshot.VoteSeconds >= 0, "The host's vote did not open.");
                        yield return CaptureSmoke("lan-vote");
                    }
                    else
                    {
                        yield return Until(() => now >= nextSocialAt + .1, "The guest could not send a standings prop.");
                        Click("party-seat-0");
                        Click("party-prop-0");
                        yield return Until(() => now >= nextSocialAt + .2, "The guest could not send the next standings prop.");
                        Click("party-seat-0");
                        Click("party-prop-1");
                        yield return Until(() => client.Snapshot.VoteSeconds >= 0 && client.Snapshot.Seats[0].Vote == PartyVote.Yes,
                            "The guest did not see the host's vote.");
                        yield return new WaitForSecondsRealtime(1.1f);
                        Click("party-vote-yes");
                    }
                }
                else if (hand < 5)
                {
                    yield return new WaitForSecondsRealtime(.35f);
                    if (client.Snapshot.Phase == PartyPhase.BetweenHands && !client.Snapshot.Seats[client.Snapshot.Me].NextReady)
                        Click("party-next");
                }
            }

            RequireSmoke(PartyHonors.GetStatus("lan_Extension").Progress == 1, "An accepted extension was not credited once.");
            if (owner)
            {
                yield return CaptureSmoke("lan-settlement");
                yield return new WaitForSecondsRealtime(.6f);
                Click("party-return-room");
                Click("party-confirm-return");
            }
            yield return Until(() => client.Snapshot.Phase == PartyPhase.Waiting && client.Snapshot.Hand == 0 &&
                client.Snapshot.Seats.Count(seat => seat.Profile != null && seat.Connected && !seat.Ready) == 2,
                "Clients did not return to the same ready room.");
            if (owner)
            {
                root.Q<DropdownField>("party-next-hand-seconds").index = 2;
                Click("party-configure");
            }
            yield return Until(() => client.Snapshot.Settings.NextHandSeconds == 0, "Manual cadence did not reach both clients.");
            Click("party-ready");
            if (owner)
            {
                yield return Until(() => root.Q<Button>("party-start")?.enabledInHierarchy == true, "The new match could not ready.");
                Click("party-start");
            }
            yield return Until(() => client.Snapshot.Phase == PartyPhase.Playing, "The manual match could not deal.");
            while (client.Snapshot.Phase == PartyPhase.Playing)
            {
                PartySnapshot state = client.Snapshot;
                if (state.Turn == state.Me)
                {
                    Click(state.ToCall > 0 ? "party-call" : "party-check");
                    yield return Until(() => client.Snapshot.Revision != state.Revision || client.Snapshot.Phase != PartyPhase.Playing,
                        "Manual match action did not advance.");
                }
                yield return null;
            }
            RequireSmoke(client.Snapshot is { Phase: PartyPhase.BetweenHands, NextHandCountdown: -1 },
                "The manual match installed a countdown.");
            if (owner)
                Click("party-next");
            yield return Until(() => client.Snapshot.Seats[0].NextReady, "The host's manual confirmation was not synchronized.");
            yield return new WaitForSecondsRealtime(owner ? 5.1f : 5.5f);
            RequireSmoke(client.Snapshot.Phase == PartyPhase.BetweenHands && client.Snapshot.Hand == 1 &&
                !client.Snapshot.Seats[1].NextReady, "Manual mode dealt before the guest confirmed.");
            if (!owner)
                Click("party-next");
            yield return Until(() => client.Snapshot is { Phase: PartyPhase.Playing, Hand: 2 },
                "Manual unanimity did not start the second hand.");
            if (owner)
            {
                if (client.Snapshot.Turn == client.Snapshot.Me)
                    Click("party-call");
                yield return Until(() => client.Snapshot.Phase == PartyPhase.Finished && !client.Snapshot.Seats[1].Connected,
                    "Closing the guest on their turn did not settle the hand and match.");
                RequireSmoke(client.Snapshot.Seats[1].Folded && !client.Snapshot.Showdown && client.Snapshot.Seats[1].Hole == null &&
                    client.Snapshot.Seats.Sum(seat => seat.Stack) == 2_750, "Disconnect folded incorrectly or lost chips.");
                OpenMenuTopBarExit();
                Click("main-multiplayer");
                Click("lan-host");
                yield return Until(() => client?.Snapshot?.Phase == PartyPhase.Waiting, "The host could not reopen a room.");
                RequireSmoke(host.Port == port, "The closed room's TCP port could not be reused.");
                OpenMenuTopBarExit();
                Click("main-solo");
                RequireSmoke(controller.Floor == floor && controller.Floor.Patrons.Count == 30 &&
                    controller.Balance == soloBalance && controller.RoundsPlayed == soloHands &&
                    controller.Achievements.TotalSettledRounds == soloHonors && controller.SeatedTable == null,
                    "The LAN matches changed the solo wallet, floor instance, or round history.");
                soloCues = controller.Audio.CueCount;
                controller.Audio.PlayParty(CasinoSoundCue.PartyEgg);
                controller.Audio.Play(CasinoSoundCue.CardDeal);
                RequireSmoke(controller.Audio.CueCount == soloCues + 1 && controller.Audio.LastCue == CasinoSoundCue.CardDeal,
                    "The solo presentation did not resume or accepted LAN effects.");
            }
            else
                yield return Until(() => client.Snapshot.Phase == PartyPhase.Playing && client.Snapshot.Turn == client.Snapshot.Me,
                    "The guest could not close on their own turn.");
            ReportSmoke(mode + ", profiles 1/2, custom avatar and cosmetics, chat, five-second timer and manual unanimity, props and mute, +3 vote, blind rise, history and honors, 2,750 conserved chips" +
                (owner ? ", guest disconnect, TCP port reuse and solo return" : ", closed on the guest's turn"));
            FinishSmoke();
        }

        private IEnumerator Until(Func<bool> ready, string failure)
        {
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!ready() && Time.realtimeSinceStartupAsDouble < end)
                yield return null;
            RequireSmoke(ready(), client?.Error == null ? failure : failure + " " + client.Error);
        }

        private IEnumerator VerifySoloFloorLayout(string captureName)
        {
            Click("nav-floor");
            foreach (string hall in new[] { "mainconcourse", "holdemrooms", "pavilionsalon", "goldenreelarcade", "overview" })
            {
                Click("floor-hall-" + hall);
                yield return new WaitForEndOfFrame();
                VerifyFloorPanels("floor-blueprint-map");
                if (hall == "mainconcourse")
                {
                    VisualElement selected = root.Query<BlueprintTableNode>(className: "choice-selected").First();
                    RequireSmoke(selected != null && selected.resolvedStyle.borderTopColor == (Color)new Color32(250, 222, 152, 255),
                        "The selected table highlight is not applied to its outer border.");
                }
                if (hall == "overview")
                {
                    foreach (Label blinds in root.Query<Label>(className: "blueprint-alcove-blinds").ToList())
                        RequireSmoke(blinds.resolvedStyle.whiteSpace == WhiteSpace.Normal,
                            "Poker stake ranges cannot wrap inside the overview cards.");
                }
                if (hall is "mainconcourse" or "overview")
                    yield return CaptureSmoke(captureName + "-" + hall);
            }
            Click("floor-mode-list");
            yield return new WaitForEndOfFrame();
            VerifyFloorPanels("floor-list-view");
            yield return CaptureSmoke(captureName + "-list");
            Click("floor-mode-map");
            Click("floor-hall-mainconcourse");
            Click("nav-lobby");
            Debug.Log($"CASINO_LAUNCH_SMOKE floor layout {Screen.width} × {Screen.height} ({Screen.fullScreenMode}).");
        }

        private void VerifyFloorPanels(string viewName)
        {
            VisualElement view = root.Q(viewName);
            VisualElement inspector = root.Q("floor-inspector-panel");
            Rect workspace = view.worldBound;
            Rect details = inspector.worldBound;
            Rect frame = soloRoot.worldBound;
            RequireSmoke(view.resolvedStyle.display == DisplayStyle.Flex && workspace.width > 0 && details.width > 0 &&
                !workspace.Overlaps(details) && workspace.xMin >= frame.xMin - 1 && details.xMin >= frame.xMin - 1 &&
                workspace.xMax <= frame.xMax + 1 && details.xMax <= frame.xMax + 1,
                $"The {viewName} and inspector overlap or clip horizontally at {Screen.width} × {Screen.height}.");
        }

        private bool HasPropBubble(string text) =>
            partyEffects.Query<Label>(className: "party-impact-badge").ToList()
                .Any(label => label.text.Contains(text, StringComparison.Ordinal));

        private static IEnumerator CaptureSmoke(string name)
        {
#if !UNITY_EDITOR
            string directory = SmokeSavePath(Environment.GetCommandLineArgs());
            Directory.CreateDirectory(directory);
            yield return new WaitForEndOfFrame();
            var capture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            capture.ReadPixels(new Rect(0, 0, capture.width, capture.height), 0, 0, false);
            Color32[] pixels = capture.GetPixels32();
            var row = new byte[capture.width * 3];
            using (FileStream file = File.Create(Path.Combine(directory, name + ".ppm")))
            {
                byte[] header = Encoding.ASCII.GetBytes($"P6\n{capture.width} {capture.height}\n255\n");
                file.Write(header, 0, header.Length);
                for (int y = capture.height - 1; y >= 0; y--)
                {
                    for (int x = 0; x < capture.width; x++)
                    {
                        Color32 pixel = pixels[y * capture.width + x];
                        row[3 * x] = pixel.r;
                        row[3 * x + 1] = pixel.g;
                        row[3 * x + 2] = pixel.b;
                    }
                    file.Write(row, 0, row.Length);
                }
            }
            UnityEngine.Object.Destroy(capture);
#endif
            yield return null;
        }

        private void Click(string name)
        {
            VisualElement scope = overlayPage.HasValue ? overlayRoot :
                soloRoot.style.display.value == DisplayStyle.Flex ? soloRoot : menuRoot;
            Button button = scope.Q<Button>(name) ?? root.Q<Button>(name);
            RequireSmoke(button != null && button.enabledInHierarchy && button.panel != null, "Button unavailable: " + name);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private void OpenMenuOverlay(string tab)
        {
            Click("nav-avatar-capsule");
            Click("nav-" + tab);
        }

        private void OpenMenuTopBarExit()
        {
            Click("nav-avatar-capsule");
            Click("nav-main-menu");
        }

        private void SendSmokeKey(KeyCode key)
        {
            using var keyDown = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = key });
            var focused = root.panel?.focusController?.focusedElement as VisualElement ?? root;
            keyDown.target = focused;
            focused.SendEvent(keyDown);
        }

        private static void RequireSmoke(bool success, string reason)
        {
            if (success)
                return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorApplication.Exit(1);
#else
            Application.Quit(1);
#endif
            throw new InvalidOperationException("CASINO_LAUNCH_SMOKE FAIL: " + reason);
        }

        private static void ReportSmoke(string scope)
        {
            Debug.Log("CASINO_LAUNCH_SMOKE PASS: " + CasinoController.Version + " · " + scope);
        }

        private static void FinishSmoke()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.runInBackground = true;
            Application.Quit();
#endif
        }
    }
}
