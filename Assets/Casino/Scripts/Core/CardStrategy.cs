using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Casino
{
    public sealed class CardAdvice
    {
        public string Choice { get; }
        public string Summary { get; }
        public string Details { get; }

        internal CardAdvice(string choice, string summary, string details)
        {
            Choice = choice;
            Summary = summary;
            Details = details;
        }
    }

    public static class CardStrategy
    {
        public static CardAdvice Baccarat(CasinoRules rules) => TableOdds.Compare(
            BaccaratOdds(rules).Select(option => (option.Key.ToString(), BaccaratOptionLabel(option.Key), option.Value)), null);

        internal static IReadOnlyDictionary<BaccaratBet, BetOdds> BaccaratOdds(CasinoRules rules)
        {
            int[] ranks = rules.GetBaccaratUnseenRankCounts();
            var counts = new int[10];
            int total = 0;
            int sameRankPairs = 0;
            for (int i = 0; i < ranks.Length; i++)
            {
                counts[i < 9 ? i + 1 : 0] += ranks[i];
                total += ranks[i];
                sameRankPairs += ranks[i] * (ranks[i] - 1);
            }

            var outcomes = new double[3];
            for (int p1 = 0; p1 < 10; p1++)
            {
                double first = Take(counts, p1, total);
                for (int b1 = 0; b1 < 10; b1++)
                {
                    double second = first * Take(counts, b1, total - 1);
                    for (int p2 = 0; p2 < 10; p2++)
                    {
                        double third = second * Take(counts, p2, total - 2);
                        for (int b2 = 0; b2 < 10; b2++)
                        {
                            double weight = third * Take(counts, b2, total - 3);
                            if (weight > 0)
                                FinishBaccarat(counts, total - 4, (p1 + p2) % 10, (b1 + b2) % 10, weight, outcomes);
                            counts[b2]++;
                        }
                        counts[p2]++;
                    }
                    counts[b1]++;
                }
                counts[p1]++;
            }

            var pair = BetOdds.WinPushLose((double)sameRankPairs / (total * (total - 1)), 0, 11);
            return new Dictionary<BaccaratBet, BetOdds>
            {
                [BaccaratBet.Banker] = BetOdds.WinPushLose(outcomes[1], outcomes[2], 0.95m),
                [BaccaratBet.Player] = BetOdds.WinPushLose(outcomes[0], outcomes[2], 1),
                [BaccaratBet.Tie] = BetOdds.WinPushLose(outcomes[2], 0, 8),
                [BaccaratBet.PlayerPair] = pair,
                [BaccaratBet.BankerPair] = pair
            };
        }

        internal static string BaccaratOptionLabel(BaccaratBet bet) => bet switch
        {
            BaccaratBet.Player => "闲家", BaccaratBet.Banker => "庄家", BaccaratBet.Tie => "和局",
            BaccaratBet.PlayerPair => "闲对子", _ => "庄对子"
        };

        public static CardAdvice Blackjack(BlackjackRound round) => Blackjack(round, null);

        internal static CardAdvice Blackjack(BlackjackRound round, BlackjackOdds odds)
        {
            if (round == null || round.IsFinished)
                return new CardAdvice(null, "发牌后计算建议", "系统会根据玩家牌、庄家明牌和可用 QM 币比较本手的可选操作。");

            odds ??= new BlackjackOdds(round.DealerCards[0].Rank, round.CopyPublicRankCounts());
            BlackjackPoints points = round.CurrentHand.Points;
            const string assumption = "未见牌逐张扣减，期望净盈亏按原注计。";

            if (round.Hands.Count > 1)
                return new SplitEvaluation(round).Evaluate(assumption);

            var options = new List<(string, string, double)>
            {
                ("Stand", "停牌", odds.Stand(points).Net),
                ("Hit", "要牌", odds.Hit(points).Net)
            };
            if (round.CanDouble)
                options.Add(("Double", "加倍", 2 * odds.Double(points).Net));
            if (round.CanSplit)
                options.Add(("Split", "分牌（近似）", new SplitEvaluation(round).SplitValue()));
            if (round.CanSurrender)
                options.Add(("Surrender", "投降", -0.5));

            return Compare(options, assumption);
        }

        private static void FinishBaccarat(int[] counts, int available, int player, int banker, double weight, double[] outcomes)
        {
            if (player >= 8 || banker >= 8)
                AddOutcome(player, banker, weight, outcomes);
            else if (player >= 6)
                FinishBanker(counts, available, player, banker, null, weight, outcomes);
            else
            {
                for (int third = 0; third < counts.Length; third++)
                {
                    double drawWeight = weight * Take(counts, third, available);
                    if (drawWeight > 0)
                        FinishBanker(counts, available - 1, (player + third) % 10, banker, third, drawWeight, outcomes);
                    counts[third]++;
                }
            }
        }

        private static void FinishBanker(int[] counts, int available, int player, int banker, int? third, double weight, double[] outcomes)
        {
            if (!BaccaratRound.BankerDraws(banker, third))
            {
                AddOutcome(player, banker, weight, outcomes);
                return;
            }

            for (int draw = 0; draw < counts.Length; draw++)
                AddOutcome(player, (banker + draw) % 10, weight * counts[draw] / available, outcomes);
        }

        private static void AddOutcome(int player, int banker, double weight, double[] outcomes) =>
            outcomes[player > banker ? 0 : player < banker ? 1 : 2] += weight;

        private static double Take(int[] counts, int index, int available)
        {
            // Unreachable branches still restore their counters; zero or negative counts contribute zero weight.
            return Math.Max(counts[index]--, 0) / (double)available;
        }

        private static CardAdvice Compare(IReadOnlyList<(string Key, string Name, double Value)> options, string explanation)
        {
            var details = new List<string>(options.Count);
            var best = options[0];
            foreach (var option in options)
            {
                if (option.Value > best.Value + 1e-10)
                    best = option;
                details.Add(option.Name + " " + option.Value.ToString("+0.00%;-0.00%;0.00%", CultureInfo.InvariantCulture));
            }
            return new CardAdvice(best.Key, "期望值最高：" + best.Name, string.Join("  ·  ", details) + "\n" + explanation);
        }

        private sealed class SplitEvaluation
        {
            private readonly BlackjackRound round;
            private readonly double[] draws = new double[13];
            private readonly double[] dealer = new double[6]; // 17 through 21, then bust.
            private readonly double?[,] hit = new double?[32, 2];
            private readonly Dictionary<(int Hands, int Slots, int Budget), double> pending =
                new Dictionary<(int, int, int), double>();
            private readonly int splitRank;

            internal SplitEvaluation(BlackjackRound round)
            {
                this.round = round;
                splitRank = round.CurrentHand.Cards[0].Rank;
                int upcard = round.DealerCards[0].Rank;
                int excluded = upcard == 1 ? 10 : upcard >= 10 ? 1 : 0;
                int[] counts = round.CopyPublicRankCounts();
                int total = 0;
                int possibleHoles = 0;
                for (int i = 0; i < counts.Length; i++)
                {
                    total += counts[i];
                    if (Math.Min(i + 1, 10) != excluded)
                        possibleHoles += counts[i];
                }

                for (int i = 0; i < counts.Length; i++)
                {
                    double holeWeight = Math.Min(i + 1, 10) == excluded ? 0 : counts[i] / (double)possibleHoles;
                    draws[i] = Math.Max(0, counts[i] - holeWeight) / (total - 1.0);
                }
                var dealerStates = new double[32, 2];
                for (int i = 0; i < counts.Length; i++)
                {
                    if (counts[i] > 0 && Math.Min(i + 1, 10) != excluded)
                    {
                        BlackjackPoints points = new BlackjackPoints().Add(upcard).Add(i + 1);
                        dealerStates[points.Hard, points.HasAce ? 1 : 0] += counts[i] / (double)possibleHoles;
                    }
                }
                ResolveDealerStates(dealerStates);
            }

            internal double SplitValue() => Following(
                round.Hands.Count - round.ActiveHandIndex + 1,
                BlackjackRound.MaxHands - round.Hands.Count - 1,
                round.ExtraStakeUnits - 1);

            internal CardAdvice Evaluate(string probabilities)
            {
                int hands = round.Hands.Count - round.ActiveHandIndex - 1;
                int slots = BlackjackRound.MaxHands - round.Hands.Count;
                int budget = round.ExtraStakeUnits;
                BlackjackPoints points = round.CurrentHand.Points;
                double following = Following(hands, slots, budget);
                var options = new List<(string, string, double)>
                {
                    ("Stand", "停牌", Stand(points) + following),
                    ("Hit", "要牌", Hit(points) + following)
                };
                if (round.CanDouble)
                    options.Add(("Double", "加倍", Double(points) + Following(hands, slots, budget - 1)));
                if (round.CanSplit)
                    options.Add(("Split", "分牌", SplitValue()));

                return Compare(options, probabilities + "\n分牌后的操作期望值按当前牌张比例近似，涵盖当前及待打手牌，按原注计。");
            }

            private void ResolveDealerStates(double[,] states)
            {
                double tens = draws[9] + draws[10] + draws[11] + draws[12];
                for (int hard = 2; hard < states.GetLength(0); hard++)
                {
                    for (int ace = 0; ace < 2; ace++)
                    {
                        double weight = states[hard, ace];
                        if (weight == 0)
                            continue;

                        var points = new BlackjackPoints(hard, ace == 1);
                        if (points.DealerHits)
                        {
                            states[hard + 1, 1] += weight * draws[0];
                            for (int value = 2; value <= 9; value++)
                                states[hard + value, ace] += weight * draws[value - 1];
                            states[hard + 10, ace] += weight * tens;
                        }
                        else
                        {
                            dealer[points.Total > 21 ? 5 : points.Total - 17] += weight;
                        }
                    }
                }
            }

            private double Stand(BlackjackPoints points)
            {
                int total = points.Total;
                if (total > 21)
                    return -1;
                double value = dealer[5];
                for (int i = 0; i < 5; i++)
                    value += Math.Sign(total - (17 + i)) * dealer[i];
                return value;
            }

            private double Hit(BlackjackPoints points)
            {
                int index = points.HasAce ? 1 : 0;
                if (hit[points.Hard, index].HasValue)
                    return hit[points.Hard, index].Value;

                double value = 0;
                for (int i = 0; i < draws.Length; i++)
                {
                    if (draws[i] > 0)
                        value += draws[i] * BestPlay(points.Add(i + 1));
                }
                hit[points.Hard, index] = value;
                return value;
            }

            private double BestPlay(BlackjackPoints points) => points.Total >= 21
                ? Stand(points)
                : Math.Max(Stand(points), Hit(points));

            private double Double(BlackjackPoints points)
            {
                double value = 0;
                for (int i = 0; i < draws.Length; i++)
                    value += draws[i] * Stand(points.Add(i + 1));
                return value * 2;
            }

            private double Following(int hands, int slots, int budget)
            {
                if (hands == 0)
                    return 0;
                var key = (hands, slots, budget);
                if (pending.TryGetValue(key, out double cached))
                    return cached;

                double baseFollowing = Following(hands - 1, slots, budget);
                double value = 0;
                for (int i = 0; i < draws.Length; i++)
                {
                    if (draws[i] == 0)
                        continue;
                    int rank = i + 1;
                    BlackjackPoints points = new BlackjackPoints().Add(splitRank).Add(rank);
                    double best = splitRank == 1 ? Stand(points) : BestPlay(points);
                    best += baseFollowing;
                    if (splitRank != 1 && budget > 0 && points.Total < 21)
                    {
                        best = Math.Max(best, Double(points) + Following(hands - 1, slots, budget - 1));
                        if (slots > 0 && rank == splitRank)
                            best = Math.Max(best, Following(hands + 1, slots - 1, budget - 1));
                    }
                    value += draws[i] * best;
                }
                pending.Add(key, value);
                return value;
            }
        }
    }
}
