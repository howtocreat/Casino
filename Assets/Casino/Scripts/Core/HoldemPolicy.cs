using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal readonly struct PokerStyle
    {
        private static readonly PokerStyle[] Styles =
        {
            new PokerStyle(0.24, 0.72, 0.42, 0.59),
            new PokerStyle(0.64, 0.28, 0.28, 0.53),
            new PokerStyle(0.44, 0.57, 0.78, 0.72),
            new PokerStyle(0.46, 0.45, 0.42, 0.46),
            new PokerStyle(0.72, 0.70, 0.59, 0.80),
            new PokerStyle(0.37, 0.37, 0.69, 0.38)
        };

        internal readonly double Loose;
        internal readonly double Aggression;
        internal readonly double Deception;
        internal readonly double Risk;

        private PokerStyle(double loose, double aggression, double deception, double risk)
        {
            Loose = loose;
            Aggression = aggression;
            Deception = deception;
            Risk = risk;
        }

        internal static PokerStyle For(int seed) => Styles[seed % Styles.Length];
    }

    internal struct PokerRead
    {
        private double observed;
        private double raises;
        private double pressure;
        private double folds;

        internal double Aggression => (raises + 1.5) / (observed + 5);
        internal double Pressure => (pressure + 0.7) / (raises + 2);
        internal double FoldRate => (folds + 1.5) / (observed + 5);

        internal void Observe(HoldemMove move)
        {
            const double keep = 0.96;
            bool raised = move.Action == HoldemAction.Raise;
            observed = observed * keep + 1;
            raises = raises * keep + (raised ? 1 : 0);
            folds = folds * keep + (move.Action == HoldemAction.Fold ? 1 : 0);
            pressure = pressure * keep + (raised ? Math.Min(2, move.Size) : 0);
        }
    }

    internal readonly struct PokerDecision
    {
        internal readonly HoldemAction Action;
        internal readonly long RaiseTo;

        internal PokerDecision(HoldemAction action, long raiseTo = 0)
        {
            Action = action;
            RaiseTo = raiseTo;
        }
    }

    internal static class HoldemPolicy
    {
        private static readonly Card[] FullDeck =
            (from Suit suit in Enum.GetValues(typeof(Suit))
             from rank in Enumerable.Range(1, 13)
             select new Card(rank, suit)).ToArray();

        internal static PokerDecision Decide(HoldemRound round, PokerStyle style, PokerRead read, int readSeat,
            Random random, int samples, bool allowRaise = true)
        {
            int turn = round.Turn;
            HoldemRound.Seat seat = round.Seats[turn];
            long due = round.ToCall;
            bool canRaise = allowRaise && round.CanRaise;
            if (due == 0 && !canRaise)
                return new PokerDecision(HoldemAction.Check);

            int live = round.Seats.Count(other => !other.Folded);
            long covered = round.Seats.Where((other, i) => i != turn && !other.Folded)
                .Max(other => other.Chips + other.TotalBet - seat.TotalBet);
            long effective = Math.Max(0, Math.Min(seat.Chips, covered));
            double position = Position(round);
            double equity = samples > 0 ? SampleEquity(round, random, samples) : ApproximateEquity(seat.Hole, round.Board, live);
            double pressure = Math.Max(0, read.Aggression - 0.27) * 0.32 + Math.Max(0, read.Pressure - 0.6) * 0.05;
            double foldRead = 0;
            for (int i = round.Moves.Count - 1; i >= 0; i--)
            {
                HoldemMove move = round.Moves[i];
                if (move.Seat != readSeat)
                    continue;
                // A timing tell is a minor adjustment, and only accompanies a public betting action.
                if (move.Street == round.Street && move.Action == HoldemAction.Raise && move.Seconds >= 0)
                    pressure += move.Seconds < 0.65 ? 0.022 : move.Seconds is >= 4 and <= 12 ? -0.012 : 0;
                if (move.Street == round.Street && move.Action == HoldemAction.Check)
                    foldRead = 0.035;
                break;
            }

            double adjustment = (position - 0.5) * 0.065 + (style.Loose - 0.5) * 0.14;
            double noise = (random.NextDouble() - 0.5) * (0.055 + style.Deception * 0.035);
            double target = equity + adjustment + noise;
            long contributed = seat.TotalBet + due;
            long eligiblePot = due + round.Seats.Sum(other => Math.Min(contributed, other.TotalBet));
            double price = due / (double)Math.Max(1, eligiblePot);
            double commitment = due / (double)Math.Max(1, effective);
            double callMargin = 0.035 + (round.Street == HoldemStreet.Preflop ? (1 - position) * 0.045 : 0) +
                commitment * (0.10 - style.Risk * 0.09) - Math.Min(0.095, pressure);
            double strong = live == 2 ? 0.60 : live == 3 ? 0.49 : 0.43;
            bool valuable = target > strong - (style.Aggression - 0.5) * 0.13;
            bool draw = round.Street is HoldemStreet.Flop or HoldemStreet.Turn && equity > 1.0 / live - 0.09;
            double bluffChance = (0.04 + style.Deception * 0.13 + foldRead + Math.Max(0, read.FoldRate - 0.3) * 0.15) *
                (0.58 + position * 0.80) / Math.Max(1, live - 1);
            bool bluff = !valuable && effective >= round.BigBlindAmount * 5 && commitment < 0.21 &&
                (draw || equity < 0.65 / live) && random.NextDouble() < bluffChance;
            bool raiseValue = valuable && target > price + 0.095 &&
                random.NextDouble() < 0.42 + style.Aggression * 0.52;
            if (canRaise && (raiseValue || bluff))
            {
                long match = seat.StreetBet + due;
                long maximum = Math.Min(round.MaximumRaiseTo, seat.StreetBet + effective);
                long minimum = round.MinimumRaiseTo;
                if (maximum >= minimum)
                {
                    double fraction = bluff ? 0.55 + style.Deception * 0.45 : 0.47 + style.Aggression * 0.44;
                    if (round.Street == HoldemStreet.Preflop && round.Pot < 6L * round.BigBlindAmount)
                        fraction = Math.Max(fraction, (2.35 + style.Aggression * 0.6) * round.BigBlindAmount /
                            Math.Max(1, (double)(round.Pot + due)));
                    long increment = (long)Math.Round((round.Pot + due) * fraction);
                    long size = Math.Clamp(match + increment, minimum, maximum);
                    if (raiseValue && target > strong + 0.14 && maximum - size < round.BigBlindAmount * 3)
                        size = maximum;
                    return new PokerDecision(HoldemAction.Raise, size);
                }
            }

            if (due == 0)
                return new PokerDecision(HoldemAction.Check);
            // Avoid blind defence with dominated hands when the whole stack is at risk.
            return new PokerDecision(target >= price + callMargin ? HoldemAction.Call : HoldemAction.Fold);
        }

        private static double Position(HoldemRound round)
        {
            int count = round.Seats.Count;
            int start = ((round.Street == HoldemStreet.Preflop ? round.BigBlindSeat : round.Button) + 1) % count;
            return ((round.Turn - start + count) % count) / (double)(count - 1);
        }

        private static double PreflopStrength(IReadOnlyList<Card> hole)
        {
            int first = StudHand.AceHigh(hole[0].Rank);
            int second = StudHand.AceHigh(hole[1].Rank);
            int high = Math.Max(first, second);
            int low = Math.Min(first, second);
            if (first == second)
                return 0.43 + 0.028 * high;
            return 0.23 + 0.018 * high + 0.011 * low + (hole[0].Suit == hole[1].Suit ? 0.047 : 0) +
                (high - low < 3 ? 0.039 : 0);
        }

        private static double ApproximateEquity(IReadOnlyList<Card> hole, IReadOnlyList<Card> board, int live)
        {
            double headsUp = PreflopStrength(hole);
            if (board.Count >= 3)
            {
                int strength = HoldemRound.BestHand(hole, board).Strength;
                int category = strength >> 24;
                int publicPairs = 0;
                int seen = 0;
                foreach (Card card in board)
                {
                    int bit = 1 << card.Rank;
                    if ((seen & bit) != 0)
                        publicPairs++;
                    seen |= bit;
                }
                headsUp = category switch
                {
                    0 => 0.27 + 0.18 * headsUp,
                    1 => (publicPairs > 0 ? 0.37 : 0.50) + 0.17 * headsUp,
                    2 => publicPairs > 1 ? 0.63 : 0.76,
                    3 => publicPairs > 0 ? 0.72 : 0.84,
                    _ => Math.Min(0.995, 0.79 + (category - 3) * 0.035)
                };
            }
            return Math.Pow(headsUp, Math.Pow(live - 1, 0.66));
        }

        internal static double SampleEquity(HoldemRound round, Random random, int samples)
        {
            int turn = round.Turn;
            Card[] hole = round.Seats[turn].Hole;
            var known = new HashSet<(int, Suit)>(hole.Concat(round.Board).Select(card => (card.Rank, card.Suit)));
            Card[] unseen = FullDeck.Where(card => !known.Contains((card.Rank, card.Suit))).ToArray();
            int[] opponents = Enumerable.Range(0, round.Seats.Count)
                .Where(index => index != turn && !round.Seats[index].Folded).ToArray();
            var weight = new double[opponents.Length];
            for (int i = 0; i < opponents.Length; i++)
            {
                foreach (HoldemMove move in round.Moves)
                    if (move.Seat == opponents[i] && move.Action == HoldemAction.Raise)
                        weight[i] = Math.Max(weight[i], Math.Min(0.65, move.Size * 0.22 + 0.2));
            }
            var future = new Card[5];
            for (int i = 0; i < round.Board.Count; i++)
                future[i] = round.Board[i];
            var hidden = new Card[2];
            int needed = 5 - round.Board.Count + opponents.Length * 2;
            double equity = 0;
            double total = 0;
            for (int sample = 0; sample < samples; sample++)
            {
                for (int index = 0; index < needed; index++)
                {
                    int other = random.Next(index, unseen.Length);
                    (unseen[index], unseen[other]) = (unseen[other], unseen[index]);
                }
                int cursor = 0;
                for (int index = round.Board.Count; index < future.Length; index++)
                    future[index] = unseen[cursor++];
                int own = HoldemRound.BestHand(hole, future).Strength;
                int ties = 1;
                double likelihood = 1;
                for (int index = 0; index < opponents.Length; index++)
                {
                    hidden[0] = unseen[cursor++];
                    hidden[1] = unseen[cursor++];
                    if (weight[index] > 0)
                    {
                        double plausible = round.Board.Count > 0
                            ? ApproximateEquity(hidden, round.Board, 2) : PreflopStrength(hidden);
                        likelihood *= 1 + weight[index] * (plausible - 0.5) * 2;
                    }
                    int other = HoldemRound.BestHand(hidden, future).Strength;
                    if (other > own)
                        ties = -1;
                    else if (other == own && ties > 0)
                        ties++;
                }
                if (ties > 0)
                    equity += likelihood / ties;
                total += likelihood;
            }
            // A small neutral prior smooths noisy short samples at multiway tables.
            return (equity + 2.0 / (opponents.Length + 1)) / (total + 2);
        }
    }
}
