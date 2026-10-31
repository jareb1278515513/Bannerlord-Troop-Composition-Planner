using System;
using System.Diagnostics;

namespace TroopCompositionPlanner.Core.Refresh
{
    // Cooperative budget: one indivisible operation can exceed the time allowance.
    public sealed class PlannerWorkBudget
    {
        private readonly int limit;
        private readonly double milliseconds;
        private readonly long started = Stopwatch.GetTimestamp();
        public int Operations { get; private set; }

        public PlannerWorkBudget(int maxOperations, double maxMilliseconds)
        {
            if (maxOperations <= 0) throw new ArgumentOutOfRangeException(nameof(maxOperations));
            if (double.IsNaN(maxMilliseconds) || double.IsInfinity(maxMilliseconds) || maxMilliseconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxMilliseconds));
            limit = maxOperations; milliseconds = maxMilliseconds;
        }

        public bool TrySpend()
        {
            if (Operations >= limit || (Operations > 0 &&
                (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency >= milliseconds)) return false;
            Operations++;
            return true;
        }
    }
}
