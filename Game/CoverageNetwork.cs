using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Colossal.Mathematics;
using Game.Buildings;
using Game.Common;
using Game.Net;
using Game.Pathfind;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using AdvancedSchoolTab.Core;
using Transform = Game.Objects.Transform;
using CarLane = Game.Net.CarLane;
using SubLane = Game.Net.SubLane;
using EdgeLane = Game.Net.EdgeLane;
using Building = Game.Buildings.Building;
using Lane = Game.Net.Lane;
using Curve = Game.Net.Curve;
using Road = Game.Net.Road;

namespace AdvancedSchoolTab
{
    internal readonly struct Shade
    {
        internal readonly float3 Position;
        internal readonly float Radius, Alpha;
        internal readonly bool Unreachable;
        internal Shade(float3 position, float radius, float alpha, bool unreachable = false)
        { Position=position; Radius=radius; Alpha=alpha; Unreachable=unreachable; }
    }

    internal readonly struct CoverageBar
    {
        internal readonly Entity Entity;
        internal readonly float3 Position;
        internal readonly float Fill, Forecast;
        internal readonly bool Unreachable, Shortage;
        internal CoverageBar(HomeRow home, float fill, bool unreachable=false, float? forecast=null, bool shortage=false)
        {
            Entity=home.Entity;Position=home.Position+new float3(0,home.MarkerHeight,0);
            Fill=fill;Forecast=forecast??fill;Unreachable=unreachable;Shortage=shortage;
        }
    }
    internal sealed class DemandSnapshot
    {
        internal readonly Dictionary<Entity,int> Homes;
        internal readonly int Missing,Total;
        internal DemandSnapshot(Dictionary<Entity,int> homes,int missing,int total)
        {Homes=homes;Missing=missing;Total=total;}
        internal bool Same(DemandSnapshot other)
        {
            if(other==null||Missing!=other.Missing||Total!=other.Total||Homes.Count!=other.Homes.Count)return false;
            foreach(var kv in Homes)if(!other.Homes.TryGetValue(kv.Key,out int n)||n!=kv.Value)return false;
            return true;
        }
    }
    internal readonly struct PreviewSite : IEquatable<PreviewSite>
    {
        internal readonly Entity Road,Prefab;
        internal readonly float Position;
        internal readonly int Capacity;
        internal PreviewSite(Entity road,float position,int capacity,Entity prefab=default)
        {Road=road;Position=position;Capacity=capacity;Prefab=prefab;}
        public bool Equals(PreviewSite other)=>Road==other.Road&&Position==other.Position&&Capacity==other.Capacity&&Prefab==other.Prefab;
        public override bool Equals(object obj)=>obj is PreviewSite site&&Equals(site);
        public override int GetHashCode()=>Road.GetHashCode()^Position.GetHashCode()^Capacity^Prefab.GetHashCode();
    }

    internal sealed class RawLane
    {
        internal Entity Id, Road; // Road = actual owning edge, never a nearby spatial edge.
        internal PathNode Start, Mid, End;
        internal Bezier4x3 Curve;
        internal float Length, DeltaStart, DeltaEnd;
        internal bool BothWays, EdgeAccess;
    }
    internal sealed class CaptureData
    {
        internal readonly List<RawLane> Lanes = new List<RawLane>();
        internal readonly List<HomeRow> Homes = new List<HomeRow>();
        
    }

