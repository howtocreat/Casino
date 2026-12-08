using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Casino;

internal static partial class RuleTests
{
    private static void TestAccountPersistence() => WithAccount((directory, ledger) =>
    {
        AccountAssets fresh = ledger.Read();
        Require(fresh.LoadSource == AccountLoadSource.NewAccount && fresh.JincanBalance == 0 &&
            fresh.PityCounter == 0 && fresh.ClaimedHonorRewards.Count == 0 && !File.Exists(ledger.FilePath),
            "A fresh account should read as an empty permanent ledger without creating a save.");
        Require(fresh.Equipped.Count == 7 &&
            fresh.Equipped.All(entry => entry.Value == CosmeticCatalog.GetDefault(entry.Key).Id) &&
            fresh.OwnedCosmetics.ToHashSet().SetEquals(CosmeticCatalog.Items
                .Where(item => item.Acquisition == CosmeticAcquisition.Free).Select(item => item.Id)),
            "Every free cosmetic must be owned and all seven slots must default correctly.");

        Require(ledger.SimulateRecharge("jincan-320") == AccountResultCode.Success &&
            ledger.BuyCosmetic("card-back-lotus") == AccountResultCode.Success &&
            ledger.EquipCosmetic("card-back-lotus") == AccountResultCode.Success &&
            ledger.DrawTreasure(1, new ScriptedRandom(99)).Code == AccountResultCode.Success,
            "Could not create an account with paid assets and pity.");
        var tracker = new AchievementTracker(directory);
        tracker.RecordGiftOrStore();
        long reward = HonorJincanRewards.AmountFor(tracker.GetStatus("cc_gift_or_store").Definition.Tier);
        AccountAssets restored = new AccountLedger(directory).Read();
        Require(restored.LoadSource == AccountLoadSource.Primary && restored.JincanBalance == 200 + reward &&
            restored.PityCounter == 1 && restored.OwnedCosmetics.Contains("card-back-lotus") &&
            restored.Equipped[CosmeticCategory.CardBack] == "card-back-lotus" &&
            restored.ClaimedHonorRewards.Contains("cc_gift_or_store") && !fresh.OwnedCosmetics.Contains("card-back-lotus"),
            "Account assets or honor receipts did not round-trip independently of any session.");

        string primary = File.ReadAllText(ledger.FilePath);
        string backupPath = ledger.FilePath + ".bak";
        string backup = File.ReadAllText(backupPath);
        foreach (string damaged in new[] { "{", "[]", "{}", primary + " null", primary.Replace("\"PityCounter\":1", "\"PityCounter\":10") })
        {
            File.WriteAllText(ledger.FilePath, damaged);
            AccountAssets recovered = ledger.Read();
            Require(recovered.LoadSource == AccountLoadSource.Backup && recovered.JincanBalance == 200 &&
                recovered.Equipped[CosmeticCategory.CardBack] == "card-back-lotus" && recovered.PityCounter == 1 &&
                File.ReadAllText(ledger.FilePath) == damaged,
                $"Corrupt primary save was not recovered. Input: {damaged}; source: {recovered.LoadSource}; balance: {recovered.JincanBalance}.");
        }

        Require(ledger.SimulateRecharge("jincan-60") == AccountResultCode.Success &&
            ledger.Read().JincanBalance == 260 && File.ReadAllText(backupPath) == backup,
            "Recovery should keep the good backup when replacing a corrupt primary.");
        string valid = File.ReadAllText(ledger.FilePath);
        File.WriteAllText(ledger.FilePath, valid.Replace("\"SchemaVersion\":1", "\"SchemaVersion\":2"));
        ExpectAccountException<NotSupportedException>(() => ledger.Read());
        ExpectAccountException<NotSupportedException>(() => ledger.SimulateRecharge("jincan-60"));
        Require(File.ReadAllText(backupPath) == backup, "An unsupported schema must leave the backup untouched.");

        File.WriteAllText(ledger.FilePath, "truncated");
        File.WriteAllText(backupPath, "also corrupt");
        Require(ledger.Read().LoadSource == AccountLoadSource.Corrupt && ledger.Read().Equipped.Count == 7,
            "Unrecoverable corruption must be detectable while still returning display defaults.");
        ExpectAccountException<InvalidDataException>(() => ledger.SimulateRecharge("jincan-60"));
        Require(File.ReadAllText(ledger.FilePath) == "truncated" && File.ReadAllText(backupPath) == "also corrupt",
            "Unrecoverable account data must remain available for manual recovery.");
    });

