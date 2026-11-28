using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Casino
{
    internal sealed class BetOdds
    {
        private readonly (decimal Net, double Chance)[] outcomes;
        internal double Expected { get; }
        internal double Win { get; }

        internal BetOdds(IEnumerable<(decimal Net, double Chance)> distribution)
        {
            outcomes = distribution.GroupBy(outcome => outcome.Net)
                .Select(group => (group.Key, group.Sum(outcome => outcome.Chance)))
                .Where(outcome => outcome.Item2 > 0).OrderByDescending(outcome => outcome.Key).ToArray();
            Expected = outcomes.Sum(outcome => (double)outcome.Net * outcome.Chance);
            Win = outcomes.Where(outcome => outcome.Net > 0).Sum(outcome => outcome.Chance);
        }

        internal static BetOdds WinPushLose(double win, double push, decimal payout) =>
            new BetOdds(new[] { (payout, win), (0m, push), (-1m, Math.Max(0, 1 - win - push)) });

        internal string Describe() => string.Join(" / ", outcomes.Select(outcome =>
            $"{(outcome.Net == 0 ? "退注" : outcome.Net.ToString("+0.####;-0.####", CultureInfo.InvariantCulture) + " 倍")} {Percent(outcome.Chance)}"));

        internal static string Percent(double value) => value.ToString("0.00##%", CultureInfo.InvariantCulture);
        internal static string SignedRate(double value) => value.ToString("+0.00%;-0.00%;0.00%", CultureInfo.InvariantCulture);
    }

    internal static class TableOdds
    {
        private static readonly IReadOnlyDictionary<TableBet<SicBoBet>, BetOdds> SicBo =
            CasinoRules.SicBoOptions.ToDictionary(bet => bet, ForSicBo);
        private static readonly IReadOnlyDictionary<TableBet<RouletteBet>, BetOdds> Roulette =
            CasinoRules.RouletteOptions.ToDictionary(bet => bet, bet => BetOdds.WinPushLose(bet.Numbers.Count / 37.0, 0, bet.NetOdds));
        private static readonly double WarTie = 23.0 / 311;

        internal static BetOdds SicBoBetOdds(TableBet<SicBoBet> bet) => SicBo[bet];
        internal static BetOdds RouletteBetOdds(TableBet<RouletteBet> bet) => Roulette[bet];
        internal static double WarFirstTie => WarTie;

        internal static CardAdvice Compare(IEnumerable<(string Key, string Label, BetOdds Odds)> options, string selected)
        {
            var ordered = options.OrderByDescending(option => option.Odds.Expected).ToArray();
            double expected = ordered[0].Odds.Expected;
            var leaders = ordered.Where(option => Math.Abs(option.Odds.Expected - expected) < 1e-10).ToArray();
            var best = leaders.FirstOrDefault(option => option.Key == selected);
            if (best.Odds == null)
                best = leaders[0];
            string advice = leaders.Length == 1 ? "出注时优先：" + best.Label : $"有 {leaders.Length} 项并列最高，包含{best.Label}";
            string note = $"每下注 1 QM 币，期望净盈亏 {BetOdds.SignedRate(expected)}。";
            if (expected < 0)
                note += "按期望净收益比较，跳过本局为 0。";
            return new CardAdvice(best.Key, advice, note);
        }

        private static BetOdds ForSicBo(TableBet<SicBoBet> bet)
        {
            var dice = new int[3];
            var results = new List<(decimal, double)>();
            for (int a = 1; a <= 6; a++)
            for (int b = 1; b <= 6; b++)
            for (int c = 1; c <= 6; c++)
            {
                dice[0] = a;
                dice[1] = b;
                dice[2] = c;
                int multiplier = SicBoRound.WinningMultiplier(bet, dice, a + b + c, a == b && b == c);
                results.Add((multiplier == 0 ? -1m : multiplier, 1.0 / 216));
            }
            return new BetOdds(results);
        }

        private static int Ways(int total) => 6 - Math.Abs(total - 7);

        internal static BetOdds CrapsPoint(int point, bool dontPass, decimal payout, decimal loss = -1m)
        {
            double win = (dontPass ? 6 : Ways(point)) / (double)(Ways(point) + 6);
            return new BetOdds(new[] { (payout, win), (loss, 1 - win) });
        }

        internal static BetOdds ForCraps(TableOption bet)
        {
            if (bet.Id == "Pass" || bet.Id == "DontPass")
            {
                bool dontPass = bet.Id == "DontPass";
                double win = (dontPass ? 3 : 8) / 36.0;
                for (int point = 4; point <= 10; point++)
                    if (point != 7)
                        win += Ways(point) / 36.0 * CrapsPoint(point, dontPass, 1m).Win;
                return BetOdds.WinPushLose(win, dontPass ? 1.0 / 36 : 0, 1);
            }
            if (bet.Id.StartsWith("Hard", StringComparison.Ordinal))
            {
                int target = int.Parse(bet.Id.Substring(4), CultureInfo.InvariantCulture);
                return BetOdds.WinPushLose(1.0 / (Ways(target) + 6), 0, CrapsRound.HardPayout(target));
            }
            if (bet.Id.StartsWith("Place", StringComparison.Ordinal))
            {
                int target = int.Parse(bet.Id.Substring(5), CultureInfo.InvariantCulture);
                return new BetOdds(Enumerable.Range(2, 11).Select(total => (CrapsRound.PlaceProfit(target, total), Ways(total) / 36.0)));
            }
            return new BetOdds(Enumerable.Range(2, 11).Select(total => (CrapsRound.SingleRollProfit(bet.Id, total), Ways(total) / 36.0)));
        }

        internal static BetOdds ForFanTan(TableOption bet) => new BetOdds(
            Enumerable.Range(1, 4).Select(remainder => (FanTanRound.UnitProfit(bet, remainder), 0.25)));

        internal static BetOdds WarChallenge(int matchedRank)
        {
            double tie = (double)CasinoWarRound.ChallengeTie(matchedRank);
            return new BetOdds(new[] { (2m, tie), (1m, (1 - tie) / 2), (-2m, (1 - tie) / 2) });
        }

        internal static BetOdds WarBet(string key)
        {
            if (key == "Tie")
                return BetOdds.WinPushLose(WarTie, 0, 10);
            double rematchTie = (double)CasinoWarRound.ChallengeTie(1);
            double direct = (1 - WarTie) / 2;
            double rematchDifferent = (1 - rematchTie) / 2 * WarTie;
            return new BetOdds(new[] { (1m, direct + rematchDifferent), (-1m, direct), (2m, rematchTie * WarTie), (-2m, rematchDifferent) });
        }

        internal static IReadOnlyDictionary<int, double> SlotPayouts()
        {
            var frequencies = new Dictionary<int, int>();
            for (int a = 0; a < SlotRound.StripLength(0); a++)
            for (int b = 0; b < SlotRound.StripLength(1); b++)
            for (int c = 0; c < SlotRound.StripLength(2); c++)
            {
                int payout = SlotRound.Payout(SlotRound.SymbolAt(0, a), SlotRound.SymbolAt(1, b), SlotRound.SymbolAt(2, c));
                frequencies.TryGetValue(payout, out int count);
                frequencies[payout] = count + 1;
            }
            int total = frequencies.Values.Sum();
            return frequencies.ToDictionary(item => item.Key, item => (double)item.Value / total);
        }
    }
}
