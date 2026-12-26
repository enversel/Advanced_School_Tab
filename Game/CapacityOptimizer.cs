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
using Game.Prefabs;
using Game.Simulation;
using Game.City;
using Game.Agents;
using Unity.Collections;
using Unity.Entities;
using AdvancedSchoolTab.Core;
using CitizenStudent = Game.Citizens.Student;
using PropertyRenter = Game.Buildings.PropertyRenter;

namespace AdvancedSchoolTab
{
    /// <summary>
    /// A read-only snapshot of native eligibility and confirmed active school seekers with a deterministic
    /// nearest-school recommendation. No citizen, school, or game capacity is written.
    /// Enrollment is not mutated. Local planning routes each enrolled resident and expected applicant once.
    /// </summary>
    internal sealed class CapacityOptimizer : IDisposable
    {
        private readonly EntityManager em;
        private readonly EntityQuery edges, nodes, homes, citizens, education, time;
        private readonly CitySystem city;
        private NativeArray<Entity> scan;
        private int scanIndex, scanUnknown;
        private bool observing;
        private DemandData buildingDemand, demand;
        private EducationParameterData parameters;
        private int currentDay;
        private NetworkCapture capture;
        private CaptureData networkSnapshot;
        private List<Site> sites;
        private int[] distances;
        private Task<Outcome> task;
        private CancellationTokenSource cancellation;
        private Outcome outcome;
        private double nextSchoolPoll, completedAt;
        // A finished result is frozen, not maintained by background city scans.
        // Ask again after this wall-clock lifetime or a school/settings change.
        internal const double SnapshotLifetimeSeconds=120;
        private static readonly IReadOnlyDictionary<Entity,int> Empty = new Dictionary<Entity,int>();

        internal string Mode { get; private set; }
        internal int RequestSerial { get; private set; }
        internal string Status { get; private set; } = "idle";
        internal bool HasResult => outcome!=null && (Status=="ready"||Status=="partial");
        internal bool Matches(string mode,int serial)=>Mode==mode&&RequestSerial==serial;
        // Idempotent repeated requests for the same active snapshot. A cancelled,
        // failed, or stale request always starts fresh on an explicit click.
        internal bool Begin(string mode)
        {
            if(mode!="bulk"&&mode!="single")return false;
            if(Mode==mode&&(Status=="working"||(HasResult&&(mode!="bulk"||CanApplyBulk))))return false;
            ClearWork();
            Mode=mode;unchecked{RequestSerial++;}
            Status="working";
            return true;
        }
        internal bool Ready => Status == "ready";
        // Mature observation with some unavailable school estimates: optimize only
        // the provably usable subset, never assume the missing data is zero.
        internal bool CanApplyBulk => (Ready || (Status=="partial"&&outcome?.Basis?.Complete==true))&&Recommended.Count>0;
        internal IReadOnlyDictionary<Entity,int> Recommended => outcome?.Recommendations ?? Empty;
        internal IReadOnlyDictionary<Entity,int> EstimatedCapacity => outcome?.Estimates ?? Empty;
        internal IReadOnlyDictionary<Entity,int> EligibleDemand => outcome?.Eligible ?? Empty;
        internal IReadOnlyDictionary<Entity,int> UnservedDemand => outcome?.Unserved ?? Empty;
        internal IReadOnlyDictionary<Entity,int> ConfirmedDemand => outcome?.Confirmed ?? Empty;
        private static readonly IReadOnlyDictionary<Entity,string> EmptyReasons=new Dictionary<Entity,string>();
        internal IReadOnlyDictionary<Entity,string> UnavailableReason => outcome?.Reasons ?? EmptyReasons;
        // Citywide weighted additional (non-enrolled) demand, including active seekers.
        internal int Expected => CapacityOptimization.CountExpected(demand?.Total ?? 0);
        internal int? TotalDemand => outcome==null? (int?)null:
            CapacityOptimization.CountExpected(outcome.Basis.Total+outcome.Basis.ExistingByTier.Sum());
        internal int? UnreachableDemand => outcome?.Unreachable;
        internal int ObservedSeekers => demand?.ConfirmedCount ?? 0;

