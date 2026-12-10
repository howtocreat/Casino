using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Casino;

internal static partial class RuleTests
{
    private static void TestPhysicalChips()
    {
        var random = new Random(112);
        Require(PartySettings.TryReadAmount("1,000,000", out long grouped) && grouped == 1_000_000 &&
            PartySettings.TryReadAmount("1375", out long odd) && odd == 1375 &&
            !PartySettings.TryReadAmount("1,00,000", out _) && !PartySettings.TryReadAmount("1.375", out _) &&
            !PartySettings.TryReadAmount("0", out _), "Amount entry does not match the integer chip rules.");
        foreach (int total in new[] { 1, 7, 1375, 2000, 5000, 10000, 50000, 176543, 1_000_000, int.MaxValue })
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
        var fixedBlinds = settings.Copy();
        fixedBlinds.BlindInterval = 0;
        Require(fixedBlinds.Blinds(int.MaxValue) == (1, 2) && fixedBlinds.BlindLevel(int.MaxValue) == 1,
            "Turning off blind increases did not preserve the initial blinds.");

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
        Require(ConfirmNextHand(shortBlind, 1, 1, 0), "Failed to deal hand two.");
        Move(shortBlind, HoldemAction.Fold);
        CallThrough(shortBlind);
        Require(ConfirmNextHand(shortBlind, 1, 2, 0), "Failed to deal the first raised-blind hand.");
        PartySnapshot hand = shortBlind.Snapshot(1, 0);
        Require(hand.BigBlind == 3 && hand.BigBlindSeat == 1 && hand.Seats[1].AllIn && hand.Seats[1].Paid == 2 &&
            hand.Seats[1].Stack == 0, "A short big blind did not post its stack and go all in.");
        CallThrough(shortBlind);
        PartySnapshot settled = shortBlind.Snapshot(1, 0);
        Require(settled.Pots.Length == 2 && settled.Pots[0].Amount == 6 &&
            settled.Seats.Sum(seat => seat.Stack) == shortBlind.TotalStartingChips, "Short-blind main and side pot did not reconcile.");

        (int small, int big) = settings.Blinds(3);
        var bothShort = new HoldemRound(new Random(26), new[] { ("Button", 20L), ("Small", 1L), ("Big", 2L) },
            0, small, big, collectChips: (_, _) => { });
        Require(bothShort.Seats[1].Chips == 0 && bothShort.Seats[1].TotalBet == 1 &&
            bothShort.Seats[2].Chips == 0 && bothShort.Seats[2].TotalBet == 2 && bothShort.ToCall == 2 &&
            bothShort.Act(0, HoldemAction.Call) && bothShort.Showdown &&
            bothShort.Pots.Select(pot => pot.Amount).SequenceEqual(new long[] { 3, 2 }) &&
            bothShort.Seats.Sum(seat => seat.Chips) == 23, "Short small and big blinds failed to settle separate pools.");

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
            !headsUp.NextHand(1, 1, 1, 0), "Elimination did not retain the busted seat and finish early.");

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
        Require(threeHanded != null, "Could not produce an online eliminated player.");
        int spectator = threeHanded.Snapshot(1, 0).Seats.Single(seat => seat.Watching).Seat + 1;
        Require(threeHanded.ConnectedPeers.Where(peer => peer != spectator).All(peer => threeHanded.NextHand(peer, 1, 1, 0)) &&
            threeHanded.Phase == PartyPhase.BetweenHands && threeHanded.NextHand(spectator, 1, 1, 0) &&
            threeHanded.Hand == 2, "An online spectator was excluded from unanimous confirmation.");
        PartySnapshot next = threeHanded.Snapshot(1, 0);
        PartySeatView watching = next.Seats.Single(seat => seat.Watching);
        Require(watching.Profile != null && watching.Stack == 0 && watching.Hole == null && next.Turn != watching.Seat &&
            next.Button == (watching.Seat == 1 ? 2 : 1) && next.SmallBlindSeat == next.Button && next.BigBlindSeat != watching.Seat,
            "The eliminated player did not remain a spectator in the next hand.");
    }

    private static void TestEightPlayerPots()
    {
        CheckAllIn(new long[] { 101, 203, 203, 314, 421, 530, 530, 530 }, 5);
        CheckAllIn(new long[] { 101, 203, 313, 421, 529, 631, 739, 847 }, 7);

        static void CheckAllIn(long[] initial, int expectedPots)
        {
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
            Require(round.Showdown && round.Pots.Count == expectedPots && round.Rake == 0, "Wrong number of contested pots or nonzero rake.");
            Require(round.Seats.Sum(seat => seat.Payout) == ChipStackAllocator.Value(pot) &&
                round.Pots.Sum(pool => pool.Amount) == round.Pot && round.Seats.Sum(seat => seat.Chips) == initial.Sum(),
                "Eight-way payout, uncalled return or side-pot total failed conservation.");
            for (int seat = 0; seat < 8; seat++)
                ChipStackAllocator.Add(stacks[seat], AutoChangeMaker.Pay(pot, round.Seats[seat].Payout, out _));
            Require(ChipStackAllocator.Value(pot) == 0 && stacks.Select(ChipStackAllocator.Value)
                .SequenceEqual(round.Seats.Select(seat => seat.Chips)), "Physical payouts differ from the authoritative numeric stacks.");
        }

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
            Require(visible.Seats[0].Profile.Career == null && visible.Seats[1].Profile.Career != null,
                "Privacy switch exposed the wrong career.");
        }

        PartySnapshot before = table.Snapshot(1, 0);
        Require(!table.Act(2, before.Match, before.Hand, before.Revision, HoldemAction.Fold, 0, 0) &&
            !table.Act(1, before.Match, before.Hand, before.Revision - 1, HoldemAction.Fold, 0, 0),
            "An action used the wrong seat or revision.");
        Require(table.Tick(15) && table.Snapshot(2, 15).Seats[0].Folded, "Timeout facing a wager did not fold.");
        Move(table, HoldemAction.Call, now: 15);
        Require(table.Tick(30) && table.Snapshot(2, 30).Street == (int)HoldemStreet.Flop,
            "Uncontested-to-check timeout failed to advance the street.");
        CallThrough(table, 30);
        PartySnapshot showdown = table.Snapshot(2, 30);
        Require(showdown.Showdown && showdown.Seats[0].Hole == null &&
            showdown.Seats[1].Hole?.Length == 2 && showdown.Seats[2].Hole?.Length == 2, "Showdown exposed folded cards or withheld live hands.");

        Require(ConfirmNextHand(table, 1, 1, 31) && table.Disconnect(3, 31), "Failed to disconnect an active player.");
        PartySnapshot disconnected = table.Snapshot(1, 31);
        Require(disconnected.Seats[2].Folded && !disconnected.Seats[2].Connected && disconnected.Seats[2].Hole == null,
            "A disconnected non-all-in seat was not immediately folded.");
        CallThrough(table, 31);
        Require(table.Snapshot(1, 31).Seats.Sum(seat => seat.Stack) == table.TotalStartingChips, "Disconnect leaked chips.");

        var allIn = StartedTable(3, settings, 529);
        Move(allIn, HoldemAction.Fold);
        Move(allIn, HoldemAction.Raise, settings.StartingChips);
        Require(allIn.Disconnect(2, 1) && allIn.Snapshot(3, 1).Seats[1].AllIn &&
            allIn.Snapshot(3, 1).Seats[1].Hole == null, "A disconnected all-in player folded or showed cards too early.");
        Move(allIn, HoldemAction.Call, now: 1);
        PartySnapshot allInResult = allIn.Snapshot(3, 1);
        Require(allInResult.Showdown && allInResult.Seats[1].Hole?.Length == 2 &&
            allInResult.Seats.Sum(seat => seat.Stack) == allIn.TotalStartingChips, "An offline all-in player lost showdown eligibility.");
    }

    private static void TestPartyNextHand()
    {
        Require(new PartySettings().NextHandSeconds == 5, "The default next-hand wait is not five seconds.");
        Require(PartyJson.Decode<PartySettings>(Encoding.UTF8.GetBytes("{}")).NextHandSeconds == 5,
            "An absent wire setting defaulted to manual mode.");
        foreach (int seconds in new[] { 5, 8 })
        {
            var table = StartedTable(3, new PartySettings { NextHandSeconds = seconds }, 154);
            SettleByFolding(table, 10);
            Require(table.Snapshot(1, 10).NextHandCountdown == seconds &&
                table.Summary(27777).Settings.NextHandSeconds == seconds, "The room did not advertise the next-hand timer.");
            Require(table.NextHand(2, 1, 1, 11) && !table.Tick(10 + seconds - 0.25) &&
                table.Snapshot(1, 10 + seconds - 0.25).NextHandCountdown == 0.25 &&
                table.Tick(10 + seconds) && table.Hand == 2 && table.Phase == PartyPhase.Playing &&
                table.Snapshot(1, 10 + seconds).NextHandCountdown == -1 &&
                table.Snapshot(1, 10 + seconds).Seats.All(seat => !seat.NextReady),
                "Timed dealing was early, late, or carried readiness into the new hand.");

            SettleByFolding(table, 20);
            Require(!table.NextHand(2, 1, 1, 20) && !table.NextHand(2, 0, 2, 20) &&
                !table.NextHand(99, 1, 2, 20) && table.Snapshot(1, 20).Seats.All(seat => !seat.NextReady),
                "A stale or unseated next-hand request altered readiness.");
            Require(ConfirmNextHand(table, 1, 2, 21) && table.Phase == PartyPhase.Playing,
                "Unanimous confirmation did not bypass a running timer.");
        }

        var manual = StartedTable(3, new PartySettings { NextHandSeconds = 0 }, 335);
        SettleByFolding(manual, 10);
        Require(manual.NextHand(2, 1, 1, 11) && !manual.NextHand(2, 1, 1, 12) && !manual.Tick(1000) &&
            manual.Snapshot(1, 1000).Seats[1].NextReady && manual.Snapshot(1, 1000).NextHandCountdown == -1 &&
            manual.NextHand(1, 1, 1, 1000) && manual.Hand == 1 &&
            manual.NextHand(3, 1, 1, 1000) && manual.Hand == 2,
            "Manual mode ignored guest readiness, auto-dealt, or failed to deal on unanimity.");

        var disconnected = StartedTable(4, new PartySettings { NextHandSeconds = 8 }, 33);
        SettleByFolding(disconnected, 10);
        Require(disconnected.NextHand(1, 1, 1, 11) && disconnected.Disconnect(3, 12) &&
            disconnected.Hand == 1 && !disconnected.NextHand(3, 1, 1, 12) &&
            disconnected.NextHand(2, 1, 1, 12) && disconnected.Hand == 1 &&
            disconnected.Disconnect(4, 13) && disconnected.Hand == 2 &&
            disconnected.Snapshot(1, 13).Seats.Skip(2).All(seat => !seat.Connected && !seat.NextReady && seat.Hole == null),
            "Disconnects failed to re-evaluate unanimity or dealt to offline players.");

        var belowMinimum = StartedTable(2, new PartySettings(), 34);
        SettleByFolding(belowMinimum, 10);
        Require(belowMinimum.NextHand(1, 1, 1, 11) && belowMinimum.Disconnect(2, 12) &&
            belowMinimum.Hand == 1 && belowMinimum.Phase == PartyPhase.Finished && !belowMinimum.Tick(20),
            "A disconnect created a one-player hand.");

        var room = new HoldemPartyServer();
        Require(room.Join(1, TestProfile(0).Card(), true) && !room.Configure(1, new PartySettings { NextHandSeconds = 7 }) &&
            room.Settings.NextHandSeconds == 5, "An unsupported room timer was accepted.");

        PartyCard guest = TestProfile(1).Card();
        PartyCard lookalike = TestProfile(2).Card();
        lookalike.Nickname = guest.Nickname;
        lookalike.Avatar = guest.Avatar;
        lookalike.Frame = guest.Frame;
        Require(room.Join(2, guest, false), "The identity test guest could not join.");
        PartyCard publicGuest = room.Snapshot(1, 0).Seats[1].Profile;
        Require(publicGuest.PlayerId == null && Guid.TryParseExact(publicGuest.EffectIdentity, "N", out _) &&
            publicGuest.EffectIdentity != guest.PlayerId && room.Disconnect(2, 0) && room.Join(3, lookalike, false) &&
            room.Snapshot(1, 0).Seats[1].Profile.EffectIdentity != publicGuest.EffectIdentity &&
            room.Disconnect(3, 0) && room.Join(4, guest, false) &&
            room.Snapshot(1, 0).Seats[1].Profile.EffectIdentity == publicGuest.EffectIdentity,
            "The mute identity exposed the profile ID, followed the seat, or changed when the same player returned.");
        var otherRoom = new HoldemPartyServer();
        Require(otherRoom.Join(1, TestProfile(0).Card(), true) && otherRoom.Join(2, guest, false) &&
            otherRoom.Snapshot(1, 0).Seats[1].Profile.EffectIdentity != publicGuest.EffectIdentity,
            "The room identity can be used to link profile activity across rooms.");

        static void SettleByFolding(HoldemPartyServer table, double now)
        {
            while (table.Phase == PartyPhase.Playing)
                Move(table, HoldemAction.Fold, now: now);
            Require(table.Phase == PartyPhase.BetweenHands, "The fixture did not enter the inter-hand pause.");
        }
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
                    Settings = new PartySettings { StartingChips = 20000, TurnSeconds = 0, Hands = 2, NextHandSeconds = 8 } });
                Pump();
                Require(clients.All(player => player.Snapshot.Settings.NextHandSeconds == 8),
                    "The next-hand pace did not reach each client.");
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
                    {
                        foreach (PartyClient client in clients)
                            client.Send(new PartyMessage { Kind = PartyMessageKind.Next, Match = table.Match, Hand = table.Hand });
                    }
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

    private static void TestPartyWirePrivacy()
    {
        var network = new LoopbackTransport.Network();
        using var wire = new RecordingTransport(new LoopbackTransport(network));
        using var host = new PartyHost(wire, 0, new HoldemPartyServer(new Random(925)));
        PartyProfile[] profiles = Enumerable.Range(0, 3).Select(TestProfile).ToArray();
        foreach (PartyProfile profile in profiles)
        {
            profile.Recent = new[] { new PartyHandRecord { Id = "LOCAL-HISTORY-MARKER" } };
            profile.Career.Hands = profile.PublicStats ? 30 : 1753283137;
        }
        PartyClient[] clients = profiles.Select((profile, index) =>
            new PartyClient(new LoopbackTransport(network), profile, index == 0 ? host.OwnerKey : null)).ToArray();
        try
        {
            foreach (PartyClient client in clients)
            {
                client.Connect("loopback", host.Port, 0);
                Pump();
                client.Send(new PartyMessage { Kind = PartyMessageKind.Ready, Ready = true });
            }
            clients[0].Send(new PartyMessage { Kind = PartyMessageKind.Start });
            Pump();
            int[][] ownCards = clients.Select(client => client.Snapshot.Seats[client.Snapshot.Me].Hole).ToArray();
            clients[0].Act(HoldemAction.Fold);
            Pump();
            for (int i = 0; clients[0].Snapshot.Phase == PartyPhase.Playing && i < 12; i++)
            {
                PartyClient active = clients[clients[0].Snapshot.Turn];
                active.Act(active.Snapshot.ToCall == 0 ? HoldemAction.Check : HoldemAction.Call);
                Pump();
            }

            for (int peer = 1; peer <= clients.Length; peer++)
            {
                int viewer = peer - 1;
                byte[][] frames = wire.Frames.Where(frame => frame.Peer == peer).Select(frame => frame.Payload).ToArray();
                Require(frames.All(frame =>
                {
                    string json = Encoding.UTF8.GetString(frame);
                    return !json.Contains("\"Recent\"") && !json.Contains("LOCAL-HISTORY-MARKER") &&
                        !json.Contains("1753283137") && !json.Contains("\"HostKey\"");
                }), "The serialized reply contained local profile history, private career progress, or the host key.");
                PartyReply[] replies = frames.Select(PartyJson.Decode<PartyReply>).ToArray();
                PartySnapshot[] live = replies.Where(reply => reply.Snapshot?.Phase == PartyPhase.Playing)
                    .Select(reply => reply.Snapshot).ToArray();
                Require(live.Select(state => state.Street).Distinct().SequenceEqual(new[] { 0, 1, 2, 3 }),
                    "The wire checks did not cover all four betting streets.");
                foreach (PartySnapshot state in live)
                {
                    Require(state.Seats.Where(seat => seat.Hole != null).Select(seat => seat.Seat).SequenceEqual(new[] { viewer }) &&
                        state.Seats[viewer].Hole.SequenceEqual(ownCards[viewer]) && state.Seats[0].Profile.Career == null &&
                        state.Seats[1].Profile.Career.Hands == 30 &&
                        state.Seats.Where(seat => seat.Seat != viewer).All(seat => seat.Profile?.PlayerId == null),
                        "A live reply disclosed an opposing hand, player ID, or a hidden career.");
                }
                PartySnapshot final = replies.Last(reply => reply.Snapshot != null).Snapshot;
                Require(final.Showdown && (viewer == 0 || final.Seats[0].Hole == null) &&
                    final.Seats[1].Hole.SequenceEqual(ownCards[1]) && final.Seats[2].Hole.SequenceEqual(ownCards[2]),
                    "Showdown sent folded holes to a guest or did not reveal the showdown hands.");
                PartyHandRecord own = replies.Single(reply => reply.Kind == PartyMessageKind.HandResult).Record;
                Require(own.Hole.SequenceEqual(ownCards[viewer]) && own.Board.Length == 5,
                    "A private history reply was not exclusively the recipient's hand.");
            }
        }
        finally
        {
            foreach (PartyClient client in clients)
                client.Dispose();
        }

        void Pump()
        {
            foreach (PartyClient client in clients)
                client.Pump(0);
            host.Pump(0);
            foreach (PartyClient client in clients)
                client.Pump(0);
        }
    }

    private static void TestPartyTransportBoundaries()
    {
        var network = new LoopbackTransport.Network();
        using var wire = new RecordingTransport(new LoopbackTransport(network));
        using var host = new PartyHost(wire, 0);
        using var waiting = new LoopbackTransport(network);
        waiting.Connect("loopback", host.Port);
        Require(waiting.Receive(out TransportEvent connected) && connected.Kind == TransportEventKind.Connected,
            "The pending connection was not created.");
        host.Pump(0);
        for (int second = 2; second <= 8; second += 2)
        {
            waiting.Send(connected.Peer, new PartyMessage { Kind = PartyMessageKind.Heartbeat });
            host.Pump(second);
        }
        host.Pump(9);
        Require(waiting.Receive(out TransportEvent closed) && closed.Kind == TransportEventKind.Closed && wire.Frames.Count == 0,
            "An unseated peer survived the join deadline or received room data.");

        using var legacy = new LoopbackTransport(network);
        legacy.Connect("loopback", host.Port);
        Require(legacy.Receive(out TransportEvent legacyPeer), "The legacy connection was not created.");
        legacy.Send(legacyPeer.Peer, PartyJson.Encode(new PartyMessage
            { Kind = PartyMessageKind.Join, Protocol = 4, Card = TestProfile(3).Card(), HostKey = host.OwnerKey }));
        host.Pump(9);
        Require(legacy.Receive(out TransportEvent denial) &&
            PartyJson.Decode<PartyReply>(denial.Data).Kind == PartyMessageKind.Error && host.Summary == null,
            "A protocol v4 peer was admitted to a protocol v5 room.");

        using var sender = new LoopbackTransport(network);
        int port = sender.Listen(0);
        using var client = new PartyClient(new LoopbackTransport(network), TestProfile(0));
        client.Connect("loopback", port, 0);
        client.Pump(0);
        Require(sender.Receive(out TransportEvent connection) && connection.Kind == TransportEventKind.Connected,
            "The schema validation fixture could not connect.");
        sender.Send(connection.Peer, new PartyReply { Kind = PartyMessageKind.Snapshot, Snapshot = new PartySnapshot() });
        Require(client.Pump(0) && client.Closed && client.Snapshot == null && client.Error != null,
            "An incomplete snapshot reached the table presentation instead of closing the connection.");
    }

    private static void TestPartyChipStress()
    {
        foreach (int amount in new[] { 1, 1375, 1_000_000, int.MaxValue })
        {
            for (int seed = 0; seed < 12; seed++)
            {
                var table = StartedTable(8, new PartySettings
                {
                    StartingChips = amount, SmallBlind = 1, BigBlind = 2,
                    BlindInterval = seed % 2 == 0 ? 2 : 0, Hands = 12, TurnSeconds = 0
                }, seed);
                var random = new Random(seed);
                int steps = 0;
                int raises = 0;
                int lastHand = -1;
                int lastStreet = -1;
                while (table.Phase != PartyPhase.Finished && steps++ < 800)
                {
                    PartySnapshot state = table.Snapshot(1, 0);
                    CheckLedger(state);
                    if (state.Hand != lastHand || state.Street != lastStreet)
                    {
                        raises = 0;
                        lastHand = state.Hand;
                        lastStreet = state.Street;
                    }
                    if (table.Phase == PartyPhase.BetweenHands)
                        Require(ConfirmNextHand(table, state.Match, state.Hand, 0), "The next stress hand was blocked.");
                    else
                    {
                        PartySnapshot acting = table.Snapshot(state.Turn + 1, 0);
                        if (raises < 2 && acting.MayRaise && random.Next(5) == 0 && acting.MaximumRaiseTo > acting.MinimumRaiseTo + 3)
                        {
                            Move(table, HoldemAction.Raise, acting.MinimumRaiseTo + random.Next(1, 4));
                            raises++;
                        }
                        else
                            Move(table, acting.ToCall > 0 ? HoldemAction.Call : HoldemAction.Check);
                    }
                }
                Require(table.Phase == PartyPhase.Finished, $"The {amount}-chip stress match for seed {seed} did not terminate.");
                CheckLedger(table.Snapshot(1, 0));
            }

            void CheckLedger(PartySnapshot state)
            {
                Require(state.Seats.Sum(seat => seat.Stack) + (state.Phase == PartyPhase.Playing ? state.Pot : 0) == 8L * amount &&
                    state.Seats.Where(seat => seat.Chips != null).All(seat => ChipStackAllocator.Value(seat.Chips) == seat.Stack),
                    "Physical and numerical chip balances diverged in the stress match.");
            }
        }
    }

    private sealed class RecordingTransport : IMultiplayerTransport
    {
        private readonly IMultiplayerTransport inner;
        internal List<(int Peer, byte[] Payload)> Frames { get; } = new List<(int, byte[])>();

        internal RecordingTransport(IMultiplayerTransport inner) => this.inner = inner;
        public int Listen(int port) => inner.Listen(port);
        public void Connect(string address, int port) => inner.Connect(address, port);
        public bool Receive(out TransportEvent received) => inner.Receive(out received);
        public void Close(int peer, bool flush = false) => inner.Close(peer, flush);
        public void Dispose() => inner.Dispose();

        public void Send(int peer, byte[] data)
        {
            Frames.Add((peer, (byte[])data.Clone()));
            inner.Send(peer, data);
        }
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
        Require(ConfirmNextHand(table, 1, 1, 1), "Second hand could not start.");
        CallThrough(table, 1);
        PartySnapshot settled = table.Snapshot(1, 1);
        Require(settled.Phase == PartyPhase.Finished && settled.BlindLevel == 1 && settled.HandsToBlind == 1 &&
            settled.NextSmallBlind == 38 && settled.NextBigBlind == 75 &&
            settled.Standings.Length == 4 && settled.Standings.Sum(row => row.Net) == 0 &&
            settled.Standings.All(row => row.Stack == settled.Seats[row.Seat].Stack), "Result ledger or blind preview disagrees with the table.");
        Require(!table.Vote(1, settled.Match - 1, 2, settled.VoteRound, true, 1) && !Vote(2, false, 1) &&
            Vote(1, true, 1) && Vote(2, false, 1),
            "The vote admitted stale commands or refused a legitimate vote.");
        PartySnapshot voting = table.Snapshot(3, 5);
        Require(voting.VoteSeconds == 11 && voting.Seats[0].Vote == PartyVote.Yes && voting.Seats[1].Vote == PartyVote.No &&
            voting.Seats[2].Vote == PartyVote.Pending && table.Tick(16) && table.Snapshot(3, 16).VoteExpired &&
            !Vote(2, false, 16) && !table.Vote(3, settled.Match, 2, voting.VoteRound, true, 16) &&
            table.Snapshot(3, 16).VoteSeconds == -1, "Expiration allowed a stale vote to reopen the poll.");

        Require(Vote(1, true, 17) && Vote(2, false, 17) && Vote(3, true, 17) && Vote(4, false, 17) &&
            !table.StepAway(2, settled.Match, 2, voting.VoteRound, 18) &&
            table.StepAway(2, settled.Match, 2, table.Snapshot(2, 18).VoteRound, 18) && table.Phase == PartyPhase.Finished &&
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
            Require(ConfirmNextHand(table, settled.Match, hand, 18), "Extended hand failed to start.");
            CallThrough(table, 18);
        }
        Require(Vote(1, true, 19) && Vote(3, true, 19) &&
            table.Snapshot(1, 19).PlannedHands == 8 && table.Snapshot(1, 19).Hand == 6, "Repeat extension did not add exactly three hands.");
        CallThrough(table, 19);
        for (int hand = 6; hand < 8; hand++)
        {
            Require(ConfirmNextHand(table, settled.Match, hand, 19), "Second extended hand failed to start.");
            CallThrough(table, 19);
        }
        Require(table.ReturnToRoom(3, settled.Match, 8), "A connected guest could not return everyone to the room.");
        PartySnapshot waiting = table.Snapshot(1, 19);
        Require(waiting.Phase == PartyPhase.Waiting && waiting.Hand == 0 && waiting.Button == -1 &&
            waiting.Seats[3].Profile == null && waiting.Seats.Take(3).All(seat => seat.Connected && !seat.Ready && seat.Chips == null) &&
            table.Configure(1, new PartySettings { Hands = 2, StartingChips = 10000 }), "Room did not reset or accept changes.");
        for (int peer = 1; peer <= 3; peer++)
            Require(table.SetReady(peer, true), "Existing connection could not ready in returned room.");
        Require(table.Start(1, 20), "Same room could not start a fresh match.");
        PartySnapshot newMatch = table.Snapshot(1, 20);
        Require(!table.Act(newMatch.Turn + 1, settled.Match, 1, newMatch.Revision, HoldemAction.Fold, 0, 20),
            "The new match accepted an action for the old match with the same hand and revision.");
        CallThrough(table, 20);
        Require(!table.NextHand(1, settled.Match, 1, 20) && ConfirmNextHand(table, newMatch.Match, 1, 20),
            "The new match accepted a deal command from the old match.");
        CallThrough(table, 20);
        Require(table.Snapshot(1, 20).Match == settled.Match + 1 && recordIds.Count == 10 &&
            !table.ReturnToRoom(1, settled.Match, 1), "Match IDs failed to separate successive games or stale settlement requests.");

        bool Vote(int peer, bool yes, double now)
        {
            PartySnapshot state = table.Snapshot(peer, now);
            return table.Vote(peer, state.Match, state.Hand, state.VoteRound, yes, now);
        }
    }

    private static void TestPartyChat()
    {
        var network = new LoopbackTransport.Network();
        var utc = new DateTimeOffset(2026, 12, 9, 1, 2, 3, TimeSpan.Zero);
        var server = new HoldemPartyServer(utcNow: () => utc);
        using var host = new PartyHost(new LoopbackTransport(network), 0, server);
        using var owner = new PartyClient(new LoopbackTransport(network), TestProfile(0), host.OwnerKey);
        PartyProfile profile = TestProfile(1);
        profile.Nickname = "  玩\u202E家\u0007  ";
        using var guest = new PartyClient(new LoopbackTransport(network), profile);
        using var unseated = new LoopbackTransport(network);
        var ownerEvents = new List<PartyChatEvent>();
        var guestEvents = new List<PartyChatEvent>();
        int props = 0;
        owner.Chat += ownerEvents.Add;
        guest.Chat += guestEvents.Add;
        owner.Social += _ => props++;

        owner.Connect("loopback", host.Port, 0);
        Pump(0);
        guest.Connect("loopback", host.Port, 0);
        unseated.Connect("loopback", host.Port);
        Pump(0);
        Require(unseated.Receive(out TransportEvent peer) && peer.Kind == TransportEventKind.Connected, "Missing unseated peer.");
        unseated.Send(peer.Peer, new PartyMessage { Kind = PartyMessageKind.Chat, Text = "Unseated" });
        guest.SendChat(" \r\n\t\u0007\u0085\u202E\u2028 ");
        Pump(0);
        Require(ownerEvents.Count == 0 && guestEvents.Count == 0, "Empty, control-only or unseated chat was broadcast.");

        guest.SendChat(" \u202E好\u0000牌\r\n\u2028！ ");
        guest.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Flowers, Seat = 0 });
        guest.SendChat("Flood");
        Pump(0);
        Require(ownerEvents.Count == 1 && guestEvents.Count == 1 && props == 1 &&
            ownerEvents[0].From == 1 && ownerEvents[0].Nickname == "玩家" && ownerEvents[0].Text == "好牌！" &&
            ownerEvents[0].TimeUtc == utc.ToString("O") && !ownerEvents[0].IsSystem &&
            guestEvents[0].Text == ownerEvents[0].Text && guest.Error == null,
            "The sanitized chat event or its sender metadata differed across clients, or chat interfered with props.");

        owner.SendChat("Per seat");
        guest.SendChat("Early");
        Pump(1.19);
        Require(ownerEvents.Count == 2 && guestEvents.Count == 2 && ownerEvents[1].From == 0,
            "Chat cooldown expired early or blocked a different seat.");
        string glyphs = string.Concat(Enumerable.Repeat("🂡", 80));
        guest.SendChat(glyphs + "🂡");
        Pump(1.2);
        Require(ownerEvents.Count == 3 && guestEvents.Count == 3 && ownerEvents[2].Text == glyphs &&
            Encoding.UTF8.GetByteCount(ownerEvents[2].Text) == 320 && ownerEvents[2].IsValid,
            "The 80-character limit split a Unicode character or violated the UTF-8 limit.");
        Require(PartyCard.Clean("A\uD800B\uDC00C", 80) == "ABC" &&
            !server.SendChat(peer.Peer, "Unseated", 2), "Malformed Unicode or unseated chat escaped validation.");

        void Pump(double now)
        {
            owner.Pump(now);
            guest.Pump(now);
            host.Pump(now);
            owner.Pump(now);
            guest.Pump(now);
        }
    }

    private static void TestPartyAvatars()
    {
        var network = new LoopbackTransport.Network();
        using var wire = new RecordingTransport(new LoopbackTransport(network));
        var server = new HoldemPartyServer();
        using var host = new PartyHost(wire, 0, server);
        using var ownerWire = new RecordingTransport(new LoopbackTransport(network));
        byte[] png = AvatarPng(27, 112, padWithEmptyChunk: true);
        Require(png.Length == PartyAvatar.MaxBytes, "The fixture does not reach the 12 KiB boundary.");
        PartyAvatarBlob blob = PartyAvatar.Create(png);
        Require(blob != null && PartyJson.Encode(new PartyReply { Kind = PartyMessageKind.AvatarBlob, Avatar = blob }).Length < 32768,
            "A valid 12 KiB PNG did not fit in the LAN frame.");
        var equipped = new Dictionary<CosmeticCategory, string>
        {
            [CosmeticCategory.CardBack] = "card-back-lotus",
            [CosmeticCategory.TableTheme] = "table-jade-teahouse",
            [CosmeticCategory.AvatarFrame] = "frame-pearl",
            [CosmeticCategory.PartyEffect] = "party-effect-dragon"
        };
        using var owner = new PartyClient(ownerWire, TestProfile(0), host.OwnerKey, equipped, png);
        using var guest = new PartyClient(new LoopbackTransport(network), TestProfile(1));
        using var late = new PartyClient(new LoopbackTransport(network), TestProfile(2), avatarPng: png);
        int guestBlobs = 0;
        int lateBlobs = 0;
        guest.AvatarReceived += (hash, value) =>
        {
            Require(hash == blob.AvatarHash && value.SequenceEqual(png), "The guest received the wrong avatar bytes.");
            value[0] = 0;
            guestBlobs++;
        };
        late.AvatarReceived += (_, _) => lateBlobs++;

        owner.Connect("loopback", host.Port, 0);
        owner.Pump(0);
        Require(ClientKinds().SequenceEqual(new[] { PartyMessageKind.Join }), "The client uploaded before Join was accepted.");
        host.Pump(0);
        owner.Pump(0);
        Require(owner.Snapshot.Seats[0].Profile.AvatarHash == null && !owner.Snapshot.Seats[0].Profile.CustomAvatar &&
            ClientKinds().SequenceEqual(new[] { PartyMessageKind.Join, PartyMessageKind.AvatarUpload }),
            "An unverified avatar was advertised, or the client did not upload once after admission.");

        guest.Connect("loopback", host.Port, 0);
        guest.Pump(0);
        host.Pump(0);
        owner.Pump(0);
        guest.Pump(0);
        PartyCard visible = guest.Snapshot.Seats[0].Profile;
        Require(visible.AvatarHash == blob.AvatarHash && visible.CustomAvatar &&
            visible.CardBackId == equipped[CosmeticCategory.CardBack] && visible.TableThemeId == equipped[CosmeticCategory.TableTheme] &&
            visible.AvatarFrameId == equipped[CosmeticCategory.AvatarFrame] && visible.PartyEffectId == equipped[CosmeticCategory.PartyEffect] &&
            guest.TryGetAvatar(blob.AvatarHash, out byte[] fromCache) && fromCache.SequenceEqual(png) && guestBlobs == 1 &&
            WireBlobCount() == 1 && owner.TryGetAvatar(blob.AvatarHash, out byte[] ownPng) && ownPng.SequenceEqual(png),
            "The selected cosmetics or independently delivered avatar were not available.");
        int guestPeer = wire.Frames.Single(frame => PartyJson.Decode<PartyReply>(frame.Payload).Kind == PartyMessageKind.AvatarBlob).Peer;

        late.Connect("loopback", host.Port, 1);
        late.Pump(1);
        host.Pump(1);
        late.Pump(1);
        Require(lateBlobs == 1 && WireBlobCount() == 2, "The cached avatar was not delivered once to a late joiner.");

        owner.Send(new PartyMessage { Kind = PartyMessageKind.Ready, Ready = true });
        owner.Send(new PartyMessage { Kind = PartyMessageKind.AvatarUpload, Avatar = blob });
        host.Pump(1);
        guest.Pump(1);
        late.Pump(1);
        Require(guestBlobs == 1 && lateBlobs == 1 && WireBlobCount() == 2 && server.Avatars.Count() == 1 &&
            late.Snapshot.Seats[2].Profile.AvatarHash == blob.AvatarHash &&
            wire.Frames.Where(frame => PartyJson.Decode<PartyReply>(frame.Payload).Kind == PartyMessageKind.Snapshot)
                .All(frame => !Encoding.UTF8.GetString(frame.Payload).Contains(blob.PngBase64Url)),
            "Replays, shared hashes or unrelated snapshot updates rebroadcast the image payload.");

        foreach (PartyAvatarBlob invalid in new[]
        {
            RawBlob(new byte[PartyAvatar.MaxBytes + 1]),
            RawBlob(new byte[] { 1, 2, 3 }),
            RawBlob(AvatarPng(1, 1), blob.AvatarHash),
            new PartyAvatarBlob { AvatarHash = blob.AvatarHash, PngBase64Url = "invalid*" },
            RawBlob(AvatarPng(129, 1)),
            null
        })
        {
            using var bad = new LoopbackTransport(network);
            bad.Connect("loopback", host.Port);
            Require(bad.Receive(out TransportEvent connection), "The avatar rejection fixture could not connect.");
            PartyCard card = TestProfile(3).Card();
            card.AvatarHash = invalid?.AvatarHash ?? blob.AvatarHash;
            card.Avatar = 9;
            card.CardBackId = "frame-pearl";
            card.TableThemeId = "unknown-theme";
            bad.Send(connection.Peer, new PartyMessage { Kind = PartyMessageKind.Join, Card = card });
            if (invalid != null)
                bad.Send(connection.Peer, new PartyMessage { Kind = PartyMessageKind.AvatarUpload, Avatar = invalid });
            else
            {
                byte[] malformed = BadFrame(PartyMessageKind.AvatarUpload);
                Require(!PartyWire.TryDecode(malformed, out PartyMessage _), "The fixture did not fail to deserialize the avatar body.");
                bad.Send(connection.Peer, malformed);
            }
            host.Pump(1);
            guest.Pump(1);
            PartyCard fallback = guest.Snapshot.Seats[3].Profile;
            Require(fallback != null && fallback.Avatar == 9 && fallback.AvatarHash == null && !fallback.CustomAvatar &&
                fallback.CardBackId == null && fallback.TableThemeId == null && server.Avatars.Count() == 1 &&
                WireBlobCount() == 3 && ReadOnlySnapshotsAndAvatars(bad),
                "An invalid avatar changed the seat, got relayed, or caused a protocol error.");
            bad.Close(connection.Peer);
            host.Pump(1);
            wire.Frames.RemoveAll(frame => frame.Peer == connection.Peer);
        }

        wire.Send(guestPeer, BadFrame(PartyMessageKind.AvatarBlob));
        guest.Pump(1);
        Require(!guest.Closed && guestBlobs == 1 && guest.TryGetAvatar(blob.AvatarHash, out _),
            "A malformed avatar reply disconnected the guest or invalidated their cached image.");

        owner.Dispose();
        host.Pump(1);
        guest.Pump(1);
        Require(guest.TryGetAvatar(blob.AvatarHash, out _) && server.Avatars.Count() == 1,
            "An avatar still used by another seat was evicted.");
        late.Dispose();
        host.Pump(1);
        guest.Pump(1);
        Require(!guest.TryGetAvatar(blob.AvatarHash, out _) && !server.Avatars.Any(),
            "The final owner leaving did not remove its cached avatar.");

        IEnumerable<PartyMessageKind> ClientKinds() =>
            ownerWire.Frames.Select(frame => PartyJson.Decode<PartyMessage>(frame.Payload).Kind);
        int WireBlobCount() => wire.Frames.Count(frame => PartyJson.Decode<PartyReply>(frame.Payload).Kind == PartyMessageKind.AvatarBlob);
        static byte[] BadFrame(PartyMessageKind kind) => Encoding.UTF8.GetBytes(
            $"{{\"Protocol\":{PartyWire.Version},\"Kind\":{(int)kind},\"Avatar\":{{\"PngBase64Url\":{{\"invalid\":true}}}}}}");
        static bool ReadOnlySnapshotsAndAvatars(IMultiplayerTransport transport)
        {
            while (transport.Receive(out TransportEvent frame))
                if (frame.Kind != TransportEventKind.Data ||
                    (PartyJson.Decode<PartyReply>(frame.Data).Kind is not (PartyMessageKind.Snapshot or PartyMessageKind.AvatarBlob)))
                    return false;
            return true;
        }

        static PartyAvatarBlob RawBlob(byte[] data, string hash = null) => new PartyAvatarBlob
        {
            AvatarHash = hash ?? Convert.ToHexString(SHA256.HashData(data).AsSpan(0, 12)).ToLowerInvariant(),
            PngBase64Url = Convert.ToBase64String(data).Replace('+', '-').Replace('/', '_')
        };
    }

    private static byte[] AvatarPng(int width, int height, bool padWithEmptyChunk = false)
    {
        using var png = new MemoryStream();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 6;
        WriteChunk("IHDR", header);
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.NoCompression, leaveOpen: true))
            zlib.Write(new byte[(1 + width * 4) * height]);
        WriteChunk("IDAT", compressed.ToArray());
        if (padWithEmptyChunk)
            WriteChunk("IDAT", Array.Empty<byte>());
        WriteChunk("IEND", Array.Empty<byte>());
        return png.ToArray();

        void WriteChunk(string type, byte[] data)
        {
            byte[] chunk = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            var word = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
            png.Write(word);
            png.Write(chunk);
            uint crc = uint.MaxValue;
            foreach (byte value in chunk)
            {
                crc ^= value;
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc >> 1) ^ ((crc & 1) * 0xedb88320);
            }
            BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
            png.Write(word);
        }
    }

    private static void TestPartyHonors()
    {
        string path = Path.Combine("Temp", "honors-test-" + Guid.NewGuid().ToString("N"));
        var store = new PartyProfileStore(Path.Combine(path, "Multiplayer"));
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
                Require(table.Vote(peer, result.Match, 1, table.Snapshot(peer, 41).VoteRound, true, 41),
                    "Eight-person extension vote rejected.");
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
                !shortMatch.Vote(champion + 1, sweep.Match, sweep.Hand, sweep.VoteRound, true, 0),
                "A winner with all the chips should receive the sweep medal and can only start a new match.");
            Require(shortMatch.ReturnToRoom(champion + 1, sweep.Match, sweep.Hand) && shortMatch.SetReady(1, true) &&
                shortMatch.SetReady(2, true) && shortMatch.Start(1, 1) && shortMatch.TotalStartingChips == 100 &&
                shortMatch.Snapshot(1, 1).Match == sweep.Match + 1, "An early sweep blocked a fresh match.");

            store.ResetAllHonors();
            Require(store.Honors(1).UnlockedCount == 0 && store.Honors(2).UnlockedCount == 0,
                "ResetAllHonors did not wipe all LAN profile honor directories.");
            Require(store.AvatarPathFor(2).EndsWith(Path.Combine("avatars", "profile-2.png"), StringComparison.Ordinal) &&
                PartyProfileStore.TrySlotFromArguments(new[] { "-profile", "3" }, out int parsedSlot) && parsedSlot == 3 &&
                !PartyProfileStore.TrySlotFromArguments(new[] { "-other" }, out _),
                "Profile avatar path or CLI slot parsing helper failed.");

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
                    Require(ConfirmNextHand(match, 1, hand, 0), "Comeback fixture could not advance a hand.");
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
            Require(table.Join(index + 1, TestProfile(index).Card(), index == 0), "Could not join a valid seat.");
        Require(table.Configure(1, settings), "Could not configure room.");
        for (int peer = 1; peer <= count; peer++)
            Require(table.SetReady(peer, true), "Could not ready seat.");
        Require(table.Start(1, 0), "Could not start match.");
        return table;
    }

    private static void Move(HoldemPartyServer server, HoldemAction action, long amount = 0, double now = 0)
    {
        PartySnapshot table = server.Snapshot(1, now);
        Require(table.Turn >= 0 && server.Act(table.Turn + 1, table.Match, table.Hand, table.Revision, action, amount, now),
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

    private static bool ConfirmNextHand(HoldemPartyServer server, int match, int hand, double now) =>
        server.ConnectedPeers.All(peer => server.NextHand(peer, match, hand, now)) && server.Hand == hand + 1;
}
