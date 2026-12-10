using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Casino
{
    public sealed class AccountLedger
    {
        public const string DefaultFileName = "account.json";
        public const int SoloSettlementsPerReward = 20;
        public const int LanHandsPerReward = 5;
        public const int SettlementMilestoneJincan = 5;
        public const int LanChampionJincan = 15;

        private readonly AccountFile file;
        private static readonly Dictionary<string, AchievementDefinition> HonorsById =
            AchievementTracker.Catalog.ToDictionary(definition => definition.Id, StringComparer.Ordinal);

        public string FilePath { get; }

        public AccountLedger(string saveDirectory)
        {
            if (string.IsNullOrWhiteSpace(saveDirectory))
                throw new ArgumentException("An account save directory is required.", nameof(saveDirectory));
            FilePath = Path.GetFullPath(Path.Combine(saveDirectory, DefaultFileName));
            file = new AccountFile(FilePath);
        }

        public AccountAssets Read() => file.WithLock(() =>
        {
            AccountData data = file.Load(out AccountLoadSource source);
            return new AccountAssets(data, source);
        });

        public JincanExchangeResult Exchange(long jincanAmount, decimal qmBalance) => Mutate(account =>
        {
            JincanExchangeResult result = JincanExchange.Evaluate(account.JincanBalance, jincanAmount, qmBalance);
            if (result.Code == AccountResultCode.Success)
                account.JincanBalance -= result.JincanSpent;
            return (result.Code == AccountResultCode.Success, result);
        });

        public AccountResultCode SimulateRecharge(string packId)
        {
            JincanPack pack = JincanShop.Packs.FirstOrDefault(item => item.Id == packId);
            return pack == null ? AccountResultCode.UnknownPack
                : Apply(account => Credit(account, pack.TotalJincan));
        }

        public AccountResultCode BuyCosmetic(string cosmeticId) => Apply(account =>
        {
            if (!CosmeticCatalog.TryGet(cosmeticId, out CosmeticItem item))
                return AccountResultCode.UnknownCosmetic;
            return Purchase(account, account.OwnedCosmetics, item.Id,
                item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale) ? item.JincanPrice : null);
        });

        public AccountResultCode BuyProp(string propId) => Apply(account =>
            CosmeticCatalog.TryGetProp(propId, out InteractionProp prop)
                ? Purchase(account, account.OwnedProps, prop.Id, prop.JincanPrice)
                : AccountResultCode.UnknownProp);

        public bool OwnsProp(string propId) => Read().OwnedProps.Contains(propId, StringComparer.Ordinal);

        internal AccountResultCode PayForPartyProp(PartyProp value, int count, bool refund = false)
        {
            PartySocial.PropOption prop = PartySocial.LocalPaidProp((int)value);
            if (prop == null || !prop.SingleUse || (count != 1 && count != 10))
                return AccountResultCode.UnknownProp;
            int cost = prop.Price * count;
            return Apply(account =>
            {
                if (refund)
                    return Credit(account, cost);
                if (account.JincanBalance < cost)
                    return AccountResultCode.InsufficientJincan;
                account.JincanBalance -= cost;
                return AccountResultCode.Success;
            });
        }

        public AccountResultCode EquipCosmetic(string cosmeticId) => Mutate(account =>
        {
            if (!CosmeticCatalog.TryGet(cosmeticId, out CosmeticItem item))
                return (false, AccountResultCode.UnknownCosmetic);
            if (!account.OwnedCosmetics.Contains(item.Id))
                return (false, AccountResultCode.NotOwned);

            string slot = item.Category.ToString();
            bool changed = account.Equipped[slot] != item.Id;
            account.Equipped[slot] = item.Id;
            return (changed, AccountResultCode.Success);
        });

        public AccountResultCode ClaimHonorReward(AchievementTracker tracker, string honorId)
        {
            if (tracker == null)
                throw new ArgumentNullException(nameof(tracker));
            if (!HonorsById.ContainsKey(honorId ?? string.Empty))
                return AccountResultCode.UnknownHonor;
            if (!tracker.IsUnlocked(honorId))
                return AccountResultCode.HonorLocked;
            return SettleHonorRewards(new[] { honorId });
        }

        public TreasureDrawResult DrawTreasure(int count, Random random = null)
        {
            if (TreasureEngine.DrawCost(count) == 0)
                return new TreasureDrawResult(AccountResultCode.InvalidDrawCount);

            return Mutate(account =>
            {
                TreasureDrawResult result = TreasureEngine.Draw(account, count, random);
                return (result.Code == AccountResultCode.Success, result);
            });
        }

        public AccountResultCode SetWishTarget(string cosmeticId) => Mutate(account =>
        {
            string target = string.IsNullOrEmpty(cosmeticId) ? null : cosmeticId;
            if (target != null && !TreasureEngine.IsWishTarget(target))
                return (false, AccountResultCode.InvalidWishTarget);
            if (target == account.WishTargetId)
                return (false, AccountResultCode.Success);
            account.WishTargetId = target;
            account.WishFatePoints = 0;
            return (true, AccountResultCode.Success);
        });

        public AccountResultCode RedeemStarlight(string cosmeticId) => Apply(account =>
        {
            if (!CosmeticCatalog.TryGet(cosmeticId, out CosmeticItem item))
                return AccountResultCode.UnknownCosmetic;
            if (!item.StarlightPrice.HasValue)
                return AccountResultCode.NotStarlightRedeemable;
            if (account.OwnedCosmetics.Contains(item.Id))
                return AccountResultCode.AlreadyOwned;
            if (account.Starlight < item.StarlightPrice.Value)
                return AccountResultCode.InsufficientStarlight;

            account.Starlight -= item.StarlightPrice.Value;
            account.OwnedCosmetics.Add(item.Id);
            return AccountResultCode.Success;
        });

        // Use the same stable event ID for every retry. LAN hand IDs must include the match identity.
        public MilestoneResult RecordSoloSettlement(string settlementId) => RecordMilestone(settlementId,
            account => account.SoloSettlementReceipts, SoloSettlementsPerReward, SettlementMilestoneJincan);

        public MilestoneResult RecordLanHandCompleted(string handId) => RecordMilestone(handId,
            account => account.LanHandReceipts, LanHandsPerReward, SettlementMilestoneJincan);

        public MilestoneResult RecordLanChampion(string matchId) => RecordMilestone(matchId,
            account => account.LanChampionReceipts, 1, LanChampionJincan);

        private MilestoneResult RecordMilestone(string id, Func<AccountData, HashSet<string>> selectReceipts,
            int interval, int reward)
        {
            if (string.IsNullOrWhiteSpace(id))
                return new MilestoneResult(AccountResultCode.InvalidMilestoneId);
            return Mutate(account =>
            {
                HashSet<string> receipts = selectReceipts(account);
                if (!receipts.Add(id))
                    return (false, new MilestoneResult(AccountResultCode.MilestoneAlreadyRecorded));
                int amount = receipts.Count % interval == 0 ? reward : 0;
                AccountResultCode code = Credit(account, amount);
                return (code == AccountResultCode.Success, new MilestoneResult(code,
                    code == AccountResultCode.Success ? amount : 0));
            });
        }

        internal AccountResultCode SettleHonorRewards(IEnumerable<string> unlockedIds) => Apply(account =>
        {
            long total = 0;
            foreach (string id in unlockedIds)
            {
                if (account.ClaimedHonorRewards.Add(id))
                    total += HonorJincanRewards.AmountFor(HonorsById[id].Tier);
            }
            return total == 0 ? AccountResultCode.HonorAlreadyClaimed : Credit(account, total);
        });

        private AccountResultCode Apply(Func<AccountData, AccountResultCode> apply) => Mutate(account =>
        {
            AccountResultCode code = apply(account);
            return (code == AccountResultCode.Success, code);
        });

        private T Mutate<T>(Func<AccountData, (bool Changed, T Result)> mutate) => file.WithLock(() =>
        {
            AccountData account = file.Load(out AccountLoadSource source);
            if (source == AccountLoadSource.Corrupt)
                throw new InvalidDataException("Casino account.json and any backup could not be loaded.");
            var (changed, result) = mutate(account);
            if (changed)
                file.Save(account, source);
            return result;
        });

        private static AccountResultCode Credit(AccountData account, long amount)
        {
            if (account.JincanBalance > long.MaxValue - amount)
                return AccountResultCode.BalanceOverflow;
            account.JincanBalance += amount;
            return AccountResultCode.Success;
        }

        private static AccountResultCode Purchase(AccountData account, HashSet<string> ownership, string id, long? price)
        {
            if (ownership.Contains(id))
                return AccountResultCode.AlreadyOwned;
            if (!price.HasValue)
                return AccountResultCode.NotDirectSale;
            if (account.JincanBalance < price.Value)
                return AccountResultCode.InsufficientJincan;

            account.JincanBalance -= price.Value;
            ownership.Add(id);
            return AccountResultCode.Success;
        }
    }
}
