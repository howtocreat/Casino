using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Casino
{
    public enum AchievementCategory
    {
        CardMastery = 0,
        ChipLegend = 1,
        MacauConnoisseur = 2,
        ClubChronicles = 3,
        LanParty = 4
    }

    public enum AchievementTier
    {
        BronzeJade = 0,
        SilverScholar = 1,
        GildedMaster = 2,
        ObsidianLegend = 3
    }

    public enum AchievementEmblem
    {
        SpadeCrest = 0,
        CrownNine = 1,
        TwinCards = 2,
        SplitArrows = 3,
        CrossedBlades = 4,
        TwinRings = 5,
        RoyalShield = 6,
        DragonStar = 7,
        TripleFlame = 8,
        BrassBell = 9,
        VipPlaque = 10,
        HexStar = 11,
        CoinCascade = 12,
        SunburstDiamond = 13,
        SovereignCrown = 14,
        LaurelThrone = 15,
        SilverDome = 16,
        Trefoil = 17,
        DicePair = 18,
        RouletteWheel = 19,
        DiceTriad = 20,
        TripleSeven = 21,
        PokerChipStar = 22,
        DecagonLotus = 23,
        GiftSeal = 24,
        CompassRose = 25,
        VaultKey = 26,
        DragonScroll = 27,
        BalanceScale = 28,
        HourglassCrest = 29,
        GrandPavilion = 30,
        ClubMonogram = 31
    }

    public sealed class AchievementDefinition
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public AchievementCategory Category { get; }
        public AchievementTier Tier { get; }
        public AchievementEmblem Emblem { get; }
        public long Target { get; }
        public string Unit { get; }

        internal AchievementDefinition(string id, string title, string description,
            AchievementCategory category, AchievementTier tier, AchievementEmblem emblem,
            long target = 1, string unit = "次")
        {
            Id = id;
            Title = title;
            Description = description;
            Category = category;
            Tier = tier;
            Emblem = emblem;
            Target = Math.Max(1L, target);
            Unit = unit ?? string.Empty;
        }
    }

    public readonly struct AchievementStatus
    {
        public AchievementDefinition Definition { get; }
        public long Progress { get; }
        public bool Unlocked { get; }
        public string UnlockedAtUtc { get; }

        public long ClampedProgress => Unlocked ? Definition.Target : Math.Min(Definition.Target, Math.Max(0L, Progress));
        public double Ratio => Definition.Target <= 0 ? 1.0 : Math.Min(1.0, (double)ClampedProgress / Definition.Target);

        public string FormattedUnlockedLocalTime
        {
            get
            {
                if (!Unlocked || string.IsNullOrWhiteSpace(UnlockedAtUtc))
                    return string.Empty;
                if (DateTimeOffset.TryParse(UnlockedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset dto))
                    return dto.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                return UnlockedAtUtc;
            }
        }

        public AchievementStatus(AchievementDefinition definition, long progress, bool unlocked, string unlockedAtUtc)
        {
            Definition = definition;
            Progress = progress;
            Unlocked = unlocked;
            UnlockedAtUtc = unlockedAtUtc ?? string.Empty;
        }
    }

    /// <summary>
    /// Structured telemetry snapshot of a settled player round for pure achievement evaluation in Casino.Core.
    /// </summary>
    public sealed class AchievementRoundContext
    {
        public GameKind Game { get; set; }
        public decimal Wager { get; set; }
        public decimal Profit { get; set; }
        public RoundOutcome Outcome { get; set; }

        // Baccarat specifics
        public bool IsBaccaratNatural9Win { get; set; }
        public bool IsBaccaratBonusBetWin { get; set; }

        // Blackjack specifics
        public bool IsBlackjackNaturalWin { get; set; }
        public bool IsBlackjackSplitOrDoubleWin { get; set; }

        // Casino War specifics
        public bool IsWarChallengeWin { get; set; }

        // Poker / Stud 5-card category (0..9 from StudHand.Strength >> 24, or -1 if folded/N/A)
        public int FiveCardCategory { get; set; } = -1;
        public int HoldemBigBlind { get; set; }

        // Craps, Roulette, SicBo, Slots specifics
        public int CrapsEstablishedPoint { get; set; }
        public bool IsRouletteInsideHit { get; set; }
        public bool IsSicBoHighOddsHit { get; set; }
        public int SlotPayoutMultiplier { get; set; }

        internal static AchievementRoundContext ForCommunal(RoundResult round, object publicRound, IReadOnlyList<HouseBet> tickets)
        {
            var context = new AchievementRoundContext
            {
                Game = round.Game,
                Wager = round.Wager,
                Profit = round.Profit,
                Outcome = round.Outcome
            };
            switch (publicRound)
            {
                case BaccaratRound baccarat:
                    bool naturalNine = baccarat.Winner switch
                    {
                        BaccaratBet.Player => baccarat.PlayerCards.Count == 2 && baccarat.PlayerScore == 9,
                        BaccaratBet.Banker => baccarat.BankerCards.Count == 2 && baccarat.BankerScore == 9,
                        _ => false
                    };
                    context.IsBaccaratNatural9Win = naturalNine && tickets.Any(ticket =>
                        ticket.Baccarat == baccarat.Winner && baccarat.Profit(ticket.Baccarat, ticket.Amount) > 0);
                    context.IsBaccaratBonusBetWin = tickets.Any(ticket =>
                        ticket.Baccarat is BaccaratBet.Tie or BaccaratBet.PlayerPair or BaccaratBet.BankerPair &&
                        baccarat.Profit(ticket.Baccarat, ticket.Amount) > 0);
                    break;
                case RouletteRound roulette:
                    context.IsRouletteInsideHit = tickets.Any(ticket => ticket.Roulette != null &&
                        ticket.Roulette.Kind is RouletteBet.Straight or RouletteBet.Split or RouletteBet.Street or RouletteBet.Corner &&
                        roulette.Profit(ticket.Roulette, ticket.Amount) > 0);
                    break;
                case SicBoRound sicBo:
                    context.IsSicBoHighOddsHit = tickets.Any(ticket => ticket.SicBo != null &&
                        ticket.SicBo.Kind is not (SicBoBet.Big or SicBoBet.Small or SicBoBet.Odd or SicBoBet.Even or SicBoBet.Face) &&
                        sicBo.Profit(ticket.SicBo, ticket.Amount) > 0);
                    break;
            }
            return context;
        }
    }

    /// <summary>
    /// Engine-free Hall of Honors (成就馆) catalog, evaluator, and standalone JSON persistence store.
    /// Tracks Macau Table Club honors across five categories and four tiers.
    /// </summary>
    public sealed class AchievementTracker
    {
        public const string DefaultFileName = "achievements.json";

        public static IReadOnlyList<AchievementDefinition> Catalog { get; } = BuildCatalog();

        private readonly Dictionary<string, AchievementDefinition> byId;
        private readonly Dictionary<string, long> progressById = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> unlockedAtById = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<int> observedTableIds = new HashSet<int>();
        private readonly Queue<AchievementDefinition> newlyUnlocked = new Queue<AchievementDefinition>();
        private readonly string filePath;
        private readonly AccountLedger account;
        private bool pendingHonorRewards;
        private decimal? resetBalance;
        private int[] resetRoadTotals = Array.Empty<int>();
        private int lastReliefClaims;
        private decimal resetHouseProfit;
        private bool waitForFullHouseToClear;

        public long TotalSettledRounds { get; private set; }
        public long TotalWageredQm { get; private set; }
        public int CurrentWinStreak { get; private set; }
        public int BestWinStreak { get; private set; }
        public long BestSingleWinQm { get; private set; }
        public long PeakBalanceQm { get; private set; }
        public int WonGamesMask { get; private set; }
        public int Revision { get; private set; }

        public int TotalCount => Catalog.Count;
        public int UnlockedCount => unlockedAtById.Count;
        public int PendingToastCount => newlyUnlocked.Count;
        public string FilePath => filePath;

        public AchievementTracker(string saveDirectory = null)
            : this(saveDirectory, string.IsNullOrWhiteSpace(saveDirectory) ? null : new AccountLedger(saveDirectory))
        {
        }

        internal AchievementTracker(string saveDirectory, AccountLedger account)
        {
            this.account = account;
            byId = Catalog.ToDictionary(d => d.Id, StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(saveDirectory))
            {
                filePath = Path.Combine(saveDirectory, DefaultFileName);
                LoadFromDisk();
            }
        }

        public static string CategoryName(AchievementCategory category) => category switch
        {
            AchievementCategory.CardMastery => "牌艺巅峰",
            AchievementCategory.ChipLegend => "筹码传奇",
            AchievementCategory.MacauConnoisseur => "博雅百态",
            AchievementCategory.ClubChronicles => "众生相与俱乐部",
            AchievementCategory.LanParty => "联机雅局",
            _ => "荣誉"
        };

        public static string TierName(AchievementTier tier) => tier switch
        {
            AchievementTier.BronzeJade => "青铜翠玉",
            AchievementTier.SilverScholar => "白银雅士",
            AchievementTier.GildedMaster => "鎏金宗师",
            AchievementTier.ObsidianLegend => "黑金传奇",
            _ => "勋章"
        };

        public int UnlockedInTier(AchievementTier tier) =>
            Catalog.Count(d => d.Tier == tier && unlockedAtById.ContainsKey(d.Id));

        public int TotalInTier(AchievementTier tier) =>
            Catalog.Count(d => d.Tier == tier);

        public int UnlockedInCategory(AchievementCategory category) =>
            Catalog.Count(d => d.Category == category && unlockedAtById.ContainsKey(d.Id));

        public bool IsUnlocked(string id) => id != null && unlockedAtById.ContainsKey(id);

        public AchievementStatus GetStatus(string id)
        {
            AchievementDefinition def = byId[id];
            bool unlocked = unlockedAtById.TryGetValue(id, out string ts);
            progressById.TryGetValue(id, out long prog);
            if (unlocked && prog < def.Target)
                prog = def.Target;
            return new AchievementStatus(def, prog, unlocked, ts);
        }

        public IReadOnlyList<AchievementStatus> GetAllStatuses(
            AchievementCategory? categoryFilter = null,
            bool? unlockedFilter = null)
        {
            var list = new List<AchievementStatus>(Catalog.Count);
            foreach (AchievementDefinition def in Catalog)
            {
                if (categoryFilter.HasValue && def.Category != categoryFilter.Value)
                    continue;
                bool isUnlocked = unlockedAtById.ContainsKey(def.Id);
                if (unlockedFilter.HasValue && isUnlocked != unlockedFilter.Value)
                    continue;
                list.Add(GetStatus(def.Id));
            }
            return list;
        }

        public AchievementDefinition DequeueNewlyUnlocked() =>
            newlyUnlocked.Count > 0 ? newlyUnlocked.Dequeue() : null;

        public void ClearNewlyUnlockedQueue() => newlyUnlocked.Clear();

        internal void RecordPartyHonor(PartyHonorProgress earned)
        {
            if (earned == null || earned.Value < 1 || !Enum.IsDefined(typeof(PartyHonor), earned.Honor))
                return;
            string id = "lan_" + earned.Honor;
            long value = earned.Value;
            if (earned.Honor == PartyHonor.Extension)
                value += GetStatus(id).ClampedProgress;
            if (IsUnlocked(id) || !UpdateProgress(id, value, DateTimeOffset.UtcNow))
                return;
            Revision++;
            SaveToDisk();
        }

        public void RecordRound(AchievementRoundContext ctx, DateTimeOffset? timestampUtc = null)
        {
            if (ctx == null)
                return;

            DateTimeOffset now = timestampUtc ?? DateTimeOffset.UtcNow;
            bool dirty = false;

            TotalSettledRounds++;
            long wagerWhole = Math.Max(0L, (long)decimal.Floor(ctx.Wager));
            TotalWageredQm += wagerWhole;
            dirty = true;

            dirty |= UpdateProgress("cm_first_hand", TotalSettledRounds, now);
            dirty |= UpdateProgress("cc_rounds_50", TotalSettledRounds, now);
            dirty |= UpdateProgress("cl_wager_50k", TotalWageredQm, now);

            // A winning ticket still qualifies when another bet leaves the combined round flat or negative.
            if (ctx.Game == GameKind.Baccarat && ctx.IsBaccaratNatural9Win)
                dirty |= Unlock("cm_baccarat_natural9", now);
            if (ctx.Game == GameKind.Baccarat && ctx.IsBaccaratBonusBetWin)
                dirty |= Unlock("cm_baccarat_pair_tie", now);
            if (ctx.Game == GameKind.Roulette && ctx.IsRouletteInsideHit)
                dirty |= Unlock("mc_roulette_inside", now);
            if (ctx.Game == GameKind.SicBo && ctx.IsSicBoHighOddsHit)
                dirty |= Unlock("mc_sicbo_high_odds", now);

            if (ctx.Outcome == RoundOutcome.Win)
            {
                CurrentWinStreak++;
                if (CurrentWinStreak > BestWinStreak)
                    BestWinStreak = CurrentWinStreak;

                long winWhole = Math.Max(0L, (long)decimal.Floor(ctx.Profit));
                if (winWhole > BestSingleWinQm)
                    BestSingleWinQm = winWhole;

                WonGamesMask |= 1 << (int)ctx.Game;
                int distinctGamesWon = CountBits(WonGamesMask);

                dirty |= UpdateProgress("cl_streak_3", BestWinStreak, now);
                dirty |= UpdateProgress("cl_streak_6", BestWinStreak, now);
                dirty |= UpdateProgress("cl_single_win_2k", BestSingleWinQm, now);
                dirty |= UpdateProgress("cl_single_win_20k", BestSingleWinQm, now);
                dirty |= UpdateProgress("mc_three_games", distinctGamesWon, now);
                dirty |= UpdateProgress("mc_all_ten_games", distinctGamesWon, now);

                if (ctx.IsBlackjackNaturalWin)
                    dirty |= Unlock("cm_blackjack_natural", now);
                if (ctx.IsBlackjackSplitOrDoubleWin)
                    dirty |= Unlock("cm_blackjack_split_win", now);
                if (ctx.IsWarChallengeWin)
                    dirty |= Unlock("cm_war_challenge", now);

                if (ctx.Game == GameKind.Holdem && ctx.FiveCardCategory >= 6)
                    dirty |= Unlock("cm_holdem_monster", now);
                if ((ctx.Game == GameKind.Holdem || ctx.Game == GameKind.StudPoker) && ctx.FiveCardCategory >= 7)
                    dirty |= Unlock("cm_royal_flush_or_quads", now);

                if (ctx.Game == GameKind.FanTan)
                    dirty |= Unlock("mc_fantan_win", now);
                if (ctx.Game == GameKind.Craps && ctx.CrapsEstablishedPoint > 0)
                    dirty |= Unlock("mc_craps_point_win", now);
                if (ctx.Game == GameKind.Slots && ctx.SlotPayoutMultiplier >= 13)
                    dirty |= Unlock("mc_slots_big_hit", now);
                if (ctx.Game == GameKind.Holdem && ctx.HoldemBigBlind >= 500)
                    dirty |= Unlock("mc_holdem_vip_win", now);
            }
            else if (ctx.Outcome == RoundOutcome.Loss)
            {
                CurrentWinStreak = 0;
            }

            if (dirty)
            {
                Revision++;
                SaveToDisk();
            }
        }

        internal void ObserveBalanceAndFloor(decimal playerBalance, CasinoFloor floor, DateTimeOffset? timestampUtc = null)
        {
            DateTimeOffset now = timestampUtc ?? DateTimeOffset.UtcNow;
            bool dirty = false;

            if (resetBalance.HasValue && playerBalance != resetBalance.Value)
                resetBalance = null;
            long balWhole = resetBalance.HasValue ? 0L : Math.Max(0L, (long)decimal.Floor(playerBalance));
            if (balWhole > PeakBalanceQm)
            {
                PeakBalanceQm = balWhole;
                dirty = true;
            }

            dirty |= UpdateProgress("cl_bankroll_25k", PeakBalanceQm, now);
            dirty |= UpdateProgress("cl_bankroll_100k", PeakBalanceQm, now);

            if (floor != null)
            {
                if (!resetBalance.HasValue && !IsUnlocked("cl_richest_on_floor") &&
                    floor.Patrons.Count >= CasinoFloor.DefaultPatrons && playerBalance > floor.ComputeWealthStanding(playerBalance).TopPatron.Funds)
                    dirty |= Unlock("cl_richest_on_floor", now);

                int maxRoad = 0;
                for (int i = 0; i < floor.Tables.Count; i++)
                {
                    CasinoTable t = floor.Tables[i];
                    if (t.Game is GameKind.Baccarat or GameKind.FanTan)
                        maxRoad = Math.Max(maxRoad, t.Roadmap.TotalRecorded - (i < resetRoadTotals.Length ? resetRoadTotals[i] : 0));
                }
                if (maxRoad > 0)
                    dirty |= UpdateProgress("cc_roadmap_dragon", maxRoad, now);

                int reliefClaims = floor.TotalReliefClaims;
                if (reliefClaims > lastReliefClaims && !IsUnlocked("cc_patron_relief_10"))
                {
                    progressById.TryGetValue("cc_patron_relief_10", out long previous);
                    dirty |= UpdateProgress("cc_patron_relief_10", previous + reliefClaims - lastReliefClaims, now);
                }
                lastReliefClaims = reliefClaims;

                int pop = floor.Patrons.Count;
                bool anyQueue = false;
                foreach (GameKind kind in Enum.GetValues(typeof(GameKind)))
                {
                    if (floor.QueueLength(kind) > 0)
                    {
                        anyQueue = true;
                        break;
                    }
                }
                bool fullHouse = pop >= floor.MaximumPatrons && anyQueue;
                if (!fullHouse)
                    waitForFullHouseToClear = false;
                if (fullHouse && !waitForFullHouseToClear)
                    dirty |= Unlock("cc_full_house_519", now);
                else if (pop > 0 && !waitForFullHouseToClear)
                    dirty |= UpdateProgressOnly("cc_full_house_519", Math.Min(pop, floor.MaximumPatrons - 1));

                long houseProfitWhole = Math.Max(0L, (long)decimal.Floor(floor.Profit - resetHouseProfit));
                if (houseProfitWhole > 0)
                    dirty |= UpdateProgress("cc_house_tycoon", houseProfitWhole, now);
            }

            if (dirty)
            {
                Revision++;
                SaveToDisk();
            }
        }

        public void ObserveTableInspection(int tableId, DateTimeOffset? timestampUtc = null)
        {
            if (tableId < 0 || !observedTableIds.Add(tableId))
                return;

            DateTimeOffset now = timestampUtc ?? DateTimeOffset.UtcNow;
            UpdateProgress("cc_observe_five_tables", observedTableIds.Count, now);
            Revision++;
            SaveToDisk();
        }

        public void RecordGiftOrStore(DateTimeOffset? timestampUtc = null)
        {
            DateTimeOffset now = timestampUtc ?? DateTimeOffset.UtcNow;
            if (Unlock("cc_gift_or_store", now))
            {
                Revision++;
                SaveToDisk();
            }
        }

        public void RecordUnclaimedPickup(decimal amount, DateTimeOffset? timestampUtc = null)
        {
            if (amount <= 0m)
                return;
            DateTimeOffset now = timestampUtc ?? DateTimeOffset.UtcNow;
            if (Unlock("cc_unclaimed_pickup", now))
            {
                Revision++;
                SaveToDisk();
            }
        }

        public void ResetAll()
        {
            progressById.Clear();
            unlockedAtById.Clear();
            observedTableIds.Clear();
            newlyUnlocked.Clear();
            pendingHonorRewards = false;
            TotalSettledRounds = 0;
            TotalWageredQm = 0;
            CurrentWinStreak = 0;
            BestWinStreak = 0;
            BestSingleWinQm = 0;
            PeakBalanceQm = 0;
            WonGamesMask = 0;
            resetBalance = null;
            resetRoadTotals = Array.Empty<int>();
            lastReliefClaims = 0;
            resetHouseProfit = 0m;
            waitForFullHouseToClear = false;
            Revision++;
            SaveToDisk();
        }

        internal void ResetAll(decimal balance, CasinoFloor floor)
        {
            ResetAll();
            resetBalance = balance;
            resetRoadTotals = floor.Tables.Select(table => table.Roadmap.TotalRecorded).ToArray();
            lastReliefClaims = floor.TotalReliefClaims;
            resetHouseProfit = floor.Profit;
            waitForFullHouseToClear = floor.Patrons.Count >= floor.MaximumPatrons;
        }

        private bool UpdateProgressOnly(string id, long value)
        {
            if (!byId.ContainsKey(id) || unlockedAtById.ContainsKey(id))
                return false;
            progressById.TryGetValue(id, out long existing);
            if (value <= existing)
                return false;
            progressById[id] = value;
            return true;
        }

        private bool UpdateProgress(string id, long value, DateTimeOffset now)
        {
            if (!byId.TryGetValue(id, out AchievementDefinition def))
                return false;

            bool changed = false;
            progressById.TryGetValue(id, out long existing);
            if (value > existing)
            {
                progressById[id] = value;
                changed = true;
            }

            if (value >= def.Target && !unlockedAtById.ContainsKey(id))
            {
                unlockedAtById[id] = now.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
                newlyUnlocked.Enqueue(def);
                pendingHonorRewards = true;
                changed = true;
            }
            return changed;
        }

        private bool Unlock(string id, DateTimeOffset now) =>
            byId.TryGetValue(id, out AchievementDefinition def) && UpdateProgress(id, def.Target, now);

        private static int CountBits(int mask)
        {
            int count = 0;
            uint v = (uint)mask;
            while (v != 0)
            {
                count += (int)(v & 1u);
                v >>= 1;
            }
            return count;
        }

        public string SerializeJson()
        {
            var sb = new StringBuilder(2048);
            sb.AppendLine("{");
            sb.AppendLine("  \"schemaVersion\": 1,");
            sb.AppendLine($"  \"totalSettledRounds\": {TotalSettledRounds.ToString(CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"totalWageredQm\": {TotalWageredQm.ToString(CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"currentWinStreak\": {CurrentWinStreak.ToString(CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"bestWinStreak\": {BestWinStreak.ToString(CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"bestSingleWinQm\": {BestSingleWinQm.ToString(CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"peakBalanceQm\": {PeakBalanceQm.ToString(CultureInfo.InvariantCulture)},");
            sb.AppendLine($"  \"wonGamesMask\": {WonGamesMask.ToString(CultureInfo.InvariantCulture)},");

            sb.Append("  \"observedTables\": [");
            int[] tables = observedTableIds.OrderBy(x => x).ToArray();
            for (int i = 0; i < tables.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(tables[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.AppendLine("],");

            sb.AppendLine("  \"entries\": [");
            var exportedIds = Catalog.Where(d => progressById.ContainsKey(d.Id) || unlockedAtById.ContainsKey(d.Id)).ToArray();
            for (int i = 0; i < exportedIds.Length; i++)
            {
                AchievementDefinition def = exportedIds[i];
                progressById.TryGetValue(def.Id, out long prog);
                unlockedAtById.TryGetValue(def.Id, out string ts);
                string comma = i < exportedIds.Length - 1 ? "," : string.Empty;
                sb.AppendLine($"    {{ \"id\": \"{Escape(def.Id)}\", \"progress\": {prog.ToString(CultureInfo.InvariantCulture)}, \"unlockedAtUtc\": \"{Escape(ts ?? string.Empty)}\" }}{comma}");
            }
            sb.AppendLine("  ]");
            sb.Append('}');
            return sb.ToString();
        }

        public bool LoadJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                int schema = (int)ReadJsonLong(json, "schemaVersion", -1);
                if (schema != 1)
                    return false;

                progressById.Clear();
                unlockedAtById.Clear();
                observedTableIds.Clear();
                newlyUnlocked.Clear();

                TotalSettledRounds = Math.Max(0L, ReadJsonLong(json, "totalSettledRounds", 0));
                TotalWageredQm = Math.Max(0L, ReadJsonLong(json, "totalWageredQm", 0));
                CurrentWinStreak = Math.Max(0, (int)ReadJsonLong(json, "currentWinStreak", 0));
                BestWinStreak = Math.Max(0, (int)ReadJsonLong(json, "bestWinStreak", 0));
                BestSingleWinQm = Math.Max(0L, ReadJsonLong(json, "bestSingleWinQm", 0));
                PeakBalanceQm = Math.Max(0L, ReadJsonLong(json, "peakBalanceQm", 0));
                WonGamesMask = (int)ReadJsonLong(json, "wonGamesMask", 0);

                int obsKey = json.IndexOf("\"observedTables\"", StringComparison.Ordinal);
                if (obsKey >= 0)
                {
                    int openArr = json.IndexOf('[', obsKey);
                    int closeArr = openArr >= 0 ? json.IndexOf(']', openArr) : -1;
                    if (openArr >= 0 && closeArr > openArr)
                    {
                        string inner = json.Substring(openArr + 1, closeArr - openArr - 1);
                        foreach (string part in inner.Split(','))
                        {
                            if (int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int tid) && tid >= 0)
                                observedTableIds.Add(tid);
                        }
                    }
                }

                int entriesKey = json.IndexOf("\"entries\"", StringComparison.Ordinal);
                if (entriesKey >= 0)
                {
                    int arrStart = json.IndexOf('[', entriesKey);
                    int arrEnd = arrStart >= 0 ? json.IndexOf(']', arrStart) : -1;
                    if (arrStart >= 0 && arrEnd > arrStart)
                    {
                        int cursor = arrStart;
                        while (cursor < arrEnd)
                        {
                            int objStart = json.IndexOf('{', cursor);
                            if (objStart < 0 || objStart > arrEnd)
                                break;
                            int objEnd = json.IndexOf('}', objStart);
                            if (objEnd < 0 || objEnd > arrEnd)
                                break;
                            string slice = json.Substring(objStart, objEnd - objStart + 1);
                            string id = ReadJsonString(slice, "id");
                            if (!string.IsNullOrEmpty(id) && byId.TryGetValue(id, out AchievementDefinition def))
                            {
                                long prog = Math.Max(0L, ReadJsonLong(slice, "progress", 0));
                                string ts = ReadJsonString(slice, "unlockedAtUtc");
                                if (prog > 0)
                                    progressById[id] = prog;
                                if (!string.IsNullOrWhiteSpace(ts))
                                {
                                    unlockedAtById[id] = ts;
                                    if (!progressById.ContainsKey(id) || progressById[id] < def.Target)
                                        progressById[id] = def.Target;
                                }
                            }
                            cursor = objEnd + 1;
                        }
                    }
                }

                pendingHonorRewards = unlockedAtById.Count > 0;
                Revision++;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void SaveToDisk()
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;
            try
            {
                string dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                string tmp = filePath + ".tmp";
                File.WriteAllText(tmp, SerializeJson(), new UTF8Encoding(false));
                if (File.Exists(filePath))
                    File.Replace(tmp, filePath, null);
                else
                    File.Move(tmp, filePath);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // Ignore transient disk access issues without interrupting table play.
                return;
            }
            TrySettleHonorRewards();
        }

        private void LoadFromDisk()
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return;
            try
            {
                if (LoadJson(File.ReadAllText(filePath, Encoding.UTF8)))
                    TrySettleHonorRewards();
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
            }
        }

        private void TrySettleHonorRewards()
        {
            if (account == null || !pendingHonorRewards)
                return;
            try
            {
                AccountResultCode result = account.SettleHonorRewards(unlockedAtById.Keys);
                pendingHonorRewards = result == AccountResultCode.BalanceOverflow;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                               exception is InvalidDataException || exception is NotSupportedException)
            {
                // Leave the unlocked honor in its save so a later save or load can retry the reward.
            }
        }

        private static string Escape(string value) =>
            value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static long ReadJsonLong(string json, string key, long fallback)
        {
            string token = "\"" + key + "\"";
            int idx = json.IndexOf(token, StringComparison.Ordinal);
            if (idx < 0)
                return fallback;
            int colon = json.IndexOf(':', idx + token.Length);
            if (colon < 0)
                return fallback;
            int start = colon + 1;
            while (start < json.Length && char.IsWhiteSpace(json[start]))
                start++;
            int end = start;
            if (end < json.Length && json[end] == '-')
                end++;
            while (end < json.Length && char.IsDigit(json[end]))
                end++;
            if (end <= start)
                return fallback;
            return long.TryParse(json.Substring(start, end - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out long val)
                ? val : fallback;
        }

        private static string ReadJsonString(string json, string key)
        {
            string token = "\"" + key + "\"";
            int idx = json.IndexOf(token, StringComparison.Ordinal);
            if (idx < 0)
                return string.Empty;
            int colon = json.IndexOf(':', idx + token.Length);
            if (colon < 0)
                return string.Empty;
            int openQuote = json.IndexOf('"', colon + 1);
            if (openQuote < 0)
                return string.Empty;
            var sb = new StringBuilder();
            for (int i = openQuote + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '\\' && i + 1 < json.Length)
                {
                    sb.Append(json[++i]);
                    continue;
                }
                if (c == '"')
                    break;
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static IReadOnlyList<AchievementDefinition> BuildCatalog()
        {
            var items = new[]
            {
                // === 1. 牌艺巅峰 (CardMastery · 8 items) ===
                new AchievementDefinition("cm_first_hand", "初登雅桌",
                    "完成首局任意牌桌或机台结算，正式开启澳门雅局之旅。",
                    AchievementCategory.CardMastery, AchievementTier.BronzeJade, AchievementEmblem.SpadeCrest, 1, "局"),
                new AchievementDefinition("cm_baccarat_natural9", "天生九点",
                    "在百家乐亲历并赢下起手两张合计 9 点的天牌例牌胜局。",
                    AchievementCategory.CardMastery, AchievementTier.BronzeJade, AchievementEmblem.CrownNine, 1, "次"),
                new AchievementDefinition("cm_blackjack_natural", "黑杰克锋芒",
                    "在二十一点起手拿到 A 与 10 点牌组成的自然 21 点并获胜。",
                    AchievementCategory.CardMastery, AchievementTier.SilverScholar, AchievementEmblem.TwinCards, 1, "次"),
                new AchievementDefinition("cm_blackjack_split_win", "分庭抗礼",
                    "在二十一点果断执行分牌或加倍操作，并在本局取得净胜。",
                    AchievementCategory.CardMastery, AchievementTier.SilverScholar, AchievementEmblem.SplitArrows, 1, "次"),
                new AchievementDefinition("cm_war_challenge", "狭路亮剑",
                    "在娱乐场之战遇首轮平点时选择加注挑战庄家并最终取胜。",
                    AchievementCategory.CardMastery, AchievementTier.SilverScholar, AchievementEmblem.CrossedBlades, 1, "次"),
                new AchievementDefinition("cm_baccarat_pair_tie", "和气生双",
                    "在百家乐精准押中「和」、「闲对」或「庄对」高倍彩门获胜。",
                    AchievementCategory.CardMastery, AchievementTier.GildedMaster, AchievementEmblem.TwinRings, 1, "次"),
                new AchievementDefinition("cm_holdem_monster", "德州强牌",
                    "在德州扑克凭葫芦、四条、同花顺或皇家同花顺赢下底池。",
                    AchievementCategory.CardMastery, AchievementTier.GildedMaster, AchievementEmblem.RoyalShield, 1, "手"),
                new AchievementDefinition("cm_royal_flush_or_quads", "紫禁之巅",
                    "在德州扑克或加勒比扑克达成四条、同花顺或皇家同花顺并获胜。",
                    AchievementCategory.CardMastery, AchievementTier.ObsidianLegend, AchievementEmblem.DragonStar, 1, "手"),

                // === 2. 筹码传奇 (ChipLegend · 8 items) ===
                new AchievementDefinition("cl_streak_3", "三连鸿运",
                    "在个人对局中连续取得 3 局净胜（和局不中断连胜）。",
                    AchievementCategory.ChipLegend, AchievementTier.BronzeJade, AchievementEmblem.TripleFlame, 3, "连胜"),
                new AchievementDefinition("cl_single_win_2k", "初鸣金钟",
                    "单局净赢达到 2,000 QM 币，触发雅局顶部捷报播报。",
                    AchievementCategory.ChipLegend, AchievementTier.BronzeJade, AchievementEmblem.BrassBell, 2000, "QM"),
                new AchievementDefinition("cl_bankroll_25k", "紫金方牌客",
                    "个人可用余额达到 25,000 QM 币，足以随手落下一枚最高面额贵宾方牌。",
                    AchievementCategory.ChipLegend, AchievementTier.SilverScholar, AchievementEmblem.VipPlaque, 25000, "QM"),
                new AchievementDefinition("cl_streak_6", "六合常胜",
                    "气势如虹，在个人对局中连续取得 6 局净胜。",
                    AchievementCategory.ChipLegend, AchievementTier.SilverScholar, AchievementEmblem.HexStar, 6, "连胜"),
                new AchievementDefinition("cl_wager_50k", "流水生金",
                    "累计有效总押注额达到 50,000 QM 币。",
                    AchievementCategory.ChipLegend, AchievementTier.GildedMaster, AchievementEmblem.CoinCascade, 50000, "QM"),
                new AchievementDefinition("cl_single_win_20k", "一掷万金",
                    "单局净赢突破 20,000 QM 币，缔造轰动全场的豪客手笔。",
                    AchievementCategory.ChipLegend, AchievementTier.GildedMaster, AchievementEmblem.SunburstDiamond, 20000, "QM"),
                new AchievementDefinition("cl_bankroll_100k", "贵宾厅入场券",
                    "个人余额突破 100,000 QM 币，正式跨入德州贵宾场门槛。",
                    AchievementCategory.ChipLegend, AchievementTier.ObsidianLegend, AchievementEmblem.SovereignCrown, 100000, "QM"),
                new AchievementDefinition("cl_richest_on_floor", "全场首富",
                    "在场内至少有 30 名常驻赌客时，个人余额超越所有赌客登顶富豪榜第 1 名。",
                    AchievementCategory.ChipLegend, AchievementTier.ObsidianLegend, AchievementEmblem.LaurelThrone, 1, "名"),

                // === 3. 博雅百态 (MacauConnoisseur · 8 items) ===
                new AchievementDefinition("mc_fantan_win", "银盅知番",
                    "在番摊开盅点算白玉筹粒后，精准猜中余数番门获胜。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.BronzeJade, AchievementEmblem.SilverDome, 1, "局"),
                new AchievementDefinition("mc_three_games", "三厅雅兴",
                    "在至少 3 种不同赌场玩法中取得胜局。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.BronzeJade, AchievementEmblem.Trefoil, 3, "种"),
                new AchievementDefinition("mc_craps_point_win", "定点功成",
                    "在花旗骰建立目标点（圆盘翻为 ON）后成功掷出结算获胜。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.SilverScholar, AchievementEmblem.DicePair, 1, "局"),
                new AchievementDefinition("mc_roulette_inside", "轮盘神算",
                    "在单零轮盘命中单号、分注、街注或角注内圈号码投注。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.SilverScholar, AchievementEmblem.RouletteWheel, 1, "局"),
                new AchievementDefinition("mc_sicbo_high_odds", "金盅围彩",
                    "在骰宝命中全骰、指定围骰、对子、围点或组合高赔彩门。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.GildedMaster, AchievementEmblem.DiceTriad, 1, "局"),
                new AchievementDefinition("mc_slots_big_hit", "金轴齐鸣",
                    "在经典老虎机中央线转出三枚同标大奖（樱桃、金铃、BAR 或红 7 三连）。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.GildedMaster, AchievementEmblem.TripleSeven, 1, "次"),
                new AchievementDefinition("mc_holdem_vip_win", "高额博弈",
                    "在德州扑克高额场（250/500）或贵宾场（500/1,000）赢下一手底池。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.GildedMaster, AchievementEmblem.PokerChipStar, 1, "手"),
                new AchievementDefinition("mc_all_ten_games", "十全十美 · 雅局宗师",
                    "在馆内全部 10 种桌游与机台玩法中均至少赢下一局。",
                    AchievementCategory.MacauConnoisseur, AchievementTier.ObsidianLegend, AchievementEmblem.DecagonLotus, 10, "种"),

                // === 4. 众生相与俱乐部 (ClubChronicles · 8 items) ===
                new AchievementDefinition("cc_gift_or_store", "礼遇贵宾",
                    "在大厅兑换一次 777 迎宾礼券，或在商店体验一次模拟充值到账。",
                    AchievementCategory.ClubChronicles, AchievementTier.BronzeJade, AchievementEmblem.GiftSeal, 1, "次"),
                new AchievementDefinition("cc_observe_five_tables", "巡场观澜",
                    "在「赌场」2D 俱乐部平面导览图中点击巡视至少 5 张不同桌台。",
                    AchievementCategory.ClubChronicles, AchievementTier.BronzeJade, AchievementEmblem.CompassRose, 5, "桌"),
                new AchievementDefinition("cc_unclaimed_pickup", "留桌余香",
                    "离桌后公共局结算获胜，重返原桌成功领取一次留桌待领赢款。",
                    AchievementCategory.ClubChronicles, AchievementTier.SilverScholar, AchievementEmblem.VaultKey, 1, "次"),
                new AchievementDefinition("cc_roadmap_dragon", "长龙见证者",
                    "见证任意百家乐或番摊牌桌累积走出至少 12 局珠盘与大路记录。",
                    AchievementCategory.ClubChronicles, AchievementTier.SilverScholar, AchievementEmblem.DragonScroll, 12, "局"),
                new AchievementDefinition("cc_patron_relief_10", "浮沉众生相",
                    "观察场内常驻赌客在破产离桌后累计领取 10 次 2,777 QM 救济金。",
                    AchievementCategory.ClubChronicles, AchievementTier.SilverScholar, AchievementEmblem.BalanceScale, 10, "次"),
                new AchievementDefinition("cc_rounds_50", "常驻雅客",
                    "累计在俱乐部完成 50 局已结算对局。",
                    AchievementCategory.ClubChronicles, AchievementTier.GildedMaster, AchievementEmblem.HourglassCrest, 50, "局"),
                new AchievementDefinition("cc_full_house_519", "座无虚席",
                    "在「专注」页调高客流至上限，见证 519 名赌客满场且排起长龙的盛况。",
                    AchievementCategory.ClubChronicles, AchievementTier.ObsidianLegend, AchievementEmblem.GrandPavilion, 519, "人"),
                new AchievementDefinition("cc_house_tycoon", "俱乐部大亨",
                    "观察赌场累计庄家净利与德州抽水总额突破 50,000 QM 币。",
                    AchievementCategory.ClubChronicles, AchievementTier.ObsidianLegend, AchievementEmblem.ClubMonogram, 50000, "QM"),

                PartyMedal(PartyHonor.FirstMatch, "联袂开席", "完成首场联机雅局。", AchievementTier.BronzeJade, AchievementEmblem.GrandPavilion, 1, "场"),
                PartyMedal(PartyHonor.FullTableChampion, "八方夺魁", "在以八人开场的联机雅局中夺冠。", AchievementTier.ObsidianLegend, AchievementEmblem.SovereignCrown, 1, "场"),
                PartyMedal(PartyHonor.Comeback, "一息翻盘", "曾在一手结算后低于初始筹码的 20%，最终夺冠。", AchievementTier.ObsidianLegend, AchievementEmblem.DragonStar, 1, "场"),
                PartyMedal(PartyHonor.Sweep, "一人满桌", "在联机雅局中赢下全桌筹码。", AchievementTier.ObsidianLegend, AchievementEmblem.LaurelThrone, 1, "场"),
                PartyMedal(PartyHonor.TournamentChampion, "盲阶之巅", "在开启自动涨盲的联机雅局中夺冠。", AchievementTier.GildedMaster, AchievementEmblem.BrassBell, 1, "场"),
                PartyMedal(PartyHonor.Extension, "再续三巡", "累计参与两次通过投票的加赛。", AchievementTier.SilverScholar, AchievementEmblem.HourglassCrest, 2, "次"),
                PartyMedal(PartyHonor.Flowers, "满席玫瑰", "在同一场联机雅局中收到十束鲜花。", AchievementTier.SilverScholar, AchievementEmblem.GiftSeal, 10, "束"),
                PartyMedal(PartyHonor.Eggs, "十全蛋艺", "在同一场联机雅局中收到十颗鸡蛋。", AchievementTier.SilverScholar, AchievementEmblem.DicePair, 10, "颗"),
                PartyMedal(PartyHonor.FirstPot, "首捧金池", "赢得首个联机德州底池。", AchievementTier.BronzeJade, AchievementEmblem.PokerChipStar, 1, "池")
            };
            return Array.AsReadOnly(items);
        }

        private static AchievementDefinition PartyMedal(PartyHonor honor, string title, string description,
            AchievementTier tier, AchievementEmblem emblem, int target, string unit) =>
            new AchievementDefinition("lan_" + honor, title, description, AchievementCategory.LanParty, tier, emblem, target, unit);
    }
}
