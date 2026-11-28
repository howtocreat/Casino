using System;
using System.Collections.Generic;

namespace Casino
{
    // Each state contains the unseen cards, including the unknown dealer hole card until showdown.
    internal sealed class BlackjackOdds
    {
        private const int ValueCount = 10;
        private const int BitsPerValue = 5;
        private const int HardShift = ValueCount * BitsPerValue;
        private const int AceShift = HardShift + 5;

        private readonly int upcard;
        private readonly int excludedHole;
        private readonly int[] counts = new int[ValueCount];
        private readonly Dictionary<ulong, DealerOutcomes> dealerMemo = new Dictionary<ulong, DealerOutcomes>();
        private readonly Dictionary<ulong, HandOdds> playerMemo = new Dictionary<ulong, HandOdds>();

        internal int UnseenCount { get; }

        internal BlackjackOdds(int dealerRank, IReadOnlyList<int> publicRankCounts)
        {
            upcard = Math.Min(dealerRank, 10);
            excludedHole = upcard == 1 ? 9 : upcard == 10 ? 0 : -1;
            for (int rank = 0; rank < publicRankCounts.Count; rank++)
            {
                counts[Math.Min(rank, 9)] += publicRankCounts[rank];
                UnseenCount += publicRankCounts[rank];
            }
        }

        internal double DealerBust() => DealerShowdown(UnseenCount, 0).Bust;
        internal HandOdds Stand(BlackjackPoints points) => DealerShowdown(UnseenCount, 0).Versus(points.Total);
        internal HandOdds Hit(BlackjackPoints points) => DrawPlayer(points, UnseenCount, 0, stopAfterDraw: false);
        internal HandOdds Double(BlackjackPoints points) => DrawPlayer(points, UnseenCount, 0, stopAfterDraw: true);

        internal double NextCardBust(BlackjackPoints points)
        {
            int eligible = EligibleHoles(UnseenCount);
            double probability = 0;
            for (int value = 0; value < ValueCount; value++)
            {
                if (points.Add(value + 1).Total > 21)
                    probability += PlayerDrawWeight(value, UnseenCount, eligible);
            }
            return probability;
        }

        private HandOdds BestPlayer(BlackjackPoints points, int unseen, ulong removed)
        {
            int score = points.Total;
            if (score > 21)
                return new HandOdds(0, 0, 1);

            ulong key = StateKey(points, removed);
            if (playerMemo.TryGetValue(key, out HandOdds value))
                return value;

            value = DealerShowdown(unseen, removed).Versus(score);
            if (score < 21)
            {
                HandOdds hit = DrawPlayer(points, unseen, removed, stopAfterDraw: false);
                if (hit.Net > value.Net)
                    value = hit;
            }
            playerMemo.Add(key, value);
            return value;
        }

        private HandOdds DrawPlayer(BlackjackPoints points, int unseen, ulong removed, bool stopAfterDraw)
        {
            var value = new HandOdds();
            int eligible = EligibleHoles(unseen);
            for (int rank = 0; rank < ValueCount; rank++)
            {
                double probability = PlayerDrawWeight(rank, unseen, eligible);
                if (probability <= 0)
                    continue;

                BlackjackPoints next = points.Add(rank + 1);
                if (next.Total > 21)
                {
                    value.Add(new HandOdds(0, 0, 1), probability);
                    continue;
                }

                counts[rank]--;
                ulong deck = removed + RemovedCard(rank);
                HandOdds continuation = stopAfterDraw
                    ? DealerShowdown(unseen - 1, deck).Versus(next.Total)
                    : BestPlayer(next, unseen - 1, deck);
                counts[rank]++;
                value.Add(continuation, probability);
            }
            return value;
        }

        private DealerOutcomes DealerShowdown(int unseen, ulong removed)
        {
            int eligible = EligibleHoles(unseen);
            var up = new BlackjackPoints().Add(upcard);
            var results = new DealerOutcomes();
            for (int rank = 0; rank < ValueCount; rank++)
            {
                int count = counts[rank];
                if (rank == excludedHole || count == 0)
                    continue;

                counts[rank]--;
                DealerOutcomes outcome = FollowDealer(up.Add(rank + 1), unseen - 1, removed + RemovedCard(rank));
                counts[rank]++;
                results.Add(outcome, count / (double)eligible);
            }
            return results;
        }

