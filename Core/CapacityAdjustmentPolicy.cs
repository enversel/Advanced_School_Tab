using System;

namespace AdvancedSchoolTab.Core
{
    public static class CapacityAdjustmentPolicy
    {
        public const int Minimum = 250, Maximum = 10000, Step = 100;
        public const int UniversityMinimum = 750, UniversityMaximum = 30000;
        public static int MinimumFor(SchoolTier tier) => tier == SchoolTier.University ? UniversityMinimum : Minimum;
        public static int MaximumFor(SchoolTier tier) => tier == SchoolTier.University ? UniversityMaximum : Maximum;
        public static bool InRange(int value, SchoolTier tier = SchoolTier.Elementary)
            => value >= MinimumFor(tier) && value <= MaximumFor(tier);
        public static int Clamp(long value, SchoolTier tier = SchoolTier.Elementary)
            => (int)Math.Max(MinimumFor(tier), Math.Min(MaximumFor(tier), value));
        public static int Next(int current, int direction, SchoolTier tier = SchoolTier.Elementary)
        {
            if (direction != -1 && direction != 1) return current;
            if (current > MaximumFor(tier) && direction > 0 || current < MinimumFor(tier) && direction < 0) return current;
            return Clamp((long)current + direction * Step, tier);
        }
        public static int Effective(int vanilla, int offset, SchoolTier tier = SchoolTier.Elementary) => Clamp((long)vanilla + offset, tier);
        public static int Offset(int vanilla, int requested, SchoolTier tier = SchoolTier.Elementary) => Clamp(requested, tier) - vanilla;
        public static double CostMultiplier(int vanilla, int effective)
            => vanilla <= 0 || effective < 0 ? 1 : effective / (double)vanilla;
        // Raw native costs and staffing counts are integer data, not merely a UI percentage.
        // Use the same immutable original on every edit; never compound a previous correction.
        public static int ScaleAmount(int original, int baseline, int effective, bool keepPositive = false, SchoolTier tier = SchoolTier.Elementary)
        {
            if (baseline <= 0 || !InRange(effective, tier)) throw new ArgumentOutOfRangeException(nameof(effective));
            double result = Math.Round(original * (double)effective / baseline, MidpointRounding.AwayFromZero);
            if (result < int.MinValue || result > int.MaxValue) throw new OverflowException("School economic scaling");
            return keepPositive && original > 0 ? Math.Max(1, (int)result) : (int)result;
        }
        public static int Difference(int original, int baseline, int effective, bool keepPositive = false, SchoolTier tier = SchoolTier.Elementary)
            => checked(ScaleAmount(original, baseline, effective, keepPositive, tier) - original);
        public static bool SafeAutomatic(int enrolled, int recommended, SchoolTier tier = SchoolTier.Elementary)
            => enrolled >= 0 && InRange(recommended, tier) && recommended >= enrolled;
    }
}
