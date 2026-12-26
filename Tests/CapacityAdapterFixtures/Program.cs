using System;
using System.Collections.Generic;
using System.Linq;
using AdvancedSchoolTab;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
using Game.Companies;
using Game.City;
using Game.Economy;
using Game.Prefabs;
using Game.Serialization;
using Game.Simulation;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using School=Game.Buildings.School;

static class Program
{
    static int checks;
    static void Assert(bool condition,string message)
    {
        if(!condition)throw new Exception("FAIL: "+message);
        checks++;
    }
    static void Near(float value,float expected,string name)=>Assert(Math.Abs(value-expected)<.0001f,name+" (actual "+value+", expected "+expected+")");

    sealed class Fixture
    {
        public readonly World World=new World();
        public EntityManager Em=>World.EntityManager;
        public AstCapacitySystem System{get;}
        public Fixture()
        {
            UnityEngine.Time.realtimeSinceStartupAsDouble=0;
            System=World.GetOrCreateSystemManaged<AstCapacitySystem>();
            System.FixtureLoaded();
        }
        public Entity Prefab(int capacity,int education=1)
        {
            var prefab=Em.CreateEntity();
            Em.AddComponentData(prefab,new SchoolData{m_StudentCapacity=capacity,m_EducationLevel=education});
            Em.AddComponentData(prefab,new PrefabData{m_Index=prefab.Index});
            Em.AddComponentData(prefab,new WorkplaceData{m_MaxWorkers=16,m_MinimumWorkersLimit=8,m_EveningShiftProbability=.25f,m_NightShiftProbability=.125f});
            Em.AddBuffer<ServiceUpkeepData>(prefab).Add(new ServiceUpkeepData{m_Upkeep=new ResourceStack{m_Resource=Resource.Money,m_Amount=100}});
            return prefab;
        }
        public Entity School(Entity prefab,int enrolled=0,bool hasUpgrades=false)
        {
            var school=Em.CreateEntity();
            Em.AddComponentData(school,new School());
            Em.AddComponentData(school,new Building());
            Em.AddComponentData(school,new WorkProvider{m_MaxWorkers=16});
            Em.AddComponentData(school,new PrefabRef{m_Prefab=prefab});
            var students=Em.AddBuffer<Student>(school);
            for(var i=0;i<enrolled;i++)students.Add(new Student{m_Student=Em.CreateEntity()});
            if(hasUpgrades)Em.AddBuffer<InstalledUpgrade>(school);
            return school;
        }
        public Entity Upgrade(Entity school,int capacity,bool active,float upkeep=1)
        {
            var data=Prefab(capacity);
            Em.GetBuffer<ServiceUpkeepData>(data).Add(new ServiceUpkeepData{m_Upkeep=new ResourceStack{m_Resource=Resource.Food,m_Amount=50}});
            if(upkeep!=1)
            {
                var buffer=Em.AddBuffer<UpkeepModifierData>(data);
                buffer.Add(new UpkeepModifierData{m_Resource=Resource.Money,m_Multiplier=upkeep});
                buffer.Add(new UpkeepModifierData{m_Resource=Resource.Food,m_Multiplier=upkeep});
            }
            var item=Em.CreateEntity();Em.AddComponentData(item,new PrefabRef{m_Prefab=data});
            var upgrades=Em.HasBuffer<InstalledUpgrade>(school)?Em.GetBuffer<InstalledUpgrade>(school):Em.AddBuffer<InstalledUpgrade>(school);
            upgrades.Add(new InstalledUpgrade(item,active?0u:1u<<(int)BuildingOption.Inactive));
            return item;
        }
        public int NativeCapacity(Entity school)
        {
            if(!UpgradeUtils.TryGetCombinedComponent(Em,school,Em.GetComponentData<PrefabRef>(school).m_Prefab,out SchoolData data))
                throw new Exception("native mock capacity read failed");
            return data.m_StudentCapacity;
        }
        public float NativeUpkeep(Entity school,Resource resource)
        {
            using var list=new NativeList<UpkeepModifierData>(Allocator.Temp);
            CityServiceUpkeepSystem.GetUpkeepModifierData(list,new BufferLookup<InstalledUpgrade>(Em),new ComponentLookup<PrefabRef>(Em),new BufferLookup<UpkeepModifierData>(Em),school);
            return list.Where(x=>x.m_Resource==resource).Select(x=>x.m_Multiplier).DefaultIfEmpty(1).Single();
        }
        public int RawUpkeep(Entity school,Resource resource)
        {
            using var list=new NativeList<ServiceUpkeepData>(Allocator.Temp);
            CityServiceUpkeepSystem.GetUpkeepWithUsageScale(list,new BufferLookup<ServiceUpkeepData>(Em),new BufferLookup<InstalledUpgrade>(Em),
                new ComponentLookup<PrefabRef>(Em),new ComponentLookup<ServiceUsage>(Em),school,Em.GetComponentData<PrefabRef>(school).m_Prefab,false);
            return list.Where(x=>x.m_Upkeep.m_Resource==resource).Sum(x=>x.m_Upkeep.m_Amount);
        }
        public int WorkerLimit(Entity school)=>Em.GetComponentData<WorkProvider>(school).m_MaxWorkers;
        public void Tick(){UnityEngine.Time.realtimeSinceStartupAsDouble+=1;System.FixtureTick();}
    }

