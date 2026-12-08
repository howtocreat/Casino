using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace Casino
{
    public enum TreasurePrizeKind { LegendaryTableTheme, EpicTableTheme, JincanRebate }

    public readonly struct TreasureOdds
    {
        public TreasurePrizeKind Kind { get; }
        public int Percent { get; }
        public int RebateJincan { get; }

        internal TreasureOdds(TreasurePrizeKind kind, int percent, int rebateJincan = 0)
        {
            Kind = kind;
            Percent = percent;
            RebateJincan = rebateJincan;
        }
    }

    public readonly struct TreasurePrize
    {
        public TreasurePrizeKind Kind { get; }
        public string CosmeticId { get; }
        public bool IsDuplicate { get; }
        public bool IsHardPity { get; }
        public int JincanReturned { get; }

        internal TreasurePrize(TreasurePrizeKind kind, int jincanReturned, string cosmeticId = null,
            bool isDuplicate = false, bool isHardPity = false)
        {
            Kind = kind;
            CosmeticId = cosmeticId;
            IsDuplicate = isDuplicate;
            IsHardPity = isHardPity;
            JincanReturned = jincanReturned;
        }
    }

    public sealed class TreasureDrawResult
    {
        public AccountResultCode Code { get; }
        public int JincanSpent { get; }
        public IReadOnlyList<TreasurePrize> Prizes { get; }
        public int JincanReturned => Prizes.Sum(prize => prize.JincanReturned);

        internal TreasureDrawResult(AccountResultCode code, int jincanSpent = 0, TreasurePrize[] prizes = null)
        {
            Code = code;
            JincanSpent = jincanSpent;
            Prizes = prizes == null ? Array.Empty<TreasurePrize>() : Array.AsReadOnly(prizes);
        }
    }

    public static class TreasureEngine
    {
        public const int SingleDrawCost = 60;
        public const int FiveDrawCost = 270;
        public const int LegendaryPityLimit = 10;
        public const int LegendaryDuplicateJincan = 120;
        public const int EpicDuplicateJincan = 45;

        public static IReadOnlyList<TreasureOdds> BaseOdds { get; } = Array.AsReadOnly(new[]
        {
            new TreasureOdds(TreasurePrizeKind.LegendaryTableTheme, 5),
            new TreasureOdds(TreasurePrizeKind.EpicTableTheme, 15),
            new TreasureOdds(TreasurePrizeKind.JincanRebate, 25, 5),
            new TreasureOdds(TreasurePrizeKind.JincanRebate, 30, 10),
            new TreasureOdds(TreasurePrizeKind.JincanRebate, 25, 20)
        });

        private static readonly CosmeticItem[] LegendaryThemes = FindThemes(CosmeticRarity.Legendary);
        private static readonly CosmeticItem[] EpicThemes = FindThemes(CosmeticRarity.Epic);

        internal static TreasureDrawResult Draw(AccountData account, int count, Random random)
        {
            int cost = count == 1 ? SingleDrawCost : count == 5 ? FiveDrawCost : 0;
            if (cost == 0)
                return new TreasureDrawResult(AccountResultCode.InvalidDrawCount);
            if (account.JincanBalance < cost)
                return new TreasureDrawResult(AccountResultCode.InsufficientJincan);

            account.JincanBalance -= cost;
            var prizes = new TreasurePrize[count];
            for (int index = 0; index < prizes.Length; index++)
                prizes[index] = DrawOne(account, random);

            int totalReturned = prizes.Sum(prize => prize.JincanReturned);
            if (account.JincanBalance > long.MaxValue - totalReturned)
                return new TreasureDrawResult(AccountResultCode.BalanceOverflow);

            account.JincanBalance += totalReturned;
            return new TreasureDrawResult(AccountResultCode.Success, cost, prizes);
        }

        private static TreasurePrize DrawOne(AccountData account, Random random)
        {
            bool forced = account.PityCounter == LegendaryPityLimit - 1;
            TreasureOdds odds = forced ? BaseOdds[0] : OddsForRoll(Next(random, 100));
            bool legendary = odds.Kind == TreasurePrizeKind.LegendaryTableTheme;
            account.PityCounter = legendary ? 0 : account.PityCounter + 1;

            if (odds.Kind == TreasurePrizeKind.JincanRebate)
                return new TreasurePrize(odds.Kind, odds.RebateJincan);

            CosmeticItem[] pool = legendary ? LegendaryThemes : EpicThemes;
            if (legendary)
            {
                CosmeticItem[] unowned = pool.Where(item => !account.OwnedCosmetics.Contains(item.Id)).ToArray();
                if (unowned.Length > 0)
                    pool = unowned;
            }
            string id = pool[Next(random, pool.Length)].Id;
            bool duplicate = !account.OwnedCosmetics.Add(id);
            int duplicateJincan = legendary ? LegendaryDuplicateJincan : EpicDuplicateJincan;
            return new TreasurePrize(odds.Kind, duplicate ? duplicateJincan : 0, id, duplicate, forced);
        }

        private static TreasureOdds OddsForRoll(int roll)
        {
            foreach (TreasureOdds odds in BaseOdds)
            {
                if (roll < odds.Percent)
                    return odds;
                roll -= odds.Percent;
            }
            throw new ArgumentOutOfRangeException(nameof(roll));
        }

        private static int Next(Random random, int max) => random == null
            ? RandomNumberGenerator.GetInt32(max)
            : random.Next(max);

        private static CosmeticItem[] FindThemes(CosmeticRarity rarity) =>
            CosmeticCatalog.Items.Where(item => item.Category == CosmeticCategory.TableTheme &&
                item.Rarity == rarity && item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw)).ToArray();
    }
}
