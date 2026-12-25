using System;
using System.Collections.Generic;
using System.Threading;

namespace AdvancedSchoolTab.Core
{
    // All offsets are arc-length metres in the direction of travel.
    public readonly struct Arc
    {
        public readonly int From, To;
        public readonly double Metres;
        public Arc(int from, int to, double metres)
        { From = from; To = to; Metres = metres; }
    }
    public readonly struct Access
    {
        public readonly int ArcIndex;
        public readonly double Offset;
        public Access(int arcIndex, double offset) { ArcIndex = arcIndex; Offset = offset; }
    }

    public sealed class DirectedNetwork
    {
        private readonly Arc[] arcs;
        private readonly List<int>[] incoming;
        public int NodeCount => incoming.Length;
        public int ArcCount => arcs.Length;
        public DirectedNetwork(int nodes, IReadOnlyList<Arc> source)
        {
            if (nodes < 0) throw new ArgumentOutOfRangeException(nameof(nodes));
            arcs = new Arc[source.Count];
            incoming = new List<int>[nodes];
            for (int i = 0; i < source.Count; i++)
            {
                var a = source[i];
                if (a.From < 0 || a.From >= nodes || a.To < 0 || a.To >= nodes ||
                    double.IsNaN(a.Metres) || double.IsInfinity(a.Metres) || a.Metres < 0)
                    throw new ArgumentException("Invalid arc at " + i);
                arcs[i] = a;
                if (incoming[a.To] == null) incoming[a.To] = new List<int>();
                incoming[a.To].Add(i);
            }
        }
        public bool Valid(Access a) => a.ArcIndex >= 0 && a.ArcIndex < arcs.Length &&
            !double.IsNaN(a.Offset) && a.Offset >= 0 && a.Offset <= arcs[a.ArcIndex].Metres;
        public Result ToSchools(IEnumerable<Access> schools, CancellationToken cancel = default)
        {
            var dist = new double[NodeCount];
            for (int i = 0; i < dist.Length; i++) dist[i] = double.PositiveInfinity;
            var along = new Dictionary<int, List<double>>();
            var heap = new MinHeap();
            foreach (var s in schools)
            {
                cancel.ThrowIfCancellationRequested();
                if (!Valid(s)) continue;
                var a = arcs[s.ArcIndex];
                if (!along.TryGetValue(s.ArcIndex, out var list)) along[s.ArcIndex] = list = new List<double>();
                list.Add(s.Offset);
                if (s.Offset < dist[a.From])
                {
                    dist[a.From] = s.Offset;
                    heap.Push(a.From, s.Offset);
                }
                // A destination exactly at the far endpoint is reachable from any incoming arc.
                if (s.Offset == a.Metres && dist[a.To] > 0)
                { dist[a.To] = 0; heap.Push(a.To, 0); }
            }
            foreach (var list in along.Values) list.Sort();
            int visited = 0;
            while (heap.Count > 0)
            {
                if ((visited++ & 1023) == 0) cancel.ThrowIfCancellationRequested();
                var item = heap.Pop();
                if (item.Cost != dist[item.Node]) continue;
                var ins = incoming[item.Node];
                if (ins == null) continue;
                foreach (int index in ins)
                {
                    var a = arcs[index];
                    double d = item.Cost + a.Metres;
                    if (d < dist[a.From])
                    { dist[a.From] = d; heap.Push(a.From, d); }
                }
            }
            return new Result(this, dist, along);
        }

        public readonly struct SchoolAccess
        {
            public readonly int SchoolIndex;
            public readonly Access Access;
            public SchoolAccess(int schoolIndex, Access access) { SchoolIndex=schoolIndex; Access=access; }
        }

        public readonly struct NearestSchool
        {
            public readonly int SchoolIndex;
            public readonly double Distance;
            public NearestSchool(int schoolIndex,double distance) { SchoolIndex=schoolIndex; Distance=distance; }
            public static NearestSchool None => new NearestSchool(-1,double.PositiveInfinity);
        }

        // Labeled, reverse, multi-source Dijkstra. Every education tier needs only
        // one traversal. Direct access on the same directed arc is considered
        // before continuing to the far endpoint. School index resolves exact ties.
        public NearestResult ToNearestSchools(IEnumerable<SchoolAccess> schools, int maxDistance,
            CancellationToken cancel=default)
        {
            cancel.ThrowIfCancellationRequested();
            int cutoff=SchoolPolicy.ClampRoadDistance(maxDistance);
            var best=new NearestSchool[NodeCount];
            for(int i=0;i<best.Length;i++)best[i]=NearestSchool.None;
            var along=new Dictionary<int,List<SchoolAccess>>();
            var heap=new MinHeap();
            void Seed(int node,NearestSchool candidate)
            {
                if(candidate.Distance>=cutoff || !Better(candidate,best[node]))return;
                best[node]=candidate;heap.Push(node,candidate.Distance);
            }
            foreach(var s in schools)
            {
                cancel.ThrowIfCancellationRequested();
                if(s.SchoolIndex<0||!Valid(s.Access))continue;
                var access=s.Access;
                var arc=arcs[access.ArcIndex];
                if(!along.TryGetValue(access.ArcIndex,out var list))along[access.ArcIndex]=list=new List<SchoolAccess>();
                list.Add(s);
                Seed(arc.From,new NearestSchool(s.SchoolIndex,access.Offset));
                if(access.Offset==arc.Metres)Seed(arc.To,new NearestSchool(s.SchoolIndex,0));
            }
            foreach(var targets in along.Values)targets.Sort((a,b)=>
            {
                int c=a.Access.Offset.CompareTo(b.Access.Offset);
                return c!=0?c:a.SchoolIndex.CompareTo(b.SchoolIndex);
            });
            int visited=0;
            while(heap.Count>0)
            {
                if((visited++&1023)==0)cancel.ThrowIfCancellationRequested();
                var item=heap.Pop();
                var label=best[item.Node];
                if(item.Cost!=label.Distance)continue;
                var ins=incoming[item.Node];
                if(ins==null)continue;
                foreach(int index in ins)
                {
                    var a=arcs[index];
                    Seed(a.From,new NearestSchool(label.SchoolIndex,label.Distance+a.Metres));
                }
            }
            return new NearestResult(this,best,along,cutoff);
        }

