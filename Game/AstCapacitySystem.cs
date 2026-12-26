using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Companies;
using Game.City;
using Game.Economy;
using Game.Prefabs;
using Game.Serialization;
using Game.Simulation;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using UnityEngine.Scripting;
using AdvancedSchoolTab.Core;
using Resource = Game.Economy.Resource;
using School = Game.Buildings.School;
using Student = Game.Buildings.Student;

namespace AdvancedSchoolTab
{
    // Only the signed base-relative adjustment belongs to the city save. Never serialize
    // a runtime-only correction entity or an Entity.Index as a durable school identity.
    public struct AstCapacityOffset : IComponentData, ISerializable
    {
        public int Offset;
        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter => writer.Write(Offset);
        public void Deserialize<TReader>(TReader reader) where TReader : IReader => reader.Read(out Offset);
    }

    internal readonly struct CapacityState
    {
        internal readonly int Baseline, Effective, Enrolled;
        internal readonly float Multiplier;
        internal readonly SchoolTier Tier;
        internal CapacityState(int baseline,int effective,int enrolled,SchoolTier tier)
        {
            Baseline=baseline;Effective=effective;Enrolled=enrolled;Tier=tier;
            Multiplier=(float)CapacityAdjustmentPolicy.CostMultiplier(baseline,effective);
        }
    }

    // The native jobs combine the school's shared SchoolData with per-instance
    // InstalledUpgrade entries. Disabled per-instance data-only corrections are
    // consumed by admissions, cash budget and workforce; no shared prefab mutation, student
    // transfer, economy credit, patch of a Burst job, or replacement of a school.
    public sealed partial class AstCapacitySystem : GameSystemBase
    {
        private sealed class Correction
        {
            internal Entity Entry, Data;
            internal int Baseline, Effective, Delta;
            internal bool AddedBuffer;
            internal int? OriginalWorkerLimit;
            internal Resource[] Resources;
            internal EconomicSource[] Sources;
            internal readonly List<CostCorrection> Costs=new List<CostCorrection>();
            internal bool Owns(Entity e) => e==Entry||Costs.Any(x=>x.Entry==e);
        }
        private sealed class EconomicSource
        {
            internal Entity Instance, Prefab;
            internal uint Mask;
            internal ServiceUpkeepData[] Upkeeps;
            internal bool HasWorkplace, HasUsage;
            internal WorkplaceData Workplace;
            internal ServiceUsage Usage;
            internal bool Same(EconomicSource other)
                => Instance==other.Instance&&Prefab==other.Prefab&&Mask==other.Mask&&
                   HasWorkplace==other.HasWorkplace&&(!HasWorkplace||Workplace.Equals(other.Workplace))&&
                   HasUsage==other.HasUsage&&Upkeeps.SequenceEqual(other.Upkeeps);
        }
        private sealed class CostCorrection
        {
            internal Entity Entry, Data, Source;
            internal uint Mask;
            internal bool HasUsage;
        }
        private readonly Dictionary<Entity,Correction> corrections=new Dictionary<Entity,Correction>();
        private EntityQuery overrides;
        private SaveGameSystem saving;
        private ToolSystem tools;
        private bool ready, faulted, suspended;
        private double nextCheck;

