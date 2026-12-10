using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;

namespace Casino
{
    public enum TreasurePrizeKind
    {
        LegendaryCosmetic = 0, EpicCosmetic = 1, JincanRebate = 2, RareCosmetic = 3,
        LegendaryTableTheme = LegendaryCosmetic, EpicTableTheme = EpicCosmetic
    }

    public readonly struct TreasureOdds
    {
        public TreasurePrizeKind Kind { get; }
        public decimal Percent { get; }
        public int RebateJincan => 0;

        internal TreasureOdds(TreasurePrizeKind kind, int basisPoints)
        {
            Kind = kind;
            Percent = basisPoints / 100m;
        }
    }

    [DataContract]
    public struct TreasurePrize
    {
        [DataMember] public TreasurePrizeKind Kind { get; private set; }
        [DataMember] public string CosmeticId { get; private set; }
        [DataMember] public bool IsDuplicate { get; private set; }
        [DataMember] public bool IsHardPity { get; private set; }
        [DataMember] public bool IsEpicPity { get; private set; }
        [DataMember] public bool IsWishGuarantee { get; private set; }
        [DataMember] public int JincanReturned { get; private set; }
        [DataMember] public int StarlightGranted { get; private set; }
        public int DuplicateStarlight => IsDuplicate ? StarlightGranted - TreasureEngine.StarlightPerDraw : 0;

        internal TreasurePrize(TreasurePrizeKind kind, int jincanReturned = 0, string cosmeticId = null,
            int duplicateStarlight = 0, bool isHardPity = false, bool isEpicPity = false, bool isWishGuarantee = false)
        {
            Kind = kind;
            CosmeticId = cosmeticId;
            IsDuplicate = duplicateStarlight > 0;
            IsHardPity = isHardPity;
            IsEpicPity = isEpicPity;
            IsWishGuarantee = isWishGuarantee;
            JincanReturned = jincanReturned;
            StarlightGranted = TreasureEngine.StarlightPerDraw + duplicateStarlight;
        }

        internal bool IsValid() => Kind switch
        {
            TreasurePrizeKind.JincanRebate => CosmeticId == null && !IsDuplicate && JincanReturned > 0 &&
                StarlightGranted == TreasureEngine.StarlightPerDraw,
            TreasurePrizeKind.RareCosmetic or TreasurePrizeKind.EpicCosmetic or TreasurePrizeKind.LegendaryCosmetic =>
                !string.IsNullOrWhiteSpace(CosmeticId) && JincanReturned == 0 && StarlightGranted ==
                    TreasureEngine.StarlightPerDraw + (IsDuplicate ? TreasureEngine.DuplicateStarlightFor(
                        Kind == TreasurePrizeKind.RareCosmetic ? CosmeticRarity.Rare :
                        Kind == TreasurePrizeKind.EpicCosmetic ? CosmeticRarity.Epic : CosmeticRarity.Legendary) : 0),
            _ => false
        };
    }

    public sealed class TreasureDrawResult
    {
        public AccountResultCode Code { get; }
        public int JincanSpent { get; }
        public IReadOnlyList<TreasurePrize> Prizes { get; }
        public int JincanReturned => Prizes.Sum(prize => prize.JincanReturned);
        public int StarlightGranted => Prizes.Sum(prize => prize.StarlightGranted);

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
        public const int TenDrawCost = 2 * FiveDrawCost;
        public const int LegendaryPityLimit = 60;
        public const int EpicPityLimit = 10;
        public const int StarlightPerDraw = 2;
        public const int HistoryLimit = 50;

        // Kept for the pre-Phase 4 shop view. Cosmetic duplicates grant Starlight.
        public const int LegendaryDuplicateJincan = 0;
        public const int EpicDuplicateJincan = 0;

        private const int ProbabilityScale = 10_000;
        private const int BaseLegendary = 120;
        private const int BaseEpic = 800;
        private const int BaseRare = 2480;
        private const int BaseNonLegendary = ProbabilityScale - BaseLegendary;
        private const int FirstSoftPity = 45;
        private const int SoftPityStep = 620;

        public static IReadOnlyList<TreasureOdds> BaseOdds { get; } = Array.AsReadOnly(new[]
        {
            new TreasureOdds(TreasurePrizeKind.LegendaryCosmetic, BaseLegendary),
            new TreasureOdds(TreasurePrizeKind.EpicCosmetic, BaseEpic),
            new TreasureOdds(TreasurePrizeKind.RareCosmetic, BaseRare),
            new TreasureOdds(TreasurePrizeKind.JincanRebate, BaseNonLegendary - BaseEpic - BaseRare)
        });

        public static IReadOnlyList<CosmeticItem> LegendaryPool { get; } = Array.AsReadOnly(FindCosmetics(CosmeticRarity.Legendary));
        private static readonly CosmeticItem[] EpicPool = FindCosmetics(CosmeticRarity.Epic);
        private static readonly CosmeticItem[] RarePool = FindCosmetics(CosmeticRarity.Rare);

        public static decimal LegendaryProbability(int pullsSinceLegendary) =>
            LegendaryBasisPoints(pullsSinceLegendary) / (decimal)ProbabilityScale;

