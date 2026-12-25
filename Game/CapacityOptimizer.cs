using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Buildings;
using Game.Citizens;
using Game.Common;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using AdvancedSchoolTab.Core;
using CitizenStudent = Game.Citizens.Student;
using PropertyRenter = Game.Buildings.PropertyRenter;

namespace AdvancedSchoolTab
{
    /// <summary>
    /// A read-only observation of real, outstanding school seekers and a deterministic
    /// nearest-school recommendation. No citizen, school, or game capacity is written.
    /// Existing enrolled pupils remain assigned; only additional demand is allocated.
    /// </summary>
    internal sealed class CapacityOptimizer : IDisposable
    {
        // Observe at least a native application cycle before permitting decreases.
        // Retain failed/unresolved searches for a bounded simulation-frame window,
        // rather than expiring evidence as wall-clock time passes in a paused game.
        internal const uint WarmupFrames = 8192, RetainFrames = 20000;
        private const int MaxSightings = 200000;
        private readonly EntityManager em;
        private readonly EntityQuery edges, nodes, homes, seekers;
        private readonly Dictionary<Entity,Sighting> sightings = new Dictionary<Entity,Sighting>();
        private NativeArray<Entity> scan;
        private int scanIndex, aggregateIndex, scanUnknown, completedScans;
        private bool observing, aggregating, overflow;
        private Entity[] aggregateKeys;
        private DemandData buildingDemand, demand;
        private uint? firstFrame;
        private double nextObservation;
        private bool showing, faulted;
        private NetworkCapture capture;
        private CaptureData networkSnapshot;
        private LaneNetwork network;
        private List<Site> sites;
        private int[] distances;
        private Task<Outcome> task;
        private CancellationTokenSource cancellation;
        private Outcome outcome;
        private double nextCapture, nextSolve, nextSchoolPoll, nextLog;
        private string lastLogState;
        private static readonly IReadOnlyDictionary<Entity,int> Empty = new Dictionary<Entity,int>();

        internal string Status { get; private set; } = "unavailable";
        internal bool Ready => Status == "ready";
        // Mature observation with some unavailable school estimates: optimize only
        // the provably usable subset, never assume the missing data is zero.
        internal bool CanApplyBulk => (Ready || (Status=="partial"&&outcome?.Basis?.Complete==true))&&Recommended.Count>0;
        internal IReadOnlyDictionary<Entity,int> Recommended => outcome?.Recommendations ?? Empty;
        internal int Expected => demand?.Total ?? 0;

        internal CapacityOptimizer(EntityManager em, EntityQuery edges, EntityQuery nodes,
            EntityQuery homes, EntityQuery seekers)
        {this.em=em;this.edges=edges;this.nodes=nodes;this.homes=homes;this.seekers=seekers;}

        private sealed class Sighting
        {
            internal SchoolTier Tier;
            internal Entity Home;
            internal uint? LastFrame;
            internal int LastScan;
        }

        private sealed class DemandData
        {
            internal readonly Dictionary<Entity,int>[] Homes = new Dictionary<Entity,int>[5];
            internal readonly int[] UnknownHomes=new int[5];
            internal int UnknownTier,Total;
            internal bool Complete;
            internal DemandData()
            {for(int i=1;i<=4;i++)Homes[i]=new Dictionary<Entity,int>();}
            internal void Add(SchoolTier tier,Entity home)
            {
                int i=(int)tier;
                Total++;
                if(home==Entity.Null){UnknownHomes[i]++;return;}
                Homes[i].TryGetValue(home,out int n);Homes[i][home]=n+1;
            }
        }
        private readonly struct Site
        {
            internal readonly Entity Entity,Road;
            internal readonly SchoolTier Tier;
            internal readonly float Position;
            internal readonly int? Enrolled,Capacity;
            internal Site(SchoolRow row)
            {Entity=row.Entity;Road=row.Road;Tier=row.Tier;Position=row.RoadPosition;
                Enrolled=row.Students;Capacity=row.Capacity;}
        }

        private sealed class Outcome
        {
            internal readonly Dictionary<Entity,int> Recommendations=new Dictionary<Entity,int>();
            internal string State;
            internal int Unreachable,UnknownHomes,UnknownSchools,Skipped;
            internal LaneNetwork Graph;
            internal DemandData Basis;
        }

        private bool Valid(Entity e)=>e!=Entity.Null&&em.Exists(e)&&
            !em.HasComponent<Deleted>(e)&&!em.HasComponent<Temp>(e);

