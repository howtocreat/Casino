using System;
using System.Collections.Generic;

namespace Casino
{
    internal readonly struct BlackjackPoints
    {
        public int Hard { get; }
        public bool HasAce { get; }
        public bool IsSoft => HasAce && Hard <= 11;
        public int Total => Hard + (IsSoft ? 10 : 0);

        public BlackjackPoints(int hard, bool hasAce)
        {
            Hard = hard;
            HasAce = hasAce;
        }

        public BlackjackPoints Add(int rank) => new BlackjackPoints(Hard + Math.Min(rank, 10), HasAce || rank == 1);
        public bool DealerHits => Total < 17 || (Total == 17 && IsSoft);

        internal static BlackjackPoints Count(IReadOnlyList<Card> cards)
        {
            var points = new BlackjackPoints();
            foreach (Card card in cards)
                points = points.Add(card.Rank);
            return points;
        }
    }

    public sealed class BlackjackHand
    {
        private readonly List<Card> cards = new List<Card>(6);

        public IReadOnlyList<Card> Cards { get; }
        public int Score => Points.Total;
        public bool IsSoft => Points.IsSoft;
        public decimal Wager { get; internal set; }
        public bool IsFinished { get; internal set; }
        internal bool IsSplitAce { get; set; }
        internal BlackjackPoints Points => BlackjackPoints.Count(cards);

        internal BlackjackHand(decimal wager)
        {
            Wager = wager;
            Cards = cards.AsReadOnly();
        }

        internal void Add(Card card) => cards.Add(card);

        internal Card RemoveSecond()
        {
            Card card = cards[1];
            cards.RemoveAt(1);
            return card;
        }
    }

    public sealed class BlackjackRound
    {
        public const int MaxHands = 4;
        private readonly Shoe shoe;
        private readonly decimal initialWager;
        private decimal bankroll;
        private readonly int[] visibleRankCounts;
        private readonly List<BlackjackHand> hands = new List<BlackjackHand>(MaxHands);
        private readonly List<Card> dealerCards = new List<Card>(6);
        private readonly IReadOnlyList<Card> dealerUpcard;
        private readonly IReadOnlyList<Card> fullDealerHand;
        private int handIndex;

        public IReadOnlyList<BlackjackHand> Hands { get; }
        public int ActiveHandIndex => IsFinished ? -1 : handIndex;
        public IReadOnlyList<Card> PlayerCards => CurrentHand.Cards;
        public IReadOnlyList<Card> DealerCards => IsFinished ? fullDealerHand : dealerUpcard;
        public int PlayerScore => CurrentHand.Score;
        public int DealerScore => BlackjackPoints.Count(DealerCards).Total;
        public bool PlayerIsSoft => CurrentHand.IsSoft;
        public bool DealerIsSoft => BlackjackPoints.Count(DealerCards).IsSoft;
        public bool PlayerNatural { get; }
        public bool DealerNatural => IsFinished && fullDealerHand.Count == 2 && DealerScore == 21;
        public bool UsedSplitOrDouble => hands.Count > 1 || ReservedWager > initialWager;
        public bool IsFinished => Result != null;
        public RoundResult Result { get; private set; }
        public decimal ReservedWager { get; private set; }
        public bool CanDouble => !IsFinished && CurrentHand.Cards.Count == 2 && !CurrentHand.IsSplitAce && CanAddWager;
        public bool CanSplit => !IsFinished && hands.Count < MaxHands && !CurrentHand.IsSplitAce &&
            CurrentHand.Cards.Count == 2 && CurrentHand.Cards[0].Rank == CurrentHand.Cards[1].Rank && CanAddWager;
        public bool CanSurrender => !IsFinished && hands.Count == 1 && CurrentHand.Cards.Count == 2 && dealerCards[0].Rank != 1;

        internal BlackjackHand CurrentHand => hands[Math.Min(handIndex, hands.Count - 1)];
        internal int ExtraStakeUnits
        {
            get
            {
                const int limit = 2 * MaxHands;
                decimal available = bankroll - ReservedWager;
                return available / limit >= initialWager ? limit : (int)decimal.Floor(available / initialWager);
            }
        }
        internal int[] CopyPublicRankCounts() => (int[])visibleRankCounts.Clone();
        internal void SetBankroll(decimal amount) => bankroll = amount;
        private bool CanAddWager => bankroll - ReservedWager >= initialWager;

