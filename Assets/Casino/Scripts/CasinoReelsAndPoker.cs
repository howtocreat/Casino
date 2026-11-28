using UnityEngine;

namespace Casino
{
    public sealed partial class CasinoController
    {
        internal HoldemTable Poker => SeatedTable?.Poker;
        internal SlotRound Slots { get; private set; }
        private SlotRound slotSpin;
        internal SlotRound SpinningSlots => SeatedTable != null && SeatedTable == soloTable ? slotSpin : null;
        internal float SlotSpinStartedAt { get; private set; }

        internal static float SlotStopTime(int reel) => 1.08f + reel * 0.36f;

        internal void ActHoldem(HoldemAction action, long raiseTo = 0)
        {
            double now = FloorTime;
            long prevBet = Poker?.Round?.Seats[0].TotalBet ?? 0;
            HoldemStreet prevStreet = Poker?.Round?.Street ?? HoldemStreet.Preflop;
            if (ActivePage != CasinoPage.Holdem ||
                !Poker.ActPlayer(action, raiseTo, now, Floor))
                return;

            long deltaChips = (Poker.Round?.Seats[0].TotalBet ?? prevBet) - prevBet;
            if (deltaChips > 0)
                Audio.PlayChip((int)Mathf.Min(int.MaxValue, deltaChips * WagerLimits.ChipSize));
            else
                Audio.Play(CasinoSoundCue.CardFlip, 0.55f);
            if (Poker.Round != null && Poker.Round.Street != prevStreet)
                Audio.Play(CasinoSoundCue.CardDeal, 0.75f);

            SettleHoldem(now);
            Notify();
        }

        internal void StartNextHoldemHand()
        {
            CasinoTable table = SeatedTable;
            if (ActivePage != CasinoPage.Holdem || table?.Poker == null || table.Poker.Running || PokerHolding <= 0)
                return;

            double now = FloorTime;
            awaitingNextPokerHand = false;
            previousSeatHand = table.Poker.Round;
            TableFeedback = string.Empty;
            recruitAt = now;
            Floor.MatchPlayer(table, now);
            if (Floor.Patrons.Count == 0)
                Floor.FillTemporarySeats(table);
            if (table.Guests.Count == CasinoFloor.PlayerPokerOpponents)
                DealHoldem(now);
            Notify();
        }

        private void DealHoldem(double now)
        {
            CasinoTable table = SeatedTable;
            if (!table.StartPlayerPoker(PokerHolding, now, Floor))
                return;
            awaitingNextPokerHand = false;
            playerPokerTable = table;
            Audio.Play(CasinoSoundCue.CardDeal);
            SettleHoldem(now);
        }

        private void SettleHoldem(double now)
        {
            CasinoTable table = playerPokerTable;
            HoldemRound round = table?.Poker.Round;
            if (round?.Result == null)
                return;
            playerPokerTable = null;
            if (table == SeatedTable)
                awaitingNextPokerHand = true; // wait for player confirmation before clearing result or dealing again
            Record(table, round.Result, $"对阵 {round.Seats.Count - 1} 名赌客", round.ResultDetail);
        }

        private void StartSlots(int wager)
        {
            SlotRound spin = soloTable.Rules.SpinSlots(wager);
            Audio.PlaySlotSequence(CompactAnimations);
            if (CompactAnimations)
            {
                SettleSlots(spin);
                return;
            }

            slotSpin = spin;
            SlotSpinStartedAt = (float)FloorTime;
            soloAt = FloorTime + SlotStopTime(SlotRound.ReelCount - 1) + 0.14;
            if (soloTable == SeatedTable)
            {
                IsRevealing = true;
                TableFeedback = "转轴转动中…";
            }
            soloTable.RosterChanged();
        }

        private void SettleSlots(SlotRound spin)
        {
            slotSpin = null;
            soloTable.PublicRound = spin;
            if (soloTable == SeatedTable)
            {
                IsRevealing = false;
                Slots = spin;
            }
            RecordSolo(spin.Result, "中央线", spin.Line);
        }
    }
}
