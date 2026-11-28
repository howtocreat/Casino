using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Casino
{
    public sealed class TableBet<T> where T : Enum
    {
        public T Kind { get; }
        public string Label { get; }
        public string Payout { get; }
        public IReadOnlyList<int> Numbers { get; }
        internal int NetOdds { get; }

        internal TableBet(T kind, string label, int netOdds, string payout, int[] numbers)
        {
            Kind = kind;
            Label = label;
            NetOdds = netOdds;
            Payout = payout ?? netOdds.ToString(CultureInfo.InvariantCulture) + ":1";
            Numbers = Array.AsReadOnly(numbers);
        }
    }

    public enum GameKind { Baccarat, Blackjack, SicBo, Roulette, Craps, StudPoker, FanTan, CasinoWar, Slots, Holdem }
    public enum BaccaratBet { Player, Banker, Tie, PlayerPair, BankerPair }
    public enum SicBoBet
    {
        Small, Big, AnyTriple, Odd, Even, SpecificTriple, Face, Total,
        LongPair, ShortPair, DoubleSingle, ThreeFaces, FourFaces
    }
    public enum RouletteBet
    {
        Red, Black, Odd, Even, Straight, Low, High, Split, Street, Corner,
        SixLine, Nine, Dozen, Column, TwelveGroup
    }
    public enum RoundOutcome { Win, Loss, Push }
    public enum Suit { Clubs, Diamonds, Hearts, Spades }

    public readonly struct Card
    {
        public int Rank { get; }
        public Suit Suit { get; }
        public bool IsRed => Suit == Suit.Diamonds || Suit == Suit.Hearts;

        public string RankText => Rank switch
        {
            1 => "A",
            11 => "J",
            12 => "Q",
            13 => "K",
            _ => Rank.ToString(CultureInfo.InvariantCulture)
        };

        public string SuitSymbol => Suit switch
        {
            Suit.Clubs => "♣",
            Suit.Diamonds => "♦",
            Suit.Hearts => "♥",
            _ => "♠"
        };

        internal Card(int rank, Suit suit)
        {
            Rank = rank;
            Suit = suit;
        }
    }

    public sealed class RoundResult
    {
        public GameKind Game { get; }
        public decimal Wager { get; }
        public decimal Profit { get; }
        public RoundOutcome Outcome { get; }

        internal RoundResult(GameKind game, decimal wager, decimal profit)
        {
            Game = game;
            Wager = wager;
            Profit = profit;
            Outcome = profit switch
            {
                > 0m => RoundOutcome.Win,
                < 0m => RoundOutcome.Loss,
                _ => RoundOutcome.Push
            };
        }
    }

    public sealed class BaccaratRound
    {
        public IReadOnlyList<Card> PlayerCards { get; }
        public IReadOnlyList<Card> BankerCards { get; }
        public int PlayerScore { get; }
        public int BankerScore { get; }
        public BaccaratBet Bet { get; }
        public BaccaratBet Winner { get; }
        public RoundResult Result { get; }

        internal BaccaratRound(Shoe shoe, decimal wager, BaccaratBet bet)
        {
            var playerCards = new List<Card>(3);
            var bankerCards = new List<Card>(3);
            for (int i = 0; i < 2; i++)
            {
                playerCards.Add(shoe.Draw());
                bankerCards.Add(shoe.Draw());
            }

            int playerScore = Score(playerCards);
            int bankerScore = Score(bankerCards);
            if (playerScore < 8 && bankerScore < 8)
            {
                int? playerThird = null;
                if (playerScore <= 5)
                {
                    Card card = shoe.Draw();
                    playerCards.Add(card);
                    playerThird = CardValue(card);
                }

                if (BankerDraws(bankerScore, playerThird))
                    bankerCards.Add(shoe.Draw());
            }

            PlayerCards = playerCards.AsReadOnly();
            BankerCards = bankerCards.AsReadOnly();
            PlayerScore = Score(PlayerCards);
            BankerScore = Score(BankerCards);
            Bet = bet;
            Winner = PlayerScore.CompareTo(BankerScore) switch
            {
                > 0 => BaccaratBet.Player,
                < 0 => BaccaratBet.Banker,
                _ => BaccaratBet.Tie
            };

            Result = new RoundResult(GameKind.Baccarat, wager, Profit(bet, wager));
        }

        internal decimal Profit(BaccaratBet bet, decimal wager)
        {
            decimal profit;
            switch (bet)
            {
                case BaccaratBet.PlayerPair:
                    profit = PlayerCards[0].Rank == PlayerCards[1].Rank ? wager * 11m : -wager;
                    break;
                case BaccaratBet.BankerPair:
                    profit = BankerCards[0].Rank == BankerCards[1].Rank ? wager * 11m : -wager;
                    break;
                default:
                    profit = bet == Winner ? wager * (bet switch
                    {
                        BaccaratBet.Banker => 0.95m,
                        BaccaratBet.Tie => 8m,
                        _ => 1m
                    }) : Winner == BaccaratBet.Tie ? 0m : -wager;
                    break;
            }

            return profit;
        }

        private static int CardValue(Card card) => card.Rank < 10 ? card.Rank : 0;

        private static int Score(IReadOnlyList<Card> cards)
        {
            int total = 0;
            foreach (Card card in cards)
                total += CardValue(card);
            return total % 10;
        }

        internal static bool BankerDraws(int bankerScore, int? playerThird)
        {
            if (!playerThird.HasValue)
                return bankerScore <= 5;

            int third = playerThird.Value;
            return bankerScore switch
            {
                <= 2 => true,
                3 => third != 8,
                4 => third >= 2 && third <= 7,
                5 => third >= 4 && third <= 7,
                6 => third == 6 || third == 7,
                _ => false
            };
        }
    }

    public sealed class SicBoRound
    {
        public IReadOnlyList<int> Dice { get; }
        public int Total { get; }
        public bool IsTriple { get; }
        public TableBet<SicBoBet> Selection { get; }
        public SicBoBet Bet => Selection.Kind;
        public RoundResult Result { get; }

        internal SicBoRound(Random random, decimal wager, TableBet<SicBoBet> bet)
        {
            int first = random.Next(1, 7);
            int second = random.Next(1, 7);
            int third = random.Next(1, 7);
            Dice = Array.AsReadOnly(new[] { first, second, third });
            Total = first + second + third;
            IsTriple = first == second && second == third;
            Selection = bet;

            Result = new RoundResult(GameKind.SicBo, wager, Profit(bet, wager));
        }

        internal decimal Profit(TableBet<SicBoBet> bet, decimal wager)
        {
            int multiplier = WinningMultiplier(bet, Dice, Total, IsTriple);
            return multiplier == 0 ? -wager : wager * multiplier;
        }

        internal static int WinningMultiplier(TableBet<SicBoBet> bet, IReadOnlyList<int> dice, int total, bool triple)
        {
            var numbers = bet.Numbers;
            int Count(int face) => (dice[0] == face ? 1 : 0) + (dice[1] == face ? 1 : 0) + (dice[2] == face ? 1 : 0);
            if (bet.Kind == SicBoBet.Face)
                return Count(numbers[0]);

            bool wins = bet.Kind switch
            {
                SicBoBet.AnyTriple => triple,
                SicBoBet.Small => !triple && total >= 4 && total <= 10,
                SicBoBet.Big => !triple && total >= 11 && total <= 17,
                SicBoBet.Odd => total % 2 == 1,
                SicBoBet.Even => total % 2 == 0,
                SicBoBet.SpecificTriple => triple && dice[0] == numbers[0],
                SicBoBet.Total => total == numbers[0],
                SicBoBet.LongPair => Count(numbers[0]) > 0 && Count(numbers[1]) > 0,
                SicBoBet.ShortPair => Count(numbers[0]) >= 2,
                SicBoBet.DoubleSingle => Count(numbers[0]) == 2 && Count(numbers[2]) == 1,
                SicBoBet.ThreeFaces or SicBoBet.FourFaces =>
                    dice[0] != dice[1] && dice[1] != dice[2] && dice[0] != dice[2] &&
                    numbers.Contains(dice[0]) && numbers.Contains(dice[1]) && numbers.Contains(dice[2]),
                _ => throw new ArgumentOutOfRangeException(nameof(bet))
            };
            return wins ? bet.NetOdds : 0;
        }
    }

    public sealed class RouletteRound
    {
        public int Number { get; }
        public bool IsRed => CasinoRules.IsRouletteRed(Number);
        public TableBet<RouletteBet> Selection { get; }
        public RouletteBet Bet => Selection.Kind;
        public int? StraightNumber => Bet == RouletteBet.Straight ? Selection.Numbers[0] : (int?)null;
        public RoundResult Result { get; }

        internal RouletteRound(Random random, decimal wager, TableBet<RouletteBet> bet)
        {
            Number = random.Next(37);
            Selection = bet;
            Result = new RoundResult(GameKind.Roulette, wager, Profit(bet, wager));
        }

        internal decimal Profit(TableBet<RouletteBet> bet, decimal wager) =>
            bet.Numbers.Contains(Number) ? wager * bet.NetOdds : -wager;
    }

    public sealed partial class CasinoRules
    {
        private static readonly HashSet<int> RedNumbers = new HashSet<int>
        {
            1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36
        };

        public static IReadOnlyList<TableBet<SicBoBet>> SicBoOptions { get; } = BuildSicBoOptions();
        public static IReadOnlyList<TableBet<RouletteBet>> RouletteOptions { get; } = BuildRouletteOptions();

        private readonly Random random;
        private readonly Shoe baccaratShoe;
        private readonly Shoe blackjackShoe;
        private BlackjackRound currentBlackjack;

        public CasinoRules(Random random = null)
        {
            this.random = random ?? new Random();
            baccaratShoe = new Shoe(this.random, deckCount: 8, cutCard: 16);
            blackjackShoe = new Shoe(this.random, deckCount: 6, cutCard: 104);
        }

        public BaccaratRound Baccarat(decimal wager, BaccaratBet bet)
        {
            ValidateWager(wager);
            if (!Enum.IsDefined(typeof(BaccaratBet), bet))
                throw new ArgumentOutOfRangeException(nameof(bet));

            baccaratShoe.PrepareRound();
            return new BaccaratRound(baccaratShoe, wager, bet);
        }

        public int[] GetBaccaratUnseenRankCounts() => baccaratShoe.CopyNextRoundRankCounts();

        internal int[] GetBlackjackUnseenRankCounts() => blackjackShoe.CopyNextRoundRankCounts();

        public BlackjackRound StartBlackjack(decimal wager, decimal? bankroll = null)
        {
            ValidateWager(wager);
            if (currentBlackjack != null && !currentBlackjack.IsFinished)
                throw new InvalidOperationException("Finish the current blackjack hand before dealing again.");

            if (bankroll.HasValue && bankroll.Value < wager)
                throw new ArgumentOutOfRangeException(nameof(bankroll));

            blackjackShoe.PrepareRound();
            currentBlackjack = new BlackjackRound(blackjackShoe, wager, bankroll ?? decimal.MaxValue);
            return currentBlackjack;
        }

        public SicBoRound SicBo(decimal wager, SicBoBet bet)
        {
            TableBet<SicBoBet> choice = SicBoOptions.FirstOrDefault(option => option.Kind == bet && option.Numbers.Count == 0);
            if (choice == null)
                throw new ArgumentOutOfRangeException(nameof(bet));
            return SicBo(wager, choice);
        }

        public SicBoRound SicBo(decimal wager, TableBet<SicBoBet> bet)
        {
            ValidateWager(wager);
            if (bet == null)
                throw new ArgumentNullException(nameof(bet));
            return new SicBoRound(random, wager, bet);
        }

        public RouletteRound Roulette(decimal wager, RouletteBet bet, int straightNumber = 0)
        {
            if (bet == RouletteBet.Straight && (straightNumber < 0 || straightNumber > 36))
                throw new ArgumentOutOfRangeException(nameof(straightNumber));

            TableBet<RouletteBet> choice = bet == RouletteBet.Straight
                ? RouletteOptions.FirstOrDefault(option => option.Kind == bet && option.Numbers[0] == straightNumber)
                : RouletteOptions.FirstOrDefault(option => option.Kind == bet);
            if (choice == null)
                throw new ArgumentOutOfRangeException(nameof(bet));
            return Roulette(wager, choice);
        }

        public RouletteRound Roulette(decimal wager, TableBet<RouletteBet> bet)
        {
            ValidateWager(wager);
            if (bet == null)
                throw new ArgumentNullException(nameof(bet));
            return new RouletteRound(random, wager, bet);
        }

        public static bool IsRouletteRed(int number) => RedNumbers.Contains(number);

        public SlotRound SpinSlots(decimal wager)
        {
            ValidateWager(wager);
            return new SlotRound(random, wager);
        }

        public static string SicBoCategory(SicBoBet kind) => kind switch
        {
            SicBoBet.Small or SicBoBet.Big or SicBoBet.Odd or SicBoBet.Even => "大小单双",
            SicBoBet.AnyTriple or SicBoBet.SpecificTriple => "全骰与围骰",
            SicBoBet.Face => "三军",
            SicBoBet.Total => "围点",
            SicBoBet.LongPair => "长牌",
            SicBoBet.ShortPair => "短牌",
            SicBoBet.DoubleSingle or SicBoBet.ThreeFaces => "指定组合",
            SicBoBet.FourFaces => "四选三",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        public static string RouletteCategory(RouletteBet kind) => kind switch
        {
            RouletteBet.Red or RouletteBet.Black or RouletteBet.Odd or RouletteBet.Even or RouletteBet.Low or RouletteBet.High => "外圈",
            RouletteBet.Straight => "单号",
            RouletteBet.Split => "两门",
            RouletteBet.Street => "三门",
            RouletteBet.Corner => "四门",
            RouletteBet.SixLine => "六门",
            RouletteBet.Nine => "九门",
            RouletteBet.Dozen => "十二数区",
            RouletteBet.Column => "直列",
            RouletteBet.TwelveGroup => "十二门组合",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        private static IReadOnlyList<TableBet<SicBoBet>> BuildSicBoOptions()
        {
            var options = new List<TableBet<SicBoBet>>();
            void Add(SicBoBet kind, string label, int odds, params int[] numbers) =>
                options.Add(new TableBet<SicBoBet>(kind, label, odds, kind == SicBoBet.Face ? "1/2/3:1" : null, numbers));

            // Macau Cussec Art. 5–7. Choose 18:1 and 14:1 from the authorized ranges for totals 5/16 and 6/15.
            Add(SicBoBet.Small, "小 4–10", 1);
            Add(SicBoBet.Big, "大 11–17", 1);
            Add(SicBoBet.Odd, "单", 1);
            Add(SicBoBet.Even, "双", 1);
            Add(SicBoBet.AnyTriple, "任意全骰", 24);
            for (int face = 1; face <= 6; face++)
                Add(SicBoBet.SpecificTriple, DiceLabel(face, face, face), 150, face);
            for (int face = 1; face <= 6; face++)
                Add(SicBoBet.Face, face.ToString(CultureInfo.InvariantCulture), 1, face);
            for (int total = 4; total <= 17; total++)
                Add(SicBoBet.Total, total.ToString(CultureInfo.InvariantCulture) + " 点", SicBoTotalOdds(total), total);
            for (int first = 1; first <= 6; first++)
            {
                for (int second = first + 1; second <= 6; second++)
                    Add(SicBoBet.LongPair, DiceLabel(first, second), 5, first, second);
            }
            for (int face = 1; face <= 6; face++)
                Add(SicBoBet.ShortPair, DiceLabel(face, face), 8, face);
            for (int repeated = 1; repeated <= 6; repeated++)
            {
                for (int other = 1; other <= 6; other++)
                {
                    if (other != repeated)
                        Add(SicBoBet.DoubleSingle, DiceLabel(repeated, repeated, other), 50, repeated, repeated, other);
                }
            }
            for (int first = 1; first <= 6; first++)
            {
                for (int second = first + 1; second <= 6; second++)
                {
                    for (int third = second + 1; third <= 6; third++)
                    {
                        Add(SicBoBet.ThreeFaces, DiceLabel(first, second, third), 30, first, second, third);
                        for (int fourth = third + 1; fourth <= 6; fourth++)
                            Add(SicBoBet.FourFaces, DiceLabel(first, second, third, fourth), 7, first, second, third, fourth);
                    }
                }
            }
            return options.AsReadOnly();
        }

        private static int SicBoTotalOdds(int total) => Math.Min(total, 21 - total) switch
        {
            4 => 50,
            5 => 18,
            6 => 14,
            7 => 12,
            8 => 8,
            _ => 6
        };

        private static string DiceLabel(params int[] faces) => string.Join("·", faces);

        private static IReadOnlyList<TableBet<RouletteBet>> BuildRouletteOptions()
        {
            var options = new List<TableBet<RouletteBet>>();
            void Add(RouletteBet kind, string label, params int[] numbers) =>
                options.Add(new TableBet<RouletteBet>(kind, label, 36 / numbers.Length - 1, null, numbers));

            // Macau Roleta Art. 6–8. Number sets describe the cells covered by a chip on the single-zero grid.
            var positive = Enumerable.Range(1, 36);
            Add(RouletteBet.Red, "红色", positive.Where(IsRouletteRed).ToArray());
            Add(RouletteBet.Black, "黑色", positive.Where(number => !IsRouletteRed(number)).ToArray());
            Add(RouletteBet.Odd, "单数", positive.Where(number => number % 2 != 0).ToArray());
            Add(RouletteBet.Even, "双数", positive.Where(number => number % 2 == 0).ToArray());
            Add(RouletteBet.Low, "小 1–18", Enumerable.Range(1, 18).ToArray());
            Add(RouletteBet.High, "大 19–36", Enumerable.Range(19, 18).ToArray());
            for (int number = 0; number <= 36; number++)
                Add(RouletteBet.Straight, number.ToString(CultureInfo.InvariantCulture), number);

            for (int number = 1; number <= 3; number++)
                Add(RouletteBet.Split, DiceLabel(0, number), 0, number);
            for (int number = 1; number <= 36; number++)
            {
                if (number % 3 != 0)
                    Add(RouletteBet.Split, DiceLabel(number, number + 1), number, number + 1);
                if (number <= 33)
                    Add(RouletteBet.Split, DiceLabel(number, number + 3), number, number + 3);
            }
            Add(RouletteBet.Street, "0·1·2", 0, 1, 2);
            Add(RouletteBet.Street, "0·2·3", 0, 2, 3);
            Add(RouletteBet.Corner, "0·1·2·3", 0, 1, 2, 3);
            for (int first = 1; first <= 34; first += 3)
            {
                Add(RouletteBet.Street, RangeLabel(first, 3), Enumerable.Range(first, 3).ToArray());
                if (first <= 31)
                {
                    Add(RouletteBet.Corner, DiceLabel(first, first + 1, first + 3, first + 4), first, first + 1, first + 3, first + 4);
                    Add(RouletteBet.Corner, DiceLabel(first + 1, first + 2, first + 4, first + 5), first + 1, first + 2, first + 4, first + 5);
                    Add(RouletteBet.SixLine, RangeLabel(first, 6), Enumerable.Range(first, 6).ToArray());
                }
                if (first <= 28)
                    Add(RouletteBet.Nine, RangeLabel(first, 9), Enumerable.Range(first, 9).ToArray());
            }
            for (int group = 0; group < 3; group++)
            {
                int first = 1 + group * 12;
                Add(RouletteBet.Dozen, RangeLabel(first, 12), Enumerable.Range(first, 12).ToArray());
                Add(RouletteBet.Column, $"{group + 1} 列", Enumerable.Range(0, 12).Select(row => 1 + group + row * 3).ToArray());
            }
            Add(RouletteBet.TwelveGroup, "甲组", 1, 3, 5, 13, 15, 17, 20, 22, 24, 32, 34, 36);
            Add(RouletteBet.TwelveGroup, "乙组", 2, 4, 6, 14, 16, 18, 19, 21, 23, 31, 33, 35);
            return options.AsReadOnly();
        }

        private static string RangeLabel(int first, int count) => $"{first}–{first + count - 1}";

        private static void ValidateWager(decimal wager)
        {
            if (wager <= 0m)
                throw new ArgumentOutOfRangeException(nameof(wager), "The wager must be positive.");
        }
    }

    internal sealed class Shoe
    {
        private readonly Random random;
        private readonly int cutCard;
        private readonly Card[] cards;
        private int nextCard;

        internal Shoe(Random random, int deckCount, int cutCard)
        {
            this.random = random;
            this.cutCard = cutCard;
            cards = new Card[deckCount * 52];

            int index = 0;
            for (int deck = 0; deck < deckCount; deck++)
            {
                foreach (Suit suit in Enum.GetValues(typeof(Suit)))
                {
                    for (int rank = 1; rank <= 13; rank++)
                        cards[index++] = new Card(rank, suit);
                }
            }

            nextCard = cards.Length;
        }

        internal void PrepareRound()
        {
            if (cards.Length - nextCard >= cutCard)
                return;

            for (int i = cards.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                Card card = cards[i];
                cards[i] = cards[j];
                cards[j] = card;
            }

            nextCard = 0;
        }

        internal Card Draw() => cards[nextCard++];

        internal int[] CopyUnseenRankCounts()
        {
            var counts = new int[13];
            for (int i = nextCard; i < cards.Length; i++)
                counts[cards[i].Rank - 1]++;
            return counts;
        }

        internal int[] CopyNextRoundRankCounts()
        {
            if (cards.Length - nextCard >= cutCard)
                return CopyUnseenRankCounts();

            var counts = new int[13];
            for (int i = 0; i < counts.Length; i++)
                counts[i] = cards.Length / counts.Length;
            return counts;
        }
    }
}
