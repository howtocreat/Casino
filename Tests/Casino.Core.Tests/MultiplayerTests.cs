using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Casino;

internal static partial class RuleTests
{
    private static void TestPhysicalChips()
    {
        var random = new Random(112);
        foreach (int total in new[] { 1, 7, 2000, 5000, 10000, 50000, 176543, int.MaxValue })
        {
            (int sb, int bb) = PartySettings.RecommendBlinds(total);
            long[] stack = ChipStackAllocator.Allocate(total, sb, bb);
            Require(ChipStackAllocator.Value(stack) == total, "Allocation lost value.");
            Require(stack.All(count => count >= 0), "A chip count was negative.");
            if (total >= 2000)
            {
                Require(stack.Count(count => count > 0) >= 4 && stack[0] >= 5 && stack[1] >= 2,
                    "Expected multiple denominations and a reserve of ones and fives.");
                long[] sample = (long[])stack.Clone();
                for (int blind = 0; blind < 12; blind++)
                {
                    long[] paid = AutoChangeMaker.Pay(sample, sb, out bool broke);
                    Require(!broke && ChipStackAllocator.Value(paid) == sb, "Small blinds depleted their exact tender prematurely.");
                }
            }

            long remaining = total;
            while (remaining > 0)
            {
                long bet = Math.Min(remaining, 1 + (long)(remaining * random.NextDouble()));
                long[] payment = AutoChangeMaker.Pay(stack, bet, out _);
                remaining -= bet;
                Require(ChipStackAllocator.Value(payment) == bet && ChipStackAllocator.Value(stack) == remaining, "Chip payment lost value.");
            }
        }

        var smallest = new long[] { 0, 0, 1, 0, 1, 0, 0, 0, 0 };
        var amount = AutoChangeMaker.Pay(smallest, 7, out bool changed);
        Require(changed && amount[0] == 2 && amount[1] == 1 && smallest[4] == 1 && smallest[0] == 3,
            "Change must break the smallest useful available denomination and preserve the larger chip.");
        var insufficient = (long[])smallest.Clone();
        try { AutoChangeMaker.Pay(insufficient, 104, out _); }
        catch (ArgumentOutOfRangeException)
        {
            Require(smallest.SequenceEqual(insufficient), "Rejected payment mutated the stack.");
            return;
        }
        throw new InvalidOperationException("An unaffordable chip payment was accepted.");
    }