    // Copy only value data on Unity's thread in bounded chunks.
    // The worker below never accesses the EntityManager/native buffers.
    internal sealed class NetworkCapture : IDisposable
    {
        private readonly EntityManager em;
        private NativeArray<Entity> edges, nodes, homes;
        private readonly HashSet<Entity> seen = new HashSet<Entity>();
        private int edgeIndex, nodeIndex, homeIndex;
        internal CaptureData Data { get; } = new CaptureData();
        private bool disposed;
        internal NetworkCapture(EntityManager em, EntityQuery edgeQuery, EntityQuery nodeQuery, EntityQuery homeQuery)
        {
            this.em = em;
            try
            {
                edges = edgeQuery.ToEntityArray(Allocator.Persistent);
                nodes = nodeQuery.ToEntityArray(Allocator.Persistent);
                homes = homeQuery.ToEntityArray(Allocator.Persistent);
            }
            catch { Dispose(); throw; }
        }
        private bool Live(Entity e) => e != Entity.Null && em.Exists(e) &&
            !em.HasComponent<Temp>(e) && !em.HasComponent<Deleted>(e);
        internal bool Advance()
        {
            var clock = Stopwatch.StartNew();
            int count=0;
            while (edgeIndex < edges.Length || nodeIndex < nodes.Length || homeIndex < homes.Length)
            {
                if (edgeIndex < edges.Length) ReadOwner(edges[edgeIndex++],true);
                else if (nodeIndex < nodes.Length) ReadOwner(nodes[nodeIndex++],false);
                else ReadHome(homes[homeIndex++]);
                if (++count >= 512 || clock.ElapsedMilliseconds >= 4) return false;
            }
            return true;
        }
        private void ReadOwner(Entity owner, bool isRoad)
        {
            if (!Live(owner) || !em.HasBuffer<SubLane>(owner)) return;
            foreach (var sub in em.GetBuffer<SubLane>(owner,true))
            {
                Entity e = sub.m_SubLane;
                if ((sub.m_PathMethods & PathMethod.Road)==0 || !Live(e) || !seen.Add(e) ||
                    !em.HasComponent<CarLane>(e) || !em.HasComponent<Lane>(e) || !em.HasComponent<Curve>(e)) continue;
                var car=em.GetComponentData<CarLane>(e);
                // Public-transport-only / banned / access-restricted / non-road lanes do not
                // count as general household car routes. Other cost/vehicle-specific rules
                // are deliberately not equated with the game's complete vehicle pathfinder.
                if ((car.m_Flags & (CarLaneFlags.PublicOnly|CarLaneFlags.Forbidden|CarLaneFlags.Runway))!=0 ||
                    car.m_AccessRestriction != Entity.Null) continue;
                var lane=em.GetComponentData<Lane>(e);
                var curve=em.GetComponentData<Curve>(e);
                if (!math.isfinite(curve.m_Length) || curve.m_Length < 0 ||
                    lane.m_StartNode.GetOwnerIndex() <= 0 || lane.m_EndNode.GetOwnerIndex() <= 0 ||
                    lane.m_StartNode.Equals(lane.m_EndNode)) continue;
                var item=new RawLane { Id=e,Road=isRoad?owner:Entity.Null,Start=lane.m_StartNode,
                    Mid=lane.m_MiddleNode,End=lane.m_EndNode,Curve=curve.m_Bezier,Length=curve.m_Length,
                    BothWays=(car.m_Flags & CarLaneFlags.Twoway)!=0 };
                if (isRoad && em.HasComponent<EdgeLane>(e))
                {
                    var delta=em.GetComponentData<EdgeLane>(e).m_EdgeDelta;
                    if (math.all(math.isfinite(delta)) && math.abs(delta.y-delta.x)>.00001f)
                    { item.EdgeAccess=true; item.DeltaStart=delta.x; item.DeltaEnd=delta.y; }
                }
                Data.Lanes.Add(item);
            }
        }
        private void ReadHome(Entity e)
        {
            if (!Live(e) || !em.HasComponent<Building>(e) || !em.HasComponent<Transform>(e) ||
                em.HasComponent<Owner>(e)) return;
            var b=em.GetComponentData<Building>(e);
            float height=9;
            if (em.HasComponent<PrefabRef>(e))
            {
                var prefab=em.GetComponentData<PrefabRef>(e).m_Prefab;
                if (Live(prefab) && em.HasComponent<ObjectGeometryData>(prefab))
                    height=math.clamp(em.GetComponentData<ObjectGeometryData>(prefab).m_Bounds.max.y+3f,6f,500f);
            }
            Data.Homes.Add(new HomeRow {Entity=e,Road=b.m_RoadEdge,RoadPosition=b.m_CurvePosition,
                Position=em.GetComponentData<Transform>(e).m_Position,MarkerHeight=height});
        }
        public void Dispose()
        {
            if (disposed) return; disposed=true;
            if (edges.IsCreated) edges.Dispose();
            if (nodes.IsCreated) nodes.Dispose();
            if (homes.IsCreated) homes.Dispose();
        }
    }

    internal sealed class LaneNetwork
    {
        private sealed class Slice
        {
            internal float Start, End;
            internal double OffsetStart, OffsetEnd;
            internal int Forward, Reverse = -1;
        }
        private sealed class LaneRoad
        {
            internal RawLane Raw;
            internal double[] Cumulative;
            internal List<Slice> Slices = new List<Slice>();
        }
        private readonly DirectedNetwork graph;
        private readonly Dictionary<Entity, List<LaneRoad>> streets;
        internal int ArcCount => graph.ArcCount;
        internal int RoadCount => streets.Count;

        private LaneNetwork(DirectedNetwork graph, Dictionary<Entity,List<LaneRoad>> streets)
        { this.graph=graph;this.streets=streets; }