        private bool TryHome(Entity citizen,out Entity home)
        {
            home=Entity.Null;
            if(!em.HasComponent<HouseholdMember>(citizen))return false;
            var household=em.GetComponentData<HouseholdMember>(citizen).m_Household;
            if(!Valid(household)||!em.HasComponent<PropertyRenter>(household))return false;
            var property=em.GetComponentData<PropertyRenter>(household).m_Property;
            if(!Valid(property)||!em.HasComponent<ResidentialProperty>(property)||
                !em.HasComponent<Building>(property))return false;
            home=property;return true;
        }

        private void Observe(Entity citizen,uint? frame)
        {
            if(!Valid(citizen))return;
            if(em.HasComponent<CitizenStudent>(citizen)){sightings.Remove(citizen);return;}
            if(!em.HasComponent<HasSchoolSeeker>(citizen))return;
            var seeker=em.GetComponentData<HasSchoolSeeker>(citizen).m_Seeker;
            if(!Valid(seeker)||!em.HasComponent<SchoolSeeker>(seeker))
            {sightings.Remove(citizen);scanUnknown++;return;}
            var tier=SchoolPolicy.Tier(em.GetComponentData<SchoolSeeker>(seeker).m_Level);
            if(tier==SchoolTier.None){sightings.Remove(citizen);scanUnknown++;return;}
            if(!sightings.TryGetValue(citizen,out var sighting))
            {
                if(sightings.Count>=MaxSightings){overflow=true;return;}
                sightings[citizen]=sighting=new Sighting();
            }
            sighting.Tier=tier;sighting.LastFrame=frame;sighting.LastScan=completedScans;
            TryHome(citizen,out sighting.Home);
        }

        private bool Recent(Sighting sighting,uint? frame)
            => sighting.LastScan==completedScans || (frame.HasValue&&sighting.LastFrame.HasValue&&
                unchecked(frame.Value-sighting.LastFrame.Value)<=RetainFrames);

        private void Aggregate(Entity citizen,uint? frame)
        {
            if(!sightings.TryGetValue(citizen,out var sighting))return;
            // A known citizen is counted no more than once, under their latest tier.
            // Enrollment at any school supersedes the old observed unmet demand.
            if(!Valid(citizen)||em.HasComponent<CitizenStudent>(citizen)||!Recent(sighting,frame))
            {sightings.Remove(citizen);return;}
            // A residence can change during the observation window. Never keep a
            // stale address, and do not invent a location for homeless households.
            TryHome(citizen,out sighting.Home);
            buildingDemand.Add(sighting.Tier,sighting.Home);
        }

        private void TickObservation(double now,uint? frame)
        {
            if(!observing&&now>=nextObservation)
            {
                if(!firstFrame.HasValue&&frame.HasValue)firstFrame=frame;
                scan=seekers.ToEntityArray(Allocator.Persistent);
                observing=true;aggregating=false;scanIndex=aggregateIndex=scanUnknown=0;overflow=false;
            }
            if(!observing)return;
            var clock=Stopwatch.StartNew();int count=0;
            if(!aggregating)
            {
                while(scanIndex<scan.Length)
                {
                    Observe(scan[scanIndex++],frame);
                    if(++count>=512||((count&31)==0&&clock.ElapsedMilliseconds>=3))return;
                }
                scan.Dispose();scan=default;aggregating=true;
                aggregateKeys=sightings.Keys.ToArray();
                buildingDemand=new DemandData();
            }
            while(aggregateIndex<aggregateKeys.Length)
            {
                Aggregate(aggregateKeys[aggregateIndex++],frame);
                if(++count>=512||((count&31)==0&&clock.ElapsedMilliseconds>=3))return;
            }
            completedScans++;
            buildingDemand.UnknownTier=scanUnknown;
            buildingDemand.Total+=scanUnknown;
            buildingDemand.Complete=!overflow&&frame.HasValue&&firstFrame.HasValue&&completedScans>=3&&
                unchecked(frame.Value-firstFrame.Value)>=WarmupFrames;
            demand=buildingDemand;buildingDemand=null;aggregateKeys=null;
            observing=aggregating=false;nextObservation=now+.8;
        }

        private static List<Site> MakeSites(IEnumerable<SchoolRow> rows)
            => rows.Where(row=>row!=null&&row.Tier!=SchoolTier.None)
                .Select(row=>new Site(row)).OrderBy(row=>row.Entity.Index).ThenBy(row=>row.Entity.Version).ToList();

