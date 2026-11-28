using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Casino
{
    public sealed class TableOption
    {
        public string Id { get; }
        public string Label { get; }
        public string Detail { get; }
        public string Group { get; }
        public decimal AdditionalWager { get; }

        internal TableOption(string id, string label, string detail = "", string group = "", decimal additionalWager = 0m)
        {
            Id = id;
            Label = label;
            Detail = detail;
            Group = group;
            AdditionalWager = additionalWager;
        }
    }

    public abstract class AdditionalRound
    {
        public GameKind Game { get; }
        public decimal Wager { get; }
        public virtual decimal ReservedWager => Wager;
        public TableOption Choice { get; }
        public RoundResult Result { get; private set; }
        public IReadOnlyList<TableOption> Actions { get; protected set; } = Array.Empty<TableOption>();
        public virtual IReadOnlyList<Card> PlayerCards => Array.Empty<Card>();
        public virtual IReadOnlyList<Card> DealerCards => Array.Empty<Card>();
        public virtual int HiddenDealerCards => 0;
        public virtual IReadOnlyList<int> LastDice => Array.Empty<int>();
        public virtual int CrapsPoint => 0;
        public virtual decimal CrapsOddsWager => 0m;
        public virtual int FanTanRemainder => 0;
        public virtual int FanTanTotalBeads => 0;
        internal virtual int PlayerHandCategory => -1;
        public string Heading { get; protected set; } = "";
        public string Description { get; protected set; } = "";
        public virtual string Advice => "";
        public virtual string RecommendedAction => "";
        internal virtual string ActionOdds(string id) => null;

        protected AdditionalRound(GameKind game, decimal wager, TableOption choice)
        {
            Game = game;
            Wager = wager;
            Choice = choice;
        }

        public void Act(string id)
        {
            foreach (TableOption action in Actions)
            {
                if (action.Id == id)
                {
                    ApplyAction(id);
                    return;
                }
            }
            throw new ArgumentOutOfRangeException(nameof(id), "This action is unavailable.");
        }

        protected virtual void ApplyAction(string id) => throw new InvalidOperationException();

        protected void Settle(decimal totalWager, decimal profit)
        {
            decimal settled = decimal.Round(profit, 2, MidpointRounding.AwayFromZero);
            Result = new RoundResult(Game, totalWager, settled);
            Actions = Array.Empty<TableOption>();
        }

        protected static string FormatRate(decimal rate) =>
            (100m * rate).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "%";
    }

    public sealed class AdditionalCasinoRules
    {
        private readonly Random random;
        private readonly Shoe warShoe;
        private readonly Shoe studDeck;
        private AdditionalRound pending;

        public AdditionalCasinoRules(Random random = null)
        {
            this.random = random ?? new Random();
            warShoe = new Shoe(this.random, 6, 312);
            studDeck = new Shoe(this.random, 1, 52);
        }

        public static IReadOnlyList<TableOption> Options(GameKind game) => game switch
        {
            GameKind.Craps => CrapsRound.Bets,
            GameKind.StudPoker => StudPokerRound.Bets,
            GameKind.FanTan => FanTanRound.Bets,
            GameKind.CasinoWar => CasinoWarRound.Bets,
            _ => Array.Empty<TableOption>()
        };

        public AdditionalRound Start(GameKind game, decimal wager, string choiceId)
        {
            if (wager <= 0m)
                throw new ArgumentOutOfRangeException(nameof(wager), "The wager must be positive.");
            if (pending != null && pending.Result == null)
                throw new InvalidOperationException("Finish the current round before starting another one.");

            foreach (TableOption choice in Options(game))
            {
                if (choice.Id != choiceId)
                    continue;

                pending = game switch
                {
                    GameKind.Craps => new CrapsRound(random, wager, choice),
                    GameKind.StudPoker => new StudPokerRound(studDeck, wager, choice),
                    GameKind.FanTan => new FanTanRound(random, wager, choice),
                    GameKind.CasinoWar => new CasinoWarRound(warShoe, wager, choice),
                    _ => throw new ArgumentOutOfRangeException(nameof(game))
                };
                return pending;
            }
            throw new ArgumentOutOfRangeException(nameof(choiceId), "Unknown bet for this table.");
        }
    }

    internal sealed class CrapsRound : AdditionalRound
    {
        private const string Line = "开局线注";
        private const string Single = "单次掷骰";
        private const string Hard = "双骰";
        private const string AgainstSeven = "点数对 7";
        private const string RollAction = "Roll";
        private const string OddsAction = "Odds";

        internal static IReadOnlyList<TableOption> Bets { get; } = Array.AsReadOnly(new[]
        {
            new TableOption("Pass", "过线", "1:1", Line),
            new TableOption("DontPass", "不过线", "1:1 · 首掷 12 退注", Line),
            new TableOption("Field", "区域", "2 赔 2:1 · 12 赔 3:1", Single),
            new TableOption("AnyCraps", "任意险点", "2、3 或 12 · 7:1", Single),
            new TableOption("Seven", "7 点", "4:1", Single),
            new TableOption("Eleven", "11 点", "15:1", Single),
            new TableOption("Three", "3 点", "15:1", Single),
            new TableOption("Two", "2 点", "30:1", Single),
            new TableOption("Twelve", "12 点", "30:1", Single),
            new TableOption("Horn", "四门", "2、3、11 或 12", Single),
            new TableOption("Big", "大", "8–12 · 1:1", Single),
            new TableOption("Small", "小", "2–6 · 1:1", Single),
            new TableOption("Hard4", "双 2", "7:1", Hard),
            new TableOption("Hard6", "双 3", "9:1", Hard),
            new TableOption("Hard8", "双 4", "9:1", Hard),
            new TableOption("Hard10", "双 5", "7:1", Hard),
            new TableOption("Place4", "4 对 7", "9:5", AgainstSeven),
            new TableOption("Place5", "5 对 7", "7:5", AgainstSeven),
            new TableOption("Place6", "6 对 7", "7:6", AgainstSeven),
            new TableOption("Place8", "8 对 7", "7:6", AgainstSeven),
            new TableOption("Place9", "9 对 7", "7:5", AgainstSeven),
            new TableOption("Place10", "10 对 7", "9:5", AgainstSeven)
        });

        private readonly Random random;
        private IReadOnlyList<int> lastDice = Array.Empty<int>();
        private int point;
        private int rolls;
        private decimal oddsWager;

        public override IReadOnlyList<int> LastDice => lastDice;
        public override int CrapsPoint => point;
        public override decimal CrapsOddsWager => oddsWager;
        public override decimal ReservedWager => Wager + oddsWager;
        private bool IsDontPass => Choice.Id == "DontPass";

        internal CrapsRound(Random random, decimal wager, TableOption choice) : base(GameKind.Craps, wager, choice)
        {
            this.random = random;
            Roll();
        }

        protected override void ApplyAction(string id)
        {
            if (id == OddsAction)
            {
                oddsWager = OddsStake();
                Description += $" · 已加赔率注 {oddsWager:0.##}";
                SetRollActions();
                return;
            }
            Roll();
        }

        private void Roll()
        {
            int first = random.Next(1, 7);
            int second = random.Next(1, 7);
            int total = first + second;
            lastDice = Array.AsReadOnly(new[] { first, second });
            rolls++;
            Heading = $"掷出 {total} 点";
            Description = $"第 {rolls} 掷 · {first} + {second}";

            switch (Choice.Group)
            {
                case Line:
                    ResolveLine(total);
                    return;
                case Hard:
                    int target = int.Parse(Choice.Id.Substring(4), CultureInfo.InvariantCulture);
                    if (total != target && total != 7)
                    {
                        Description += " · 投注继续";
                        SetRollActions();
                        return;
                    }
                    Settle(Wager, total == target && first == second ? Wager * HardPayout(target) : -Wager);
                    return;
                case AgainstSeven:
                    target = int.Parse(Choice.Id.Substring(5), CultureInfo.InvariantCulture);
                    Settle(Wager, Wager * PlaceProfit(target, total));
                    return;
                default:
                    Settle(Wager, SingleRollProfit(Choice.Id, total) * Wager);
                    return;
            }
        }

        private void ResolveLine(int total)
        {
            if (point == 0)
            {
                if (total is 7 or 11)
                    Settle(Wager, IsDontPass ? -Wager : Wager);
                else if (total is 2 or 3 or 12)
                    Settle(Wager, IsDontPass ? (total == 12 ? 0m : Wager) : -Wager);
                else
                {
                    point = total;
                    ShowPoint();
                }
                return;
            }

            if (total != point && total != 7)
            {
                ShowPoint();
                return;
            }

            Description += $" · 目标点 {point}";
            bool won = IsDontPass ? total == 7 : total == point;
            decimal oddsProfit = OddsProfit(oddsWager);
            Settle(ReservedWager, won ? Wager + oddsProfit : -ReservedWager);
        }

        private void ShowPoint()
        {
            Heading = $"目标点 {point}";
            Description += IsDontPass ? " · 先出 7 点为胜" : " · 再出目标点为胜";
            if (oddsWager > 0m)
                Description += $" · 赔率注 {oddsWager:0.##}";
            SetRollActions();
        }

        private void SetRollActions()
        {
            var roll = new TableOption(RollAction, "继续掷骰");
            if (point == 0 || oddsWager != 0m)
            {
                Actions = Array.AsReadOnly(new[] { roll });
                return;
            }

            decimal stake = OddsStake();
            var odds = new TableOption(OddsAction, "加赔率注",
                $"按真实概率派彩 · 胜时净获 {OddsProfit(stake):0.##}",
                additionalWager: stake);
            Actions = Array.AsReadOnly(new[] { roll, odds });
        }

        private decimal OddsStake() => IsDontPass ? WagerLimits.NearestChip(Wager * PassOdds()) : Wager;

        private decimal OddsProfit(decimal stake) => IsDontPass ? stake / PassOdds() : stake * PassOdds();

        private decimal PassOdds() => point switch
        {
            4 or 10 => 2m,
            5 or 9 => 1.5m,
            _ => 1.2m
        };

        internal override string ActionOdds(string id)
        {
            if (point == 0)
                return TableOdds.ForCraps(Choice).Describe();

            if (id == OddsAction)
                return "以追加注为基准 · " + TableOdds.CrapsPoint(point, IsDontPass, OddsProfit(OddsStake()) / OddsStake()).Describe();
            var odds = TableOdds.CrapsPoint(point, IsDontPass, 1 + OddsProfit(oddsWager) / Wager, -ReservedWager / Wager);
            return "以底注为基准 · " + odds.Describe();
        }

        internal static decimal HardPayout(int target) => target is 6 or 8 ? 9m : 7m;

        internal static decimal PlaceProfit(int target, int total)
        {
            decimal payout = target is 4 or 10 ? 9m / 5m : target is 5 or 9 ? 7m / 5m : 7m / 6m;
            return total == target ? payout : total == 7 ? -1m : 0m;
        }

        internal static decimal SingleRollProfit(string id, int total) => id switch
        {
            "Field" => total switch
            {
                2 => 2m, 12 => 3m, 3 or 4 or 9 or 10 or 11 => 1m, _ => -1m
            },
            "AnyCraps" when total is 2 or 3 or 12 => 7m,
            "Seven" when total == 7 => 4m,
            "Eleven" when total == 11 => 15m,
            "Three" when total == 3 => 15m,
            "Two" when total == 2 => 30m,
            "Twelve" when total == 12 => 30m,
            "Horn" => total switch
            {
                2 or 12 => 6.75m, 3 or 11 => 3m, _ => -1m
            },
            "Big" when total >= 8 => 1m,
            "Small" when total <= 6 => 1m,
            _ => -1m
        };
    }

    internal sealed class FanTanRound : AdditionalRound
    {
        private const string Direct = "番 · 单号";
        private const string Corner = "角 · 双号";
        private const string Nim = "稔 · 一赢一和";
        private const string Ah = "丫 · 两赢一和";
        private const string ThreeRed = "三红 · 三号";

        internal static IReadOnlyList<TableOption> Bets { get; } = MakeBets();
        public override int FanTanRemainder { get; }
        public override int FanTanTotalBeads { get; }

        internal FanTanRound(Random random, decimal wager, TableOption choice) : base(GameKind.FanTan, wager, choice)
        {
            // A range with an equal count for each possible remainder.
            int buttons = random.Next(24, 104);
            int rawRemainder = buttons % 4;
            FanTanTotalBeads = buttons;
            FanTanRemainder = rawRemainder == 0 ? 4 : rawRemainder;
            Heading = $"开出 {FanTanRemainder} 番";
            Description = $"共 {buttons} 粒 · {buttons / 4} 组四粒 · 余 {rawRemainder} 粒";
            Settle(wager, wager * UnitProfit(choice, FanTanRemainder));
        }

        internal static decimal UnitProfit(TableOption choice, int remainder)
        {
            int split = choice.Id.IndexOf(':');
            int won = int.Parse(choice.Id.Substring(0, split), CultureInfo.InvariantCulture);
            int push = int.Parse(choice.Id.Substring(split + 1), CultureInfo.InvariantCulture);
            int result = 1 << remainder;
            decimal winRate = choice.Group switch
            {
                Direct => 3m,
                Corner => 1m,
                Nim => 2m,
                Ah => 0.5m,
                _ => 1m / 3m
            };
            return (won & result) != 0 ? winRate * 0.95m : (push & result) != 0 ? 0m : -1m;
        }

        private static IReadOnlyList<TableOption> MakeBets()
        {
            const int all = 30; // Bits 1–4 are the recognized results.
            var options = new List<TableOption>();
            for (int first = 1; first <= 4; first++)
            {
                int firstBit = 1 << first;
                options.Add(Bet(firstBit, 0, $"{first} 番", "净赔 2.85:1", Direct));
                options.Add(Bet(all ^ firstBit, 0, $"除 {first} 外", "净赔 19:60", ThreeRed));
                for (int second = 1; second <= 4; second++)
                {
                    if (first == second)
                        continue;
                    int secondBit = 1 << second;
                    options.Add(Bet(firstBit, secondBit, $"赢 {first} · 和 {second}", "净赔 1.90:1", Nim));
                    if (second < first)
                        continue;

                    int pair = firstBit | secondBit;
                    options.Add(Bet(pair, 0, $"{first} / {second} 角", "净赔 0.95:1", Corner));
                    for (int push = 1; push <= 4; push++)
                    {
                        if (push != first && push != second)
                            options.Add(Bet(pair, 1 << push, $"赢 {first}/{second} · 和 {push}", "净赔 0.475:1", Ah));
                    }
                }
            }
            return options.AsReadOnly();
        }

        private static TableOption Bet(int won, int push, string label, string detail, string group) =>
            new TableOption($"{won}:{push}", label, detail, group);
    }

    internal sealed class CasinoWarRound : AdditionalRound
    {
        private const string Challenge = "Challenge";
        private const string Surrender = "Surrender";
        internal static IReadOnlyList<TableOption> Bets { get; } = Array.AsReadOnly(new[]
        {
            new TableOption("Main", "比牌", "1:1 · 同点可挑战"),
            new TableOption("Tie", "同点", "10:1")
        });

        private readonly Shoe shoe;
        private readonly List<Card> player = new List<Card>(2);
        private readonly List<Card> dealer = new List<Card>(2);
        private readonly string recommendation = "";
        private readonly string advice = "";

        public override IReadOnlyList<Card> PlayerCards { get; }
        public override IReadOnlyList<Card> DealerCards { get; }
        public override string Advice => Result == null ? advice : "";
        public override string RecommendedAction => Result == null ? recommendation : "";

        internal CasinoWarRound(Shoe shoe, decimal wager, TableOption choice) : base(GameKind.CasinoWar, wager, choice)
        {
            this.shoe = shoe;
            PlayerCards = player.AsReadOnly();
            DealerCards = dealer.AsReadOnly();
            shoe.PrepareRound();
            player.Add(shoe.Draw());
            dealer.Add(shoe.Draw());
            int comparison = Compare(player[0], dealer[0]);
            Heading = "首轮比牌";
            Description = $"玩家 {player[0].RankText} · 庄家 {dealer[0].RankText}";

            if (choice.Id == "Tie")
                Settle(wager, comparison == 0 ? 10m * wager : -wager);
            else if (comparison != 0)
                Settle(wager, comparison > 0 ? wager : -wager);
            else
            {
                Heading = "首轮同点";
                Actions = Array.AsReadOnly(new[]
                {
                    new TableOption(Challenge, "挑战庄家", "补一倍初注", additionalWager: wager),
                    new TableOption(Surrender, "退回半注", "损失一半初注")
                });
                decimal challengeValue = ChallengeValue(player[0].Rank);
                recommendation = challengeValue >= -0.5m ? Challenge : Surrender;
                advice = $"挑战 {FormatRate(challengeValue)} · 退半注 −50.00%\n按可见两张牌枚举再战结果，收益按原注计。";
            }
        }

        protected override void ApplyAction(string id)
        {
            if (id == Surrender)
            {
                Heading = "退回半注";
                Settle(Wager, -Wager / 2m);
                return;
            }

            player.Add(DrawAfterBurn());
            dealer.Add(DrawAfterBurn());
            Heading = "再战比牌";
            Description = $"首轮同点 · 玩家 {player[1].RankText} · 庄家 {dealer[1].RankText}";
            int comparison = Compare(player[1], dealer[1]);
            decimal net = comparison > 0 ? Wager : comparison == 0 ? 2m * Wager : -2m * Wager;
            Settle(2m * Wager, net);
        }

        private Card DrawAfterBurn()
        {
            for (int i = 0; i < 3; i++)
                shoe.Draw();
            return shoe.Draw();
        }

        private static int Compare(Card first, Card second) =>
            StudHand.AceHigh(first.Rank).CompareTo(StudHand.AceHigh(second.Rank));

        internal override string ActionOdds(string id) => id == Surrender
            ? "退回一半原注 · 必然净亏 0.5 倍原注。"
            : TableOdds.WarChallenge(player[0].Rank).Describe();

        private static decimal ChallengeValue(int matchedRank)
        {
            decimal tie = ChallengeTie(matchedRank);
            return 2m * tie - (1m - tie) / 2m;
        }

        internal static decimal ChallengeTie(int matchedRank)
        {
            const int copies = 24;
            const int cardsLeft = 310;
            int matches = 0;
            for (int rank = 1; rank <= 13; rank++)
            {
                int count = rank == matchedRank ? copies - 2 : copies;
                matches += count * (count - 1);
            }

            // Burned cards are unknown, so the two later revealed positions are uniform
            // draws from the remaining shoe. Each non-match direction is equally likely.
            return (decimal)matches / (cardsLeft * (cardsLeft - 1));
        }
    }

    internal sealed class StudPokerRound : AdditionalRound
    {
        private const string Raise = "Raise";
        private const string Fold = "Fold";
        private static readonly Card[] Deck = CreateDeck();
        internal static IReadOnlyList<TableOption> Bets { get; } = Array.AsReadOnly(new[]
        {
            new TableOption("Ante", "原注", "发五张牌 · 看牌后决定是否加注")
        });

        private readonly Card[] actualDealer;
        private readonly IReadOnlyList<Card> fullDealer;
        private readonly IReadOnlyList<Card> exposedDealer;
        private readonly StudHand playerHand;
        private bool dealerRevealed;
        private string advice;
        private string recommendation;
        private BetOdds raiseOdds;

        public override IReadOnlyList<Card> PlayerCards { get; }
        public override IReadOnlyList<Card> DealerCards => dealerRevealed ? fullDealer : exposedDealer;
        public override int HiddenDealerCards => dealerRevealed ? 0 : 4;
        internal override int PlayerHandCategory => playerHand.Strength >> 24;
        public override string RecommendedAction
        {
            get
            {
                if (Result != null)
                    return "";
                EnsureAdvice();
                return recommendation;
            }
        }
        public override string Advice
        {
            get
            {
                if (Result != null)
                    return "";
                EnsureAdvice();
                return advice;
            }
        }

        internal StudPokerRound(Shoe shoe, decimal wager, TableOption choice) : base(GameKind.StudPoker, wager, choice)
        {
            shoe.PrepareRound();
            var player = new Card[5];
            actualDealer = new Card[5];
            for (int i = 0; i < 5; i++)
            {
                player[i] = shoe.Draw();
                actualDealer[i] = shoe.Draw();
            }

            PlayerCards = Array.AsReadOnly(player);
            fullDealer = Array.AsReadOnly(actualDealer);
            exposedDealer = Array.AsReadOnly(new[] { actualDealer[4] });
            playerHand = StudHand.Evaluate(player[0], player[1], player[2], player[3], player[4]);
            Heading = "选择加注或弃牌";
            Description = $"你的牌型 · {playerHand.Name}";
            Actions = Array.AsReadOnly(new[]
            {
                new TableOption(Raise, "加注比牌", "追加两倍原注", additionalWager: 2m * wager),
                new TableOption(Fold, "弃牌", "损失原注")
            });
        }

        protected override void ApplyAction(string id)
        {
            if (id == Fold)
            {
                Heading = "已弃牌";
                Settle(Wager, -Wager);
                return;
            }

            dealerRevealed = true;
            StudHand dealer = StudHand.Evaluate(actualDealer[0], actualDealer[1], actualDealer[2], actualDealer[3], actualDealer[4]);
            Heading = dealer.Qualifies ? "双方比牌" : "庄家未达到 A-K";
            Description = $"玩家 {playerHand.Name} · 庄家 {dealer.Name}";
            Settle(3m * Wager, UnitRaiseProfit(dealer) * Wager);
        }

        private int UnitRaiseProfit(StudHand dealer)
        {
            if (!dealer.Qualifies)
                return 1;
            if (playerHand.Strength == dealer.Strength)
                return 0;
            return playerHand.Strength > dealer.Strength ? 1 + 2 * playerHand.RaisePayout : -3;
        }

        private Card[] UnseenCards()
        {
            Card upcard = exposedDealer[0];
            var unseen = new Card[46];
            int cursor = 0;
            foreach (Card card in Deck)
            {
                if (SameCard(card, upcard))
                    continue;

                bool inHand = false;
                foreach (Card visible in PlayerCards)
                    inHand |= SameCard(card, visible);
                if (!inHand)
                    unseen[cursor++] = card;
            }
            return unseen;
        }

        internal bool BotRaises(Random random, double appetite)
        {
            Card[] unseen = UnseenCards();
            const int trials = 128;
            int aggregate = 0;
            for (int trial = 0; trial < trials; trial++)
            {
                for (int card = 0; card < 4; card++)
                {
                    int sample = random.Next(card, unseen.Length);
                    (unseen[card], unseen[sample]) = (unseen[sample], unseen[card]);
                }
                aggregate += UnitRaiseProfit(StudHand.Evaluate(exposedDealer[0], unseen[0], unseen[1], unseen[2], unseen[3]));
            }
            return (double)aggregate / trials >= -1 + (0.5 - appetite) * 0.2;
        }

        private void EnsureAdvice()
        {
            if (advice != null)
                return;

            // Only the cards visible to the player are removed. The real hole cards remain private.
            Card upcard = exposedDealer[0];
            Card[] unseen = UnseenCards();
            int cursor = unseen.Length;
            var payouts = new Dictionary<int, int>();
            int combinations = 0;
            for (int a = 0; a < cursor - 3; a++)
            for (int b = a + 1; b < cursor - 2; b++)
            for (int c = b + 1; c < cursor - 1; c++)
            for (int d = c + 1; d < cursor; d++)
            {
                int result = UnitRaiseProfit(StudHand.Evaluate(upcard, unseen[a], unseen[b], unseen[c], unseen[d]));
                payouts.TryGetValue(result, out int count);
                payouts[result] = count + 1;
                combinations++;
            }

            var distribution = new List<(decimal, double)>();
            foreach (var payout in payouts)
                distribution.Add((payout.Key, (double)payout.Value / combinations));
            raiseOdds = new BetOdds(distribution);
            decimal raiseRate = (decimal)raiseOdds.Expected;
            recommendation = raiseRate >= -1m ? Raise : Fold;
            advice = $"加注 {FormatRate(raiseRate)} · 弃牌 −100.00%\n枚举 {combinations:N0} 种庄家暗牌组合，收益按原注计。";
        }

        internal override string ActionOdds(string id)
        {
            if (id == Fold)
                return "必然净亏 1 倍原注。";
            EnsureAdvice();
            return "追加 2 倍原注 · " + raiseOdds.Describe();
        }

        private static bool SameCard(Card first, Card second) => first.Rank == second.Rank && first.Suit == second.Suit;

        private static Card[] CreateDeck()
        {
            var deck = new Card[52];
            int index = 0;
            foreach (Suit suit in Enum.GetValues(typeof(Suit)))
            {
                for (int rank = 1; rank <= 13; rank++)
                    deck[index++] = new Card(rank, suit);
            }
            return deck;
        }
    }

}
