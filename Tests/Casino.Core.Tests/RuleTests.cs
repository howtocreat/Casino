using System;
using System.Collections.Generic;
using System.Linq;
using Casino;

internal static class RuleTests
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
            ("FloorPopulationQueuesAndPlayerPriority", TestFloorQueuesAndPopulation)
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
}
