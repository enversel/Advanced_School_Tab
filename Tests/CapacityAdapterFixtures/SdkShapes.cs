// Explicit, executable TEST-ONLY model of the ECS/native calls used by
// AstCapacitySystem. Not the game SDK or proof of SDK binary compatibility,
// save ordering, job safety, or behavior in a real CS2 scene. Native responses
// can be intentionally invalidated to verify the mod's fail-closed paths.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Entities;

namespace Colossal.Serialization.Entities
{
    public enum Purpose { SaveGame }
    public interface IWriter {void Write(int value);}
    public interface IReader {void Read(out int value);}
    public interface ISerializable
    {
        void Serialize<TWriter>(TWriter writer) where TWriter:IWriter;
        void Deserialize<TReader>(TReader reader) where TReader:IReader;
    }
}
namespace UnityEngine.Scripting
{
    [AttributeUsage(AttributeTargets.All)] public sealed class PreserveAttribute:Attribute {}
}
namespace UnityEngine
{
    public static class Time {public static double realtimeSinceStartupAsDouble;}
}
namespace Unity.Collections
{
    public enum Allocator {Temp}
    public sealed class NativeArray<T>:IDisposable,IEnumerable<T>
    {
        private readonly T[] values;
        public NativeArray(T[] items){values=items;}
        public int Length=>values.Length;
        public T this[int i]=>values[i];
        public IEnumerator<T> GetEnumerator()=>((IEnumerable<T>)values).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
        public void Dispose(){}
    }
    public sealed class NativeList<T>:IDisposable,IEnumerable<T>
    {
        private readonly List<T> values=new List<T>();
        public NativeList(Allocator a){}
        public void Add(T value)=>values.Add(value);
        public IEnumerator<T> GetEnumerator()=>values.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
        public void Dispose(){}
    }
}
namespace Unity.Entities
{
    public interface IComponentData {}
    public struct Disabled {}
    public readonly record struct Entity(int Index,int Version)
    {
        public static Entity Null=>default;
    }
    public readonly record struct ComponentType(Type Type)
    {
        public static ComponentType ReadOnly<T>()=>new(typeof(T));
        public static ComponentType ReadWrite<T>()=>new(typeof(T));
    }
    public sealed class EntityQueryDesc
    {
        public ComponentType[] All=Array.Empty<ComponentType>();
        public ComponentType[] None=Array.Empty<ComponentType>();
    }
    public sealed class DynamicBuffer<T>:IEnumerable<T>
    {
        private readonly List<T> items=new();
        public int Length=>items.Count;
        public T this[int i]{get=>items[i];set=>items[i]=value;}
        public void Add(T item)=>items.Add(item);
        public void RemoveAt(int i)=>items.RemoveAt(i);
        public IEnumerator<T> GetEnumerator()=>items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }
    public readonly struct BufferLookup<T>
    {
        internal readonly EntityManager Manager;
        internal BufferLookup(EntityManager manager){Manager=manager;}
        public bool HasBuffer(Entity entity)=>Manager.HasBuffer<T>(entity);
        public DynamicBuffer<T> this[Entity entity]=>Manager.GetBuffer<T>(entity);
    }
    public readonly struct ComponentLookup<T>
    {
        internal readonly EntityManager Manager;
        internal ComponentLookup(EntityManager manager){Manager=manager;}
        public bool HasComponent(Entity entity)=>Manager.HasComponent<T>(entity);
        public T this[Entity entity]=>Manager.GetComponentData<T>(entity);
    }
    public sealed class EntityManager
    {
        private readonly Dictionary<Entity,Dictionary<Type,object>> entities=new();
        private int next=1;
        public Entity RejectCapacityFor {get;set;}
        public Entity RejectUpkeepFor {get;set;}
        public int CompletedJobs {get;private set;}
        public Entity CreateEntity(params ComponentType[] types)
        {
            Entity e=new Entity(next++,1);
            entities.Add(e,types.ToDictionary(t=>t.Type,t=>Activator.CreateInstance(t.Type)));
            return e;
        }
        public bool Exists(Entity e)=>entities.ContainsKey(e);
        public bool HasComponent<T>(Entity e)=>Has(e,typeof(T));
        public bool HasBuffer<T>(Entity e)=>Has(e,typeof(T))&&entities[e][typeof(T)] is DynamicBuffer<T>;
        private bool Has(Entity e,Type type)=>entities.TryGetValue(e,out var row)&&row.ContainsKey(type);
        public void AddComponentData<T>(Entity e,T data)=>entities[e].Add(typeof(T),data);
        public void SetComponentData<T>(Entity e,T data)
        {
            if(!HasComponent<T>(e))throw new InvalidOperationException("Missing component: "+typeof(T).Name);
            entities[e][typeof(T)]=data;
        }
        public T GetComponentData<T>(Entity e)=>(T)entities[e][typeof(T)];
        public void RemoveComponent<T>(Entity e)=>entities[e].Remove(typeof(T));
        public DynamicBuffer<T> AddBuffer<T>(Entity e)
        {
            var buffer=new DynamicBuffer<T>();
            entities[e].Add(typeof(T),buffer);
            return buffer;
        }
        public DynamicBuffer<T> GetBuffer<T>(Entity e,bool readOnly=false)=>(DynamicBuffer<T>)entities[e][typeof(T)];
        public void DestroyEntity(Entity e)=>entities.Remove(e);
        public void CompleteAllTrackedJobs()=>CompletedJobs++;
        public Entity[] Query(EntityQueryDesc desc)=>entities.Keys.Where(e=>!HasComponent<Disabled>(e)&&
            desc.All.All(t=>Has(e,t.Type))&&desc.None.All(t=>!Has(e,t.Type))).ToArray();
        public int DisabledEntities=>entities.Keys.Count(e=>HasComponent<Disabled>(e));
    }
    public sealed class EntityQuery
    {
        private readonly EntityManager manager;private readonly EntityQueryDesc desc;
        internal EntityQuery(EntityManager manager,EntityQueryDesc desc){this.manager=manager;this.desc=desc;}
        public Unity.Collections.NativeArray<Entity> ToEntityArray(Unity.Collections.Allocator allocator)=>new(manager.Query(desc));
    }
    public sealed class World
    {
        public EntityManager EntityManager {get;}=new EntityManager();
        private readonly Dictionary<Type,object> systems=new();
        public T GetOrCreateSystemManaged<T>() where T:class,new()
        {
            if(systems.TryGetValue(typeof(T),out var existing))return (T)existing;
            var system=new T();systems.Add(typeof(T),system);
            if(system is Game.GameSystemBase game)game.FixtureCreate(this);
            return system;
        }
    }
}
namespace Game
{
    public enum GameMode {Game,Editor}
    public abstract class GameSystemBase
    {
        protected World World {get;private set;}
        protected EntityManager EntityManager=>World.EntityManager;
        protected EntityQuery GetEntityQuery(EntityQueryDesc desc)=>new EntityQuery(EntityManager,desc);
        protected BufferLookup<T> GetBufferLookup<T>(bool readOnly)=>new BufferLookup<T>(EntityManager);
        protected ComponentLookup<T> GetComponentLookup<T>(bool readOnly)=>new ComponentLookup<T>(EntityManager);
        protected virtual void OnCreate(){}
        protected virtual void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose,GameMode gameMode){}
        protected virtual void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose,GameMode gameMode){}
        protected virtual void OnUpdate(){}
        protected virtual void OnDestroy(){}
        public void FixtureCreate(World world){World=world;OnCreate();}
        public void FixturePreload(GameMode mode=GameMode.Game)=>OnGamePreload(Colossal.Serialization.Entities.Purpose.SaveGame,mode);
        public void FixtureLoaded(GameMode mode=GameMode.Game)=>OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose.SaveGame,mode);
        public void FixtureTick()=>OnUpdate();
        public void FixtureDestroy()=>OnDestroy();
    }
}
namespace Game.Common
{
    public struct Deleted {}
    public struct Owner {}
}
namespace Game.Tools
{
    public struct Temp {}
    public class ToolSystem {public object activeTool;}
    public sealed class ObjectToolSystem
    {
        public enum Mode {Create,Move}
        public Mode actualMode;
        public bool isUpgradeMode;
    }
}
namespace Game.Serialization
{
    public sealed class SaveGameSystem {public bool Enabled;}
    public sealed class SerializerSystem {public bool IsDirty;public void SetDirty()=>IsDirty=true;}
}
namespace Game.Economy
{
    public enum Resource {NoResource,Money,Food}
    public struct ResourceStack {public Resource m_Resource;public int m_Amount;}
}
namespace Game.Buildings
{
    public struct School {}
    public struct Student {public Entity m_Student;}
    public struct InstalledUpgrade
    {
        public Entity m_Upgrade;public uint m_OptionMask;
        public InstalledUpgrade(Entity entity,uint mask){m_Upgrade=entity;m_OptionMask=mask;}
    }
    public enum BuildingOption {Inactive=1}
    public static class BuildingUtils {public static bool CheckOption(InstalledUpgrade upgrade,BuildingOption option)=>(upgrade.m_OptionMask&(1u<<(int)option))!=0;}
}
namespace Game.Prefabs
{
    using Game.Buildings;
    using Game.Economy;
    public struct PrefabRef {public Entity m_Prefab;}
    public struct SchoolData
    {
        public int m_StudentCapacity,m_EducationLevel;
        public float m_GraduationModifier;
        public int m_StudentHealth,m_StudentWellbeing;
        public void Combine(SchoolData extra){m_StudentCapacity+=extra.m_StudentCapacity;m_EducationLevel=Math.Max(m_EducationLevel,extra.m_EducationLevel);m_GraduationModifier+=extra.m_GraduationModifier;m_StudentHealth+=extra.m_StudentHealth;m_StudentWellbeing+=extra.m_StudentWellbeing;}
    }
    public struct ServiceUpkeepData {public ResourceStack m_Upkeep;}
    public struct UpkeepModifierData {public Resource m_Resource;public float m_Multiplier;}
    public static class UpgradeUtils
    {
        // Sums base + active extension data including the data-only disabled
        // entity when directly addressed. Real disabled ECS lookup is unverified.
        public static bool TryGetCombinedComponent(EntityManager em,Entity school,Entity prefab,out SchoolData combined)
        {
            combined=default;
            if(!em.HasComponent<SchoolData>(prefab))return false;
            combined=em.GetComponentData<SchoolData>(prefab);
            if(!em.HasBuffer<InstalledUpgrade>(school))return true;
            foreach(var entry in em.GetBuffer<InstalledUpgrade>(school))
            {
                if((entry.m_OptionMask&(1u<<(int)BuildingOption.Inactive))!=0)continue;
                if(!em.HasComponent<PrefabRef>(entry.m_Upgrade))return false;
                var data=em.GetComponentData<PrefabRef>(entry.m_Upgrade).m_Prefab;
                if(em.HasComponent<SchoolData>(data))combined.Combine(em.GetComponentData<SchoolData>(data));
                if(em.HasComponent<Disabled>(entry.m_Upgrade)&&em.RejectCapacityFor==school)
                    combined.m_StudentCapacity++; // Deliberate incompatible readback.
            }
            return true;
        }
    }
}
namespace Game.Simulation
{
    using Game.Buildings;
    using Game.Prefabs;
    using Game.Economy;
    public static class CityServiceUpkeepSystem
    {
        // Model the product of active per-resource extension modifiers. This
        // assumes the intended native semantics; it is not the game's code.
        public static void GetUpkeepModifierData(Unity.Collections.NativeList<UpkeepModifierData> list,
            BufferLookup<InstalledUpgrade> installed,ComponentLookup<PrefabRef> refs,
            BufferLookup<UpkeepModifierData> modifiers,Entity school)
        {
            var factors=new Dictionary<Resource,float>();
            if(installed.HasBuffer(school))
                foreach(var upgrade in installed[school])
                {
                    if((upgrade.m_OptionMask&(1u<<(int)BuildingOption.Inactive))!=0)continue;
                    if(installed.Manager.RejectUpkeepFor==school&&installed.Manager.HasComponent<Disabled>(upgrade.m_Upgrade))continue;
                    if(!refs.HasComponent(upgrade.m_Upgrade))continue;
                    var prefab=refs[upgrade.m_Upgrade].m_Prefab;
                    if(!modifiers.HasBuffer(prefab))continue;
                    foreach(var modifier in modifiers[prefab])
                    {
                        var fraction=factors.GetValueOrDefault(modifier.m_Resource,1f);
                        factors[modifier.m_Resource]=fraction*modifier.m_Multiplier;
                    }
                }
            foreach(var factor in factors)list.Add(new UpkeepModifierData{m_Resource=factor.Key,m_Multiplier=factor.Value});
        }
    }
}
namespace AdvancedSchoolTab
{
    internal static class Mod
    {
        internal static bool Loaded=true;
        internal static Action RestoreCapacityCorrections;
        internal static readonly FixtureLog Log=new FixtureLog();
        internal sealed class FixtureLog
        {
            public List<string> Warnings=new();
            public void Info(string line){}
            public void Warn(string line)=>Warnings.Add(line);
            public void Error(Exception e)=>Warnings.Add(e.Message);
        }
    }
}
