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
                Click("lan-host");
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
                root.Q<TextField>("party-planned-hands").value = "1";
                Click("party-configure");
            }

            yield return Until(() => client?.Snapshot?.Settings.Hands == 1, "The host's settings did not reach both clients.");
            Click("party-ready");
            if (owner)
            {
                yield return Until(() => root.Q<Button>("party-start")?.enabledInHierarchy == true, "Both players did not become ready.");
                Click("party-start");
            }

            yield return Until(() => client?.Snapshot?.Phase == PartyPhase.Playing, "The first hand failed to deal.");
            if (owner)
                yield return CaptureSmoke("lan-table");
            int actedRevision = -1;
            double actionDeadline = Time.realtimeSinceStartupAsDouble + 16;
            while (client?.Snapshot?.Phase == PartyPhase.Playing && Time.realtimeSinceStartupAsDouble < actionDeadline)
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

            PartySnapshot final = client?.Snapshot;
            RequireSmoke(final?.Phase == PartyPhase.Finished && final.Showdown && final.Board.Length == 5 &&
                final.Seats.Sum(seat => seat.Stack) == 10_000 && final.Pot == final.Pots.Sum(pot => pot.Amount) &&
                profile.Recent.Any(record => record.Id.EndsWith("-1", StringComparison.Ordinal) && record.Board.Length == 5),
                "The TCP match did not reach a zero-rake showdown with a saved hand record.");
            ReportSmoke(mode + ", 2 real TCP clients, showdown, history and 10,000 conserved chips");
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
