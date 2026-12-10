using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal enum HoldemStreet { Preflop, Flop, Turn, River }
    internal enum HoldemAction { Fold, Check, Call, Raise }

    internal readonly struct HoldemMove
    {
        internal readonly int Seat;
        internal readonly HoldemStreet Street;
        internal readonly HoldemAction Action;
        internal readonly double Size;
        internal readonly double Seconds;
        internal readonly long Amount;

        internal HoldemMove(int seat, HoldemStreet street, HoldemAction action, double size, double seconds, long amount = 0)
        {
            Seat = seat;
            Street = street;
            Action = action;
            Size = size;
            Seconds = seconds;
            Amount = amount;
        }
    }

    internal sealed class HoldemRound
    {
        // Amounts are measured in whole 10-QM chips throughout the poker engine.
        internal const int SmallBlind = 1;
        internal const int BigBlind = 2;
        internal const int MaxOpponents = 5;

        internal sealed class Seat
        {
            internal readonly string Name;
            internal readonly Card[] Hole = new Card[2];
            internal long Chips { get; set; }
            internal long TotalBet { get; set; }
            internal long StreetBet { get; set; }
            internal long LastActedAt { get; set; } = -1;
            internal long Payout { get; set; }
            internal long Award { get; set; }
            internal bool Folded { get; set; }
            internal string HandName { get; set; } = string.Empty;
            internal string Status { get; set; } = string.Empty;
            internal bool CanAct => !Folded && Chips > 0;

            internal Seat(string name, long chips)
            {
                Name = name;
                Chips = chips;
            }
        }

        private readonly Func<Card> draw;
        private readonly bool chargeRake;
        private readonly Action<int, long> collectChips;
        private readonly Seat[] seats;
        private readonly List<Card> board = new List<Card>(5);
        private readonly List<HoldemMove> moves = new List<HoldemMove>();
        private long tableBet;
        private long lastFullRaise;
        private long awardedPot;
        private readonly List<(long Amount, int[] WinningSeats)> pots = new List<(long, int[])>();

        internal IReadOnlyList<Seat> Seats => seats;
        internal IReadOnlyList<Card> Board => board;
        internal IReadOnlyList<HoldemMove> Moves => moves;
        internal IReadOnlyList<(long Amount, int[] WinningSeats)> Pots => pots;
        internal int SmallBlindAmount { get; }
        internal int BigBlindAmount { get; }
        internal int Button { get; }
        internal int SmallBlindSeat { get; }
        internal int BigBlindSeat { get; }
        internal int Turn { get; private set; } = -1;
        internal HoldemStreet Street { get; private set; }
        internal int Revision { get; private set; }
        internal bool Showdown { get; private set; }
        internal RoundResult Result { get; private set; }
        internal string ResultDetail { get; private set; }
        internal long Rake { get; private set; }
        internal long Pot => Result == null ? seats.Sum(seat => seat.TotalBet) : awardedPot;
        internal long ToCall => Turn < 0 ? 0 : Math.Min(seats[Turn].Chips, Due(Turn));
        internal long MaximumRaiseTo => Turn < 0 ? 0 : seats[Turn].Chips + seats[Turn].StreetBet;
        internal long MinimumRaiseTo => Math.Min(MaximumRaiseTo, tableBet + lastFullRaise);
        internal bool CanRaise => Turn >= 0 && MaximumRaiseTo > tableBet && seats.Count(seat => seat.CanAct) > 1 &&
            (seats[Turn].LastActedAt < 0 || tableBet - seats[Turn].LastActedAt >= lastFullRaise);

        internal HoldemRound(Random random, IReadOnlyList<(string Name, long Chips)> players, int button,
            int smallBlind = SmallBlind, int bigBlind = BigBlind, bool chargeRake = false,
            Action<int, long> collectChips = null, Func<int, bool> sittingOut = null)
        {
            if (players.Count < 2 || players.Count > 8 || players.Any(player => player.Chips <= 0))
                throw new ArgumentException("Seat two to eight players with chips.", nameof(players));

            seats = players.Select(player => new Seat(player.Name, player.Chips)).ToArray();
            this.chargeRake = chargeRake;
            this.collectChips = collectChips;
            SmallBlindAmount = smallBlind;
            BigBlindAmount = bigBlind;
            tableBet = lastFullRaise = bigBlind;
            Button = button;
            SmallBlindSeat = seats.Length == 2 ? Button : Next(Button);
            BigBlindSeat = Next(SmallBlindSeat);
            var deck = new Shoe(random, deckCount: 1, cutCard: 52);
            deck.PrepareRound();
            draw = deck.Draw;
            for (int card = 0; card < 2; card++)
            for (int offset = 1; offset <= seats.Length; offset++)
                seats[(Button + offset) % seats.Length].Hole[card] = draw();
            Pay(SmallBlindSeat, smallBlind, "小盲");
            Pay(BigBlindSeat, bigBlind, "大盲");
            if (sittingOut != null)
                for (int seat = 0; seat < seats.Length; seat++)
                    if (sittingOut(seat))
                    {
                        seats[seat].Folded = true;
                        seats[seat].Status = "离线弃牌";
                    }
            Advance(Next(BigBlindSeat));
        }

        internal bool FoldAway(int seat)
        {
            if (Result != null || !seats[seat].CanAct)
                return false;
            seats[seat].Folded = true;
            seats[seat].Status = "离线弃牌";
            moves.Add(new HoldemMove(seat, Street, HoldemAction.Fold, 0, -1));
            Revision++;
            Advance(Turn == seat ? Next(seat) : Turn);
            return true;
        }

        internal bool Act(int seat, HoldemAction action, long raiseTo = 0, double seconds = -1)
        {
            if (seat < 0 || seat != Turn)
                return false;

            Seat player = seats[seat];
            long oldBet = player.StreetBet;
            long oldPot = Pot;
            switch (action)
            {
                case HoldemAction.Fold:
                    player.Folded = true;
                    player.Status = "弃牌";
                    break;
                case HoldemAction.Check when ToCall == 0:
                    player.Status = "过牌";
                    break;
                case HoldemAction.Call when ToCall > 0:
                    Pay(seat, ToCall, "跟注");
                    break;
                case HoldemAction.Raise when CanRaise && raiseTo >= MinimumRaiseTo && raiseTo <= MaximumRaiseTo:
                    Pay(seat, raiseTo - player.StreetBet, tableBet == 0 ? "下注" : "加注");
                    lastFullRaise = Math.Max(lastFullRaise, raiseTo - tableBet);
                    tableBet = raiseTo;
                    break;
                default:
                    return false;
            }

            player.LastActedAt = tableBet;
            moves.Add(new HoldemMove(seat, Street, action,
                (double)(player.StreetBet - oldBet) / Math.Max(BigBlindAmount, oldPot), seconds, player.StreetBet - oldBet));
            Revision++;
            Advance(Next(seat));
            return true;
        }

        private HoldemRound(HoldemRound source, Card[] sampledDeck)
        {
            seats = new Seat[source.seats.Length];
            int cursor = 0;
            for (int i = 0; i < seats.Length; i++)
            {
                Seat seat = source.seats[i];
                seats[i] = new Seat(seat.Name, seat.Chips)
                {
                    TotalBet = seat.TotalBet, StreetBet = seat.StreetBet, LastActedAt = seat.LastActedAt,
                    Folded = seat.Folded
                };
                if (i == 0)
                    Array.Copy(seat.Hole, seats[i].Hole, 2);
                else if (sampledDeck != null && !seat.Folded)
                {
                    seats[i].Hole[0] = sampledDeck[cursor++];
                    seats[i].Hole[1] = sampledDeck[cursor++];
                }
            }
            if (sampledDeck != null)
                draw = () => sampledDeck[cursor++];
            board.AddRange(source.board);
            moves.AddRange(source.moves);
            Button = source.Button;
            SmallBlindSeat = source.SmallBlindSeat;
            BigBlindSeat = source.BigBlindSeat;
            Turn = source.Turn;
            Street = source.Street;
            Revision = source.Revision;
            SmallBlindAmount = source.SmallBlindAmount;
            BigBlindAmount = source.BigBlindAmount;
            tableBet = source.tableBet;
            lastFullRaise = source.lastFullRaise;
            chargeRake = source.chargeRake;
        }

        // Advice copies only information visible to seat 0. Real burns and opposing holes stay in the live hand.
        internal HoldemRound AdviceSnapshot() => new HoldemRound(this, null);

        internal HoldemRound SimulateWith(Card[] unseen) => new HoldemRound(this, unseen);

        private int Next(int seat) => (seat + 1) % seats.Length;

        private void Pay(int seat, long chips, string status)
        {
            Seat player = seats[seat];
            long paid = Math.Min(chips, player.Chips);
            collectChips?.Invoke(seat, paid);
            player.Chips -= paid;
            player.StreetBet += paid;
            player.TotalBet += paid;
            player.Status = (player.Chips == 0 ? "全押" : status) + " " + (paid * (collectChips == null ? WagerLimits.ChipSize : 1));
        }

        private long Due(int seat)
        {
            long required = seats.Count(player => player.CanAct) > 1
                ? tableBet : seats.Where(player => !player.Folded).Max(player => player.StreetBet);
            return Math.Max(0, required - seats[seat].StreetBet);
        }

        private void Advance(int start)
        {
            Turn = -1;
            if (seats.Count(seat => !seat.Folded) == 1)
            {
                Settle(false);
                return;
            }

            int able = seats.Count(seat => seat.CanAct);
            for (int offset = 0; offset < seats.Length; offset++)
            {
                int index = (start + offset) % seats.Length;
                Seat seat = seats[index];
                if (seat.CanAct && (Due(index) > 0 || (able > 1 && seat.LastActedAt < 0)))
                {
                    Turn = index;
                    return;
                }
            }

            if (able < 2)
            {
                while (Street < HoldemStreet.River)
                    DealNextStreet();
            }
            if (Street == HoldemStreet.River)
            {
                Settle(true);
                return;
            }

            DealNextStreet();
            Turn = Enumerable.Range(1, seats.Length)
                .Select(offset => (Button + offset) % seats.Length)
                .First(index => seats[index].CanAct);
        }

        private void DealNextStreet()
        {
            Street++;
            draw(); // Burn one before each community-card deal.
            int newCards = Street == HoldemStreet.Flop ? 3 : 1;
            for (int card = 0; card < newCards; card++)
                board.Add(draw());
            tableBet = 0;
            lastFullRaise = BigBlindAmount;
            foreach (Seat seat in seats)
            {
                seat.StreetBet = 0;
                seat.LastActedAt = -1;
                if (seat.CanAct)
                    seat.Status = string.Empty;
            }
        }

        private void Settle(bool showdown)
        {
            Showdown = showdown;
            var strengths = new StudHand[seats.Length];
            if (showdown)
            {
                for (int index = 0; index < seats.Length; index++)
                    if (!seats[index].Folded)
                    {
                        strengths[index] = BestHand(seats[index].Hole, board);
                        seats[index].HandName = strengths[index].Name;
                    }
            }

            var payouts = new long[seats.Length];
            var awards = new long[seats.Length];
            long returnedToPlayer = 0;
            long previous = 0;
            // Each contribution level is a separate pot. Folded money stays in the pot.
            foreach (long level in seats.Select(seat => seat.TotalBet).Where(bet => bet > 0).Distinct().OrderBy(bet => bet))
            {
                int[] contributors = Enumerable.Range(1, seats.Length)
                    .Select(offset => (Button + offset) % seats.Length)
                    .Where(index => seats[index].TotalBet >= level).ToArray();
                long amount = (level - previous) * contributors.Length;
                previous = level;
                if (contributors.Length == 1)
                {
                    int index = contributors[0];
                    payouts[index] += amount;
                    if (index == 0)
                        returnedToPlayer += amount;
                    continue;
                }
                int[] eligible = contributors.Where(index => !seats[index].Folded).ToArray();
                if (eligible.Length == 0)
                {
                    // Dead contributions belong to the highest remaining contested layer.
                    eligible = Enumerable.Range(1, seats.Length).Select(offset => (Button + offset) % seats.Length)
                        .Where(index => !seats[index].Folded).ToArray();
                    long highest = eligible.Max(index => seats[index].TotalBet);
                    eligible = eligible.Where(index => seats[index].TotalBet == highest).ToArray();
                }
                int best = eligible.Max(index => strengths[index].Strength);
                int[] winners = eligible.Where(index => strengths[index].Strength == best).ToArray();
                if (collectChips != null)
                    pots.Add((amount, winners));
                long share = amount / winners.Length;
                long remainder = amount % winners.Length;
                for (int index = 0; index < winners.Length; index++)
                {
                    long won = share + (index < remainder ? 1 : 0);
                    payouts[winners[index]] += won;
                    awards[winners[index]] += won;
                }
            }

            for (int index = 0; index < seats.Length; index++)
            {
                long net = payouts[index] - seats[index].TotalBet;
                long rake = chargeRake ? CalculateRake(net, BigBlindAmount) : 0;
                Rake += rake;
                payouts[index] -= rake;
                seats[index].Payout = payouts[index];
                seats[index].Award = awards[index];
                seats[index].Chips += payouts[index];
            }

            awardedPot = awards.Sum() - Rake;
            string winnersText = string.Join("、", seats.Where((seat, index) => awards[index] > 0).Select(seat => seat.Name));
            if (winnersText.Length == 0)
                winnersText = seats.First(seat => !seat.Folded).Name;

            ResultDetail = showdown
                ? (seats[0].Folded ? "你已弃牌" : "你的牌型：" + strengths[0].Name) + " · 底池归 " + winnersText
                : "其余玩家弃牌 · 底池归 " + winnersText;
            if (Rake > 0)
                ResultDetail += $" · 抽水 {Rake * WagerLimits.ChipSize:N0} QM";
            Result = new RoundResult(GameKind.Holdem,
                (seats[0].TotalBet - returnedToPlayer) * (decimal)WagerLimits.ChipSize,
                (payouts[0] - seats[0].TotalBet) * (decimal)WagerLimits.ChipSize);
        }

        internal static long CalculateRake(long netChips, int bigBlind) =>
            Math.Min(Math.Max(0, netChips) * 3 / 100, 2L * bigBlind);

        internal static StudHand BestHand(IReadOnlyList<Card> hole, IReadOnlyList<Card> community) =>
            BestHand(hole, community, Span<int>.Empty);

        // Indices 0–1 refer to the hole cards; indices 2–6 refer to the board.
        internal static StudHand BestHand(IReadOnlyList<Card> hole, IReadOnlyList<Card> community, Span<int> indices)
        {
            Span<Card> cards = stackalloc Card[7];
            cards[0] = hole[0];
            cards[1] = hole[1];
            for (int index = 0; index < community.Count; index++)
                cards[index + 2] = community[index];
            cards = cards.Slice(0, 2 + community.Count);
            StudHand best = default;
            for (int a = 0; a < cards.Length - 4; a++)
            for (int b = a + 1; b < cards.Length - 3; b++)
            for (int c = b + 1; c < cards.Length - 2; c++)
            for (int d = c + 1; d < cards.Length - 1; d++)
            for (int e = d + 1; e < cards.Length; e++)
            {
                StudHand hand = StudHand.Evaluate(cards[a], cards[b], cards[c], cards[d], cards[e], breakTiesBySuit: false);
                if (hand.Strength > best.Strength)
                {
                    best = hand;
                    if (!indices.IsEmpty)
                    {
                        indices[0] = a;
                        indices[1] = b;
                        indices[2] = c;
                        indices[3] = d;
                        indices[4] = e;
                    }
                }
            }
            return best;
        }
    }
}
