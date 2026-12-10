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
            ledger.DrawTreasure(1, new ScriptedRandom(9999, 79)).Code == AccountResultCode.Success,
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
        foreach (string damaged in new[] { "{", "[]", "{}", primary + " null", primary.Replace("\"PityCounter\":1", "\"PityCounter\":60") })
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
        File.WriteAllText(ledger.FilePath, valid.Replace("\"SchemaVersion\":2", "\"SchemaVersion\":3"));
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
        Require(CosmeticCatalog.Items.Count == 42 && CosmeticCatalog.Items.Select(item => item.Id).Distinct().Count() == 42 &&
            CosmeticCatalog.Items.All(item => !string.IsNullOrWhiteSpace(item.Name) && !string.IsNullOrWhiteSpace(item.Description)),
            "Cosmetic items require unique IDs, Chinese names and descriptions.");
        Require(CosmeticCatalog.Items.Where(item => item.Category == CosmeticCategory.CardBack)
            .Select(item => item.JincanPrice).SequenceEqual(new long?[] { 0, 80, 160, 240, 40, 90, 110, null }) &&
            CosmeticCatalog.TryGet("table-jade-teahouse", out CosmeticItem jade) && jade.Rarity == CosmeticRarity.Epic &&
            jade.Acquisition == (CosmeticAcquisition.DirectSale | CosmeticAcquisition.TreasureDraw | CosmeticAcquisition.Starlight) &&
            CosmeticCatalog.Items.Count(item => item.Category == CosmeticCategory.TableTheme && item.Rarity == CosmeticRarity.Legendary &&
                item.Acquisition == (CosmeticAcquisition.TreasureDraw | CosmeticAcquisition.Starlight) && item.JincanPrice == null) == 4,
            "Table rarity, acquisition flags or card back price metadata differs from the catalog.");

        var added = new (string Id, CosmeticCategory Slot, CosmeticRarity Rarity, long? Price)[]
        {
            ("back-artdeco-sun", CosmeticCategory.CardBack, CosmeticRarity.Rare, 40),
            ("back-jade-lotus", CosmeticCategory.CardBack, CosmeticRarity.Epic, 90),
            ("back-obsidian-guilloche", CosmeticCategory.CardBack, CosmeticRarity.Epic, 110),
            ("back-imperial-dragon", CosmeticCategory.CardBack, CosmeticRarity.Legendary, null),
            ("faces-gilded-serif", CosmeticCategory.CardFace, CosmeticRarity.Epic, 100),
            ("faces-midnight-royal", CosmeticCategory.CardFace, CosmeticRarity.Legendary, null),
            ("table-emerald-macau", CosmeticCategory.TableTheme, CosmeticRarity.Rare, 60),
            ("table-velvet-burgundy", CosmeticCategory.TableTheme, CosmeticRarity.Epic, 120),
            ("table-obsidian-gold", CosmeticCategory.TableTheme, CosmeticRarity.Legendary, null),
            ("chip-ivory-brass", CosmeticCategory.ChipStyle, CosmeticRarity.Rare, 45),
            ("chip-jade-enamel", CosmeticCategory.ChipStyle, CosmeticRarity.Epic, 95),
            ("chip-obsidian-crown", CosmeticCategory.ChipStyle, CosmeticRarity.Legendary, null),
            ("frame-champagne-oct", CosmeticCategory.AvatarFrame, CosmeticRarity.Rare, 50),
            ("frame-amethyst-prism", CosmeticCategory.AvatarFrame, CosmeticRarity.Epic, 110),
            ("frame-celestial-gold", CosmeticCategory.AvatarFrame, CosmeticRarity.Legendary, null),
            ("effect-jade-sparks", CosmeticCategory.PartyEffect, CosmeticRarity.Epic, 100),
            ("effect-solar-flare", CosmeticCategory.PartyEffect, CosmeticRarity.Legendary, null)
        };
        foreach (var (id, slot, rarity, price) in added)
        {
            int? starlightPrice = rarity == CosmeticRarity.Epic ? 80 : rarity == CosmeticRarity.Legendary ? 240 : null;
            Require(CosmeticCatalog.TryGet(id, out CosmeticItem item) && item.Category == slot && item.Rarity == rarity &&
                item.JincanPrice == price && item.StarlightPrice == starlightPrice &&
                item.Acquisition.HasFlag(CosmeticAcquisition.DirectSale) == price.HasValue &&
                item.Acquisition.HasFlag(CosmeticAcquisition.TreasureDraw) && CosmeticCatalog.NormalizeId(slot, id) == id,
                "Wrong catalog entry for " + id);
        }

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

    private static void TestPermanentProps() => WithAccount((directory, ledger) =>
    {
        var expected = new[]
        {
            ("prop-folding-fan", "折扇拍打", CosmeticRarity.Rare, 35),
            ("prop-champagne-toast", "敬香槟", CosmeticRarity.Rare, 45),
            ("prop-jade-thumbsup", "翡翠点赞", CosmeticRarity.Epic, 75),
            ("prop-golden-ingot", "招财金元宝", CosmeticRarity.Epic, 95)
        };
        Require(CosmeticCatalog.Props.Select(prop => (prop.Id, prop.Name, prop.Rarity, prop.JincanPrice)).SequenceEqual(expected),
            "The permanent prop catalog must match the four specified items.");
        Require(ledger.BuyProp("prop-folding-fan") == AccountResultCode.InsufficientJincan &&
            ledger.BuyProp("bogus") == AccountResultCode.UnknownProp && !File.Exists(ledger.FilePath), "Invalid prop purchase wrote an account.");
        ledger.SimulateRecharge("jincan-320");
        foreach (var (id, _, _, _) in expected)
        {
            Require(ledger.BuyProp(id) == AccountResultCode.Success && ledger.BuyProp(id) == AccountResultCode.AlreadyOwned &&
                ledger.EquipCosmetic(id) == AccountResultCode.UnknownCosmetic, "Prop ownership is permanent and needs no equipment slot.");
        }
        var reloaded = new AccountLedger(directory);
        Require(expected.All(prop => reloaded.OwnsProp(prop.Item1)) && !reloaded.OwnsProp("card-back-crimson") &&
            reloaded.Read().Equipped.Count == 7 && reloaded.Read().JincanBalance == 70, "Prop ownership or purchase totals did not persist.");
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

    private static void TestTreasureOdds() => WithAccount((_, ledger) =>
    {
        Require(TreasureEngine.BaseOdds.Select(odds => odds.Percent).SequenceEqual(new[] { 1.2m, 8m, 24.8m, 66m }) &&
            TreasureEngine.BaseOdds.Sum(odds => odds.Percent) == 100m, "Published odds must represent the four exact base tiers.");
        ledger.SimulateRecharge("jincan-6480");
        var boundaries = new[]
        {
            (0, TreasurePrizeKind.LegendaryCosmetic), (119, TreasurePrizeKind.LegendaryCosmetic),
            (120, TreasurePrizeKind.EpicCosmetic), (919, TreasurePrizeKind.EpicCosmetic),
            (920, TreasurePrizeKind.RareCosmetic), (3399, TreasurePrizeKind.RareCosmetic),
            (3400, TreasurePrizeKind.JincanRebate), (9999, TreasurePrizeKind.JincanRebate)
        };
        foreach (var (roll, kind) in boundaries)
        {
            int rewardRoll = kind == TreasurePrizeKind.JincanRebate ? 79 : 0;
            TreasurePrize prize = ledger.DrawTreasure(1, new ScriptedRandom(roll, rewardRoll)).Prizes.Single();
            Require(prize.Kind == kind && prize.StarlightGranted >= 2 && !prize.IsHardPity && !prize.IsEpicPity &&
                (kind == TreasurePrizeKind.JincanRebate ? prize.JincanReturned == 20 : prize.CosmeticId != null),
                "Base odds boundary selected the wrong prize.");
        }
        ledger.DrawTreasure(1, new ScriptedRandom(0, 0));
        foreach (var (roll, amount) in new[] { (0, 5), (24, 5), (25, 10), (54, 10), (55, 20), (79, 20) })
        {
            TreasurePrize prize = ledger.DrawTreasure(1, new ScriptedRandom(9999, roll)).Prizes.Single();
            Require(prize.JincanReturned == amount && prize.StarlightGranted == 2,
                "Standard rebates must retain the three weighted payout amounts.");
        }
    });

    private static void TestTreasurePity() => WithAccount((directory, ledger) =>
    {
        foreach (var (draw, chance, threshold) in new[]
        {
            (44, .012m, 120), (45, .074m, 740), (50, .384m, 3840), (59, .942m, 9420), (60, 1m, 10000)
        })
        {
            Require(TreasureEngine.LegendaryProbability(draw - 1) == chance, $"Incorrect legendary odds on pull {draw}.");
            var state = new AccountData { PityCounter = draw - 1, EpicPityCounter = 3, JincanBalance = 120 };
            TreasurePrize hit = TreasureEngine.Draw(state, 1, draw == 60 ? new ScriptedRandom(0) :
                new ScriptedRandom(threshold - 1, 0)).Prizes.Single();
            Require(hit.Kind == TreasurePrizeKind.LegendaryCosmetic && hit.IsHardPity == (draw == 60) &&
                state.PityCounter == 0 && state.EpicPityCounter == 0, "Legendary hits must reset both pity counters.");
            if (draw == 60)
                continue;
            state.PityCounter = draw - 1;
            var missRolls = draw == 44 ? new ScriptedRandom(threshold, 0) : new ScriptedRandom(threshold, 9879, 79);
            TreasurePrize miss = TreasureEngine.Draw(state, 1, missRolls).Prizes.Single();
            Require(miss.Kind != TreasurePrizeKind.LegendaryCosmetic && state.PityCounter == draw,
                "A roll at the legendary threshold must miss until hard pity.");
        }

        ledger.SimulateRecharge("jincan-6480");
        for (int pull = 1; pull < 10; pull++)
        {
            TreasurePrize miss = ledger.DrawTreasure(1, new ScriptedRandom(9999, 79)).Prizes.Single();
            Require(miss.Kind == TreasurePrizeKind.JincanRebate && ledger.Read().EpicPityCounter == pull,
                "Epic pity must count nine losses and survive individual transactions.");
        }

        var reloaded = new AccountLedger(directory);
        TreasureDrawResult batch = reloaded.DrawTreasure(10, new MaxRollRandom());
        Require(batch.Code == AccountResultCode.Success && batch.JincanSpent == TreasureEngine.TenDrawCost &&
            batch.Prizes.Count == 10 && batch.Prizes.First().IsEpicPity && batch.Prizes.First().Kind == TreasurePrizeKind.EpicCosmetic &&
            batch.Prizes.Skip(1).All(prize => prize.Kind == TreasurePrizeKind.JincanRebate) &&
            reloaded.Read().EpicPityCounter == 9 && reloaded.Read().LegendaryPityCounter == 19,
            "Ten-pull must apply the tenth-pull guarantee to the first eligible position within the batch.");

        while (ledger.Read().LegendaryPityCounter < 59)
            ledger.DrawTreasure(1, new MaxRollRandom());
        TreasurePrize guaranteed = ledger.DrawTreasure(1, new ScriptedRandom(0)).Prizes.Single();
        Require(guaranteed.IsHardPity && guaranteed.Kind == TreasurePrizeKind.LegendaryCosmetic &&
            ledger.Read().LegendaryPityCounter == 0 && ledger.Read().EpicPityCounter == 0,
            "Legendary hard pity must override coincident epic pity and reset both counters.");

        var atEpicPity = new AccountData { PityCounter = 9, EpicPityCounter = 9, JincanBalance = 60 };
        Require(TreasureEngine.Draw(atEpicPity, 1, new ScriptedRandom(119, 0)).Prizes.Single().Kind ==
            TreasurePrizeKind.LegendaryCosmetic, "The epic guarantee must preserve the natural legendary odds.");
    });

    private static void TestTreasureWish() => WithAccount((directory, ledger) =>
    {
        string missId = TreasureEngine.LegendaryPool[0].Id;
        string target = TreasureEngine.LegendaryPool[1].Id;
        string next = TreasureEngine.LegendaryPool[2].Id;
        Require(ledger.SetWishTarget("faces-gilded-serif") == AccountResultCode.InvalidWishTarget &&
            !File.Exists(ledger.FilePath), "Only legendary pool cosmetics may be selected.");
        ledger.SimulateRecharge("jincan-6480");
        Require(ledger.SetWishTarget(target) == AccountResultCode.Success &&
            ledger.DrawTreasure(1, new ScriptedRandom(0, 0)).Prizes.Single().CosmeticId == missId,
            "A first legendary should come from the normal pool.");
        var reloaded = new AccountLedger(directory);
        Require(reloaded.Read().WishTargetId == target && reloaded.Read().WishFatePoints == 1 &&
            reloaded.SetWishTarget(target) == AccountResultCode.Success && reloaded.Read().WishFatePoints == 1 &&
            reloaded.SetWishTarget("bogus") == AccountResultCode.InvalidWishTarget && reloaded.Read().WishFatePoints == 1,
            "Reload or reselecting the same target must preserve fate.");
        reloaded.DrawTreasure(1, new ScriptedRandom(120, 0));
        TreasurePrize hit = reloaded.DrawTreasure(1, new ScriptedRandom(0)).Prizes.Single();
        Require(hit.CosmeticId == target && hit.IsWishGuarantee && reloaded.Read().WishFatePoints == 0,
            "The next legendary must select the target and clear fate even after an intervening epic.");

        reloaded.DrawTreasure(1, new ScriptedRandom(0, 0));
        Require(reloaded.Read().WishFatePoints == 1 && reloaded.SetWishTarget(next) == AccountResultCode.Success &&
            reloaded.Read().WishTargetId == next && reloaded.Read().WishFatePoints == 0, "Switching must reset fate immediately.");
        reloaded.DrawTreasure(1, new ScriptedRandom(0, 0));
        Require(reloaded.Read().WishFatePoints == 1 && reloaded.SetWishTarget(null) == AccountResultCode.Success &&
            reloaded.Read().WishTargetId == null && reloaded.Read().WishFatePoints == 0, "Clearing must reset fate immediately.");
        reloaded.SetWishTarget(target);
        TreasurePrize naturalHit = reloaded.DrawTreasure(1, new ScriptedRandom(0, 1)).Prizes.Single();
        Require(naturalHit.CosmeticId == target && !naturalHit.IsWishGuarantee && reloaded.Read().WishFatePoints == 0,
            "A natural hit must not add any fate.");
    });

    private static void TestTreasureStarlightAndHistory() => WithAccount((directory, ledger) =>
    {
        Require(TreasureEngine.DuplicateStarlightFor(CosmeticRarity.Common) == 4, "Common duplicates have a fixed conversion.");
        ledger.SimulateRecharge("jincan-6480");
        Require(ledger.RedeemStarlight("back-artdeco-sun") == AccountResultCode.NotStarlightRedeemable &&
            ledger.RedeemStarlight("table-obsidian-gold") == AccountResultCode.InsufficientStarlight, "Redeem eligibility must be checked.");
        foreach (var (roll, duplicateStarlight) in new[] { (920, 10), (120, 25), (0, 80) })
        {
            TreasurePrize initial = ledger.DrawTreasure(1, new ScriptedRandom(roll, 0)).Prizes.Single();
            TreasurePrize repeat = ledger.DrawTreasure(1, new ScriptedRandom(roll, 0)).Prizes.Single();
            Require(initial.CosmeticId == repeat.CosmeticId && initial.StarlightGranted == 2 &&
                !initial.IsDuplicate && repeat.IsDuplicate && repeat.DuplicateStarlight == duplicateStarlight &&
                repeat.StarlightGranted == 2 + duplicateStarlight && repeat.JincanReturned == 0,
                "Duplicate conversion must add the rarity award to the fixed grant.");
        }

        var draws = ledger.Read().TreasureHistory.ToList();
        Require(ledger.Read().Starlight == 127, "The ledger must store the sum of the rarity and base grants.");
        Require(ledger.RedeemStarlight("back-obsidian-guilloche") == AccountResultCode.Success &&
            ledger.Read().Starlight == 47 && ledger.EquipCosmetic("back-obsidian-guilloche") == AccountResultCode.Success &&
            ledger.RedeemStarlight("back-obsidian-guilloche") == AccountResultCode.AlreadyOwned, "Epic redemption must cost 80 and award ownership once.");

        draws.AddRange(ledger.DrawTreasure(5, new ScriptedRandom(0, 0, 0, 0, 0, 0, 0, 0, 0, 0)).Prizes);
        Require(ledger.RedeemStarlight("table-obsidian-gold") == AccountResultCode.Success &&
            ledger.RedeemStarlight("table-obsidian-gold") == AccountResultCode.AlreadyOwned &&
            ledger.Read().Starlight == 217, "Legendary redemption must cost 240, and owned offers must not debit.");
        for (int batch = 0; batch < 5; batch++)
            draws.AddRange(ledger.DrawTreasure(10, new Random(batch)).Prizes);
        var reloaded = new AccountLedger(directory);
        AccountAssets snapshot = reloaded.Read();
        Require(draws.Count == 61 && snapshot.TreasureHistory.Count == 50 &&
            snapshot.TreasureHistory.SequenceEqual(draws.Skip(11)) && snapshot.OwnedCosmetics.Contains("table-obsidian-gold") &&
            snapshot.Equipped[CosmeticCategory.CardBack] == "back-obsidian-guilloche" &&
            snapshot.Starlight == draws.Sum(prize => prize.StarlightGranted) - 320,
            "Reload must keep the ordered last 50 pulls, ownership, loadout and Starlight.");
    });

    private static void TestTreasureAtomicity() => WithAccount((directory, ledger) =>
    {
        Require(ledger.DrawTreasure(1, new ScriptedRandom()).Code == AccountResultCode.InsufficientJincan &&
            ledger.DrawTreasure(3, new ScriptedRandom()).Code == AccountResultCode.InvalidDrawCount &&
            ledger.DrawTreasure(10, new ScriptedRandom()).Code == AccountResultCode.InsufficientJincan && !File.Exists(ledger.FilePath),
            "Invalid and unaffordable pulls must neither consume RNG nor initialize the ledger.");
        ledger.SimulateRecharge("jincan-320");
        TreasureDrawResult single = ledger.DrawTreasure(1, new ScriptedRandom(9999, 79));
        Require(single.JincanSpent == 60 && single.JincanReturned == 20 && ledger.Read().JincanBalance == 280,
            "Single pull currency did not conserve.");
        TreasureDrawResult batch = ledger.DrawTreasure(5, new MaxRollRandom());
        Require(batch.Code == AccountResultCode.Success && batch.JincanSpent == 270 && batch.Prizes.Count == 5 &&
            batch.JincanReturned == 100 && ledger.Read().JincanBalance == 110 && ledger.Read().Starlight == 12,
            "Five-pull charge and awards should commit together.");
        string primary = File.ReadAllText(ledger.FilePath);
        Require(ledger.DrawTreasure(5, new ScriptedRandom()).Code == AccountResultCode.InsufficientJincan &&
            File.ReadAllText(ledger.FilePath) == primary, "A batch requires its gross cost up front.");

        ledger.SimulateRecharge("jincan-1280");
        File.WriteAllText(ledger.FilePath, File.ReadAllText(ledger.FilePath).Replace(
            "\"Starlight\":12", "\"Starlight\":" + long.MaxValue.ToString(CultureInfo.InvariantCulture)));
        primary = File.ReadAllText(ledger.FilePath);
        string backup = File.ReadAllText(ledger.FilePath + ".bak");
        TreasureDrawResult overflow = ledger.DrawTreasure(5, new MaxRollRandom());
        Require(overflow.Code == AccountResultCode.BalanceOverflow && overflow.Prizes.Count == 0 && overflow.JincanSpent == 0 &&
            File.ReadAllText(ledger.FilePath) == primary && File.ReadAllText(ledger.FilePath + ".bak") == backup,
            "Overflow must discard the full batch, including progress, history and payment.");
        Require(ledger.RedeemStarlight("back-jade-lotus") == AccountResultCode.Success, "Could not free Starlight capacity.");
        primary = File.ReadAllText(ledger.FilePath);
        ExpectAccountException<InvalidOperationException>(() => ledger.DrawTreasure(5, new ScriptedRandom(9999, 79)));
        Require(File.ReadAllText(ledger.FilePath) == primary, "An exception partway through a batch must not persist debits, pity or prizes.");

        File.Delete(ledger.FilePath + ".bak");
        Directory.CreateDirectory(ledger.FilePath + ".bak");
        ExpectAccountException<IOException>(() => ledger.DrawTreasure(1, new ScriptedRandom(9999, 79)));
        Require(File.ReadAllText(ledger.FilePath) == primary &&
            Directory.GetFiles(directory, "account.json.*.tmp").Length == 0, "Failed atomic replacement must leave the primary intact.");
        Directory.Delete(ledger.FilePath + ".bak");
        Require(ledger.DrawTreasure(1).Code == AccountResultCode.Success, "The default cryptographic draw must work without an injected RNG.");
    });

    private static void TestLegacyAccountMigration() => WithAccount((directory, ledger) =>
    {
        const string legacy = "{\"SchemaVersion\":1,\"JincanBalance\":500,\"OwnedCosmetics\":[\"faces-four-color\"]," +
            "\"Equipped\":{\"CardFace\":\"faces-four-color\"},\"PityCounter\":9,\"ClaimedHonorRewards\":[\"cc_gift_or_store\"]}";
        Directory.CreateDirectory(directory);
        File.WriteAllText(ledger.FilePath, legacy);
        AccountAssets old = ledger.Read();
        Require(old.LoadSource == AccountLoadSource.Primary && old.LegendaryPityCounter == 9 && old.EpicPityCounter == 0 &&
            old.JincanBalance == 500 && old.OwnedCosmetics.Contains("faces-four-color") && old.Equipped[CosmeticCategory.CardFace] == "faces-four-color" &&
            old.ClaimedHonorRewards.Contains("cc_gift_or_store") && old.WishTargetId == null && old.WishFatePoints == 0 && old.Starlight == 0 &&
            old.TreasureHistory.Count == 0 && old.OwnedProps.Count == 0 && old.SoloSettlements == 0 && old.LanHandsCompleted == 0 &&
            old.LanChampionships == 0 && File.ReadAllText(ledger.FilePath) == legacy,
            "Version 1 must upgrade in memory without rewriting or losing saved assets.");

        Parallel.For(0, 12, index =>
        {
            var writer = new AccountLedger(directory);
            Require(writer.RecordSoloSettlement("solo-" + index).Code == AccountResultCode.Success, "Concurrent migration receipt was lost.");
            Require(writer.DrawTreasure(1, new MaxRollRandom()).Code is AccountResultCode.Success or AccountResultCode.InsufficientJincan,
                "Concurrent draws must observe the serialized account balance.");
        });
        AccountAssets migrated = new AccountLedger(directory).Read();
        Require(File.ReadAllText(ledger.FilePath).Contains("\"SchemaVersion\":2", StringComparison.Ordinal) &&
            migrated.SoloSettlements == 12 && migrated.TreasureHistory.Count == 11 && migrated.LegendaryPityCounter == 20 &&
            migrated.EpicPityCounter == 1 && migrated.Starlight == 22 && migrated.JincanBalance == 40 &&
            migrated.Equipped[CosmeticCategory.CardFace] == "faces-four-color" &&
            Directory.GetFiles(directory, "account.json.*.tmp").Length == 0,
            "Concurrent migration must persist every receipt and exactly the affordable pulls.");

        File.WriteAllText(ledger.FilePath + ".bak", legacy);
        File.WriteAllText(ledger.FilePath, "{ damaged");
        Require(ledger.Read().LoadSource == AccountLoadSource.Backup && ledger.Read().LegendaryPityCounter == 9 &&
            ledger.SetWishTarget(TreasureEngine.LegendaryPool[0].Id) == AccountResultCode.Success &&
            File.ReadAllText(ledger.FilePath + ".bak") == legacy && ledger.Read().LoadSource == AccountLoadSource.Primary,
            "Recovery must migrate a legacy backup and preserve it on the next write.");
    });

    private static void TestSettlementMilestones() => WithAccount((directory, ledger) =>
    {
        Require(ledger.RecordSoloSettlement(null).Code == AccountResultCode.InvalidMilestoneId &&
            ledger.RecordLanHandCompleted(" ").Code == AccountResultCode.InvalidMilestoneId &&
            !File.Exists(ledger.FilePath), "Missing event IDs must not open a transaction.");
        for (int round = 1; round <= 40; round++)
        {
            string id = "solo-" + round;
            MilestoneResult award = ledger.RecordSoloSettlement(id);
            Require(award.Code == AccountResultCode.Success && award.JincanGranted == (round % 20 == 0 ? 5 : 0) &&
                ledger.RecordSoloSettlement(id).Code == AccountResultCode.MilestoneAlreadyRecorded,
                "Solo milestone must pay every 20 distinct settlements.");
        }

        for (int hand = 1; hand <= 10; hand++)
        {
            MilestoneResult award = new AccountLedger(directory).RecordLanHandCompleted("match-1/hand-" + hand);
            Require(award.Code == AccountResultCode.Success && award.JincanGranted == (hand % 5 == 0 ? 5 : 0),
                "LAN milestone must pay every 5 distinct completed hands.");
        }

        var awards = new MilestoneResult[12];
        Parallel.For(0, awards.Length, index => awards[index] = new AccountLedger(directory).RecordLanChampion("match-1"));
        Require(awards.Sum(award => award.JincanGranted) == 15 &&
            awards.Count(award => award.Code == AccountResultCode.MilestoneAlreadyRecorded) == awards.Length - 1,
            "Champion settlement must pay exactly once under concurrent delivery.");
        Require(ledger.RecordLanChampion("match-2").JincanGranted == 15 &&
            ledger.RecordLanHandCompleted("match-1/hand-5").Code == AccountResultCode.MilestoneAlreadyRecorded,
            "A different match can reward a championship and old hand receipts remain claimed.");
        AccountAssets state = ledger.Read();
        Require(state.SoloSettlements == 40 && state.LanHandsCompleted == 10 &&
            state.LanChampionships == 2 && state.JincanBalance == 50, "All milestone counters and rewards must persist.");

        WriteAccountBalance(ledger, long.MaxValue);
        Require(ledger.RecordLanChampion("match-3").Code == AccountResultCode.BalanceOverflow &&
            ledger.Read().LanChampionships == 2, "A failed award must leave its receipt available for retry.");
        ledger.Exchange(15, 0);
        Require(ledger.RecordLanChampion("match-3").JincanGranted == 15 &&
            ledger.Read().JincanBalance == long.MaxValue && ledger.Read().LanChampionships == 3,
            "A later retry must credit the same event exactly once.");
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

    private sealed class MaxRollRandom : Random
    {
        public override int Next(int maxValue) => maxValue - 1;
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
