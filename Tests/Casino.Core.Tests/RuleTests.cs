using System;
using System.Collections.Generic;
using System.Linq;
using Casino;

internal static partial class RuleTests
{
    private static int passed;

    private static int Main()
    {
        var suites = new (string Name, Action Run)[]
        {
            ("ShoePermutationAndHoldemHoleProbabilities", TestHoldemDeckProbabilities),
            ("StudHandFiveCardNoTwoCardStraight", TestStudHandEvaluation),
            ("HoldemStakesEntryAndWholeBankroll", TestHoldemStakesAndEntry),
            ("HoldemSidePotsSplitsAndRakeCap", TestHoldemPotsAndRake),
            ("BaccaratThirdCardAndPayouts", TestBaccaratRules),
            ("BlackjackSplitDoubleSurrender", TestBlackjackRules),
            ("SicBoRouletteSlotsHouseEdge", TestHouseGamesAndEdge),
            ("FloorNoticesReliefProfitBreakdown", TestFloorNoticesAndAccounting),
            ("FloorPopulationQueuesAndPlayerPriority", TestFloorQueuesAndPopulation),
            ("MacauRoadmapsBeadBigRoadAndHotCold", TestMacauRoadmaps),
            ("ChipRackFeltRefundAndLiveFloorRoadmaps", TestChipRackAndLiveFloorRoadmaps),
            ("HallOfHonorsCatalogProgressAndJsonPersistence", TestHallOfHonorsAndPersistence),
            ("ClubFloorBlueprintPersonasAndWealthStanding", TestBlueprintPersonasAndWealth),
            ("PhysicalChipStacksAndAutomaticChange", TestPhysicalChips),
            ("TournamentBlindIncreaseShortBlindAndElimination", TestTournament),
            ("EightPlayerSidePotsZeroRakeAndOddChip", TestEightPlayerPots),
            ("RecipientPrivacyTimeoutAndDisconnect", TestPartyPrivacy),
            ("PerRecipientWirePrivacy", TestPartyWirePrivacy),
            ("TransportAdmissionAndInvalidReplies", TestPartyTransportBoundaries),
            ("PhysicalChipsAcrossExtendedPlay", TestPartyChipStress),
            ("PartySocialSynchronization", TestPartySocial),
            ("NextHandCountdownAndReadiness", TestPartyNextHand),
            ("FreeTextChatAndCooldown", TestPartyChat),
            ("AvatarBlobAndInitialCosmetics", TestPartyAvatars),
            ("PartyExtensionAndRoomReset", TestPartyExtension),
            ("PartyHonorsAndProfileIsolation", TestPartyHonors),
            ("LoopbackTwoThroughEightPlayerMatches", TestLoopbackMatches),
            ("PersistentProfilesAndRecentThirtyHands", TestPartyProfiles),
            ("SoloCareerTotalsAndLegacyProfiles", TestSoloCareer),
            ("WireIndependentCareerPrivacy", TestDualCareerPrivacy),
            ("PartyV5InteractionAuthorization", TestPartyV5Items),
            ("PartyV5CosmeticUpdateBroadcast", TestPartyV5Cosmetics),
            ("PartyV5HistoryExtensionAndReconnect", TestPartyV5History),
            ("PartyV5MidMatchSpectatorsAndActionRejection", TestPartyV5Spectators),
            ("PartyV5PrivateBestHandAndPublicReplay", TestPartyV5BestHandAndReplay),
            ("AccountDefaultsPersistenceAndCorruptionRecovery", TestAccountPersistence),
            ("JincanExchangeAndSimulatedRecharge", TestJincanExchangeAndShop),
            ("CosmeticCatalogPurchaseAndEquip", TestCosmeticCatalog),
            ("PermanentPropPurchaseAndOwnership", TestPermanentProps),
            ("HonorJincanRewardsAndReset", TestHonorJincanRewards),
            ("TreasureExactBaseOdds", TestTreasureOdds),
            ("TreasureEpicAndLegendaryPity", TestTreasurePity),
            ("TreasureWishTargetAndFate", TestTreasureWish),
            ("TreasureStarlightAndHistory", TestTreasureStarlightAndHistory),
            ("TreasureBatchConservationAndRollback", TestTreasureAtomicity),
            ("LegacyAccountMigrationAndConcurrentDraws", TestLegacyAccountMigration),
            ("RepeatableSettlementMilestones", TestSettlementMilestones),
            ("ConcurrentAccountTransactions", TestConcurrentAccountTransactions)
        };

        foreach (var (name, run) in suites)
        {
            run();
            passed++;
            Console.WriteLine($"PASS [{passed}/{suites.Length}] {name}");
        }
        Console.WriteLine($"CASINO_CORE_TESTS PASS: {passed} suites.");
        return 0;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void TestHoldemDeckProbabilities()
    {
        var random = new Random(20261127);
        const int hands = 60_000;
        int pocketPairs = 0;
        int suited = 0;
        int adjacentRanks = 0;
        int aces = 0;
        int showdownStraights = 0;
        int showdowns = 0;
        var seenInHand = new HashSet<(int, Suit)>();

        for (int i = 0; i < hands; i++)
        {
            var players = new[]
            {
                ("P0", 500L), ("P1", 500L), ("P2", 500L), ("P3", 500L), ("P4", 500L)
            };
            var round = new HoldemRound(random, players, i % 5);
            seenInHand.Clear();
            foreach (var seat in round.Seats)
            {
                Require(seenInHand.Add((seat.Hole[0].Rank, seat.Hole[0].Suit)) &&
                        seenInHand.Add((seat.Hole[1].Rank, seat.Hole[1].Suit)),
                    "Duplicate hole card dealt in a single-deck Hold'em hand.");
            }

            Card a = round.Seats[0].Hole[0];
            Card b = round.Seats[0].Hole[1];
            if (a.Rank == b.Rank) pocketPairs++;
            if (a.Suit == b.Suit) suited++;
            int ra = StudHand.AceHigh(a.Rank);
            int rb = StudHand.AceHigh(b.Rank);
            if (Math.Abs(ra - rb) == 1 || (ra == 14 && rb == 2) || (rb == 14 && ra == 2))
                adjacentRanks++;
            if (a.Rank == 1) aces++;
            if (b.Rank == 1) aces++;

            // Sample full 7-card boards on a subset to verify 7-card straight frequency (~4.62% exact for Straight only, ~4.82% Straight+).
            if (i < 12_000)
            {
                while (round.Result == null)
                {
                    int turn = round.Turn;
                    var act = round.ToCall > 0 ? HoldemAction.Call : HoldemAction.Check;
                    Require(round.Act(turn, act), "Check/call failed during probability run.");
                }
                foreach (Card boardCard in round.Board)
                    Require(seenInHand.Add((boardCard.Rank, boardCard.Suit)), "Board duplicated a hole card.");
                showdowns++;
                int category = HoldemRound.BestHand(round.Seats[0].Hole, round.Board).Strength >> 24;
                if (category == 4)
                    showdownStraights++;
            }
        }

        double pairRate = (double)pocketPairs / hands;          // exact: 3/51 = 0.05882
        double suitedRate = (double)suited / hands;             // exact: 12/51 = 0.23529
        double adjacentRate = (double)adjacentRanks / hands;    // exact: 13*16 / 1326 = 208/1326 = 0.15686 (with A-2)
        double aceRate = (double)aces / (hands * 2);            // exact: 1/13 = 0.07692
        double straightRate = (double)showdownStraights / showdowns; // exact 7-card straight category: ~0.0462

        Require(Math.Abs(pairRate - 3.0 / 51.0) < 0.004, $"Pocket pair rate {pairRate:P2} drifted from 5.88%.");
        Require(Math.Abs(suitedRate - 12.0 / 51.0) < 0.006, $"Suited hole rate {suitedRate:P2} drifted from 23.53%.");
        Require(Math.Abs(adjacentRate - 208.0 / 1326.0) < 0.006, $"Connected hole rate {adjacentRate:P2} drifted from 15.69%.");
        Require(Math.Abs(aceRate - 1.0 / 13.0) < 0.004, $"Ace frequency {aceRate:P2} drifted from 7.69%.");
        Require(straightRate > 0.038 && straightRate < 0.055, $"7-card straight rate {straightRate:P2} drifted from ~4.62%.");
    }

    private static void TestStudHandEvaluation()
    {
        // Wheel straight A-2-3-4-5 beats trips and loses to 6-high straight.
        StudHand wheel = StudHand.Evaluate(
            new Card(1, Suit.Spades), new Card(2, Suit.Hearts), new Card(3, Suit.Clubs),
            new Card(4, Suit.Diamonds), new Card(5, Suit.Spades), breakTiesBySuit: false);
        StudHand sixHigh = StudHand.Evaluate(
            new Card(2, Suit.Spades), new Card(3, Suit.Hearts), new Card(4, Suit.Clubs),
            new Card(5, Suit.Diamonds), new Card(6, Suit.Spades), breakTiesBySuit: false);
        StudHand wrapAround = StudHand.Evaluate(
            new Card(12, Suit.Spades), new Card(13, Suit.Hearts), new Card(1, Suit.Clubs),
            new Card(2, Suit.Diamonds), new Card(3, Suit.Spades), breakTiesBySuit: false);
        Require(wheel.Name == "顺子" && sixHigh.Name == "顺子" && sixHigh.Strength > wheel.Strength,
            "Wheel straight ordering failed.");
        Require(wrapAround.Name == "高牌", "Wrap-around Q-K-A-2-3 must not count as a straight.");
    }

    private static void TestHoldemStakesAndEntry()
    {
        foreach (PokerStakes level in PokerStakes.Levels)
        {
            Require(!level.Admits(level.Minimum - 10), $"{level.Name} admitted below minimum.");
            Require(level.Admits(level.Minimum), $"{level.Name} rejected minimum.");
            if (!level.Unlimited)
            {
                Require(level.Admits(level.Maximum), $"{level.Name} rejected maximum.");
                Require(!level.Admits(level.Maximum + 10), $"{level.Name} admitted above maximum.");
                Require(level.Range == $"{level.Minimum:N0}–{level.Maximum:N0}",
                    $"{level.Name} range label {level.Range} disagreed with Minimum/Maximum.");
            }
        }
        Require(PokerStakes.ChipsFor(12_347m) == 1234, "Whole-balance chip conversion should round down to 10-QM chips.");
        Require(PokerStakes.Levels[4].Admits(2_147_483_657m) && PokerStakes.ChipsFor(2_147_483_657m) == 214_748_365L,
            "The unlimited VIP room must admit and count the entire bankroll above the 32-bit bet limit.");
    }

    private static void TestHoldemPotsAndRake()
    {
        var random = new Random(99);
        var round = new HoldemRound(random, new[] { ("Short", 100L), ("Mid", 300L), ("Deep", 600L) }, 0, 1, 2, chargeRake: true);
        Require(round.Act(0, HoldemAction.Raise, 100), "Short all-in failed.");
        Require(round.Act(1, HoldemAction.Raise, 300), "Mid re-shove failed.");
        Require(round.Act(2, HoldemAction.Call), "Deep call failed.");
        Require(round.Result != null && round.Showdown, "Three-way all-in did not reach showdown.");
        Require(round.Seats.Sum(s => s.Chips) + round.Rake == 1000, "Side-pot settlement did not conserve chips.");
        Require(round.Seats.All(s => !s.Folded && s.HandName.Length > 0), "Showdown seats must record their 5-card hand name.");
        Require(round.Rake <= 6 * 2, "Total rake exceeded 2 BB per winning player.");
        Require(100m * WagerLimits.ChipSize + round.Result.Profit == round.Seats[0].Chips * WagerLimits.ChipSize,
            "The seat stack and player wallet result disagree after all-in side-pot settlement.");
    }

    private static void TestBaccaratRules()
    {
        Require(BaccaratRound.BankerDraws(3, 7) && !BaccaratRound.BankerDraws(3, 8), "Banker 3 vs 8 rule failed.");
        Require(BaccaratRound.BankerDraws(4, 2) && !BaccaratRound.BankerDraws(4, 1) && !BaccaratRound.BankerDraws(4, 8), "Banker 4 rule failed.");
        Require(BaccaratRound.BankerDraws(5, 4) && !BaccaratRound.BankerDraws(5, 3), "Banker 5 rule failed.");
        Require(BaccaratRound.BankerDraws(6, 6) && !BaccaratRound.BankerDraws(6, 5) && !BaccaratRound.BankerDraws(6, null), "Banker 6 rule failed.");

        var rules = new CasinoRules(new Random(42));
        for (int i = 0; i < 500; i++)
        {
            BaccaratRound hand = rules.Baccarat(100m, BaccaratBet.Banker);
            Require(hand.PlayerScore >= 0 && hand.PlayerScore <= 9 && hand.BankerScore >= 0 && hand.BankerScore <= 9, "Baccarat score out of range.");
        }
    }

    private static void TestBlackjackRules()
    {
        var rules = new CasinoRules(new Random(77));
        int naturals = 0;
        for (int i = 0; i < 600; i++)
        {
            BlackjackRound hand = rules.StartBlackjack(100m, 5000m);
            if (hand.IsFinished)
            {
                if (hand.PlayerNatural) naturals++;
                continue;
            }
            if (hand.CanSurrender && i % 11 == 0)
            {
                hand.Surrender();
                Require(hand.IsFinished && hand.Result.Profit == -50m, "Surrender must lose half wager.");
                continue;
            }
            if (hand.CanDouble && i % 5 == 0)
            {
                hand.Double();
                Require(hand.IsFinished && Math.Abs(hand.Result.Profit) <= 200m, "Double down did not settle one card.");
                continue;
            }
            while (!hand.IsFinished)
            {
                if (hand.CurrentHand.Score < 17)
                    hand.Hit();
                else
                    hand.Stand();
            }
        }
        Require(naturals > 10, "Expected natural blackjacks across 600 hands.");
    }

    private static void TestHouseGamesAndEdge()
    {
        var rules = new CasinoRules(new Random(314159));
        var red = CasinoRules.RouletteOptions.First(o => o.Kind == RouletteBet.Red);
        decimal rouletteNet = 0;
        const int spins = 40_000;
        for (int i = 0; i < spins; i++)
            rouletteNet += rules.Roulette(10m, red).Result.Profit;
        double edge = (double)(-rouletteNet / (spins * 10m)); // exact single-zero edge: 1/37 = 2.70%
        Require(edge > 0.012 && edge < 0.042, $"Single-zero roulette house edge {edge:P2} drifted from 2.70%.");

        var big = CasinoRules.SicBoOptions.First(o => o.Kind == SicBoBet.Big);
        decimal sicBoNet = 0;
        for (int i = 0; i < spins; i++)
            sicBoNet += rules.SicBo(10m, big).Result.Profit;
        double sicBoEdge = (double)(-sicBoNet / (spins * 10m)); // exact Big/Small edge: 1/36 = 2.78%
        Require(sicBoEdge > 0.010 && sicBoEdge < 0.045, $"Sic Bo Big house edge {sicBoEdge:P2} drifted from 2.78%.");
    }

    private static void TestFloorNoticesAndAccounting()
    {
        var floor = new CasinoFloor(515);
        CasinoTable slots = floor.Tables.First(t => t.Game == GameKind.Slots);
        floor.ReportWin("你", slots, 8000m, 100m, 0);
        floor.Tick(0, compact: true);
        Require(floor.Notice?.Winner == "你", "Player big win should display immediately.");
        Require(floor.NoticeEndsAt - floor.NoticeStartedAt == 3.0, "Notice must stay visible for 3 seconds even in compact mode.");
        floor.Tick(2.9, compact: true);
        Require(floor.Notice != null, "Notice disappeared before 3 seconds.");
        floor.Tick(3.0, compact: true);
        Require(floor.Notice == null, "Notice did not clear at 3 seconds.");

        // Relief must NOT reduce casino Profit, and per-game house profit must sum to HouseGamesProfit.
        CasinoPatron broke = floor.Patrons.First(p => p.Table == null);
        broke.Wallet = 0m;
        Require(broke.ClaimRelief(), "Idle broke patron could not claim relief.");
        floor.RecordHouseProfit(GameKind.Baccarat, -500m); // bettor lost 500 -> house +500
        floor.RecordHouseProfit(GameKind.Roulette, 200m);  // bettor won 200 -> house -200
        Require(floor.ReliefIssued >= CasinoFloor.ReliefAmount, "Relief issued was not tracked.");
        Require(floor.HouseProfit(GameKind.Baccarat) == 500m && floor.HouseProfit(GameKind.Roulette) == -200m,
            "Per-game house breakdown mismatch.");
        Require(floor.HouseGamesProfit == 300m && floor.Profit == 300m + floor.PokerRake,
            "Casino net profit must equal house games + poker rake without subtracting relief.");
    }

    private static void TestFloorQueuesAndPopulation()
    {
        var floor = new CasinoFloor(808);
        Require(floor.Tables.Count == 86 && floor.GameTableCount(GameKind.Slots) == 20 &&
                floor.GameTableCount(GameKind.Holdem) == 10 &&
                Enum.GetValues(typeof(GameKind)).Cast<GameKind>()
                    .Where(g => g != GameKind.Slots && g != GameKind.Holdem)
                    .All(g => floor.GameTableCount(g) == 7),
            "Expected 86 tables/machines: 20 Slots, 10 Hold'em, and 7 tables for each other game.");
        int maxAllowed = floor.SeatCapacity * 3 / 2;
        Require(floor.MaximumPatrons == maxAllowed && floor.SeatCapacity == 346 && maxAllowed == 519,
            "Maximum patrons should be 1.5x seat capacity (519 of 346 seats).");
        Require(floor.SetPatronCount(-5, 0) == 0 && floor.Patrons.Count == 0, "Floor should allow 0 patrons and clamp negatives to 0.");
        floor.Tick(1.0, compact: true);
        floor.Tick(3.0, compact: true);
        Require(floor.Patrons.Count == 0, "Zero-patron floor failed during ticks.");
        Require(floor.SetPatronCount(999, 3.0) == maxAllowed && floor.Patrons.Count == maxAllowed,
            "Floor allowed more than 1.5x seat capacity.");

        // Regression for broke patrons (< 10 QM) trapped at a busy communal table or waiting in a crowded 519-patron lobby:
        floor.Tick(6.5, compact: true);
        CasinoPatron seatedBroke = floor.Patrons.First(p => p.Table != null && !p.Table.IsPlaying(p));
        seatedBroke.Wallet = 5m;
        seatedBroke.PokerChips = 0;
        CasinoPatron lobbyBroke = floor.Patrons.First(p => p.Table == null);
        lobbyBroke.Wallet = 7m;
        int claimsBefore = seatedBroke.ReliefClaims + lobbyBroke.ReliefClaims;
        floor.Tick(6.75, compact: true);
        Require(seatedBroke.Table == null && seatedBroke.Funds == 2782m &&
                lobbyBroke.Funds == 2784m &&
                seatedBroke.ReliefClaims + lobbyBroke.ReliefClaims == claimsBefore + 2,
            "Settled patrons below 10 QM did not immediately leave their table and claim 2,777 QM relief.");

        // Crowd slots (20 single-seat machines) with 519 patrons by boosting everyone's slot interest and ticking.
        foreach (CasinoPatron patron in floor.Patrons)
        {
            for (int g = 0; g < patron.Interests.Length; g++)
                patron.Interests[g] = g == (int)GameKind.Slots ? 5.0 : 0.0;
            patron.ReadyAt = 0;
        }
        bool sawQueue = false;
        for (int t = 1; t <= 40; t++)
        {
            floor.Tick(7.0 + t * 0.7, compact: true);
            Require(floor.Patrons.All(p => p.Funds >= WagerLimits.Minimum(CasinoPage.Slots)),
                "A patron lingered below 10 QM without claiming relief.");
            if (floor.QueueLength(GameKind.Slots) > 0)
                sawQueue = true;
        }
        Require(sawQueue, "Crowded floor never formed a queue on full slot machines.");

        // Player priority: on an idle full slot machine, TrimForPlayer vacates the seat immediately and puts the patron at the front of the queue.
        CasinoTable machine = floor.Tables.First(t => t.Game == GameKind.Slots);
        double time = 40;
        while (machine.IsBusy)
            floor.Tick(time += 0.3, compact: true);
        if (machine.Guests.Count == 0)
        {
            CasinoPatron extra = floor.Patrons.First(p => p.Table == null);
            extra.ReadyAt = 0;
            floor.Tick(time += 1.4, compact: true);
        }
        if (machine.Guests.Count == 1)
        {
            CasinoPatron bumped = machine.Guests[0];
            floor.TrimForPlayer(machine, time);
            Require(machine.Guests.Count == 0 && floor.QueuePosition(bumped) == 1,
                "Player priority did not immediately vacate the seat and place the bumped patron first in queue.");
        }

        // Shrinking back to 0 cleanly drains active patrons without leaving orphaned seats.
        Require(floor.SetPatronCount(0, time) == 0 && floor.Patrons.Count == 0, "Could not shrink patron count to 0.");
        for (int i = 0; i < 40; i++)
            floor.Tick(time += 0.5, compact: true);
        Require(floor.Tables.All(t => t.Guests.Count == 0), "Departed patrons remained seated after rounds ended.");
    }

    private static void TestMacauRoadmaps()
    {
        Require(typeof(TableRoadmap).Assembly == typeof(CasinoRules).Assembly &&
                !typeof(TableRoadmap).Assembly.GetReferencedAssemblies().Any(a => a.Name.StartsWith("UnityEngine", StringComparison.Ordinal)),
            "TableRoadmap must live alongside CasinoRules with zero UnityEngine references.");

        // 1. Baccarat Bead Plate & Big Road (opening tie, 8-streak Banker dragon tail, embedded tie, Player streak)
        var bacRoadmap = new TableRoadmap(GameKind.Baccarat);
        bacRoadmap.RecordBaccarat(BaccaratBet.Tie, 6);
        for (int i = 0; i < 8; i++)
            bacRoadmap.RecordBaccarat(BaccaratBet.Banker, 8, bankerPair: i == 0, playerPair: i == 2);
        bacRoadmap.RecordBaccarat(BaccaratBet.Tie, 7);
        bacRoadmap.RecordBaccarat(BaccaratBet.Player, 9);
        bacRoadmap.RecordBaccarat(BaccaratBet.Player, 7);

        Require(bacRoadmap.TotalRecorded == 12 && bacRoadmap.BankerWins == 8 && bacRoadmap.PlayerWins == 2 &&
                bacRoadmap.Ties == 2 && bacRoadmap.BankerPairs == 1 && bacRoadmap.PlayerPairs == 1,
            "Baccarat roadmap tallies mismatch.");

        BeadPlateCell[,] bead = bacRoadmap.BuildBeadPlate(8, 6);
        Require(bead[0, 0].Side == RoadmapSide.Tie && bead[0, 1].Side == RoadmapSide.Banker && bead[0, 1].BankerPair &&
                bead[0, 3].PlayerPair && bead[1, 0].Side == RoadmapSide.Banker && bead[1, 5].Side == RoadmapSide.Player,
            "Bead Plate did not fill top-to-bottom, left-to-right with pair markers.");

        BigRoadCell[,] big = bacRoadmap.BuildBigRoad(14, 6);
        // Opening tie attaches to first Banker at (0,0); 8 Bankers fill (0,0)..(0,5) then Dragon Tail turns right to (1,5) and (2,5)!
        Require(big[0, 0].Side == RoadmapSide.Banker && big[0, 0].TieCount == 1 &&
                big[0, 5].Side == RoadmapSide.Banker &&
                big[1, 5].Side == RoadmapSide.Banker &&
                big[2, 5].Side == RoadmapSide.Banker && big[2, 5].TieCount == 1 &&
                big[1, 0].Side == RoadmapSide.Player && big[1, 1].Side == RoadmapSide.Player,
            "Big Road failed tie accumulation or Dragon Tail L-turn placement.");

        var blockedRoad = new TableRoadmap(GameKind.Baccarat);
        blockedRoad.RecordBaccarat(BaccaratBet.Tie, playerPair: true);
        for (int i = 0; i < 8; i++)
            blockedRoad.RecordBaccarat(BaccaratBet.Banker);
        for (int i = 0; i < 10; i++)
            blockedRoad.RecordBaccarat(BaccaratBet.Player);
        blockedRoad.RecordBaccarat(BaccaratBet.Tie, bankerPair: true);
        var blockedBig = blockedRoad.BuildBigRoad();
        Require(blockedBig[0, 0].PlayerPair && blockedBig[6, 4].Side == RoadmapSide.Player &&
                blockedBig[6, 4].BankerPair && blockedBig[3, 5].IsEmpty,
            "A tail blocked above the bottom must stay horizontal and both opening and trailing ties must keep pair markers.");

        // 2. Fan-Tan Bead Plate & Big Road
        var fanRoadmap = new TableRoadmap(GameKind.FanTan);
        foreach (int rem in new[] { 3, 3, 1, 4, 4, 4, 2 })
            fanRoadmap.RecordFanTan(rem);
        Require(fanRoadmap.Fan1Count == 1 && fanRoadmap.Fan2Count == 1 && fanRoadmap.Fan3Count == 2 && fanRoadmap.Fan4Count == 3,
            "Fan-Tan counts mismatch.");
        BigRoadCell[,] fanBig = fanRoadmap.BuildBigRoad(10, 6);
        Require(fanBig[0, 0].Side == RoadmapSide.Fan3 && fanBig[0, 1].Side == RoadmapSide.Fan3 &&
                fanBig[1, 0].Side == RoadmapSide.Fan1 &&
                fanBig[2, 0].Side == RoadmapSide.Fan4 && fanBig[2, 2].Side == RoadmapSide.Fan4 &&
                fanBig[3, 0].Side == RoadmapSide.Fan2,
            "Fan-Tan Big Road columns mismatch.");

        // 3. Roulette 20-spin trend strip & hot/cold numbers
        var rlRoadmap = new TableRoadmap(GameKind.Roulette);
        for (int i = 0; i < 25; i++)
            rlRoadmap.RecordRoulette(i % 5 == 0 ? 17 : i == 1 ? 0 : (i % 18) + 1);
        var recentRl = rlRoadmap.GetRecentRoulette(20);
        Require(recentRl.Count == 20 && rlRoadmap.TotalRecorded == 25 &&
                rlRoadmap.RouletteZeroCount == 1 &&
                rlRoadmap.RouletteRedCount + rlRoadmap.RouletteBlackCount + rlRoadmap.RouletteZeroCount == 25,
            "Roulette 20-round strip or color counts mismatch.");
        Require(rlRoadmap.GetRouletteHotNumbers(4)[0].Key == 17 && rlRoadmap.GetRouletteColdNumbers(4)[0].Count == 0,
            "Roulette hot/cold statistics mismatch.");

        // 4. Sic Bo 20-roll trend strip & hot/cold faces/totals
        var sbRoadmap = new TableRoadmap(GameKind.SicBo);
        for (int i = 0; i < 24; i++)
        {
            if (i % 6 == 0) sbRoadmap.RecordSicBo(6, 6, 6);
            else if (i % 2 == 0) sbRoadmap.RecordSicBo(6, 5, 4);
            else sbRoadmap.RecordSicBo(1, 2, 3);
        }
        var recentSb = sbRoadmap.GetRecentSicBo(20);
        Require(recentSb.Count == 20 && sbRoadmap.SicBoTripleCount == 4 &&
                sbRoadmap.SicBoBigCount + sbRoadmap.SicBoSmallCount + sbRoadmap.SicBoTripleCount == 24 &&
                sbRoadmap.GetSicBoHotFaces(3)[0].Key == 6,
            "Sic Bo 20-round strip or hot/cold faces mismatch.");
    }

    private static void TestChipRackAndLiveFloorRoadmaps()
    {
        Require(WagerLimits.ChipRack.SequenceEqual(new[] { 10, 50, 100, 500, 1000, 5000, 25000 }) &&
                !WagerLimits.IsPlaque(1000) && WagerLimits.IsPlaque(5000) && WagerLimits.IsPlaque(25000),
            "Macau chip rack denominations or VIP plaque threshold mismatch.");
        Require(WagerLimits.DecomposeChips(31660, 8).SequenceEqual(new[] { 25000, 5000, 1000, 500, 100, 50, 10 }),
            "Chip stack decomposition mismatch.");

        var extra = new AdditionalCasinoRules(new Random(2027));
        bool sawPoint = false;
        for (int i = 0; i < 40; i++)
        {
            var craps = extra.Start(GameKind.Craps, 50m, "Pass");
            if (craps.Result == null)
            {
                Require(craps.CrapsPoint is 4 or 5 or 6 or 8 or 9 or 10, "Active Craps round must expose established point 4/5/6/8/9/10.");
                sawPoint = true;
                while (craps.Result == null)
                    craps.Act("Roll");
            }
        }
        Require(sawPoint, "Expected at least one established Craps point.");

        var fanTan = extra.Start(GameKind.FanTan, 20m, "2:0");
        int expectedRem = fanTan.FanTanTotalBeads % 4 == 0 ? 4 : fanTan.FanTanTotalBeads % 4;
        Require(fanTan.FanTanTotalBeads >= 24 && fanTan.FanTanTotalBeads < 104 && fanTan.FanTanRemainder == expectedRem,
            "Fan-Tan total jade beads did not reconcile with remainder.");

        // Communal table ticket merging, partial/full right-click chip refund, staggered AI bets, and live floor roadmaps
        var floor = new CasinoFloor(909);
        for (int t = 1; t <= 120; t++)
            floor.Tick(t * 0.4, compact: true);

        foreach (GameKind kind in new[] { GameKind.Baccarat, GameKind.FanTan, GameKind.Roulette, GameKind.SicBo })
        {
            int recorded = floor.Tables.Where(tb => tb.Game == kind).Sum(tb => tb.Roadmap.TotalRecorded);
            Require(recorded > 0, $"Floor tables for {kind} did not record settled rounds into TableRoadmap.");
        }

        CasinoTable bacTable = floor.Tables.First(tb => tb.Game == GameKind.Baccarat);
        bacTable.Held = true;
        double now = 60.0;
        while (!bacTable.CanBet(now))
            floor.Tick(now += 0.3, compact: true);
        var bet1 = new HouseBet(300, "庄", BaccaratBet.Banker, null, null, null);
        var bet2 = new HouseBet(200, "庄", BaccaratBet.Banker, null, null, null);
        Require(bacTable.PlacePlayerBet(bet1, now) && bacTable.PlacePlayerBet(bet2, now) &&
                bacTable.PlayerTickets.Count == 1 && bacTable.PlayerReserved == 500m,
            "Same-spot player bets should merge cleanly.");
        Require(bacTable.RefundPlayerBet("Banker", 200, now) == 200 && bacTable.PlayerReserved == 300m,
            "Partial chip refund above minimum failed.");
        Require(bacTable.RefundPlayerBet("Banker", 200, now) == 300 && bacTable.PlayerReserved == 0m && bacTable.PlayerTickets.Count == 0,
            "Refund dropping below table minimum must remove the entire sub-minimum bet.");
    }

    private static void TestHallOfHonorsAndPersistence()
    {
        Require(typeof(AchievementTracker).Assembly == typeof(CasinoRules).Assembly &&
                typeof(FloorBlueprint).Assembly == typeof(CasinoRules).Assembly &&
                !typeof(AchievementTracker).Assembly.GetReferencedAssemblies().Any(a => a.Name.StartsWith("UnityEngine", StringComparison.Ordinal)),
            "AchievementTracker and FloorBlueprint must remain in Casino.Core with zero UnityEngine references.");

        var catalog = AchievementTracker.Catalog.Where(definition => definition.Category != AchievementCategory.LanParty).ToArray();
        Require(catalog.Length == 32 &&
                catalog.Select(a => a.Id).Distinct().Count() == 32 &&
                catalog.Select(a => a.Emblem).Distinct().Count() == 32,
            "Expected 32 unique achievements with 32 distinct vector emblems.");

        foreach (AchievementCategory cat in Enum.GetValues(typeof(AchievementCategory)))
            if (cat != AchievementCategory.LanParty)
                Require(catalog.Count(a => a.Category == cat) == 8, $"Category {cat} should contain 8 achievements.");

        Require(catalog.Count(a => a.Tier == AchievementTier.BronzeJade) == 8 &&
                catalog.Count(a => a.Tier == AchievementTier.SilverScholar) == 10 &&
                catalog.Count(a => a.Tier == AchievementTier.GildedMaster) == 8 &&
                catalog.Count(a => a.Tier == AchievementTier.ObsidianLegend) == 6,
            "Tier distribution across the 32 achievements did not match 8/10/8/6.");

        string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "casino-honors-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var tracker = new AchievementTracker(tempDir);
            DateTimeOffset t0 = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

            // 1. Gift/Store, Table Observations & Unclaimed Pickup
            tracker.RecordGiftOrStore(t0);
            for (int id = 0; id < 5; id++)
                tracker.ObserveTableInspection(id, t0);
            tracker.RecordUnclaimedPickup(500m, t0);
            Require(tracker.IsUnlocked("cc_gift_or_store") &&
                    tracker.IsUnlocked("cc_observe_five_tables") &&
                    tracker.IsUnlocked("cc_unclaimed_pickup"),
                "Club interaction achievements failed to unlock.");

            var tickets = new AchievementTracker();
            var rules = new CasinoRules(new Random(95));
            BaccaratRound natural = Enumerable.Range(0, 1000).Select(_ => rules.Baccarat(200m, BaccaratBet.Player))
                .First(hand => hand.Winner == BaccaratBet.Player && hand.PlayerCards.Count == 2 && hand.PlayerScore == 9 &&
                    hand.BankerCards[0].Rank == hand.BankerCards[1].Rank);
            var pairBet = new HouseBet(200, "pair", BaccaratBet.BankerPair, null, null, null);
            var win = new RoundResult(GameKind.Baccarat, 200, natural.Profit(pairBet.Baccarat, pairBet.Amount));
            tickets.RecordRound(AchievementRoundContext.ForCommunal(win, natural, new[] { pairBet }));
            Require(tickets.IsUnlocked("cm_baccarat_pair_tie") && !tickets.IsUnlocked("cm_baccarat_natural9"),
                "A winning pair must not grant the unrelated winning main-hand natural-nine honor.");

            var playerBet = new HouseBet(200, "player", BaccaratBet.Player, null, null, null);
            var losingBanker = new HouseBet(500, "banker", BaccaratBet.Banker, null, null, null);
            var netLoss = new RoundResult(GameKind.Baccarat, 700,
                natural.Profit(playerBet.Baccarat, playerBet.Amount) + natural.Profit(losingBanker.Baccarat, losingBanker.Amount));
            Require(netLoss.Outcome == RoundOutcome.Loss, "Mixed tickets must produce a net loss in this regression.");
            tickets.RecordRound(AchievementRoundContext.ForCommunal(netLoss, natural, new[] { playerBet, losingBanker }));
            Require(tickets.IsUnlocked("cm_baccarat_natural9") && tickets.CurrentWinStreak == 0,
                "Winning a natural-nine ticket must grant its honor even when the match has a net loss.");

            // 2. Streaks, Wager, Multi-Game Mastery & Specific Table Feats
            GameKind[] allTen = (GameKind[])Enum.GetValues(typeof(GameKind));
            for (int i = 0; i < allTen.Length; i++)
            {
                tracker.RecordRound(new AchievementRoundContext
                {
                    Game = allTen[i],
                    Wager = 6000m,
                    Profit = i == 0 ? 25000m : 500m,
                    Outcome = RoundOutcome.Win,
                    IsBaccaratNatural9Win = allTen[i] == GameKind.Baccarat,
                    IsBaccaratBonusBetWin = allTen[i] == GameKind.Baccarat,
                    IsBlackjackNaturalWin = allTen[i] == GameKind.Blackjack,
                    IsBlackjackSplitOrDoubleWin = allTen[i] == GameKind.Blackjack,
                    IsWarChallengeWin = allTen[i] == GameKind.CasinoWar,
                    FiveCardCategory = allTen[i] == GameKind.Holdem ? 8 : -1,
                    HoldemBigBlind = allTen[i] == GameKind.Holdem ? 1000 : 0,
                    CrapsEstablishedPoint = allTen[i] == GameKind.Craps ? 6 : 0,
                    IsRouletteInsideHit = allTen[i] == GameKind.Roulette,
                    IsSicBoHighOddsHit = allTen[i] == GameKind.SicBo,
                    SlotPayoutMultiplier = allTen[i] == GameKind.Slots ? 50 : 0
                }, t0.AddMinutes(i + 1));
            }

            Require(tracker.IsUnlocked("cm_first_hand") &&
                    tracker.IsUnlocked("cm_baccarat_natural9") &&
                    tracker.IsUnlocked("cm_baccarat_pair_tie") &&
                    tracker.IsUnlocked("cm_blackjack_natural") &&
                    tracker.IsUnlocked("cm_blackjack_split_win") &&
                    tracker.IsUnlocked("cm_war_challenge") &&
                    tracker.IsUnlocked("cm_holdem_monster") &&
                    tracker.IsUnlocked("cm_royal_flush_or_quads") &&
                    tracker.IsUnlocked("cl_streak_3") &&
                    tracker.IsUnlocked("cl_streak_6") &&
                    tracker.IsUnlocked("cl_wager_50k") &&
                    tracker.IsUnlocked("cl_single_win_2k") &&
                    tracker.IsUnlocked("cl_single_win_20k") &&
                    tracker.IsUnlocked("mc_fantan_win") &&
                    tracker.IsUnlocked("mc_three_games") &&
                    tracker.IsUnlocked("mc_all_ten_games") &&
                    tracker.IsUnlocked("mc_craps_point_win") &&
                    tracker.IsUnlocked("mc_roulette_inside") &&
                    tracker.IsUnlocked("mc_sicbo_high_odds") &&
                    tracker.IsUnlocked("mc_slots_big_hit") &&
                    tracker.IsUnlocked("mc_holdem_vip_win"),
                "Expected card mastery, chip legend, and Macau connoisseur feats to unlock.");

            // 3. Floor Ecosystem Observation (Richest #1, 519 Full House + Queue, Dragon Road, Relief 10x, House Tycoon)
            var floor = new CasinoFloor(2026);
            for (int r = 0; r < 12; r++)
                floor.Tables.First(t => t.Game == GameKind.Baccarat).Roadmap.RecordBaccarat(BaccaratBet.Banker, 8);
            floor.RecordHouseProfit(GameKind.Baccarat, -55_000m); // house +55,000
            for (int k = 0; k < 10; k++)
            {
                CasinoPatron idle = floor.Patrons.First(p => p.Table == null);
                idle.Wallet = 0m;
                Require(idle.ClaimRelief(), "Relief claim setup failed.");
            }
            floor.SetPatronCount(519, 10.0);
            foreach (CasinoPatron p in floor.Patrons)
            {
                for (int g = 0; g < p.Interests.Length; g++)
                    p.Interests[g] = g == (int)GameKind.Slots ? 5.0 : 0.0;
                p.ReadyAt = 0;
            }
            for (int step = 1; step <= 8; step++)
                floor.Tick(10.0 + step * 1.4, compact: true);

            tracker.ObserveBalanceAndFloor(500_000m, floor, t0.AddMinutes(30));
            Require(tracker.IsUnlocked("cl_bankroll_25k") &&
                    tracker.IsUnlocked("cl_bankroll_100k") &&
                    tracker.IsUnlocked("cl_richest_on_floor") &&
                    tracker.IsUnlocked("cc_roadmap_dragon") &&
                    tracker.IsUnlocked("cc_patron_relief_10") &&
                    tracker.IsUnlocked("cc_full_house_519") &&
                    tracker.IsUnlocked("cc_house_tycoon"),
                "Floor ecosystem observation achievements failed to unlock.");

            // Finish remaining 40 rounds to unlock cc_rounds_50 -> all 32/32 unlocked!
            for (int extraRound = 0; extraRound < 40; extraRound++)
            {
                tracker.RecordRound(new AchievementRoundContext
                {
                    Game = GameKind.Slots,
                    Wager = 10m,
                    Profit = -10m,
                    Outcome = RoundOutcome.Loss
                }, t0.AddMinutes(40));
            }
            Require(tracker.UnlockedCount == 32 && tracker.CurrentWinStreak == 0 && tracker.BestWinStreak == 10,
                $"Expected all 32 achievements unlocked (got {tracker.UnlockedCount}/32).");

            // 4. Reload from achievements.json & verify persistence, filters, and ResetAll
            Require(System.IO.File.Exists(tracker.FilePath), "achievements.json was not written to disk.");
            var reloaded = new AchievementTracker(tempDir);
            Require(reloaded.UnlockedCount == 32 &&
                    reloaded.TotalSettledRounds == 50 &&
                    reloaded.PendingToastCount == 0 &&
                    reloaded.GetAllStatuses(AchievementCategory.CardMastery, true).Count == 8 &&
                    !string.IsNullOrEmpty(reloaded.GetStatus("cm_first_hand").FormattedUnlockedLocalTime),
                "Reloaded AchievementTracker did not preserve all 32 unlocked honors and metadata.");

            reloaded.ResetAll();
            var afterReset = new AchievementTracker(tempDir);
            Require(reloaded.UnlockedCount == 0 && afterReset.UnlockedCount == 0 && afterReset.TotalSettledRounds == 0,
                "ResetAll did not clear achievements both in memory and in achievements.json.");
        }
        finally
        {
            if (System.IO.Directory.Exists(tempDir))
                System.IO.Directory.Delete(tempDir, true);
        }
    }

