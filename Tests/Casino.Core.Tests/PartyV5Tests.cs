using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Casino;

internal static partial class RuleTests
{
    private static void TestSoloCareer()
    {
        string path = Path.Combine("Temp", "solo-career-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            string id = Guid.NewGuid().ToString("N");
            File.WriteAllText(Path.Combine(path, "profile-1.json"),
                $"{{\"PlayerId\":\"{id}\",\"Nickname\":\"Legacy\",\"PublicStats\":true,\"Career\":{{\"Hands\":7}}}}");
            var store = new PartyProfileStore(path);
            PartyProfile profile = store.Load(1);
            Require(profile.PlayerId == id && profile.PublicStats && !profile.PublicSoloStats &&
                profile.Career.Hands == 7 && profile.Recent.Length == 0 && profile.SoloCareer.TotalHands == 0,
                "An old profile lost its LAN settings or inherited LAN privacy for solo stats.");
            Require(PartyJson.Decode<PartyProfile>(Encoding.UTF8.GetBytes("{\"SoloCareer\":null}")).SoloCareer != null &&
                !store.Load(2).PublicSoloStats, "A null or new solo career did not initialize privately.");

            profile.PublicSoloStats = true;
            store.RecordSolo(1, profile, new RoundResult(GameKind.Blackjack, 50m, 75m));
            store.RecordSolo(1, profile, new RoundResult(GameKind.Baccarat, 100m, -100m));
            store.RecordSolo(1, profile, new RoundResult(GameKind.Holdem, 20m, 0m));
            store.RecordSolo(1, profile, new RoundResult(GameKind.Baccarat, 25m, 23.75m));
            store.Record(1, profile, new PartyHandRecord { Id = "lan-1", Won = 20 });
            PartyProfile reloaded = store.Load(1);
            SoloCareer career = reloaded.SoloCareer;
            Require(reloaded.PublicSoloStats && reloaded.PublicStats && reloaded.Career.Hands == 8 &&
                reloaded.Recent.Single().Id == "lan-1" && career.TotalHands == 4 && career.Wins == 2 &&
                career.Losses == 1 && career.Pushes == 1 && career.TotalWagered == 195m &&
                career.NetProfitLoss == -1.25m && career.BiggestSingleWin == 75m && store.Load(2).SoloCareer.TotalHands == 0,
                "Solo totals, largest net win, persisted privacy, or isolation from LAN results is incorrect.");
        }
        finally
        {
            Directory.Delete(path, true);
        }
    }