    private static void TestTournament()
    {
        var settings = new PartySettings { StartingChips = 13, SmallBlind = 1, BigBlind = 2, BlindInterval = 2, TurnSeconds = 0, Hands = 8 };
        Require(settings.Blinds(1) == (1, 2) && settings.Blinds(2) == (1, 2) &&
            settings.Blinds(3) == (2, 3) && settings.Blinds(5) == (2, 4), "Blind staircase did not advance on the configured hand.");
        Require(settings.Blinds(int.MaxValue) == (int.MaxValue - 1, int.MaxValue), "The blind staircase overflows.");

        HoldemPartyServer shortBlind = null;
        for (int seed = 0; seed < 50; seed++)
        {
            var candidate = StartedTable(3, settings, seed);
            Move(candidate, HoldemAction.Fold);
            Move(candidate, HoldemAction.Raise, 11);
            CallThrough(candidate);
            if (candidate.Snapshot(1, 0).Seats[1].Stack == 2)
            {
                shortBlind = candidate;
                break;
            }
        }
        Require(shortBlind != null, "Could not produce a two-chip short stack.");
        Require(shortBlind.NextHand(1, 1, 0), "Failed to deal hand two.");
        Move(shortBlind, HoldemAction.Fold);
        CallThrough(shortBlind);
        Require(shortBlind.NextHand(1, 2, 0), "Failed to deal the first raised-blind hand.");
        PartySnapshot hand = shortBlind.Snapshot(1, 0);
        Require(hand.BigBlind == 3 && hand.BigBlindSeat == 1 && hand.Seats[1].AllIn && hand.Seats[1].Paid == 2 &&
            hand.Seats[1].Stack == 0, "A short big blind did not post its stack and go all in.");
        CallThrough(shortBlind);
        PartySnapshot settled = shortBlind.Snapshot(1, 0);
        Require(settled.Pots.Length == 2 && settled.Pots[0].Amount == 6 &&
            settled.Seats.Sum(seat => seat.Stack) == shortBlind.TotalStartingChips, "Short-blind main and side pot did not reconcile.");

        HoldemPartyServer headsUp = null;
        for (int seed = 0; seed < 20; seed++)
        {
            var candidate = StartedTable(2, settings, seed);
            Move(candidate, HoldemAction.Raise, 13);
            Move(candidate, HoldemAction.Call);
            if (candidate.Phase == PartyPhase.Finished)
            {
                headsUp = candidate;
                break;
            }
        }
        Require(headsUp?.Hand == 1 && headsUp.Snapshot(1, 0).Seats.Count(seat => seat.Watching) == 1 &&
            !headsUp.NextHand(1, 1, 0), "Elimination did not retain the busted seat and finish early.");

        HoldemPartyServer threeHanded = null;
        for (int seed = 0; seed < 20; seed++)
        {
            var candidate = StartedTable(3, settings, seed);
            Move(candidate, HoldemAction.Fold);
            Move(candidate, HoldemAction.Raise, 13);
            Move(candidate, HoldemAction.Call);
            if (candidate.Snapshot(1, 0).Seats.Any(seat => seat.Watching))
            {
                threeHanded = candidate;
                break;
            }
        }
        Require(threeHanded != null && threeHanded.NextHand(1, 1, 0), "A bust-out wrongly ended a three-handed match.");
        PartySnapshot next = threeHanded.Snapshot(1, 0);
        PartySeatView watching = next.Seats.Single(seat => seat.Watching);
        Require(watching.Profile != null && watching.Stack == 0 && watching.Hole == null && next.Turn != watching.Seat,
            "The eliminated player did not remain a spectator in the next hand.");
    }

    private static void TestEightPlayerPots()
    {
        long[] initial = { 101, 203, 313, 421, 529, 631, 739, 847 };
        long[][] stacks = initial.Select(total => ChipStackAllocator.Allocate((int)total, 1, 2)).ToArray();
        var pot = new long[ChipStackAllocator.Denominations.Count];
        var round = new HoldemRound(new Random(576), initial.Select((total, index) => (index.ToString(), total)).ToArray(),
            0, collectChips: (seat, amount) => ChipStackAllocator.Add(pot, AutoChangeMaker.Pay(stacks[seat], amount, out _)));
        int guard = 0;
        while (round.Result == null && guard++ < 12)
        {
            Require(stacks.Sum(ChipStackAllocator.Value) + ChipStackAllocator.Value(pot) == initial.Sum(),
                "Table lost chips before settlement.");
            Require(round.CanRaise ? round.Act(round.Turn, HoldemAction.Raise, round.MaximumRaiseTo)
                : round.Act(round.Turn, HoldemAction.Call), "Eight-way all-in action rejected.");
        }
        Require(round.Showdown && round.Pots.Count == 7 && round.Rake == 0, "Expected seven contested contribution layers and zero rake.");
        Require(round.Seats.Sum(seat => seat.Payout) == ChipStackAllocator.Value(pot) &&
            round.Pots.Sum(pool => pool.Amount) == round.Pot && round.Seats.Sum(seat => seat.Chips) == initial.Sum(),
            "Eight-way payout, uncalled return or side-pot total failed conservation.");
        for (int seat = 0; seat < 8; seat++)
            ChipStackAllocator.Add(stacks[seat], AutoChangeMaker.Pay(pot, round.Seats[seat].Payout, out _));
        Require(ChipStackAllocator.Value(pot) == 0 && stacks.Select(ChipStackAllocator.Value)
            .SequenceEqual(round.Seats.Select(seat => seat.Chips)), "Physical payouts differ from the authoritative numeric stacks.");

        bool tied = false;
        for (int seed = 0; seed < 500 && !tied; seed++)
        {
            var split = new HoldemRound(new Random(seed), new[] { ("Button", 50L), ("Small", 50L), ("Big", 50L) }, 0,
                collectChips: (_, _) => { });
            Require(split.Act(0, HoldemAction.Raise, 4) && split.Act(1, HoldemAction.Fold) && split.Act(2, HoldemAction.Call),
                "Failed to produce the nine-chip tie fixture.");
            while (split.Result == null)
                Require(split.Act(split.Turn, HoldemAction.Check), "Fixture failed to check through.");
            if (split.Seats[0].Award == 0 || split.Seats[2].Award == 0)
                continue;
            Require(split.Seats[0].Award == 4 && split.Seats[2].Award == 5, "The odd chip must go to the first winner clockwise from the button.");
            tied = true;
        }
        Require(tied, "Tie fixture was never reached.");
    }