        private static float3 Point(Bezier4x3 curve,float t)
        {
            float u=1f-t;
            return u*u*u*curve.a + 3*u*u*t*curve.b + 3*u*t*t*curve.c + t*t*t*curve.d;
        }
        private static double[] ChordTable(RawLane lane)
        {
            const int N=24;
            var lengths=new double[N+1];var previous=Point(lane.Curve,0);
            for(int i=1;i<=N;i++)
            {
                var current=Point(lane.Curve,i/(float)N);
                lengths[i]=lengths[i-1]+math.distance(previous,current);
                previous=current;
            }
            // Preserve the game's full curve length, subdividing by the sampled arc-length ratio.
            if (lengths[N]>0 && lane.Length>=0)
            {
                double ratio=lane.Length/lengths[N];
                for(int i=1;i<=N;i++) lengths[i]*=ratio;
            }
            return lengths;
        }
        private static double DistanceAt(double[] lengths,float t)
        {
            double u=Math.Max(0d,Math.Min(1d,t))*(lengths.Length-1);
            int a=(int)u; if(a==lengths.Length-1) return lengths[a];
            return lengths[a]+(lengths[a+1]-lengths[a])*(u-a);
        }
        internal static LaneNetwork Build(CaptureData snapshot,CancellationToken token)
        {
            var nodes=new Dictionary<PathNode,int>();
            int NodeId(PathNode node)
            {
                if (!nodes.TryGetValue(node,out var n)) nodes[node]=n=nodes.Count;
                return n;
            }
            var arcs=new List<Arc>();
            var roadAccess=new Dictionary<Entity,List<LaneRoad>>();
            var endpointGroups=new Dictionary<PathNode,HashSet<PathNode>>();
            void AddEndpoint(PathNode node)
            {
                var key=node.StripCurvePos();
                if(!endpointGroups.TryGetValue(key,out var set)) endpointGroups[key]=set=new HashSet<PathNode>();
                set.Add(node);
            }
            foreach(var lane in snapshot.Lanes)
            { token.ThrowIfCancellationRequested(); AddEndpoint(lane.Start);AddEndpoint(lane.End); }
            foreach(var lane in snapshot.Lanes)
            {
                token.ThrowIfCancellationRequested();
                var row=new LaneRoad{Raw=lane,Cumulative=ChordTable(lane)};
                var cuts=new List<(float t,PathNode node)> {(0,lane.Start),(1,lane.End)};
                // Connection lanes can reference a point on a road lane's middle identifier.
                // Split only on exact PathNode lane keys, never by coordinate proximity.
                if(lane.Mid.GetOwnerIndex()>0 && endpointGroups.TryGetValue(lane.Mid.StripCurvePos(),out var refs))
                    foreach(var n in refs)
                        if(!n.Equals(lane.Start) && !n.Equals(lane.End))
                            cuts.Add((n.GetCurvePos(),n));
                cuts.Sort((a,b)=>a.t.CompareTo(b.t));
                for(int i=1;i<cuts.Count;i++)
                {
                    var prev=cuts[i-1]; var cur=cuts[i];
                    int from=NodeId(prev.node),to=NodeId(cur.node);
                    double a=DistanceAt(row.Cumulative,prev.t),b=DistanceAt(row.Cumulative,cur.t);
                    double length=Math.Max(0,b-a);
                    var piece=new Slice{Start=prev.t,End=cur.t,OffsetStart=a,OffsetEnd=b,Forward=arcs.Count};
                    arcs.Add(new Arc(from,to,length));
                    if(lane.BothWays || cur.t==prev.t)
                    { piece.Reverse=arcs.Count;arcs.Add(new Arc(to,from,length)); }
                    row.Slices.Add(piece);
                }
                if(lane.EdgeAccess && lane.Road!=Entity.Null)
                {
                    if(!roadAccess.TryGetValue(lane.Road,out var list))roadAccess[lane.Road]=list=new List<LaneRoad>();
                    list.Add(row);
                }
            }
            return new LaneNetwork(new DirectedNetwork(nodes.Count,arcs),roadAccess);
        }
        private List<Access> Accesses(Entity road,float roadT)
        {
            var access=new List<Access>();
            if(road==Entity.Null||!math.isfinite(roadT)||roadT<0||roadT>1||
                !streets.TryGetValue(road,out var lanes))return access;
            foreach(var lane in lanes)
            {
                var raw=lane.Raw;
                float t=(roadT-raw.DeltaStart)/(raw.DeltaEnd-raw.DeltaStart);
                if(t<-.0001f||t>1.0001f)continue;
                t=math.clamp(t,0,1);
                var distance=DistanceAt(lane.Cumulative,t);
                foreach(var piece in lane.Slices)
                {
                    if(t<piece.Start-.00001f||t>piece.End+.00001f)continue;
                    double offset=Math.Min(piece.OffsetEnd-piece.OffsetStart,Math.Max(0d,distance-piece.OffsetStart));
                    access.Add(new Access(piece.Forward,offset));
                    if(piece.Reverse>=0)access.Add(new Access(piece.Reverse,piece.OffsetEnd-piece.OffsetStart-offset));
                }
            }
            return access;
        }
        // Assign each observed unassigned seeker to exactly one nearest school,
        // independent of current capacity. Caller supplies one exact school tier.
        // Missing access is unknown, not proof of an unreachable household.
        internal Dictionary<Entity,int> NearestDemand(CaptureData snapshot,
            IReadOnlyList<CoverageRequest.Site> schools, IReadOnlyDictionary<Entity,int> homes,
            int maxDistance,CancellationToken token,out int missingHomes,out int missingSchools,out int unreachable)
        {
            var counts=new Dictionary<Entity,int>();
            missingHomes=missingSchools=unreachable=0;
            var seeds=new List<DirectedNetwork.SchoolAccess>();
            for(int i=0;i<schools.Count;i++)
            {
                token.ThrowIfCancellationRequested();
                var a=Accesses(schools[i].Road,schools[i].Position);
                if(a.Count==0)missingSchools++;
                foreach(var access in a)seeds.Add(new DirectedNetwork.SchoolAccess(i,access));
            }
            if(missingSchools>0)return counts;
            var distances=graph.ToNearestSchools(seeds,maxDistance,token);
            var seen=new HashSet<Entity>();
            foreach(var home in snapshot.Homes)
            {
                token.ThrowIfCancellationRequested();
                if(!homes.TryGetValue(home.Entity,out int n)||n<=0||!seen.Add(home.Entity))continue;
                var a=Accesses(home.Road,home.RoadPosition);
                if(a.Count==0){missingHomes+=n;continue;}
                var nearest=distances.From(a);
                if(nearest.SchoolIndex<0){unreachable+=n;continue;}
                var school=schools[nearest.SchoolIndex].Entity;
                counts.TryGetValue(school,out int previous);counts[school]=previous+n;
            }
            foreach(var home in homes)
                if(!seen.Contains(home.Key)&&home.Value>0)missingHomes+=home.Value;
            return counts;
        }

