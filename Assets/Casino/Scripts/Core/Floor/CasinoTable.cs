using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal sealed class CasinoTable
    {
        /// <summary>Extra time a finished Hold'em hand stays revealed before the next deal.</summary>
        internal const double ShowdownSeconds = 2.0;
        private readonly Random random;
        private readonly List<HouseBet> playerTickets = new List<HouseBet>();
        private readonly List<HouseBet> playerChipPlacements = new List<HouseBet>();
        private HouseBet[] openingBets = Array.Empty<HouseBet>();
        private readonly List<string> history = new List<string>();
        private CasinoHouseRound house;
        private int nextGuest;
        private double nextAt;
        private double bettingClosesAt;
        private decimal playerNet;

        internal readonly int Id;
        internal readonly int Number;
        internal readonly GameKind Game;
        internal readonly int Capacity;
        internal readonly PokerStakes Stakes;
        internal readonly CasinoRules Rules;
        internal readonly AdditionalCasinoRules ExtraRules;
        internal readonly HoldemTable Poker;
        internal readonly TableRoadmap Roadmap;
        internal readonly List<CasinoPatron> Guests = new List<CasinoPatron>();
        internal object PublicRound { get; set; }
        internal bool Held { get; set; }
        internal bool SoloPlayerRound { get; private set; }
        internal bool IsBusy => house != null || BettingOpen || Poker?.Running == true || SoloPlayerRound;
        internal bool CanSeatPlayer => !IsBusy || BettingOpen && Guests.Count < Capacity;
        internal bool IsCommunal => Game is GameKind.Baccarat or GameKind.SicBo or GameKind.Roulette or GameKind.FanTan;
        internal bool BettingOpen => bettingClosesAt > 0;
        internal double BettingClosesAt => bettingClosesAt;
        internal double NextAt => nextAt;
        internal decimal UnclaimedProfit { get; private set; }
        internal decimal PlayerReserved => playerTickets.Sum(ticket => (decimal)ticket.Amount);
        internal int PlayerBetRoom => WagerLimits.AvailableChips(int.MaxValue - PlayerReserved);
        internal IReadOnlyList<HouseBet> PlayerTickets => playerTickets;
        internal HouseBet LastPlayerPlacement => playerChipPlacements.Count == 0 ? null : playerChipPlacements[^1];
        internal IReadOnlyList<HouseBet> LastPlayerTickets { get; private set; } = Array.Empty<HouseBet>();
        internal Action<CasinoTable, RoundResult, string> SettleSharedPlayer { get; set; }
        internal int Revision { get; private set; }
        internal int Rounds { get; private set; }
        internal double LastPlayed { get; private set; }
        internal string Name => Stakes != null ? $"{Stakes.Name} · 德州 {Number:00} 桌" :
            $"{CasinoFloor.GameName(Game)} {Number:00} {(Game == GameKind.Slots ? "机" : "桌")}";
        internal IReadOnlyList<string> History => history;
        internal string Status => BettingOpen ? "下注中" : IsBusy ? "进行中" :
            Guests.Count == 0 ? "空席" : "准备下一局";
        internal int Minimum => Stakes?.Minimum ?? WagerLimits.Minimum(CasinoFloor.PageFor(Game));

        internal CasinoTable(int id, int number, GameKind game, int capacity, int seed, PokerStakes stakes = null)
        {
            Id = id;
            Number = number;
            Game = game;
            Capacity = capacity;
            Stakes = stakes;
            random = new Random(seed);
            Rules = new CasinoRules(new Random(random.Next()));
            ExtraRules = new AdditionalCasinoRules(new Random(random.Next()));
            Roadmap = new TableRoadmap(game);
            if (stakes != null)
                Poker = new HoldemTable(this, random.Next());
            nextAt = 0.30 + random.NextDouble() * 2.8;
        }

        internal void AddLine(string line)
        {
            history.Add(line);
            if (history.Count > 10)
                history.RemoveAt(0);
            Revision++;
        }

        internal void RosterChanged() => Revision++;

        internal bool IsPlaying(CasinoPatron guest) => Poker?.IsPlaying(guest) == true ||
            (house?.Bets ?? openingBets).Any(ticket => ticket.Patron == guest);

        internal bool CanBet(double now) => BettingOpen && now < bettingClosesAt;

        internal int PlayerBetOn(string betKey) =>
            playerTickets.Where(t => string.Equals(t.Key, betKey, StringComparison.OrdinalIgnoreCase)).Sum(t => t.Amount);

        internal IReadOnlyList<HouseBet> VisibleGuestBets(double now)
        {
            if (BettingOpen)
                return openingBets.Where(bet => now >= bet.PlacedAt).ToArray();
            if (house != null)
                return house.Bets.Where(bet => bet.Patron != null).ToArray();
            return Array.Empty<HouseBet>();
        }

        internal bool PlacePlayerBet(HouseBet ticket, double now)
        {
            if (!CanBet(now) || ticket.Amount <= 0 || ticket.Amount > PlayerBetRoom)
                return false;
            int existingIndex = playerTickets.FindIndex(t => string.Equals(t.Key, ticket.Key, StringComparison.OrdinalIgnoreCase));
            if (existingIndex >= 0)
            {
                HouseBet existing = playerTickets[existingIndex];
                playerTickets[existingIndex] = existing.WithAmount(existing.Amount + ticket.Amount);
            }
            else
            {
                playerTickets.Add(ticket);
            }
            playerChipPlacements.Add(ticket);
            AddLine($"你押 {ticket.Choice} {ticket.Amount:N0}");
            return true;
        }

        internal int RefundPlayerBet(string betKey, int chipAmount, double now)
        {
            if (!CanBet(now) || chipAmount <= 0)
                return 0;
            int index = playerTickets.FindIndex(t => string.Equals(t.Key, betKey, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                return 0;

            HouseBet existing = playerTickets[index];
            int remaining = existing.Amount - chipAmount;
            if (remaining >= Minimum)
            {
                playerTickets[index] = existing.WithAmount(remaining);
                RemovePlayerPlacements(betKey, chipAmount);
                AddLine($"你退码 {existing.Choice} {chipAmount:N0}");
                return chipAmount;
            }

            playerTickets.RemoveAt(index);
            RemovePlayerPlacements(betKey, existing.Amount);
            AddLine($"你撤注 {existing.Choice} {existing.Amount:N0}");
            return existing.Amount;
        }

        private void RemovePlayerPlacements(string key, int amount)
        {
            for (int index = playerChipPlacements.Count - 1; index >= 0 && amount > 0; index--)
            {
                HouseBet chip = playerChipPlacements[index];
                if (!string.Equals(chip.Key, key, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (chip.Amount > amount)
                    playerChipPlacements[index] = chip.WithAmount(chip.Amount - amount);
                else
                    playerChipPlacements.RemoveAt(index);
                amount -= chip.Amount;
            }
        }

        internal int ClearPlayerBets(double now)
        {
            if (!CanBet(now) || playerTickets.Count == 0)
                return 0;
            int refunded = playerTickets.Sum(t => t.Amount);
            playerTickets.Clear();
            playerChipPlacements.Clear();
            AddLine("你清空本局押注");
            return refunded;
        }

        internal void KeepWinnings(decimal profit)
        {
            UnclaimedProfit += profit;
            Revision++;
        }

        internal decimal ClaimWinnings()
        {
            decimal amount = UnclaimedProfit;
            UnclaimedProfit = 0;
            return amount;
        }

        internal bool Tick(double now, bool compact, CasinoFloor floor)
        {
            int before = Revision;
            if (now < nextAt)
                return false;

            if (Poker?.Running == true)
            {
                int count = compact ? 4 : 1;
                while (count-- > 0 && Poker.StepBot(now, random, floor)) { }
                if (Poker.Running)
                    nextAt = now + (compact ? 0.25 : 0.45 + random.NextDouble() * 0.55);
            }
            else if (house != null)
            {
                if (house.Step(random, (bet, net) => CreditBet(bet, net, now, floor)))
                {
                    house = null;
                    FinishSharedPlayer();
                    EndRound(now);
                }
                else
                {
                    nextAt = now + (compact ? 0.24 : 0.85);
                }
            }
            else if (BettingOpen)
            {
                bettingClosesAt = 0;
                HouseBet[] bets = playerTickets.Concat(openingBets).ToArray();
                openingBets = Array.Empty<HouseBet>();
                if (bets.Length > 0)
                {
                    AddLine("停止下注");
                    house = new CasinoHouseRound(this, bets);
                    nextAt = now + (compact ? 0.35 : 1.25);
                }
                else
                {
                    Revision++;
                    nextAt = now + 1;
                }
            }
            else if (IsCommunal)
            {
                if (Held || Guests.Count > 0)
                {
                    PublicRound = null;
                    openingBets = ChooseBets();
                    for (int i = 0; i < openingBets.Length; i++)
                    {
                        double stagger = i == 0 ? 0.0 : Math.Min(3.4, i * 0.45 + ((Rounds * 7 + openingBets[i].Patron.Number * 13 + i * 5) % 8) * 0.08);
                        openingBets[i].PlacedAt = now + stagger;
                    }
                    bettingClosesAt = nextAt = now + 5;
                    AddLine("开始下注");
                    if (openingBets.Length > 0)
                        ShowBets(openingBets);
                }
            }
            else if (!Held && !SoloPlayerRound)
            {
                if (Poker != null)
                {
                    if (Poker.Deal(null, now, floor))
                        nextAt = now + (compact ? 0.25 : 0.9);
                }
                else
                {
                    HouseBet[] bets = ChooseBets();
                    if (bets.Length > 0)
                    {
                        PublicRound = null;
                        ShowBets(bets);
                        house = new CasinoHouseRound(this, bets);
                        nextAt = now + (compact ? 0.35 : Game == GameKind.Slots ? 1.9 : 1.25);
                    }
                }
            }
            return Revision != before;
        }

        internal bool StartPlayerPoker(long chips, double now, CasinoFloor floor)
        {
            if (!Poker.Deal(chips, now, floor))
                return false;
            if (Poker.Running)
                nextAt = now;
            return true;
        }

        internal void StartSoloPlayerRound()
        {
            SoloPlayerRound = true;
            PublicRound = null;
            AddLine("你已下注");
        }

        internal void CompleteSoloPlayerRound(RoundResult round, string details, double now)
        {
            AddLine(details);
            AddLine($"你 · {Signed(round.Profit)} QM 币");
            SoloPlayerRound = false;
            EndRound(now);
        }

        internal void OnPokerSettled(double now) => EndRound(now);

        internal void EnsureNextRoundAfter(double minNextAt)
        {
            if (nextAt < minNextAt)
                nextAt = minNextAt;
        }

        private HouseBet[] ChooseBets()
        {
            CasinoPatron[] candidates = Guests.Where(guest => guest.Wallet >= Minimum).ToArray();
            if (candidates.Length == 0)
                return Array.Empty<HouseBet>();
            if (IsCommunal)
                return candidates.Select(guest => new HouseBet(guest, Game, Minimum, random)).ToArray();
            nextGuest %= candidates.Length;
            return new[] { new HouseBet(candidates[nextGuest++], Game, Minimum, random) };
        }

        private void CreditBet(HouseBet bet, decimal net, double now, CasinoFloor floor)
        {
            floor.RecordHouseProfit(Game, net);
            if (bet.Patron == null)
            {
                playerNet += net;
                return;
            }
            bet.Patron.Wallet += net;
            bet.Patron.Record(Game, net);
            AddLine($"{bet.Patron.Name} · {Signed(net)} QM 币");
            if (net > 0)
                floor.ReportWin(bet.Patron.Name, this, net, bet.Amount, now);
        }

        private void FinishSharedPlayer()
        {
            if (playerTickets.Count == 0)
                return;
            LastPlayerTickets = playerTickets.ToArray();
            var round = new RoundResult(Game, PlayerReserved, playerNet);
            string choices = string.Join(" ／ ", playerTickets.Select(ticket => $"{ticket.Choice} {ticket.Amount:N0}"));
            playerTickets.Clear();
            playerChipPlacements.Clear();
            playerNet = 0;
            AddLine($"你 · {Signed(round.Profit)} QM 币");
            SettleSharedPlayer?.Invoke(this, round, choices);
        }

        private void ShowBets(IEnumerable<HouseBet> bets) =>
            AddLine(string.Join(" ／ ", bets.Select(bet => $"{bet.Patron.Name} 押 {bet.Choice} {bet.Amount:N0}")));

        private void EndRound(double now)
        {
            Rounds++;
            LastPlayed = now;
            // Poker keeps the revealed hands and results on screen a little longer than house games.
            nextAt = now + (Poker != null ? ShowdownSeconds + 2.1 : 2.6) + random.NextDouble() * 2.0;
        }

        private static string Signed(decimal value) => value.ToString("+#,0.##;-#,0.##;0");
    }
}