    private static void TestPartyPrivacy()
    {
        var settings = new PartySettings { TurnSeconds = 15, Hands = 5 };
        var table = StartedTable(3, settings, 925);
        for (int peer = 1; peer <= 3; peer++)
        {
            PartySnapshot visible = PartyJson.Decode<PartySnapshot>(PartyJson.Encode(table.Snapshot(peer, 0)));
            Require(visible.Seats.Where(seat => seat.Hole != null).Select(seat => seat.Seat).SequenceEqual(new[] { peer - 1 }),
                "Pre-showdown packet contained another player's hole cards.");
            Require(visible.Seats[0].Profile.Career == null && visible.Seats[1].Profile.Career != null &&
                visible.Seats.All(seat => seat.Profile?.Recent == null), "Privacy switch exposed the wrong career or private history.");
        }

        PartySnapshot before = table.Snapshot(1, 0);
        Require(!table.Act(2, before.Hand, before.Revision, HoldemAction.Fold, 0, 0) &&
            !table.Act(1, before.Hand, before.Revision - 1, HoldemAction.Fold, 0, 0), "A peer spoofed another seat or sent a stale action.");
        Require(table.Tick(15) && table.Snapshot(2, 15).Seats[0].Folded, "Timeout facing a wager did not fold.");
        Move(table, HoldemAction.Call, now: 15);
        Require(table.Tick(30) && table.Snapshot(2, 30).Street == (int)HoldemStreet.Flop,
            "Uncontested-to-check timeout failed to advance the street.");
        CallThrough(table, 30);
        PartySnapshot showdown = table.Snapshot(2, 30);
        Require(showdown.Showdown && showdown.Seats[0].Hole == null &&
            showdown.Seats[1].Hole?.Length == 2 && showdown.Seats[2].Hole?.Length == 2, "Showdown exposed folded cards or withheld live hands.");

        Require(table.NextHand(1, 1, 31) && table.Disconnect(3, 31), "Failed to disconnect an active player.");
        PartySnapshot disconnected = table.Snapshot(1, 31);
        Require(disconnected.Seats[2].Folded && !disconnected.Seats[2].Connected && disconnected.Seats[2].Hole == null,
            "A disconnected non-all-in seat was not immediately folded.");
        CallThrough(table, 31);
        Require(table.Snapshot(1, 31).Seats.Sum(seat => seat.Stack) == table.TotalStartingChips, "Disconnect leaked chips.");
    }

