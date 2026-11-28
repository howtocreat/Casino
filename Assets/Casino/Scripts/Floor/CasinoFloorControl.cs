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

        internal void StartFloor()
        {
            host.StartCoroutine(RunFloor());
            host.StartCoroutine(RunSequencerFrames());
        }

        private IEnumerator RunSequencerFrames()
        {
            while (true)
            {
                double now = Time.unscaledTimeAsDouble;
                if (Sequencer.HasActiveRealtimeVisuals(now) || ActiveHonorToast != null)
                {
                    floorTime = now;
                    Sequencer.Tick(now);
                    PumpHonorToast(now);
                }
                yield return null;
            }
        }

        internal void ObserveTable(CasinoTable table)
        {
            LeaveSeat();
            CancelReservation();
            ObservedTable = table;
            ActivePage = CasinoPage.Floor;
            TableFeedback = string.Empty;
            if (table != null)
            {
                Achievements.ObserveTableInspection(table.Id);
                PumpHonorToast(FloorTime);
            }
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
            isQueuedReveal = false;
            Audio?.CancelSlotSequence();
            if (table == soloTable && slotSpin != null)
                SettleSlots(slotSpin);
            Sequencer?.FlushCurrentAndSettle(notifyVisual: false);
            if (table == playerPokerTable)
            {
                table.Poker.DepartPlayer(FloorTime, Floor);
                SettleHoldem(FloorTime);
            }
            if (table == soloTable)
                soloAt = Math.Min(soloAt, FloorTime + 0.12);
        }

        internal void ReturnToFloor() => ObserveTable(SeatedTable ?? ObservedTable);

        internal int SetPatronCount(int count)
        {
            int applied = Floor.SetPatronCount(count, FloorTime);
            Achievements.ObserveBalanceAndFloor(Balance, Floor);
            PumpHonorToast(FloorTime);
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
                Achievements.RecordUnclaimedPickup(winnings);
                Achievements.ObserveBalanceAndFloor(Balance, Floor);
                PumpHonorToast(FloorTime);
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
            Sequencer.Tick(now);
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

                if (oldPublicRound == null && table.PublicRound != null && !Sequencer.IsSequencing)
                {
                    if (!CompactAnimations)
                        StartCommunalStageSequence(table, 0m, now, null);
                    else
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
            }
            if (table?.Poker?.Running == true && table == playerPokerTable)
                Sequencer.SyncHoldemProgress(table.Poker.Round, now, CompactAnimations);
            StepSolo(now);
            SettleHoldem(now);
            Sequencer.Tick(now);
            Achievements.ObserveBalanceAndFloor(Balance, Floor);
            PumpHonorToast(now);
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
            IReadOnlyList<HouseBet> tickets = table.LastPlayerTickets;
            if (tickets.Count > 0)
                lastSharedBets[table.Game] = tickets;

            object pub = table.PublicRound;
            var ctx = BuildCommunalAchievementContext(table.Game, round, pub, tickets);
            string result = pub switch
            {
                BaccaratRound hand => $"{BaccaratName(hand.Winner)} · 闲 {hand.PlayerScore} / 庄 {hand.BankerScore}",
                SicBoRound dice => $"{string.Join(" · ", dice.Dice)} · {dice.Total} 点",
                RouletteRound wheel => $"落点 {wheel.Number}",
                FanTanRound fan => fan.Description,
                _ => string.Empty
            };

            void FinalizeShared()
            {
                if (SeatedTable == table)
                {
                    SharedPlayerResult = round;
                    Baccarat = pub as BaccaratRound;
                    SicBo = pub as SicBoRound;
                    Roulette = pub as RouletteRound;
                    if (pub is FanTanRound fanTan)
                        extraRounds[CasinoPage.FanTan] = fanTan;
                    baccaratOdds = null;
                }
                Record(table, round, choices, result, ctx);
                if (SeatedTable == table)
                    Notify();
            }

            if (!CompactAnimations && SeatedTable == table && pub != null)
            {
                StartCommunalStageSequence(table, round.Wager, FloorTime, FinalizeShared);
                return;
            }

            FinalizeShared();
        }

        private void StartCommunalStageSequence(CasinoTable table, decimal reservedWager, double now, Action onCompleteOnce)
        {
            table.EnsureNextRoundAfter(now + 3.2);
            switch (table.PublicRound)
            {
                case BaccaratRound bac:
                    Sequencer.StartBaccarat(table, bac, reservedWager, now, onCompleteOnce);
                    break;
                case RouletteRound rl:
                    Sequencer.StartRoulette(table, rl, reservedWager, now, onCompleteOnce);
                    break;
                case AdditionalRound ft when table.Game == GameKind.FanTan:
                    Sequencer.StartFanTan(table, ft, reservedWager, now, onCompleteOnce);
                    break;
                case SicBoRound:
                    Sequencer.StartDiceRoll(table, GameKind.SicBo, reservedWager, now, onCompleteOnce);
                    break;
                default:
                    onCompleteOnce?.Invoke();
                    break;
            }
        }

        private static AchievementRoundContext BuildCommunalAchievementContext(
            GameKind game, RoundResult round, object publicRound, IReadOnlyList<HouseBet> tickets)
        {
            var ctx = new AchievementRoundContext
            {
                Game = game,
                Wager = round.Wager,
                Profit = round.Profit,
                Outcome = round.Outcome
            };

            if (round.Outcome != RoundOutcome.Win)
                return ctx;

            switch (publicRound)
            {
                case BaccaratRound bac:
                    ctx.IsBaccaratNatural9Win =
                        (bac.Winner == BaccaratBet.Player && bac.PlayerCards.Count == 2 && bac.PlayerScore == 9) ||
                        (bac.Winner == BaccaratBet.Banker && bac.BankerCards.Count == 2 && bac.BankerScore == 9);
                    ctx.IsBaccaratBonusBetWin = tickets.Any(t =>
                        (t.Baccarat == BaccaratBet.Tie && bac.Winner == BaccaratBet.Tie) ||
                        (t.Baccarat == BaccaratBet.PlayerPair && bac.PlayerCards[0].Rank == bac.PlayerCards[1].Rank) ||
                        (t.Baccarat == BaccaratBet.BankerPair && bac.BankerCards[0].Rank == bac.BankerCards[1].Rank));
                    break;

                case RouletteRound rl:
                    ctx.IsRouletteInsideHit = tickets.Any(t => t.Roulette != null &&
                        t.Roulette.Kind is RouletteBet.Straight or RouletteBet.Split or RouletteBet.Street or RouletteBet.Corner &&
                        rl.Profit(t.Roulette, t.Amount) > 0m);
                    break;

                case SicBoRound sb:
                    ctx.IsSicBoHighOddsHit = tickets.Any(t => t.SicBo != null &&
                        t.SicBo.Kind is not (SicBoBet.Big or SicBoBet.Small or SicBoBet.Odd or SicBoBet.Even or SicBoBet.Face) &&
                        sb.Profit(t.SicBo, t.Amount) > 0m);
                    break;
            }
            return ctx;
        }
    }
}