        internal CapacityOptimizer(EntityManager em, EntityQuery edges, EntityQuery nodes,
            EntityQuery homes, EntityQuery seekers, EntityQuery citizens,
            EntityQuery education, EntityQuery time, CitySystem city)
        {this.em=em;this.edges=edges;this.nodes=nodes;this.homes=homes;
            this.citizens=citizens;this.education=education;this.time=time;this.city=city;}

        private sealed class DemandData
        {
            internal readonly Dictionary<Entity,double>[] Homes = new Dictionary<Entity,double>[5];
            internal readonly Dictionary<Entity,int>[] Confirmed = new Dictionary<Entity,int>[5];
            internal readonly double[] UnknownHomes=new double[5], ExpectedByTier=new double[5];
            internal readonly int[] ExistingByTier=new int[5];
            internal int UnknownTier,ConfirmedCount;
            internal double Total;
            internal bool Complete;
            internal DemandData()
            {for(int i=1;i<=4;i++){Homes[i]=new Dictionary<Entity,double>();Confirmed[i]=new Dictionary<Entity,int>();}}
            internal void Add(int level,Entity home,double weight,bool confirmed,bool enrolled=false)
            {
                if(level<1||level>4||weight<=0)return;
                if(!enrolled){Total+=weight;ExpectedByTier[level]+=weight;}
                if(confirmed)ConfirmedCount++;
                if(home==Entity.Null){UnknownHomes[level]+=weight;return;}
                Homes[level].TryGetValue(home,out double n);Homes[level][home]=n+weight;
                if(confirmed){Confirmed[level].TryGetValue(home,out int c);Confirmed[level][home]=c+1;}
            }
        }
        private readonly struct Site
        {
            internal readonly Entity Entity,Road;
            internal readonly SchoolTier Tier;
            internal readonly float Position;
            internal readonly int? Enrolled,Capacity,Baseline;
            internal Site(SchoolRow row)
            {Entity=row.Entity;Road=row.Road;Tier=row.Tier;Position=row.RoadPosition;
                Enrolled=row.Students;Capacity=row.Capacity;Baseline=row.BaseCapacity;}
        }

        private sealed class Outcome
        {
            internal readonly Dictionary<Entity,int> Recommendations=new Dictionary<Entity,int>(),Estimates=new Dictionary<Entity,int>();
            internal readonly Dictionary<Entity,int> Eligible=new Dictionary<Entity,int>(), Unserved=new Dictionary<Entity,int>(), Confirmed=new Dictionary<Entity,int>();
            internal readonly Dictionary<Entity,string> Reasons=new Dictionary<Entity,string>();
            internal string State;
            internal int Unreachable,UnknownHomes,UnknownSchools,Skipped;
            internal LaneNetwork Graph;
            internal DemandData Basis;
        }

        private bool Valid(Entity e)=>e!=Entity.Null&&em.Exists(e)&&
            !em.HasComponent<Deleted>(e)&&!em.HasComponent<Temp>(e);

        private bool TryResident(Entity citizen,out Entity home)
        {
            home=Entity.Null;
            if(!em.HasComponent<HouseholdMember>(citizen))return false;
            var household=em.GetComponentData<HouseholdMember>(citizen).m_Household;
            if(!Valid(household)||!em.HasComponent<Household>(household)||
                em.HasComponent<MovingAway>(household)||!em.HasComponent<PropertyRenter>(household))return false;
            var flags=em.GetComponentData<Household>(household).m_Flags;
            if((flags&HouseholdFlags.MovedIn)==0||(flags&HouseholdFlags.Tourist)!=0)return false;
            var property=em.GetComponentData<PropertyRenter>(household).m_Property;
            if(Valid(property)&&em.HasComponent<ResidentialProperty>(property)&&em.HasComponent<Building>(property))
                home=property;
            return true;
        }