        internal Dictionary<Entity,double> NearestWeightedDemand(CaptureData snapshot,
            IReadOnlyList<CoverageRequest.Site> schools, IReadOnlyDictionary<Entity,double> homes,
            int maxDistance,CancellationToken token,out double missingHomes,out int missingSchools,out double unreachable)
        {
            var counts=new Dictionary<Entity,double>();
            missingHomes=unreachable=0;missingSchools=0;
            var seeds=new List<DirectedNetwork.SchoolAccess>();
            for(int i=0;i<schools.Count;i++)
            {
                token.ThrowIfCancellationRequested();
                var a=Accesses(schools[i].Road,schools[i].Position);
                if(a.Count==0)missingSchools++;
                foreach(var access in a)seeds.Add(new DirectedNetwork.SchoolAccess(i,access));
            }
            if(missingSchools>0)return counts;
            var distances=graph.ToNearestSchools(seeds,maxDistance,token);
            var seen=new HashSet<Entity>();
            foreach(var home in snapshot.Homes)
            {
                token.ThrowIfCancellationRequested();
                if(!homes.TryGetValue(home.Entity,out double n)||n<=0||!seen.Add(home.Entity))continue;
                var a=Accesses(home.Road,home.RoadPosition);
                if(a.Count==0){missingHomes+=n;continue;}
                var nearest=distances.From(a);
                if(nearest.SchoolIndex<0){unreachable+=n;continue;}
                var school=schools[nearest.SchoolIndex].Entity;
                counts.TryGetValue(school,out double previous);counts[school]=previous+n;
            }
            foreach(var home in homes)
                if(!seen.Contains(home.Key)&&home.Value>0)missingHomes+=home.Value;
            return counts;
        }