    private static void TestDualCareerPrivacy()
    {
        using var room = new V5Room();
        PartyClient viewer = room.Join(TestProfile(0), host: true);
        for (int flags = 0; flags < 4; flags++)
        {
            PartyProfile profile = TestProfile(flags + 1);
            profile.PublicStats = (flags & 1) != 0;
            profile.PublicSoloStats = (flags & 2) != 0;
            profile.Career.Hands = 87126232 + flags;
            profile.SoloCareer.TotalHands = 42671211 + flags;
            PartyCard card = profile.Card();
            Require((card.Career != null) == profile.PublicStats && (card.SoloCareer != null) == profile.PublicSoloStats,
                "Client name card did not independently redact each career.");

            // Bypass client-side filtering to verify the server also redacts supplied private values.
            using var sender = new LoopbackTransport(room.Network);
            sender.Connect("loopback", room.Host.Port);
            Require(sender.Receive(out TransportEvent connected), "Raw profile peer did not connect.");
            card.Career = profile.Career;
            card.SoloCareer = profile.SoloCareer;
            room.Wire.Frames.Clear();
            sender.Send(connected.Peer, new PartyMessage { Kind = PartyMessageKind.Join, Card = card });
            room.Pump();
            PartyCard visible = viewer.Snapshot.Seats[1].Profile;
            Require(visible.PublicStats == profile.PublicStats && visible.PublicSoloStats == profile.PublicSoloStats &&
                visible.Career?.Hands == (profile.PublicStats ? profile.Career.Hands : (long?)null) &&
                visible.SoloCareer?.TotalHands == (profile.PublicSoloStats ? profile.SoloCareer.TotalHands : (long?)null),
                "The server did not honor both visibility switches on the same card.");
            Require(room.Wire.Frames.All(frame =>
            {
                string json = Encoding.UTF8.GetString(frame.Payload);
                return (profile.PublicStats || !json.Contains(profile.Career.Hands.ToString())) &&
                    (profile.PublicSoloStats || !json.Contains(profile.SoloCareer.TotalHands.ToString()));
            }), "A private career value appeared in a serialized reply.");

            card.PublicStats = !profile.PublicStats;
            card.PublicSoloStats = !profile.PublicSoloStats;
            room.Wire.Frames.Clear();
            sender.Send(connected.Peer, new PartyMessage { Kind = PartyMessageKind.ProfilePrivacy, Card = card });
            room.Pump();
            PartyCard changed = viewer.Snapshot.Seats[1].Profile;
            Require(changed.PublicStats == card.PublicStats && changed.PublicSoloStats == card.PublicSoloStats &&
                changed.Career?.Hands == (card.PublicStats ? profile.Career.Hands : (long?)null) &&
                changed.SoloCareer?.TotalHands == (card.PublicSoloStats ? profile.SoloCareer.TotalHands : (long?)null),
                "A room privacy change did not update or redact the two careers independently.");
            Require(room.Wire.Frames.All(frame =>
            {
                string json = Encoding.UTF8.GetString(frame.Payload);
                return (card.PublicStats || !json.Contains(profile.Career.Hands.ToString())) &&
                    (card.PublicSoloStats || !json.Contains(profile.SoloCareer.TotalHands.ToString()));
            }), "A room privacy change broadcast a career that just became private.");
            sender.Close(connected.Peer);
            room.Pump();
        }
    }

