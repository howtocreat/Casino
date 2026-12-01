using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal sealed class HoldemPartyServer
    {
        internal const int MaxPlayers = 8;

        private sealed class Player
        {
            internal int Peer;
            internal PartyProfile Profile;
            internal bool Ready;
            internal bool Connected = true;
            internal bool ChangedChips;
            internal long[] Chips;
        }

        private readonly Player[] players = new Player[MaxPlayers];
        private readonly Random random;
        private readonly Func<DateTimeOffset> utcNow;
        private HoldemRound round;
        private int[] atTable = Array.Empty<int>();
        private long[] potChips;
        private int button = -1;
        private int hostPeer;
        private double deadline;

        internal string RoomId { get; } = Guid.NewGuid().ToString("N");
        internal PartySettings Settings { get; private set; } = new PartySettings();
        internal PartyPhase Phase { get; private set; }
        internal int Hand { get; private set; }
        internal long TotalStartingChips { get; private set; }
        internal IEnumerable<int> ConnectedPeers => players.Where(player => player?.Connected == true).Select(player => player.Peer);
        internal event Action<int, PartyHandRecord> HandSettled;

        internal HoldemPartyServer(Random random = null, Func<DateTimeOffset> utcNow = null)
        {
            this.random = random ?? new Random(Guid.NewGuid().GetHashCode());
            this.utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        }

        internal bool Join(int peer, PartyProfile supplied, bool host)
        {
            PartyProfile profile = PartyProfile.Sanitize(supplied);
            if (Phase != PartyPhase.Waiting || profile == null || peer <= 0 || host != (players[0] == null) ||
                players.Any(player => player != null && (player.Peer == peer || player.Profile.PlayerId == profile.PlayerId)))
                return false;

            int seat = Array.FindIndex(players, player => player == null);
            if (seat < 0)
                return false;

            players[seat] = new Player { Peer = peer, Profile = profile };
            if (host)
                hostPeer = peer;
            return true;
        }

        internal bool SetReady(int peer, bool ready)
        {
            int seat = SeatFor(peer);
            if (Phase != PartyPhase.Waiting || seat < 0)
                return false;
            players[seat].Ready = ready;
            return true;
        }

        internal bool Configure(int peer, PartySettings settings)
        {
            if (peer != hostPeer || Phase != PartyPhase.Waiting || settings?.IsValid != true)
                return false;
            Settings = settings.Copy();
            foreach (Player player in players)
                if (player != null)
                    player.Ready = false;
            return true;
        }

        internal int Kick(int peer, int seat)
        {
            if (peer != hostPeer || Phase != PartyPhase.Waiting || seat <= 0 || seat >= MaxPlayers || players[seat] == null)
                return 0;
            int removed = players[seat].Peer;
            players[seat] = null;
            return removed;
        }

        internal bool Disconnect(int peer, double now)
        {
            int seat = SeatFor(peer);
            if (seat < 0)
                return false;
            if (Phase == PartyPhase.Waiting)
                players[seat] = null;
            else
            {
                players[seat].Connected = false;
                ClearChanges();
                int index = Array.IndexOf(atTable, seat);
                if (Phase == PartyPhase.Playing && index >= 0)
                {
                    int oldTurn = round.Turn;
                    if (round.FoldAway(index) && (round.Result != null || oldTurn != round.Turn))
                        Advance(now);
                }
                else if (Phase == PartyPhase.BetweenHands && !HasConnectedStack())
                    Phase = PartyPhase.Finished;
            }
            return true;
        }

        internal bool Start(int peer, double now)
        {
            if (peer != hostPeer || Phase != PartyPhase.Waiting)
                return false;
            Player[] seated = players.Where(player => player != null).ToArray();
            if (seated.Length < 2 || seated.Any(player => !player.Ready))
                return false;

            TotalStartingChips = (long)seated.Length * Settings.StartingChips;
            foreach (Player player in seated)
                player.Chips = ChipStackAllocator.Allocate(Settings.StartingChips, Settings.SmallBlind, Settings.BigBlind);
            Deal(now);
            return true;
        }

        internal bool NextHand(int peer, int hand, double now)
        {
            if (peer != hostPeer || Phase != PartyPhase.BetweenHands || hand != Hand)
                return false;
            Deal(now);
            return true;
        }

        internal bool Act(int peer, int hand, int revision, HoldemAction action, long raiseTo, double now)
        {
            if (Phase != PartyPhase.Playing || hand != Hand || revision != round.Revision ||
                atTable[round.Turn] != SeatFor(peer) || now >= deadline)
                return false;

            // Keep prior change markers on a rejected action.
            if ((action == HoldemAction.Check && round.ToCall != 0) ||
                (action == HoldemAction.Call && round.ToCall == 0) ||
                (action == HoldemAction.Raise && (!round.CanRaise || raiseTo < round.MinimumRaiseTo || raiseTo > round.MaximumRaiseTo)) ||
                !Enum.IsDefined(typeof(HoldemAction), action))
                return false;

            ClearChanges();
            Apply(action, raiseTo, now);
            return true;
        }

        internal bool Tick(double now)
        {
            if (Phase != PartyPhase.Playing || now < deadline)
                return false;

            ClearChanges();
            Apply(round.ToCall == 0 ? HoldemAction.Check : HoldemAction.Fold, 0, now);
            return true;
        }

        internal PartySnapshot Snapshot(int peer, double now)
        {
            int viewer = SeatFor(peer);
            bool live = Phase == PartyPhase.Playing;
            bool acting = live && atTable[round.Turn] == viewer;
            (int small, int big) = Settings.Blinds(Math.Max(1, Hand));
            return new PartySnapshot
            {
                Settings = Settings.Copy(), Phase = Phase, Me = viewer, Hand = Hand,
                Revision = round?.Revision ?? 0, Button = button,
                Turn = live ? atTable[round.Turn] : -1, SmallBlindSeat = round == null ? -1 : atTable[round.SmallBlindSeat],
                BigBlindSeat = round == null ? -1 : atTable[round.BigBlindSeat], SmallBlind = small, BigBlind = big,
                Street = (int)(round?.Street ?? HoldemStreet.Preflop),
                Board = round == null ? Array.Empty<int>() : Pack(round.Board), Showdown = round?.Showdown == true,
                Seats = Enumerable.Range(0, MaxPlayers).Select(seat => SeatView(seat, viewer)).ToArray(),
                Pots = round == null ? Array.Empty<PartyPotView>() : round.Pots
                    .Select(pot => new PartyPotView { Amount = pot.Amount, Winners = pot.WinningSeats.Select(index => atTable[index]).ToArray() }).ToArray(),
                Pot = round?.Pot ?? 0, ToCall = acting ? round.ToCall : 0, MayRaise = acting && round.CanRaise,
                MinimumRaiseTo = acting ? round.MinimumRaiseTo : 0, MaximumRaiseTo = acting ? round.MaximumRaiseTo : 0,
                SecondsLeft = live && Settings.TurnSeconds > 0 ? Math.Max(0, deadline - now) : -1
            };
        }

        internal LanRoomSummary Summary(int port)
        {
            Player host = players[0];
            if (host == null)
                return null;
            return new LanRoomSummary
            {
                Protocol = PartyWire.Version, Id = RoomId, Port = port, Name = host.Profile.Nickname,
                Avatar = host.Profile.Avatar, Frame = host.Profile.Frame, Phase = Phase,
                Players = players.Count(player => player != null), Settings = Settings.Copy()
            };
        }

        internal static Card Unpack(int card) => new Card(card % 13 + 1, (Suit)(card / 13));

        private static int[] Pack(IEnumerable<Card> cards) => cards.Select(card => 13 * (int)card.Suit + card.Rank - 1).ToArray();

        private int SeatFor(int peer) => Array.FindIndex(players, player => player?.Connected == true && player.Peer == peer);

        private PartySeatView SeatView(int seat, int viewer)
        {
            Player player = players[seat];
            if (player == null)
                return new PartySeatView { Seat = seat };

            int index = Array.IndexOf(atTable, seat);
            HoldemRound.Seat current = index < 0 ? null : round.Seats[index];
            bool revealed = current != null && (seat == viewer || (round.Showdown && !current.Folded));
            long stack = player.Chips == null ? Settings.StartingChips : ChipStackAllocator.Value(player.Chips);
            PartyProfile profile = player.Profile.Card();
            if (seat != viewer)
                profile.PlayerId = null;
            return new PartySeatView
            {
                Seat = seat, Profile = profile, Ready = player.Ready, Connected = player.Connected,
                Host = player.Peer == hostPeer, Chips = player.Chips == null ? null : (long[])player.Chips.Clone(),
                Stack = stack, StreetBet = current?.StreetBet ?? 0, Paid = current?.TotalBet ?? 0,
                Folded = current?.Folded == true, AllIn = Phase == PartyPhase.Playing && current != null && stack == 0 && !current.Folded,
                Watching = Phase != PartyPhase.Playing ? stack == 0 : current == null, ChangedChips = player.ChangedChips,
                Status = current?.Status, Hole = revealed ? Pack(current.Hole) : null,
                HandName = revealed ? current.HandName : null, Award = current?.Award ?? 0,
                Net = round?.Result == null || current == null ? 0 : current.Payout - current.TotalBet
            };
        }

        private void Deal(double now)
        {
            ClearChanges();
            Hand++;
            Phase = PartyPhase.Playing;
            atTable = Enumerable.Range(0, MaxPlayers).Where(seat => players[seat] != null &&
                ChipStackAllocator.Value(players[seat].Chips) > 0).ToArray();
            int index = Array.FindIndex(atTable, seat => seat > button);
            if (index < 0)
                index = 0;
            button = atTable[index];
            potChips = new long[ChipStackAllocator.Denominations.Count];
            (int small, int big) = Settings.Blinds(Hand);
            var entrants = atTable.Select(seat => (players[seat].Profile.Nickname, ChipStackAllocator.Value(players[seat].Chips))).ToArray();
            round = new HoldemRound(random, entrants, index, small, big, collectChips: Collect,
                sittingOut: roundSeat => !players[atTable[roundSeat]].Connected);
            Advance(now);
        }

        private void Collect(int index, long amount)
        {
            Player player = players[atTable[index]];
            long[] paid = AutoChangeMaker.Pay(player.Chips, amount, out bool changed);
            player.ChangedChips |= changed;
            ChipStackAllocator.Add(potChips, paid);
        }

        private void Apply(HoldemAction action, long raiseTo, double now)
        {
            if (!round.Act(round.Turn, action, raiseTo))
                throw new InvalidOperationException("The authoritative action was rejected after validation.");
            Advance(now);
        }

        private void ClearChanges()
        {
            foreach (Player player in players)
                if (player != null)
                    player.ChangedChips = false;
        }

        private void Advance(double now)
        {
            if (round.Result == null)
            {
                deadline = Settings.TurnSeconds > 0 ? now + Settings.TurnSeconds : double.PositiveInfinity;
                return;
            }

            string time = utcNow().ToString("O");
            int[] board = Pack(round.Board);
            for (int index = 0; index < atTable.Length; index++)
            {
                Player player = players[atTable[index]];
                HoldemRound.Seat seat = round.Seats[index];
                ChipStackAllocator.Add(player.Chips, AutoChangeMaker.Pay(potChips, seat.Payout, out _));
                StudHand hand = board.Length < 3 ? default : HoldemRound.BestHand(seat.Hole, round.Board);
                int playerIndex = index;
                var record = new PartyHandRecord
                {
                    Id = RoomId + "-" + Hand, TimeUtc = time, Hole = Pack(seat.Hole), Board = board,
                    Net = seat.Payout - seat.TotalBet, Won = seat.Award, Strength = hand.Strength,
                    HandName = board.Length < 3 ? null : hand.Name,
                    Voluntary = round.Moves.Any(move => move.Seat == playerIndex && move.Street == HoldemStreet.Preflop &&
                        (move.Action == HoldemAction.Call || move.Action == HoldemAction.Raise))
                };
                player.Profile.Career?.Apply(record);
                if (player.Connected)
                    HandSettled?.Invoke(player.Peer, record);
            }

            Phase = Hand >= Settings.Hands || players.Any(player => player != null &&
                ChipStackAllocator.Value(player.Chips) == TotalStartingChips) || !HasConnectedStack()
                ? PartyPhase.Finished : PartyPhase.BetweenHands;
        }

        private bool HasConnectedStack() =>
            players.Any(player => player?.Connected == true && ChipStackAllocator.Value(player.Chips) > 0);
    }
}