    private static void TestJincanExchangeAndShop() => WithAccount((directory, ledger) =>
    {
        Require(JincanShop.Packs.Select(pack => pack.TotalJincan).SequenceEqual(new[] { 60, 180, 320, 680, 1280, 3280, 6480 }) &&
            JincanShop.Packs.Select(pack => pack.Id).Distinct().Count() == 7 &&
            JincanShop.Packs.All(pack => pack.BaseJincan > 0 && pack.BonusJincan >= 0 && pack.Usd > 0 && pack.ChargedUsd == 0),
            "Shop packs must advertise seven virtual-only credit amounts and charge USD 0.00.");
        Require(ledger.SimulateRecharge("qm-100") == AccountResultCode.UnknownPack &&
            ledger.SimulateRecharge("jincan-60") == AccountResultCode.Success,
            "Only JinCan packs should be recognized by the new checkout.");

        string original = File.ReadAllText(ledger.FilePath);
        Require(ledger.Exchange(61, 10000m).Code == AccountResultCode.InsufficientJincan &&
            ledger.Exchange(0, 10000m).Code == AccountResultCode.InvalidAmount &&
            ledger.Exchange(-1, 10000m).Code == AccountResultCode.InvalidAmount &&
            ledger.Exchange(1, -1m).Code == AccountResultCode.InvalidAmount &&
            ledger.Exchange(1, decimal.MaxValue).Code == AccountResultCode.BalanceOverflow &&
            ledger.Exchange(1, 7922816251426433759354395023.9m).Code == AccountResultCode.BalanceOverflow &&
            File.ReadAllText(ledger.FilePath) == original && !File.Exists(ledger.FilePath + ".bak"),
            "Rejected exchanges must not write the ledger or round away QM balance.");

        JincanExchangeResult preview = JincanExchange.Evaluate(60, 17, 10000.75m);
        JincanExchangeResult actual = ledger.Exchange(17, 10000.75m);
        Require(JincanExchange.QmPerJincan == 10 && preview.Code == AccountResultCode.Success &&
            actual.Code == preview.Code && actual.JincanSpent == 17 && actual.QmGranted == 170 &&
            actual.QmBalanceAfter == preview.QmBalanceAfter && actual.QmBalanceAfter == 10170.75m &&
            new AccountLedger(directory).Read().JincanBalance == 43,
            "A valid exchange must consume permanent JinCan at 1:10 and return the exact session QM balance.");
        Require(ledger.Exchange(43, 10000m).Code == AccountResultCode.Success && ledger.Read().JincanBalance == 0,
            "Exchanging the entire JinCan balance after a new 10,000 QM session must succeed.");

        WriteAccountBalance(ledger, long.MaxValue);
        Require(ledger.SimulateRecharge("jincan-60") == AccountResultCode.BalanceOverflow &&
            ledger.Read().JincanBalance == long.MaxValue, "Simulated checkout must reject overflow.");
        actual = ledger.Exchange(long.MaxValue, 0m);
        Require(actual.Code == AccountResultCode.Success && actual.QmGranted == long.MaxValue * 10m &&
            ledger.Read().JincanBalance == 0, "The full JinCan range must exchange without narrow intermediate arithmetic.");
    });

