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

        public static int? RecommendLocal(int enrolled,int local)
        {
            if(enrolled<0||enrolled>MaxCapacity||local<0||local>MaxCapacity)return null;
            var planned=Recommend(local,0);
            if(!planned.HasValue)return null;
            int floor=enrolled<=MinCapacity?MinCapacity:((enrolled+Step-1)/Step)*Step;
            return Math.Max(floor,planned.Value);
        }

        public static double Probability(double value)
            => double.IsNaN(value)||double.IsInfinity(value)?0:Math.Max(0,Math.Min(1,value));

        public static double CollegeWeight(double university,double college)
            => (1-Probability(university))*Probability(college);

        public static int CountExpected(double value)
            => double.IsNaN(value)||value<=0?0:value>=int.MaxValue?int.MaxValue:
                (int)Math.Ceiling(Math.Max(0,value-1e-7));

        public static int EstimatedUnserved(int enrolled,int capacity,int additional)
            => Math.Max(0,additional-Math.Max(0,capacity-enrolled));

        public static bool ValidDistance(double distance, int maxDistance)
            => !double.IsNaN(distance) && !double.IsInfinity(distance)
                && distance >= 0 && distance < SchoolPolicy.ClampRoadDistance(maxDistance);
    }
}
