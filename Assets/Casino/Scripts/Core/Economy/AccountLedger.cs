using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Casino
{
    public sealed class AccountLedger
    {
        public const string DefaultFileName = "account.json";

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
            if (account.OwnedCosmetics.Contains(item.Id))
                return AccountResultCode.AlreadyOwned;
            if (!item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale) || !item.JincanPrice.HasValue)
                return AccountResultCode.NotDirectSale;
            if (account.JincanBalance < item.JincanPrice.Value)
                return AccountResultCode.InsufficientJincan;

            account.JincanBalance -= item.JincanPrice.Value;
            account.OwnedCosmetics.Add(item.Id);
            return AccountResultCode.Success;
        });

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
            if (count != 1 && count != 5)
                return new TreasureDrawResult(AccountResultCode.InvalidDrawCount);

            return Mutate(account =>
            {
                TreasureDrawResult result = TreasureEngine.Draw(account, count, random);
                return (result.Code == AccountResultCode.Success, result);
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
    }
}
