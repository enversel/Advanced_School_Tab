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
        internal readonly float Fill;
        internal readonly bool Unreachable;
        internal CoverageBar(HomeRow home, float fill, bool unreachable=false)
        {
            Entity=home.Entity;Position=home.Position+new float3(0,home.MarkerHeight,0);
            Fill=fill;Unreachable=unreachable;
        }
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
        internal CoverageResult Solve(CaptureData snapshot,CoverageRequest request,CancellationToken token)
        {
            var answer=new CoverageResult{TotalSchools=request.Total,EligibleSchools=request.Schools.Count,UnknownSchools=request.Unknown};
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
                if(seeds.Count==0){answer.State=CoverageState.MissingData;return answer;}
                var distance=graph.ToSchools(seeds,token);
                answer.State=(answer.UnknownSchools+answer.MissingSchoolAccess)>0?CoverageState.MissingData:CoverageState.Ready;
                foreach(var home in snapshot.Homes)
                {
                    token.ThrowIfCancellationRequested();
                    var a=Accesses(home.Road,home.RoadPosition);
                    if(a.Count==0){answer.MissingHomeAccess++;continue;}
                    double d=distance.From(a);bool noPath=double.IsPositiveInfinity(d);
                    if(noPath)answer.Unreachable++;
                    answer.Bars.Add(new CoverageBar(home,SchoolPolicy.CoverageFill(d),noPath));
                }
                return answer;
            }
            // When there genuinely are no matching/eligible schools, show all
            // homes empty. Do not present missing/unsupported data as a computed distance.
            if(answer.State==CoverageState.NoSchools||answer.State==CoverageState.AllExcluded)
                foreach(var home in snapshot.Homes)
                {token.ThrowIfCancellationRequested();answer.Bars.Add(new CoverageBar(home,0f));}
            return answer;
        }
    }
    internal sealed class CoverageRequest
    {
        internal readonly struct Site
        {
            internal readonly Entity Entity,Road; internal readonly float Position;
            internal Site(Entity entity,Entity road,float position){Entity=entity;Road=road;Position=position;}
        }
        internal int Total,Unknown;
        internal SchoolTier Tier;
        internal readonly List<Site> Schools=new List<Site>();
        internal static CoverageRequest Make(IEnumerable<SchoolRow> rows,SchoolTier tier,int limit)
        {
            var r=new CoverageRequest{Tier=tier};
            foreach(var row in rows)
            {
                if(row.Tier!=tier)continue;r.Total++;
                if(SchoolPolicy.UsesThreshold(tier)&&(!row.Students.HasValue||!row.Capacity.HasValue)){r.Unknown++;continue;}
                if(SchoolPolicy.Included(tier,row.Students,row.Capacity,limit))r.Schools.Add(new Site(row.Entity,row.Road,row.RoadPosition));
            }
            r.Schools.Sort((a,b)=>a.Entity.Index.CompareTo(b.Entity.Index));
            return r;
        }
        internal bool Same(CoverageRequest other)
        {
            if(other==null||Tier!=other.Tier||Total!=other.Total||Unknown!=other.Unknown||Schools.Count!=other.Schools.Count)return false;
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
        private Task<(LaneNetwork network,CoverageResult result)> task;
        private CancellationTokenSource cancellation;
        private double nextCapture;
        internal CoverageResult Result {get;private set;}
        internal CoverageController(EntityManager em,EntityQuery edges,EntityQuery nodes,EntityQuery homes)
        {this.em=em;this.edges=edges;this.nodes=nodes;this.homes=homes;}
        internal CoverageState State=>Result?.State??CoverageState.Calculating;
        internal void Tick(double now,CoverageRequest desired)
        {
            if(!desired.Same(request))
            {
                CancelTask();request=desired;Result=null;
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
                    CancelTask();snapshot=fresh;if(!sameLanes)network=null;Result=null;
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
                var snap=snapshot;var current=request;var cached=network;
                cancellation=new CancellationTokenSource();var token=cancellation.Token;
                task=Task.Run(()=>
                {
                    var g=cached??LaneNetwork.Build(snap,token);
                    return (g,g.Solve(snap,current,token));
                },token);
            }
        }
        // Exact comparisons of value snapshots (order independent) before invalidation.
        private static bool EquivalentLanes(CaptureData a,CaptureData b)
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
            CancelTask();capture?.Dispose();capture=null;
            network=null;snapshot=null;request=null;Result=null;nextCapture=0;
        }
        public void Dispose()=>Stop();
    }
}