        internal bool Ready => Mod.Loaded && ready && !faulted && !suspended && saving!=null && !saving.Enabled && !ToolEditing();
        internal bool Faulted => faulted;
        [Preserve] protected override void OnCreate()
        {
            base.OnCreate();
            overrides=GetEntityQuery(new EntityQueryDesc {
                All=new[]{ComponentType.ReadOnly<AstCapacityOffset>(),ComponentType.ReadOnly<School>(),ComponentType.ReadOnly<PrefabRef>()},
                None=new[]{ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Owner>()}});
            saving=World.GetOrCreateSystemManaged<SaveGameSystem>();
            tools=World.GetOrCreateSystemManaged<ToolSystem>();
            // Register the new ISerializable type before the first save/load library scan.
            World.GetOrCreateSystemManaged<SerializerSystem>().SetDirty();
            Mod.RestoreCapacityCorrections=DisableAndDetach;
        }
        protected override void OnGamePreload(Purpose purpose,GameMode gameMode)
        {
            ready=false;DetachAll();faulted=false;suspended=false;nextCheck=0;
            base.OnGamePreload(purpose,gameMode);
        }
        protected override void OnGameLoadingComplete(Purpose purpose,GameMode gameMode)
        {
            base.OnGameLoadingComplete(purpose,gameMode);
            ready=gameMode==GameMode.Game;nextCheck=0;
        }
        private bool ToolEditing()
        {
            // The native build/relocate/bulldoze pipeline expects real geometry in
            // InstalledUpgrade. Suspend corrections while those editing tools run.
            if(tools?.activeTool is ObjectToolSystem objectTool)
                return objectTool.isUpgradeMode || objectTool.actualMode!=ObjectToolSystem.Mode.Create;
            string name=tools?.activeTool?.GetType().Name;
            return name!=null && (name.IndexOf("Bulldoze",StringComparison.OrdinalIgnoreCase)>=0 ||
                name.IndexOf("UpgradeTool",StringComparison.OrdinalIgnoreCase)>=0);
        }