    private static void TestBlueprintPersonasAndWealth()
    {
        var floor = new CasinoFloor(303);
        var placements = FloorBlueprint.BuildPlacements(floor.Tables);
        Require(placements.Count == 86 &&
                placements.Select(p => p.Table.Id).Distinct().Count() == 86 &&
                placements.Count(p => p.Zone == ClubZone.MainConcourse) == 28 &&
                placements.Count(p => p.Zone == ClubZone.PavilionSalon) == 28 &&
                placements.Count(p => p.Zone == ClubZone.GoldenReelArcade) == 20 &&
                placements.Count(p => p.Zone == ClubZone.HoldemRooms) == 10 &&
                placements.All(p => p.Zone == FloorBlueprint.ZoneFor(p.Table.Game)) &&
                FloorBlueprint.Describe(ClubZone.MainConcourse).Title == "主厅综合区" &&
                FloorBlueprint.Describe(ClubZone.HoldemRooms).Title == "贵宾扑克厅" &&
                FloorBlueprint.Describe(ClubZone.PavilionSalon).Title == "传统骰轮厅" &&
                FloorBlueprint.Describe(ClubZone.GoldenReelArcade).Title == "电子机台廊" &&
                FloorBlueprint.DisplayZoneOrder.Length == 4 &&
                placements.All(p => p.NormalizedX >= 0f && p.NormalizedX <= 1f && p.NormalizedY >= 0f && p.NormalizedY <= 1f),
            "2D Club Blueprint placements did not cover all 86 tables across the 4 zones.");

        floor.SetPatronCount(120, 0);
        var labels = floor.Patrons.Select(p => p.PersonaLabel).Distinct().ToHashSet();
        Require(floor.Patrons.All(p => !string.IsNullOrWhiteSpace(p.PersonaLabel) && !string.IsNullOrWhiteSpace(p.PersonaSummary)) &&
                labels.Contains("观望名流") &&
                (labels.Contains("搏杀派") || labels.Contains("紧凶派")) &&
                labels.Contains("稳健客"),
            "Resident patrons did not produce expected Chinese personality labels.");

        decimal richestGuestFunds = floor.Patrons.Max(p => p.Funds);
        WealthStanding topStanding = floor.ComputeWealthStanding(richestGuestFunds + 100m);
        WealthStanding tiedStanding = floor.ComputeWealthStanding(richestGuestFunds);
        WealthStanding bottomStanding = floor.ComputeWealthStanding(0m);
        Require(tiedStanding.SharesFirstPlace &&
                tiedStanding.SurpassedPatrons == floor.Patrons.Count(patron => patron.Funds < richestGuestFunds),
            "Tied patrons must share first place without being counted as surpassed.");
        Require(topStanding.Rank == 1 && topStanding.IsFirstOverall && topStanding.TotalParticipants == 121 &&
                bottomStanding.Rank == 121 && !bottomStanding.IsFirstOverall && bottomStanding.DeficitToNext > 0m,
            "WealthStanding ranking calculation failed.");

        floor.SetPatronCount(0, 1.0);
        WealthStanding soloStanding = floor.ComputeWealthStanding(10_000m);
        Require(soloStanding.Rank == 1 && soloStanding.TotalParticipants == 1 && soloStanding.IsFirstOverall,
            "WealthStanding with 0 patrons should rank player #1 of 1.");
    }
}
