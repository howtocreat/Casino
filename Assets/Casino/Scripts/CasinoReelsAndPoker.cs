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
            HoldemRound hand = PlayerPokerRound;
            if (hand == null || Sequencer.IsHoldemRunoutAnimating(hand, CompactAnimations))
                return;
            double now = FloorTime;
            long prevBet = hand.Seats[0].TotalBet;
            HoldemStreet prevStreet = hand.Street;
            if (!Poker.ActPlayer(action, raiseTo, now, Floor))
                return;

            long deltaChips = hand.Seats[0].TotalBet - prevBet;
            if (deltaChips > 0)
                Audio.PlayChip((int)Mathf.Min(int.MaxValue, deltaChips * WagerLimits.ChipSize));
            else
                Audio.Play(CasinoSoundCue.CardFlip, 0.55f);
            if (hand.Street != prevStreet)
                Audio.Play(CasinoSoundCue.CardDeal, 0.75f);

            if (hand.Result == null)
                Sequencer.SyncHoldemProgress(hand, now, CompactAnimations);
            SettleHoldem(now);
            Notify();
        }

        internal void StartNextHoldemHand()
        {
            CasinoTable table = SeatedTable;
            if (!AwaitingNextPokerHand || PokerHolding <= 0 ||
                Sequencer.IsHoldemRunoutAnimating(PlayerPokerRound, CompactAnimations))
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
            Sequencer.BeginHoldemHand(table.Poker.Round, now, CompactAnimations);
            SettleHoldem(now);
        }

        private void SettleHoldem(double now)
        {
            CasinoTable table = playerPokerTable;
            HoldemRound round = table?.Poker.Round;
            if (round?.Result == null)
                return;
            playerPokerTable = null;
            bool onSeatedStage = table == SeatedTable;
            if (onSeatedStage)
                awaitingNextPokerHand = true; // wait for player confirmation before clearing result or dealing again

            int fiveCardCat = round.Showdown && !round.Seats[0].Folded
                ? (HoldemRound.BestHand(round.Seats[0].Hole, round.Board).Strength >> 24)
                : -1;
            var ctx = new AchievementRoundContext
            {
                Game = GameKind.Holdem,
                Wager = round.Result.Wager,
                Profit = round.Result.Profit,
                Outcome = round.Result.Outcome,
                FiveCardCategory = fiveCardCat,
                HoldemBigBlind = table.Stakes?.BigBlind ?? 0
            };

            if (onSeatedStage)
                Sequencer.SyncHoldemProgress(round, now, CompactAnimations, round.Result.Profit);
            Record(table, round.Result, $"对阵 {round.Seats.Count - 1} 名赌客", round.ResultDetail,
                ctx, deferHoldemWinCue: onSeatedStage && !CompactAnimations);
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
                TableFeedback = "转轴转动中…";
            soloTable.RosterChanged();
        }

        private void SettleSlots(SlotRound spin)
        {
            slotSpin = null;
            soloTable.PublicRound = spin;
            if (soloTable == SeatedTable)
                Slots = spin;
            var ctx = new AchievementRoundContext
            {
                Game = GameKind.Slots,
                Wager = spin.Result.Wager,
                Profit = spin.Result.Profit,
                Outcome = spin.Result.Outcome,
                SlotPayoutMultiplier = spin.PayoutMultiplier
            };
            RecordSolo(spin.Result, "中央线", spin.Line, ctx);
        }
    }
}