        private static bool Better(NearestSchool a,NearestSchool b)
            => a.SchoolIndex>=0 && (a.Distance<b.Distance ||
                (a.Distance==b.Distance && (b.SchoolIndex<0||a.SchoolIndex<b.SchoolIndex)));

        public sealed class NearestResult
        {
            private readonly DirectedNetwork network;
            private readonly NearestSchool[] labels;
            private readonly Dictionary<int,List<SchoolAccess>> offsets;
            private readonly int cutoff;
            internal NearestResult(DirectedNetwork network,NearestSchool[] labels,
                Dictionary<int,List<SchoolAccess>> offsets,int cutoff)
            {this.network=network;this.labels=labels;this.offsets=offsets;this.cutoff=cutoff;}

            public NearestSchool From(Access home)
            {
                if(!network.Valid(home))return NearestSchool.None;
                var arc=network.arcs[home.ArcIndex];
                var next=labels[arc.To];
                var best=next.SchoolIndex<0?NearestSchool.None:
                    new NearestSchool(next.SchoolIndex,arc.Metres-home.Offset+next.Distance);
                if(home.Offset==0 && Better(labels[arc.From],best))best=labels[arc.From];
                if(offsets.TryGetValue(home.ArcIndex,out var targets))
                {
                    int lo=0,hi=targets.Count;
                    while(lo<hi)
                    {
                        int mid=(lo+hi)/2;
                        if(targets[mid].Access.Offset<home.Offset)lo=mid+1;
                        else hi=mid;
                    }
                    if(lo<targets.Count)
                    {
                        var target=targets[lo];
                        var direct=new NearestSchool(target.SchoolIndex,target.Access.Offset-home.Offset);
                        if(Better(direct,best))best=direct;
                    }
                }
                return CapacityOptimization.ValidDistance(best.Distance,cutoff)?best:NearestSchool.None;
            }
            public NearestSchool From(IEnumerable<Access> homes)
            {
                var best=NearestSchool.None;
                foreach(var access in homes)
                {
                    var nearest=From(access);
                    if(Better(nearest,best))best=nearest;
                }
                return best;
            }
        }

        public sealed class Result
        {
            private readonly DirectedNetwork network;
            private readonly double[] distance;
            private readonly Dictionary<int, List<double>> offsets;
            internal Result(DirectedNetwork network, double[] distance, Dictionary<int,List<double>> offsets)
            { this.network = network; this.distance = distance; this.offsets = offsets; }

            public double From(Access home)
            {
                if (!network.Valid(home)) return double.PositiveInfinity;
                var lane = network.arcs[home.ArcIndex];
                double best = lane.Metres - home.Offset + distance[lane.To];
                if (home.Offset == 0) best = Math.Min(best, distance[lane.From]);
                if (offsets.TryGetValue(home.ArcIndex, out var targets))
                {
                    int pos = targets.BinarySearch(home.Offset);
                    if (pos < 0) pos = ~pos;
                    if (pos < targets.Count) best = Math.Min(best, targets[pos] - home.Offset);
                }
                return best;
            }
            public double From(IEnumerable<Access> homes)
            {
                var best = double.PositiveInfinity;
                foreach (var home in homes) best = Math.Min(best, From(home));
                return best;
            }
        }

        private sealed class MinHeap
        {
            internal readonly struct Item
            {
                internal readonly int Node;
                internal readonly double Cost;
                internal Item(int n, double c) { Node = n; Cost = c; }
            }
            private readonly List<Item> data = new List<Item>();
            internal int Count => data.Count;
            internal void Push(int node, double cost)
            {
                var item = new Item(node, cost); int i = data.Count;
                data.Add(item);
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (data[parent].Cost <= cost) break;
                    data[i] = data[parent]; i = parent;
                }
                data[i] = item;
            }
            internal Item Pop()
            {
                Item top = data[0], last = data[data.Count - 1];
                data.RemoveAt(data.Count - 1);
                if (data.Count == 0) return top;
                int i = 0;
                while (2*i+1 < data.Count)
                {
                    int j = 2*i+1;
                    if (j+1 < data.Count && data[j+1].Cost < data[j].Cost) j++;
                    if (last.Cost <= data[j].Cost) break;
                    data[i] = data[j]; i = j;
                }
                data[i] = last; return top;
            }
        }
    }
}
