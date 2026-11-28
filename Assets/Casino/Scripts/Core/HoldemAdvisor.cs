using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Casino
{
    internal sealed class HoldemHints
    {
        internal readonly CardAdvice Advice;
        internal readonly long SuggestedRaiseTo;
        internal readonly IReadOnlyList<string> Odds;

        internal HoldemHints(CardAdvice advice, long suggestedRaiseTo, IReadOnlyList<string> odds)
        {
            Advice = advice;
            SuggestedRaiseTo = suggestedRaiseTo;
            Odds = odds;
        }
    }

    internal static class HoldemAdvisor
    {
        private const int Samples = 384;

        private sealed class Candidate
        {
            internal readonly HoldemAction Action;
            internal readonly string Key;
            internal readonly string Label;
            internal readonly long RaiseTo;
            internal double Net;
            internal int Positive;
            internal int Flat;

            internal Candidate(HoldemAction action, string label, long raiseTo = 0, string key = null)
            {
                Action = action;
                Key = key ?? action.ToString();
                Label = label;
                RaiseTo = raiseTo;
            }
        }

        internal static HoldemHints Analyze(HoldemRound visible, CancellationToken cancellation, long customRaiseTo = 0)
        {
            if (visible.Turn != 0)
                throw new ArgumentException("The advisor needs the player to act.", nameof(visible));

            var candidates = new List<Candidate>();
            long toCall = visible.ToCall;
            candidates.Add(new Candidate(HoldemAction.Fold, "弃牌"));
            if (toCall == 0)
                candidates.Add(new Candidate(HoldemAction.Check, "过牌"));
            else
                candidates.Add(new Candidate(HoldemAction.Call, "跟注"));

            if (visible.CanRaise)
            {
                long minimum = visible.MinimumRaiseTo;
                long maximum = visible.MaximumRaiseTo;
                long halfPot = visible.Seats[0].StreetBet + toCall + (visible.Pot + toCall) / 2;
                long potSize = Math.Min(maximum, Math.Max(minimum, halfPot));
                foreach (long amount in new[] { minimum, potSize, maximum, customRaiseTo }.Distinct())
                {
                    if (amount < minimum || amount > maximum)
                        continue;
                    string label = (amount == maximum ? "全押" : "押至") + " " + Coins(amount) + " QM";
                    candidates.Add(new Candidate(HoldemAction.Raise, label, amount, amount == maximum ? "AllIn" : "Raise"));
                }
            }

            Card[] hero = visible.Seats[0].Hole;
            var known = new HashSet<(int, Suit)>(hero.Concat(visible.Board).Select(card => (card.Rank, card.Suit)));
            Card[] unseen = (from Suit suit in Enum.GetValues(typeof(Suit))
                             from rank in Enumerable.Range(1, 13)
                             where !known.Contains((rank, suit))
                             select new Card(rank, suit)).ToArray();
            int opponents = visible.Seats.Skip(1).Count(seat => !seat.Folded);
            // Folded unknown holes and unseen burns are integrated out when drawing from the public deck.
            int needed = 2 * opponents + 2 * (HoldemStreet.River - visible.Street) +
                (visible.Street == HoldemStreet.Preflop ? 2 : 0);
            var random = new Random(unchecked(20261124 + visible.Revision * 31 + hero[0].Rank * 17 + hero[1].Rank));
            for (int sample = 0; sample < Samples; sample++)
            {
                cancellation.ThrowIfCancellationRequested();
                for (int card = 0; card < needed; card++)
                {
                    int index = random.Next(card, unseen.Length);
                    (unseen[index], unseen[card]) = (unseen[card], unseen[index]);
                }
                int seed = random.Next();
                foreach (Candidate candidate in candidates)
                {
                    long net = Replay(visible, unseen, candidate, seed);
                    candidate.Net += net;
                    if (net > 0)
                        candidate.Positive++;
                    else if (net == 0)
                        candidate.Flat++;
                }
            }

            Candidate best = candidates.Where(candidate => toCall > 0 || candidate.Action != HoldemAction.Fold)
                .OrderByDescending(candidate => candidate.Net).First();
            string comparisons = string.Join("\n", candidates.Select(candidate =>
                $"{candidate.Label}  {FormatNet(candidate.Net)} QM 币"));
            var odds = new List<string>();
            if (toCall > 0)
            {
                long ownAfterCall = visible.Seats[0].TotalBet + toCall;
                long eligible = toCall + visible.Seats.Sum(seat => Math.Min(ownAfterCall, seat.TotalBet));
                odds.Add($"跟注 {Coins(toCall)} / 已投入可争底池 {Coins(eligible)} QM 币 · 静态门槛 {BetOdds.Percent((double)toCall / eligible)}。");
            }
            odds.Add("以下为模拟后，相对当前未押筹码的增、平、减概率。");
            odds.AddRange(candidates.Select(candidate =>
                $"{candidate.Label} · 增 {BetOdds.Percent((double)candidate.Positive / Samples)} / " +
                $"平 {BetOdds.Percent((double)candidate.Flat / Samples)} / 减 {BetOdds.Percent((double)(Samples - candidate.Positive - candidate.Flat) / Samples)}"));
            var advice = new CardAdvice(best.Key, "本模型建议：" + best.Label,
                comparisons + "\n仅用可见牌。按电脑现有打法模拟至结算，收益从当前筹码起算。");
            return new HoldemHints(advice, best.RaiseTo, odds);
        }

        private static long Replay(HoldemRound visible, Card[] unseen, Candidate candidate, int seed)
        {
            HoldemRound trial = visible.SimulateWith(unseen);
            var random = new Random(seed);
            trial.Act(0, candidate.Action, candidate.RaiseTo);
            while (trial.Turn >= 0)
            {
                int next = trial.Turn;
                PokerDecision decision = HoldemPolicy.Decide(trial, PokerStyle.For((seed & int.MaxValue) % 10000 + next),
                    default, 0, random, samples: 0, allowRaise: next != 0);
                trial.Act(next, decision.Action, decision.RaiseTo);
            }
            return trial.Seats[0].Chips - visible.Seats[0].Chips;
        }

        private static string Coins(long chips) => (chips * (decimal)WagerLimits.ChipSize).ToString("N0", CultureInfo.InvariantCulture);
        private static string FormatNet(double net) => (net * WagerLimits.ChipSize / Samples)
            .ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
    }
}