        internal BlackjackRound(Shoe shoe, decimal wager, decimal bankroll)
        {
            this.shoe = shoe;
            initialWager = wager;
            this.bankroll = bankroll;
            ReservedWager = wager;
            visibleRankCounts = shoe.CopyUnseenRankCounts();

            var hand = new BlackjackHand(wager);
            hands.Add(hand);
            DrawVisible(hand);
            Card upcard = shoe.Draw();
            dealerCards.Add(upcard);
            visibleRankCounts[upcard.Rank - 1]--;
            DrawVisible(hand);
            dealerCards.Add(shoe.Draw());

            Hands = hands.AsReadOnly();
            dealerUpcard = Array.AsReadOnly(new[] { upcard });
            fullDealerHand = dealerCards.AsReadOnly();
            PlayerNatural = hand.Score == 21;
            bool dealerNatural = BlackjackPoints.Count(dealerCards).Total == 21;
            if (PlayerNatural || dealerNatural)
                Settle(PlayerNatural && dealerNatural ? 0m : PlayerNatural ? wager * 1.5m : -wager);
        }

        public void Hit()
        {
            RequireActive();
            DrawVisible(CurrentHand);
            if (CurrentHand.Score >= 21)
                Advance();
        }

        public void Stand()
        {
            RequireActive();
            Advance();
        }

        public void Double()
        {
            if (!CanDouble)
                throw new InvalidOperationException("Doubling requires a two-card hand and enough chips.");

            ReservedWager += initialWager;
            CurrentHand.Wager += initialWager;
            DrawVisible(CurrentHand);
            Advance();
        }

        public void Split()
        {
            if (!CanSplit)
                throw new InvalidOperationException("Splitting requires a pair and enough chips.");

            BlackjackHand first = CurrentHand;
            var second = new BlackjackHand(initialWager);
            second.Add(first.RemoveSecond());
            first.IsSplitAce = second.IsSplitAce = first.Cards[0].Rank == 1;
            hands.Insert(handIndex + 1, second);
            ReservedWager += initialWager;
            DrawVisible(first);
            if (first.IsSplitAce || first.Score == 21)
                Advance();
        }

        public void Surrender()
        {
            if (!CanSurrender)
                throw new InvalidOperationException("Surrender is available on an eligible opening hand only.");
            Settle(-initialWager / 2m);
        }

        private void Advance()
        {
            CurrentHand.IsFinished = true;
            while (++handIndex < hands.Count)
            {
                BlackjackHand next = CurrentHand;
                DrawVisible(next);
                if (!next.IsSplitAce && next.Score < 21)
                    return;
                next.IsFinished = true;
            }

            bool anyoneStanding = hands.Exists(hand => hand.Score <= 21);
            BlackjackPoints dealer = BlackjackPoints.Count(dealerCards);
            if (anyoneStanding)
            {
                while (dealer.DealerHits)
                {
                    Card card = shoe.Draw();
                    dealerCards.Add(card);
                    dealer = dealer.Add(card.Rank);
                }
            }

            decimal profit = 0m;
            foreach (BlackjackHand hand in hands)
            {
                int total = hand.Score;
                if (total > 21)
                    profit -= hand.Wager;
                else if (dealer.Total > 21 || total > dealer.Total)
                    profit += hand.Wager;
                else if (total < dealer.Total)
                    profit -= hand.Wager;
            }
            Settle(profit);
        }

        private void DrawVisible(BlackjackHand hand)
        {
            Card card = shoe.Draw();
            hand.Add(card);
            visibleRankCounts[card.Rank - 1]--;
        }

        private void Settle(decimal profit)
        {
            foreach (BlackjackHand hand in hands)
                hand.IsFinished = true;
            Result = new RoundResult(GameKind.Blackjack, ReservedWager, profit);
        }

        private void RequireActive()
        {
            if (IsFinished)
                throw new InvalidOperationException("This blackjack round has already been settled.");
        }
    }
}
