using System;

namespace Casino
{
    internal sealed class PokerStakes
    {
        internal static readonly PokerStakes[] Levels =
        {
            new PokerStakes("练习场", 200, 5000, 10, 20, 5000),
            new PokerStakes("常规场", 1000, 20000, 50, 100, 20000),
            new PokerStakes("进阶场", 10000, 50000, 100, 200, 50000),
            new PokerStakes("高额场", 25000, 100000, 250, 500, 100000),
            new PokerStakes("贵宾场", 100000, int.MaxValue, 500, 1000, 285000)
        };

        internal readonly string Name;
        // Entry is decided by the whole QM balance; both bounds are inclusive and checked when taking a seat.
        internal readonly int Minimum;
        internal readonly int Maximum;
        internal readonly int SmallBlind;
        internal readonly int BigBlind;
        private readonly int preferredTop;

        private PokerStakes(string name, int minimum, int maximum, int smallBlind, int bigBlind, int preferredTop)
        {
            Name = name;
            Minimum = minimum;
            Maximum = maximum;
            SmallBlind = smallBlind;
            BigBlind = bigBlind;
            this.preferredTop = preferredTop;
        }

        internal bool Unlimited => Maximum == int.MaxValue;

        /// <summary>The same text is shown on the room card and checked by <see cref="Admits"/>.</summary>
        internal string Range => Unlimited ? $"{Minimum:N0}+" : $"{Minimum:N0}–{Maximum:N0}";

        internal bool Admits(decimal balance) => balance >= Minimum && (Unlimited || balance <= Maximum);

        /// <summary>Players sit with their whole balance, rounded down to 10-QM chips.</summary>
        internal static long ChipsFor(decimal balance) => (long)decimal.Floor(Math.Max(0m, balance) / WagerLimits.ChipSize);

        internal long TemporaryBuyIn(Random random)
        {
            int min = Minimum / WagerLimits.ChipSize;
            int max = Math.Min(preferredTop, Maximum) / WagerLimits.ChipSize;
            return random.Next(min, max + 1);
        }
    }
}
