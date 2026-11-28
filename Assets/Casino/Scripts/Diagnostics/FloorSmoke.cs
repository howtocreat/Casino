#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine.UIElements;

namespace Casino
{
    public static class FloorSmoke
    {
        public static void Run()
        {
            TestVenue();
            TestRelief();
            TestPoker();
            TestEntry();
            TestPokerEntry();
            TestFocusControlsAndResume();
            TestIncrementalUiFeltRoadmapsAndSettings();
            TestV200SequencerBlueprintHonorsAndPersonas();
            UnityEngine.Debug.Log("CASINO_FLOOR_SMOKE PASS: 2.0.0 verified — DealSequencer multi-step suspense & safe interruption, 2D 86-table Club Blueprint Map, 32-honor Hall of Honors with vector octagonal medals & achievements.json persistence, patron Chinese personas & real-time wealth ranking, plus all 1.7.0/1.6.2 invariants.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void TestVenue()
        {
            Require(typeof(CasinoRules).Assembly.GetName().Name == "Casino.Core" &&
                    typeof(CasinoFloor).Assembly.GetName().Name == "Casino.Core" &&
                    typeof(TableRoadmap).Assembly.GetName().Name == "Casino.Core" &&
                    !typeof(CasinoRules).Assembly.GetReferencedAssemblies().Any(a => a.Name.StartsWith("UnityEngine", StringComparison.Ordinal)),
                "Casino.Core must be a separate engine-free assembly.");

            foreach (bool compact in new[] { false, true })
            {
                var floor = new CasinoFloor(140);
                Require(floor.Patrons.Count == 30 && floor.Tables.Count == 86 &&
                        floor.GameTableCount(GameKind.Slots) == 20 &&
                        floor.GameTableCount(GameKind.Baccarat) == 7 &&
                        floor.GameTableCount(GameKind.Holdem) == 10, "Unexpected floor size.");
                Require(floor.Tables.Where(table => table.Stakes != null).GroupBy(table => table.Stakes)
                    .Count(group => group.Count() == 2) == 5, "Poker room bands incomplete.");

                for (int tick = 0; tick < 1600; tick++)
                {
                    floor.Tick(tick * 0.37, compact);
                    Require(floor.Patrons.All(guest => guest.Funds >= WagerLimits.Minimum(CasinoPage.Slots)),
                        "A patron stayed below 10 QM without claiming relief.");
                    if (tick % 175 != 0)
                        continue;
                    var seated = floor.Tables.SelectMany(table => table.Guests).ToArray();
                    Require(seated.Length == seated.Distinct().Count(), "Guest appeared in two rooms.");
                    Require(floor.Tables.All(table => table.Guests.Count <= table.Capacity), "Table over capacity.");
                    Require(floor.Patrons.All(guest => guest.Wallet >= 0 && guest.PokerChips >= 0), "Guest chip balance went negative.");
                    Require(floor.Patrons.All(guest => guest.Funds == guest.StartingFunds + guest.Profit +
                        guest.ReliefClaims * CasinoFloor.ReliefAmount), "Guest funds do not reconcile.");
                }
                Require(floor.Tables.GroupBy(table => table.Game).All(group => group.Sum(table => table.Rounds) > 1),
                    $"At least one game did not run (compact {compact}).");
                Require(floor.Tables.Where(table => table.Stakes != null).GroupBy(table => table.Stakes)
                    .All(group => group.Sum(table => table.Rounds) > 0), "At least one poker stakes band did not run.");
                Require(floor.Patrons.Sum(guest => guest.Visits) > 60, "Guests did not move between games.");
                Require(floor.Profit == floor.HouseGamesProfit + floor.PokerRake,
                    "Casino net profit must equal house games + poker rake without subtracting relief.");
            }

            var quiet = new CasinoFloor(123);
            var machine = quiet.Tables.First(table => table.Game == GameKind.Slots);
            quiet.ReportWin("赌客 01", machine, 900, 10, 0);
            quiet.ReportWin("赌客 02", machine, 5000, 10, 0);
            quiet.ReportWin("你", machine, 9000, 10, 0);
            quiet.Tick(0, true);
            Require(quiet.Notice?.Winner == "你" && quiet.NoticeEndsAt - quiet.NoticeStartedAt == 3.0,
                "A player's large win did not get priority or 3-second static duration.");
            quiet.Tick(2.9, true);
            Require(quiet.Notice?.Winner == "你", "Notice disappeared before 3 seconds.");
            quiet.Tick(3.0, true);
            Require(quiet.Notice == null, "Notice did not expire at 3 seconds.");
            quiet.Tick(4.1, false);
            Require(quiet.Notice?.Winner == "赌客 02" && quiet.NoticeEndsAt - quiet.NoticeStartedAt == 3.0,
                "Guest's real win did not reach the announcement queue with 3-second duration.");
        }

        private static void TestRelief()
        {
            var random = new Random(141);
            var guest = new CasinoPatron(8, random) { Wallet = 420m };
            int allIns = Enumerable.Range(0, 100).Count(_ => new HouseBet(guest, GameKind.SicBo, 30, random).Amount == 420);
            Require(allIns >= 65, "A low bankroll was not played aggressively.");
            Require(!guest.ClaimRelief(), "Relief was issued while the guest could still bet.");
            for (int claim = 1; claim <= 6; claim++)
            {
                guest.Wallet = 7.5m;
                Require(guest.ClaimRelief() && guest.Wallet == 2784.5m && guest.ReliefClaims == claim,
                    "Relief should issue exactly 2,777 each time a guest busts.");
                Require(!guest.ClaimRelief() && guest.Profit == 0, "Relief was duplicated or included in game profit.");
            }
        }

        private static void TestPoker()
        {
            var random = new Random(140);
            foreach (PokerStakes stakes in PokerStakes.Levels)
            {
                var chipCounts = Enumerable.Range(0, 8).Select(_ => stakes.TemporaryBuyIn(random) * WagerLimits.ChipSize).ToArray();
                Require(chipCounts.Distinct().Count() > 1 && chipCounts.All(chips => stakes.Admits(chips)),
                    "Guest buy-ins are not varied and within stakes admission range.");
                var hand = new HoldemRound(random, new[] { ("Player", chipCounts[0] / 10), ("Guest", chipCounts[1] / 10) },
                    0, stakes.SmallBlind / 10, stakes.BigBlind / 10);
                Require(hand.ToCall * 10 == stakes.BigBlind - stakes.SmallBlind, "Incorrect room blinds.");
            }

            // Confirm real 52-card Hold'em dealing probabilities across 10,000 hands.
            int pairs = 0;
            int suited = 0;
            const int sampleHands = 10_000;
            var fairRandom = new Random(2026);
            for (int i = 0; i < sampleHands; i++)
            {
                var h = new HoldemRound(fairRandom, new[] { ("A", 200L), ("B", 200L), ("C", 200L), ("D", 200L), ("E", 200L) }, i % 5);
                if (h.Seats[0].Hole[0].Rank == h.Seats[0].Hole[1].Rank) pairs++;
                if (h.Seats[0].Hole[0].Suit == h.Seats[0].Hole[1].Suit) suited++;
            }
            Require(Math.Abs((double)pairs / sampleHands - 3.0 / 51.0) < 0.01 &&
                    Math.Abs((double)suited / sampleHands - 12.0 / 51.0) < 0.015,
                "Hold'em hole card dealing deviated from uniform 52-card deck probabilities.");

            var rakeHand = new HoldemRound(random, new[] { ("Player", 600L), ("Guest", 400L) }, 0, chargeRake: true);
            Require(rakeHand.Act(0, HoldemAction.Raise, 600) && rakeHand.Act(1, HoldemAction.Call), "Rake test all-in failed.");
            Require(rakeHand.Rake == 4 && rakeHand.Seats.Sum(seat => seat.Chips) + rakeHand.Rake == 1000 &&
                rakeHand.Result.Profit == (rakeHand.Seats[0].Chips - 600) * WagerLimits.ChipSize &&
                rakeHand.Seats.All(seat => seat.HandName.Length > 0),
                "Rake must cap at two big blinds, conserve chips, and record showdown hand names.");
            Require(HoldemRound.CalculateRake(32, 20) == 0 && HoldemRound.CalculateRake(150, 20) == 4 &&
                HoldemRound.CalculateRake(-500, 20) == 0, "Rake rounding or positive-profit rule failed.");

            var example = new HoldemRound(random, new[] { ("Player", 300L), ("Guest", 300L) }, 0);
            double first = HoldemPolicy.SampleEquity(example, new Random(5), 40);
            example.Seats[1].Hole[0] = new Card(1, Suit.Spades);
            example.Seats[1].Hole[1] = new Card(1, Suit.Hearts);
            Require(first == HoldemPolicy.SampleEquity(example, new Random(5), 40), "Policy read an opponent's actual cards.");
            example.Act(0, HoldemAction.Raise, example.MinimumRaiseTo, 0.4);
            Require(example.Moves[0].Seconds == 0.4 && example.Moves[0].Size > 0, "Public timing/size did not reach the policy.");
            example.Act(1, HoldemAction.Call);
            example.Act(1, HoldemAction.Check);
            var hint = HoldemAdvisor.Analyze(example.AdviceSnapshot(), CancellationToken.None);
            Require(hint.Advice.Choice != null && hint.Odds.Count >= 3, "Opponent policy broke the player's advisor.");

            var read = new PokerRead();
            long net = 0;
            int called = 0;
            const int hands = 400;
            var decks = new Random(734);
            var choices = new Random(500);
            for (int index = 0; index < hands; index++)
            {
                var hand = new HoldemRound(decks, new[] { ("Always shove", 500L), ("Guest", 500L) }, index % 2);
                while (hand.Result == null)
                {
                    int turn = hand.Turn;
                    if (turn == 0)
                    {
                        var action = hand.CanRaise ? HoldemAction.Raise : hand.ToCall > 0 ? HoldemAction.Call : HoldemAction.Check;
                        Require(hand.Act(0, action, hand.MaximumRaiseTo, 0.35), "Benchmark player submitted an illegal action.");
                        read.Observe(hand.Moves[hand.Moves.Count - 1]);
                    }
                    else
                    {
                        var choice = HoldemPolicy.Decide(hand, PokerStyle.For(index % 6), read, 0, choices, samples: 40);
                        if (choice.Action == HoldemAction.Call && hand.Seats[0].Chips == 0)
                            called++;
                        Require(hand.Act(1, choice.Action, choice.RaiseTo), "Guest generated an illegal move.");
                    }
                }
                net += hand.Seats[0].Chips - 500;
                Require(hand.Seats.Sum(seat => seat.Chips) == 1000, "Poker chips were not conserved.");
            }
            UnityEngine.Debug.Log($"Shove benchmark: {hands} hands, {called} calls versus all-in, player net {net * 10:N0} QM.");
            Require(called >= 35 && called <= 350 && net < 0, "Preset shove benchmark did not show selective defence.");
        }

        private static void TestEntry()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "floor-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                var game = new CasinoController(null, directory, 150);
                game.SetAnimations(true);
                game.SetShowAdvisor(false);
                game.SetShowOdds(false);
                var view = new CasinoView(root, game);
                game.Changed += view.Render;
                view.Render();
                Require(root.Q("nav-floor") != null && root.Q("nav-focus") != null,
                    "The lobby has no floor or focus entry.");
                // Permanent notice bar must stay at root[1] both before and during announcements so layout never shifts.
                Require(root.childCount >= 3 && root[1].name == "win-ticker" &&
                        string.IsNullOrEmpty(root.Q<Label>("win-ticker-text")?.text),
                    "Top notice bar must remain mounted when empty so layout does not jump.");
                game.Floor.ReportWin("你", game.Floor.Tables[0], 9000m, 200m, 0);
                game.TickFloor(0.1);
                Require(root[1].name == "win-ticker" && !string.IsNullOrEmpty(root.Q<Label>("win-ticker-text")?.text),
                    "Top notice bar did not populate in place.");
                game.TickFloor(3.2);
                Require(root[1].name == "win-ticker" && string.IsNullOrEmpty(root.Q<Label>("win-ticker-text")?.text),
                    "Top notice bar disappeared instead of staying mounted after 3 seconds.");

                var dice = game.Floor.Tables.First(table => table.Game == GameKind.SicBo);
                var big = CasinoRules.SicBoOptions.First(option => option.Kind == SicBoBet.Big);
                double time = 0;
                bool won = false;
                bool lost = false;
                for (int attempt = 0; attempt < 16 && (!won || !lost); attempt++)
                {
                    game.ObserveTable(dice);
                    game.JoinObservedTable();
                    double limit = time + 30;
                    while ((!game.CanPlay || game.SeatedTable != dice) && time < limit)
                        game.TickFloor(time += 0.25);
                    Require(game.CanPlay && game.SeatedTable == dice, "Could not enter the open dice betting window.");
                    game.SelectSicBo(big);
                    game.SelectWager(50);
                    int records = game.RoundsPlayed;
                    decimal before = game.Balance;
                    game.Play();
                    game.Play();
                    Require(game.Balance == before - 100 && game.RoundsPlayed == records, "Bet closed the table early or failed to reserve funds.");
                    game.Navigate(CasinoPage.Lobby);
                    Require(game.SeatedTable == null && !dice.Held, "Leaving did not release the seat.");
                    while (game.RoundsPlayed == records && time < limit)
                        game.TickFloor(time += 0.25);
                    Require(game.RoundsPlayed == records + 1, "A detached dice round did not settle exactly once.");
                    var outcome = (SicBoRound)dice.PublicRound;
                    decimal net = outcome.Profit(big, 100);
                    Require(game.Records[0].Wager == 100 && game.Records[0].Profit == net,
                        "Detached bets did not use the public table outcome.");
                    if (net > 0)
                    {
                        won = true;
                        Require(game.Balance == before && dice.UnclaimedProfit == net, "Win was credited before re-entry.");
                        Button claim = root.Query<Button>(className: "floor-tab").ToList()
                            .FirstOrDefault(button => button.text.Contains(dice.Name, StringComparison.Ordinal));
                        Require(claim != null, "The lobby did not list the table winnings.");
                        game.Navigate(CasinoPage.SicBo);
                        Require(game.ObservedTable == dice && dice.UnclaimedProfit == net, "Game navigation did not select the table with winnings.");
                        game.JoinObservedTable();
                        Require(game.Balance == before + net && dice.UnclaimedProfit == 0 && game.RoundsPlayed == records + 1,
                            "Re-entry did not pay the win exactly once.");
                        game.ReturnToFloor();
                        game.JoinObservedTable();
                        Require(game.Balance == before + net, "Re-entering again paid the same win twice.");
                    }
                    else
                    {
                        lost = true;
                        Require(game.Balance == before + net && dice.UnclaimedProfit == 0, "Detached loss was not debited.");
                    }
                }
                Require(won && lost, "The deterministic dice run must cover wins and losses.");

                var craps = game.Floor.Tables.First(table => table.Game == GameKind.Craps);
                game.ObserveTable(craps);
                game.JoinObservedTable();
                double end = time + 30;
                while (!game.CanPlay && time < end)
                    game.TickFloor(time += 0.25);
                Require(game.SeatedTable == craps, "Could not enter craps.");
                game.SelectExtra("Field");
                int soloRecords = game.RoundsPlayed;
                game.Play();
                game.Navigate(CasinoPage.Focus);
                while (game.RoundsPlayed == soloRecords && time < end)
                    game.TickFloor(time += 0.25);
                Require(game.ActivePage == CasinoPage.Focus && game.RoundsPlayed == soloRecords + 1 &&
                    game.Records[0].Game == GameKind.Craps, "Detached solo game did not complete in the background.");
                Require(root.Query<VisualElement>(className: "focus-row").ToList().Count == 30,
                    "Focus is missing permanent patrons.");
                var sort = root.Q<Button>("focus-sort-0");
                Require(sort != null && sort.text == "利润率" && sort.ClassListContains("choice-selected"),
                    "Focus must default to return rate descending.");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestPokerEntry()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "poker-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                var game = new CasinoController(null, directory, 151);
                var view = new CasinoView(root, game);
                game.Changed += view.Render;
                view.Render();

                // Starting balance is 10,000 QM: Practice (200–5,000) and VIP (100,000+) must reject, Regular (1,000–20,000) and Advanced (10,000–50,000) must admit.
                var practiceTooHigh = game.Floor.Tables.First(table => table.Stakes == PokerStakes.Levels[0]);
                game.ObserveTable(practiceTooHigh);
                Require(!game.CanQueueSeat, "Practice table admitted a 10,000 QM bankroll above its 5,000 QM displayed cap.");
                var vip = game.Floor.Tables.First(table => table.Stakes == PokerStakes.Levels[4]);
                game.ObserveTable(vip);
                Require(!game.CanQueueSeat, "High stakes allowed entry below the bankroll floor.");

                var regular = game.Floor.Tables.First(table => table.Stakes == PokerStakes.Levels[1] && table.Number == 2);
                foreach (CasinoPatron guest in game.Floor.Patrons)
                    guest.ReadyAt = 60_000;

                CasinoPatron busy = game.Floor.Patrons.First(guest => guest.Table?.Game == GameKind.Baccarat && regular.Stakes.Admits(guest.Funds));
                var otherTable = busy.Table;
                double time = 0;
                while (!otherTable.IsPlaying(busy) && time < 8)
                    game.TickFloor(time += 0.25);
                Require(otherTable.IsPlaying(busy), "Expected an occupied patron to recruit after their hand.");
                while (time + 0.25 < otherTable.BettingClosesAt)
                    game.TickFloor(time += 0.25);
                CasinoPatron idle = game.Floor.Patrons.First(guest => guest.Table == null && guest.SpectatorChance < 1 && regular.Stakes.Admits(guest.Funds));
                decimal funds = idle.Funds;
                idle.ReadyAt = 0;
                busy.ReadyAt = 0;
                game.ObserveTable(regular);
                game.JoinObservedTable();
                Require(root.Q("poker-buy-in") == null, "Hold'em UI still exposed a manual next-hand buy-in field.");
                Require(game.SeatedTable == regular && game.PokerHolding == PokerStakes.ChipsFor(game.Balance) && regular.Guests.Contains(idle) &&
                    idle.PokerChips == PokerStakes.ChipsFor(funds) && idle.Funds == funds,
                    "Entry must use whole QM bankrolls and prioritize idle guests.");
                Require(busy.Table == otherTable, "Recruitment interrupted an active game.");
                double recruitingStarted = time;
                while (time < recruitingStarted + 1.75)
                    game.TickFloor(time += 0.25);
                Require(!regular.Poker.Running && regular.Guests.All(guest => !guest.Temporary),
                    "Temporary players appeared before two seconds.");
                Require(regular.Guests.Contains(busy) && otherTable.Rounds == 1, "Recruitment did not wait for the other table to settle.");
                decimal preDealBalance = game.Balance;
                game.TickFloor(time = recruitingStarted + 2);
                var hand = game.PlayerPokerRound;
                Require(hand?.SmallBlindAmount == 5 && hand.Seats.Count == 5 && regular.Guests.Any(guest => guest.Temporary),
                    "The player did not get a five-player hand with temporary seats after two seconds.");
                // Top-right QM balance must NOT drop to zero; only actual blinds/bets committed so far are deducted!
                decimal expectedLiveBalance = preDealBalance - hand.Seats[0].TotalBet * WagerLimits.ChipSize;
                Require(game.Balance > 0 && game.Balance == expectedLiveBalance,
                    "Hold'em cleared the top-right QM balance instead of deducting only committed blinds/bets.");
                Require(regular.Guests.Where(guest => guest.Temporary).Select(guest => guest.Name)
                    .SequenceEqual(new[] { "a", "b", "c", "d" }.Take(regular.Guests.Count(guest => guest.Temporary))),
                    "Temporary players did not use consecutive letters.");

                // Settle while seated and verify the finished hand stays on screen indefinitely until the player clicks StartNextHoldemHand.
                while (regular.Poker.Running && time < recruitingStarted + 40)
                {
                    if (hand.Turn == 0)
                    {
                        var act = hand.ToCall > 0 ? HoldemAction.Call : HoldemAction.Check;
                        game.ActHoldem(act);
                        if (regular.Poker.Running)
                            Require(game.Balance == preDealBalance - hand.Seats[0].TotalBet * WagerLimits.ChipSize,
                                "Live QM balance did not track player's committed Hold'em bets.");
                    }
                    else
                    {
                        game.TickFloor(time += 0.25);
                    }
                }
                Require(hand.Result != null && game.PlayerPokerRound == hand && game.AwaitingNextPokerHand &&
                        root.Q<Button>("poker-next-hand") != null &&
                        game.Balance == preDealBalance + hand.Result.Profit,
                    "Finished Hold'em hand did not await player confirmation with reconciled QM balance.");
                for (int wait = 0; wait < 20; wait++)
                    game.TickFloor(time += 1.5);
                Require(game.PlayerPokerRound == hand && !regular.Poker.Running && game.AwaitingNextPokerHand,
                    "Hold'em started the next hand automatically instead of waiting for player choice.");

                // Player chooses to start the next hand; then verify leaving mid-hand folds and settles cleanly.
                game.StartNextHoldemHand();
                if (!regular.Poker.Running)
                    game.TickFloor(time += 2.1);
                var secondHand = game.PlayerPokerRound;
                Require(secondHand != null && secondHand != hand && !game.AwaitingNextPokerHand,
                    "Next Hold'em hand did not start when requested by the player.");
                game.Navigate(CasinoPage.Lobby);
                Require(game.SeatedTable == null && !regular.Held, "Leaving poker did not release the seat.");
                double until = time + 60;
                while (game.RoundsPlayed < 2 && time < until)
                    game.TickFloor(time += 0.25);
                Require(game.RoundsPlayed == 2 && !regular.Poker.Running && regular.Guests.All(guest => !guest.Temporary) &&
                    secondHand.Seats[0].Folded, "The detached poker hand did not fold, settle once, and remove temporary players.");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestFocusControlsAndResume()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "focus-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                var game = new CasinoController(null, directory, 160);
                var view = new CasinoView(root, game);
                game.Changed += view.Render;
                view.Render();

                // Sorting by return, net profit, and relief claims in both directions.
                CasinoPatron[] idlePair = game.Floor.Patrons.Where(p => p.Table == null).Take(2).ToArray();
                CasinoPatron p0 = idlePair[0];
                CasinoPatron p1 = idlePair[1];
                p0.Record(GameKind.Baccarat, -900_000m);
                p1.Record(GameKind.Baccarat, 900_000m);
                p1.Record(GameKind.Baccarat, 100m);
                p0.Wallet = 0m;
                Require(p0.ClaimRelief() && p1.MostPlayedRounds == 2, "Expected broke patron relief and most-played round counter.");

                var byReturnDesc = CasinoView.SortPatrons(game.Floor.Patrons, 0, ascending: false).ToArray();
                var byReturnAsc = CasinoView.SortPatrons(game.Floor.Patrons, 0, ascending: true).ToArray();
                var byProfitDesc = CasinoView.SortPatrons(game.Floor.Patrons, 1, ascending: false).ToArray();
                var byFundsDesc = CasinoView.SortPatrons(game.Floor.Patrons, 2, ascending: false).ToArray();
                var byFundsAsc = CasinoView.SortPatrons(game.Floor.Patrons, 2, ascending: true).ToArray();
                var byReliefDesc = CasinoView.SortPatrons(game.Floor.Patrons, 3, ascending: false).ToArray();
                Require(CasinoView.FocusSortLabels.Contains("资金") &&
                        byReturnDesc.First() == p1 && byReturnAsc.First() == p0 &&
                        byProfitDesc.First() == p1 && byReliefDesc.First() == p0 &&
                        byFundsDesc.First().Funds >= byFundsDesc.Last().Funds &&
                        byFundsAsc.First().Funds <= byFundsAsc.Last().Funds,
                    "Focus sorters did not order by return rate, net profit, funds, relief claims, and direction.");

                // Population clamp [0, 1.5x seat capacity], per-game queue overview, and most-played count text.
                game.Navigate(CasinoPage.Focus);
                Require(root.Q("focus-queue-slots") != null && root.Q("focus-queue-baccarat") != null &&
                        root.Query<Label>(className: "focus-cell").ToList().Any(label => label.text.Contains("（2 局）", StringComparison.Ordinal)),
                    "Focus is missing per-game queue cards or most-played round counts.");
                int maxPatrons = game.Floor.MaximumPatrons;
                Require(maxPatrons == 519 && maxPatrons == game.Floor.SeatCapacity * 3 / 2, "Max patrons must equal 1.5x seat capacity (519).");
                Require(game.SetPatronCount(-3) == 0 && root.Query<VisualElement>(className: "focus-row").ToList().Count == 0,
                    "Focus patron count did not allow 0 patrons.");
                Require(game.SetPatronCount(999) == maxPatrons && root.Query<VisualElement>(className: "focus-row").ToList().Count == maxPatrons,
                    "Focus patron count did not clamp to 1.5x seat capacity.");

                // Fill all 3 slot machines and ensure player joins immediately without queuing while bumped patron queues first.
                CasinoTable slot = game.Floor.Tables.First(t => t.Game == GameKind.Slots);
                double time = 0;
                while (slot.IsBusy && time < 10)
                    game.TickFloor(time += 0.25);
                if (slot.Guests.Count == 0)
                {
                    CasinoPatron sitter = game.Floor.Patrons.First(p => p.Table == null);
                    sitter.ReadyAt = 0;
                    game.Floor.TrimForPlayer(slot, time);
                }
                game.ObserveTable(slot);
                game.JoinObservedTable();
                Require(game.SeatedTable == slot, "Player did not get immediate priority seat at slot machine.");

                // Optional session resume across restarts.
                game.Redeem("777");
                var restarted = new CasinoController(null, directory, 161);
                Require(restarted.Balance == Session.StartingChips && restarted.CanResumeSession,
                    "New launch should start at 10,000 QM while offering optional checkpoint resume.");
                restarted.ResumeSavedSession();
                Require(restarted.Balance == Session.StartingChips + Session.GiftChips && !restarted.CanResumeSession,
                    "ResumeSavedSession did not restore saved QM balance.");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestIncrementalUiFeltRoadmapsAndSettings()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "v170-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                using var game = new CasinoController(null, directory, 170);
                game.SetAnimations(true);
                var view = new CasinoView(root, game);
                game.Changed += view.Render;
                view.Render();

                // 1. Store 8-tier USD 0.00 simulated top-up & 777 gift code preserved
                Require(CasinoController.Version == "2.0.0" && CasinoController.Packs.Count == 8, "Expected v2.0.0 and 8 QM store packs.");
                VisualElement persistentHeader = root[0];
                VisualElement persistentTicker = root[1];
                game.Navigate(CasinoPage.Store);
                Require(root.Q("shop-pack-qm-10000") != null, "Store 8th pack missing.");
                game.SelectPack("qm-10000");
                game.ConfirmCheckout();
                Require(game.Balance == 30_000m && root.Q("shop-receipt") != null, "USD 0.00 simulated checkout failed.");
                game.Navigate(CasinoPage.Lobby);
                game.Redeem("777");
                Require(game.Balance == 30_777m, "777 promo code failed.");
                Require(ReferenceEquals(persistentHeader, root[0]) && ReferenceEquals(persistentTicker, root[1]),
                    "Persistent shell was destroyed across page navigation.");

                // 2. Spectator roadmaps on Casino Floor
                CasinoTable bacTable = game.Floor.Tables.First(t => t.Game == GameKind.Baccarat);
                double time = 0;
                for (int i = 0; i < 30; i++)
                    game.TickFloor(time += 0.4);
                game.ObserveTable(bacTable);
                Require(root.Q<RoadmapWidget>("table-roadmap") != null &&
                        root.Q("roadmap-bead-plate") != null &&
                        root.Q("roadmap-big-road") != null,
                    "Floor spectator view is missing Macau Bead Plate and Big Road.");

                // 3. Same-page incremental refresh (zero root.Clear / zero button recreation) + Chip Rack + Plaque Audio + Felt Left/Right click + Repeat/Double
                game.JoinObservedTable();
                while ((!game.CanPlay || game.SeatedTable != bacTable) && time < 45)
                    game.TickFloor(time += 0.25);
                Require(game.SeatedTable == bacTable && game.CanPlay, "Could not enter open Baccarat betting window.");

                Button chip100 = root.Q<Button>("chip-rack-100");
                Button plaque5000 = root.Q<Button>("chip-rack-5000");
                Button plaque25000 = root.Q<Button>("chip-rack-25000");
                Button betBankerBtn = root.Q<Button>("bet-banker");
                Button playBtn = root.Q<Button>("table-play");
                VisualElement bacFelt = root.Q("baccarat-felt");
                RoadmapWidget tableRoad = root.Q<RoadmapWidget>("table-roadmap");
                Require(chip100 != null && plaque5000 != null && plaque25000 != null && betBankerBtn != null &&
                        playBtn != null && bacFelt != null && tableRoad != null &&
                        root.Query<VectorPlayingCard>().ToList().Count >= 4,
                    "Baccarat table is missing Macau chip rack, plaques, felt, roadmap, or vector playing cards.");

                game.SelectBet("Banker");
                game.SelectChip(500);
                Require(game.Audio.LastCue == CasinoSoundCue.ChipClink, "Ceramic chip selection did not trigger ChipClink.");
                game.SelectChip(5000);
                Require(game.Audio.LastCue == CasinoSoundCue.PlaqueThud, "VIP 5,000 plaque did not trigger PlaqueThud.");
                game.SetShowAdvisor(true);
                game.SetShowOdds(true);
                game.TickFloor(time += 0.25);

                Require(ReferenceEquals(persistentHeader, root[0]) &&
                        ReferenceEquals(chip100, root.Q<Button>("chip-rack-100")) &&
                        ReferenceEquals(plaque5000, root.Q<Button>("chip-rack-5000")) &&
                        ReferenceEquals(betBankerBtn, root.Q<Button>("bet-banker")) &&
                        ReferenceEquals(playBtn, root.Q<Button>("table-play")) &&
                        ReferenceEquals(bacFelt, root.Q("baccarat-felt")) &&
                        ReferenceEquals(tableRoad, root.Q<RoadmapWidget>("table-roadmap")),
                    "Same-page updates recreated UI elements instead of performing incremental refresh.");

                decimal balBeforeFelt = game.Balance;
                game.PlaceBaccaratFelt(BaccaratBet.Banker); // +5,000
                game.SelectChip(1000);
                game.PlaceBaccaratFelt(BaccaratBet.Banker); // +1,000 => 6,000
                Require(game.Balance == balBeforeFelt - 6000m && bacTable.PlayerReserved == 6000m,
                    "Left-click on felt did not stack chips accurately.");
                game.RefundBaccaratFelt(BaccaratBet.Banker); // -1,000 => 5,000
                Require(game.Balance == balBeforeFelt - 5000m && bacTable.PlayerReserved == 5000m &&
                        game.Audio.LastCue == CasinoSoundCue.ChipRefund,
                    "Right-click on felt did not refund selected chip denomination.");

                int roundsBefore = game.RoundsPlayed;
                while (game.RoundsPlayed == roundsBefore && time < 70)
                    game.TickFloor(time += 0.25);
                Require(game.RoundsPlayed == roundsBefore + 1 && bacTable.Roadmap.TotalRecorded > 0,
                    "Baccarat shared round did not settle and update roadmap.");

                while (!game.CanPlay && time < 90)
                    game.TickFloor(time += 0.25);
                Require(game.CanRepeatLastBet, "RepeatLastBet should be available on the next open window.");
                game.RepeatLastBet();
                Require(bacTable.PlayerReserved == 5000m, "RepeatLastBet did not restore previous round's 5,000 bet.");
                Require(game.CanDoubleWager, "DoubleWager should be available.");
                game.DoubleWager();
                Require(bacTable.PlayerReserved == 10_000m, "DoubleWager did not double placed felt chips to 10,000.");
                bacTable.ClearPlayerBets(time);

                // 4. Single-Zero Roulette border/intersection resolver & hover highlight
                var straight0 = CasinoView.ResolveRouletteGridPoint(0.02f, 0.5f);
                var splitZero2 = CasinoView.ResolveRouletteGridPoint(1f / 13f, 0.5f);
                var trio012 = CasinoView.ResolveRouletteGridPoint(1f / 13f, 2f / 3f);
                float col1SeamX = 1f / 13f + (12f / 13f) * (1f / 12f);
                var corner1245 = CasinoView.ResolveRouletteGridPoint(col1SeamX, 2f / 3f);
                var sixLine1To6 = CasinoView.ResolveRouletteGridPoint(col1SeamX, 0.96f);
                Require(straight0.Kind == RouletteBet.Straight && straight0.Numbers[0] == 0 &&
                        splitZero2.Kind == RouletteBet.Split && splitZero2.Numbers.SequenceEqual(new[] { 0, 2 }) &&
                        trio012.Kind == RouletteBet.Street && trio012.Numbers.SequenceEqual(new[] { 0, 1, 2 }) &&
                        corner1245.Kind == RouletteBet.Corner && corner1245.Numbers.SequenceEqual(new[] { 1, 2, 4, 5 }) &&
                        sixLine1To6.Kind == RouletteBet.SixLine && sixLine1To6.Numbers.Count == 6,
                    "Roulette 0-36 border/intersection resolver failed.");

                CasinoTable rlTable = game.Floor.Tables.First(t => t.Game == GameKind.Roulette);
                game.ObserveTable(rlTable);
                game.JoinObservedTable();
                while (game.SeatedTable != rlTable && time < 110)
                    game.TickFloor(time += 0.25);
                Require(root.Q("roulette-felt-grid") != null && root.Q("roadmap-trend-strip") != null && root.Q("roadmap-hot-cold") != null,
                    "Roulette table is missing interactive 0-36 felt grid or 20-round trend/hot-cold roadmap.");

                // 5. Craps point bar & ON/OFF puck + Fan-Tan silver cup & jade beads
                CasinoTable crapsTable = game.Floor.Tables.First(t => t.Game == GameKind.Craps);
                game.ObserveTable(crapsTable);
                game.JoinObservedTable();
                while (game.SeatedTable != crapsTable && time < 130)
                    game.TickFloor(time += 0.25);
                Require(root.Q<Label>("craps-puck")?.text == "OFF" && root.Q("craps-point-6") != null && root.Q("craps-point-8") != null,
                    "Craps table is missing 4/5/6/8/9/10 point bar or OFF puck.");

                CasinoTable fanTable = game.Floor.Tables.First(t => t.Game == GameKind.FanTan);
                game.ObserveTable(fanTable);
                game.JoinObservedTable();
                while (game.SeatedTable != fanTable && time < 150)
                    game.TickFloor(time += 0.25);
                Require(root.Q<FanTanSilverCup>() != null && root.Q("fantan-felt") != null && root.Q("roadmap-big-road") != null,
                    "Fan-Tan table is missing Silver Cup, interactive felt, or Big Road.");

                // 6. Settings volume sliders & display resolution/fullscreen persistence to preferences.json
                game.Navigate(CasinoPage.Settings);
                Require(root.Q<Slider>("slider-master-volume") != null &&
                        root.Q<Slider>("slider-sfx-volume") != null &&
                        root.Q<Slider>("slider-ambience-volume") != null &&
                        root.Q<DropdownField>("dropdown-resolution") != null &&
                        root.Q<Button>("toggle-fullscreen") != null,
                    "Settings page is missing audio sliders or resolution/fullscreen controls.");

                game.SetMasterVolume(0.62f);
                game.SetSfxVolume(0.74f);
                game.SetAmbienceVolume(0.28f);
                game.SetDisplayMode(1920, 1080, true);

                using var reloaded = new CasinoController(null, directory, 171);
                Require(Math.Abs(reloaded.MasterVolume - 0.62f) < 0.001f &&
                        Math.Abs(reloaded.SfxVolume - 0.74f) < 0.001f &&
                        Math.Abs(reloaded.AmbienceVolume - 0.28f) < 0.001f &&
                        reloaded.ResolutionWidth == 1920 &&
                        reloaded.ResolutionHeight == 1080 &&
                        reloaded.Fullscreen,
                    "Audio volumes and windowed/fullscreen resolution were not persisted to preferences.json.");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestV200SequencerBlueprintHonorsAndPersonas()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "v200-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                using var game = new CasinoController(null, directory, 200);
                game.SetAnimations(false); // Enable full step-by-step DealSequencer animations!
                var view = new CasinoView(root, game);
                game.Changed += view.Render;
                view.Render();

                VisualElement header = root[0];
                VisualElement ticker = root[1];
                VisualElement toast = root.Q("honor-unlock-toast");
                Require(root.Q("nav-achievements") != null && toast != null &&
                        toast.style.display == DisplayStyle.None,
                    "Top nav must include Achievements and mount hidden non-layout-shifting honor toast overlay.");

                // 1. 2D Overhead Club Blueprint Map (86 nodes across 4 zones) + 5-table inspection honor unlock
                game.Navigate(CasinoPage.Floor);
                Require(root.Q("floor-blueprint-map") != null &&
                        root.Q("floor-zone-mainconcourse") != null &&
                        root.Q("floor-zone-pavilionsalon") != null &&
                        root.Q("floor-zone-goldenreelarcade") != null &&
                        root.Q("floor-zone-holdemrooms") != null &&
                        root.Query<BlueprintTableNode>().ToList().Count == 86 &&
                        root.Query<Label>(className: "patron-persona-tag").ToList().Count >= 30,
                    "Floor page must render 86 miniature BlueprintTableNodes across 4 club zones and patron persona tags.");

                for (int idx = 0; idx < 5; idx++)
                    game.ObserveTable(game.Floor.Tables[idx * 17]);

                Require(game.Achievements.IsUnlocked("cc_observe_five_tables") &&
                        game.ActiveHonorToast?.Id == "cc_observe_five_tables" &&
                        toast.style.display == DisplayStyle.Flex &&
                        game.Audio.LastCue == CasinoSoundCue.HonorUnlock &&
                        ReferenceEquals(header, root[0]) && ReferenceEquals(ticker, root[1]),
                    "Inspecting 5 tables on 2D blueprint did not trigger HonorUnlock sound and floating toast without layout rebuild.");

                double time = 0;
                game.TickFloor(time += 3.8);
                Require(game.ActiveHonorToast == null && toast.style.display == DisplayStyle.None,
                    "Honor toast did not auto-hide after 3.6 seconds.");

                // 2. Baccarat step-by-step DealSequencer reveal & winner/loser chip flight
                CasinoTable bacTable = game.Floor.Tables.First(t => t.Game == GameKind.Baccarat);
                game.ObserveTable(bacTable);
                game.JoinObservedTable();
                while ((!game.CanPlay || game.SeatedTable != bacTable) && time < 30)
                    game.TickFloor(time += 0.25);
                Require(game.SeatedTable == bacTable && game.CanPlay, "Could not enter Baccarat for sequencer test.");

                decimal balBeforeBet = game.Balance;
                int roundsBeforeBac = game.RoundsPlayed;
                game.SelectBet("Banker");
                game.SelectWager(200);
                game.Play();
                Require(game.Balance == balBeforeBet - 200m, "Baccarat bet was not reserved.");

                // Advance just past betting close + house step so DealSequencer starts Baccarat sequence
                while (!game.Sequencer.IsSequencing && game.RoundsPlayed == roundsBeforeBac && time < 50)
                    game.TickFloor(time += 0.20);
                Require(game.Sequencer.IsSequencing && game.IsRevealing &&
                        game.RoundsPlayed == roundsBeforeBac && game.Balance == balBeforeBet - 200m,
                    "Baccarat should enter step-by-step DealSequencer reveal before finalizing settlement.");

                game.TickFloor(time += 0.40);
                Require(game.Sequencer.TryGetBaccaratState(out _, out int pVis, out int bVis, out _) &&
                        (pVis >= 1 || bVis >= 1) && game.RoundsPlayed == roundsBeforeBac,
                    "Baccarat DealSequencer did not progressively reveal cards.");

                while (game.Sequencer.IsSequencing && time < 60)
                    game.TickFloor(time += 0.25);
                Require(!game.IsRevealing && game.RoundsPlayed == roundsBeforeBac + 1 &&
                        game.Achievements.IsUnlocked("cm_first_hand"),
                    "Baccarat sequence did not settle cleanly once finished.");

                // 3. Mid-Animation Interruption Safety A: Leave / Navigate away mid-Roulette wheel spin!
                CasinoTable rlTable = game.Floor.Tables.First(t => t.Game == GameKind.Roulette);
                game.ObserveTable(rlTable);
                game.JoinObservedTable();
                while ((!game.CanPlay || game.SeatedTable != rlTable) && time < 85)
                    game.TickFloor(time += 0.25);
                int roundsBeforeRl = game.RoundsPlayed;
                game.PlaceRouletteFelt(CasinoRules.RouletteOptions.First(o => o.Kind == RouletteBet.Red));
                while (!game.Sequencer.IsSequencing && game.RoundsPlayed == roundsBeforeRl && time < 105)
                    game.TickFloor(time += 0.20);
                Require(game.Sequencer.IsSequencing && game.Sequencer.SequencingGame == GameKind.Roulette,
                    "Roulette did not enter ball deceleration sequence.");

                // Interrupt mid-spin by switching page to Achievements!
                game.Navigate(CasinoPage.Achievements);
                Require(!game.IsRevealing && !game.Sequencer.IsSequencing && game.RoundsPlayed == roundsBeforeRl + 1,
                    "Navigating away mid-Roulette spin did not flush and settle exactly once.");
                // Tick further to guarantee NO duplicate settlement ever happens
                for (int extra = 0; extra < 12; extra++)
                    game.TickFloor(time += 0.4);
                Require(game.RoundsPlayed == roundsBeforeRl + 1, "Mid-animation navigation caused duplicate settlement!");

                // 4. Mid-Animation Interruption Safety B: Toggle CompactAnimations ON mid-FanTan 4-bead sweep & mid-Slots spin!
                CasinoTable ftTable = game.Floor.Tables.First(t => t.Game == GameKind.FanTan);
                game.ObserveTable(ftTable);
                game.JoinObservedTable();
                while ((!game.CanPlay || game.SeatedTable != ftTable) && time < 135)
                    game.TickFloor(time += 0.25);
                int roundsBeforeFt = game.RoundsPlayed;
                game.Play();
                while (!game.Sequencer.IsSequencing && game.RoundsPlayed == roundsBeforeFt && time < 155)
                    game.TickFloor(time += 0.20);
                Require(game.Sequencer.IsSequencing && game.Sequencer.SequencingGame == GameKind.FanTan,
                    "Fan-Tan did not enter 4-bead sweep sequence.");
                game.TickFloor(time += 0.45);
                // Toggle CompactAnimations ON mid-sweep -> must immediately skip wait and settle once!
                game.SetAnimations(true);
                Require(!game.IsRevealing && !game.Sequencer.IsSequencing && game.RoundsPlayed == roundsBeforeFt + 1,
                    "Enabling CompactAnimations mid-FanTan sweep did not skip immediately and settle once.");

                // Re-enable full animations and interrupt a solo Slots spin mid-reel via ReturnToFloor
                game.SetAnimations(false);
                CasinoTable slotTable = game.Floor.Tables.First(t => t.Game == GameKind.Slots);
                game.ObserveTable(slotTable);
                game.JoinObservedTable();
                while ((!game.CanPlay || game.SeatedTable != slotTable) && time < 175)
                    game.TickFloor(time += 0.25);
                int roundsBeforeSlot = game.RoundsPlayed;
                game.Play();
                game.TickFloor(time += 0.30); // trigger queuedDeal -> slotSpin active
                Require(game.IsRevealing && slotTable.SoloPlayerRound, "Slots spin did not start.");
                game.ReturnToFloor(); // Interrupt mid-spin!
                Require(!game.IsRevealing && !slotTable.SoloPlayerRound && game.RoundsPlayed == roundsBeforeSlot + 1,
                    "Leaving Slots mid-spin left SoloPlayerRound stuck or failed to settle once.");

                // 5. Focus Wealth Ranking & Becoming #1 Richest on Floor
                game.Navigate(CasinoPage.Focus);
                Require(root.Q("focus-wealth-rank") != null &&
                        !string.IsNullOrEmpty(root.Q<Label>("focus-wealth-badge")?.text) &&
                        root.Query<Label>(className: "patron-persona-tag").ToList().Count >= 30,
                    "Focus page is missing real-time wealth rank banner or patron persona tags.");

                // Top up in simulated store to surpass richest patron (> 230,000 QM) and verify #1 Rank + cl_richest_on_floor
                game.Navigate(CasinoPage.Store);
                for (int topUp = 0; topUp < 12; topUp++)
                {
                    game.SelectPack("qm-10000");
                    game.ConfirmCheckout();
                    game.CancelCheckout();
                }
                game.Navigate(CasinoPage.Focus);
                Require(game.Floor.ComputeWealthStanding(game.Balance).IsFirstOverall &&
                        root.Q<Label>("focus-wealth-badge")?.text == "#1" &&
                        game.Achievements.IsUnlocked("cl_bankroll_100k") &&
                        game.Achievements.IsUnlocked("cl_richest_on_floor"),
                    "Surpassing all floor patrons did not rank player #1 or unlock cl_richest_on_floor.");

                // 6. Hall of Honors UI, persistence across restart in achievements.json, and Two-Step Debug Reset
                game.Navigate(CasinoPage.Achievements);
                Require(root.Q("honors-grid") != null &&
                        root.Q("honors-grid").Query<AchievementMedalGraphic>().ToList().Count == 32 &&
                        root.Query<AchievementMedalGraphic>().ToList().Count >= 36 &&
                        File.Exists(Path.Combine(directory, "achievements.json")),
                    "Hall of Honors did not render all vector medals or save achievements.json.");

                int unlockedBeforeRestart = game.Achievements.UnlockedCount;
                Require(unlockedBeforeRestart >= 5, "Expected at least 5 achievements unlocked during smoke run.");

                using (var restarted = new CasinoController(null, directory, 201))
                {
                    Require(restarted.Balance == Session.StartingChips &&
                            restarted.Achievements.UnlockedCount == unlockedBeforeRestart,
                        "achievements.json did not persist unlocked honors independently of session balance reset.");
                }

                // Trigger two-step debug reset via controller & UI
                Button resetBtn = root.Q<Button>("btn-reset-achievements");
                Require(resetBtn != null, "Missing debug reset achievements button.");
                game.ResetAchievements();
                using (var afterReset = new CasinoController(null, directory, 202))
                {
                    Require(game.Achievements.UnlockedCount == 0 && afterReset.Achievements.UnlockedCount == 0,
                        "ResetAchievements did not wipe both live state and achievements.json.");
                }
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }
    }
}
#endif
