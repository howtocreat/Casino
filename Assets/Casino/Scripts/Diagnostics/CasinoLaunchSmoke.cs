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
        internal static string SmokeMode(string[] args)
        {
            int index = Array.IndexOf(args, "-casino-smoke");
            if (index < 0 || index + 1 >= args.Length)
                return null;
            string mode = args[index + 1];
            return mode == "solo" || mode == "lan-host" || mode == "lan-guest" || mode == "lan-direct" ? mode : null;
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
            if (mode == "solo")
            {
                yield return CaptureSmoke("main-menu");
                Click("main-profile");
                RequireSmoke(menuRoot.name == "player-profile" && root.Query<Button>(className: "party-avatar-option").ToList().Count == 12,
                    "The profile did not mount all twelve badges.");
                yield return CaptureSmoke("profile");
                Click("profile-slot-2");
                RequireSmoke(slot == 2 && profile?.PlayerId != null, "Profile switching failed.");
                Click("party-back");
                Click("main-solo");
                RequireSmoke(soloRoot.style.display.value == DisplayStyle.Flex && root.Q("nav-lobby") != null &&
                    controller.ActivePage == CasinoPage.Lobby && controller.Floor.Tables.Count == 86 &&
                    controller.Floor.Tables.Select(table => table.Game).Distinct().Count() == 10, "The single-player floor did not mount.");
                Click("nav-main-menu");
                RequireSmoke(menuRoot.name == "main-menu", "The floor could not return to the main menu.");
                Click("main-settings");
                RequireSmoke(controller.ActivePage == CasinoPage.Settings, "Settings failed to open from the main menu.");
                bool blocked = controller.BlockPranks;
                Click("toggle-pranks");
                RequireSmoke(controller.BlockPranks != blocked, "The prank preference did not toggle.");
                Click("nav-main-menu");
                Click("main-achievements");
                RequireSmoke(controller.ActivePage == CasinoPage.Achievements, "The hall of honors failed to open from the main menu.");
                Click("nav-main-menu");
                int audioSources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length;
                long memoryBefore = GC.GetTotalMemory(forceFullCollection: true);
                for (int i = 0; i < 12; i++)
                {
                    Click("main-solo");
                    Click("nav-main-menu");
                    Click("main-multiplayer");
                    Click("party-back");
                    yield return null;
                    RequireSmoke(root.childCount == 2 && client == null && host == null && beacon == null && discovery == null &&
                        displayed == null && pendingSocial.Count == 0 &&
                        UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length == audioSources,
                        "Repeated mode changes retained a network endpoint, room view, or additional audio source.");
                }
                long memoryAfter = GC.GetTotalMemory(forceFullCollection: true);
                Debug.Log($"CASINO_LAUNCH_SMOKE 12 mode cycles: managed heap {memoryBefore:N0} → {memoryAfter:N0} bytes.");
                ReportSmoke("solo menu, profiles, 10 games, 86 tables, settings, honors and 12 mode cycles");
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
            if (owner)
            {
                var chips = root.Q<TextField>("party-starting-chips");
                chips.value = "1,000,000";
                RequireSmoke(root.Q<Button>("party-configure").enabledInHierarchy, "Grouped million-chip input was rejected.");
                chips.value = "1375";
                root.Q<TextField>("party-planned-hands").value = "2";
                root.Q<DropdownField>("party-blind-interval").index = 1;
                Click("party-configure");
            }

            yield return Until(() => client?.Snapshot?.Settings.Hands == 2 && client.Snapshot.Settings.BlindInterval == 2 &&
                client.Snapshot.Settings.StartingChips == 1375,
                "The host's settings did not reach both clients.");
            bool flowers = false;
            bool egg = false;
            bool phrase = false;
            client.Social += evt =>
            {
                flowers |= !evt.Phrase && evt.Value == (int)PartyProp.Flowers && evt.From == 0 && evt.Target == 1;
                egg |= !evt.Phrase && evt.Value == (int)PartyProp.Egg && evt.From == 1 && evt.Target == 0;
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
                var amount = root.Q<TextField>("party-raise-amount");
                string minimum = amount.value;
                var chip = root.Query<Button>(className: "party-bet-chip").First();
                Click(chip.name);
                RequireSmoke(long.Parse(amount.value) > long.Parse(minimum), "Clicking a denomination did not stack the wager.");
                Click("party-all-in");
                RequireSmoke(long.Parse(amount.value) == client.Snapshot.MaximumRaiseTo, "All-in sizing disagrees with the legal maximum.");
                Click("party-seat-1");
                RequireSmoke(root.Q<Label>(className: "party-card-stats")?.text == "此玩家隐藏了战绩。", "Guest private career appeared in the name card.");
                yield return CaptureSmoke("lan-card");
                Click("party-prop-0");
            }
            else
                Click("party-phrase-2");

            yield return Until(() => flowers && phrase && partyEffects.Q<Label>(className: "party-effect-bubble") != null,
                "Both clients did not receive and mount the synchronized prop and phrase.");
            if (owner)
                yield return CaptureSmoke("lan-social");
            else
            {
                yield return Until(() => now >= nextSocialAt + .15, "The guest's prop cooldown did not expire.");
                Click("party-seat-0");
                Click("party-prop-3");
            }
            yield return Until(() => egg, "The egg prop from the guest was not delivered to both players.");
            if (owner)
            {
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

                if (hand == 2)
                {
                    RequireSmoke(settled.Phase == PartyPhase.Finished && PartyHonors.IsUnlocked("lan_FirstMatch") &&
                        settled.Standings.Length == 2, "Settlement ledger or first-match medal was missing.");
                    if (owner)
                    {
                        Click("party-vote-yes");
                        yield return Until(() => client.Snapshot.VoteSeconds >= 0, "The host's vote did not open.");
                        yield return CaptureSmoke("lan-vote");
                    }
                    else
                    {
                        yield return Until(() => client.Snapshot.VoteSeconds >= 0 && client.Snapshot.Seats[0].Vote == PartyVote.Yes,
                            "The guest did not see the host's vote.");
                        yield return new WaitForSecondsRealtime(1.1f);
                        Click("party-vote-yes");
                    }
                }
                else if (hand < 5 && owner)
                {
                    yield return new WaitForSecondsRealtime(.4f);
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
            Click("party-ready");
            if (owner)
            {
                yield return Until(() => root.Q<Button>("party-start")?.enabledInHierarchy == true, "The new match could not ready.");
                Click("party-start");
                yield return Until(() => client.Snapshot.Phase == PartyPhase.Playing, "The new match could not deal.");
                Click("party-call");
                yield return Until(() => client.Snapshot.Phase == PartyPhase.Finished && !client.Snapshot.Seats[1].Connected,
                    "Closing the guest on their turn did not settle the hand and match.");
                RequireSmoke(client.Snapshot.Seats[1].Folded && !client.Snapshot.Showdown && client.Snapshot.Seats[1].Hole == null &&
                    client.Snapshot.Seats.Sum(seat => seat.Stack) == 2_750, "Disconnect folded incorrectly or lost chips.");
                Click("party-back");
                Click("lan-host");
                yield return Until(() => client?.Snapshot?.Phase == PartyPhase.Waiting, "The host could not reopen a room.");
                RequireSmoke(host.Port == port, "The closed room's TCP port could not be reused.");
                Click("party-back");
                Click("party-back");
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
            ReportSmoke(mode + ", profiles 1/2, raise and calls, flowers and egg, +3 vote, blind rise, history and honors, 2,750 conserved chips" +
                (owner ? ", guest disconnect, TCP port reuse and solo return" : ", closed on the guest's turn"));
            FinishSmoke();
        }

        private IEnumerator Until(Func<bool> ready, string failure)
        {
            double end = Time.realtimeSinceStartupAsDouble + 20;
            while (!ready() && Time.realtimeSinceStartupAsDouble < end)
                yield return null;
            RequireSmoke(ready(), failure);
        }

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
            Button button = root.Q<Button>(name);
            RequireSmoke(button != null && button.enabledInHierarchy && button.panel != null, "Button unavailable: " + name);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private static void RequireSmoke(bool success, string reason)
        {
            if (success)
                return;
#if !UNITY_EDITOR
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
            Application.Quit();
#endif
        }
    }
}
