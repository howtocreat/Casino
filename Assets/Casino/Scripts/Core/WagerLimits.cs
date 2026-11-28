using System;
using System.Collections.Generic;

namespace Casino
{
    internal static class WagerLimits
    {
        internal const int ChipSize = 10;
        internal const int PlaqueThreshold = 5000;

        /// <summary>Standard Macau chip rack: 5 round ceramic chips + 2 rectangular VIP plaques.</summary>
        internal static readonly IReadOnlyList<int> ChipRack = Array.AsReadOnly(new[]
        {
            10, 50, 100, 500, 1000, 5000, 25000
        });

        internal static bool IsPlaque(int denomination) => denomination >= PlaqueThreshold;

        internal static IReadOnlyList<int> DecomposeChips(int amount, int maxTokens = 8)
        {
            if (amount <= 0 || maxTokens <= 0)
                return Array.Empty<int>();

            var tokens = new List<int>(maxTokens);
            int remaining = amount;
            for (int i = ChipRack.Count - 1; i >= 0 && remaining >= ChipSize && tokens.Count < maxTokens; i--)
            {
                int denom = ChipRack[i];
                while (remaining >= denom && tokens.Count < maxTokens)
                {
                    tokens.Add(denom);
                    remaining -= denom;
                }
            }
            return tokens;
        }

        internal static int Minimum(CasinoPage page) => page switch
        {
            CasinoPage.Slots => 10,
            CasinoPage.FanTan or CasinoPage.Holdem => 20,
            CasinoPage.SicBo => 30,
            CasinoPage.Roulette or CasinoPage.Craps or CasinoPage.CasinoWar => 50,
            CasinoPage.Blackjack or CasinoPage.StudPoker => 100,
            CasinoPage.Baccarat => 200,
            _ => 0
        };

        internal static int AvailableChips(decimal balance) =>
            (int)decimal.Floor(Math.Max(0, Math.Min(balance, int.MaxValue)) / ChipSize) * ChipSize;

        internal static int Normalize(decimal input, int minimum, int maximum) =>
            (int)Math.Max(minimum, NearestChip(Math.Min(input, Math.Max(minimum, maximum))));

        internal static decimal NearestChip(decimal amount) =>
            Math.Round(amount / ChipSize, MidpointRounding.AwayFromZero) * ChipSize;
    }
}