    private static void TestCosmeticCatalog() => WithAccount((directory, ledger) =>
    {
        Require(CosmeticCatalog.Items.Count == 25 && CosmeticCatalog.Items.Select(item => item.Id).Distinct().Count() == 25 &&
            CosmeticCatalog.Items.All(item => !string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Description)),
            "Cosmetic items require unique IDs, Chinese names and descriptions.");
        Require(CosmeticCatalog.Items.Where(item => item.Category == CosmeticCategory.CardBack)
            .Select(item => item.JincanPrice).SequenceEqual(new long?[] { 0, 80, 160, 240 }) &&
            CosmeticCatalog.TryGet("table-jade-teahouse", out CosmeticItem jade) && jade.Rarity == CosmeticRarity.Epic &&
            jade.Acquisition == (CosmeticAcquisition.DirectSale | CosmeticAcquisition.TreasureDraw) &&
            CosmeticCatalog.Items.Count(item => item.Category == CosmeticCategory.TableTheme && item.Rarity == CosmeticRarity.Legendary &&
                item.Acquisition == CosmeticAcquisition.TreasureDraw && item.JincanPrice == null) == 3,
            "Table rarity, acquisition flags or card back price metadata differs from the catalog.");

        Require(ledger.BuyCosmetic("card-back-lotus") == AccountResultCode.InsufficientJincan &&
            ledger.EquipCosmetic("card-back-lotus") == AccountResultCode.NotOwned &&
            ledger.BuyCosmetic("table-golden-banquet") == AccountResultCode.NotDirectSale &&
            ledger.BuyCosmetic("card-back-crimson") == AccountResultCode.AlreadyOwned &&
            ledger.BuyCosmetic("unknown") == AccountResultCode.UnknownCosmetic &&
            ledger.EquipCosmetic(null) == AccountResultCode.UnknownCosmetic && !File.Exists(ledger.FilePath),
            "Cosmetic ownership and eligibility must be validated before committing.");
        ledger.SimulateRecharge("jincan-320");
        Require(ledger.BuyCosmetic("card-back-lotus") == AccountResultCode.Success &&
            ledger.BuyCosmetic("card-back-lotus") == AccountResultCode.AlreadyOwned &&
            ledger.Read().JincanBalance == 240 &&
            ledger.Read().Equipped[CosmeticCategory.CardBack] == "card-back-crimson",
            "Purchasing should debit once and leave the active loadout intact.");
        Require(ledger.EquipCosmetic("card-back-lotus") == AccountResultCode.Success &&
            ledger.BuyCosmetic("table-jade-teahouse") == AccountResultCode.Success &&
            ledger.EquipCosmetic("table-jade-teahouse") == AccountResultCode.Success, "Owned items should be equippable.");
        AccountAssets loadout = ledger.Read();
        Require(loadout.JincanBalance == 0 && loadout.Equipped[CosmeticCategory.TableTheme] == "table-jade-teahouse" &&
            loadout.Equipped[CosmeticCategory.CardBack] == "card-back-lotus" &&
            loadout.Equipped[CosmeticCategory.BgmTrack] == "bgm-lisboa", "Equipping must only affect the item's slot.");
    });

    private static void TestHonorJincanRewards() => WithAccount((directory, ledger) =>
    {
        var solo = new AchievementTracker(directory);
        var store = new PartyProfileStore(Path.Combine(directory, "Multiplayer"));
        AchievementTracker party = store.Honors(1);
        (PartyHonor Honor, int Value, int Reward)[] awards =
        {
            (PartyHonor.FirstMatch, 1, 10), (PartyHonor.Flowers, 10, 25),
            (PartyHonor.TournamentChampion, 1, 60), (PartyHonor.FullTableChampion, 1, 150)
        };
        Require(ledger.ClaimHonorReward(solo, "bogus") == AccountResultCode.UnknownHonor &&
            ledger.ClaimHonorReward(party, "lan_Flowers") == AccountResultCode.HonorLocked,
            "Locked or unknown honors must be rejected before credit.");
        party.RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.Flowers, Value = 9 });
        Require(ledger.Read().JincanBalance == 0, "Progress short of unlock must not award currency.");

        long total = 0;
        foreach (var (honor, value, reward) in awards)
        {
            party.RecordPartyHonor(new PartyHonorProgress { Honor = honor, Value = value });
            total += reward;
            Require(ledger.Read().JincanBalance == total &&
                ledger.ClaimHonorReward(party, "lan_" + honor) == AccountResultCode.HonorAlreadyClaimed,
                "Unlock should immediately award its tier exactly once.");
        }

        solo.RecordGiftOrStore();
        total += HonorJincanRewards.AmountFor(solo.GetStatus("cc_gift_or_store").Definition.Tier);
        Require(ledger.Read().JincanBalance == total && ledger.Read().ClaimedHonorRewards.Count == 5,
            "Solo and LAN unlocks should share the permanent ledger.");
        solo.ResetAll();
        store.ResetAllHonors();
        solo.RecordGiftOrStore();
        store.Honors(2).RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.FirstMatch, Value = 1 });
        store.Honors(1).RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.FullTableChampion, Value = 1 });
        Require(ledger.Read().JincanBalance == total && ledger.Read().ClaimedHonorRewards.Count == 5,
            "Reset/reunlock, another LAN slot and reload must preserve permanent receipts.");

        WriteAccountBalance(ledger, long.MaxValue);
        party = store.Honors(1);
        party.RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.FirstPot, Value = 1 });
        Require(ledger.ClaimHonorReward(party, "lan_FirstPot") == AccountResultCode.BalanceOverflow &&
            !ledger.Read().ClaimedHonorRewards.Contains("lan_FirstPot"), "Failed reward must not be marked claimed.");
        ledger.Exchange(20, 10000m);
        Require(store.Honors(1).IsUnlocked("lan_FirstPot") && ledger.Read().JincanBalance == long.MaxValue - 10 &&
            ledger.Read().ClaimedHonorRewards.Contains("lan_FirstPot"),
            "A loaded honor must retry an uncredited reward without losing progress.");
    });

    private static void TestTreasureOdds() => WithAccount((directory, ledger) =>
    {
        Require(TreasureEngine.BaseOdds.Select(odds => odds.Percent).SequenceEqual(new[] { 5, 15, 25, 30, 25 }) &&
            TreasureEngine.BaseOdds.Sum(odds => odds.Percent) == 100, "The base probability distribution must be public and total 100%.");
        ledger.SimulateRecharge("jincan-6480");

        foreach (int roll in new[] { 0, 4 })
        {
            TreasurePrize prize = ledger.DrawTreasure(1, new ScriptedRandom(roll, 0)).Prizes.Single();
            Require(prize.Kind == TreasurePrizeKind.LegendaryTableTheme && !prize.IsDuplicate && !prize.IsHardPity,
                "Base legendary range or preferential selection is incorrect.");
        }
        TreasurePrize epic = ledger.DrawTreasure(1, new ScriptedRandom(5, 0)).Prizes.Single();
        TreasurePrize epicDuplicate = ledger.DrawTreasure(1, new ScriptedRandom(19, 0)).Prizes.Single();
        Require(epic.Kind == TreasurePrizeKind.EpicTableTheme && epic.CosmeticId == "table-jade-teahouse" &&
            !epic.IsDuplicate && epic.JincanReturned == 0 && epicDuplicate.IsDuplicate && epicDuplicate.JincanReturned == 45,
            "Epic rolls must award the theme or refund 45 JinCan if already owned.");

        foreach (var (roll, amount) in new[] { (20, 5), (44, 5), (45, 10), (74, 10), (75, 20), (99, 20) })
        {
            TreasurePrize prize = ledger.DrawTreasure(1, new ScriptedRandom(roll)).Prizes.Single();
            Require(prize.Kind == TreasurePrizeKind.JincanRebate && prize.JincanReturned == amount &&
                prize.CosmeticId == null && !prize.IsDuplicate, "Published rebate boundaries must match the awarded amount.");
        }

        ledger.DrawTreasure(1, new ScriptedRandom(0, 0));
        long before = ledger.Read().JincanBalance;
        TreasurePrize duplicate = ledger.DrawTreasure(1, new ScriptedRandom(0, 2)).Prizes.Single();
        Require(duplicate.IsDuplicate && duplicate.JincanReturned == 120 && ledger.Read().JincanBalance == before - 60 + 120 &&
            ledger.Read().PityCounter == 0, "Legendary duplicates must refund 120 and reset pity.");
    });

    private static void TestTreasurePity() => WithAccount((directory, ledger) =>
    {
        ledger.SimulateRecharge("jincan-3280");
        TreasurePrize baseLegendary = ledger.DrawTreasure(1, new ScriptedRandom(0, 2)).Prizes.Single();
        for (int index = 0; index < 9; index++)
        {
            TreasurePrize prize = ledger.DrawTreasure(1, new ScriptedRandom(99)).Prizes.Single();
            Require(!prize.IsHardPity && ledger.Read().PityCounter == index + 1, "Hard pity must not fire before the tenth pull.");
        }
        var reloaded = new AccountLedger(directory);
        TreasureDrawResult batch = reloaded.DrawTreasure(5, new ScriptedRandom(1, 0, 0, 0, 1, 5, 0, 20));
        Require(batch.Code == AccountResultCode.Success && batch.Prizes[0].IsHardPity &&
            batch.Prizes[0].CosmeticId == "table-glass-ocean" && batch.Prizes[0].CosmeticId != baseLegendary.CosmeticId &&
            batch.Prizes[1].CosmeticId == "table-golden-banquet" && !batch.Prizes[1].IsDuplicate &&
            batch.Prizes[2].IsDuplicate && batch.Prizes[2].JincanReturned == 120 &&
            reloaded.Read().PityCounter == 2 &&
            CosmeticCatalog.Items.Where(item => item.Rarity == CosmeticRarity.Legendary)
                .All(item => reloaded.Read().OwnedCosmetics.Contains(item.Id)),
            "Pity must survive reload, work inside a five-pull and prefer each remaining legendary before duplicates.");
    });

    private static void TestTreasureAtomicity() => WithAccount((directory, ledger) =>
    {
        Require(ledger.DrawTreasure(1, new ScriptedRandom()).Code == AccountResultCode.InsufficientJincan &&
            ledger.DrawTreasure(-1, new ScriptedRandom()).Code == AccountResultCode.InvalidDrawCount &&
            ledger.DrawTreasure(2, new ScriptedRandom()).Code == AccountResultCode.InvalidDrawCount && !File.Exists(ledger.FilePath),
            "Invalid and unaffordable pulls must neither consume RNG nor initialize the ledger.");
        ledger.SimulateRecharge("jincan-320");
        TreasureDrawResult single = ledger.DrawTreasure(1, new ScriptedRandom(99));
        Require(single.Code == AccountResultCode.Success && single.JincanSpent == 60 && single.JincanReturned == 20 &&
            ledger.Read().JincanBalance == 280, "Single pull currency did not conserve.");
        TreasureDrawResult batch = ledger.DrawTreasure(5, new ScriptedRandom(20, 45, 99, 5, 0, 5, 0));
        Require(batch.Code == AccountResultCode.Success && batch.JincanSpent == 270 && batch.Prizes.Count == 5 &&
            batch.JincanReturned == 80 && ledger.Read().JincanBalance == 280 - 270 + batch.JincanReturned,
            "Five-pull fee, duplicate refund and rebates should commit together.");
        string primary = File.ReadAllText(ledger.FilePath);
        Require(ledger.DrawTreasure(5, new ScriptedRandom()).Code == AccountResultCode.InsufficientJincan &&
            File.ReadAllText(ledger.FilePath) == primary, "Five-pull requires gross cost before rebates.");

        WriteAccountBalance(ledger, long.MaxValue);
        TreasureDrawResult overflow = ledger.DrawTreasure(5, new ScriptedRandom(0, 0, 0, 0, 0, 0, 0, 0, 0, 1));
        Require(overflow.Code == AccountResultCode.Success && overflow.JincanReturned == 240 &&
            ledger.Read().JincanBalance == long.MaxValue - 30, "A batch with refunds within capacity should still commit.");
        WriteAccountBalance(ledger, long.MaxValue);
        primary = File.ReadAllText(ledger.FilePath);
        string backup = File.ReadAllText(ledger.FilePath + ".bak");
        overflow = ledger.DrawTreasure(5, new ScriptedRandom(0, 0, 0, 0, 0, 0, 0, 0, 0, 1));
        Require(overflow.Code == AccountResultCode.BalanceOverflow && overflow.Prizes.Count == 0 && overflow.JincanSpent == 0 &&
            File.ReadAllText(ledger.FilePath) == primary && File.ReadAllText(ledger.FilePath + ".bak") == backup,
            "Overflow on the final total must discard the complete operation.");
        ExpectAccountException<InvalidOperationException>(() => ledger.DrawTreasure(5, new ScriptedRandom(99)));
        Require(File.ReadAllText(ledger.FilePath) == primary, "An exception partway through a batch must not persist debits, pity or prizes.");

        File.Delete(ledger.FilePath + ".bak");
        Directory.CreateDirectory(ledger.FilePath + ".bak");
        ExpectAccountException<IOException>(() => ledger.DrawTreasure(1, new ScriptedRandom(99)));
        Require(File.ReadAllText(ledger.FilePath) == primary &&
            Directory.GetFiles(directory, "account.json.*.tmp").Length == 0, "Failed atomic replacement must leave the primary intact.");
        Directory.Delete(ledger.FilePath + ".bak");
        WriteAccountBalance(ledger, 1000);
        Require(ledger.DrawTreasure(1).Code == AccountResultCode.Success, "The default cryptographic draw must work without an injected RNG.");
    });

    private static void TestConcurrentAccountTransactions() => WithAccount((directory, ledger) =>
    {
        var results = new AccountResultCode[16];
        Parallel.For(0, results.Length, index =>
        {
            var writer = new AccountLedger(directory);
            results[index] = writer.SimulateRecharge("jincan-60");
        });
        Require(results.All(result => result == AccountResultCode.Success) && ledger.Read().JincanBalance == 960,
            "Concurrent ledger instances must not overwrite each other's credit.");
        Parallel.For(0, results.Length, index => results[index] = new AccountLedger(directory).BuyCosmetic("card-back-porcelain"));
        Require(results.Count(result => result == AccountResultCode.Success) == 1 &&
            results.Count(result => result == AccountResultCode.AlreadyOwned) == 15 && ledger.Read().JincanBalance == 720,
            "Concurrent purchase retries must debit at most once.");
    });

    private static void WithAccount(Action<string, AccountLedger> run)
    {
        string root = Path.GetFullPath("Temp");
        string path = Path.Combine(root, "economy-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            run(path, new AccountLedger(path));
        }
        finally
        {
            if (Path.GetDirectoryName(path) == root && Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }

    private static void WriteAccountBalance(AccountLedger ledger, long balance)
    {
        long current = ledger.Read().JincanBalance;
        string json = File.ReadAllText(ledger.FilePath);
        json = json.Replace("\"JincanBalance\":" + current.ToString(CultureInfo.InvariantCulture),
            "\"JincanBalance\":" + balance.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        File.WriteAllText(ledger.FilePath, json);
    }

    private static void ExpectAccountException<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    private sealed class ScriptedRandom : Random
    {
        private readonly Queue<int> values;

        internal ScriptedRandom(params int[] values) => this.values = new Queue<int>(values);

        public override int Next(int maxValue)
        {
            int next = values.Dequeue();
            Require(next >= 0 && next < maxValue, "Scripted roll outside the requested range.");
            return next;
        }
    }
}
