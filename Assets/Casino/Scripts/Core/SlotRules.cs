using System;
using System.Collections.Generic;

namespace Casino
{
    public sealed class SlotRound
    {
        // C = cherry, L = bell, B = BAR, S = red seven, . = blank.
        private static readonly string[] Strips =
        {
            "LC.B.LCC.S.L.CB.L.CB",
            "CCL..B.C.LS.CB.L.CLB",
            "LCCB.C.L.S.BC.L.CBL."
        };

        internal static int ReelCount => Strips.Length;
        internal static int StripLength(int reel) => Strips[reel].Length;
        internal static char SymbolAt(int reel, int position)
        {
            int length = StripLength(reel);
            return Strips[reel][(position % length + length) % length];
        }

        internal static readonly IReadOnlyList<(string Label, int Return)> Paytable = Array.AsReadOnly(new[]
        {
            ("红 7 · 红 7 · 红 7", 500),
            ("BAR · BAR · BAR", 50),
            ("金铃 · 金铃 · 金铃", 22),
            ("樱桃 · 樱桃 · 樱桃", 13),
            ("左起两颗樱桃", 3),
            ("左起一颗樱桃", 1)
        });

        public IReadOnlyList<int> Stops { get; }
        public int PayoutMultiplier { get; }
        public RoundResult Result { get; }
        internal string Line => $"{SymbolName(SymbolAt(0, Stops[0]))} · {SymbolName(SymbolAt(1, Stops[1]))} · {SymbolName(SymbolAt(2, Stops[2]))}";

        internal SlotRound(Random random, decimal wager)
        {
            var stops = new int[ReelCount];
            for (int reel = 0; reel < stops.Length; reel++)
                stops[reel] = random.Next(StripLength(reel));

            Stops = Array.AsReadOnly(stops);
            PayoutMultiplier = Payout(SymbolAt(0, stops[0]), SymbolAt(1, stops[1]), SymbolAt(2, stops[2]));
            Result = new RoundResult(GameKind.Slots, wager, wager * (PayoutMultiplier - 1));
        }

        internal static int Payout(char left, char middle, char right)
        {
            if (left == middle && left == right)
            {
                int triple = left switch
                {
                    'S' => 0, 'B' => 1, 'L' => 2, 'C' => 3, _ => -1
                };
                if (triple >= 0)
                    return Paytable[triple].Return;
            }
            if (left == 'C')
                return Paytable[middle == 'C' ? 4 : 5].Return;
            return 0;
        }

        private static string SymbolName(char symbol) => symbol switch
        {
            'S' => "红 7", 'B' => "BAR", 'L' => "金铃", 'C' => "樱桃", _ => "空白"
        };
    }
}
