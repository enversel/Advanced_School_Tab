using System;
using System.Collections.Generic;
using System.Linq;
using AdvancedSchoolTab;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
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
            Em.AddBuffer<ServiceUpkeepData>(prefab).Add(new ServiceUpkeepData{m_Upkeep=new ResourceStack{m_Resource=Resource.Money,m_Amount=100}});
            return prefab;
        }
        public Entity School(Entity prefab,int enrolled=0,bool hasUpgrades=false)
        {
            var school=Em.CreateEntity();
            Em.AddComponentData(school,new School());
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
            if(!UpgradeUtils.TryGetCombinedComponent(Em,school,Em.GetComponentData<PrefabRef>(school).m_Prefab,out var data))
                throw new Exception("native mock capacity read failed");
            return data.m_StudentCapacity;
        }
        public float NativeUpkeep(Entity school,Resource resource)
        {
            using var list=new NativeList<UpkeepModifierData>(Allocator.Temp);
            CityServiceUpkeepSystem.GetUpkeepModifierData(list,new BufferLookup<InstalledUpgrade>(Em),new ComponentLookup<PrefabRef>(Em),new BufferLookup<UpkeepModifierData>(Em),school);
            return list.Where(x=>x.m_Resource==resource).Select(x=>x.m_Multiplier).DefaultIfEmpty(1).Single();
        }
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
        Near(f.NativeUpkeep(school,Resource.Money),.8f*1600f/1500,"money adjustment preserves previous factor");
        Near(f.NativeUpkeep(school,Resource.Food),.8f*1600f/1500,"active extension resource factor");
        Near(f.NativeUpkeep(other,Resource.Money),1,"other school upkeep unchanged");
        Assert(f.Em.DisabledEntities==2,"one data + one entry ghost");
        Assert(f.Em.GetBuffer<InstalledUpgrade>(school).Length==3,"real upgrades retained plus one correction");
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
        f.Tick();Assert(f.Em.DisabledEntities==0&&!f.System.TryAdjust(school,+1),"do not reattach while saving");
        save.Enabled=false;f.Tick();
        Assert(f.NativeCapacity(school)==1100&&f.Em.DisabledEntities==2&&f.System.Ready,"save complete restores correction");
        f.System.FixturePreload();
        Assert(f.NativeCapacity(school)==1000&&f.Em.DisabledEntities==0,"city preload detaches all ghosts");
        f.System.FixtureLoaded();f.Tick();
        Assert(f.NativeCapacity(school)==1100&&f.Em.DisabledEntities==2,"city load restores persisted offset");
        var shop=f.World.GetOrCreateSystemManaged<ToolSystem>();
        shop.activeTool=new ObjectToolSystem{isUpgradeMode=true};
        f.Tick();
        Assert(f.NativeCapacity(school)==1000&&!f.System.Ready&&f.Em.DisabledEntities==0,"editing suspend restores baseline and blocks writes");
        shop.activeTool=null;
        f.Tick();Assert(f.NativeCapacity(school)==1100&&f.System.Ready,"editing complete reattaches correction");
        f.System.FixtureDestroy();
        Assert(f.NativeCapacity(school)==1000&&f.Em.DisabledEntities==0,"system destroy removes ghosts");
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

    static void Main()
    {
        IsolatedCapacityAndUpkeep();ClampAndGuard();SaveAndRestore();BatchFailClosed(false);BatchFailClosed(true);
        Console.WriteLine("AST capacity adapter fixtures: "+checks+" checks passed (explicit mock ECS/native shapes; NOT game SDK).");
    }
}