    sealed class Buffer:IWriter,IReader
    {
        public int Stored;public int Writes;
        public void Write(int value){Stored=value;Writes++;}
        public void Read(out int value)=>value=Stored;
    }
    static void IsolatedCapacityAndUpkeep()
    {
        var f=new Fixture();var basePrefab=f.Prefab(1000);
        var school=f.School(basePrefab,120,true);var other=f.School(basePrefab,100);
        var active=f.Upgrade(school,500,true,.8f);
        var inactive=f.Upgrade(school,800,false,2f);
        Assert(f.World.GetOrCreateSystemManaged<SerializerSystem>().IsDirty,"serializer dirty at system creation");
        Assert(f.System.Ready,"loaded system ready");
        Assert(f.System.TryGetState(school,out var initial)&&initial.Baseline==1500&&initial.Effective==1500&&initial.Enrolled==120,"active extension summed, inactive extension excluded");
        Near(f.NativeUpkeep(school,Resource.Money),.8f,"existing money modifier");
        Assert(f.System.TryAdjust(school,+1),"manual +100 succeeds");
        Assert(f.NativeCapacity(school)==1600,"native selected school +100");
        Assert(f.NativeCapacity(other)==1000,"shared-prefab other school unchanged");
        Assert(f.Em.GetComponentData<SchoolData>(basePrefab).m_StudentCapacity==1000,"shared prefab unchanged");
        Assert(f.Em.GetComponentData<AstCapacityOffset>(school).Offset==100,"base-relative offset saved");
        Near(f.NativeUpkeep(school,Resource.Money),.8f,"vanilla modifier unchanged, never double-scale");
        Near(f.NativeUpkeep(school,Resource.Food),.8f,"active extension resource modifier unchanged");
        Assert(Math.Abs(f.RawUpkeep(school,Resource.Money)-224)<=2,"raw money includes base + active + inactive and changes proportionally");
        Assert(f.RawUpkeep(school,Resource.Food)==53,"raw active resource upkeep changes proportionally");
        Assert(f.RawUpkeep(other,Resource.Money)==100,"neighbor raw cash intact");
        Assert(f.WorkerLimit(school)==26,"native minimum staff count scales");

        Near(f.NativeUpkeep(other,Resource.Money),1,"other school upkeep unchanged");
        Assert(f.Em.DisabledEntities==8,"one capacity pair and per-source cost pairs");
        Assert(f.Em.GetBuffer<InstalledUpgrade>(school).Length==6,"real upgrades and separate cost aliases retained");
        Assert(f.System.TryGetState(school,out var state)&&state.Enrolled==120&&state.Baseline==1500&&state.Effective==1600,"readback through real adapter");
        Assert(f.System.TryAdjust(school,-1)&&f.NativeCapacity(school)==1500,"return to native baseline");
        Assert(!f.Em.HasComponent<AstCapacityOffset>(school)&&f.Em.DisabledEntities==0,"no offset/ghost remains at baseline");
        Assert(f.Em.GetBuffer<InstalledUpgrade>(school).Select(x=>x.m_Upgrade).SequenceEqual(new[]{active,inactive}),"real upgrade order preserved");
    }
    static void ClampAndGuard()
    {
        var f=new Fixture();var low=f.School(f.Prefab(300));var high=f.School(f.Prefab(9950));
        Assert(f.System.TryAdjust(low,-1)&&f.NativeCapacity(low)==250,"manual lower clamp 250");
        Assert(!f.System.TryAdjust(low,-1),"manual lower bound no-op");
        Assert(f.System.TryAdjust(high,+1)&&f.NativeCapacity(high)==10000,"manual upper clamp 10000");
        Assert(!f.System.TryAdjust(high,+1),"manual upper bound no-op");
        Assert(!f.System.TryAdjust(low,2),"reject invalid direction");
        Assert(!f.System.TrySetBatch(new Dictionary<Entity,int>{{low,249}},false),"reject out-of-range batch");
        Assert(f.NativeCapacity(low)==250,"invalid input leaves existing correction");
        var crowded=f.School(f.Prefab(1000),500);
        Assert(!f.System.TrySetBatch(new Dictionary<Entity,int>{{crowded,400}},true),"automatic cannot reduce below current enrollment");
        Assert(!f.Em.HasComponent<AstCapacityOffset>(crowded),"automatic guard leaves no offset");
        Assert(f.NativeCapacity(crowded)==1000,"rejected recommendation no native mutation");
        Assert(f.System.TrySetBatch(new Dictionary<Entity,int>{{crowded,600}},true),"safe automatic recommendation accepted");
        Assert(f.NativeCapacity(crowded)==600&&f.Em.GetBuffer<Student>(crowded).Length==500,"automatic does not truncate student list");
    }
    static void UniversityBoundsAndRestore()
    {
        var f=new Fixture();var p=f.Prefab(17500,4);var u=f.School(p);var other=f.School(p);
        var low=f.School(f.Prefab(800,4));var high=f.School(f.Prefab(29950,4));
        var lower=f.School(f.Prefab(9950,3));
        Assert(f.System.TryAdjust(u,-1)&&f.NativeCapacity(u)==17400,"university first decrease is 100, not clamped to 10000");
        Assert(f.System.TryAdjust(u,+1)&&f.NativeCapacity(u)==17500,"university increment restores above old cap");
        Assert(f.System.TryAdjust(low,-1)&&f.NativeCapacity(low)==750&&!f.System.TryAdjust(low,-1),"university min endpoint");
        Assert(f.System.TryAdjust(high,+1)&&f.NativeCapacity(high)==30000&&!f.System.TryAdjust(high,+1),"university max endpoint");
        Assert(f.System.TryAdjust(lower,+1)&&f.NativeCapacity(lower)==10000&&!f.System.TryAdjust(lower,+1),"college max unchanged");
        Assert(!f.System.TrySetBatch(new Dictionary<Entity,int>{{u,30001}},false),"university outside range rejected");
        Assert(!f.System.TrySetBatch(new Dictionary<Entity,int>{{u,749}},false),"university below 750 rejected");
        Assert(!f.System.TrySetBatch(new Dictionary<Entity,int>{{lower,20000}},true),"college cannot get university recommendation");
        Assert(f.System.TrySetBatch(new Dictionary<Entity,int>{{u,25000}},true),"university auto target over 10000 accepted");
        Assert(f.NativeCapacity(u)==25000&&f.RawUpkeep(u,Resource.Money)==143&&f.WorkerLimit(u)==11,"above old cap native cash and staff proportional");
        Assert(f.NativeCapacity(other)==17500&&f.RawUpkeep(other,Resource.Money)==100,"same prefab school isolated");
        Assert(f.Em.GetComponentData<AstCapacityOffset>(u).Offset==7500,"saved signed delta retains target above old cap");
        var save=f.World.GetOrCreateSystemManaged<SaveGameSystem>();save.Enabled=true;
        f.World.GetOrCreateSystemManaged<AstCapacityBeforeSave>().FixtureTick();
        Assert(f.NativeCapacity(u)==17500&&f.RawUpkeep(u,Resource.Money)==100&&f.Em.DisabledEntities==0,"save cleans higher limits to baseline");
        save.Enabled=false;f.Tick();
        Assert(f.NativeCapacity(u)==25000&&f.RawUpkeep(u,Resource.Money)==143,"restore keeps university target above old cap");
        f.System.FixtureDestroy();
    }
    static void SaveAndRestore()
    {
        var f=new Fixture();var school=f.School(f.Prefab(1000));
        Assert(!f.Em.HasBuffer<InstalledUpgrade>(school),"initial archetype lacks installed upgrade buffer");
        Assert(f.System.TryAdjust(school,+1)&&f.NativeCapacity(school)==1100,"first native correction");
        var saved=f.Em.GetComponentData<AstCapacityOffset>(school);
        var serializer=new Buffer();saved.Serialize(serializer);
        Assert(serializer.Writes==1&&serializer.Stored==100,"serialized value only signed offset");
        var loaded=new AstCapacityOffset();loaded.Deserialize(serializer);
        Assert(loaded.Offset==100,"offset roundtrips");
        var save=f.World.GetOrCreateSystemManaged<SaveGameSystem>();
        save.Enabled=true;
        var before=f.World.GetOrCreateSystemManaged<AstCapacityBeforeSave>();before.FixtureTick();
        Assert(f.Em.DisabledEntities==0&&!f.Em.HasBuffer<InstalledUpgrade>(school),"before-save detaches runtime-only entities and added buffer");
        Assert(f.Em.HasComponent<AstCapacityOffset>(school)&&f.Em.GetComponentData<AstCapacityOffset>(school).Offset==100,"durable offset retained for serializer");
        Assert(f.NativeCapacity(school)==1000&&!f.System.Ready,"save mode exposes native baseline and blocks writes");
        Assert(f.RawUpkeep(school,Resource.Money)==100&&f.WorkerLimit(school)==16,"serialized native cash/workforce restore baseline");
        f.Tick();Assert(f.Em.DisabledEntities==0&&!f.System.TryAdjust(school,+1),"do not reattach while saving");
        save.Enabled=false;f.Tick();
        Assert(f.NativeCapacity(school)==1100&&f.Em.DisabledEntities==4&&f.System.Ready,"save complete restores correction");
        Assert(f.RawUpkeep(school,Resource.Money)==110&&f.WorkerLimit(school)==9,"reapplies transient economy after save");
        f.System.FixturePreload();
        Assert(f.NativeCapacity(school)==1000&&f.Em.DisabledEntities==0,"city preload detaches all ghosts");
        f.System.FixtureLoaded();f.Tick();
        Assert(f.NativeCapacity(school)==1100&&f.Em.DisabledEntities==4,"city load restores persisted offset");
        var shop=f.World.GetOrCreateSystemManaged<ToolSystem>();
        shop.activeTool=new ObjectToolSystem{isUpgradeMode=true};
        f.Tick();
        Assert(f.NativeCapacity(school)==1000&&!f.System.Ready&&f.Em.DisabledEntities==0,"editing suspend restores baseline and blocks writes");
        shop.activeTool=null;
        f.Tick();Assert(f.NativeCapacity(school)==1100&&f.System.Ready,"editing complete reattaches correction");
        f.System.FixtureDestroy();
        Assert(f.NativeCapacity(school)==1000&&f.Em.DisabledEntities==0,"system destroy removes ghosts");
        Assert(f.RawUpkeep(school,Resource.Money)==100&&f.WorkerLimit(school)==16,"baseline native upkeep and staffing restored");
    }
    static void BatchFailClosed(bool upkeep)
    {
        var f=new Fixture();var prefab=f.Prefab(1000);
        var a=f.School(prefab);var b=f.School(prefab);
        Assert(f.System.TryAdjust(a,+1),"prior offset established before batch");
        var old=f.Em.GetComponentData<AstCapacityOffset>(a).Offset;
        if(upkeep)f.Em.RejectUpkeepFor=b;else f.Em.RejectCapacityFor=b;
        Assert(!f.System.TrySetBatch(new Dictionary<Entity,int>{{a,1300},{b,1500}},true),
            upkeep?"bulk upkeep readback failure rejects transaction":"bulk capacity readback failure rejects transaction");
        Assert(f.System.Faulted&&!f.System.Ready,"failed native verification faults adapter");
        Assert(f.Em.GetComponentData<AstCapacityOffset>(a).Offset==old&&!f.Em.HasComponent<AstCapacityOffset>(b),"rollback restores saved offsets for whole transaction");
        Assert(f.Em.DisabledEntities==0&&!f.Em.HasBuffer<InstalledUpgrade>(a)&&!f.Em.HasBuffer<InstalledUpgrade>(b),"fail closed removes both transient corrections");
        Assert(f.NativeCapacity(a)==1000&&f.NativeCapacity(b)==1000,"native school baselines restored on fault");
        Assert(!f.System.TryAdjust(a,+1),"fail-closed blocks later mutations");
    }

