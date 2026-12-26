using System;

namespace AdvancedSchoolTab.Core
{
    public static class CapacityAdjustmentPolicy
    {
        public const int Minimum = 250, Maximum = 10000, Step = 100;
        public static bool InRange(int value) => value >= Minimum && value <= Maximum;
        public static int Clamp(long value) => (int)Math.Max(Minimum, Math.Min(Maximum, value));
        public static int Next(int current, int direction)
        {
            if (direction != -1 && direction != 1) return current;
            if (current > Maximum && direction > 0 || current < Minimum && direction < 0) return current;
            return Clamp((long)current + direction * Step);
        }
        public static int Effective(int vanilla, int offset) => Clamp((long)vanilla + offset);
        public static int Offset(int vanilla, int requested) => Clamp(requested) - vanilla;
        public static double CostMultiplier(int vanilla, int effective)
            => vanilla <= 0 || effective < 0 ? 1 : effective / (double)vanilla;
        // Raw native costs and staffing counts are integer data, not merely a UI percentage.
        // Use the same immutable original on every edit; never compound a previous correction.
        public static int ScaleAmount(int original, int baseline, int effective, bool keepPositive = false)
        {
            if (baseline <= 0 || !InRange(effective)) throw new ArgumentOutOfRangeException(nameof(effective));
            double result = Math.Round(original * (double)effective / baseline, MidpointRounding.AwayFromZero);
            if (result < int.MinValue || result > int.MaxValue) throw new OverflowException("School economic scaling");
            return keepPositive && original > 0 ? Math.Max(1, (int)result) : (int)result;
        }
        public static int Difference(int original, int baseline, int effective, bool keepPositive = false)
            => checked(ScaleAmount(original, baseline, effective, keepPositive) - original);
        public static bool SafeAutomatic(int enrolled, int recommended)
            => enrolled >= 0 && InRange(recommended) && recommended >= enrolled;
    }
}