        private void Observe(Entity entity)
        {
            if(!Valid(entity)||!em.HasComponent<Citizen>(entity)||!TryResident(entity,out Entity home))return;
            if(em.HasComponent<HealthProblem>(entity)&&CitizenUtils.IsDead(em.GetComponentData<HealthProblem>(entity)))return;
            if(em.HasComponent<CitizenStudent>(entity))
            {
                int level=em.GetComponentData<CitizenStudent>(entity).m_Level;
                if(level>=1&&level<=4){buildingDemand.ExistingByTier[level]++;buildingDemand.Add(level,home,1,false,true);}
                return; // enrolled residents are allocated locally once, not counted as new applicants
            }
            if(em.HasComponent<HasSchoolSeeker>(entity))
            {
                var seeker=em.GetComponentData<HasSchoolSeeker>(entity).m_Seeker;
                if(!Valid(seeker)||!em.HasComponent<SchoolSeeker>(seeker))
                {scanUnknown++;return;}
                int level=em.GetComponentData<SchoolSeeker>(seeker).m_Level;
                if(level<1||level>4){scanUnknown++;return;}
                buildingDemand.Add(level,home,1,true);
                return; // confirmed applicant substitutes (never adds to) expectation
            }
            var citizen=em.GetComponentData<Citizen>(entity);
            var age=citizen.GetAge();
            int educated=citizen.GetEducationLevel();
            if((int)age==0)
            {
                if(currentDay-citizen.m_BirthDay>=10)buildingDemand.Add(1,home,1,false);
                return;
            }
            if((educated!=1||(int)age>2)&&(educated!=2||citizen.GetFailedEducationCount()>=3))return;
            var random=citizen.GetPseudoRandom(CitizenPseudoRandom.StudyWillingness);
            float willingness=random.NextFloat();
            bool worker=em.HasComponent<Worker>(entity);
            var modifiers=em.GetBuffer<CityModifier>(city.City,true);
            if(educated==1&&(int)age<=2)
            {
                buildingDemand.Add(2,home,CapacityOptimization.Probability(
                    ApplyToSchoolSystem.GetEnteringProbability(age,worker,2,citizen.m_WellBeing,willingness,modifiers,ref parameters)),false);
            }
            else if(educated==2&&citizen.GetFailedEducationCount()<3)
            {
                double university=CapacityOptimization.Probability(
                    ApplyToSchoolSystem.GetEnteringProbability(age,worker,4,citizen.m_WellBeing,willingness,modifiers,ref parameters));
                double college=CapacityOptimization.Probability(
                    ApplyToSchoolSystem.GetEnteringProbability(age,worker,3,citizen.m_WellBeing,willingness,modifiers,ref parameters));
                buildingDemand.Add(4,home,university,false);
                buildingDemand.Add(3,home,CapacityOptimization.CollegeWeight(university,college),false);
            }
        }