        public static int DuplicateStarlightFor(CosmeticRarity rarity) => rarity switch
        {
            CosmeticRarity.Common => 4,
            CosmeticRarity.Rare => 10,
            CosmeticRarity.Epic => 25,
            CosmeticRarity.Legendary => 80,
            _ => throw new ArgumentOutOfRangeException(nameof(rarity))
        };

        internal static int DrawCost(int count) => count switch
        {
            1 => SingleDrawCost,
            5 => FiveDrawCost,
            10 => TenDrawCost,
            _ => 0
        };

        internal static bool IsWishTarget(string id) => CosmeticCatalog.TryGet(id, out CosmeticItem item) &&
            item.Rarity == CosmeticRarity.Legendary && item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw);

        internal static TreasureDrawResult Draw(AccountData account, int count, Random random)
        {
            int cost = DrawCost(count);
            if (cost == 0)
                return new TreasureDrawResult(AccountResultCode.InvalidDrawCount);
            if (account.JincanBalance < cost)
                return new TreasureDrawResult(AccountResultCode.InsufficientJincan);

            var prizes = new TreasurePrize[count];
            for (int index = 0; index < prizes.Length; index++)
                prizes[index] = DrawOne(account, random);

            int jincanReturned = prizes.Sum(prize => prize.JincanReturned);
            int starlightGranted = prizes.Sum(prize => prize.StarlightGranted);
            if (account.JincanBalance - cost > long.MaxValue - jincanReturned ||
                account.Starlight > long.MaxValue - starlightGranted)
                return new TreasureDrawResult(AccountResultCode.BalanceOverflow);

            account.JincanBalance = account.JincanBalance - cost + jincanReturned;
            account.Starlight += starlightGranted;
            account.TreasureHistory.AddRange(prizes);
            if (account.TreasureHistory.Count > HistoryLimit)
                account.TreasureHistory.RemoveRange(0, account.TreasureHistory.Count - HistoryLimit);
            return new TreasureDrawResult(AccountResultCode.Success, cost, prizes);
        }

        private static TreasurePrize DrawOne(AccountData account, Random random)
        {
            int legendaryOdds = LegendaryBasisPoints(account.PityCounter);
            bool hardPity = legendaryOdds == ProbabilityScale;
            int roll = hardPity ? 0 : Next(random, ProbabilityScale);
            if (roll < legendaryOdds)
            {
                bool wishGuarantee = account.WishFatePoints == 1;
                CosmeticItem item = wishGuarantee
                    ? LegendaryPool.First(candidate => candidate.Id == account.WishTargetId)
                    : LegendaryPool[Next(random, LegendaryPool.Count)];
                account.PityCounter = 0;
                account.EpicPityCounter = 0;
                account.WishFatePoints = account.WishTargetId != null && item.Id != account.WishTargetId ? 1 : 0;
                return Award(account, item, TreasurePrizeKind.LegendaryCosmetic, hardPity, wishGuarantee: wishGuarantee);
            }

            account.PityCounter++;
            bool epicPity = account.EpicPityCounter == EpicPityLimit - 1;
            // Under soft pity, distribute the remaining probability in the original non-legendary ratio.
            // A second integer roll preserves that ratio exactly without rounding any tier boundaries.
            int nonLegendaryRoll = epicPity ? 0 :
                legendaryOdds == BaseLegendary ? roll - BaseLegendary : Next(random, BaseNonLegendary);
            if (nonLegendaryRoll < BaseEpic)
            {
                account.EpicPityCounter = 0;
                return Award(account, EpicPool[Next(random, EpicPool.Length)], TreasurePrizeKind.EpicCosmetic, epicPity: epicPity);
            }

            account.EpicPityCounter++;
            if (nonLegendaryRoll < BaseEpic + BaseRare)
                return Award(account, RarePool[Next(random, RarePool.Length)], TreasurePrizeKind.RareCosmetic);

            int rebateRoll = Next(random, 80);
            return new TreasurePrize(TreasurePrizeKind.JincanRebate, rebateRoll < 25 ? 5 : rebateRoll < 55 ? 10 : 20);
        }

        private static TreasurePrize Award(AccountData account, CosmeticItem item, TreasurePrizeKind kind,
            bool hardPity = false, bool epicPity = false, bool wishGuarantee = false)
        {
            int duplicateStarlight = account.OwnedCosmetics.Add(item.Id) ? 0 : DuplicateStarlightFor(item.Rarity);
            return new TreasurePrize(kind, cosmeticId: item.Id, duplicateStarlight: duplicateStarlight,
                isHardPity: hardPity, isEpicPity: epicPity, isWishGuarantee: wishGuarantee);
        }

        private static int LegendaryBasisPoints(int pullsSinceLegendary)
        {
            if (pullsSinceLegendary < 0)
                throw new ArgumentOutOfRangeException(nameof(pullsSinceLegendary));
            if (pullsSinceLegendary >= LegendaryPityLimit - 1)
                return ProbabilityScale;
            return BaseLegendary + Math.Max(0, pullsSinceLegendary + 2 - FirstSoftPity) * SoftPityStep;
        }

        private static int Next(Random random, int max) => random == null
            ? RandomNumberGenerator.GetInt32(max)
            : random.Next(max);

        private static CosmeticItem[] FindCosmetics(CosmeticRarity rarity) =>
            CosmeticCatalog.Items.Where(item => item.Rarity == rarity &&
                item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw)).ToArray();
    }
}
