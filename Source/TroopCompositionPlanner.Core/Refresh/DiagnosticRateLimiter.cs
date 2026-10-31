using System;
using System.Collections.Generic;

namespace TroopCompositionPlanner.Core.Refresh
{
    // Bounded by both key count and output rate; a broken mod catalog cannot flood logs.
    public sealed class DiagnosticRateLimiter
    {
        private const int MaximumKeys = 64;
        private const int MaximumPerWindow = 20;
        private const double WindowSeconds = 30;
        private readonly Dictionary<string, double> nextAllowed = new Dictionary<string, double>(StringComparer.Ordinal);
        private double windowStart;
        private int windowCount;

        public bool ShouldWrite(string code, double elapsedSeconds)
        {
            if (string.IsNullOrEmpty(code)) throw new ArgumentException("Diagnostic code required.", nameof(code));
            if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || elapsedSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
            if (elapsedSeconds - windowStart >= WindowSeconds) { windowStart = elapsedSeconds; windowCount = 0; }
            if (windowCount >= MaximumPerWindow) return false;
            double deadline;
            if (nextAllowed.TryGetValue(code, out deadline))
            {
                if (elapsedSeconds < deadline) return false;
            }
            else if (nextAllowed.Count >= MaximumKeys) return false;
            nextAllowed[code] = elapsedSeconds + WindowSeconds;
            windowCount++;
            return true;
        }
    }
}