        // Build only demand-bearing home pairs once; use both original prefab
        // capacities (stable planning) and current capacities (shortage preview).
        internal (CapacityAllocation.WeightedResult planned,CapacityAllocation.WeightedResult current,
            double missingHomes,int missingSchools) LocalCatchment(CaptureData snapshot,
            IReadOnlyList<CoverageRequest.Site> schools,int[] stableCapacities,
            IReadOnlyDictionary<Entity,double> homes,int maxDistance,CancellationToken token)
        {
            var unique=new HashSet<Entity>();
            var rows=new List<List<Access>>();
            var weights=new List<double>();
            double missingHomes=0;
            int missingSchools=0;
            foreach(var home in snapshot.Homes.OrderBy(h=>h.Entity.Index).ThenBy(h=>h.Entity.Version))
            {
                token.ThrowIfCancellationRequested();
                if(!homes.TryGetValue(home.Entity,out double weight)||weight<=0||!unique.Add(home.Entity))continue;
                var a=Accesses(home.Road,home.RoadPosition);
                if(a.Count==0){missingHomes+=weight;continue;}
                rows.Add(a);weights.Add(weight);
            }
            foreach(var home in homes)if(!unique.Contains(home.Key)&&home.Value>0)missingHomes+=home.Value;
            var pairs=new List<CapacityAllocation.Pair>();
            for(int j=0;j<schools.Count;j++)
            {
                token.ThrowIfCancellationRequested();
                var a=Accesses(schools[j].Road,schools[j].Position);
                if(a.Count==0){missingSchools++;continue;}
                var distances=graph.ToSchools(a,token);
                for(int i=0;i<rows.Count;i++)
                {
                    if((i&255)==0)token.ThrowIfCancellationRequested();
                    double d=distances.From(rows[i]);
                    if(d<maxDistance)pairs.Add(new CapacityAllocation.Pair(i,j,d));
                }
            }
            if(missingSchools>0)return (null,null,missingHomes,missingSchools);
            var demand=weights.ToArray();
            return (CapacityAllocation.AllocateWeighted(demand,stableCapacities,pairs,token,maxDistance),
                CapacityAllocation.AllocateWeighted(demand,schools.Select(s=>s.Capacity).ToArray(),pairs,token,maxDistance),
                missingHomes,0);
        }

