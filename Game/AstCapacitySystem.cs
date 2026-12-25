using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
using Game.Common;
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
        internal CapacityState(int baseline,int effective,int enrolled)
        {
            Baseline=baseline;Effective=effective;Enrolled=enrolled;
            Multiplier=(float)CapacityAdjustmentPolicy.CostMultiplier(baseline,effective);
        }
    }

    // The native jobs combine the school's shared SchoolData with per-instance
    // InstalledUpgrade entries. A data-only hidden correction is the same native
    // path for admissions, labels and upkeep; no shared prefab mutation, student
    // transfer, economy credit, patch of a Burst job, or replacement of a school.
    public sealed partial class AstCapacitySystem : GameSystemBase
    {
        private sealed class Correction
        {
            internal Entity Entry, Data;
            internal int Baseline, Effective, Delta;
            internal bool AddedBuffer;
            internal Resource[] Resources;
        }
        private readonly Dictionary<Entity,Correction> corrections=new Dictionary<Entity,Correction>();
        private EntityQuery overrides;
        private SaveGameSystem saving;
        private ToolSystem tools;
        private bool ready, faulted, suspended;
        private double nextCheck;

        internal bool Ready => ready && !faulted && !suspended && saving!=null && !saving.Enabled && !ToolEditing();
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
            Mod.RestoreCapacityCorrections=DetachAll;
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
                        if(!TryBaseline(school,out var baseline,out var resources)) {Detach(school);continue;}
                        int offset=EntityManager.GetComponentData<AstCapacityOffset>(school).Offset;
                        int target=CapacityAdjustmentPolicy.Effective(baseline,offset);
                        if(target==baseline){Detach(school);continue;}
                        if(corrections.TryGetValue(school,out var current)&&current.Baseline==baseline&&
                            current.Effective==target&&current.Resources.SequenceEqual(resources)&&IsAttached(school,current))
                            continue;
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
            if(!ready)return;
            DetachAll();
            suspended=true;nextCheck=0;
            Mod.Log.Info("AST capacity: detached transient corrections before save.");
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
            foreach(var upgrade in EntityManager.GetBuffer<InstalledUpgrade>(school,true))
                if(upgrade.m_Upgrade==c.Entry)return upgrade.m_OptionMask==0u;
            return false;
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
        private bool TryBaseline(Entity school,out int capacity,out Resource[] resources)
        {
            capacity=0;resources=Array.Empty<Resource>();
            if(!ValidSchool(school))return false;
            var em=EntityManager;var prefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!ValidEntity(prefab)||!em.HasComponent<SchoolData>(prefab))return false;
            var combined=em.GetComponentData<SchoolData>(prefab);
            if(SchoolPolicy.Tier(combined.m_EducationLevel)==SchoolTier.None||combined.m_StudentCapacity<0)return false;
            var resourceSet=new HashSet<Resource>{Resource.Money};
            AddUpkeepResources(prefab,resourceSet);
            corrections.TryGetValue(school,out var maintained);
            if(em.HasBuffer<InstalledUpgrade>(school))
                foreach(var upgrade in em.GetBuffer<InstalledUpgrade>(school,true))
                {
                    if(maintained!=null&&upgrade.m_Upgrade==maintained.Entry)continue;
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
        internal int? BaselineOf(Entity school) => TryBaseline(school,out int baseline,out _)?baseline:(int?)null;
        internal bool TryGetState(Entity school,out CapacityState state)
        {
            state=default;
            if(!TryBaseline(school,out int baseline,out _)||!EntityManager.HasBuffer<Student>(school))return false;
            var em=EntityManager;var students=new HashSet<Entity>();
            foreach(var s in em.GetBuffer<Student>(school,true))
                if(ValidEntity(s.m_Student)&&!em.HasComponent<Temp>(s.m_Student))students.Add(s.m_Student);
            // Do not invent stats on failure. The actual native result is the authority.
            var prefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!UpgradeUtils.TryGetCombinedComponent(em,school,prefab,out SchoolData combined)||
                combined.m_StudentCapacity<0)return false;
            state=new CapacityState(baseline,combined.m_StudentCapacity,students.Count);
            return true;
        }
        internal bool TryAdjust(Entity school,int direction)
        {
            if(!Ready||!TryGetState(school,out var current))return false;
            int value=CapacityAdjustmentPolicy.Next(current.Effective,direction);
            return value!=current.Effective&&TrySetBatch(new Dictionary<Entity,int>{{school,value}},false);
        }
        internal bool TrySetBatch(IReadOnlyDictionary<Entity,int> requested,bool automatic)
        {
            if(!Ready||requested==null||requested.Count==0)return false;
            var before=new List<(Entity School,bool Had,int Offset,int Target,int Baseline,Resource[] Resources)>();
            try
            {
                foreach(var pair in requested.OrderBy(x=>x.Key.Index))
                {
                    if(!CapacityAdjustmentPolicy.InRange(pair.Value)||!TryGetState(pair.Key,out var current)||
                        (automatic&&!CapacityAdjustmentPolicy.SafeAutomatic(current.Enrolled,pair.Value))||
                        !TryBaseline(pair.Key,out int baseline,out var resources))return false;
                    if(pair.Value==current.Effective)continue;
                    bool had=EntityManager.HasComponent<AstCapacityOffset>(pair.Key);
                    int old=had?EntityManager.GetComponentData<AstCapacityOffset>(pair.Key).Offset:0;
                    before.Add((pair.Key,had,old,pair.Value,baseline,resources));
                }
                foreach(var plan in before)
                {
                    if(!Install(plan.School,plan.Baseline,plan.Target,plan.Resources))
                        throw new InvalidOperationException("native capacity/upkeep verification failed");
                    int offset=CapacityAdjustmentPolicy.Offset(plan.Baseline,plan.Target);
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
        private Dictionary<Resource,float> ReadModifiers(Entity school)
        {
            var result=new Dictionary<Resource,float>();
            using(var list=new NativeList<UpkeepModifierData>(Allocator.Temp))
            {
                CityServiceUpkeepSystem.GetUpkeepModifierData(list,GetBufferLookup<InstalledUpgrade>(true),
                    GetComponentLookup<PrefabRef>(true),GetBufferLookup<UpkeepModifierData>(true),school);
                foreach(var modifier in list)result[modifier.m_Resource]=modifier.m_Multiplier;
            }
            return result;
        }
        private bool NativeMatches(Entity school,int target,Resource[] resources,
            Dictionary<Resource,float> previous,float scale,SchoolData original)
        {
            var em=EntityManager;var prefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!UpgradeUtils.TryGetCombinedComponent(em,school,prefab,out SchoolData actual)||
                actual.m_StudentCapacity!=target||actual.m_EducationLevel!=original.m_EducationLevel||
                actual.m_GraduationModifier!=original.m_GraduationModifier||
                actual.m_StudentHealth!=original.m_StudentHealth||actual.m_StudentWellbeing!=original.m_StudentWellbeing)return false;
            var after=ReadModifiers(school);
            foreach(var resource in resources)
            {
                float beforeValue=previous.TryGetValue(resource,out var before)?before:1;
                float actualValue=after.TryGetValue(resource,out var now)?now:1;
                float expected=beforeValue*scale;
                if(float.IsNaN(actualValue)||float.IsInfinity(actualValue)||
                    Math.Abs(actualValue-expected)>Math.Max(.0001f,Math.Abs(expected)*.0001f))return false;
            }
            return true;
        }
        private bool Install(Entity school,int baseline,int target,Resource[] resources)
        {
            Detach(school);
            if(!ValidSchool(school)||baseline<=0||!CapacityAdjustmentPolicy.InRange(target))return false;
            var em=EntityManager;
            em.CompleteAllTrackedJobs();
            var originalPrefab=em.GetComponentData<PrefabRef>(school).m_Prefab;
            if(!UpgradeUtils.TryGetCombinedComponent(em,school,originalPrefab,out SchoolData original)||
                original.m_StudentCapacity!=baseline)return false;
            var previous=ReadModifiers(school);
            if(target==baseline)return NativeMatches(school,target,resources,previous,1f,original);
            var c=new Correction{Baseline=baseline,Effective=target,Delta=target-baseline,Resources=resources};
            try
            {
                // Disabled entities are excluded from ordinary ECS queries but are
                // addressable by ComponentLookup. The data entity deliberately has
                // no PrefabData/UIObjectData and the entry has no Owner/Building/
                // ServiceUpgrade, so native registry/visual/upgrade UI ignore them.
                c.Data=em.CreateEntity(ComponentType.ReadWrite<Unity.Entities.Disabled>(),ComponentType.ReadWrite<SchoolData>());
                em.SetComponentData(c.Data,new SchoolData{m_StudentCapacity=c.Delta});
                var modifiers=em.AddBuffer<UpkeepModifierData>(c.Data);
                float factor=(float)CapacityAdjustmentPolicy.CostMultiplier(baseline,target);
                foreach(var resource in resources)
                    modifiers.Add(new UpkeepModifierData{m_Resource=resource,m_Multiplier=factor});
                c.Entry=em.CreateEntity(ComponentType.ReadWrite<Unity.Entities.Disabled>(),ComponentType.ReadWrite<PrefabRef>());
                em.SetComponentData(c.Entry,new PrefabRef{m_Prefab=c.Data});
                c.AddedBuffer=!em.HasBuffer<InstalledUpgrade>(school);
                var installed=c.AddedBuffer?em.AddBuffer<InstalledUpgrade>(school):em.GetBuffer<InstalledUpgrade>(school);
                installed.Add(new InstalledUpgrade(c.Entry,0u));
                corrections[school]=c;
                if(NativeMatches(school,target,resources,previous,factor,original))return true;
            }
            catch(Exception e){Mod.Log.Error(e);}
            if(corrections.ContainsKey(school))Detach(school);
            else
            {
                RemoveEntry(school,c);
                Destroy(c.Entry);Destroy(c.Data);
            }
            return false;
        }
        private void RemoveEntry(Entity school,Correction c)
        {
            var em=EntityManager;
            if(!em.Exists(school)||!em.HasBuffer<InstalledUpgrade>(school))return;
            var buffer=em.GetBuffer<InstalledUpgrade>(school);
            for(int i=buffer.Length-1;i>=0;i--)
                if(buffer[i].m_Upgrade==c.Entry)buffer.RemoveAt(i);
            // A building which didn't support upgrades retains its original archetype.
            if(c.AddedBuffer&&buffer.Length==0)em.RemoveComponent<InstalledUpgrade>(school);
        }
        private void Destroy(Entity e)
        {if(e!=Entity.Null&&EntityManager.Exists(e))EntityManager.DestroyEntity(e);}
        private void Detach(Entity school)
        {
            if(!corrections.TryGetValue(school,out var c))return;
            RemoveEntry(school,c);
            Destroy(c.Entry);Destroy(c.Data);
            corrections.Remove(school);
        }
        private void DetachAll()
        {
            foreach(var school in corrections.Keys.ToArray())Detach(school);
        }
        private void Fail(string reason)
        {
            faulted=true;
            try{DetachAll();}catch(Exception e){Mod.Log.Error(e);}
            Mod.Log.Warn("AST capacity disabled: "+reason);
        }
        [Preserve] protected override void OnDestroy()
        {
            ready=false;DetachAll();Mod.RestoreCapacityCorrections=null;base.OnDestroy();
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
