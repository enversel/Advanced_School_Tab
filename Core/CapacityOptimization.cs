using System;

namespace AdvancedSchoolTab.Core
{
    /// <summary>Pure policy for the nearest-school demand estimate; not an enrollment simulator.</summary>
    public static class CapacityOptimization
    {
        public const int MinCapacity = 250, MaxCapacity = 10000, Step = 100;
        public const int HeadroomPercent = 10;

        // Exact arithmetic (long) avoids overflow or floating point rounding at a step.
        // Keep every current student. Oversized schools cannot be optimized safely.
        public static int? Recommend(int enrolled, int additional)
        {
            if (enrolled < 0 || enrolled > MaxCapacity || additional < 0) return null;
            long total = (long)enrolled + additional;
            if (total > MaxCapacity) return null;
            long desired = (total * (100 + HeadroomPercent) + 99L) / 100L;
            if (desired <= MinCapacity) return MinCapacity;
            if (desired >= MaxCapacity) return MaxCapacity;
            return (int)Math.Min(MaxCapacity, ((desired + Step - 1) / Step) * Step);
        }

        public static bool CanRecommend(int? enrolled, int? current, int additional,
            bool completeWindow, out int capacity)
        {
            capacity = 0;
            if (!enrolled.HasValue || !current.HasValue || current.Value < 0) return false;
            var estimate = Recommend(enrolled.Value, additional);
            if (!estimate.HasValue) return false;
            // A newly loaded city (or any incomplete observation) may have missed
            // unmet demand. It is safe to offer an increase based on observed
            // requests, but not to assume a lack of demand justifies a reduction.
            if (!completeWindow && estimate.Value < current.Value) return false;
            capacity = estimate.Value;
            return true;
        }

        public static bool ValidDistance(double distance, int maxDistance)
            => !double.IsNaN(distance) && !double.IsInfinity(distance)
                && distance >= 0 && distance < SchoolPolicy.ClampRoadDistance(maxDistance);
    }
}