        internal CoverageResult Solve(CaptureData snapshot,CoverageRequest request,CancellationToken token,DemandSnapshot demand=null)
        {
            var answer=new CoverageResult{TotalSchools=request.Total,EligibleSchools=request.Schools.Count,UnknownSchools=request.Unknown,
                Homes=snapshot.Homes, MissingDemand=demand?.Missing??0, MaxDistance=request.MaxDistance};
            int n=snapshot.Homes.Count;
            answer.AccessRows=new List<Access>[n];
            answer.BaseFill=new float[n];answer.Known=new bool[n];answer.UnreachableRows=new bool[n];
            for(int i=0;i<n;i++)
            {
                token.ThrowIfCancellationRequested();
                var h=snapshot.Homes[i];answer.AccessRows[i]=Accesses(h.Road,h.RoadPosition);
                if(answer.AccessRows[i].Count==0)answer.MissingHomeAccess++;
            }
            if(request.Total==0)answer.State=CoverageState.NoSchools;
            else if(request.Schools.Count==0)answer.State=request.Unknown>0?CoverageState.MissingData:CoverageState.AllExcluded;
            else if(ArcCount==0||RoadCount==0)answer.State=CoverageState.Unsupported;
            else
            {
                var seeds=new List<Access>();
                foreach(var s in request.Schools)
                {
                    var a=Accesses(s.Road,s.Position);
                    if(a.Count==0)answer.MissingSchoolAccess++;
                    else seeds.AddRange(a);
                }
                if(seeds.Count==0)answer.State=CoverageState.MissingData;
                else
                {
                    var distance=graph.ToSchools(seeds,token);
                    answer.State=(answer.UnknownSchools+answer.MissingSchoolAccess)>0?CoverageState.MissingData:CoverageState.Ready;
                    for(int i=0;i<n;i++)
                    {
                        token.ThrowIfCancellationRequested();
                        var a=answer.AccessRows[i];
                        if(a.Count==0)continue;
                        double d=distance.From(a);
                        answer.Known[i]=true;answer.BaseFill[i]=SchoolPolicy.CoverageFill(d,request.MaxDistance);
                        answer.UnreachableRows[i]=double.IsPositiveInfinity(d);
                        if(answer.UnreachableRows[i])answer.Unreachable++;
                    }
                }
            }
            if(answer.State==CoverageState.NoSchools||answer.State==CoverageState.AllExcluded)
                for(int i=0;i<n;i++)answer.Known[i]=true;
            // Capacity shortage is a separate nearest-first simulation, based on actual
            // enrolled pupils in this tier. Full existing schools still serve students,
            // so include their FULL effective capacity, independent of distance exclusion.
            if(demand!=null&&request.CapacityComplete&&ArcCount>0&&RoadCount>0)
            {
                var homeDemand=new int[n];
                for(int i=0;i<n;i++)demand.Homes.TryGetValue(snapshot.Homes[i].Entity,out homeDemand[i]);
                var pairs=new List<CapacityAllocation.Pair>();
                var capacities=new int[request.CapacitySites.Count];
                bool complete=true;
                for(int j=0;j<request.CapacitySites.Count;j++)
                {
                    token.ThrowIfCancellationRequested();
                    var site=request.CapacitySites[j];capacities[j]=site.Capacity;
                    var a=Accesses(site.Road,site.Position);
                    if(a.Count==0){complete=false;break;}
                    var distances=graph.ToSchools(a,token);
                    for(int i=0;i<n;i++)
                    {
                        if((i&255)==0)token.ThrowIfCancellationRequested();
                        if(homeDemand[i]<=0||answer.AccessRows[i].Count==0)continue;
                        var d=distances.From(answer.AccessRows[i]);
                        if(d<request.MaxDistance)pairs.Add(new CapacityAllocation.Pair(i,j,d));
                    }
                }
                if(complete)
                {
                    answer.Demand=homeDemand;answer.Capacities=capacities;answer.CapacityPairs=pairs;
                    answer.BaselineShortage=CapacityAllocation.Shortages(homeDemand,capacities,pairs,token,request.MaxDistance);
                }
            }
            answer.Bars.AddRange(BuildBars(answer,null,answer.BaselineShortage));
            return answer;
        }
        private static List<CoverageBar> BuildBars(CoverageResult baseline,float[] forecast,bool[] shortage)
        {
            var bars=new List<CoverageBar>();
            for(int i=0;i<baseline.Homes.Count;i++)
            {
                if(!baseline.Known[i])continue;
                var fill=baseline.BaseFill[i];
                bars.Add(new CoverageBar(baseline.Homes[i],fill,baseline.UnreachableRows[i],
                    forecast==null?fill:forecast[i],shortage!=null&&shortage[i]));
            }
            return bars;
        }
        // Only one additional source is evaluated per preview. The expensive network
        // and all existing school-to-home pairs remain immutable and reusable.
        internal List<CoverageBar> Forecast(CoverageResult baseline,PreviewSite site,CancellationToken token)
        {
            var seeds=Accesses(site.Road,site.Position);
            if(seeds.Count==0||baseline.AccessRows==null)return null;
            var distance=graph.ToSchools(seeds,token);
            int n=baseline.Homes.Count;
            var forecast=new float[n];
            var pairs=baseline.CapacityPairs!=null?new List<CapacityAllocation.Pair>(baseline.CapacityPairs):null;
            for(int i=0;i<n;i++)
            {
                if((i&255)==0)token.ThrowIfCancellationRequested();
                double d=distance.From(baseline.AccessRows[i]);
                forecast[i]=Math.Max(baseline.BaseFill[i],SchoolPolicy.CoverageFill(d,baseline.MaxDistance));
                if(pairs!=null&&baseline.Demand[i]>0&&d<baseline.MaxDistance)
                    pairs.Add(new CapacityAllocation.Pair(i,baseline.Capacities.Length,d));
            }
            bool[] shortage=null;
            if(pairs!=null)
            {
                var caps=new int[baseline.Capacities.Length+1];
                Array.Copy(baseline.Capacities,caps,baseline.Capacities.Length);
                caps[caps.Length-1]=site.Capacity;
                shortage=CapacityAllocation.Shortages(baseline.Demand,caps,pairs,token,baseline.MaxDistance);
            }
            return BuildBars(baseline,forecast,shortage);
        }
    }
    internal sealed class CoverageRequest
    {
        internal readonly struct Site
        {
            internal readonly Entity Entity,Road; internal readonly float Position; internal readonly int Capacity;
            internal Site(Entity entity,Entity road,float position,int capacity=0){Entity=entity;Road=road;Position=position;Capacity=capacity;}
        }
        internal int Total,Unknown,MaxDistance;
        internal SchoolTier Tier;
        internal readonly List<Site> Schools=new List<Site>();
        internal readonly List<Site> CapacitySites=new List<Site>();
        internal bool CapacityComplete=true;
        internal static CoverageRequest Make(IEnumerable<SchoolRow> rows,SchoolTier tier,int limit,int? maxDistance=null)
        {
            var r=new CoverageRequest{Tier=tier,MaxDistance=SchoolPolicy.ClampRoadDistance(maxDistance??SchoolPolicy.DefaultRoadDistance(tier))};
            foreach(var row in rows)
            {
                if(row.Tier!=tier)continue;r.Total++;
                if(row.Capacity.HasValue&&row.Capacity.Value>=0)
                    r.CapacitySites.Add(new Site(row.Entity,row.Road,row.RoadPosition,row.Capacity.Value));
                else r.CapacityComplete=false;
                if(SchoolPolicy.UsesThreshold(tier)&&(!row.Students.HasValue||!row.Capacity.HasValue)){r.Unknown++;continue;}
                if(SchoolPolicy.Included(tier,row.Students,row.Capacity,limit))r.Schools.Add(new Site(row.Entity,row.Road,row.RoadPosition));
            }
            r.Schools.Sort((a,b)=>a.Entity.Index.CompareTo(b.Entity.Index));
            r.CapacitySites.Sort((a,b)=>a.Entity.Index.CompareTo(b.Entity.Index));
            return r;
        }
        internal bool Same(CoverageRequest other)
        {
            if(other==null||Tier!=other.Tier||MaxDistance!=other.MaxDistance||Total!=other.Total||Unknown!=other.Unknown||Schools.Count!=other.Schools.Count||
                CapacityComplete!=other.CapacityComplete||CapacitySites.Count!=other.CapacitySites.Count)return false;
            for(int i=0;i<CapacitySites.Count;i++)
            {
                var a=CapacitySites[i];var b=other.CapacitySites[i];
                if(a.Entity!=b.Entity||a.Road!=b.Road||a.Position!=b.Position||a.Capacity!=b.Capacity)return false;
            }
            for(int i=0;i<Schools.Count;i++)
            {
                var a=Schools[i];var b=other.Schools[i];
                if(a.Entity!=b.Entity||a.Road!=b.Road||a.Position!=b.Position)return false;
            }
            return true;
        }
    }
    internal sealed class CoverageResult
    {
        internal CoverageState State;
        internal int TotalSchools,EligibleSchools,UnknownSchools,MissingSchoolAccess,MissingHomeAccess,Unreachable;
        internal readonly List<CoverageBar> Bars=new List<CoverageBar>();
        internal IReadOnlyList<HomeRow> Homes=Array.Empty<HomeRow>();
        internal List<Access>[] AccessRows;
        internal float[] BaseFill;
        internal bool[] Known,UnreachableRows,BaselineShortage;
        internal int[] Demand,Capacities;
        internal List<CapacityAllocation.Pair> CapacityPairs;
        internal int MissingDemand,MaxDistance;
        internal bool CapacityReady=>BaselineShortage!=null;
    }

