using System;
using System.Collections.Generic;
using System.Globalization;

namespace AdvancedSchoolTab.Core
{
    public enum SchoolTier { None = 0, Elementary = 1, HighSchool = 2, College = 3, University = 4 }
    [Flags] public enum SchoolFilter { None = 0, Elementary = 1, HighSchool = 2, Higher = 4, All = 7 }
    public enum AstMode { Off, Overview, Selected, Placement }
    public enum CoverageState { Ready, Calculating, NoSchools, AllExcluded, MissingData, Unsupported }

    public static class SchoolPolicy
    {
        public const int DefaultThreshold = 95;
        public static int ClampThreshold(int value) => Math.Max(1, Math.Min(100, value));
        public static SchoolTier Tier(int v) => v >= 1 && v <= 4 ? (SchoolTier)v : SchoolTier.None;
        public static SchoolFilter FilterFor(SchoolTier tier)
        {
            switch (tier)
            {
                case SchoolTier.Elementary: return SchoolFilter.Elementary;
                case SchoolTier.HighSchool: return SchoolFilter.HighSchool;
                case SchoolTier.College:
                case SchoolTier.University: return SchoolFilter.Higher;
                default: return SchoolFilter.None;
            }
        }
        public static bool Visible(SchoolTier tier, SchoolFilter filters) => (FilterFor(tier) & filters) != 0;
        public static bool UsesThreshold(SchoolTier tier) => tier == SchoolTier.Elementary || tier == SchoolTier.HighSchool;
        public static bool Included(SchoolTier tier, int? students, int? capacity, int threshold)
        {
            if (tier == SchoolTier.None) return false;
            if (!UsesThreshold(tier)) return true;
            return students.HasValue && capacity.HasValue && students >= 0 && capacity > 0
                && 100L * students.Value < (long)ClampThreshold(threshold) * capacity.Value;
        }
        public static double? Occupancy(int? students, int? capacity)
        {
            if (!students.HasValue || !capacity.HasValue || students < 0 || capacity < 0) return null;
            if (capacity == 0) return 1;
            return Math.Min(1d, students.Value / (double)capacity.Value);
        }
        public static AstMode Context(bool gameReady, bool education, SchoolTier placement, bool validSelection)
        {
            if (!gameReady) return AstMode.Off;
            if (placement != SchoolTier.None) return AstMode.Placement;
            if (!education) return AstMode.Off;
            return validSelection ? AstMode.Selected : AstMode.Overview;
        }
        public static string TypeName(SchoolTier tier, bool korean)
        {
            switch (tier)
            {
                case SchoolTier.Elementary: return korean ? "초등학교" : "Elementary School";
                case SchoolTier.HighSchool: return korean ? "고등학교" : "High School";
                case SchoolTier.College: return korean ? "전문대학" : "College";
                case SchoolTier.University: return korean ? "대학교" : "University";
                default: return korean ? "학교" : "School";
            }
        }
        public static string Name(string road, SchoolTier tier, int number, bool korean)
        {
            if (string.IsNullOrWhiteSpace(road) || tier == SchoolTier.None || number < 1) return null;
            string street = road.Trim();
            if (korean)
            {
                foreach (string suffix in new[] { " 거리", " 도로" })
                    if (street.EndsWith(suffix, StringComparison.Ordinal) && street.Length > suffix.Length)
                        street = street.Substring(0, street.Length - suffix.Length).TrimEnd();
                return street + " " + (number == 1 ? "" : "제" + number.ToString(CultureInfo.InvariantCulture)) + TypeName(tier, true);
            }
            return street + " " + TypeName(tier, false) + (number == 1 ? "" : " No. " + number.ToString(CultureInfo.InvariantCulture));
        }
        public static string NextName(string road, SchoolTier tier, bool korean, ISet<string> existing, int minOrdinal = 1)
        {
            if (string.IsNullOrWhiteSpace(road)) return null;
            // Do not rename existing schools, even when an earlier number becomes free.
            for (int n = Math.Max(1, minOrdinal); n < int.MaxValue; n++)
            {
                string name = Name(road, tier, n, korean);
                if (name == null || !existing.Contains(name)) return name;
            }
            return null;
        }
        public const int MinRoadDistance=250,MaxRoadDistance=10000,DistanceStep=250;
        public static int DefaultRoadDistance(SchoolTier tier)
            => tier==SchoolTier.College||tier==SchoolTier.University?8000:4000;
        public static int ClampRoadDistance(int metres)
        {
            int clamped=Math.Max(MinRoadDistance,Math.Min(MaxRoadDistance,metres));
            return ((clamped+DistanceStep/2)/DistanceStep)*DistanceStep;
        }
        public static int FullCoverageDistance(int maxDistance)
            => Math.Min(250,ClampRoadDistance(maxDistance)/4);
        // The same chosen threshold is used for empty coverage bars and the
        // capacity simulation's no-commute distance. Keep the full region valid
        // even at the user's minimum setting (250m).
        public static float CoverageFill(double metres,int maxDistance=4000)
        {
            int end=ClampRoadDistance(maxDistance),full=FullCoverageDistance(end);
            if(double.IsNaN(metres)||metres<0||metres>=end)return 0;
            return (float)Math.Max(0d,Math.Min(1d,(end-metres)/(end-full)));
        }
        public static float ResidenceAlpha(int count)
            => count <= 0 ? 0 : Math.Min(.95f, .25f + .15f * (float)Math.Log(count + 1, 2));
    }
}