        private static bool Compatible(List<Site> a,List<Site> b)
        {
            if(a==null||b==null||a.Count!=b.Count)return false;
            for(int i=0;i<a.Count;i++)
            {
                var x=a[i];var y=b[i];
                if(x.Entity!=y.Entity||x.Road!=y.Road||x.Position!=y.Position||x.Tier!=y.Tier||
                    x.Capacity!=y.Capacity||x.Enrolled.HasValue!=y.Enrolled.HasValue)return false;
            }
            return true;
        }

        private static Outcome Solve(CaptureData snap,LaneNetwork cached,List<Site> schools,
            DemandData observed,int[] limits,CancellationToken token)
        {
            var result=new Outcome{Graph=cached??LaneNetwork.Build(snap,token),Basis=observed};
            if(result.Graph.ArcCount==0||result.Graph.RoadCount==0||schools.Count==0)
            {result.State="unavailable";return result;}
            bool partial=!observed.Complete||observed.UnknownTier!=0;
            result.UnknownHomes=observed.UnknownTier;
            for(int level=1;level<=4;level++)
            {
                token.ThrowIfCancellationRequested();
                var group=schools.Where(s=>(int)s.Tier==level).ToList();
                var demandHomes=observed.Homes[level];
                if(group.Count==0)
                {
                    // No such school to optimize: do not assign to a different level.
                    foreach(var home in demandHomes)result.Unreachable+=home.Value;
                    result.Unreachable+=observed.UnknownHomes[level];
                    continue;
                }
                if(group.Any(s=>!s.Capacity.HasValue||!s.Enrolled.HasValue||
                    s.Capacity.Value<0||s.Enrolled.Value<0))
                {partial=true;result.UnknownSchools+=group.Count;continue;}
                var routed=result.Graph.NearestDemand(snap,
                    group.Select(s=>new CoverageRequest.Site(s.Entity,s.Road,s.Position,s.Capacity.Value)).ToList(),
                    demandHomes,limits[level],token,
                    out int missingHomes,out int missingSchools,out int unreachable);
                result.UnknownSchools+=missingSchools;
                result.UnknownHomes+=missingHomes+observed.UnknownHomes[level];
                result.Unreachable+=unreachable;
                // One unknown school access can change the nearest allocation
                // throughout this tier. Missing homes also make reductions unsafe.
                // Do not offer misleading values for the affected tier.
                if(missingSchools>0||missingHomes>0||observed.UnknownHomes[level]>0)
                {partial=true;continue;}
                foreach(var school in group)
                {
                    routed.TryGetValue(school.Entity,out int additional);
                    bool completeWindow=observed.Complete&&observed.UnknownTier==0;
                    if(!CapacityOptimization.CanRecommend(school.Enrolled,school.Capacity,
                        additional,completeWindow,out int recommend))
                    {partial=true;result.Skipped++;continue;}
                    result.Recommendations[school.Entity]=recommend;
                }
            }
            result.State=partial?"partial":"ready";
            return result;
        }

        private static bool SameSafety(DemandData a,DemandData b)
            => a!=null&&b!=null&&a.Complete==b.Complete&&a.UnknownTier==b.UnknownTier&&
                a.UnknownHomes.SequenceEqual(b.UnknownHomes);

