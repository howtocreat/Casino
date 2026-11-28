using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal sealed class HoldemTable
    {
        private readonly CasinoTable table;
        private readonly Random deckRandom;
        private CasinoPatron[] players;
        private long[] startingChips;
        private int nextButton;
        private double playerTurnAt;
        private bool playerDeparted;
        internal HoldemRound Round { get; private set; }
        internal bool ForPlayer { get; private set; }
        internal bool Running => Round != null && Round.Result == null;
        internal bool InProgress => ForPlayer && Running;
        internal double PlayerDeadline => playerTurnAt + 25;
        internal bool IsPlaying(CasinoPatron guest) => Running && Array.IndexOf(players, guest) >= 0;
        internal IReadOnlyList<(string Name, long Chips)> Opponents =>
            table.Guests.Select(guest => (guest.Name, guest.PokerChips)).ToArray();

        internal HoldemTable(CasinoTable table, int seed)
        {
            this.table = table;
            deckRandom = new Random(seed);
        }

        internal bool Deal(long? playerChips, double now, CasinoFloor floor)
        {
            if (Running)
                return false;
            CasinoPatron[] guests = table.Guests.Where(guest => guest.PokerChips > 0)
                .Take(playerChips.HasValue ? HoldemRound.MaxOpponents : HoldemRound.MaxOpponents + 1).ToArray();
            if (guests.Length < (playerChips.HasValue ? CasinoFloor.PlayerPokerOpponents : 2))
                return false;

            ForPlayer = playerChips.HasValue;
            playerDeparted = false;
            players = ForPlayer ? new CasinoPatron[] { null }.Concat(guests).ToArray() : guests;
            var seats = players.Select(patron => patron == null ? ("你", playerChips.Value) :
                (patron.Name, patron.PokerChips)).ToArray();
            startingChips = seats.Select(seat => seat.Item2).ToArray();
            int button = nextButton % seats.Length;
            nextButton = button + 1;
            Round = new HoldemRound(deckRandom, seats, button,
                table.Stakes.SmallBlind / WagerLimits.ChipSize, table.Stakes.BigBlind / WagerLimits.ChipSize, chargeRake: true);
            playerTurnAt = now;
            table.AddLine($"发出底牌 · {Round.Seats[button].Name} 坐按钮位");
            if (Round.Result != null)
                Finish(now, floor);
            return true;
        }

        internal bool ActPlayer(HoldemAction action, long raiseTo, double now, CasinoFloor floor)
        {
            if (!InProgress || Round.Turn != 0 || playerDeparted || now >= PlayerDeadline)
                return false;
            return Move(action, raiseTo, now, Math.Max(0, now - playerTurnAt), floor);
        }

        internal void DepartPlayer(double now, CasinoFloor floor)
        {
            if (!InProgress)
                return;
            playerDeparted = true;
            if (Round.Turn == 0)
                Move(HoldemAction.Fold, 0, now, -1, floor);
        }

        internal bool StepBot(double now, Random random, CasinoFloor floor)
        {
            if (!Running)
                return false;
            if (ForPlayer && Round.Turn == 0)
            {
                if (playerDeparted || now >= PlayerDeadline)
                    return Move(HoldemAction.Fold, 0, now, -1, floor);
                return false;
            }

            int turn = Round.Turn;
            CasinoPatron patron = players[turn];
            if (patron.LowOnFunds && random.NextDouble() < 0.60 + patron.Thrill * 0.25)
            {
                var shortStackAction = Round.CanRaise ? HoldemAction.Raise :
                    Round.ToCall > 0 ? HoldemAction.Call : HoldemAction.Check;
                return Move(shortStackAction, Round.MaximumRaiseTo, now, -1, floor);
            }
            int observe = Round.Moves.Where(move => move.Street == Round.Street && move.Action == HoldemAction.Raise &&
                    move.Seat != turn && !Round.Seats[move.Seat].Folded)
                .Select(move => move.Seat).DefaultIfEmpty(-1).Last();
            if (observe < 0)
                observe = ForPlayer && !Round.Seats[0].Folded ? 0 : Enumerable.Range(0, players.Length)
                    .Where(index => index != turn && !Round.Seats[index].Folded)
                    .OrderByDescending(index => Round.Seats[index].StreetBet).First();
            PokerRead read = players[observe]?.Read ?? floor.PlayerRead;
            PokerDecision decision = HoldemPolicy.Decide(Round, patron.Poker, read, observe, random, samples: 40);
            return Move(decision.Action, decision.RaiseTo, now, -1, floor);
        }

        private bool Move(HoldemAction action, long raiseTo, double now, double seconds, CasinoFloor floor)
        {
            int turn = Round.Turn;
            HoldemRound.Seat acting = Round.Seats[turn];
            long before = acting.TotalBet;
            long stack = acting.Chips;
            HoldemStreet street = Round.Street;
            if (!Round.Act(turn, action, raiseTo, seconds))
                return false;

            HoldemMove move = Round.Moves[Round.Moves.Count - 1];
            if (players[turn] == null)
                floor.PlayerRead.Observe(move);
            else
                players[turn].Read.Observe(move);

            long paid = acting.TotalBet - before;
            string verb = action switch
            {
                HoldemAction.Fold => "弃牌",
                HoldemAction.Check => "过牌",
                HoldemAction.Call when paid < stack => "跟注",
                HoldemAction.Raise when paid < stack => "加注",
                _ => "全押"
            };
            table.AddLine(acting.Name + " " + verb + (paid > 0 ? $" · {paid * WagerLimits.ChipSize:N0} QM" : ""));
            if (Round.Street != street)
                table.AddLine($"{StreetName(Round.Street)} · {CasinoHouseRound.Cards(Round.Board)}");
            if (Round.Turn == 0 && ForPlayer)
                playerTurnAt = now;

            if (Round.Result != null)
                Finish(now, floor);
            return true;
        }

        private void Finish(double now, CasinoFloor floor)
        {
            table.AddLine(ForPlayer ? Round.ResultDetail :
                $"{(Round.Showdown ? "摊牌" : "弃牌结算")} · 派彩 {Round.Pot * WagerLimits.ChipSize:N0} QM · 抽水 {Round.Rake * WagerLimits.ChipSize:N0} QM");
            for (int index = 0; index < players.Length; index++)
            {
                CasinoPatron guest = players[index];
                if (guest == null)
                    continue;
                guest.PokerChips = Round.Seats[index].Chips;
                decimal net = (guest.PokerChips - startingChips[index]) * (decimal)WagerLimits.ChipSize;
                table.AddLine($"{guest.Name} · {net:+#,0;-#,0;0} QM");
                if (net > 0)
                    floor.ReportWin(guest.Name, table, net, Round.Seats[index].TotalBet * (decimal)WagerLimits.ChipSize, now);
                guest.Record(GameKind.Holdem, net);
            }
            floor.FinishPoker(table, Round.Rake);
            table.OnPokerSettled(now);
        }

        internal static string StreetName(HoldemStreet street) => street switch
        {
            HoldemStreet.Flop => "翻牌", HoldemStreet.Turn => "转牌", HoldemStreet.River => "河牌", _ => "翻牌前"
        };
    }
}
