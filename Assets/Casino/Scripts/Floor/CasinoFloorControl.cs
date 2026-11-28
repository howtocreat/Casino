using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Casino
{
    public sealed partial class CasinoController
    {
        internal readonly CasinoFloor Floor;
        internal CasinoTable ObservedTable { get; private set; }
        internal CasinoTable SeatedTable { get; private set; }
        internal CasinoTable RequestedTable { get; private set; }
        internal bool CanQueueSeat => ObservedTable.Stakes == null ||
            playerPokerTable == null && ObservedTable.Stakes.Admits(Balance + ObservedTable.UnclaimedProfit);
        private readonly HashSet<CasinoTable> pendingShared = new HashSet<CasinoTable>();
        private CasinoTable playerPokerTable;
        private double recruitAt;
        private double floorTime;
        private HoldemRound previousSeatHand;
        private bool awaitingNextPokerHand;
        private int lastVisibleGuestBetCount;

        internal event Action FloorChanged;
        internal event Action AnnouncementChanged;

        internal double FloorTime => host == null ? floorTime : Time.unscaledTimeAsDouble;
        internal double SoloActionAt => soloAt;
        internal decimal PokerAvailableFunds => Balance + PokerReserved;
        internal RoundResult SharedPlayerResult { get; private set; }
        internal HoldemRound PlayerPokerRound => Poker?.ForPlayer == true && Poker.Round != previousSeatHand ? Poker.Round : null;
        /// <summary>True after a player Hold'em hand settles, keeping the result on screen until the player chooses the next hand.</summary>
        internal bool AwaitingNextPokerHand => SeatedTable?.Poker != null && awaitingNextPokerHand && PlayerPokerRound?.Result != null;

        /// <summary>The player sits with the whole QM balance; there is no separate buy-in.</summary>
        internal long PokerHolding
        {
            get
            {
                if (SeatedTable?.Stakes == null)
                    return 0;
                decimal funds = PokerAvailableFunds;
                return funds >= SeatedTable.Stakes.Minimum ? PokerStakes.ChipsFor(funds) : 0;
            }
        }

        internal void StartFloor() => host.StartCoroutine(RunFloor());

        internal void ObserveTable(CasinoTable table)
        {
            LeaveSeat();
            CancelReservation();
            ObservedTable = table;
            ActivePage = CasinoPage.Floor;
            TableFeedback = string.Empty;
            Notify();
        }

        internal void JoinObservedTable()
        {
            if (!CanQueueSeat || RequestedTable == ObservedTable)
                return;
            RequestedTable = ObservedTable;
            RequestedTable.Held = true;
            if (!TryTakeRequestedSeat())
                Notify();
        }

        internal void CancelReservation()
        {
            if (RequestedTable != null)
                RequestedTable.Held = false;
            RequestedTable = null;
        }

        private void LeaveSeat()
        {
            CasinoTable table = SeatedTable;
            if (table == null)
                return;
            SeatedTable = null;
            awaitingNextPokerHand = false;
            table.Held = false;
            IsRevealing = false;
            if (table == playerPokerTable)
            {
                table.Poker.DepartPlayer(FloorTime, Floor);
                SettleHoldem(FloorTime);
            }
            if (table == soloTable && queuedDeal == null && slotSpin == null)
                soloAt = Math.Min(soloAt, FloorTime + 0.24);
        }

        internal void ReturnToFloor() => ObserveTable(SeatedTable ?? ObservedTable);

        internal int SetPatronCount(int count)
        {
            int applied = Floor.SetPatronCount(count, FloorTime);
            FloorChanged?.Invoke();
            return applied;
        }

        private bool TryTakeRequestedSeat()
        {
            CasinoTable table = RequestedTable;
            if (table == null || !table.CanSeatPlayer || table != ObservedTable || ActivePage != CasinoPage.Floor)
                return false;
            if (!CanQueueSeat)
            {
                CancelReservation();
                Notify();
                return true;
            }
            Floor.TrimForPlayer(table, FloorTime);
            SeatedTable = table;
            RequestedTable = null;
            awaitingNextPokerHand = false;
            previousSeatHand = table.Poker?.Round;
            recruitAt = FloorTime;
            Baccarat = null;
            Blackjack = null;
            SicBo = null;
            Roulette = null;
            Slots = null;
            SharedPlayerResult = null;
            baccaratOdds = null;
            blackjackAdvice = null;
            blackjackOdds = null;
            lastVisibleGuestBetCount = table.IsCommunal ? table.VisibleGuestBets(FloorTime).Count : 0;
            extraRounds.Clear();
            ActivePage = CasinoFloor.PageFor(table.Game);
            decimal winnings = table.ClaimWinnings();
            if (winnings > 0)
            {
                session.Credit(winnings);
                TableFeedback = $"已领取本桌赢款 {winnings:#,0.##} QM 币";
            }
            if (table.Poker != null)
                Floor.MatchPlayer(table, FloorTime);
            Notify();
            return true;
        }

        private IEnumerator RunFloor()
        {
            while (true)
            {
                TickFloor(Time.unscaledTimeAsDouble);
                yield return new WaitForSecondsRealtime(0.24f);
            }
        }

        internal void TickFloor(double now)
        {
            floorTime = now;
            CasinoTable table = SeatedTable;
            int revision = table?.Revision ?? -1;
            bool activeRound = table?.Poker?.Running == true;
            CasinoTable oldSoloTable = soloTable;
            WinNotice notice = Floor.Notice;
            int records = RoundsPlayed;
            decimal balance = Balance;
            bool recruitingPoker = table?.Poker != null && !awaitingNextPokerHand && PokerHolding > 0;
            object oldPublicRound = table?.PublicRound;
            Floor.Tick(now, CompactAnimations, recruitingPoker ? table : null);
            if (table != null && table.IsCommunal)
            {
                var visibleGuests = table.VisibleGuestBets(now);
                if (table.BettingOpen && visibleGuests.Count > lastVisibleGuestBetCount)
                {
                    HouseBet latest = visibleGuests[visibleGuests.Count - 1];
                    Audio.PlayChip(latest.Amount, 0.28f);
                }
                lastVisibleGuestBetCount = table.BettingOpen ? visibleGuests.Count : 0;

                if (oldPublicRound == null && table.PublicRound != null)
                {
                    Audio.Play(table.Game switch
                    {
                        GameKind.Baccarat => CasinoSoundCue.CardDeal,
                        GameKind.SicBo => CasinoSoundCue.DiceShake,
                        GameKind.Roulette => CasinoSoundCue.RouletteSpin,
                        _ => CasinoSoundCue.CardFlip
                    });
                }
            }
            StepSolo(now);
            SettleHoldem(now);
            if (table?.Poker != null && !table.Poker.Running && !awaitingNextPokerHand && PokerHolding > 0 &&
                (Floor.Patrons.Count == 0 || now >= recruitAt + 0.6))
            {
                if (Floor.Patrons.Count == 0 || now >= recruitAt + 2)
                    Floor.FillTemporarySeats(table);
                if (table.Guests.Count == CasinoFloor.PlayerPokerOpponents)
                    DealHoldem(now);
            }
            bool entered = ActivePage == CasinoPage.Floor && TryTakeRequestedSeat();
            if (!entered && (records != RoundsPlayed || balance != Balance || oldSoloTable != soloTable ||
                table != null && (revision != table.Revision || activeRound != (table.Poker?.Running == true))))
                Notify();
            FloorChanged?.Invoke();
            if (notice != Floor.Notice)
                AnnouncementChanged?.Invoke();
        }

        private void PlaceSharedBet(int wager)
        {
            CasinoTable table = SeatedTable;
            TableOption fanTan = table.Game == GameKind.FanTan
                ? AdditionalCasinoRules.Options(GameKind.FanTan).First(option => option.Id == ExtraSelection) : null;
            string choice = table.Game switch
            {
                GameKind.Baccarat => CardStrategy.BaccaratOptionLabel(baccaratBet),
                GameKind.SicBo => SicBoSelection.Label,
                GameKind.Roulette => RouletteSelection.Label,
                _ => fanTan.Label
            };
            var ticket = new HouseBet(wager, choice, baccaratBet, SicBoSelection, RouletteSelection, fanTan);
            if (!table.PlacePlayerBet(ticket, FloorTime))
                return;

            pendingShared.Add(table);
            table.SettleSharedPlayer = RecordSharedRound;
            SharedPlayerResult = null;
            TableFeedback = $"本局已下注 {table.PlayerReserved:N0} QM 币";
            Audio.PlayChip(wager);
            Notify();
        }

        private void RecordSharedRound(CasinoTable table, RoundResult round, string choices)
        {
            pendingShared.Remove(table);
            table.SettleSharedPlayer = null;
            if (table.LastPlayerTickets.Count > 0)
                lastSharedBets[table.Game] = table.LastPlayerTickets;
            if (SeatedTable == table)
            {
                SharedPlayerResult = round;
                Baccarat = table.PublicRound as BaccaratRound;
                SicBo = table.PublicRound as SicBoRound;
                Roulette = table.PublicRound as RouletteRound;
                if (table.PublicRound is FanTanRound fanTan)
                    extraRounds[CasinoPage.FanTan] = fanTan;
                baccaratOdds = null;
            }
            string result = table.PublicRound switch
            {
                BaccaratRound hand => $"{BaccaratName(hand.Winner)} · 闲 {hand.PlayerScore} / 庄 {hand.BankerScore}",
                SicBoRound dice => $"{string.Join(" · ", dice.Dice)} · {dice.Total} 点",
                RouletteRound wheel => $"落点 {wheel.Number}",
                FanTanRound fan => fan.Description,
                _ => string.Empty
            };
            Record(table, round, choices, result);
        }
    }
}