    private static void TestPartyV5Items()
    {
        Require(PartyWire.Version == 5 && PartyWire.TryDecode(Encoding.UTF8.GetBytes("{\"Protocol\":5,\"Kind\":11}"),
            out PartyMessage missing) && missing.Count == 0, "The v5 decoder silently accepted a missing Count.");
        using var room = new V5Room();
        PartyClient owner = room.Join(TestProfile(0), host: true);
        PartyClient guest = room.Join(TestProfile(1), equipped: new Dictionary<CosmeticCategory, string>
            { [CosmeticCategory.PartyEffect] = "party-effect-dragon" });
        var events = new List<PartySocialEvent>();
        owner.Social += events.Add;
        foreach (int count in new[] { 0, -1, 2, 9, 11, int.MaxValue })
            SendGuest(count);
        SendGuest(1, "invented-prop");
        SendGuest(1, null, value: int.MaxValue);
        SendGuest(1, "frame-pearl");
        SendGuest(1, "party-effect-dragon");
        SendGuest(1, "prop-egg-single");
        SendGuest(1, "prop-flowers-single");
        Require(events.Count == 0 && guest.Error != null, "The host broadcast an invalid count, unknown prop, or forged inventory.");

        const string consumable = "prop-flowers-single";
        const string permanent = "party-effect-dragon";
        Require(!room.Server.GrantInteractionItem(2, consumable, -1) &&
            !room.Server.GrantInteractionItem(2, "made-up", 1) &&
            room.Server.GrantInteractionItem(2, consumable, 10), "Host-side consumable validation failed.");
        SendGuest(10, consumable, value: (int)PartyProp.Egg);
        SendGuest(10, consumable);
        Require(events.Count == 1 && events[0].Count == 10 && events[0].ItemId == consumable,
            "A legitimate ten-use batch did not broadcast exactly once.");
        room.Pump(2);
        SendGuest(1, consumable, time: 2);
        Require(events.Count == 1, "A consumable with no remaining uses was accepted.");

        Require(room.Server.GrantInteractionItem(2, permanent), "Host-side permanent ownership could not be assigned.");
        owner.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Flowers, Seat = 1, ItemId = permanent });
        room.Pump(2);
        Require(events.Count == 1 && owner.Error != null, "Another player used the guest's permanent unlock.");
        SendGuest(1, permanent, time: 2);
        SendGuest(10, permanent, time: 4);
        Require(events.Select(social => social.Count).SequenceEqual(new[] { 10, 1, 10 }) && !guest.Closed,
            "A permanent unlock was depleted or batch sending no longer works.");

        const PartyProp tower = PartyProp.ChampagneTower;
        const string towerId = "prop-champagne-tower";
        var receipts = new List<(int Id, string Error)>();
        guest.PropReceipt += (id, error) => receipts.Add((id, error));
        WithAccount((directory, ledger) =>
        {
            Require(ledger.SimulateRecharge(JincanShop.Packs[0].Id) == AccountResultCode.Success, "Could not initialize the prop wallet.");
            WriteAccountBalance(ledger, 51);
            Require(ledger.PayForPartyProp(tower, 2) == AccountResultCode.UnknownProp &&
                ledger.PayForPartyProp(tower, 10) == AccountResultCode.Success && ledger.Read().JincanBalance == 1 &&
                ledger.PayForPartyProp(tower, 1) == AccountResultCode.InsufficientJincan,
                "The ten-shot consumable did not charge atomically or reject an invalid count or insufficient balance.");
            SendGuest(1, "prop-folding-fan", (int)PartyProp.FoldingFan, time: 6);
            guest.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Seat = 0, Action = (int)tower, Count = 10, ItemId = towerId, PropRequestId = 1 });
            room.Pump(6);
            Require(events.Count == 3 && receipts.Count == 1 && receipts[0].Error != null,
                "A guest received a catalog prop without a host grant.");
            Require(ledger.PayForPartyProp(tower, 10, refund: true) == AccountResultCode.Success &&
                room.Host.GrantCatalogProp(1, PartySocial.PaidOption(towerId), 10,
                    (prop, count) => ledger.PayForPartyProp(prop.Value, count) == AccountResultCode.Success),
                "The host could not buy a ten-use grant.");
            room.Pump(6);
            Require(guest.Snapshot.PropGrants[towerId] == 10 && !owner.Snapshot.PropGrants.ContainsKey(towerId),
                "The grant balance did not reach only its recipient.");
            guest.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Seat = 0, Action = (int)tower, Count = 10, ItemId = towerId, PropRequestId = 2 });
            room.Pump(6);
            Require(!guest.Snapshot.PropGrants.ContainsKey(towerId), "The consumed grant balance was not synchronized.");
            guest.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Seat = 0, Action = (int)tower, Count = 1, ItemId = towerId, PropRequestId = 3 });
            room.Pump(8);
            Require(events.Count == 4 && events[^1].Count == 10 && events[^1].Value == (int)tower &&
                receipts.Count == 3 && receipts[1] == (2, null) && receipts[2].Id == 3 && receipts[2].Error != null,
                "An exhausted grant was reusable or the client missed a receipt.");
            SendGuest(1, "prop-fireworks", (int)tower, time: 8);
            Require(events.Count == 4 && ledger.Read().JincanBalance == 1,
                "A mismatched catalog prop was accepted or the authorizing wallet was charged twice.");
            const string fan = "prop-folding-fan";
            int purchases = 0;
            bool BuyFan(PartySocial.PropOption prop, int count) { purchases += count; return true; }
            Require(!room.Host.GrantCatalogProp(1, PartySocial.PaidOption(fan), 2, BuyFan) &&
                room.Host.GrantCatalogProp(1, PartySocial.PaidOption(fan), 10, BuyFan) &&
                room.Host.GrantCatalogProp(1, PartySocial.PaidOption(fan), 1, BuyFan) && purchases == 1,
                "A permanent unlock accepted an invalid count, charged per shot, or charged again.");
            SendGuest(10, fan, (int)PartyProp.FoldingFan, time: 8);
            SendGuest(1, fan, (int)PartyProp.FoldingFan, time: 10);
            Require(events.Count == 6 && guest.Snapshot.PropGrants[fan] == 1,
                "Sending a catalog permanent prop consumed the unlock.");
        });

        void SendGuest(int count, string id = null, int value = (int)PartyProp.Flowers, double time = 0)
        {
            guest.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Seat = 0, Action = value, Count = count, ItemId = id });
            room.Pump(time);
        }
    }

    private static void TestPartyV5Cosmetics()
    {
        using var room = new V5Room();
        PartyClient owner = room.Join(TestProfile(0), host: true);
        PartyClient guest = room.Join(TestProfile(1));
        room.Start(owner, new PartySettings { TurnSeconds = 0 }, owner, guest);
        PartyClient spectator = room.Join(TestProfile(2));
        var recipients = new[] { owner, guest, spectator };
        var broadcasts = new List<(PartyClient Client, int Seat, PartyCosmetics Cosmetics)>();
        foreach (PartyClient client in recipients)
            client.CosmeticsChanged += (seat, cosmetics) => broadcasts.Add((client, seat, cosmetics));
        guest.Send(new PartyMessage
        {
            Kind = PartyMessageKind.CosmeticUpdate, Seat = 0, Card = TestProfile(42).Card(),
            Cosmetics = new PartyCosmetics
            {
                CardBackId = "card-back-lotus", TableThemeId = "table-jade-teahouse",
                AvatarFrameId = "frame-pearl", PartyEffectId = "party-effect-dragon", ChipStyleId = "chips-jade"
            }
        });
        room.Pump();
        Require(broadcasts.Select(entry => entry.Client).SequenceEqual(recipients) &&
            broadcasts.All(entry => entry.Seat == 1 && entry.Cosmetics.AvatarFrameId == "frame-pearl" && entry.Cosmetics.ChipStyleId == "chips-jade") &&
            recipients.All(client => client.Snapshot.Seats[1].Profile is { Nickname: "P1", CardBackId: "card-back-lotus",
                TableThemeId: "table-jade-teahouse", PartyEffectId: "party-effect-dragon", ChipStyleId: "chips-jade" }) &&
            owner.Snapshot.Seats[0].Profile.CardBackId == null, "Runtime cosmetics did not reach the room or trusted a forged sender.");

        guest.UpdateCosmetics(new PartyCosmetics { CardBackId = "frame-pearl", TableThemeId = "table-green-felt" });
        room.Pump();
        Require(guest.Error != null && broadcasts.Count == 3 &&
            owner.Snapshot.Seats[1].Profile.TableThemeId == "table-jade-teahouse", "Cross-category cosmetics caused a partial update.");
        guest.UpdateCosmetics(new PartyCosmetics());
        room.Pump();
        Require(broadcasts.Count == 6 && recipients.All(client => client.Snapshot.Seats[1].Profile.CardBackId == null),
            "Clearing cosmetics did not restore the fallback for every viewer.");
    }

    private static void TestPartyV5History()
    {
        using var room = new V5Room();
        PartyClient owner = room.Join(TestProfile(0), host: true);
        PartyProfile guestProfile = TestProfile(1);
        PartyClient guest = room.Join(guestProfile);
        const int hands = PartyWire.HistoryPageSize + 2;
        room.Start(owner, new PartySettings { Hands = hands, TurnSeconds = 0, StartingChips = 20000, NextHandSeconds = 0 }, owner, guest);
        string guestToken = guest.Snapshot.ReconnectToken;
        Require(owner.Snapshot.ReconnectToken != guestToken &&
            owner.Snapshot.ChipHistory.Single().Stacks.SequenceEqual(new long?[] { 20000, 20000, null, null, null, null, null, null }),
            "The initial checkpoint did not capture pre-blind buy-ins.");
        for (int hand = 1; hand <= hands + 3; hand++)
        {
            PartySnapshot live = owner.Snapshot;
            Require(live.Hand == hand && live.ChipHistory.Count == hand,
                $"Expected hand {hand} with {hand} checkpoints; got hand {live.Hand} with {live.ChipHistory.Count}.");
            (live.Turn == 0 ? owner : guest).Act(HoldemAction.Fold);
            room.Pump();
            PartySnapshot settled = owner.Snapshot;
            Require(settled.ChipHistory.Count == hand + 1 && settled.ChipHistory[hand].HandIndex == hand &&
                settled.ChipHistory[hand].Stacks.Where(stack => stack.HasValue).Sum() == 40000 &&
                settled.ChipHistory[hand].Stacks[0] == settled.Seats[0].Stack && settled.PreviousHand.HandIndex == hand,
                "A settlement checkpoint lost chips, history order, or the previous-hand summary.");
            if (hand == hands + 3)
                break;
            foreach (PartyClient client in new[] { owner, guest })
            {
                client.Send(new PartyMessage
                {
                    Kind = hand == hands ? PartyMessageKind.Vote : PartyMessageKind.Next,
                    Match = settled.Match, Hand = hand, VoteRound = client.Snapshot.VoteRound, Ready = true
                });
                room.Pump();
            }
        }
        PartySnapshot expected = owner.Snapshot;
        guest.Dispose();
        room.Pump();
        PartyClient impostor = room.Join(guestProfile);
        Require(impostor.Closed && impostor.Snapshot == null, "A profile ID alone reclaimed a disconnected seat.");
        room.Wire.Frames.Clear();
        PartyClient returned = room.Join(guestProfile, reconnectToken: guestToken,
            equipped: new Dictionary<CosmeticCategory, string> { [CosmeticCategory.AvatarFrame] = "frame-pearl" });
        room.Pump();
        Require(!returned.Closed && returned.Snapshot != null && returned.Snapshot.Me == 1 &&
            returned.Snapshot.ChipHistory.Select(point => point.HandIndex).SequenceEqual(Enumerable.Range(0, hands + 4)) &&
            returned.Snapshot.ChipHistory.Zip(expected.ChipHistory, (a, b) => a.Stacks.SequenceEqual(b.Stacks)).All(equal => equal) &&
            returned.Snapshot.PreviousHand.HandIndex == hands + 3 &&
            owner.Snapshot.Seats[1].Profile.AvatarFrameId == "frame-pearl" &&
            room.Wire.Frames.Count(frame => PartyJson.Decode<PartyReply>(frame.Payload).Kind == PartyMessageKind.ChipHistory) == 2,
            "A verified reconnect did not receive every checkpoint across paginated history and the +3 extension.");
        owner.Send(new PartyMessage { Kind = PartyMessageKind.ReturnToRoom, Match = expected.Match, Hand = expected.Hand });
        room.Pump();
        Require(returned.Snapshot.ChipHistory.Count == 0 && returned.Snapshot.PreviousHand == null,
            "The previous match was retained after returning to the ready room.");
    }

    private static void TestPartyV5Spectators()
    {
        using var room = new V5Room();
        PartyClient[] players = Enumerable.Range(0, 8).Select(index => room.Join(TestProfile(index), host: index == 0)).ToArray();
        PartyClient owner = players[0];
        room.Start(owner, new PartySettings { Hands = 1, TurnSeconds = 0 }, players);
        owner.SendChat("already dealt");
        owner.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Seat = 1, Action = (int)PartyProp.Coffee });
        room.Pump();
        while (owner.Snapshot.Board.Length == 0)
            room.CheckOrCall(players);
        PartyClient viewer = room.Join(TestProfile(9));
        PartySnapshot observed = viewer.Snapshot;
        Require(observed.Seats[observed.Me].Spectator && observed.Seats[observed.Me].Stack == 0 &&
            observed.Board.SequenceEqual(owner.Snapshot.Board) && observed.Pot == owner.Snapshot.Pot &&
            observed.Seats.All(seat => seat.Hole == null) && observed.ChipHistory.Count == 1 &&
            observed.ChatHistory.Single().Text == "already dealt" && observed.SocialHistory.Single().Value == (int)PartyProp.Coffee,
            "A mid-hand viewer at a full table did not receive the complete public state.");
        foreach (HoldemAction action in Enum.GetValues(typeof(HoldemAction)))
        {
            viewer.Send(new PartyMessage
            {
                Kind = PartyMessageKind.Act, Seat = observed.Turn, Action = (int)action, RaiseTo = 100,
                Hand = observed.Hand, Match = observed.Match, Revision = observed.Revision
            });
            room.Pump();
            Require(viewer.Error != null && room.Server.Snapshot(1, 0).Revision == observed.Revision,
                "A forged spectator action advanced the authoritative round.");
        }
        int messages = 0;
        int props = 0;
        owner.Chat += message => { if (message.Text == "watching") messages++; };
        owner.Social += social => { if (social.From == observed.Me) props++; };
        viewer.SendChat("watching");
        viewer.Send(new PartyMessage { Kind = PartyMessageKind.Prop, Action = (int)PartyProp.Flowers, Seat = 0 });
        room.Pump();
        Require(messages == 1 && props == 1, "A spectator could not participate in room chat and interactions.");
        while (owner.Snapshot.Phase == PartyPhase.Playing)
            room.CheckOrCall(players);
        Require(owner.Snapshot.Standings.Length == 8 && viewer.Snapshot.Seats[viewer.Snapshot.Me].Spectator,
            "The spectator entered match standings or took a buy-in.");
        owner.Send(new PartyMessage { Kind = PartyMessageKind.ReturnToRoom, Match = observed.Match, Hand = observed.Hand });
        room.Pump();
        players[7].Dispose();
        room.Pump();
        viewer.Send(new PartyMessage { Kind = PartyMessageKind.Ready, Ready = true });
        room.Pump();
        Require(viewer.Snapshot.Phase == PartyPhase.Waiting && viewer.Snapshot.Me == 7 && viewer.Snapshot.Seats[7].Ready &&
            !viewer.Snapshot.Seats[7].Spectator, "The waiting spectator could not take a vacated seat for the next match.");
    }

    private static void TestPartyV5BestHandAndReplay()
    {
        Card Heart(int rank) => new Card(rank, Suit.Hearts);
        int[] indices = new int[5];
        var royal = new[] { Heart(10), Heart(11), Heart(12), Heart(13), Heart(1) };
        StudHand boardOnly = HoldemRound.BestHand(new[] { new Card(1, Suit.Spades), new Card(10, Suit.Spades) }, royal, indices);
        Require(indices.SequenceEqual(new[] { 2, 3, 4, 5, 6 }), "A board-only royal flush selected a hole card.");
        StudHand withHole = HoldemRound.BestHand(new[] { Heart(1), Heart(13) },
            new[] { Heart(10), new Card(9, Suit.Diamonds), Heart(11), Heart(12), new Card(1, Suit.Clubs) }, indices);
        Require(withHole.Strength == boardOnly.Strength && indices.SequenceEqual(new[] { 0, 1, 2, 4, 5 }),
            "The best-five evaluator did not identify the precise hole and board cards.");

        using var room = new V5Room();
        PartyClient owner = room.Join(TestProfile(0), host: true);
        PartyClient guest = room.Join(TestProfile(1));
        PartyClient[] players = { owner, guest };
        room.Start(owner, new PartySettings { Hands = 2, TurnSeconds = 0, NextHandSeconds = 0 }, players);
        Require(players.All(client => client.Snapshot.CurrentBestHandName == null), "Preflop exposed a five-card hand name.");
        while (owner.Snapshot.Phase == PartyPhase.Playing)
        {
            foreach (PartyClient client in players.Where(client => client.Snapshot.Board.Length >= 3))
            {
                PartySnapshot state = client.Snapshot;
                Card[] hole = state.Seats[state.Me].Hole.Select(HoldemPartyServer.Unpack).ToArray();
                Card[] board = state.Board.Select(HoldemPartyServer.Unpack).ToArray();
                Require(state.CurrentBestHandName == HoldemRound.BestHand(hole, board).Name &&
                    state.Seats.All(seat => seat.HandName == null && seat.BestFiveIndices == null),
                    "The live best hand was missing, incorrect, or included in another seat's view.");
            }
            room.CheckOrCall(players);
        }
        PartySnapshot settled = owner.Snapshot;
        PartyHandReplay replay = settled.PreviousHand;
        Require(settled.Showdown && replay.Pot == settled.Pot && replay.Board.SequenceEqual(settled.Board) &&
            replay.Actions.Any(action => action.Action == (int)HoldemAction.Call && action.Amount == settled.SmallBlind) &&
            replay.Winners.Sum(winner => winner.Award) == settled.Pot &&
            replay.Winners.All(winner => winner.Net == settled.Seats[winner.Seat].Net) &&
            players.All(client => client.Snapshot.CurrentBestHandName == null),
            "The previous-hand summary lost an action, board, pot, or winner.");
        foreach (PartySeatView seat in settled.Seats.Take(2))
        {
            Card[] cards = seat.Hole.Concat(settled.Board).Select(HoldemPartyServer.Unpack).ToArray();
            Card[] chosen = seat.BestFiveIndices.Select(index => cards[index]).ToArray();
            StudHand exact = StudHand.Evaluate(chosen[0], chosen[1], chosen[2], chosen[3], chosen[4], breakTiesBySuit: false);
            Require(seat.HandName == exact.Name && exact.Strength ==
                HoldemRound.BestHand(cards.Take(2).ToArray(), cards.Skip(2).ToArray()).Strength,
                "The wire showdown indices did not resolve to an optimal five-card hand.");
        }
        foreach (PartyClient client in players)
            client.Send(new PartyMessage { Kind = PartyMessageKind.Next, Match = settled.Match, Hand = settled.Hand });
        room.Pump();
        Require(owner.Snapshot.Hand == 2 && owner.Snapshot.PreviousHand.HandIndex == 1 &&
            owner.Snapshot.PreviousHand.Board.SequenceEqual(replay.Board), "Dealing the next hand erased the last replay.");
    }

    private sealed class V5Room : IDisposable
    {
        internal readonly LoopbackTransport.Network Network = new LoopbackTransport.Network();
        internal readonly RecordingTransport Wire;
        internal readonly HoldemPartyServer Server = new HoldemPartyServer(new Random(122));
        internal readonly PartyHost Host;
        private readonly List<PartyClient> clients = new List<PartyClient>();

        internal V5Room()
        {
            Wire = new RecordingTransport(new LoopbackTransport(Network));
            Host = new PartyHost(Wire, 0, Server);
        }

        internal PartyClient Join(PartyProfile profile, bool host = false, string reconnectToken = null,
            IReadOnlyDictionary<CosmeticCategory, string> equipped = null)
        {
            var client = new PartyClient(new LoopbackTransport(Network), profile, host ? Host.OwnerKey : null,
                equipped, reconnectToken: reconnectToken);
            clients.Add(client);
            client.Connect("loopback", Host.Port, 0);
            Pump();
            return client;
        }

        internal void Start(PartyClient owner, PartySettings settings, params PartyClient[] players)
        {
            owner.Send(new PartyMessage { Kind = PartyMessageKind.Configure, Settings = settings });
            foreach (PartyClient player in players)
                player.Send(new PartyMessage { Kind = PartyMessageKind.Ready, Ready = true });
            owner.Send(new PartyMessage { Kind = PartyMessageKind.Start });
            Pump();
        }

        internal void CheckOrCall(PartyClient[] players)
        {
            PartyClient active = players[players[0].Snapshot.Turn];
            active.Act(active.Snapshot.ToCall > 0 ? HoldemAction.Call : HoldemAction.Check);
            Pump();
        }

        internal void Pump(double now = 0)
        {
            foreach (PartyClient client in clients.Where(client => !client.Closed))
                client.Pump(now);
            Host.Pump(now);
            foreach (PartyClient client in clients.Where(client => !client.Closed))
                client.Pump(now);
        }

        public void Dispose()
        {
            foreach (PartyClient client in clients)
                client.Dispose();
            Host.Dispose();
        }
    }
}
