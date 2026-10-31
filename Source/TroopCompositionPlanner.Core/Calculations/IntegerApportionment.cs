using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TroopCompositionPlanner.Core.Calculations
{
    internal sealed class WeightedShare
    {
        internal string Id;
        internal decimal Weight;
        internal bool IsFree;
        internal int Count;
        internal BigInteger Remainder;
    }

    internal static class IntegerApportionment
    {
        // Exact decimal mantissas avoid rounding changing largest-remainder ties.
        internal static void Allocate(int total, IList<WeightedShare> shares)
        {
            int scale = shares.Max(s => (decimal.GetBits(s.Weight)[3] >> 16) & 255);
            var weights = shares.Select(s => ToScaledInteger(s.Weight, scale)).ToArray();
            // The complement of a tiny decimal may not itself fit into decimal's
            // 96-bit mantissa. Compute the free bucket from exact scaled integers.
            int freeIndex = -1;
            for (int i = 0; i < shares.Count; i++) if (shares[i].IsFree) freeIndex = i;
            if (freeIndex >= 0)
            {
                BigInteger targetWeight = BigInteger.Zero;
                for (int i = 0; i < weights.Length; i++) if (i != freeIndex) targetWeight += weights[i];
                weights[freeIndex] = 100 * BigInteger.Pow(10, scale) - targetWeight;
            }
            BigInteger weightTotal = weights.Aggregate(BigInteger.Zero, (a, b) => a + b);
            if (total < 0 || shares.Any(s => s.Weight < 0)) throw new ArgumentOutOfRangeException(nameof(total));
            if (weightTotal.IsZero)
            {
                if (total != 0) throw new ArgumentException("Cannot allocate a positive total to zero weights.");
                return;
            }
            int assigned = 0;
            for (int i = 0; i < shares.Count; i++)
            {
                BigInteger remainder;
                shares[i].Count = (int)BigInteger.DivRem(total * weights[i], weightTotal, out remainder);
                shares[i].Remainder = remainder;
                assigned += shares[i].Count;
            }
            foreach (var share in shares.OrderByDescending(s => s.Remainder)
                .ThenBy(s => s.IsFree).ThenBy(s => s.Id, StringComparer.Ordinal).Take(total - assigned))
                share.Count++;
        }

        internal static BigInteger ToScaledInteger(decimal value, int scale)
        {
            var bits = decimal.GetBits(value);
            BigInteger mantissa = (uint)bits[0] + ((BigInteger)(uint)bits[1] << 32) +
                ((BigInteger)(uint)bits[2] << 64);
            return mantissa * BigInteger.Pow(10, scale - ((bits[3] >> 16) & 255));
        }
    }
}
