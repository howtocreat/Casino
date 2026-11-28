using System;
using System.Linq;

namespace Casino
{
    internal sealed class CasinoPatron
    {
        internal readonly int Number;
        internal readonly PokerStyle Poker;
        internal readonly double Thrill;
        internal readonly double Patience;
        internal readonly double SpectatorChance;
        internal readonly double[] Interests;
        internal readonly GameKind Favorite;
        internal readonly string Name;
        internal readonly bool Temporary;
        internal readonly decimal StartingFunds;
        private readonly int[] rounds = new int[Enum.GetValues(typeof(GameKind)).Length];
        internal decimal Wallet { get; set; }
        internal long PokerChips { get; set; }
        internal PokerRead Read;
        internal CasinoTable Table { get; set; }
        internal int RoundsHere { get; set; }
        internal double ReadyAt { get; set; }
        internal int Visits { get; set; }
        internal GameKind? QueuedFor { get; set; }
        internal double QueuedAt { get; set; }
        internal int ReliefClaims { get; private set; }
        internal decimal Profit { get; private set; }
        internal decimal Funds => Wallet + PokerChips * (decimal)WagerLimits.ChipSize;
        internal decimal Return => Profit / (StartingFunds + ReliefClaims * (decimal)CasinoFloor.ReliefAmount);
        internal bool LowOnFunds => Funds < CasinoFloor.ReliefAmount / 2m;
        internal GameKind? MostPlayed => rounds.Sum() == 0 ? null : (GameKind)Array.IndexOf(rounds, rounds.Max());
        internal int MostPlayedRounds => rounds.Max();

        internal CasinoPatron(int number, Random random)
        {
            Number = number;
            Name = "赌客 " + Number.ToString("00");
            Poker = PokerStyle.For(random.Next(10000));
            Thrill = random.NextDouble();
            Patience = random.NextDouble();
            SpectatorChance = number % 11 == 0 ? 1 : 0.1 + random.NextDouble() * 0.45;
            double bankrollBand = random.NextDouble();
            StartingFunds = Wallet = number <= 3 ? random.Next(105000, 230001) :
                bankrollBand < 0.53 ? random.Next(600, 16001) :
                bankrollBand < 0.90 ? random.Next(13000, 55001) : random.Next(48000, 99001);
            Interests = Enumerable.Range(0, rounds.Length).Select(_ => random.NextDouble()).ToArray();
            Favorite = (GameKind)Array.IndexOf(Interests, Interests.Max());
        }

        internal CasinoPatron(string name, long chips, Random random) : this(0, random)
        {
            Name = name;
            Temporary = true;
            StartingFunds = Wallet = chips * (decimal)WagerLimits.ChipSize;
        }

        internal void Record(GameKind game, decimal profit)
        {
            Profit += profit;
            rounds[(int)game]++;
            RoundsHere++;
        }

        internal bool ClaimRelief()
        {
            if (Temporary || Table != null || Funds >= WagerLimits.Minimum(CasinoPage.Slots))
                return false;
            Wallet += CasinoFloor.ReliefAmount;
            ReliefClaims++;
            return true;
        }
    }
}