    static void RealCashAndStaffRegression()
    {
        var f=new Fixture();var p=f.Prefab(2000);var a=f.School(p,0,true);var b=f.School(p,0,true);
        f.Em.SetComponentData(p,new WorkplaceData{m_MaxWorkers=15,m_MinimumWorkersLimit=15});
        f.Em.GetBuffer<ServiceUpkeepData>(p)[0]=new ServiceUpkeepData{m_Upkeep=new ResourceStack{m_Resource=Resource.Money,m_Amount=15607}};
        var staff=f.Em.AddBuffer<Employee>(a);
        for(int i=0;i<15;i++)staff.Add(new Employee{m_Worker=f.Em.CreateEntity()});
        Assert(f.System.TrySetBatch(new Dictionary<Entity,int>{{a,250}},false),"250 seats applied");
        Assert(staff.Length==15,"existing employees are not directly removed; native labor simulation handles departures");
        var alias=f.Em.GetBuffer<InstalledUpgrade>(a).Select(x=>f.Em.GetComponentData<PrefabRef>(x.m_Upgrade).m_Prefab)
            .Single(x=>f.Em.HasBuffer<ServiceUpkeepData>(x));
        Assert(f.Em.GetComponentData<PrefabData>(alias).m_Index==f.Em.GetComponentData<PrefabData>(p).m_Index,"cash alias has original display identity");
        Assert(f.Em.HasComponent<Disabled>(alias)&&!f.Em.HasComponent<SchoolData>(alias),"cash alias cannot count as a school");
        Assert(f.RawUpkeep(a,Resource.Money)==1951,"cash uses scaled raw upkeep, not the modifier");
        Assert(f.RawUpkeep(b,Resource.Money)==15607,"untouched identical school unchanged");
        Assert(f.WorkerLimit(a)==2,"staff minimum 15 to 2");
        Assert(f.System.TrySetBatch(new Dictionary<Entity,int>{{a,3000}},true),"3000 optimization applies same adapter");
        Assert(f.RawUpkeep(a,Resource.Money)==23411&&f.WorkerLimit(a)==23,"cash and staffing increase from baseline rather than compounding");
        Assert(f.System.TrySetBatch(new Dictionary<Entity,int>{{a,2000}},false),"baseline reset");
        Assert(f.RawUpkeep(a,Resource.Money)==15607&&f.WorkerLimit(a)==15,"reset restores raw costs and staff");
    }
    static void EconomicChangesAndUsage()
    {
        var f=new Fixture();var p=f.Prefab(1000);var a=f.School(p);
        f.Em.AddComponentData(a,new ServiceUsage{m_Usage=.5f});
        f.Em.GetBuffer<ServiceUpkeepData>(p).Add(new ServiceUpkeepData{m_ScaleWithUsage=true,m_Upkeep=new ResourceStack{m_Resource=Resource.Food,m_Amount=80}});
        Assert(f.System.TrySetBatch(new Dictionary<Entity,int>{{a,500}},false),"usage-dependent correction installs");
        Assert(f.RawUpkeep(a,Resource.Food)==20,"50% service usage and 50% capacity apply once each");
        f.Em.SetComponentData(a,new ServiceUsage{m_Usage=.75f});f.Tick();
        Assert(f.RawUpkeep(a,Resource.Food)==30,"usage change updates alias without reapplying capacity");
        f.Em.GetBuffer<ServiceUpkeepData>(p)[0]=new ServiceUpkeepData{m_Upkeep=new ResourceStack{m_Resource=Resource.Money,m_Amount=300}};
        f.Tick();Assert(f.RawUpkeep(a,Resource.Money)==150,"native base cost change rebuilds raw correction");
        Assert(f.NativeCapacity(a)==500,"capacity stable after economics update");
        f.System.FixturePreload();Assert(f.RawUpkeep(a,Resource.Money)==300&&f.Em.DisabledEntities==0,"all aliases detached at preload");
    }
    static void DisableWithEconomicAliases()
    {
        var f=new Fixture();var p=f.Prefab(1000);
        var a=f.School(p,0,true);var b=f.School(p,0,false);
        var upgrade=f.Upgrade(a,100,true);
        var realData=f.Em.GetComponentData<PrefabRef>(upgrade).m_Prefab;
        var originalCash=f.RawUpkeep(a,Resource.Money);
        Assert(f.System.TrySetBatch(new Dictionary<Entity,int>{{a,550},{b,500}},false),"two schools adjusted");
        var ghosts=f.Em.GetBuffer<InstalledUpgrade>(a).Where(x=>x.m_Upgrade!=upgrade).Select(x=>x.m_Upgrade)
            .Concat(f.Em.GetBuffer<InstalledUpgrade>(b).Select(x=>x.m_Upgrade)).ToArray();
        var ghostData=ghosts.Select(x=>f.Em.GetComponentData<PrefabRef>(x).m_Prefab).ToArray();
        var save=f.World.GetOrCreateSystemManaged<SaveGameSystem>();save.Enabled=true;
        f.World.GetOrCreateSystemManaged<AstCapacityBeforeSave>().FixtureTick();
        Assert(ghosts.Concat(ghostData).All(x=>!f.Em.Exists(x)),"all synthetic references and alias entities destroyed before serializer");
        Assert(f.Em.GetBuffer<InstalledUpgrade>(a).Select(x=>x.m_Upgrade).SequenceEqual(new[]{upgrade}),"original real upgrade only at serialization");
        Assert(!f.Em.HasBuffer<InstalledUpgrade>(b)&&f.Em.Exists(realData),"unmodified archetype and native prefab preserved");
        Assert(f.RawUpkeep(a,Resource.Money)==originalCash&&f.RawUpkeep(b,Resource.Money)==100,"vanilla cash restored at serialization");
        Assert(f.WorkerLimit(a)==16&&f.WorkerLimit(b)==16,"vanilla workforce restored at serialization");
        save.Enabled=false;f.Tick();
        Assert(f.NativeCapacity(a)==550&&f.RawUpkeep(a,Resource.Money)==100,"offset reconstructs native economics after save");
        Mod.Loaded=false;
        try
        {
            Mod.RestoreCapacityCorrections?.Invoke();
            Assert(!f.System.Ready&&!f.System.TryAdjust(a,1),"unloaded mod rejects stale UI capacity command");
            Assert(f.Em.DisabledEntities==0&&!f.Em.HasBuffer<InstalledUpgrade>(b),"all runtime-only aliases removed on unload");
            Assert(f.RawUpkeep(a,Resource.Money)==originalCash&&f.RawUpkeep(b,Resource.Money)==100,"vanilla cash restored on unload");
            Assert(f.WorkerLimit(a)==16&&f.WorkerLimit(b)==16,"vanilla staffing restored on unload");
            f.Tick();Assert(f.Em.DisabledEntities==0&&f.NativeCapacity(a)==1100,"unloaded system never reattaches aliases");
            // Model an unmodded loader dropping the single custom offset.
            // This is not an assertion of the real game's unknown-type handling.
            f.Em.RemoveComponent<AstCapacityOffset>(a);f.Em.RemoveComponent<AstCapacityOffset>(b);
            Assert(f.NativeCapacity(a)==1100&&f.NativeCapacity(b)==1000,"offset absent: original school specs still readable");
            Assert(f.Em.Exists(upgrade)&&f.Em.Exists(realData),"real extensions survive disable");
        }
        finally{Mod.Loaded=true;}
    }
    static void Main()
    {
        IsolatedCapacityAndUpkeep();ClampAndGuard();UniversityBoundsAndRestore();SaveAndRestore();BatchFailClosed(false);BatchFailClosed(true);RealCashAndStaffRegression();EconomicChangesAndUsage();DisableWithEconomicAliases();
        Console.WriteLine("AST capacity adapter fixtures: "+checks+" checks passed (explicit mock ECS/native shapes; NOT game SDK).");
    }
}