        /// <summary>Call on the game UI thread even outside Education; only build the road
        /// graph or publish recommendations while the education overview is active.</summary>
        internal void Tick(double now,bool show,IEnumerable<SchoolRow> rows,
            int elementaryDistance,int highDistance,int higherDistance,uint? simulationFrame=null)
        {
            if(faulted)return;
            try
            {
                TickObservation(now,simulationFrame);
                if(!show)
                {
                    if(showing)StopGraph();
                    showing=false;Status="unavailable";return;
                }
                showing=true;
                // Newly discovered unlocated demand must immediately revoke an
                // earlier complete recommendation instead of silently keeping it.
                if(outcome!=null&&!SameSafety(outcome.Basis,demand))Invalidate();
                if(now>=nextSchoolPoll||sites==null)
                {
                    nextSchoolPoll=now+.5;
                    var fresh=MakeSites(rows);
                    var freshLimits=new[]{0,SchoolPolicy.ClampRoadDistance(elementaryDistance),
                        SchoolPolicy.ClampRoadDistance(highDistance),SchoolPolicy.ClampRoadDistance(higherDistance),
                        SchoolPolicy.ClampRoadDistance(higherDistance)};
                    if(!Compatible(sites,fresh)||distances==null||!freshLimits.SequenceEqual(distances))
                        Invalidate();
                    sites=fresh;distances=freshLimits;
                    // A completed recommendation may never propose less than the
                    // latest observed enrolled count, even between solver refreshes.
                    if(outcome!=null&&sites.Any(s=>outcome.Recommendations.TryGetValue(s.Entity,out int value)&&
                        (!s.Enrolled.HasValue||value<s.Enrolled.Value)))Invalidate();
                }
                if(capture==null&&task==null&&(networkSnapshot==null||now>=nextCapture))
                {
                    outcome=null;Status="working";
                    capture=new NetworkCapture(em,edges,nodes,homes);
                }
                if(capture!=null)
                {
                    if(!capture.Advance())return;
                    var fresh=capture.Data;capture.Dispose();capture=null;nextCapture=now+12;
                    if(networkSnapshot==null||!CoverageController.EquivalentLanes(networkSnapshot,fresh))network=null;
                    networkSnapshot=fresh;outcome=null;nextSolve=0;
                }
                if(task!=null&&task.IsCompleted)
                {
                    try
                    {
                        var solved=task.GetAwaiter().GetResult();
                        network=solved.Graph;outcome=solved;Status=solved.State;
                        // Final authority is the live school/seat mutation adapter;
                        // additionally discard a recommendation that is already stale.
                        if(!SameSafety(solved.Basis,demand)||sites.Any(s=>solved.Recommendations.TryGetValue(s.Entity,out int value)&&
                            (!s.Enrolled.HasValue||value<s.Enrolled.Value)))
                        {outcome=null;Status="working";nextSolve=0;}
                        else
                        {
                            nextSolve=now+4;
                            if(lastLogState!=Status||now>=nextLog)
                            {
                                lastLogState=Status;nextLog=now+30;
                                Mod.Log.Info($"AST capacity estimate: {Status}, {solved.Recommendations.Count}/{sites.Count} schools, {Expected} observed seekers, {solved.UnknownHomes} unknown origins, {solved.UnknownSchools} unknown schools, {solved.Unreachable} outside route limits, {solved.Skipped} unsafe estimates.");
                            }
                        }
                    }
                    catch(OperationCanceledException){}
                    finally {task=null;cancellation?.Dispose();cancellation=null;}
                }
                if(task==null&&networkSnapshot!=null&&demand!=null&&sites!=null&&
                    (outcome==null||now>=nextSolve))
                {
                    // Immutable copies; worker must not access native buffers.
                    var snap=networkSnapshot;var graph=network;var schoolSnapshot=sites;
                    var observed=demand;var limits=distances;
                    cancellation=new CancellationTokenSource();
                    var token=cancellation.Token;
                    if(outcome==null)Status="working";
                    task=Task.Run(()=>Solve(snap,graph,schoolSnapshot,observed,limits,token),token);
                }
                if(outcome==null)Status="working";
            }
            catch(Exception e)
            {
                // Isolate optimizer failures from the existing AST infoview.
                Mod.Log.Error(e);StopGraph();StopObservation();faulted=true;Status="unavailable";
            }
        }

        internal void Invalidate()
        {
            CancelTask();outcome=null;nextSolve=nextSchoolPoll=0;Status=showing?"working":"unavailable";
        }

        private void CancelTask()
        {
            if(task==null)return;
            cancellation.Cancel();
            var old=cancellation;
            task.ContinueWith(t=>{_=t.Exception;old.Dispose();},TaskScheduler.Default);
            task=null;cancellation=null;
        }

        private void StopGraph()
        {
            Invalidate();capture?.Dispose();capture=null;networkSnapshot=null;network=null;
            sites=null;distances=null;nextCapture=nextSchoolPoll=nextLog=0;lastLogState=null;Status="unavailable";
        }

        private void StopObservation()
        {
            if(scan.IsCreated)scan.Dispose();scan=default;
            observing=aggregating=false;aggregateKeys=null;buildingDemand=demand=null;
            sightings.Clear();firstFrame=null;completedScans=0;nextObservation=0;
        }

        internal void Reset()
        {StopGraph();StopObservation();showing=faulted=false;Status="unavailable";}
        public void Dispose()=>Reset();
    }
}