        private DealerOutcomes FollowDealer(BlackjackPoints points, int remaining, ulong removed)
        {
            if (!points.DealerHits)
                return DealerOutcomes.ForTotal(points.Total);

            // In a single hand, no branch removes 32 cards of any one value. A–9 are capped
            // at 24 copies in this shoe. Ten-valued draws are bounded by player/dealer totals.
            ulong key = StateKey(points, removed);
            if (dealerMemo.TryGetValue(key, out DealerOutcomes results))
                return results;

            for (int rank = 0; rank < ValueCount; rank++)
            {
                int count = counts[rank];
                if (count == 0)
                    continue;

                counts[rank]--;
                DealerOutcomes outcome = FollowDealer(points.Add(rank + 1), remaining - 1, removed + RemovedCard(rank));
                counts[rank]++;
                results.Add(outcome, count / (double)remaining);
            }
            dealerMemo.Add(key, results);
            return results;
        }

        private int EligibleHoles(int unseen) => excludedHole == -1 ? unseen : unseen - counts[excludedHole];

        private double PlayerDrawWeight(int rank, int unseen, int eligible)
        {
            if (excludedHole == -1)
                return counts[rank] / (double)unseen;

            double holeWeight = rank == excludedHole ? 0 : counts[rank] / (double)eligible;
            return (counts[rank] - holeWeight) / (unseen - 1);
        }

        private static ulong RemovedCard(int value) => 1UL << (value * BitsPerValue);

        private static ulong StateKey(BlackjackPoints points, ulong removed) =>
            removed | ((ulong)points.Hard << HardShift) | (points.IsSoft ? 1UL << AceShift : 0);

        private struct DealerOutcomes
        {
            private double seventeen;
            private double eighteen;
            private double nineteen;
            private double twenty;
            private double twentyOne;
            internal double Bust { get; private set; }

            internal static DealerOutcomes ForTotal(int total) => total switch
            {
                17 => new DealerOutcomes { seventeen = 1 },
                18 => new DealerOutcomes { eighteen = 1 },
                19 => new DealerOutcomes { nineteen = 1 },
                20 => new DealerOutcomes { twenty = 1 },
                21 => new DealerOutcomes { twentyOne = 1 },
                _ => new DealerOutcomes { Bust = 1 }
            };

            internal void Add(DealerOutcomes other, double weight)
            {
                seventeen += other.seventeen * weight;
                eighteen += other.eighteen * weight;
                nineteen += other.nineteen * weight;
                twenty += other.twenty * weight;
                twentyOne += other.twentyOne * weight;
                Bust += other.Bust * weight;
            }

            internal HandOdds Versus(int player)
            {
                double win = Bust;
                double push = 0;
                double loss = 0;
                AddScore(17, seventeen, player, ref win, ref push, ref loss);
                AddScore(18, eighteen, player, ref win, ref push, ref loss);
                AddScore(19, nineteen, player, ref win, ref push, ref loss);
                AddScore(20, twenty, player, ref win, ref push, ref loss);
                AddScore(21, twentyOne, player, ref win, ref push, ref loss);
                return new HandOdds(win, push, loss);
            }

            private static void AddScore(int dealer, double chance, int player, ref double win, ref double push, ref double loss)
            {
                if (player > dealer) win += chance;
                else if (player == dealer) push += chance;
                else loss += chance;
            }
        }

        internal struct HandOdds
        {
            private double win;
            private double push;
            private double loss;
            internal double Net => win - loss;

            internal HandOdds(double win, double push, double loss)
            {
                this.win = win;
                this.push = push;
                this.loss = loss;
            }

            internal void Add(HandOdds other, double weight)
            {
                win += other.win * weight;
                push += other.push * weight;
                loss += other.loss * weight;
            }

            internal string Describe(decimal multiple = 1) =>
                new BetOdds(new[] { (multiple, win), (0m, push), (-multiple, loss) }).Describe();
        }
    }
}
