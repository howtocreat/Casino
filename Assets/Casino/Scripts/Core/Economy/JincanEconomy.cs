using System;
using System.Collections.Generic;

namespace Casino
{
    public enum AccountResultCode
    {
        Success, InsufficientJincan, InvalidAmount, BalanceOverflow,
        UnknownPack, UnknownCosmetic, NotDirectSale, AlreadyOwned, NotOwned,
        UnknownHonor, HonorLocked, HonorAlreadyClaimed, InvalidDrawCount,
        InvalidWishTarget, NotStarlightRedeemable, InsufficientStarlight,
        UnknownProp, InvalidMilestoneId, MilestoneAlreadyRecorded
    }

    public readonly struct MilestoneResult
    {
        public AccountResultCode Code { get; }
        public int JincanGranted { get; }

        internal MilestoneResult(AccountResultCode code, int jincanGranted = 0)
        {
            Code = code;
            JincanGranted = jincanGranted;
        }
    }

    public readonly struct JincanExchangeResult
    {
        public AccountResultCode Code { get; }
        public long JincanSpent { get; }
        public decimal QmGranted { get; }
        public decimal QmBalanceAfter { get; }

        internal JincanExchangeResult(AccountResultCode code, decimal qmBalanceAfter, long jincanSpent = 0, decimal qmGranted = 0)
        {
            Code = code;
            JincanSpent = jincanSpent;
            QmGranted = qmGranted;
            QmBalanceAfter = qmBalanceAfter;
        }
    }

    public static class JincanExchange
    {
        public const int QmPerJincan = 10;

        public static JincanExchangeResult Evaluate(long jincanBalance, long jincanAmount, decimal qmBalance)
        {
            if (jincanAmount <= 0 || jincanBalance < 0 || qmBalance < 0)
                return new JincanExchangeResult(AccountResultCode.InvalidAmount, qmBalance);
            if (jincanAmount > jincanBalance)
                return new JincanExchangeResult(AccountResultCode.InsufficientJincan, qmBalance);

            decimal credit = jincanAmount * (decimal)QmPerJincan;
            try
            {
                decimal after = qmBalance + credit;
                if (after - credit == qmBalance)
                    return new JincanExchangeResult(AccountResultCode.Success, after, jincanAmount, credit);
            }
            catch (OverflowException)
            {
                // The session balance cannot represent the result.
            }
            return new JincanExchangeResult(AccountResultCode.BalanceOverflow, qmBalance);
        }
    }

    public sealed class JincanPack
    {
        public string Id { get; }
        public int BaseJincan { get; }
        public int BonusJincan { get; }
        public int TotalJincan => BaseJincan + BonusJincan;
        public decimal Usd { get; }
        public decimal ChargedUsd => 0.00m;

        internal JincanPack(int baseJincan, int bonusJincan, decimal usd)
        {
            Id = FormattableString.Invariant($"jincan-{baseJincan + bonusJincan}");
            BaseJincan = baseJincan;
            BonusJincan = bonusJincan;
            Usd = usd;
        }
    }

    public static class JincanShop
    {
        public static IReadOnlyList<JincanPack> Packs { get; } = Array.AsReadOnly(new[]
        {
            new JincanPack(60, 0, 0.99m),
            new JincanPack(170, 10, 2.99m),
            new JincanPack(290, 30, 4.99m),
            new JincanPack(600, 80, 9.99m),
            new JincanPack(1100, 180, 19.99m),
            new JincanPack(2680, 600, 49.99m),
            new JincanPack(4880, 1600, 99.99m)
        });
    }

    public static class HonorJincanRewards
    {
        public static int AmountFor(AchievementTier tier) => tier switch
        {
            AchievementTier.BronzeJade => 10,
            AchievementTier.SilverScholar => 25,
            AchievementTier.GildedMaster => 60,
            AchievementTier.ObsidianLegend => 150,
            _ => throw new ArgumentOutOfRangeException(nameof(tier))
        };
    }
}