    private static void TestLoopbackMatches()
    {
        var watch = Stopwatch.StartNew();
        for (int count = 2; count <= 8; count++)
        {
            var network = new LoopbackTransport.Network();
            using var host = new PartyHost(new LoopbackTransport(network), 0, new HoldemPartyServer(new Random(119 + count)));
            PartyClient[] clients = Enumerable.Range(0, count)
                .Select(index => new PartyClient(new LoopbackTransport(network), TestProfile(index), index == 0 ? host.OwnerKey : null)).ToArray();
            using var stranger = new PartyClient(new LoopbackTransport(network), TestProfile(88));
            int[] records = new int[count];
            try
            {
                void Pump()
                {
                    foreach (PartyClient player in clients)
                        player.Pump(0);
                    host.Pump(0);
                    foreach (PartyClient player in clients)
                        player.Pump(0);
                }

                clients[0].Connect("loopback", host.Port, 0);
                Pump();
                for (int index = 1; index < count; index++)
                    clients[index].Connect("loopback", host.Port, 0);
                Pump();
                Require(clients.All(player => player.Snapshot.Seats.Count(seat => seat.Profile != null) == count), "Lobby roster desynchronized.");
                if (count == 8)
                {
                    stranger.Connect("loopback", host.Port, 0);
                    stranger.Pump(0);
                    Pump();
                    stranger.Pump(0);
                    Require(stranger.Closed && stranger.Snapshot == null, "A ninth player entered an eight-seat room.");
                    clients[1].Send(new PartyMessage { Kind = PartyMessageKind.Kick, Seat = 0 });
                    Pump();
                    Require(clients[1].Error != null && !clients[0].Closed, "A guest could invoke a host-only command.");
                }

                clients[0].Send(new PartyMessage { Kind = PartyMessageKind.Configure,
                    Settings = new PartySettings { StartingChips = 20000, TurnSeconds = 0, Hands = 2 } });
                Pump();
                for (int index = 0; index < count; index++)
                {
                    int seat = index;
                    clients[index].Result += result =>
                    {
                        Require(result.Hole?.Length == 2 && result.Board?.Length == 5, "Private hand record incomplete.");
                        records[seat]++;
                    };
                    clients[index].Send(new PartyMessage { Kind = PartyMessageKind.Ready, Ready = true });
                }
                Pump();
                clients[0].Send(new PartyMessage { Kind = PartyMessageKind.Start });
                Pump();
                int actions = 0;
                while (clients[0].Snapshot.Phase != PartyPhase.Finished && actions++ < 160)
                {
                    PartySnapshot table = clients[0].Snapshot;
                    long accounted = table.Seats.Sum(seat => seat.Stack) + (table.Phase == PartyPhase.Playing ? table.Pot : 0);
                    Require(accounted == count * 20000L, "Network snapshot did not conserve table chips.");
                    if (table.Phase == PartyPhase.BetweenHands)
                        clients[0].Send(new PartyMessage { Kind = PartyMessageKind.Next, Hand = table.Hand });
                    else
                    {
                        Require(clients.All(player => player.Snapshot.Seats.Count(seat => seat.Hole != null) == 1),
                            "Network packet exposed other players' holes.");
                        PartyClient active = clients[table.Turn];
                        active.Act(active.Snapshot.ToCall == 0 ? HoldemAction.Check : HoldemAction.Call);
                    }
                    Pump();
                }

                Require(clients.All(player => player.Snapshot.Phase == PartyPhase.Finished && player.Snapshot.Hand == 2 &&
                    player.Snapshot.Seats.Sum(seat => seat.Stack) == count * 20000L) && records.All(result => result == 2),
                    "Complete two-through-eight-player matches failed to settle, deliver history or conserve stacks.");
            }
            finally
            {
                foreach (PartyClient player in clients)
                    player.Dispose();
            }
        }
        Console.WriteLine($"Loopback: seven two-hand matches (2–8 players) in {watch.ElapsedMilliseconds} ms.");
    }

    private static void TestPartyProfiles()
    {
        string path = Path.Combine("Temp", "profile-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new PartyProfileStore(path);
            var profiles = Enumerable.Range(1, 8).Select(store.Load).ToArray();
            Require(profiles.Select(profile => profile.PlayerId).Distinct().Count() == 8, "Profile IDs are not unique.");
            var local = profiles[6];
            local.Nickname = "翡翠";
            local.Frame = 3;
            local.Avatar = 11;
            local.Title = AchievementTracker.Catalog[0].Id;
            local.PublicStats = true;
            store.Save(7, local);

            var record = new PartyHandRecord { TimeUtc = DateTimeOffset.UtcNow.ToString("O"), Hole = new[] { 0, 1 },
                Board = new[] { 2, 3, 4 }, Won = 5, Net = 3, Voluntary = true, Strength = 20, HandName = "高牌" };
            for (int hand = 0; hand < 45; hand++)
            {
                record = PartyJson.Decode<PartyHandRecord>(PartyJson.Encode(record));
                record.Id = hand.ToString();
                store.Record(7, local, record);
            }
            store.Record(7, local, record);
            PartyProfile loaded = store.Load(7);
            Require(loaded.PlayerId == local.PlayerId && loaded.Nickname == "翡翠" && loaded.Avatar == 11 && loaded.Frame == 3 &&
                loaded.Title == local.Title && loaded.PublicStats && loaded.Career.Hands == 45 && loaded.Career.Wins == 45 &&
                loaded.Career.Voluntary == 45 && loaded.Career.LargestWin == 5 && loaded.Career.BestHand == "高牌" &&
                loaded.Recent.Length == 30 && loaded.Recent[0].Id == "44" && loaded.Recent[29].Id == "15" &&
                store.Load(8).Career.Hands == 0, "Profile metadata and latest thirty records were not atomically persisted or isolated.");
            Require(PartyProfileStore.SlotFromArguments(new[] { "-profile", "8" }) == 8 &&
                PartyProfileStore.SlotFromArguments(new[] { "-profile", "9" }) == 1, "CLI profile selection failed.");
        }
        finally
        {
            if (Directory.Exists(path))
            {
                foreach (string file in Directory.GetFiles(path))
                    File.Delete(file);
                Directory.Delete(path);
            }
        }
    }

