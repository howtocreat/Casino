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
            TestV230ShellBgmSettingsAvatarAndHonors();
            TestV241DualCurrencyShopCollectionAndCosmetics();
            TestV250LobbyAndFloorClarityRefactor();
            TestV261Phase4bLanPresentationAndPreferences();
            TestReleaseBoundaries();
            UnityEngine.Debug.Log($"CASINO_FLOOR_SMOKE PASS: {CasinoController.Version} verified, 13 suites.");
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
                using var view = new CasinoView(root, game);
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
                    Require(game.UndoCurrentChip() && game.Balance == before - 50 && dice.PlayerReserved == 50,
                        "Undo did not refund exactly the latest unsettled chip.");
                    game.Play();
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
                using var view = new CasinoView(root, game);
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
                    if (hand.Turn == 0 && !game.Sequencer.IsHoldemRunoutAnimating(hand, game.CompactAnimations))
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
                while (game.Sequencer.IsHoldemRunoutAnimating(hand, game.CompactAnimations) && time < recruitingStarted + 45)
                    game.TickFloor(time += 0.25);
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
                using var view = new CasinoView(root, game);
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
                        root.Q<CasinoNetWorthChart>("solo-net-worth-chart") != null &&
                        root.Q<Button>("focus-wealth-patron-0") != null && root.Q<Button>("focus-patron-" + p0.Number) != null &&
                        root.Query<Label>(className: "focus-cell").ToList().Any(label => label.text.Contains("（2 局）", StringComparison.Ordinal)),
                    "Focus is missing its chart, clickable patron entries, queue cards, or most-played round counts.");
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

                // Permanent solo persistence across restarts + 300-round history cap.
                game.Redeem("777");
                using (var restarted = new CasinoController(null, directory, 161))
                {
                    Require(restarted.Balance == Session.StartingChips + Session.GiftChips,
                        "Restart did not automatically restore saved solo QM balance.");
                }
                string capDir = Path.Combine(directory, "cap-check");
                var cappedSession = new Session(capDir);
                Require(cappedSession.Balance == Session.StartingChips && cappedSession.Rounds.Count == 0,
                    "Fresh save directory must start at 10,000 QM with zero rounds.");
                for (int i = 0; i < Session.MaxSavedRounds + 12; i++)
                    cappedSession.Record(new RoundResult(GameKind.Baccarat, 10m, 10m), "Player", "Win");
                var reloadedCap = new Session(capDir);
                Require(reloadedCap.Rounds.Count == Session.MaxSavedRounds &&
                        reloadedCap.Balance == Session.StartingChips + (Session.MaxSavedRounds + 12) * 10m,
                    "Permanent solo checkpoint did not enforce the 300-round cap while preserving total QM balance.");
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
                var panel = UnityEngine.ScriptableObject.CreateInstance<PanelSettings>();
                try
                {
                    CasinoBootstrap.ConfigurePanel(panel);
                    Require(panel.scaleMode == PanelScaleMode.ScaleWithScreenSize &&
                            panel.referenceResolution == new UnityEngine.Vector2Int(1440, 900) &&
                            panel.screenMatchMode == PanelScreenMatchMode.Expand,
                        "PanelSettings must match 1.6.2 ScaleWithScreenSize (1440x900, Expand).");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(panel);
                }

                Directory.CreateDirectory(directory);
                string preferencesPath = Path.Combine(directory, "preferences.json");
                File.WriteAllText(preferencesPath,
                    "{\"fullscreen\":true,\"ambienceVolume\":0.33,\"fourColorDeck\":true,\"blockPranks\":true,\"resolutionWidth\":1920,\"resolutionHeight\":1080}");
                using var game = new CasinoController(null, directory, 170);
                Require(game.Fullscreen && Math.Abs(game.BgmVolume - 0.33f) < 0.001f,
                    "Legacy preferences.json with ambienceVolume/blockPranks/resolution keys must migrate cleanly.");
                var legacyDiamond = new VectorPlayingCard();
                legacyDiamond.SetFace(new Card(1, Suit.Diamonds));
                Require(legacyDiamond.ClassListContains("card-red") && !legacyDiamond.ClassListContains("card-blue"),
                    "The legacy fourColorDeck setting overrode the default card face.");
                game.SetAnimations(true);
                using var view = new CasinoView(root, game);
                view.Render();

                // 1. Store 7-tier USD 0.00 simulated JinCan recharge + 1:10 QM exchange & 777 gift code preserved
                Require(CasinoController.Version == UnityEngine.Application.version && CasinoController.Packs.Count == 7,
                    "The app and Unity bundle versions must match, and the JinCan store must expose all seven packs.");
                VisualElement persistentHeader = root[0];
                VisualElement persistentTicker = root[1];
                game.Navigate(CasinoPage.Store);
                Require(root.Q("shop-pack-jincan-6480") != null, "Store 7th JinCan pack missing.");
                game.SelectPack("jincan-6480");
                game.ConfirmCheckout();
                Require(game.JincanBalance >= 6480 && root.Q("shop-receipt") != null, "USD 0.00 simulated JinCan checkout failed.");
                JincanExchangeResult exRes = game.ExchangeJincanToQm(2000);
                Require(exRes.Code == AccountResultCode.Success && game.Balance == 30_000m,
                    "1:10 JinCan-to-QM exchange did not credit expected QM balance.");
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

                // 6. Audio (Master/BGM/SFX), 3-tab settings, and native fullscreen preferences.
                game.Navigate(CasinoPage.Settings);
                Require(root.Q<Slider>("slider-master-volume") != null &&
                        root.Q<Slider>("slider-bgm-volume") != null &&
                        root.Q<Slider>("slider-sfx-volume") != null &&
                        root.Q("settings-profile-banner") != null &&
                        root.Q("settings-tab-general") != null &&
                        root.Q("settings-tab-solo") != null &&
                        root.Q("settings-tab-lan") != null &&
                        root.Q("toggle-pranks") == null &&
                        root.Q("dropdown-resolution") == null &&
                        root.Q("dropdown-ui-scale") == null &&
                        root.Q<Button>("toggle-fullscreen") != null &&
                        root.Q<Button>("toggle-four-color") == null,
                    "Settings must expose audio and fullscreen controls and omit the obsolete toggles and selectors.");

                game.SetMasterVolume(0.62f);
                game.SetSfxVolume(0.74f);
                game.SetBgmVolume(0.28f);
                game.SetDefaultProfileSlot(3);
                game.SetFullscreen(false);
                Require(root.Q<Button>("toggle-fullscreen").text == "已关闭",
                    "Settings fullscreen toggle did not update to off.");
                game.SetFullscreen(true);
                Require(root.Q<Button>("toggle-fullscreen").text == "已开启",
                    "Settings fullscreen toggle did not update to on.");

                string savedPrefsJson = File.ReadAllText(preferencesPath);
                Require(!savedPrefsJson.Contains("resolutionWidth", StringComparison.Ordinal) &&
                        !savedPrefsJson.Contains("resolutionHeight", StringComparison.Ordinal) &&
                        !savedPrefsJson.Contains("blockPranks", StringComparison.Ordinal) &&
                        savedPrefsJson.Contains("\"fourColorDeck\":true", StringComparison.Ordinal) &&
                        savedPrefsJson.Contains("\"bgmVolume\"", StringComparison.Ordinal),
                    "Saved preferences.json must preserve bgmVolume and the legacy fourColorDeck value and drop obsolete resolution/blockPranks fields.");

                using var reloaded = new CasinoController(null, directory, 171);
                Require(Math.Abs(reloaded.MasterVolume - 0.62f) < 0.001f &&
                        Math.Abs(reloaded.SfxVolume - 0.74f) < 0.001f &&
                        Math.Abs(reloaded.BgmVolume - 0.28f) < 0.001f &&
                        reloaded.DefaultProfileSlot == 3 &&
                        reloaded.Fullscreen,
                    "Audio volumes, default profile slot, and fullscreen preference were not persisted to preferences.json.");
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
                using var view = new CasinoView(root, game);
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
                    game.ObserveTable(game.Floor.Tables[idx * 17], inspectBlueprint: true);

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

                // Top up JinCan in simulated store and exchange 1:10 to surpass richest patron (> 230,000 QM)
                game.OpenStoreTab(StoreTab.Recharge);
                for (int topUp = 0; topUp < 4; topUp++)
                {
                    game.SelectPack("jincan-6480");
                    game.ConfirmCheckout();
                    game.CancelCheckout();
                }
                Require(game.ExchangeJincanToQm(24_000).Code == AccountResultCode.Success,
                    "Exchanging 24,000 JinCan to 240,000 QM failed.");
                game.Navigate(CasinoPage.Focus);
                Require(game.Floor.ComputeWealthStanding(game.Balance).IsFirstOverall &&
                        root.Q<Label>("focus-wealth-badge")?.text == "#1" &&
                        game.Achievements.IsUnlocked("cl_bankroll_100k") &&
                        game.Achievements.IsUnlocked("cl_richest_on_floor"),
                    "Surpassing all floor patrons did not rank player #1 or unlock cl_richest_on_floor.");

                // 6. Hall of Honors UI, persistence across restart in achievements.json, and Two-Step Debug Reset
                game.Navigate(CasinoPage.Achievements);
                Require(root.Q("honors-grid") != null &&
                        root.Q("honors-grid").Query<AchievementMedalGraphic>().ToList().Count == AchievementTracker.Catalog.Count &&
                        root.Q("honor-cat-4") != null &&
                        File.Exists(Path.Combine(directory, "achievements.json")),
                    "Hall of Honors did not render all vector medals or save achievements.json.");

                int unlockedBeforeRestart = game.Achievements.UnlockedCount;
                Require(unlockedBeforeRestart >= 5, "Expected at least 5 achievements unlocked during smoke run.");

                using (var restarted = new CasinoController(null, directory, 201))
                {
                    Require(restarted.Balance == game.Balance &&
                            restarted.RoundsPlayed == game.RoundsPlayed &&
                            restarted.Achievements.UnlockedCount == unlockedBeforeRestart,
                        "Restart did not persist solo QM balance, rounds, and unlocked honors.");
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

        private static void TestV230ShellBgmSettingsAvatarAndHonors()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "v230-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                // 1. Procedural Macau lounge jazz BGM synthesis quality & seamlessness
                float[] bgm = CasinoAudio.SynthesizeBgmBuffer(CasinoBgmStyle.LisboaLounge, out int sr, out float dur);
                Require(sr == 44100 && dur >= 32f && dur <= 48.5f && bgm.Length > sr * 32,
                    "Default LisboaLounge BGM must synthesize a 32-48 second clip at 44.1 kHz.");
                double sumSq = 0;
                float peak = 0;
                double goertzel55Sin = 0, goertzel55Cos = 0;
                for (int i = 0; i < bgm.Length; i++)
                {
                    float s = bgm[i];
                    sumSq += s * s;
                    float a = Math.Abs(s);
                    if (a > peak) peak = a;
                    if (i < sr * 4)
                    {
                        double angle = 2.0 * Math.PI * 55.0 * i / sr;
                        goertzel55Sin += s * Math.Sin(angle);
                        goertzel55Cos += s * Math.Cos(angle);
                    }
                }
                double rms = Math.Sqrt(sumSq / bgm.Length);
                double mag55 = Math.Sqrt(goertzel55Sin * goertzel55Sin + goertzel55Cos * goertzel55Cos) / (sr * 2.0);
                Require(rms > 0.02 && peak <= 0.90f && Math.Abs(bgm[0] - bgm[bgm.Length - 1]) < 0.08f && mag55 < 0.015,
                    $"BGM spectral/loop check failed (rms={rms:F4}, peak={peak:F3}, mag55={mag55:F4}).");

                // 2. Slimmed 5-item top nav, avatar capsule dropdown, Collection placeholder, and hidden Lobby resume button
                using var game = new CasinoController(null, directory, 230);
                game.Redeem("777");
                using var restarted = new CasinoController(null, directory, 231);
                Require(restarted.Balance == Session.StartingChips + Session.GiftChips,
                    "Expected saved solo QM balance to auto-restore on startup.");
                using var view = new CasinoView(root, restarted);
                view.Render();

                Require(root.Q("nav-lobby") != null &&
                        root.Q("nav-floor") != null &&
                        root.Q("nav-store") != null &&
                        root.Q("nav-collection") != null &&
                        root.Q("nav-achievements") != null &&
                        root.Q("nav-avatar-capsule") != null &&
                        root.Q("resume-session") == null && root.Q("nav-records") == null,
                    "Solo navigation still shows a separate session record or resume entry.");

                restarted.Navigate(CasinoPage.Collection);
                Require(root.Q("collection-view") != null && root.Q("collection-preview-panel") != null,
                    "Collection Hall did not mount.");

                // 3. Only the equipped card face activates four-color styling on table cards.
                var diamondCard = new VectorPlayingCard();
                var clubCard = new VectorPlayingCard();
                root.Add(diamondCard);
                root.Add(clubCard);
                diamondCard.SetFace(new Card(1, Suit.Diamonds));
                clubCard.SetFace(new Card(13, Suit.Clubs));
                Require(diamondCard.ClassListContains("card-red") && !diamondCard.ClassListContains("card-blue") &&
                        !clubCard.ClassListContains("card-green"),
                    "Classic two-color deck classes failed.");
                Require(restarted.EquipCosmetic("faces-four-color") == AccountResultCode.NotOwned &&
                        restarted.Account.SimulateRecharge("jincan-1280") == AccountResultCode.Success &&
                        restarted.BuyCosmetic("faces-four-color") == AccountResultCode.Success &&
                        VectorPlayingCard.ActiveFaceSkin == "faces-ivory" &&
                        restarted.EquipCosmetic("faces-four-color") == AccountResultCode.Success,
                    "The four-color skin must be owned and equipped before it takes effect.");
                diamondCard.RefreshPalette();
                clubCard.RefreshPalette();
                Require(!diamondCard.ClassListContains("card-red") && diamondCard.ClassListContains("card-blue") &&
                        clubCard.ClassListContains("card-green"),
                    "Four-color deck did not apply blue diamonds and green clubs.");
                Require(restarted.EquipCosmetic("faces-ivory") == AccountResultCode.Success,
                    "Switching back to the ivory skin failed.");
                diamondCard.RefreshPalette();
                clubCard.RefreshPalette();
                Require(diamondCard.ClassListContains("card-red") && !diamondCard.ClassListContains("card-blue") &&
                        !clubCard.ClassListContains("card-green"),
                    "The ivory skin did not restore two-color styling.");
                diamondCard.RemoveFromHierarchy();
                clubCard.RemoveFromHierarchy();

                // 4. Custom image avatar center-crop, 128x128 PNG persistence, and octagonal alpha mask
                string srcPath = Path.Combine(directory, "source-photo.png");
                string dstPath = Path.Combine(directory, "Multiplayer", "avatars", "profile-1.png");
                Directory.CreateDirectory(directory);
                var raw = new UnityEngine.Texture2D(200, 120, UnityEngine.TextureFormat.RGBA32, false);
                try
                {
                    var fill = new UnityEngine.Color32[200 * 120];
                    for (int i = 0; i < fill.Length; i++)
                        fill[i] = new UnityEngine.Color32(180, 120, 60, 255);
                    raw.SetPixels32(fill);
                    raw.Apply(false, false);
                    File.WriteAllBytes(srcPath, UnityEngine.ImageConversion.EncodeToPNG(raw));
                }
                finally
                {
                    CasinoAvatarImage.DestroyTexture(raw);
                }

                Require(CasinoAvatarImage.ImportAndSave(srcPath, dstPath, out UnityEngine.Texture2D masked, out string err) &&
                        string.IsNullOrEmpty(err) && File.Exists(dstPath) && masked != null,
                    "Custom avatar import/save failed: " + err);
                try
                {
                    Require(masked.width == 128 && masked.height == 128, "Masked avatar texture must be 128x128.");
                    // Verify saved PNG on disk is square 128x128
                    var verifyDisk = new UnityEngine.Texture2D(2, 2, UnityEngine.TextureFormat.RGBA32, false);
                    try
                    {
                        Require(UnityEngine.ImageConversion.LoadImage(verifyDisk, File.ReadAllBytes(dstPath), false) &&
                                verifyDisk.width == 128 && verifyDisk.height == 128,
                            "Persisted profile-1.png must be compressed/resized to 128x128.");
                    }
                    finally
                    {
                        CasinoAvatarImage.DestroyTexture(verifyDisk);
                    }

                    // Verify reload produces valid masked texture
                    UnityEngine.Texture2D reloadedTex = CasinoAvatarImage.LoadMaskedAvatar(dstPath);
                    Require(reloadedTex != null && reloadedTex.width == 128 && reloadedTex.height == 128,
                        "Reloaded custom avatar texture failed.");
                    CasinoAvatarImage.DestroyTexture(reloadedTex);
                }
                finally
                {
                    CasinoAvatarImage.DestroyTexture(masked);
                }

                // 5. Hall of Honors 4-tier clickable filter buttons + full solo & LAN profile achievement reset
                var mpStore = new PartyProfileStore(Path.Combine(directory, "Multiplayer"));
                AchievementTracker lanSlot1 = mpStore.Honors(1);
                AchievementTracker lanSlot3 = mpStore.Honors(3);
                lanSlot1.RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.FirstMatch, Value = 1 });
                lanSlot3.RecordPartyHonor(new PartyHonorProgress { Honor = PartyHonor.FirstPot, Value = 1 });
                Require(lanSlot1.UnlockedCount == 1 && lanSlot3.UnlockedCount == 1,
                    "Failed to seed LAN honors across slots 1 and 3.");

                restarted.Navigate(CasinoPage.Achievements);
                var tierButtons = Enum.GetValues(typeof(AchievementTier)).Cast<AchievementTier>()
                    .ToDictionary(tier => tier, tier => root.Q<Button>("honor-tier-" + tier.ToString().ToLowerInvariant()));
                Require(tierButtons.Count == 4 && tierButtons.Values.All(button => button != null),
                    "Missing a clickable tier filter button.");
                foreach (AchievementTier tier in tierButtons.Keys)
                {
                    view.ToggleHonorTierFilter(tier);
                    Require(tierButtons.All(entry => entry.Value.ClassListContains("honors-tier-selected") == (entry.Key == tier)) &&
                        AchievementTracker.Catalog.All(definition =>
                            (root.Q("honor-card-" + definition.Id)?.style.display == DisplayStyle.Flex) == (definition.Tier == tier)),
                        $"Honor cards or filter selection did not match {tier}.");
                }

                view.ToggleHonorTierFilter(tierButtons.Keys.Last());
                int visibleAfterClear = AchievementTracker.Catalog.Count(d =>
                    root.Q("honor-card-" + d.Id)?.style.display == DisplayStyle.Flex);
                Require(tierButtons.Values.All(button => !button.ClassListContains("honors-tier-selected")) &&
                    visibleAfterClear == AchievementTracker.Catalog.Count,
                    "Clicking the active tier pill again did not clear the tier filter.");

                // Full reset wipes solo AND all LAN profile honor directories
                restarted.ResetAchievements();
                Require(restarted.Achievements.UnlockedCount == 0 &&
                        mpStore.Honors(1).UnlockedCount == 0 &&
                        mpStore.Honors(3).UnlockedCount == 0,
                    "ResetAchievements must wipe both solo achievements and all LAN profile honor slots.");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestV241DualCurrencyShopCollectionAndCosmetics()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "v241-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                // 1. All 3 original procedural Macau jazz BGM tracks synthesize cleanly and differ acoustically
                double[] trackRms = new double[3];
                CasinoBgmStyle[] styles = { CasinoBgmStyle.LisboaLounge, CasinoBgmStyle.MidnightVelvet, CasinoBgmStyle.JadePavilion };
                for (int sIdx = 0; sIdx < styles.Length; sIdx++)
                {
                    float[] buf = CasinoAudio.SynthesizeBgmBuffer(styles[sIdx], out int sr, out float dur);
                    Require(sr == 44100 && dur >= 32f && dur <= 48.5f && buf.Length > sr * 32,
                        $"BGM style {styles[sIdx]} produced invalid duration {dur:F2}s.");
                    double sumSq = 0;
                    float peak = 0;
                    for (int i = 0; i < buf.Length; i++)
                    {
                        sumSq += buf[i] * buf[i];
                        float abs = Math.Abs(buf[i]);
                        if (abs > peak) peak = abs;
                    }
                    trackRms[sIdx] = Math.Sqrt(sumSq / buf.Length);
                    Require(trackRms[sIdx] > 0.02 && peak <= 0.90f && Math.Abs(buf[0] - buf[buf.Length - 1]) < 0.08f,
                        $"BGM style {styles[sIdx]} failed audio quality/loop check.");
                }
                Require(CasinoAudio.BgmStyleName(CasinoBgmStyle.LisboaLounge) == "葡京雅韵" &&
                        CasinoAudio.BgmStyleName(CasinoBgmStyle.MidnightVelvet) == "路氹夜色" &&
                        CasinoAudio.BgmStyleName(CasinoBgmStyle.JadePavilion) == "南湾爵士",
                    "BGM track display names do not match Phase 2B Macau jazz catalog.");

                using var game = new CasinoController(null, directory, 241);
                game.SetAnimations(true);
                using var view = new CasinoView(root, game);
                view.Render();

                // 2. Dual-currency top bar capsules & quick exchange modal with insufficient JinCan auto-jump
                Require(root.Q<Label>("jincan-balance")?.text == "0" &&
                        root.Q<Button>("jincan-plus") != null &&
                        root.Q<Label>("chip-balance")?.text == "10,000" &&
                        root.Q<Button>("qm-plus") != null,
                    "Top-right dual-currency capsules (JinCan & QM) with '+' triggers are missing.");

                VisualElement modal = root.Q("qm-exchange-modal");
                Require(modal != null && modal.style.display == DisplayStyle.None, "Exchange modal must start hidden.");
                view.OpenExchangeModal();
                Require(modal.style.display == DisplayStyle.Flex &&
                        root.Q("exchange-preset-10") != null &&
                        root.Q("exchange-preset-50") != null &&
                        root.Q("exchange-preset-100") != null &&
                        root.Q("exchange-preset-500") != null,
                    "Exchange modal failed to open or is missing presets.");

                // Confirming with 0 JinCan must auto-close modal & jump to Store Recharge tab!
                view.SetExchangeDraft(50);
                view.ConfirmExchangeModal();
                Require(modal.style.display == DisplayStyle.None &&
                        game.ActivePage == CasinoPage.Store &&
                        game.ActiveStoreTab == StoreTab.Recharge &&
                        !string.IsNullOrEmpty(game.StoreFeedback),
                    "Insufficient JinCan during QM exchange did not auto-close modal and jump to Store Recharge tab.");

                // 3. Store 3-tab structure: Recharge -> DirectSale -> Treasure (including insufficient JinCan auto-jumps)
                Require(root.Q("store-tab-recharge") != null &&
                        root.Q("store-tab-directsale") != null &&
                        root.Q("store-tab-treasure") != null,
                    "Store is missing one of the three Phase 2B tabs.");

                // Attempting to buy a Direct Sale item or draw Treasure with 0 JinCan must auto-jump to Recharge
                game.SelectStoreTab(StoreTab.DirectSale);
                Require(root.Q("store-directsale-grid") != null, "Direct Sale grid did not mount.");
                Require(game.BuyCosmetic("card-back-lotus") == AccountResultCode.InsufficientJincan &&
                        game.ActiveStoreTab == StoreTab.Recharge,
                    "Buying a Direct Sale cosmetic with insufficient JinCan did not auto-jump to Recharge.");

                game.SelectStoreTab(StoreTab.Treasure);
                Require(root.Q("treasure-open-odds") != null && root.Q("treasure-open-history") != null &&
                        root.Q("treasure-wish-target") != null && root.Q("treasure-redemption") != null &&
                        root.Q("treasure-preview-strip") != null && root.Q("treasure-pool-card-table-golden-banquet") != null &&
                        root.Q("treasure-draw-10") != null &&
                        root.Q<Label>("treasure-epic-pity-label")?.text.Contains("0 / 10", StringComparison.Ordinal) == true &&
                        root.Q<Label>("treasure-pity-label")?.text.Contains("距必得传说还差 60 抽", StringComparison.Ordinal) == true,
                    "Treasure tab is missing disclosure, history, wish, redemption, thumbnail preview strip, ten-pull, or pity controls.");
                TreasureDrawResult lowDraw = game.DrawTreasure(1, new Random(241));
                Require(lowDraw.Code == AccountResultCode.InsufficientJincan &&
                        game.ActiveStoreTab == StoreTab.Recharge,
                    "Treasure draw with insufficient JinCan did not auto-jump to Recharge.");

                // Simulate USD 0.00 JinCan recharge (jincan-1280) + verify honor unlock toast displays +XX 金灿
                Require(root.Q<Toggle>("shop-quick-recharge") != null, "Store is missing the quick recharge toggle.");
                game.SelectPack("jincan-1280", quickRecharge: true);
                Require(game.ReceiptId.StartsWith("JC-SIM-", StringComparison.Ordinal) &&
                        game.JincanBalance >= 1280 &&
                        root.Q<Label>("jincan-balance")?.text == game.JincanBalance.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture),
                    "Simulated JinCan recharge did not credit account or update top bar.");
                Require(game.ActiveHonorToast != null &&
                        root.Q<Label>("honor-toast-reward")?.text.Contains("金灿", StringComparison.Ordinal) == true,
                    "Honor unlock toast did not display the awarded +XX 金灿 badge.");
                game.CancelCheckout();

                // Now exchange 50 JinCan -> +500 QM via modal
                long jincanBeforeEx = game.JincanBalance;
                view.OpenExchangeModal();
                view.SetExchangeDraft(50);
                view.ConfirmExchangeModal();
                view.ConfirmExchangeModal();
                Require(modal.style.display == DisplayStyle.None &&
                        game.JincanBalance == jincanBeforeEx - 50 &&
                        game.Balance == 10_500m,
                    "Modal JinCan-to-QM exchange did not deduct 50 JinCan and credit 500 QM.");

                // 4. Direct Sale purchase & equip across CardBack, CardFace, ChipStyle, AvatarFrame, PartyEffect, BgmTrack
                game.SelectStoreTab(StoreTab.DirectSale);
                Require(game.BuyCosmetic("card-back-porcelain") == AccountResultCode.Success &&
                        game.BuyCosmetic("faces-black-gold") == AccountResultCode.Success &&
                        game.BuyCosmetic("chips-obsidian") == AccountResultCode.Success &&
                        game.BuyCosmetic("bgm-cotai") == AccountResultCode.Success,
                    "Direct Sale cosmetic purchases failed.");

                // 5. Treasure single draw (60) & five-pull (270) with deterministic RNG
                game.SelectStoreTab(StoreTab.Treasure);
                long jincanBeforeDraw = game.JincanBalance;
                TreasureDrawResult single = game.DrawTreasure(1, new Random(7));
                Require(single.Code == AccountResultCode.Success && single.JincanSpent == 60 &&
                        single.Prizes.Count == 1 && root.Q("treasure-results-panel") != null,
                    "Treasure single draw failed.");
                TreasureDrawResult five = game.DrawTreasure(5, new Random(8));
                Require(five.Code == AccountResultCode.Success && five.JincanSpent == 270 &&
                        five.Prizes.Count == 5 &&
                        game.JincanBalance == jincanBeforeDraw - 330 + single.JincanReturned + five.JincanReturned,
                    "Treasure five-pull draw failed or did not conserve JinCan with rebates.");
                int drawRevision = game.TreasureDrawRevision;
                view.RequestTreasureDraw(1);
                view.RequestTreasureDraw(5);
                Require(game.TreasureDrawRevision == drawRevision + 1,
                    "Rapid clicks across the two Treasure buttons placed more than one order.");

                // 6. Collection Hall: all 7 tabs, owned/locked rendering, preview & live equip propagation
                game.Navigate(CasinoPage.Collection);
                foreach (CosmeticCategory cat in Enum.GetValues(typeof(CosmeticCategory)))
                {
                    Require(root.Q("collection-tab-" + cat.ToString().ToLowerInvariant()) != null,
                        $"Collection Hall missing category tab {cat}.");
                }
                view.SelectCollectionCategory(CosmeticCategory.CardBack);
                Require(root.Q("collection-card-card-back-porcelain") != null &&
                        root.Q("collection-card-card-back-porcelain").ClassListContains("cosmetic-owned") &&
                        root.Q("collection-card-card-back-lotus").ClassListContains("cosmetic-locked") &&
                        root.Q("collection-goto-card-back-lotus") != null,
                    "Collection Hall did not distinguish owned vs locked items or mount direct store link.");

                Require(game.EquipCosmetic("card-back-porcelain") == AccountResultCode.Success &&
                        game.EquipCosmetic("faces-black-gold") == AccountResultCode.Success &&
                        game.EquipCosmetic("chips-obsidian") == AccountResultCode.Success &&
                        game.EquipCosmetic("bgm-cotai") == AccountResultCode.Success,
                    "Equipping purchased cosmetics failed.");
                Require(VectorPlayingCard.ActiveBackSkin == "card-back-porcelain" &&
                        VectorPlayingCard.ActiveFaceSkin == "faces-black-gold" &&
                        CasinoChipGraphic.ActiveChipStyle == "chips-obsidian" &&
                        game.Audio.CurrentBgmStyle == CasinoBgmStyle.MidnightVelvet,
                    "Equipped cosmetics did not propagate to VectorPlayingCard, CasinoChipGraphic, and CasinoAudio.");

                view.SelectCollectionItem("bgm-cotai");
                var audition = root.Q<Button>("collection-preview-audition");
                Require(audition != null && !audition.enabledSelf && audition.text == "当前播放中" &&
                        game.PreviewingBgmTrackId == null && game.Audio.CurrentBgmStyle == CasinoBgmStyle.MidnightVelvet,
                    "Selecting the equipped BGM should leave it playing with audition disabled.");
                view.SelectCollectionItem("bgm-nam-van");
                audition = root.Q<Button>("collection-preview-audition");
                Require(audition != null && audition.enabledSelf && audition.text == "停止试听" &&
                        game.PreviewingBgmTrackId == "bgm-nam-van" && game.Audio.CurrentBgmStyle == CasinoBgmStyle.JadePavilion,
                    "Selecting a different BGM did not start its preview.");
                view.SelectCollectionItem("bgm-cotai");
                audition = root.Q<Button>("collection-preview-audition");
                Require(audition != null && !audition.enabledSelf && audition.text == "当前播放中" &&
                        game.PreviewingBgmTrackId == null && game.Audio.CurrentBgmStyle == CasinoBgmStyle.MidnightVelvet,
                    "Selecting the equipped BGM did not stop the other preview and restore playback.");

                var blackGoldCard = new VectorPlayingCard();
                root.Add(blackGoldCard);
                blackGoldCard.SetFace(new Card(1, Suit.Spades));
                Require(blackGoldCard.ClassListContains("card-face-black-gold"),
                    "VectorPlayingCard did not apply Black Gold card face class.");
                blackGoldCard.RemoveFromHierarchy();

                // 7. Persistence across restart: solo QM, JinCan & equipped cosmetics all persist permanently
                decimal persistedBalance = game.Balance;
                long persistedJincan = game.JincanBalance;
                using (var restarted = new CasinoController(null, directory, 242))
                {
                    Require(restarted.Balance == persistedBalance &&
                            restarted.JincanBalance == persistedJincan &&
                            restarted.IsCosmeticEquipped("card-back-porcelain") &&
                            restarted.IsCosmeticEquipped("faces-black-gold") &&
                            restarted.IsCosmeticEquipped("chips-obsidian") &&
                            restarted.IsCosmeticEquipped("bgm-cotai") &&
                            VectorPlayingCard.ActiveBackSkin == "card-back-porcelain" &&
                            VectorPlayingCard.ActiveFaceSkin == "faces-black-gold" &&
                            CasinoChipGraphic.ActiveChipStyle == "chips-obsidian" &&
                            restarted.Audio.CurrentBgmStyle == CasinoBgmStyle.MidnightVelvet,
                        "Restart did not preserve permanent solo QM balance, JinCan, and equipped cosmetics.");
                }
            }
            finally
            {
                // Restore default static visual states for subsequent smoke suites
                VectorPlayingCard.SetSkins("card-back-crimson", "faces-ivory");
                CasinoChipGraphic.SetChipStyle("chips-ceramic");
                CasinoTableThemeStyle.SetTheme("table-green-felt", false);
                CasinoAvatar.SetCosmeticFrame("frame-classic");
                PartyMotion.SetEquippedEffect("party-effect-standard");
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestV250LobbyAndFloorClarityRefactor()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "v250-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                using var game = new CasinoController(null, directory, 250);
                game.SetAnimations(true);
                using var view = new CasinoView(root, game);
                view.Render();

                // 1. Compact Lobby Hero, Quick Gift & 4-Category Macau Game Filtering (10 / 5 / 4 / 1)
                Require(root.Q<Button>("lobby-enter-floor") != null &&
                        root.Q<Button>("lobby-quick-gift") != null &&
                        root.Q<TextField>("gift-code-input") != null &&
                        root.Q<Button>("gift-code-submit") != null &&
                        root.Q<Button>("lobby-cat-all") != null &&
                        root.Q<Button>("lobby-cat-pokercards") != null &&
                        root.Q<Button>("lobby-cat-dicewheel") != null &&
                        root.Q<Button>("lobby-cat-electronic") != null,
                    "Lobby is missing compact hero actions, gift dock, or 4 Macau category filter tabs.");

                int CountVisibleLobbyCards() => root.Query<VisualElement>(className: "game-card").ToList()
                    .Count(c => c.style.display != DisplayStyle.None);

                Require(CountVisibleLobbyCards() == 10, "Lobby '全部 (10)' must display all 10 games.");

                view.SelectLobbyCategory(LobbyGameCategory.PokerCards);
                Require(CountVisibleLobbyCards() == 5 &&
                        root.Q("lobby-card-holdem")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-baccarat")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-blackjack")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-studpoker")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-casinowar")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-roulette")?.style.display == DisplayStyle.None,
                    "Lobby '扑克牌类' filter must display exactly Hold'em, Baccarat, Blackjack, Caribbean Stud, and Casino War.");

                view.SelectLobbyCategory(LobbyGameCategory.DiceWheel);
                Require(CountVisibleLobbyCards() == 4 &&
                        root.Q("lobby-card-roulette")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-sicbo")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-craps")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-fantan")?.style.display == DisplayStyle.Flex &&
                        root.Q("lobby-card-slots")?.style.display == DisplayStyle.None,
                    "Lobby '骰轮传统' filter must display exactly Roulette, Sic Bo, Craps, and Fan-Tan.");

                view.SelectLobbyCategory(LobbyGameCategory.Electronic);
                Require(CountVisibleLobbyCards() == 1 &&
                        root.Q("lobby-card-slots")?.style.display == DisplayStyle.Flex,
                    "Lobby '电子机台' filter must display only Classic Slots.");

                view.SelectLobbyCategory(LobbyGameCategory.All);
                Require(CountVisibleLobbyCards() == 10, "Returning to '全部 (10)' did not restore all 10 game cards.");

                // 2. 86-Table Floor: Default 4-Hall Zoomed View, Hall Tabs, Overview Toggle & Decluttered Mode
                game.Navigate(CasinoPage.Floor);
                double time = 0;
                for (int t = 0; t < 16; t++)
                    game.TickFloor(time += 0.35);

                VisualElement map = root.Q("floor-blueprint-map");
                VisualElement list = root.Q("floor-list-view");
                Require(map != null && list != null &&
                        view.ActiveFloorViewMode == FloorViewMode.Blueprint &&
                        !view.IsFloorOverviewMode &&
                        map.ClassListContains("floor-map-zoomed") &&
                        map.style.display == DisplayStyle.Flex &&
                        list.style.display == DisplayStyle.None,
                    "Casino Floor must default to 4-hall zoomed blueprint view.");

                Require(root.Q<Button>("floor-hall-mainconcourse")?.text.Contains("主厅综合区", StringComparison.Ordinal) == true &&
                        root.Q<Button>("floor-hall-holdemrooms")?.text.Contains("贵宾扑克厅", StringComparison.Ordinal) == true &&
                        root.Q<Button>("floor-hall-pavilionsalon")?.text.Contains("传统骰轮厅", StringComparison.Ordinal) == true &&
                        root.Q<Button>("floor-hall-goldenreelarcade")?.text.Contains("电子机台廊", StringComparison.Ordinal) == true &&
                        root.Q<Button>("floor-hall-overview")?.text.Contains("全场总览", StringComparison.Ordinal) == true,
                    "Casino Floor is missing one of the 4 Macau hall tabs or the Full Overview toggle.");

                // Switch halls and verify only the active hall wing is displayed in zoomed mode
                view.SelectFloorHall(ClubZone.HoldemRooms);
                Require(view.ActiveFloorZone == ClubZone.HoldemRooms &&
                        root.Q("floor-zone-holdemrooms")?.style.display == DisplayStyle.Flex &&
                        root.Q("floor-zone-mainconcourse")?.style.display == DisplayStyle.None &&
                        root.Q("floor-zone-pavilionsalon")?.style.display == DisplayStyle.None &&
                        root.Q("floor-zone-goldenreelarcade")?.style.display == DisplayStyle.None,
                    "Selecting '贵宾扑克厅' in zoomed mode must display only the Hold'em VIP wing.");

                // Toggle Full Overview -> all 4 wings visible and nodes switch to compact overview class
                view.SetFloorOverviewMode(true);
                Require(view.IsFloorOverviewMode &&
                        map.ClassListContains("floor-map-overview") &&
                        root.Q("floor-zone-mainconcourse")?.style.display == DisplayStyle.Flex &&
                        root.Q("floor-zone-holdemrooms")?.style.display == DisplayStyle.Flex &&
                        root.Q("floor-zone-pavilionsalon")?.style.display == DisplayStyle.Flex &&
                        root.Q("floor-zone-goldenreelarcade")?.style.display == DisplayStyle.Flex &&
                        root.Query<BlueprintTableNode>().ToList().All(n => n.ClassListContains("blueprint-node-overview")),
                    "Full Overview mode must display all 4 zone wings with decluttered overview nodes.");

                // 3. One-Click Blueprint / List View Switching & Filter Toolbar (Game + Open Seats + Active Tables)
                view.SetFloorViewMode(FloorViewMode.List);
                Require(view.ActiveFloorViewMode == FloorViewMode.List &&
                        map.style.display == DisplayStyle.None &&
                        list.style.display == DisplayStyle.Flex &&
                        list.Query<VisualElement>(className: "floor-list-row").ToList().Count == 86,
                    "List view must mount all 86 high-readability table rows.");

                view.SelectFloorGameFilter(GameKind.Roulette);
                int rouletteRows = list.Query<VisualElement>(className: "floor-list-row").ToList()
                    .Count(r => r.style.display == DisplayStyle.Flex);
                Require(rouletteRows == 7, $"Filtering by Roulette in List view should show 7 tables, saw {rouletteRows}.");

                view.SetFloorOnlyOpenSeats(true);
                view.SetFloorOnlyActiveTables(true);
                int expectedFiltered = game.Floor.Tables.Count(t =>
                    t.Game == GameKind.Roulette &&
                    t.Guests.Count < t.Capacity &&
                    (t.IsBusy || t.Guests.Count > 0 || t.UnclaimedProfit > 0));
                int visibleFiltered = list.Query<VisualElement>(className: "floor-list-row").ToList()
                    .Count(r => r.style.display == DisplayStyle.Flex);
                Require(visibleFiltered == expectedFiltered &&
                        root.Q<Button>("floor-filter-reset")?.style.display == DisplayStyle.Flex,
                    $"Combined open-seat & active filter mismatch (expected {expectedFiltered}, saw {visibleFiltered}).");

                view.ResetFloorFilters();
                view.SetFloorOverviewMode(true);
                view.SetFloorViewMode(FloorViewMode.List);
                int allRowsAfterReset = list.Query<VisualElement>(className: "floor-list-row").ToList()
                    .Count(r => r.style.display == DisplayStyle.Flex);
                Require(allRowsAfterReset == 86, "Resetting filters in Overview List view did not restore all 86 rows.");

                // 4. Right Inspector Panel: Hover Preview vs Locked Table, AI Patron Bankrolls & Trend Summary
                CasinoTable occupiedTable = game.Floor.Tables.FirstOrDefault(t => t.Guests.Count > 0 && t != game.ObservedTable)
                    ?? game.Floor.Tables[10];
                view.PreviewFloorTable(occupiedTable);
                Require(root.Q<Label>("floor-watch-name")?.text == occupiedTable.Name &&
                        root.Q<Label>("floor-preview-tag")?.text.Contains("悬停预览", StringComparison.Ordinal) == true &&
                        !string.IsNullOrEmpty(root.Q<Label>("floor-trend-summary")?.text),
                    "Hover preview did not immediately update right inspector title, preview tag, and trend summary.");

                if (occupiedTable.Guests.Count > 0)
                {
                    Require(root.Q("floor-inspector-panel").Query<Label>(className: "floor-seat-bankroll").ToList().Count >= occupiedTable.Guests.Count,
                        "Right inspector must show bankroll/chips for each seated AI patron.");
                }

                view.PreviewFloorTable(null);
                Require(root.Q<Label>("floor-watch-name")?.text == game.ObservedTable.Name &&
                        root.Q<Label>("floor-preview-tag")?.text.Contains("锁定", StringComparison.Ordinal) == true,
                    "Leaving hover did not restore the locked table on the right inspector.");

                // 5. Lobby One-Click Seating (QuickSeatGame) enters an open table cleanly
                game.Navigate(CasinoPage.Lobby);
                game.QuickSeatGame(CasinoPage.Baccarat);
                Require(game.ActivePage == CasinoPage.Baccarat || game.RequestedTable?.Game == GameKind.Baccarat,
                    "QuickSeatGame(Baccarat) did not immediately seat or queue the player at a Baccarat table.");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestV261Phase4bLanPresentationAndPreferences()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "v261-smoke-" + Guid.NewGuid().ToString("N"));
            var root = new VisualElement();
            try
            {
                // 1. ShowLanChatBubbles default true, toggle + persistence in preferences.json, Settings LAN tab toggle
                using (var game = new CasinoController(null, directory, 261))
                {
                    Require(game.ShowLanChatBubbles, "ShowLanChatBubbles should default to true.");
                    using var view = new CasinoView(root, game);
                    game.Navigate(CasinoPage.Settings);
                    view.Render();
                    Button bubbleToggle = root.Q<Button>("toggle-lan-chat-bubbles");
                    Require(bubbleToggle != null && bubbleToggle.text == "已开启",
                        "Settings LAN tab must expose toggle-lan-chat-bubbles defaulting to enabled.");
                    game.SetShowLanChatBubbles(false);
                    Require(!game.ShowLanChatBubbles && root.Q<Button>("toggle-lan-chat-bubbles")?.text == "已关闭",
                        "Toggling ShowLanChatBubbles did not update state or UI.");
                }

                using (var reloaded = new CasinoController(null, directory, 261))
                {
                    Require(!reloaded.ShowLanChatBubbles, "ShowLanChatBubbles preference did not persist across reload.");
                    reloaded.SetShowLanChatBubbles(true);
                }

                // 2. Network avatar strict PNG encoder (<= 12 KiB, passes PartyAvatar.Create) & masked decode fallback
                Directory.CreateDirectory(directory);
                string noisyAvatarPath = Path.Combine(directory, "noisy-avatar.png");
                var noisyTex = new UnityEngine.Texture2D(128, 128, UnityEngine.TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new UnityEngine.Color32[128 * 128];
                    uint rng = 0x1234ABCDu;
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        rng = rng * 1664525u + 1013904223u;
                        pixels[i] = new UnityEngine.Color32((byte)(rng >> 24), (byte)(rng >> 16), (byte)(rng >> 8), 255);
                    }
                    noisyTex.SetPixels32(pixels);
                    noisyTex.Apply(false, false);
                    File.WriteAllBytes(noisyAvatarPath, UnityEngine.ImageConversion.EncodeToPNG(noisyTex));
                }
                finally
                {
                    CasinoAvatarImage.DestroyTexture(noisyTex);
                }

                byte[] netPng = CasinoAvatarImage.LoadNetworkAvatarPng(noisyAvatarPath);
                Require(netPng != null && netPng.Length <= PartyAvatar.MaxBytes && PartyAvatar.Create(netPng) != null,
                    "LoadNetworkAvatarPng must produce a valid protocol-v4 PNG within 12 KiB even for noisy photos.");

                UnityEngine.Texture2D decoded = CasinoAvatarImage.LoadMaskedAvatarFromBytes(netPng);
                try
                {
                    Require(decoded != null && decoded.width == CasinoAvatarImage.TargetSize && decoded.height == CasinoAvatarImage.TargetSize,
                        "LoadMaskedAvatarFromBytes failed to decode a valid network avatar PNG.");
                }
                finally
                {
                    CasinoAvatarImage.DestroyTexture(decoded);
                }

                Require(CasinoAvatarImage.LoadMaskedAvatarFromBytes(new byte[] { 1, 2, 3, 4 }) == null,
                    "LoadMaskedAvatarFromBytes must return null gracefully on corrupt bytes.");

                // 3. Card flip highlight & LAN cosmetic graphics instantiation
                var card = new VectorPlayingCard("card-back-porcelain", "faces-four-color");
                card.SetFlipHighlight(true);
                Require(card.ClassListContains("party-card-flipping"), "Card flip highlight did not apply class.");
                card.SetFlipHighlight(false);
                Require(!card.ClassListContains("party-card-flipping"), "Card flip highlight did not clear class.");

                var felt = new PartyFelt("table-golden-banquet");
                var dragon = new PartyMotion(UnityEngine.Vector2.zero, new UnityEngine.Vector2(100, 100), PartyMotionKind.Flowers, 1.5f, "party-effect-dragon");
                var champagne = new PartyMotion(UnityEngine.Vector2.zero, new UnityEngine.Vector2(100, 100), PartyMotionKind.Payout, 1.0f, "party-effect-champagne");
                Require(felt != null && !dragon.IsFinished && !champagne.IsFinished, "LAN cosmetic felt or motion failed to initialize.");
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestReleaseBoundaries()
        {
            string directory = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "release-smoke-" + Guid.NewGuid().ToString("N"));
            try
            {
                TestWagerInterruption(Path.Combine(directory, "wagers"));
                TestPokerAccounting(Path.Combine(directory, "poker"), 0);
                TestPokerAccounting(Path.Combine(directory, "poker-full"), 519);
                TestUnclaimedCheckpoint(Path.Combine(directory, "checkpoint"));
                TestStoreAndReset(Path.Combine(directory, "store"));
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        private static void TestWagerInterruption(string directory)
        {
            using var game = new CasinoController(null, directory, 64);
            game.SetPatronCount(0);
            double time = 0;
            CasinoTable table = game.Floor.Tables.First(t => t.Game == GameKind.Baccarat);
            game.ObserveTable(table);
            game.JoinObservedTable();
            while (!game.CanPlay && time < 10)
                game.TickFloor(time += 0.25);
            Require(game.CanPlay, "A held Baccarat table with no guests did not open.");
            game.SelectWager(200);
            game.SelectBet("Banker");
            game.Play();
            game.SelectBet("Player");
            game.Play();
            Require(table.PlayerTickets.Count == 2 && game.Balance == 9600m,
                "Different main-button selections must reserve separate tickets.");
            game.RefundBaccaratFelt(BaccaratBet.Banker);
            game.RefundBaccaratFelt(BaccaratBet.Banker);
            Require(table.PlayerTickets.Count == 1 && table.PlayerTickets[0].Baccarat == BaccaratBet.Player &&
                    game.Balance == 9800m, "Rapid right click refunded another selection or refunded twice.");
            game.RefundBaccaratFelt(BaccaratBet.Player);
            Require(game.Balance == 10000m && table.SettleSharedPlayer == null, "Final refund did not release the round callback.");

            foreach (GameKind kind in new[] { GameKind.Blackjack, GameKind.StudPoker })
            {
                table = game.Floor.Tables.First(t => t.Game == kind);
                game.SetAnimations(false);
                game.ObserveTable(table);
                game.JoinObservedTable();
                double deadline = time + 10;
                while (!game.CanPlay && time < deadline)
                    game.TickFloor(time += 0.25);
                Require(game.CanPlay, "Could not join a solo table.");
                int records = game.RoundsPlayed;
                decimal funds = game.Balance;
                const int wager = 100;
                game.SelectWager(wager);
                game.Play();
                game.Play();
                game.TickFloor(time += 0.20);
                Require(game.IsRevealing && game.Balance == funds - wager && game.RoundsPlayed == records,
                    "An opening deal must reserve the wager once, including after a double click.");
                game.SetAnimations(true);
                game.ReturnToFloor();
                game.Navigate(CasinoPage.Settings);
                game.Navigate(CasinoPage.Lobby);
                deadline = time + 4;
                while (game.RoundsPlayed == records && time < deadline)
                    game.TickFloor(time += 0.20);
                game.TickFloor(time += 0.50);
                Require(game.RoundsPlayed == records + 1 && !table.SoloPlayerRound && !game.Sequencer.IsSequencing &&
                    game.Balance + table.UnclaimedProfit == funds + game.Records[0].Profit,
                    "Skipping a deal and leaving the table must settle once and reconcile the wallet and unclaimed funds.");
            }
        }

        private static void TestPokerAccounting(string directory, int patronCount)
        {
            using var game = new CasinoController(null, directory, 151);
            game.SetAnimations(true);
            game.SetPatronCount(patronCount);
            game.Redeem("777");
            CasinoTable table = game.Floor.Tables.First(t => t.Stakes == PokerStakes.Levels[1]);
            game.ObserveTable(table);
            game.JoinObservedTable();
            decimal funds = game.Balance;
            double time = 0;
            while (game.PlayerPokerRound?.Turn != 0 && time < 40)
                game.TickFloor(time += 0.25);
            HoldemRound hand = game.PlayerPokerRound;
            Require(hand?.Turn == 0 && hand.CanRaise && game.Balance == funds - hand.Seats[0].TotalBet * 10,
                $"Poker with {patronCount} patrons did not recruit or deduct blinds correctly.");
            game.ActHoldem(HoldemAction.Raise, hand.MaximumRaiseTo);
            Require(hand.Seats[0].Chips == 0 && game.Balance == funds % 10m, "All-in must preserve the fractional wallet remainder.");
            game.ReturnToFloor();
            while (game.RoundsPlayed == 0 && time < 80)
                game.TickFloor(time += 0.25);
            Require(hand.Result != null && !hand.Seats[0].Folded && game.RoundsPlayed == 1 &&
                    game.Balance + table.UnclaimedProfit == funds + hand.Result.Profit &&
                    game.Balance + table.UnclaimedProfit == hand.Seats[0].Chips * 10 + funds % 10m &&
                    !game.Sequencer.IsHoldemRunoutAnimating(hand, compact: false),
                $"Detached all-in with {patronCount} patrons did not reconcile the stack and wallet or left presentation cues active.");
        }

        private static void TestUnclaimedCheckpoint(string directory)
        {
            const int tableId = 1;
            var saved = new Session(directory);
            saved.Record(new RoundResult(GameKind.Baccarat, 200, 190), "Banker", "Win", tableId);
            using (var restored = new CasinoController(null, directory, 64))
            {
                restored.SetPatronCount(0);
                CasinoTable table = restored.Floor.Tables.First(t => t.Id == tableId);
                Require(restored.Balance == 10000m && table.UnclaimedProfit == 190m && restored.RoundsPlayed == 1,
                    "Auto-restoring the checkpoint must retain pending winnings without crediting them yet.");
                restored.ObserveTable(table);
                restored.JoinObservedTable();
                Require(restored.Balance == 10190m && table.UnclaimedProfit == 0m, "Joining a restored table must pay winnings once.");
            }
            using var reopened = new CasinoController(null, directory, 64);
            Require(reopened.Balance == 10190m && reopened.Floor.Tables.All(t => t.UnclaimedProfit == 0m),
                "A collected win remained in the next checkpoint.");
        }

        private static void TestStoreAndReset(string directory)
        {
            using var game = new CasinoController(null, directory, 64);
            game.OpenStoreTab(StoreTab.Recharge);
            foreach (JincanPack pack in CasinoController.Packs)
            {
                long before = game.JincanBalance;
                game.SelectPack(pack.Id);
                game.CancelCheckout();
                game.ConfirmCheckout();
                Require(game.JincanBalance == before, "A cancelled checkout must not issue JinCan.");
                game.SelectPack(pack.Id);
                game.SelectPayment(pack.BonusJincan > 0 ? CheckoutMethod.TestWallet : CheckoutMethod.TestCard);
                game.ConfirmCheckout();
                string receipt = game.ReceiptId;
                game.ConfirmCheckout();
                Require(game.JincanBalance >= before + pack.TotalJincan && game.ReceiptId == receipt && receipt.StartsWith("JC-SIM-"),
                    "A repeated confirmation must preserve one simulated receipt and one JinCan credit.");
                game.CancelCheckout();
            }

            game.ResetAchievements();
            decimal balance = game.Balance;
            long jincanAfterReset = game.JincanBalance;
            game.TickFloor(0.25);
            Require(game.Balance == balance && game.JincanBalance == jincanAfterReset &&
                    game.Achievements.UnlockedCount == 0 && game.ActiveHonorToast == null,
                "Debug reset must preserve cash and JinCan, and suppress stale unlocks on the next floor tick.");
            game.Navigate(CasinoPage.Lobby);
            game.Redeem("777");
            Require(game.Achievements.IsUnlocked("cc_gift_or_store") && game.ActiveHonorToast != null &&
                    game.JincanBalance == jincanAfterReset,
                "A new qualifying action after reset must unlock achievements again without double-crediting claimed honor JinCan.");
        }
    }
}
#endif
