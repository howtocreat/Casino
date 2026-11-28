using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal readonly struct WealthStanding
    {
        internal readonly int Rank;
        internal readonly int TotalParticipants;
        internal readonly int PatronCount;
        internal readonly decimal PlayerFunds;
        internal readonly CasinoPatron TopPatron;
        internal readonly CasinoPatron NextAheadPatron;
        internal readonly decimal DeficitToNext;
        internal readonly int SurpassedPatrons;

        internal bool IsFirstOverall => Rank == 1;
        internal bool SharesFirstPlace => IsFirstOverall && TopPatron != null && TopPatron.Funds == PlayerFunds;

        internal WealthStanding(int rank, int totalParticipants, int patronCount, int surpassedPatrons, decimal playerFunds,
            CasinoPatron topPatron, CasinoPatron nextAheadPatron, decimal deficitToNext)
        {
            Rank = rank;
            TotalParticipants = totalParticipants;
            PatronCount = patronCount;
            SurpassedPatrons = surpassedPatrons;
            PlayerFunds = playerFunds;
            TopPatron = topPatron;
            NextAheadPatron = nextAheadPatron;
            DeficitToNext = deficitToNext;
        }
    }

    internal sealed class WinNotice
    {
        internal readonly string Winner;
        internal readonly string Table;
        internal readonly decimal Profit;

        internal WinNotice(string winner, string table, decimal profit)
        {
            Winner = winner;
            Table = table;
            Profit = profit;
        }
    }

    internal sealed class CasinoFloor
    {
        internal const int ReliefAmount = 2777;
        internal const int PlayerPokerOpponents = 4;
        internal const int DefaultPatrons = 30;
        internal const int MinimumPatrons = 0;
        internal const double NoticeSeconds = 3.0;
        internal const double QueuePatience = 45.0;
        private readonly Random random;
        private readonly Random arrivals;
        private readonly List<CasinoTable> tables = new List<CasinoTable>();
        private readonly List<CasinoPatron> patrons = new List<CasinoPatron>();
        private readonly List<CasinoPatron> everyone = new List<CasinoPatron>();
        private readonly List<CasinoPatron> departing = new List<CasinoPatron>();
        private readonly Dictionary<GameKind, List<CasinoPatron>> queues = new Dictionary<GameKind, List<CasinoPatron>>();
        private readonly decimal[] houseByGame = new decimal[Enum.GetValues(typeof(GameKind)).Length];
        private readonly List<WinNotice> notices = new List<WinNotice>();
        private double moveAt;
        private double showAt;
        private double hideAt;
        internal PokerRead PlayerRead;
        internal IReadOnlyList<CasinoTable> Tables => tables;
        /// <summary>Patrons currently on the floor (seated, idle or queuing).</summary>
        internal IReadOnlyList<CasinoPatron> Patrons => patrons;
        internal WinNotice Notice { get; private set; }
        internal decimal HouseGamesProfit => houseByGame.Sum();
        internal decimal HouseProfit(GameKind game) => houseByGame[(int)game];
        internal decimal PokerRake { get; private set; }
        internal int TotalReliefClaims => everyone.Sum(guest => guest.ReliefClaims);
        /// <summary>Relief is issued by the venue's promotion budget and is not charged to table profit.</summary>
        internal decimal ReliefIssued => TotalReliefClaims * (decimal)ReliefAmount;
        internal decimal Profit => HouseGamesProfit + PokerRake;
        internal double NoticeStartedAt { get; private set; }
        internal double NoticeEndsAt => hideAt;
        internal int SeatCapacity => tables.Sum(table => table.Capacity);
        internal int MaximumPatrons => SeatCapacity * 3 / 2;

        internal WealthStanding ComputeWealthStanding(decimal playerFunds)
        {
            int patronCount = patrons.Count;
            int richer = 0;
            int poorer = 0;
            CasinoPatron top = null;
            CasinoPatron nextAhead = null;

            for (int i = 0; i < patronCount; i++)
            {
                CasinoPatron guest = patrons[i];
                if (top == null || guest.Funds > top.Funds || (guest.Funds == top.Funds && guest.Number < top.Number))
                    top = guest;

                if (guest.Funds > playerFunds)
                {
                    richer++;
                    if (nextAhead == null || guest.Funds < nextAhead.Funds ||
                        (guest.Funds == nextAhead.Funds && guest.Number > nextAhead.Number))
                    {
                        nextAhead = guest;
                    }
                }
                else if (guest.Funds < playerFunds)
                    poorer++;
            }

            int rank = richer + 1;
            int total = patronCount + 1;
            decimal deficit = nextAhead != null ? nextAhead.Funds - playerFunds : 0m;
            return new WealthStanding(rank, total, patronCount, poorer, playerFunds, top, nextAhead, deficit);
        }

        internal CasinoFloor(int? seed = null)
        {
            random = seed.HasValue ? new Random(seed.Value) : new Random();
            arrivals = seed.HasValue ? new Random(unchecked(seed.Value * 7919 + 17)) : new Random();
            for (int index = 1; index <= DefaultPatrons; index++)
                patrons.Add(new CasinoPatron(index, random));
            everyone.AddRange(patrons);
            foreach (GameKind kind in Enum.GetValues(typeof(GameKind)))
            {
                queues[kind] = new List<CasinoPatron>();
                if (kind == GameKind.Holdem)
                {
                    for (int i = 0; i < PokerStakes.Levels.Length; i++)
                    for (int j = 1; j <= 2; j++)
                        tables.Add(new CasinoTable(tables.Count, j, kind, 6, random.Next(), PokerStakes.Levels[i]));
                    continue;
                }
                int capacity = kind switch
                {
                    GameKind.Slots => 1, GameKind.Baccarat or GameKind.Roulette => 6,
                    GameKind.SicBo or GameKind.Blackjack => 5, _ => 4
                };
                int tableCount = kind == GameKind.Slots ? 20 : 7;
                for (int i = 1; i <= tableCount; i++)
                    tables.Add(new CasinoTable(tables.Count, i, kind, capacity, random.Next()));
            }
            Populate();
        }

        private void Populate()
        {
            foreach (CasinoTable table in tables.Where(table => table.Stakes != null && table.Number == 1)
                .OrderByDescending(table => table.Minimum))
            {
                foreach (CasinoPatron guest in patrons.Where(guest => guest.Table == null && Affords(guest, table) &&
                        guest.SpectatorChance < 1)
                    .OrderBy(guest => guest.Wallet).Take(2).ToArray())
                    Seat(guest, table);
            }
            foreach (CasinoTable table in tables.Where(table => table.Stakes == null && table.Number == 1))
            {
                CasinoPatron guest = patrons.Where(candidate => candidate.Table == null && candidate.SpectatorChance < 1)
                    .OrderByDescending(candidate => candidate.Interests[(int)table.Game]).FirstOrDefault();
                if (guest != null)
                    Seat(guest, table);
            }
        }

        /// <summary>Whether a guest's whole bankroll meets the table's entry rule.</summary>
        internal static bool Affords(CasinoPatron guest, CasinoTable table) =>
            table.Stakes?.Admits(guest.Funds) ?? guest.Funds >= table.Minimum;

        internal void Tick(double now, bool compact, CasinoTable recruiting = null)
        {
            ReleaseDeparting();
            foreach (CasinoTable table in tables)
                table.Tick(now, compact, this);
            ReleaseDeparting();
            SettleBrokePatrons(now);

            if (recruiting != null && !recruiting.IsBusy)
                MatchPlayer(recruiting, now);

            ServeQueues(now);
            if (now >= moveAt)
            {
                moveAt = now + 1.3;
                MovePatrons(now);
            }
            SettleBrokePatrons(now);

            if (Notice != null && now >= hideAt)
                Notice = null;
            if (Notice == null && notices.Count > 0 && now >= showAt)
            {
                Notice = notices[0];
                notices.RemoveAt(0);
                NoticeStartedAt = now;
                hideAt = now + NoticeSeconds;
                showAt = hideAt + 1;
            }
        }

        /// <summary>Changes how many resident patrons are on the floor, keeping each patron's history.</summary>
        internal int SetPatronCount(int count, double now)
        {
            count = Math.Max(MinimumPatrons, Math.Min(MaximumPatrons, count));
            while (patrons.Count < count)
            {
                CasinoPatron guest = everyone.Where(candidate => !patrons.Contains(candidate))
                    .OrderBy(candidate => candidate.Number).FirstOrDefault();
                if (guest == null)
                {
                    guest = new CasinoPatron(everyone.Count + 1, arrivals);
                    everyone.Add(guest);
                }
                departing.Remove(guest);
                guest.ReadyAt = now + arrivals.NextDouble() * 3;
                patrons.Add(guest);
            }
            while (patrons.Count > count)
            {
                CasinoPatron guest = patrons.OrderByDescending(candidate => candidate.Number).First();
                patrons.Remove(guest);
                Dequeue(guest);
                if (guest.Table != null)
                    departing.Add(guest);
            }
            patrons.Sort((a, b) => a.Number.CompareTo(b.Number));
            ReleaseDeparting();
            SettleBrokePatrons(now);
            return patrons.Count;
        }

        /// <summary>
        /// Immediately unseats settled patrons whose total funds fell below the cheapest game (10 QM)
        /// and issues their 2,777 QM relief so broke patrons never linger at a table or in the lobby.
        /// </summary>
        private void SettleBrokePatrons(double now)
        {
            int floorMinimum = WagerLimits.Minimum(CasinoPage.Slots);
            foreach (CasinoPatron guest in patrons)
            {
                if (guest.Temporary || guest.Funds >= floorMinimum)
                    continue;
                if (guest.Table != null)
                {
                    if (guest.Table.IsPlaying(guest))
                        continue;
                    Leave(guest);
                    guest.ReadyAt = Math.Max(guest.ReadyAt, now + 1 + 3 * guest.Patience);
                }
                Dequeue(guest);
                guest.ClaimRelief();
            }
        }

        private void ReleaseDeparting()
        {
            for (int index = departing.Count - 1; index >= 0; index--)
            {
                CasinoPatron guest = departing[index];
                if (guest.Table != null && guest.Table.IsPlaying(guest))
                    continue;
                Leave(guest);
                departing.RemoveAt(index);
            }
        }

        internal int QueueLength(GameKind game) => queues[game].Count;

        internal IReadOnlyList<CasinoPatron> QueueFor(GameKind game) => queues[game];

        internal int GameTableCount(GameKind game) => tables.Count(table => table.Game == game);

        internal int GameSeatCapacity(GameKind game) => tables.Where(table => table.Game == game).Sum(table => table.Capacity);

        internal int GameSeatedCount(GameKind game) => tables.Where(table => table.Game == game).Sum(table => table.Guests.Count);

        /// <summary>One-based place in the queue, or 0 when the guest is not waiting.</summary>
        internal int QueuePosition(CasinoPatron guest) =>
            guest.QueuedFor is GameKind game ? queues[game].IndexOf(guest) + 1 : 0;

        private void Enqueue(CasinoPatron guest, GameKind game, double now, bool front = false)
        {
            Dequeue(guest);
            Leave(guest);
            guest.QueuedFor = game;
            guest.QueuedAt = now;
            if (front)
                queues[game].Insert(0, guest);
            else
                queues[game].Add(guest);
        }

        private void Dequeue(CasinoPatron guest)
        {
            if (guest.QueuedFor is GameKind game)
                queues[game].Remove(guest);
            guest.QueuedFor = null;
        }

        private static bool HasOpenSeat(CasinoTable table) =>
            !table.Held && !table.IsBusy && table.Guests.Count < table.Capacity;

        private void ServeQueues(double now)
        {
            foreach (List<CasinoPatron> queue in queues.Values)
            {
                for (int index = 0; index < queue.Count;)
                {
                    CasinoPatron guest = queue[index];
                    GameKind game = guest.QueuedFor.Value;
                    bool canEver = tables.Any(table => table.Game == game && Affords(guest, table));
                    if (!canEver || now - guest.QueuedAt > QueuePatience)
                    {
                        Dequeue(guest);
                        guest.ReadyAt = now + 2 + guest.Patience * 4;
                        continue;
                    }
                    CasinoTable open = tables.Where(table => table.Game == game && HasOpenSeat(table) && Affords(guest, table))
                        .OrderByDescending(table => table.Guests.Count).FirstOrDefault();
                    if (open == null)
                    {
                        // Later guests may only take a seat the guests ahead of them cannot use.
                        index++;
                        continue;
                    }
                    Seat(guest, open);
                    guest.ReadyAt = now + 2 + guest.Patience * 6;
                }
            }
        }

        internal void MatchPlayer(CasinoTable table, double now)
        {
            if (table.Poker == null || table.IsBusy)
                return;
            while (table.Guests.Count > PlayerPokerOpponents)
                Leave(table.Guests[table.Guests.Count - 1]);
            foreach (CasinoPatron guest in table.Guests.Where(guest => guest.Funds < table.Minimum).ToArray())
            {
                Leave(guest);
                guest.ReadyAt = now + 2 + guest.Patience * 3;
            }
            foreach (CasinoPatron guest in table.Guests.Where(guest => guest.PokerChips == 0))
                BuyIn(guest);

            var available = patrons.Where(guest => guest.Table != table && Affords(guest, table) &&
                guest.SpectatorChance < 1 && guest.ReadyAt <= now &&
                (guest.QueuedFor == null || guest.QueuedFor == GameKind.Holdem) &&
                (guest.Table == null || !guest.Table.IsBusy && !guest.Table.Held))
                .OrderBy(guest => guest.QueuedFor == GameKind.Holdem ? 0 : guest.Table == null ? 1 : 2)
                .ThenBy(guest => QueuePosition(guest))
                .ThenByDescending(guest => guest.Interests[(int)GameKind.Holdem])
                .Take(PlayerPokerOpponents - table.Guests.Count).ToArray();
            foreach (CasinoPatron guest in available)
                Seat(guest, table);
        }

        internal void FillTemporarySeats(CasinoTable table)
        {
            for (int index = 0; table.Guests.Count < PlayerPokerOpponents; index++)
            {
                long chips = table.Stakes.TemporaryBuyIn(random);
                Seat(new CasinoPatron(((char)('a' + index)).ToString(), chips, random), table);
            }
        }

        internal void FinishPoker(CasinoTable table, long rake)
        {
            PokerRake += rake * (decimal)WagerLimits.ChipSize;
            foreach (CasinoPatron guest in table.Guests.Where(guest => guest.Temporary).ToArray())
                Leave(guest);
        }

        internal void RecordHouseProfit(GameKind game, decimal bettorNet) => houseByGame[(int)game] -= bettorNet;

        /// <summary>The player never queues: a resident gives up the seat and waits first in line.</summary>
        internal void TrimForPlayer(CasinoTable table, double now = 0)
        {
            if (table.IsBusy)
                return;
            while (table.Guests.Count >= table.Capacity)
            {
                CasinoPatron guest = table.Guests[table.Guests.Count - 1];
                if (guest.Temporary || !patrons.Contains(guest))
                    Leave(guest);
                else
                    Enqueue(guest, table.Game, now, front: true);
            }
        }

        internal void ReportWin(string winner, CasinoTable table, decimal net, decimal stake, double now)
        {
            if (net < Math.Max(2000, (table.Stakes?.BigBlind ?? 0) * 12) || net < 6000 && net < stake * 3)
                return;
            var notice = new WinNotice(winner, table.Name, net);
            if (winner == "你")
            {
                notices.Insert(0, notice);
                showAt = Math.Min(showAt, now + 0.2);
            }
            else if (notices.Count > 0 && notices[notices.Count - 1].Winner == winner && notices[notices.Count - 1].Table == table.Name)
            {
                return;
            }
            else
            {
                notices.Add(notice);
            }
            if (notices.Count > 3)
                notices.RemoveAt(3);
        }

        private void MovePatrons(double now)
        {
            int sampleSize = Math.Max(12, (patrons.Count + 2) / 3);
            foreach (CasinoPatron guest in patrons.OrderBy(_ => random.Next()).Take(sampleSize).ToArray())
            {
                if (guest.QueuedFor != null)
                    continue;
                CasinoTable current = guest.Table;
                bool busted = current?.Stakes != null && guest.PokerChips == 0;
                bool outOfChips = current != null && current.Stakes == null && guest.Wallet < current.Minimum;
                // A guest who cannot afford the current table and is not in an active hand may leave even while others keep playing.
                bool mustStay = current != null && (current.IsPlaying(guest) ||
                    (!busted && !outOfChips && (current.IsBusy || current.Held)));
                if (mustStay || now < guest.ReadyAt)
                    continue;
                if (current != null && !busted && !outOfChips && guest.RoundsHere < 2 + (int)(guest.Patience * 6) &&
                    !(current.Stakes != null && current.Guests.Count < 2 && now - current.LastPlayed > 18))
                    continue;

                if (busted || outOfChips)
                {
                    Leave(guest);
                    guest.ClaimRelief();
                    guest.ReadyAt = now + 1 + 4 * guest.Patience;
                    continue;
                }
                if (current == null)
                    guest.ClaimRelief();
                if (guest.SpectatorChance >= 1 || (!guest.LowOnFunds && random.NextDouble() < guest.SpectatorChance))
                {
                    Leave(guest);
                    guest.ReadyAt = now + 5 + 14 * guest.Patience;
                    continue;
                }
                CasinoTable[] choices = tables.Where(table => table != current && !table.Held && Affords(guest, table)).ToArray();
                if (choices.Length == 0)
                    continue;
                var scores = choices.ToDictionary(table => table, table => Interest(guest, table, now));
                GameKind wanted = choices.OrderByDescending(table => scores[table]).First().Game;
                CasinoTable next = choices.Where(table => table.Game == wanted && HasOpenSeat(table))
                    .OrderByDescending(table => scores[table]).FirstOrDefault();
                if (next != null && queues[wanted].Count == 0)
                {
                    Seat(guest, next);
                    guest.ReadyAt = now + 2 + guest.Patience * 6;
                }
                else
                {
                    Enqueue(guest, wanted, now);
                }
            }
        }

        private double Interest(CasinoPatron guest, CasinoTable table, double now)
        {
            double company = table.Guests.Count > 0 ? 0.32 : 0;
            double pokerPartner = table.Stakes != null && table.Guests.Count == 1 ? 0.8 : 0;
            double curiosity = Math.Min(0.9, Math.Max(0, now - table.LastPlayed) / 35);
            double interest = guest.Interests[(int)table.Game] * 2.4;
            double reliefIncentive = guest.LowOnFunds ? table.Stakes == null ? 1.5 : -1.5 : 0;
            return company + pokerPartner + curiosity + interest + reliefIncentive + guest.Thrill * random.NextDouble();
        }

        private void Seat(CasinoPatron guest, CasinoTable table)
        {
            Dequeue(guest);
            Leave(guest);
            if (table.Stakes != null)
                BuyIn(guest);
            table.Guests.Add(guest);
            guest.Table = table;
            guest.RoundsHere = 0;
            guest.Visits++;
            table.RosterChanged();
        }

        private static void Leave(CasinoPatron guest)
        {
            if (guest.Table == null)
                return;
            guest.Wallet = guest.Funds;
            guest.PokerChips = 0;
            guest.Table.Guests.Remove(guest);
            guest.Table.RosterChanged();
            guest.Table = null;
        }

        /// <summary>Hold'em is played with the whole bankroll; only sub-chip change stays in the wallet.</summary>
        private static void BuyIn(CasinoPatron guest)
        {
            guest.PokerChips = PokerStakes.ChipsFor(guest.Wallet);
            guest.Wallet -= guest.PokerChips * (decimal)WagerLimits.ChipSize;
        }

        internal static CasinoPage PageFor(GameKind game) => game switch
        {
            GameKind.Baccarat => CasinoPage.Baccarat, GameKind.Blackjack => CasinoPage.Blackjack,
            GameKind.SicBo => CasinoPage.SicBo, GameKind.Roulette => CasinoPage.Roulette,
            GameKind.Craps => CasinoPage.Craps, GameKind.StudPoker => CasinoPage.StudPoker,
            GameKind.FanTan => CasinoPage.FanTan, GameKind.CasinoWar => CasinoPage.CasinoWar,
            GameKind.Slots => CasinoPage.Slots, GameKind.Holdem => CasinoPage.Holdem,
            _ => throw new ArgumentOutOfRangeException(nameof(game))
        };

        internal static string GameName(GameKind game) => game switch
        {
            GameKind.Baccarat => "百家乐", GameKind.Blackjack => "二十一点", GameKind.SicBo => "骰宝",
            GameKind.Roulette => "单零轮盘", GameKind.Craps => "花旗骰", GameKind.StudPoker => "加勒比扑克",
            GameKind.FanTan => "番摊", GameKind.CasinoWar => "娱乐场之战", GameKind.Slots => "老虎机",
            GameKind.Holdem => "德州扑克", _ => throw new ArgumentOutOfRangeException(nameof(game))
        };
    }
}