    private static void TestPartySocial()
    {
        var network = new LoopbackTransport.Network();
        var table = new HoldemPartyServer(new Random(139));
        using var host = new PartyHost(new LoopbackTransport(network), 0, table);
        using var owner = new PartyClient(new LoopbackTransport(network), TestProfile(0), host.OwnerKey);
        using var guest = new PartyClient(new LoopbackTransport(network), TestProfile(1));
        var ownerEvents = new System.Collections.Generic.List<PartySocialEvent>();
        var guestEvents = new System.Collections.Generic.List<PartySocialEvent>();
        owner.Social += ownerEvents.Add;
        guest.Social += guestEvents.Add;
        owner.Connect("loopback", host.Port, 0);
        Pump(0);
        guest.Connect("loopback", host.Port, 0);
        Pump(0);
        PartySnapshot waiting = owner.Snapshot;
        owner.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Coffee, Seat = 1 });
        owner.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Egg, Seat = 1 });
        Pump(0);
        Require(ownerEvents.Count == 1 && guestEvents.Count == 1 && guestEvents[0].From == 0 && guestEvents[0].Target == 1 &&
            guestEvents[0].Value == (int)PartyProp.Coffee && owner.Snapshot == waiting && owner.Error != null,
            "A waiting-room prop was unsynchronized, bypassed cooldown, or forced a betting snapshot.");
        Require(!table.Interact(2, false, (int)PartyProp.Fan, 1, 2) && !table.Interact(2, false, 6, 0, 2) &&
            !table.Interact(2, true, 0, -1, 2), "The host accepted a self-target, invalid prop, or waiting-room table phrase.");

        owner.Send(new PartyMessage { Kind = PartyMessageKind.Configure, Settings = new PartySettings
            { StartingChips = 50, SmallBlind = 25, BigBlind = 50, TurnSeconds = 0 } });
        owner.Send(new PartyMessage { Kind = PartyMessageKind.Ready, Ready = true });
        guest.Send(new PartyMessage { Kind = PartyMessageKind.Ready, Ready = true });
        Pump(2);
        owner.Send(new PartyMessage { Kind = PartyMessageKind.Start });
        Pump(2);
        CallThrough(table, 2);
        PartySnapshot final = table.Snapshot(1, 2);
        Require(final.Phase == PartyPhase.Finished && final.Seats.Any(seat => seat.Profile != null && seat.Watching),
            "Spectator interaction fixture failed to bust a seat.");
        PartyClient spectator = final.Seats[0].Watching ? owner : guest;
        PartyClient winner = final.Seats[0].Watching ? guest : owner;
        int winnerSeat = final.Seats[0].Watching ? 1 : 0;
        spectator.Send(new PartyMessage { Kind = PartyMessageKind.Phrase, Action = 7, Seat = winnerSeat });
        winner.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Champagne, Seat = 1 - winnerSeat });
        spectator.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Egg, Seat = winnerSeat });
        Pump(3);
        Require(ownerEvents.Count == 3 && guestEvents.Count == 3 && ownerEvents.Any(evt => evt.Phrase && evt.Value == 7 &&
            evt.From == 1 - winnerSeat && evt.Target == -1) && guestEvents.Any(evt => !evt.Phrase && evt.Target == 1 - winnerSeat),
            "An eliminated spectator could not send a synchronized phrase or receive a prop under the shared cooldown.");
        spectator.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Egg, Seat = winnerSeat });
        Pump(5);
        Require(ownerEvents.Count == 4 && guestEvents.Count == 4 && ownerEvents[3].Target == winnerSeat &&
            table.Snapshot(1, 5).Seats.Sum(seat => seat.Stack) == 100, "Spectator prop did not synchronize, or modified chips.");

        void Pump(double now)
        {
            owner.Pump(now);
            guest.Pump(now);
            host.Pump(now);
            owner.Pump(now);
            guest.Pump(now);
        }
    }

    private static void TestPartyExtension()
    {
        var table = StartedTable(4, new PartySettings { Hands = 2, BlindInterval = 2, TurnSeconds = 0 }, 181);
        var recordIds = new System.Collections.Generic.HashSet<string>();
        table.HandSettled += (peer, record) => { if (peer == 1) Require(recordIds.Add(record.Id), "Repeated hand ID in the same room."); };
        CallThrough(table);
        Require(table.NextHand(1, 1, 1), "Second hand could not start.");
        CallThrough(table, 1);
        PartySnapshot settled = table.Snapshot(1, 1);
        Require(settled.Phase == PartyPhase.Finished && settled.BlindLevel == 1 && settled.HandsToBlind == 1 &&
            settled.NextSmallBlind == 38 && settled.NextBigBlind == 75 &&
            settled.Standings.Length == 4 && settled.Standings.Sum(row => row.Net) == 0 &&
            settled.Standings.All(row => row.Stack == settled.Seats[row.Seat].Stack), "Result ledger or blind preview disagrees with the table.");
        Require(!table.Vote(1, settled.Match - 1, 2, true, 1) && !table.Vote(2, settled.Match, 2, false, 1) &&
            table.Vote(1, settled.Match, 2, true, 1) && table.Vote(2, settled.Match, 2, false, 1),
            "The vote admitted stale commands or refused a legitimate vote.");
        PartySnapshot voting = table.Snapshot(3, 5);
        Require(voting.VoteSeconds == 11 && voting.Seats[0].Vote == PartyVote.Yes && voting.Seats[1].Vote == PartyVote.No &&
            voting.Seats[2].Vote == PartyVote.Pending && table.Tick(16) && table.Snapshot(3, 16).VoteExpired &&
            !table.Vote(2, settled.Match, 2, false, 16), "Vote countdown or expiration was inconsistent.");

        Require(table.Vote(1, settled.Match, 2, true, 17) && table.Vote(2, settled.Match, 2, false, 17) &&
            table.Vote(3, settled.Match, 2, true, 17) && table.Vote(4, settled.Match, 2, false, 17) &&
            table.StepAway(2, settled.Match, 2, 18) && table.Phase == PartyPhase.Finished &&
            table.Disconnect(4, 18), "Refusal, leaving one's seat and a disconnect did not update eligibility.");
        PartySnapshot continued = table.Snapshot(1, 18);
        Require(continued.Phase == PartyPhase.Playing && continued.Hand == 3 && continued.PlannedHands == 5 &&
            continued.Button == 2 && continued.BlindLevel == 2 && continued.SmallBlind == 38 && continued.BigBlind == 75 &&
            continued.Seats[1].Watching && continued.Seats[3].Stack == settled.Seats[3].Stack &&
            continued.Seats.Zip(settled.Seats).All(pair => pair.First.Stack + pair.First.Paid == pair.Second.Stack),
            "Extension lost chip value, button order, or blind progress.");
        CallThrough(table, 18);
        for (int hand = 3; hand < 5; hand++)
        {
            Require(table.NextHand(1, hand, 18), "Extended hand failed to start.");
            CallThrough(table, 18);
        }
        Require(table.Vote(1, settled.Match, 5, true, 19) && table.Vote(3, settled.Match, 5, true, 19) &&
            table.Snapshot(1, 19).PlannedHands == 8 && table.Snapshot(1, 19).Hand == 6, "Repeat extension did not add exactly three hands.");
        CallThrough(table, 19);
        for (int hand = 6; hand < 8; hand++)
        {
            Require(table.NextHand(1, hand, 19), "Second extended hand failed to start.");
            CallThrough(table, 19);
        }
        Require(table.ReturnToRoom(3, settled.Match, 8), "A connected guest could not return everyone to the room.");
        PartySnapshot waiting = table.Snapshot(1, 19);
        Require(waiting.Phase == PartyPhase.Waiting && waiting.Hand == 0 && waiting.Button == -1 &&
            waiting.Seats[3].Profile == null && waiting.Seats.Take(3).All(seat => seat.Connected && !seat.Ready && seat.Chips == null) &&
            table.Configure(1, new PartySettings { Hands = 1, StartingChips = 10000 }), "Room did not reset or accept changes.");
        for (int peer = 1; peer <= 3; peer++)
            Require(table.SetReady(peer, true), "Existing connection could not ready in returned room.");
        Require(table.Start(1, 20), "Same room could not start a fresh match.");
        CallThrough(table, 20);
        Require(table.Snapshot(1, 20).Match == settled.Match + 1 && recordIds.Count == 9 &&
            !table.ReturnToRoom(1, settled.Match, 1), "Match IDs failed to separate successive games or stale settlement requests.");
    }

    private static void TestPartyHonors()
    {
        string path = Path.Combine("Temp", "honors-test-" + Guid.NewGuid().ToString("N"));
        var store = new PartyProfileStore(path);
        AchievementTracker tracker = store.Honors(1);
        AchievementTracker other = store.Honors(2);
        try
        {
            Require(AchievementTracker.Catalog.Count(definition => definition.Category == AchievementCategory.LanParty) == 9 &&
                AchievementTracker.Catalog.Select(definition => definition.Id).Distinct().Count() == 41, "LAN medals are missing or duplicate.");
            var table = StartedTable(8, new PartySettings { Hands = 1, BlindInterval = 2, TurnSeconds = 0 }, 414);
            var honors = new AchievementTracker[8];
            for (int index = 0; index < honors.Length; index++)
                honors[index] = index == 0 ? tracker : index == 1 ? other : new AchievementTracker();
            table.Honor += (peer, honor) => honors[peer - 1].RecordPartyHonor(honor);
            for (int i = 0; i < 10; i++)
            {
                Require(table.Interact(2, false, (int)PartyProp.Flowers, 0, i * 4), "Flower progression fixture failed.");
                Require(table.Interact(2, false, (int)PartyProp.Egg, 0, i * 4 + 2), "Egg progression fixture failed.");
            }
            CallThrough(table, 40);
            PartySnapshot result = table.Snapshot(1, 40);
            Require(tracker.IsUnlocked("lan_Flowers") && tracker.IsUnlocked("lan_Eggs") &&
                !other.IsUnlocked("lan_Flowers") && !other.IsUnlocked("lan_Eggs") &&
                result.Standings.Where(row => row.Rank == 1).All(row => honors[row.Seat].IsUnlocked("lan_FullTableChampion") &&
                    honors[row.Seat].IsUnlocked("lan_TournamentChampion") && honors[row.Seat].IsUnlocked("lan_FirstPot")) &&
                honors.All(item => item.IsUnlocked("lan_FirstMatch")), "Authoritative award qualifications leaked or failed.");
            for (int peer = 1; peer <= 8; peer++)
                Require(table.Vote(peer, result.Match, 1, true, 41), "Eight-person extension vote rejected.");
            Require(!tracker.IsUnlocked("lan_Extension") && store.Honors(1).GetStatus("lan_Extension").Progress == 1,
                "First accepted extension was not recorded exactly once.");
            var reloaded = store.Honors(1);
            reloaded.RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.Extension, Value = 1 });
            reloaded.RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.Extension, Value = 1 });
            Require(reloaded.DequeueNewlyUnlocked()?.Id == "lan_Extension" && reloaded.DequeueNewlyUnlocked() == null &&
                store.Honors(1).IsUnlocked("lan_Extension") && !store.Honors(2).IsUnlocked("lan_Extension") &&
                reloaded.GetStatus("lan_Extension").Progress == 2, "Second extension failed to unlock once or persist per slot.");

            var shortMatch = StartedTable(2, new PartySettings { StartingChips = 50, SmallBlind = 25, BigBlind = 50, TurnSeconds = 0 }, 139);
            var swept = new AchievementTracker[] { new AchievementTracker(), new AchievementTracker() };
            shortMatch.Honor += (peer, honor) => swept[peer - 1].RecordPartyHonor(honor);
            CallThrough(shortMatch);
            PartySnapshot sweep = shortMatch.Snapshot(1, 0);
            int champion = sweep.Standings[0].Seat;
            Require(swept[champion].IsUnlocked("lan_Sweep") && !swept[1 - champion].IsUnlocked("lan_Sweep") &&
                !shortMatch.Vote(champion + 1, sweep.Match, sweep.Hand, true, 0),
                "A winner with all the chips should receive the sweep medal and can only start a new match.");

            bool comeback = false;
            for (int seed = 0; seed < 192 && !comeback; seed++)
            {
                var match = StartedTable(2, new PartySettings
                    { StartingChips = 100, SmallBlind = 5, BigBlind = 10, TurnSeconds = 0, Hands = 5 }, seed);
                int recovered = -1;
                match.Honor += (peer, honor) => { if (honor.Honor == PartyHonor.Comeback) recovered = peer - 1; };
                Move(match, HoldemAction.Raise, 85);
                CallThrough(match);
                PartySnapshot shortStack = match.Snapshot(1, 0);
                int shortSeat = Array.FindIndex(shortStack.Seats, seat => seat.Stack == 15);
                if (shortSeat < 0)
                    continue;
                for (int hand = 1; hand < 5 && match.Phase == PartyPhase.BetweenHands; hand++)
                {
                    Require(match.NextHand(1, hand, 0), "Comeback fixture could not advance a hand.");
                    PartySnapshot actor = match.Snapshot(match.Snapshot(1, 0).Turn + 1, 0);
                    if (actor.MayRaise)
                        Move(match, HoldemAction.Raise, actor.MaximumRaiseTo);
                    CallThrough(match);
                }
                PartyStanding championAfterRecovery = match.Snapshot(1, 0).Standings.First();
                if (championAfterRecovery.Seat == shortSeat)
                {
                    Require(recovered == shortSeat, "The champion who recovered from 15% did not earn the comeback medal.");
                    comeback = true;
                }
                else
                    Require(recovered == -1, "Comeback went to a player who was never short or did not win.");
            }
            Require(comeback, "No seeded comeback scenario completed.");
        }
        finally
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
    }

    private static PartyProfile TestProfile(int index) => new PartyProfile
    {
        PlayerId = Guid.NewGuid().ToString("N"), Nickname = "P" + index, PublicStats = index % 2 == 1,
        Career = new PartyCareer(), Recent = Array.Empty<PartyHandRecord>()
    };

    private static HoldemPartyServer StartedTable(int count, PartySettings settings, int seed)
    {
        var table = new HoldemPartyServer(new Random(seed));
        for (int index = 0; index < count; index++)
            Require(table.Join(index + 1, TestProfile(index), index == 0), "Could not join a valid seat.");
        Require(table.Configure(1, settings), "Could not configure room.");
        for (int peer = 1; peer <= count; peer++)
            Require(table.SetReady(peer, true), "Could not ready seat.");
        Require(table.Start(1, 0), "Could not start match.");
        return table;
    }

    private static void Move(HoldemPartyServer server, HoldemAction action, long amount = 0, double now = 0)
    {
        PartySnapshot table = server.Snapshot(1, now);
        Require(table.Turn >= 0 && server.Act(table.Turn + 1, table.Hand, table.Revision, action, amount, now),
            $"Legal action {action} rejected for seat {table.Turn} on hand {table.Hand}.");
    }

    private static void CallThrough(HoldemPartyServer server, double now = 0)
    {
        int guard = 0;
        while (server.Phase == PartyPhase.Playing && guard++ < 100)
        {
            int acting = server.Snapshot(1, now).Turn;
            PartySnapshot active = server.Snapshot(acting + 1, now);
            Move(server, active.ToCall == 0 ? HoldemAction.Check : HoldemAction.Call, now: now);
        }
        Require(server.Phase != PartyPhase.Playing, "Check/call sequence failed to settle.");
    }
}