        private bool TickObservation(uint? frame)
        {
            if(demand!=null)return true;
            if(!observing)
            {
                // Native eligibility is a present-state snapshot, valid even paused.
                if(!frame.HasValue||education.CalculateEntityCount()!=1||time.CalculateEntityCount()!=1||
                    city==null||!Valid(city.City)||!em.HasBuffer<CityModifier>(city.City))return false;
                parameters=education.GetSingleton<EducationParameterData>();
                currentDay=TimeSystem.GetDay(frame.Value,time.GetSingleton<TimeData>());
                scan=citizens.ToEntityArray(Allocator.Persistent);
                observing=true;scanIndex=scanUnknown=0;buildingDemand=new DemandData();
            }
            var clock=Stopwatch.StartNew();int count=0;
            while(scanIndex<scan.Length)
            {
                Observe(scan[scanIndex++]);
                if(++count>=2048||((count&31)==0&&clock.ElapsedMilliseconds>=3))return true;
            }
            scan.Dispose();scan=default;observing=false;
            buildingDemand.UnknownTier=scanUnknown;
            buildingDemand.Complete=true;
            demand=buildingDemand;buildingDemand=null;return true;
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
                    x.Capacity!=y.Capacity||x.Baseline!=y.Baseline||x.Enrolled.HasValue!=y.Enrolled.HasValue)return false;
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
                    result.Unreachable+=CapacityOptimization.CountExpected(demandHomes.Values.Sum());
                    result.UnknownHomes+=CapacityOptimization.CountExpected(observed.UnknownHomes[level]);
                    if(observed.UnknownHomes[level]>0)partial=true;
                    continue;
                }
                if(group.Any(s=>!s.Capacity.HasValue||!s.Enrolled.HasValue||
                    s.Capacity.Value<0||s.Enrolled.Value<0))
                {partial=true;result.UnknownSchools+=group.Count;foreach(var school in group)result.Reasons[school.Entity]="unknown-school";continue;}
                var schoolSites=group.Select(x=>new CoverageRequest.Site(x.Entity,x.Road,x.Position,x.Capacity.Value)).ToList();
                // Original effective prefab + extensions is stable under AST manual/auto
                // capacity changes. Unknown baseline uses zero stable slots (nearest fallback).
                var modeled=result.Graph.LocalCatchment(snap,schoolSites,group.Select(x=>Math.Max(0,x.Baseline??0)).ToArray(),
                    demandHomes,limits[level],token);
                result.UnknownSchools+=modeled.missingSchools;
                result.UnknownHomes+=CapacityOptimization.CountExpected(modeled.missingHomes+observed.UnknownHomes[level]);
                if(modeled.missingSchools>0)
                {partial=true;foreach(var school in group)result.Reasons[school.Entity]="unknown-school";continue;}
                result.Unreachable+=CapacityOptimization.CountExpected(modeled.current.Unreachable);
                bool unknownOrigin=modeled.missingHomes>0||observed.UnknownHomes[level]>0;
                if(unknownOrigin)partial=true;
                var confirmed=result.Graph.NearestDemand(snap,schoolSites,
                    observed.Confirmed[level],limits[level],token,out _,out _,out _);
                for(int index=0;index<group.Count;index++)
                {
                    var school=group[index];
                    int local=CapacityOptimization.CountExpected(modeled.planned.Assigned[index]+modeled.planned.ShortageByNearest[index]);
                    confirmed.TryGetValue(school.Entity,out int active);
                    result.Eligible[school.Entity]=local;
                    result.Confirmed[school.Entity]=active;
                    result.Unserved[school.Entity]=CapacityOptimization.CountExpected(modeled.current.ShortageByNearest[index]);
                    bool completeWindow=observed.Complete&&observed.UnknownTier==0&&!unknownOrigin;
                    var recommend=CapacityOptimization.RecommendLocal(school.Enrolled.Value,local,school.Tier);
                    if(recommend.HasValue)result.Estimates[school.Entity]=recommend.Value;
                    if(!recommend.HasValue||(!completeWindow&&(local<=school.Capacity.Value||recommend.Value<=school.Capacity.Value)))
                    {partial=true;result.Skipped++;result.Reasons[school.Entity]=unknownOrigin?"unknown-origin":completeWindow?"oversized":"incomplete";continue;}
                    // Incomplete coverage allows only a positive lower-bound local
                    // seat deficit, never pure headroom or an arbitrary reduction.
                    if(!completeWindow)result.Reasons[school.Entity]=unknownOrigin?"unknown-origin":"incomplete";
                    result.Recommendations[school.Entity]=recommend.Value;
                }
            }
            result.State=partial?"partial":"ready";
            return result;
        }

        private static int[] Limits(int elementary,int high,int higher)=>new[]{
            0,SchoolPolicy.ClampRoadDistance(elementary),SchoolPolicy.ClampRoadDistance(high),
            SchoolPolicy.ClampRoadDistance(higher),SchoolPolicy.ClampRoadDistance(higher)};

        private bool CheckSites(double now,IEnumerable<SchoolRow> rows,int elementary,int high,int higher)
        {
            var fresh=MakeSites(rows);
            var freshLimits=Limits(elementary,high,higher);
            if(sites!=null&&(!Compatible(sites,fresh)||distances==null||!freshLimits.SequenceEqual(distances)))
            {Invalidate();return false;}
            // Once a solve has begun its school data must not be replaced, but
            // enrollment can grow meanwhile: never apply below the live floor.
            if(HasResult&&(now-completedAt>=SnapshotLifetimeSeconds||
                fresh.Any(s=>outcome.Recommendations.TryGetValue(s.Entity,out int value)&&
                    (!s.Enrolled.HasValue||value<s.Enrolled.Value))))
            {Invalidate();return false;}
            if(task==null&&!HasResult)sites=fresh;
            distances=freshLimits;
            return true;
        }

        /// <summary>Recheck the same snapshot against freshly queried live schools and the current
        /// settings at the exact time of an apply command. Never starts calculation.</summary>
        internal bool Revalidate(double now,IEnumerable<SchoolRow> rows,int elementary,int high,int higher)
            => HasResult&&CheckSites(now,rows,elementary,high,higher);

        /// <summary>Advance a single explicit request on the game UI thread. Opening education
        /// alone does no observation, road capture, or solving. A completed snapshot is immutable;
        /// only a cheap school-list comparison can later flag it stale (no automatic re-estimate).</summary>
        internal void Tick(double now,bool show,IEnumerable<SchoolRow> rows,
            int elementaryDistance,int highDistance,int higherDistance,uint? simulationFrame=null)
        {
            if(!show)
            {if(Mode!=null)Reset();return;}
            if(Mode==null||Status=="stale"||Status=="unavailable")return;
            try
            {
                if(now>=nextSchoolPoll||sites==null)
                {
                    nextSchoolPoll=now+.5;
                    if(!CheckSites(now,rows,elementaryDistance,highDistance,higherDistance))return;
                }
                if(HasResult)return;
                if(sites==null||sites.Count==0){Unavailable();return;}
                if(demand==null)
                {
                    if(!TickObservation(simulationFrame)){Unavailable();return;}
                    if(demand==null)return;
                }
                if(capture==null&&networkSnapshot==null&&task==null)
                    capture=new NetworkCapture(em,edges,nodes,homes);
                if(capture!=null)
                {
                    if(!capture.Advance())return;
                    networkSnapshot=capture.Data;capture.Dispose();capture=null;
                }
                if(task!=null&&task.IsCompleted)
                {
                    Outcome solved;
                    try {solved=task.GetAwaiter().GetResult();}
                    catch(OperationCanceledException){solved=null;}
                    finally {task=null;cancellation?.Dispose();cancellation=null;}
                    if(solved==null){Unavailable();return;}
                    var fresh=MakeSites(rows);
                    if(!Compatible(sites,fresh)||!Limits(elementaryDistance,highDistance,higherDistance).SequenceEqual(distances)||
                        fresh.Any(s=>solved.Recommendations.TryGetValue(s.Entity,out int value)&&
                            (!s.Enrolled.HasValue||value<s.Enrolled.Value)))
                    {Invalidate();return;}
                    // Native and managed graph capture data is no longer needed after
                    // this one solve. Keep only recommendation and diagnostic data.
                    networkSnapshot=null;solved.Graph=null;
                    outcome=solved;Status=solved.State;completedAt=now;
                    if(!HasResult){Unavailable();return;}
                    Mod.Log.Info($"AST capacity estimate: {Status}, {solved.Recommendations.Count}/{sites.Count} schools, {Expected} expected additional applicants, {solved.Basis.ConfirmedCount} active seekers, native eligibility estimate by level (resident enrolled + expected) {string.Join("/",Enumerable.Range(1,4).Select(i=>solved.Basis.ExistingByTier[i]+CapacityOptimization.CountExpected(solved.Basis.ExpectedByTier[i])))}, {solved.UnknownHomes} unknown origins, {solved.UnknownSchools} unknown schools, {solved.Unreachable} outside route limits, {solved.Skipped} unsafe estimates.");
                    return;
                }
                if(task==null&&networkSnapshot!=null&&demand!=null&&sites!=null)
                {
                    // Immutable copies; worker must not access native buffers.
                    var snap=networkSnapshot;var schoolSnapshot=sites;
                    var observed=demand;var limits=distances;
                    cancellation=new CancellationTokenSource();
                    var token=cancellation.Token;
                    task=Task.Run(()=>Solve(snap,null,schoolSnapshot,observed,limits,token),token);
                }
            }
            catch(Exception e)
            {
                // Isolate optimizer failures from the existing AST infoview.
                Mod.Log.Error(e);Unavailable();
            }
        }

        internal void Invalidate()
        {
            if(Mode==null)return;
            ClearWork();Status="stale";
        }

        private void Unavailable()
        {
            ClearWork();Status="unavailable";
        }

        private void CancelTask()
        {
            if(task==null)return;
            cancellation.Cancel();
            var old=cancellation;
            task.ContinueWith(t=>{_=t.Exception;old.Dispose();},TaskScheduler.Default);
            task=null;cancellation=null;
        }

        private void ClearWork()
        {
            CancelTask();capture?.Dispose();capture=null;networkSnapshot=null;
            sites=null;distances=null;nextSchoolPoll=completedAt=0;outcome=null;
            if(scan.IsCreated)scan.Dispose();scan=default;
            observing=false;buildingDemand=demand=null;
        }

        internal void Reset()
        {ClearWork();Mode=null;Status="idle";}
        public void Dispose()=>Reset();
    }
}