    // Poll network topology in bounded snapshots only during placement, not on each cursor move.
    // Candidate changes cancel old solve work. Only immutable managed snapshots reach the worker.
    internal sealed class CoverageController : IDisposable
    {
        private readonly EntityManager em;
        private readonly EntityQuery edges,nodes,homes;
        private NetworkCapture capture;
        private CaptureData snapshot;
        private LaneNetwork network;
        private CoverageRequest request;
        private DemandSnapshot currentDemand;
        private Task<List<CoverageBar>> previewTask;
        private CancellationTokenSource previewCancellation;
        private PreviewSite? taskSite,completedSite;
        private double nextPreview,nextPreviewLog;
        private List<CoverageBar> previewBars;
        internal int PreviewStatus {get;private set;} // 0 no road, 1 calculating, 2 ready, 3 unresolved road
        internal IReadOnlyList<CoverageBar> DisplayBars=>previewBars!=null?(IReadOnlyList<CoverageBar>)previewBars:
            Result!=null?(IReadOnlyList<CoverageBar>)Result.Bars:Array.Empty<CoverageBar>();
        private Task<(LaneNetwork network,CoverageResult result)> task;
        private CancellationTokenSource cancellation;
        private double nextCapture;
        internal CoverageResult Result {get;private set;}
        internal CoverageController(EntityManager em,EntityQuery edges,EntityQuery nodes,EntityQuery homes)
        {this.em=em;this.edges=edges;this.nodes=nodes;this.homes=homes;}
        internal CoverageState State=>Result?.State??CoverageState.Calculating;
        internal void Tick(double now,CoverageRequest desired,DemandSnapshot demand=null,PreviewSite? preview=null)
        {
            if(!desired.Same(request)||!ReferenceEquals(demand,currentDemand))
            {
                CancelTask();CancelPreview();request=desired;currentDemand=demand;Result=null;
            }
            if(capture==null&&(snapshot==null||now>=nextCapture))
            {
                capture=new NetworkCapture(em,edges,nodes,homes);
                nextCapture=now+8;
            }
            if(capture!=null&&capture.Advance())
            {
                var fresh=capture.Data;capture.Dispose();capture=null;nextCapture=now+8;
                bool sameLanes = snapshot != null && EquivalentLanes(snapshot,fresh);
                if(!sameLanes || !EquivalentHomes(snapshot,fresh))
                {
                    CancelTask();CancelPreview();snapshot=fresh;if(!sameLanes)network=null;Result=null;
                }
            }
            if(task!=null&&task.IsCompleted)
            {
                try
                {
                    var outcome=task.GetAwaiter().GetResult();
                    network=outcome.network;Result=outcome.result;
                    Mod.Log.Info($"AST coverage: {Result.State}, {Result.EligibleSchools}/{Result.TotalSchools} eligible, {network.ArcCount} arcs/{network.RoadCount} road owners, {Result.Bars.Count} homes, {Result.Unreachable} no route, {Result.MissingHomeAccess} unknown home access, {Result.MissingSchoolAccess} unknown school access.");
                }
                catch(OperationCanceledException){}
                catch(Exception e){Mod.Log.Error(e);Result=new CoverageResult{State=CoverageState.Unsupported};}
                task=null;cancellation?.Dispose();cancellation=null;
            }
            if(task==null&&snapshot!=null&&Result==null)
            {
                var snap=snapshot;var current=request;var cached=network;var students=currentDemand;
                cancellation=new CancellationTokenSource();var token=cancellation.Token;
                task=Task.Run(()=>
                {
                    var g=cached??LaneNetwork.Build(snap,token);
                    return (g,g.Solve(snap,current,token,students));
                },token);
            }
            TickPreview(now,preview);
        }
        private void TickPreview(double now,PreviewSite? preview)
        {
            if(!preview.HasValue)
            {
                CancelPreview();PreviewStatus=0;return;
            }
            if(Result==null||network==null){PreviewStatus=1;return;}
            if(!completedSite.Equals(preview)){previewBars=null;completedSite=null;}
            if(previewTask!=null&&previewTask.IsCompleted)
            {
                try
                {
                    var outcome=previewTask.GetAwaiter().GetResult();
                    if(taskSite.Equals(preview))
                    {
                        previewBars=outcome;completedSite=preview;
                        PreviewStatus=outcome!=null?2:3;
                        if(outcome!=null&&now>=nextPreviewLog){Mod.Log.Info($"AST placement forecast: {outcome.Count(b=>b.Forecast>b.Fill)} improved homes, {outcome.Count(b=>b.Shortage)} shortage homes.");nextPreviewLog=now+2;}
                    }
                }
                catch(OperationCanceledException){}
                catch(Exception ex){Mod.Log.Error(ex);completedSite=preview;PreviewStatus=3;}
                previewTask=null;previewCancellation?.Dispose();previewCancellation=null;taskSite=null;
            }
            if(completedSite.Equals(preview)){PreviewStatus=previewBars!=null?2:3;return;}
            PreviewStatus=1;
            if(previewTask==null&&now>=nextPreview)
            {
                var g=network;var baseline=Result;var site=preview.Value;
                taskSite=preview;nextPreview=now+.16;
                previewCancellation=new CancellationTokenSource();var token=previewCancellation.Token;
                previewTask=Task.Run(()=>g.Forecast(baseline,site,token),token);
            }
        }
        private void CancelPreview()
        {
            previewBars=null;completedSite=null;taskSite=null;nextPreview=0;PreviewStatus=0;
            if(previewTask==null)return;
            previewCancellation.Cancel();
            var old=previewCancellation;
            previewTask.ContinueWith(t=>{_ = t.Exception;old.Dispose();},TaskScheduler.Default);
            previewTask=null;previewCancellation=null;
        }
        // Exact comparisons of value snapshots (order independent) before invalidation.
        internal static bool EquivalentLanes(CaptureData a,CaptureData b)
        {
            if(a.Lanes.Count!=b.Lanes.Count)return false;
            // Queries generally return stable order; if not, rebuilding is safe.
            for(int i=0;i<a.Lanes.Count;i++)
            {
                var x=a.Lanes[i];var y=b.Lanes[i];
                if(x.Id!=y.Id||x.Road!=y.Road||!x.Start.Equals(y.Start)||!x.Mid.Equals(y.Mid)||!x.End.Equals(y.End)||
                    x.Length!=y.Length||x.BothWays!=y.BothWays||x.EdgeAccess!=y.EdgeAccess||x.DeltaStart!=y.DeltaStart||x.DeltaEnd!=y.DeltaEnd||
                    !x.Curve.a.Equals(y.Curve.a)||!x.Curve.b.Equals(y.Curve.b)||!x.Curve.c.Equals(y.Curve.c)||!x.Curve.d.Equals(y.Curve.d))return false;
            }
            return true;
        }
        private static bool EquivalentHomes(CaptureData a, CaptureData b)
        {
            if(a==null||a.Homes.Count!=b.Homes.Count)return false;
            for(int i=0;i<a.Homes.Count;i++)
            {
                var x=a.Homes[i];var y=b.Homes[i];
                if(x.Entity!=y.Entity||x.Road!=y.Road||x.RoadPosition!=y.RoadPosition||x.MarkerHeight!=y.MarkerHeight||!x.Position.Equals(y.Position))return false;
            }
            return true;
        }
        private void CancelTask()
        {
            if(task==null)return;
            cancellation.Cancel();
            // Observe any abandoned task fault and dispose its token after exit.
            var old=cancellation;
            task.ContinueWith(t=>{_ = t.Exception;old.Dispose();},TaskScheduler.Default);
            task=null;cancellation=null;
        }
        internal void Stop()
        {
            CancelTask();CancelPreview();capture?.Dispose();capture=null;
            network=null;snapshot=null;request=null;currentDemand=null;Result=null;nextCapture=0;
        }
        public void Dispose()=>Stop();
    }
}