        [Preserve] protected override void OnUpdate()
        {
            if(!ready||!Mod.Loaded||faulted)return;
            try
            {
                if(saving.Enabled||ToolEditing())
                {
                    if(corrections.Count!=0)DetachAll();
                    suspended=true;nextCheck=0;return;
                }
                if(suspended){suspended=false;nextCheck=0;}
                double now=UnityEngine.Time.realtimeSinceStartupAsDouble;
                if(now<nextCheck)return;nextCheck=now+.5;
                // Recover after native buffers change, building removal/relocation,
                // save completion, and city load. Never apply an offset to a stale entity.
                foreach(var key in corrections.Keys.ToArray())
                    if(!ValidSchool(key)||!EntityManager.HasComponent<AstCapacityOffset>(key))
                        Detach(key);
                using(var entries=overrides.ToEntityArray(Allocator.Temp))
                    foreach(var school in entries)
                    {
                        if(!TryBaseline(school,out var baseline,out var resources,out var tier)) {Detach(school);continue;}
                        int offset=EntityManager.GetComponentData<AstCapacityOffset>(school).Offset;
                        int target=CapacityAdjustmentPolicy.Effective(baseline,offset,tier);
                        if(target==baseline){Detach(school);continue;}
                        if(corrections.TryGetValue(school,out var current)&&current.Baseline==baseline&&
                            current.Effective==target&&current.Resources.SequenceEqual(resources)&&IsAttached(school,current)&&
                            TryEconomicSources(school,out var currentSources)&&SameSources(current.Sources,currentSources))
                        {
                            RefreshUsage(current,currentSources);
                            continue;
                        }
                        if(!Install(school,baseline,target,resources)) {Fail("restore of capacity correction failed");break;}
                    }
            }
            catch(Exception e){Fail("maintenance: "+e.Message);}
        }
        internal void BeforeSave()
        {
            // UpdateBefore<...,BeginPrefabSerializationSystem> in Serialize phase.
            // The actual InstalledUpgrade buffer is runtime-only; ensure the
            // serializer and prefab-reference check never see the synthetic entities.
            if(!ready&&corrections.Count==0)return;
            suspended=true;nextCheck=0;
            DetachAll();
            Mod.Log.Info("AST capacity: detached transient corrections before save (capacity, upkeep and workplace).");
        }
        private bool ValidSchool(Entity e)
        {
            var em=EntityManager;
            return e!=Entity.Null&&em.Exists(e)&&em.HasComponent<School>(e)&&em.HasComponent<PrefabRef>(e)&&
                   !em.HasComponent<Owner>(e)&&!em.HasComponent<Deleted>(e)&&!em.HasComponent<Temp>(e);
        }
        private bool ValidEntity(Entity e) => e!=Entity.Null&&EntityManager.Exists(e)&&!EntityManager.HasComponent<Deleted>(e);
        private bool IsAttached(Entity school,Correction c)
        {
            if(!ValidEntity(c.Entry)||!ValidEntity(c.Data)||!EntityManager.HasBuffer<InstalledUpgrade>(school))return false;
            var installed=EntityManager.GetBuffer<InstalledUpgrade>(school,true);
            bool Has(Entity entity,uint mask)
            {
                foreach(var x in installed)if(x.m_Upgrade==entity&&x.m_OptionMask==mask)return true;
                return false;
            }
            if(!Has(c.Entry,0u))return false;
            foreach(var cost in c.Costs)
                if(!ValidEntity(cost.Entry)||!ValidEntity(cost.Data)||!Has(cost.Entry,cost.Mask))return false;
            return true;
        }
        private void AddUpkeepResources(Entity prefab,HashSet<Resource> resources)
        {
            if(!EntityManager.HasBuffer<ServiceUpkeepData>(prefab))return;
            foreach(var item in EntityManager.GetBuffer<ServiceUpkeepData>(prefab,true))
                if(item.m_Upkeep.m_Resource!=Resource.NoResource)
                    resources.Add(item.m_Upkeep.m_Resource);
        }
        // Baseline includes active real installed extensions, regardless of any AST
        // correction. Sum native SchoolData exactly, ignoring only our own handle.
        private bool TryBaseline(Entity school,out int capacity,out Resource[] resources,out SchoolTier tier)
        {
            capacity=0;resources=Array.Empty<Resource>();tier=SchoolTier.None;
            if(!ValidSchool(school))return false;
            var em=EntityManager;var prefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!ValidEntity(prefab)||!em.HasComponent<SchoolData>(prefab))return false;
            var combined=em.GetComponentData<SchoolData>(prefab);
            tier=SchoolPolicy.Tier(combined.m_EducationLevel);
            if(tier==SchoolTier.None||combined.m_StudentCapacity<0)return false;
            var resourceSet=new HashSet<Resource>{Resource.Money};
            AddUpkeepResources(prefab,resourceSet);
            corrections.TryGetValue(school,out var maintained);
            if(em.HasBuffer<InstalledUpgrade>(school))
                foreach(var upgrade in em.GetBuffer<InstalledUpgrade>(school,true))
                {
                    if(maintained!=null&&maintained.Owns(upgrade.m_Upgrade))continue;
                    if(!ValidEntity(upgrade.m_Upgrade)||!em.HasComponent<PrefabRef>(upgrade.m_Upgrade))return false;
                    // Same inactive option bit the native UpgradeUtils uses.
                    if(BuildingUtils.CheckOption(upgrade,BuildingOption.Inactive))continue;
                    var up=em.GetComponentData<PrefabRef>(upgrade.m_Upgrade).m_Prefab;
                    if(!ValidEntity(up))return false;
                    if(em.HasComponent<SchoolData>(up))combined.Combine(em.GetComponentData<SchoolData>(up));
                    AddUpkeepResources(up,resourceSet);
                }
            capacity=combined.m_StudentCapacity;
            resources=resourceSet.OrderBy(x=>x).ToArray();
            return capacity>0;
        }
        internal int? BaselineOf(Entity school) => TryBaseline(school,out int baseline,out _,out _)?baseline:(int?)null;
        internal bool TryGetState(Entity school,out CapacityState state)
        {
            state=default;
            if(!TryBaseline(school,out int baseline,out _,out var tier)||!EntityManager.HasBuffer<Student>(school))return false;
            var em=EntityManager;var students=new HashSet<Entity>();
            foreach(var s in em.GetBuffer<Student>(school,true))
                if(ValidEntity(s.m_Student)&&!em.HasComponent<Temp>(s.m_Student))students.Add(s.m_Student);
            // Do not invent stats on failure. The actual native result is the authority.
            var prefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!UpgradeUtils.TryGetCombinedComponent(em,school,prefab,out SchoolData combined)||
                combined.m_StudentCapacity<0)return false;
            state=new CapacityState(baseline,combined.m_StudentCapacity,students.Count,tier);
            return true;
        }
        internal bool TryAdjust(Entity school,int direction)
        {
            if(!Ready||!TryGetState(school,out var current))return false;
            int value=CapacityAdjustmentPolicy.Next(current.Effective,direction,current.Tier);
            return value!=current.Effective&&TrySetBatch(new Dictionary<Entity,int>{{school,value}},false);
        }
        internal bool TrySetBatch(IReadOnlyDictionary<Entity,int> requested,bool automatic)
        {
            if(!Ready||requested==null||requested.Count==0)return false;
            var before=new List<(Entity School,bool Had,int Offset,int Target,int Baseline,Resource[] Resources,SchoolTier Tier)>();
            try
            {
                foreach(var pair in requested.OrderBy(x=>x.Key.Index))
                {
                    if(!TryGetState(pair.Key,out var current)||!CapacityAdjustmentPolicy.InRange(pair.Value,current.Tier)||
                        (automatic&&!CapacityAdjustmentPolicy.SafeAutomatic(current.Enrolled,pair.Value,current.Tier))||
                        !TryBaseline(pair.Key,out int baseline,out var resources,out _))return false;
                    if(pair.Value==current.Effective)continue;
                    bool had=EntityManager.HasComponent<AstCapacityOffset>(pair.Key);
                    int old=had?EntityManager.GetComponentData<AstCapacityOffset>(pair.Key).Offset:0;
                    before.Add((pair.Key,had,old,pair.Value,baseline,resources,current.Tier));
                }
                foreach(var plan in before)
                {
                    if(!Install(plan.School,plan.Baseline,plan.Target,plan.Resources))
                        throw new InvalidOperationException("native capacity/upkeep verification failed");
                    int offset=CapacityAdjustmentPolicy.Offset(plan.Baseline,plan.Target,plan.Tier);
                    SetOffset(plan.School,offset!=0,offset);
                }
                Mod.Log.Info($"AST capacity: {(automatic?"optimization":"manual")} applied to {before.Count} schools.");
                return true;
            }
            catch(Exception e)
            {
                // Roll back saved offsets for the entire batch, remove all transient
                // corrections and fail closed on incompatible game behavior.
                foreach(var plan in before)
                    if(ValidSchool(plan.School))
                        try {SetOffset(plan.School,plan.Had,plan.Offset);}
                        catch(Exception undo){Mod.Log.Error(undo);}
                Fail("batch rolled back: "+e.Message);
                return false;
            }
        }
        private void SetOffset(Entity school,bool keep,int offset)
        {
            var em=EntityManager;
            if(!keep)
            {if(em.HasComponent<AstCapacityOffset>(school))em.RemoveComponent<AstCapacityOffset>(school);return;}
            var data=new AstCapacityOffset{Offset=offset};
            if(em.HasComponent<AstCapacityOffset>(school))em.SetComponentData(school,data);
            else em.AddComponentData(school,data);
        }
        // CityServiceBudgetJob and UpkeepSection read ServiceUpkeepData (cash),
        // not UpkeepModifierData. The latter only affects resource consumption and
        // non-money display. Add signed native data per original cost line instead.
        private bool TryEconomicSources(Entity school,out EconomicSource[] result)
        {
            result=Array.Empty<EconomicSource>();
            if(!ValidSchool(school))return false;
            var em=EntityManager;
            var sources=new List<EconomicSource>();
            bool Add(Entity instance,Entity prefab,uint mask)
            {
                if(!ValidEntity(prefab))return false;
                var upkeeps=new List<ServiceUpkeepData>();
                if(em.HasBuffer<ServiceUpkeepData>(prefab))
                    foreach(var item in em.GetBuffer<ServiceUpkeepData>(prefab,true))upkeeps.Add(item);
                var data=new EconomicSource {Instance=instance,Prefab=prefab,Mask=mask,
                    Upkeeps=upkeeps.ToArray(),
                    HasWorkplace=em.HasComponent<WorkplaceData>(prefab),HasUsage=em.HasComponent<ServiceUsage>(instance)};
                if(data.HasWorkplace)data.Workplace=em.GetComponentData<WorkplaceData>(prefab);
                if(data.HasUsage)data.Usage=em.GetComponentData<ServiceUsage>(instance);
                sources.Add(data);
                return true;
            }
            var main=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!Add(school,main,0u))return false;
            corrections.TryGetValue(school,out var maintained);
            if(em.HasBuffer<InstalledUpgrade>(school))
                foreach(var upgrade in em.GetBuffer<InstalledUpgrade>(school,true))
                {
                    if(maintained!=null&&maintained.Owns(upgrade.m_Upgrade))continue;
                    if(!ValidEntity(upgrade.m_Upgrade)||!em.HasComponent<PrefabRef>(upgrade.m_Upgrade))return false;
                    if(!Add(upgrade.m_Upgrade,em.GetComponentData<PrefabRef>(upgrade.m_Upgrade).m_Prefab,upgrade.m_OptionMask))return false;
                }
            result=sources.ToArray();
            return true;
        }
        private static bool SameSources(EconomicSource[] a,EconomicSource[] b)
            => a!=null&&b!=null&&a.Length==b.Length&&a.Zip(b,(x,y)=>x.Same(y)).All(x=>x);
        private void RefreshUsage(Correction correction,EconomicSource[] sources)
        {
            var em=EntityManager;
            foreach(var cost in correction.Costs)
                if(cost.HasUsage)
                {
                    var source=sources.First(x=>x.Instance==cost.Source);
                    if(!em.GetComponentData<ServiceUsage>(cost.Entry).Equals(source.Usage))
                        em.SetComponentData(cost.Entry,source.Usage);
                }
        }
        private Dictionary<(Resource,bool),long> ReadNativeUpkeeps(Entity school)
        {
            var result=new Dictionary<(Resource,bool),long>();
            var em=EntityManager;
            var prefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            bool inactive=em.HasComponent<Building>(school)&&BuildingUtils.CheckOption(em.GetComponentData<Building>(school),BuildingOption.Inactive);
            using(var list=new NativeList<ServiceUpkeepData>(Allocator.Temp))
            {
                CityServiceUpkeepSystem.GetUpkeepWithUsageScale(list,GetBufferLookup<ServiceUpkeepData>(true),
                    GetBufferLookup<InstalledUpgrade>(true),GetComponentLookup<PrefabRef>(true),
                    GetComponentLookup<ServiceUsage>(true),school,prefab,inactive);
                foreach(var item in list)
                {
                    var key=(item.m_Upkeep.m_Resource,item.m_ScaleWithUsage);
                    result.TryGetValue(key,out long count);
                    result[key]=count+item.m_Upkeep.m_Amount;
                }
            }
            return result;
        }
        private int? NativeWorkers(Entity school)
        {
            var em=EntityManager;
            if(!ValidSchool(school)||!em.HasComponent<WorkProvider>(school)||!em.HasBuffer<Student>(school))return null;
            var refs=GetComponentLookup<PrefabRef>(true);
            var upgrades=GetBufferLookup<InstalledUpgrade>(true);
            var deleted=GetComponentLookup<Deleted>(true);
            var workplaces=GetComponentLookup<WorkplaceData>(true);
            var schools=GetComponentLookup<SchoolData>(true);
            var students=GetBufferLookup<Student>(true);
            return CityUtils.GetCityServiceWorkplaceMaxWorkers(school,ref refs,ref upgrades,ref deleted,ref workplaces,ref schools,ref students);
        }
        private void RefreshWorkers(Entity school)
        {
            int? max=NativeWorkers(school);
            if(!max.HasValue)return;
            var em=EntityManager;
            var work=em.GetComponentData<WorkProvider>(school);
            if(work.m_MaxWorkers!=max.Value)
            {
                work.m_MaxWorkers=max.Value;
                em.SetComponentData(school,work);
            }
        }
        private bool NativeMatches(Entity school,int target,SchoolData original,
            Dictionary<(Resource,bool),long> previous,float scale,int tolerance)
        {
            var em=EntityManager;var prefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!UpgradeUtils.TryGetCombinedComponent(em,school,prefab,out SchoolData actual)||
                actual.m_StudentCapacity!=target||actual.m_EducationLevel!=original.m_EducationLevel||
                actual.m_GraduationModifier!=original.m_GraduationModifier||
                actual.m_StudentHealth!=original.m_StudentHealth||actual.m_StudentWellbeing!=original.m_StudentWellbeing)return false;
            var after=ReadNativeUpkeeps(school);
            foreach(var key in previous.Keys.Union(after.Keys))
            {
                previous.TryGetValue(key,out long before);after.TryGetValue(key,out long amount);
                // Integer rounding per prefab line, including inactive upgrade's
                // native 10% price and usage-based truncation, can differ a few units.
                if((before>=0&&amount<0)||Math.Abs(amount-before*(double)scale)>tolerance)return false;
            }
            return true;
        }
        private Entity AddGhostEntry(Entity data)
        {
            var em=EntityManager;
            var entry=em.CreateEntity(ComponentType.ReadWrite<Unity.Entities.Disabled>(),ComponentType.ReadWrite<PrefabRef>());
            em.SetComponentData(entry,new PrefabRef{m_Prefab=data});
            return entry;
        }
        private void AddCostCorrection(Entity school,Correction c,EconomicSource source,int baseline,int target,SchoolTier tier)
        {
            var changes=source.Upkeeps.Where(x=>x.m_Upkeep.m_Resource!=Resource.NoResource)
                .Select(x=>new ServiceUpkeepData {m_ScaleWithUsage=x.m_ScaleWithUsage,
                    m_Upkeep=new ResourceStack{m_Resource=x.m_Upkeep.m_Resource,
                        m_Amount=CapacityAdjustmentPolicy.Difference(x.m_Upkeep.m_Amount,baseline,target,tier:tier)}})
                .Where(x=>x.m_Upkeep.m_Amount!=0).ToArray();
            if(changes.Length==0)return;
            var em=EntityManager;
            // UpkeepSection asks the prefab registry for the original title. A
            // disabled, transient alias carries only the verified original index
            // and cost buffer (no actual prefab registration, geometry or school).
            // Separate aliases keep even large reductions on the correct cost rows.
            if(!em.HasComponent<PrefabData>(source.Prefab))throw new InvalidOperationException("missing source prefab identity for monetary upkeep");
            var identity=em.GetComponentData<PrefabData>(source.Prefab);
            if(identity.m_Index<0)throw new InvalidOperationException("obsolete prefab identity for monetary upkeep");
            var cost=new CostCorrection{Mask=source.Mask,Source=source.Instance,HasUsage=source.HasUsage};
            c.Costs.Add(cost);
            cost.Data=em.CreateEntity(ComponentType.ReadWrite<Unity.Entities.Disabled>(),ComponentType.ReadWrite<PrefabData>());
            em.SetComponentData(cost.Data,identity);
            var buffer=em.AddBuffer<ServiceUpkeepData>(cost.Data);
            foreach(var item in changes)buffer.Add(item);
            cost.Entry=AddGhostEntry(cost.Data);
            if(cost.HasUsage)em.AddComponentData(cost.Entry,source.Usage);
            em.GetBuffer<InstalledUpgrade>(school).Add(new InstalledUpgrade(cost.Entry,cost.Mask));
        }
        private bool Install(Entity school,int baseline,int target,Resource[] resources)
        {
            Detach(school);
            if(!ValidSchool(school)||baseline<=0)return false;
            var em=EntityManager;
            em.CompleteAllTrackedJobs();
            var originalPrefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!UpgradeUtils.TryGetCombinedComponent(em,school,originalPrefab,out SchoolData original)||
                original.m_StudentCapacity!=baseline||!TryEconomicSources(school,out var sources))return false;
            var tier=SchoolPolicy.Tier(em.GetComponentData<SchoolData>(originalPrefab).m_EducationLevel);
            if(tier==SchoolTier.None||!CapacityAdjustmentPolicy.InRange(target,tier))return false;
            var previous=ReadNativeUpkeeps(school);
            if(target==baseline)return NativeMatches(school,target,original,previous,1f,0);
            var c=new Correction{Baseline=baseline,Effective=target,Delta=target-baseline,Resources=resources,Sources=sources};
            int? nativeBefore=NativeWorkers(school);
            c.OriginalWorkerLimit=nativeBefore;
            try
            {
                c.AddedBuffer=!em.HasBuffer<InstalledUpgrade>(school);
                if(c.AddedBuffer)em.AddBuffer<InstalledUpgrade>(school);
                corrections[school]=c;
                c.Data=em.CreateEntity(ComponentType.ReadWrite<Unity.Entities.Disabled>(),ComponentType.ReadWrite<SchoolData>());
                em.SetComponentData(c.Data,new SchoolData{m_StudentCapacity=c.Delta});
                // Native CityUtils adds WorkplaceData across installed upgrades,
                // then uses the base prefab's minimum (or max when minimum=0)
                // and current student count. Preserve shifts/conditions and scale
                // the original nominal/minimum worker counts, never Employee rows.
                int nominal=0,min=0,targetNominal=0,targetMin=0;
                if(sources[0].HasWorkplace)
                {
                    var baseData=sources[0].Workplace;
                    nominal=baseData.m_MaxWorkers;
                    min=baseData.m_MinimumWorkersLimit!=0?baseData.m_MinimumWorkersLimit:nominal;
                    foreach(var source in sources.Skip(1))
                        if(source.HasWorkplace)
                        {nominal=checked(nominal+source.Workplace.m_MaxWorkers);min=checked(min+source.Workplace.m_MinimumWorkersLimit);}
                    if(nominal<0||min<0)throw new InvalidOperationException("invalid native workplace count");
                    targetNominal=CapacityAdjustmentPolicy.ScaleAmount(nominal,baseline,target,true,tier);
                    targetMin=CapacityAdjustmentPolicy.ScaleAmount(min,baseline,target,true,tier);
                    var adjustment=new WorkplaceData {m_MaxWorkers=targetNominal-nominal,m_MinimumWorkersLimit=targetMin-min,
                        m_EveningShiftProbability=baseData.m_EveningShiftProbability,
                        m_NightShiftProbability=baseData.m_NightShiftProbability};
                    if(UpgradeUtils.TryGetCombinedComponent(em,school,originalPrefab,out WorkplaceData combinedWorkplace))
                    {
                        adjustment.m_EveningShiftProbability=combinedWorkplace.m_EveningShiftProbability;
                        adjustment.m_NightShiftProbability=combinedWorkplace.m_NightShiftProbability;
                    }
                    em.AddComponentData(c.Data,adjustment);
                }
                foreach(var source in sources)AddCostCorrection(school,c,source,baseline,target,tier);
                c.Entry=AddGhostEntry(c.Data);
                em.GetBuffer<InstalledUpgrade>(school).Add(new InstalledUpgrade(c.Entry,0u));
                float factor=(float)CapacityAdjustmentPolicy.CostMultiplier(baseline,target);
                int roundingAllowance=Math.Max(1,sources.Sum(x=>x.Upkeeps.Length)*2);
                if(!NativeMatches(school,target,original,previous,factor,roundingAllowance))
                    throw new InvalidOperationException("native raw upkeep/capacity readback mismatch");
                // Compare the actual CityUtils result, including occupancy/minimum.
                int? nativeAfter=NativeWorkers(school);
                if(nativeAfter.HasValue&&sources[0].HasWorkplace)
                {
                    int baseSeats=em.GetComponentData<SchoolData>(originalPrefab).m_StudentCapacity;
                    int enrollment=em.GetBuffer<Student>(school,true).Length;
                    int expected=Math.Max(targetMin,(int)(targetNominal*Math.Max(0f,Math.Min(1f,enrollment/(float)Math.Max(1,baseSeats)))));
                    if(Math.Abs(nativeAfter.Value-expected)>1)throw new InvalidOperationException("native workplace readback mismatch");
                }
                RefreshWorkers(school);
                var final=ReadNativeUpkeeps(school);
                long moneyBefore=previous.Where(x=>x.Key.Item1==Resource.Money).Sum(x=>x.Value);
                long moneyAfter=final.Where(x=>x.Key.Item1==Resource.Money).Sum(x=>x.Value);
                int employed=em.HasBuffer<Employee>(school)?em.GetBuffer<Employee>(school,true).Length:0;
                Mod.Log.Info($"AST economics: school={school.Index}, seats={baseline}->{target}, money-upkeep={moneyBefore}->{moneyAfter}, workers={nativeBefore?.ToString()??"n/a"}->{nativeAfter?.ToString()??"n/a"}, employed={employed}, nominal={nominal}->{targetNominal}, minimum={min}->{targetMin}.");
                return true;
            }
            catch(Exception e){Mod.Log.Error(e);Detach(school);return false;}
        }
        private void RemoveEntry(Entity school,Correction c)
        {
            var em=EntityManager;
            if(!em.Exists(school)||!em.HasBuffer<InstalledUpgrade>(school))return;
            var buffer=em.GetBuffer<InstalledUpgrade>(school);
            for(int i=buffer.Length-1;i>=0;i--)
                if(c.Owns(buffer[i].m_Upgrade))buffer.RemoveAt(i);
            if(c.AddedBuffer&&buffer.Length==0)em.RemoveComponent<InstalledUpgrade>(school);
        }
        private void Destroy(Entity e)
        {if(e!=Entity.Null&&EntityManager.Exists(e))EntityManager.DestroyEntity(e);}
        private void Detach(Entity school)
        {
            if(!corrections.TryGetValue(school,out var c))return;
            // Finish tracked jobs before removing the only live references to
            // runtime data. Never destroy an entity while still in InstalledUpgrade.
            EntityManager.CompleteAllTrackedJobs();
            RemoveEntry(school,c);
            Destroy(c.Entry);Destroy(c.Data);
            foreach(var cost in c.Costs){Destroy(cost.Entry);Destroy(cost.Data);}
            corrections.Remove(school);
            // Worker counts are ordinary game data. Even if a different game
            // version fails to recompute the original limit, do not interrupt
            // removal of other schools' transient entities.
            try{RefreshWorkers(school);}
            catch(Exception e)
            {
                Mod.Log.Error(e);
                var em=EntityManager;
                if(c.OriginalWorkerLimit.HasValue&&ValidSchool(school)&&em.HasComponent<WorkProvider>(school))
                {
                    var work=em.GetComponentData<WorkProvider>(school);
                    work.m_MaxWorkers=c.OriginalWorkerLimit.Value;
                    em.SetComponentData(school,work);
                    Mod.Log.Warn("AST economics: restored original native worker limit after readback failure.");
                }
            }
        }
        private void DetachAll()
        {
            var errors=new List<Exception>();
            foreach(var school in corrections.Keys.ToArray())
                try{Detach(school);}
                catch(Exception e){errors.Add(e);Mod.Log.Error(e);}
            if(errors.Count!=0)
                throw new AggregateException("AST transient cleanup failed; do not rely on this save.",errors);
        }
        private void DisableAndDetach()
        {
            ready=false;suspended=true;nextCheck=0;
            DetachAll();
        }
        private void Fail(string reason)
        {
            faulted=true;
            try{DetachAll();}catch(Exception e){Mod.Log.Error(e);}
            Mod.Log.Warn("AST capacity disabled: "+reason);
        }
        [Preserve] protected override void OnDestroy()
        {
            ready=false;
            try { DetachAll(); }
            finally { Mod.RestoreCapacityCorrections=null;base.OnDestroy(); }
        }
    }

    // Do not reattach until the native SaveGameSystem is disabled again.
    public sealed partial class AstCapacityBeforeSave : GameSystemBase
    {
        private AstCapacitySystem capacity;
        [Preserve] protected override void OnCreate()
        {base.OnCreate();capacity=World.GetOrCreateSystemManaged<AstCapacitySystem>();}
        [Preserve] protected override void OnUpdate()=>capacity.BeforeSave();
    }
}
