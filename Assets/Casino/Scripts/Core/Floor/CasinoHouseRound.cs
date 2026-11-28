using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal sealed class HouseBet
    {
        private static readonly TableBet<SicBoBet>[] ConservativeDice =
            Best(CasinoRules.SicBoOptions, TableOdds.SicBoBetOdds);
        private static readonly TableOption[] ConservativeCraps =
            Best(AdditionalCasinoRules.Options(GameKind.Craps), TableOdds.ForCraps);
        private static readonly TableOption[] ConservativeFanTan =
            Best(AdditionalCasinoRules.Options(GameKind.FanTan), TableOdds.ForFanTan);
        internal readonly CasinoPatron Patron;
        internal readonly int Amount;
        internal readonly string Choice;
        internal readonly BaccaratBet Baccarat;
        internal readonly TableBet<SicBoBet> SicBo;
        internal readonly TableBet<RouletteBet> Roulette;
        internal readonly TableOption Extra;
        internal double PlacedAt { get; set; }

        internal string Key => SicBo != null ? SicBo.Kind + "-" + SicBo.Label :
            Roulette != null ? Roulette.Kind + "-" + Roulette.Label :
            Extra != null ? Extra.Id : Baccarat.ToString();

        internal HouseBet(int amount, string choice, BaccaratBet baccarat, TableBet<SicBoBet> sicBo,
            TableBet<RouletteBet> roulette, TableOption extra, CasinoPatron patron = null)
        {
            Patron = patron;
            Amount = amount;
            Choice = choice;
            Baccarat = baccarat;
            SicBo = sicBo;
            Roulette = roulette;
            Extra = extra;
        }

        internal HouseBet WithAmount(int newAmount) =>
            new HouseBet(newAmount, Choice, Baccarat, SicBo, Roulette, Extra, Patron) { PlacedAt = PlacedAt };

        internal HouseBet(CasinoPatron patron, GameKind game, int minimum, Random random)
        {
            Patron = patron;
            double explore = patron.Thrill * 0.65;
            int steps = 1 + (int)(random.NextDouble() * (game == patron.Favorite ? 6 : 4) * (0.7 + patron.Thrill));
            int available = WagerLimits.AvailableChips(patron.Wallet);
            // A bust unlocks a fresh allowance. Short stacks risk more of what's left.
            int target = patron.LowOnFunds
                ? (random.NextDouble() < 0.76 + patron.Thrill * 0.18 ? available :
                    (int)WagerLimits.NearestChip(available * 0.7m))
                : minimum * steps;
            Amount = Math.Min(available, Math.Max(minimum, target));
            switch (game)
            {
                case GameKind.Baccarat:
                    Baccarat = random.NextDouble() < explore * 0.30 ? (BaccaratBet)random.Next(2, 5) :
                        random.NextDouble() < 0.61 ? BaccaratBet.Banker : BaccaratBet.Player;
                    Choice = CardStrategy.BaccaratOptionLabel(Baccarat);
                    break;
                case GameKind.SicBo:
                    SicBo = Choose(CasinoRules.SicBoOptions, ConservativeDice, random, explore);
                    Choice = SicBo.Label;
                    break;
                case GameKind.Roulette:
                    var bets = CasinoRules.RouletteOptions;
                    Roulette = random.NextDouble() < explore ? bets[random.Next(bets.Count)] :
                        bets.First(bet => bet.Kind == (patron.Number % 2 == 0 ? RouletteBet.Red : RouletteBet.Black));
                    Choice = Roulette.Label;
                    break;
                case GameKind.Craps:
                    Extra = Choose(AdditionalCasinoRules.Options(game), ConservativeCraps, random, explore);
                    Choice = Extra.Label;
                    break;
                case GameKind.FanTan:
                    Extra = Choose(AdditionalCasinoRules.Options(game), ConservativeFanTan, random, explore);
                    Choice = Extra.Label;
                    break;
                case GameKind.StudPoker:
                case GameKind.CasinoWar:
                    var options = AdditionalCasinoRules.Options(game);
                    Extra = options[game == GameKind.CasinoWar && random.NextDouble() < explore * 0.40 ? 1 : 0];
                    Choice = Extra.Label;
                    break;
                default:
                    Choice = game == GameKind.Slots ? "中央线" : "主注";
                    break;
            }
        }

        private static T Choose<T>(IReadOnlyList<T> options, IReadOnlyList<T> safer, Random random, double explore)
        {
            IReadOnlyList<T> pool = random.NextDouble() < explore ? options : safer;
            return pool[random.Next(pool.Count)];
        }

        private static T[] Best<T>(IReadOnlyList<T> options, Func<T, BetOdds> odds)
        {
            var ranked = options.Select(option => (Option: option, Net: odds(option).Expected)).ToArray();
            double best = ranked.Max(option => option.Net);
            return ranked.Where(option => option.Net >= best - 0.015).Select(option => option.Option).ToArray();
        }
    }

    internal sealed class CasinoHouseRound
    {
        private BlackjackRound blackjack;
        private AdditionalRound extra;
        private readonly CasinoTable table;
        internal IReadOnlyList<HouseBet> Bets { get; }

        internal CasinoHouseRound(CasinoTable table, IReadOnlyList<HouseBet> bets)
        {
            this.table = table;
            Bets = bets;
        }

        internal bool Step(Random random, Action<HouseBet, decimal> settle)
        {
            HouseBet first = Bets[0];
            switch (table.Game)
            {
                case GameKind.Baccarat:
                    var baccarat = table.Rules.Baccarat(first.Amount, first.Baccarat);
                    table.PublicRound = baccarat;
                    table.Roadmap.RecordBaccarat(baccarat);
                    table.AddLine($"闲 {Cards(baccarat.PlayerCards)} ／ 庄 {Cards(baccarat.BankerCards)} · {baccarat.PlayerScore}:{baccarat.BankerScore}");
                    Share(bet => baccarat.Profit(bet.Baccarat, bet.Amount), settle);
                    return true;
                case GameKind.SicBo:
                    var sicbo = table.Rules.SicBo(first.Amount, first.SicBo);
                    table.PublicRound = sicbo;
                    table.Roadmap.RecordSicBo(sicbo.Dice);
                    table.AddLine($"骰子 {string.Join(" · ", sicbo.Dice)} · {sicbo.Total} 点");
                    Share(bet => sicbo.Profit(bet.SicBo, bet.Amount), settle);
                    return true;
                case GameKind.Roulette:
                    var roulette = table.Rules.Roulette(first.Amount, first.Roulette);
                    table.PublicRound = roulette;
                    table.Roadmap.RecordRoulette(roulette.Number);
                    table.AddLine($"落点 {roulette.Number} · {(roulette.Number == 0 ? "绿" : roulette.IsRed ? "红" : "黑")}");
                    Share(bet => roulette.Profit(bet.Roulette, bet.Amount), settle);
                    return true;
                case GameKind.Slots:
                    var slot = table.Rules.SpinSlots(first.Amount);
                    table.PublicRound = slot;
                    table.AddLine(slot.Line);
                    settle(first, slot.Result.Profit);
                    return true;
                case GameKind.Blackjack:
                    return StepBlackjack(first, settle);
                default:
                    return StepAdditional(first, random, settle);
            }
        }

        private bool StepBlackjack(HouseBet bet, Action<HouseBet, decimal> settle)
        {
            if (blackjack == null)
            {
                blackjack = table.Rules.StartBlackjack(bet.Amount, bet.Patron.Wallet);
                table.PublicRound = blackjack;
                table.AddLine($"手牌 {Cards(blackjack.Hands[0].Cards)} · 庄家明牌 {Cards(blackjack.DealerCards.Take(1))}");
            }
            else
            {
                var hand = blackjack.CurrentHand;
                int up = blackjack.DealerCards[0].Rank;
                string action;
                if (blackjack.CanSplit && hand.Cards[0].Rank is 1 or 8)
                {
                    blackjack.Split();
                    action = "分牌";
                }
                else if (blackjack.CanDouble && !hand.IsSoft && hand.Score is 10 or 11 && up >= 2 && up < 10)
                {
                    blackjack.Double();
                    action = "加倍";
                }
                else if (hand.Score < (hand.IsSoft ? 18 : up is >= 2 and <= 6 ? 12 : 17))
                {
                    blackjack.Hit();
                    action = "要牌";
                }
                else
                {
                    blackjack.Stand();
                    action = "停牌";
                }
                table.AddLine($"{bet.Patron.Name} {action} · {Cards(hand.Cards)}");
            }
            if (!blackjack.IsFinished)
                return false;
            table.AddLine($"庄家 {Cards(blackjack.DealerCards)} · {blackjack.DealerScore} 点");
            settle(bet, blackjack.Result.Profit);
            return true;
        }

        private bool StepAdditional(HouseBet bet, Random random, Action<HouseBet, decimal> settle)
        {
            if (extra == null)
            {
                extra = table.ExtraRules.Start(table.Game, bet.Amount, bet.Extra.Id);
                table.PublicRound = extra;
                if (extra.PlayerCards.Count > 0)
                    table.AddLine($"手牌 {Cards(extra.PlayerCards)} · 庄家 {Cards(extra.DealerCards)}");
            }
            else
            {
                TableOption action;
                if (extra is StudPokerRound stud)
                    action = stud.BotRaises(random, bet.Patron.Thrill) &&
                        extra.ReservedWager + extra.Actions[0].AdditionalWager <= bet.Patron.Wallet
                        ? extra.Actions[0] : extra.Actions[1];
                else if (table.Game == GameKind.CasinoWar)
                    action = extra.Actions.FirstOrDefault(option => option.Id == extra.RecommendedAction &&
                        extra.ReservedWager + option.AdditionalWager <= bet.Patron.Wallet) ?? extra.Actions.Last();
                else
                    action = extra.Actions.FirstOrDefault(option => option.Id == "Odds" && random.NextDouble() < bet.Patron.Thrill * 0.65 &&
                        extra.ReservedWager + option.AdditionalWager <= bet.Patron.Wallet) ?? extra.Actions[0];
                extra.Act(action.Id);
                table.AddLine($"{bet.Patron.Name} {action.Label}");
            }
            table.AddLine(extra.Heading + " · " + extra.Description);
            if (extra.Result == null)
                return false;
            if (table.Game == GameKind.FanTan)
            {
                table.Roadmap.RecordFanTan(extra.FanTanRemainder);
                Share(other => FanTanProfit(other, extra.FanTanRemainder), settle);
            }
            else
                settle(bet, extra.Result.Profit);
            return true;
        }

        internal static decimal FanTanProfit(HouseBet bet, int remainder) =>
            decimal.Round(bet.Amount * FanTanRound.UnitProfit(bet.Extra, remainder), 2, MidpointRounding.AwayFromZero);

        private void Share(Func<HouseBet, decimal> profit, Action<HouseBet, decimal> settle)
        {
            foreach (HouseBet bet in Bets)
                settle(bet, profit(bet));
        }

        internal static string Cards(IEnumerable<Card> cards) =>
            string.Join(" ", cards.Select(card => card.RankText + card.SuitSymbol));
    }
}
