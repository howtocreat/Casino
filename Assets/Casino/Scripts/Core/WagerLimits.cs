using System;

namespace Casino
{
    internal static class WagerLimits
    {
        internal const int ChipSize = 10;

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
