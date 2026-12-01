using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal static class ChipStackAllocator
    {
        internal static IReadOnlyList<int> Denominations { get; } =
            Array.AsReadOnly(new[] { 1, 5, 10, 50, 100, 500, 1000, 5000, 25000 });

        internal static long[] Allocate(int total, int smallBlind, int bigBlind)
        {
            if (total <= 0 || smallBlind <= 0 || bigBlind <= smallBlind)
                throw new ArgumentOutOfRangeException(nameof(total), "A stack and ascending positive blinds are required.");

            var chips = new long[Denominations.Count];
            int smallIndex = IndexAtMost(smallBlind);
            int middleIndex = Math.Min(Denominations.Count - 1,
                Math.Max(smallIndex + 1, IndexAtMost(3L * bigBlind)));

            // Reserve twelve exact small-blind payments, plus change for common odd amounts.
            long reserve = Math.Min(12L, (long)total / smallBlind);
            // Give smaller buy-ins room for higher denominations when possible.
            reserve = Math.Min(reserve, Math.Max(10L, total * 3L / 5 / smallBlind));
            AddValue(chips, smallBlind, smallIndex, reserve);
            long remaining = total - reserve * smallBlind;
            long change = Math.Min(remaining / 15, 15);
            long fives = Math.Max(0, (change - 5) / 5);
            chips[1] += fives;
            chips[0] += change - 5 * fives;
            remaining -= change;

            long middleCount = Math.Min(16, remaining * 3 / 5 / Denominations[middleIndex]);
            chips[middleIndex] += middleCount;
            remaining -= middleCount * Denominations[middleIndex];
            AddValue(chips, remaining, Denominations.Count - 1, 1);
            return chips;
        }

        internal static long Value(IReadOnlyList<long> counts)
        {
            long value = 0;
            for (int i = 0; i < Denominations.Count; i++)
                value += counts[i] * Denominations[i];
            return value;
        }

        internal static void Add(long[] stack, IReadOnlyList<long> addition)
        {
            for (int i = 0; i < Denominations.Count; i++)
                stack[i] += addition[i];
        }

        private static int IndexAtMost(long amount) =>
            Enumerable.Range(0, Denominations.Count).Last(index => Denominations[index] <= amount);

        private static void AddValue(long[] stack, long amount, int index, long repeats)
        {
            for (; index >= 0 && amount > 0; index--)
            {
                int denomination = Denominations[index];
                stack[index] += amount / denomination * repeats;
                amount %= denomination;
            }
        }
    }

    internal static class AutoChangeMaker
    {
        // Greedy exact payment works because every denomination divides the next.
        internal static long[] Pay(long[] stack, long amount, out bool madeChange)
        {
            if (amount < 0 || amount > ChipStackAllocator.Value(stack))
                throw new ArgumentOutOfRangeException(nameof(amount));

            IReadOnlyList<int> denominations = ChipStackAllocator.Denominations;
            var payment = new long[denominations.Count];
            madeChange = false;
            while (amount > 0)
            {
                for (int i = denominations.Count - 1; i >= 0; i--)
                {
                    long count = Math.Min(stack[i], amount / denominations[i]);
                    stack[i] -= count;
                    payment[i] += count;
                    amount -= count * denominations[i];
                }
                if (amount == 0)
                    break;

                int index = 1;
                while (stack[index] == 0)
                    index++;
                stack[index]--;
                stack[index - 1] += denominations[index] / denominations[index - 1];
                madeChange = true;
            }
            return payment;
        }
    }
}
