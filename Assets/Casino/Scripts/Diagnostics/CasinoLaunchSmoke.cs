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
                ReportSmoke("solo menu, profiles, 10 games, 86 tables, settings and honors");
                yield return null;
                FinishSmoke();
                yield break;
            }

            bool owner = mode == "lan-host";
            RequireSmoke(slot == (owner ? 7 : 8), "The launcher did not forward the requested profile slot.");
            Click("main-multiplayer");
            if (owner)
            {
                Click("lan-host");
                Debug.Log("CASINO_LAUNCH_SMOKE listening at TCP " + host?.Port);
            }
            else if (mode == "lan-direct")
                Click("lan-join");
            else
            {
                yield return Until(() => discovery?.Rooms.Any(room => room.Summary.Name == "雅局玩家 7" &&
                    room.Summary.Phase == PartyPhase.Waiting) == true, "No UDP announcement received from the host.");
                LanDiscovery.Room room = discovery.Rooms.First(item => item.Summary.Name == "雅局玩家 7");
                Click("lan-discovered-" + room.Summary.Id);
                Debug.Log("CASINO_LAUNCH_SMOKE received UDP announcement and selected the discovered room.");
            }

            yield return Until(() => client?.Snapshot?.Seats.Count(seat => seat.Profile != null) == 2, "Two TCP clients did not seat.");
            if (owner)
            {
                root.Q<TextField>("party-planned-hands").value = "2";
                root.Q<DropdownField>("party-blind-interval").index = 1;
                Click("party-configure");
            }

            yield return Until(() => client?.Snapshot?.Settings.Hands == 2 && client.Snapshot.Settings.BlindInterval == 2,
                "The host's settings did not reach both clients.");
            bool flowers = false;
            bool phrase = false;
            client.Social += evt =>
            {
                flowers |= !evt.Phrase && evt.Value == (int)PartyProp.Flowers && evt.From == 0 && evt.Target == 1;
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

            for (int hand = 1; hand <= 5; hand++)
            {
                int expectedHand = hand;
                yield return Until(() => client.Snapshot.Hand == expectedHand && client.Snapshot.Phase == PartyPhase.Playing,
                    "A new hand did not reach both clients.");
                if (hand == 3)
                {
                    PartySnapshot continued = client.Snapshot;
                    RequireSmoke(continued.PlannedHands == 5 && continued.Button == 0 &&
                        continued.BlindLevel == 2 && continued.SmallBlind == 38 && continued.BigBlind == 75 &&
                        continued.Seats.Sum(seat => seat.Stack) + continued.Pot == 10_000 &&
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
                    settled.Seats.Sum(seat => seat.Stack) == 10_000 && settled.Pot == settled.Pots.Sum(pot => pot.Amount) &&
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
            ReportSmoke(mode + ", 2 TCP clients, social effects, +3 vote, blind rise, achievements, room return and 10,000 conserved chips");
            // Give the other executable time to consume its final snapshot before the host closes.
            yield return new WaitForSecondsRealtime(1);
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
