using System;
using System.Linq;

namespace Casino
{
    // Five-card poker hand evaluator shared by Caribbean Stud and Texas Hold'em.
    internal readonly struct StudHand
    {
        private static readonly string[] Names =
        {
            "高牌", "一对", "两对", "三条", "顺子", "同花", "葫芦", "四条", "同花顺", "皇家同花顺"
        };
        private static readonly int[] RaisePayouts = { 1, 1, 2, 3, 4, 5, 7, 20, 50, 100 };
        internal static string RaisePaytable => string.Join(" · ", Names.Zip(RaisePayouts, (name, payout) => name + " " + payout + ":1"));

        internal int Strength { get; }
        internal bool Qualifies { get; }
        internal string Name => Names[Strength >> 24];
        internal int RaisePayout => RaisePayouts[Strength >> 24];

        private StudHand(int category, int tieBreak, bool qualifies = true)
        {
            Strength = (category << 24) | tieBreak;
            Qualifies = qualifies;
        }

        internal static int AceHigh(int rank) => rank == 1 ? 14 : rank;

        internal static StudHand Evaluate(Card a, Card b, Card c, Card d, Card e, bool breakTiesBySuit = true)
        {
            // Sort five encoded cards in place. The same evaluator is used during
            // showdown and for every candidate hand in the exact strategy calculation.
            Span<int> cards = stackalloc int[5] { Encode(a), Encode(b), Encode(c), Encode(d), Encode(e) };
            for (int i = 1; i < cards.Length; i++)
            {
                int insert = cards[i];
                int j = i - 1;
                while (j >= 0 && cards[j] < insert)
                {
                    cards[j + 1] = cards[j];
                    j--;
                }
                cards[j + 1] = insert;
            }

            int first = cards[0] >> 2;
            int second = cards[1] >> 2;
            int third = cards[2] >> 2;
            int fourth = cards[3] >> 2;
            int fifth = cards[4] >> 2;
            int highSuit = breakTiesBySuit ? cards[0] & 3 : 0;
            int sequence = EncodeRanks(first, second, third, fourth, fifth) | highSuit;
            bool flush = a.Suit == b.Suit && a.Suit == c.Suit && a.Suit == d.Suit && a.Suit == e.Suit;
            bool straight = first == second + 1 && second == third + 1 && third == fourth + 1 && fourth == fifth + 1;
            bool wheel = first == 14 && second == 5 && third == 4 && fourth == 3 && fifth == 2;
            int straightHigh = wheel ? (5 << 2) | (breakTiesBySuit ? cards[1] & 3 : 0) : (first << 2) | highSuit;
            if (flush && (straight || wheel))
                return new StudHand(straight && first == 14 ? 9 : 8, straightHigh);
            if (first == fourth || second == fifth)
                return new StudHand(7, breakTiesBySuit ? third : (third << 4) | (first == fourth ? fifth : first));
            if (first == third && fourth == fifth || first == second && third == fifth)
                return new StudHand(6, breakTiesBySuit ? third : (third << 4) | (first == third ? fifth : first));
            if (flush)
                return new StudHand(5, sequence);
            if (straight || wheel)
                return new StudHand(4, straightHigh);
            if (first == third || second == fourth || third == fifth)
            {
                int highKicker = first == third ? fourth : first;
                int lowKicker = third == fifth ? second : fifth;
                return new StudHand(3, breakTiesBySuit ? third : (third << 8) | (highKicker << 4) | lowKicker);
            }

            int pairs = 0, highPair = 0, lowPair = 0, pairSuit = 0;
            int singles = 0;
            int singleRanks = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                int rank = cards[i] >> 2;
                if (i + 1 < cards.Length && rank == cards[i + 1] >> 2)
                {
                    if (pairs == 0)
                    {
                        highPair = rank;
                        pairSuit = breakTiesBySuit ? cards[i] & 3 : 0;
                    }
                    else
                        lowPair = rank;
                    pairs++;
                    i++;
                }
                else
                {
                    singles++;
                    singleRanks = (singleRanks << 4) | rank;
                }
            }

            if (pairs == 2)
                return new StudHand(2, (EncodeRanks(highPair, lowPair, singleRanks) | pairSuit));
            if (pairs == 1)
                return new StudHand(1, ((highPair << (4 * singles)) | singleRanks) << 2 | pairSuit);
            return new StudHand(0, sequence, first == 14 && second == 13);
        }

        private static int Encode(Card card)
        {
            int suit = card.Suit switch
            {
                Suit.Spades => 3,
                Suit.Hearts => 2,
                Suit.Clubs => 1,
                _ => 0
            };
            return (AceHigh(card.Rank) << 2) | suit;
        }

        private static int EncodeRanks(int first, int second, int third, int fourth = 0, int fifth = 0) =>
            (first << 18) | (second << 14) | (third << 10) | (fourth << 6) | (fifth << 2);
    }
}
