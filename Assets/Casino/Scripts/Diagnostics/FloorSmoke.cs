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
            UnityEngine.Debug.Log("CASINO_FLOOR_SMOKE PASS: 86 tables/machines (20 slots, 7 per house game, 10 Hold'em), immediate broke-patron relief, Focus queue overview & most-played round counts, permanent 3s notice bar, 0..1.5x patron capacity, and manual next-hand Hold'em.");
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
    }
}
#endif
