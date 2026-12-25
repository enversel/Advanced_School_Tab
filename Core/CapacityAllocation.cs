using System;
using System.Collections.Generic;
using System.Threading;

namespace AdvancedSchoolTab.Core
{
    /// <summary>
    /// Nearest-first estimate of whether enrolled students can fit within the
    /// known effective capacities of schools within the configured road-distance limit of their homes.
    /// The caller provides actual unique-student counts for one education tier,
    /// known full capacities (including the preview school, if valid), and
    /// directed car-lane road distances. This does not change real enrollment.
    /// </summary>
    public static class CapacityAllocation
    {
        public readonly struct Pair
        {
            public readonly int HomeIndex, SchoolIndex;
            public readonly double Distance;
            public Pair(int homeIndex, int schoolIndex, double distance)
            {
                HomeIndex = homeIndex;
                SchoolIndex = schoolIndex;
                Distance = distance;
            }
        }

        /// <summary>
        /// Allocate available school seats in order of increasing road distance.
        /// Students from one home may go to multiple schools if the closer
        /// school lacks seats. Exact distance ties prefer lower input indices.
        /// A home has a shortage iff it has positive known demand left over
        /// and at least one known-capacity school within range. Unreachable
        /// and unknown data do not alone imply a seat shortage.
        /// </summary>
        public static bool[] Shortages(int[] demand, int[] capacities,
            IReadOnlyList<Pair> pairs, CancellationToken token = default, int maxRoadDistance=4000)
        {
            if (demand == null) throw new ArgumentNullException(nameof(demand));
            if (capacities == null) throw new ArgumentNullException(nameof(capacities));
            if (pairs == null) throw new ArgumentNullException(nameof(pairs));
            token.ThrowIfCancellationRequested();
            int cutoff=SchoolPolicy.ClampRoadDistance(maxRoadDistance);

            // Keep caller-owned snapshot data immutable and use school-sized
            // and home-sized arrays; each pair is visited at most twice.
            var left = (int[])demand.Clone();
            var seats = (int[])capacities.Clone();
            var reachable = new bool[left.Length];
            var candidates = new List<Pair>(pairs.Count);
            for (int i = 0; i < pairs.Count; i++)
            {
                if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
                var pair = pairs[i];
                int home = pair.HomeIndex, school = pair.SchoolIndex;
                if ((uint)home >= (uint)left.Length ||
                    (uint)school >= (uint)seats.Length ||
                    left[home] <= 0 || seats[school] < 0 ||
                    double.IsNaN(pair.Distance) ||
                    double.IsInfinity(pair.Distance) ||
                    pair.Distance < 0 || pair.Distance >= cutoff)
                    continue;

                reachable[home] = true;
                candidates.Add(pair);
            }

            candidates.Sort(Compare);
            token.ThrowIfCancellationRequested();
            for (int i = 0; i < candidates.Count; i++)
            {
                if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
                var pair = candidates[i];
                int home = pair.HomeIndex, school = pair.SchoolIndex;
                if (left[home] == 0 || seats[school] == 0) continue;
                int assigned = Math.Min(left[home], seats[school]);
                left[home] -= assigned;
                seats[school] -= assigned;
            }

            for (int home = 0; home < left.Length; home++)
            {
                if ((home & 1023) == 0) token.ThrowIfCancellationRequested();
                reachable[home] = reachable[home] && left[home] > 0;
            }
            return reachable;
        }

        private static int Compare(Pair x, Pair y)
        {
            int byDistance = x.Distance.CompareTo(y.Distance);
            if (byDistance != 0) return byDistance;
            int byHome = x.HomeIndex.CompareTo(y.HomeIndex);
            return byHome != 0 ? byHome : x.SchoolIndex.CompareTo(y.SchoolIndex);
        }
    }
}
