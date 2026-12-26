// Small, test-only shapes for immutable lane fixtures. Not the CS2 SDK,
// not shipped, and not evidence of SDK binary compatibility.
using System;
using System.Collections.Generic;
namespace Unity.Mathematics
{
    public struct float2 {public float x,y;public float2(float x,float y){this.x=x;this.y=y;}}
    public struct float3 {
        public float x,y,z;
        public float3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static float3 operator +(float3 a,float3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static float3 operator *(float a,float3 b)=>new(a*b.x,a*b.y,a*b.z);
    }
    public struct int2{public int x,y;}
    public struct bool2{public bool x,y;}
    public static class math{
        public static bool isfinite(float x)=>float.IsFinite(x);
        public static bool2 isfinite(float2 x)=>new(){x=isfinite(x.x),y=isfinite(x.y)};
        public static bool all(bool2 x)=>x.x&&x.y;
        public static float abs(float x)=>Math.Abs(x);
        public static float max(float x,float y)=>Math.Max(x,y);
        public static float clamp(float x,float a,float b)=>Math.Clamp(x,a,b);
        public static float distance(float3 a,float3 b)=>MathF.Sqrt(MathF.Pow(a.x-b.x,2)+MathF.Pow(a.y-b.y,2)+MathF.Pow(a.z-b.z,2));
    }
}
namespace Colossal.Mathematics {public struct Bezier4x3{public Unity.Mathematics.float3 a,b,c,d;}}
namespace Unity.Collections
{
    public enum Allocator{Persistent}
    public struct NativeArray<T>:IDisposable{
        private T[] data;
        public NativeArray(T[] values){data=values;}
        public bool IsCreated=>data!=null;public int Length=>data?.Length??0;public T this[int i]=>data[i];
        public void Dispose(){data=null;}
    }
}
namespace Unity.Entities
{
    public struct Entity:IEquatable<Entity>{
        public int Index,Version;
        public static Entity Null=>default;
        public bool Equals(Entity b)=>Index==b.Index&&Version==b.Version;
        public override bool Equals(object o)=>o is Entity e&&Equals(e);
        public override int GetHashCode()=>HashCode.Combine(Index,Version);
        public static bool operator==(Entity a,Entity b)=>a.Equals(b);
        public static bool operator!=(Entity a,Entity b)=>!a.Equals(b);
    }
    public struct EntityManager{
        private Dictionary<Entity,Dictionary<Type,object>> data;
        public EntityManager(Dictionary<Entity,Dictionary<Type,object>> values){data=values;}
        public bool Exists(Entity e)=>data?.ContainsKey(e)==true;
        public bool HasComponent<T>(Entity e)=>Exists(e)&&data[e].ContainsKey(typeof(T));
        public bool HasBuffer<T>(Entity e)=>Exists(e)&&data[e].ContainsKey(typeof(List<T>));
        public T GetComponentData<T>(Entity e)=>(T)data[e][typeof(T)];
        public List<T> GetBuffer<T>(Entity e,bool b)=>(List<T>)data[e][typeof(List<T>)];
    }
    public struct EntityQuery {
        private Entity[] data;
        public static int Enumerations;
        public EntityQuery(params Entity[] values){data=values;}
        public Unity.Collections.NativeArray<Entity> ToEntityArray(Unity.Collections.Allocator a)
        {Enumerations++;return new(data??Array.Empty<Entity>());}
        public int CalculateEntityCount()=>data?.Length??0;
        public T GetSingleton<T>()=>default;
    }
}
namespace Game.Common{public struct Owner{}public struct Deleted{}}
namespace Game.Tools{public struct Temp{}}
namespace Game.Pathfind
{
    public enum PathMethod {Road=2}
    public readonly struct PathNode:IEquatable<PathNode>{
        readonly int owner,lane,delta;
        public PathNode(int o,int l=0,float t=0){owner=o;lane=l;delta=(int)MathF.Round(t*32767);}
        public int GetOwnerIndex()=>owner;
        public float GetCurvePos()=>delta/32767f;
        public PathNode StripCurvePos()=>new(owner,lane);
        public bool Equals(PathNode n)=>owner==n.owner&&lane==n.lane&&delta==n.delta;
        public override bool Equals(object o)=>o is PathNode p&&Equals(p);
        public override int GetHashCode()=>HashCode.Combine(owner,lane,delta);
    }
}
namespace Game.Net
{
    [Flags]public enum CarLaneFlags:uint{Twoway=128,PublicOnly=32768,Forbidden=0x40000000,Runway=512}
    public struct CarLane{public CarLaneFlags m_Flags;public Unity.Entities.Entity m_AccessRestriction;}
    public struct Lane{public Game.Pathfind.PathNode m_StartNode,m_MiddleNode,m_EndNode;}
    public struct Curve{public Colossal.Mathematics.Bezier4x3 m_Bezier;public float m_Length;}
    public struct EdgeLane{public Unity.Mathematics.float2 m_EdgeDelta;}
    public struct SubLane{public Unity.Entities.Entity m_SubLane;public Game.Pathfind.PathMethod m_PathMethods;}
    public struct Road{}
}
namespace Game.Buildings{
    public struct Building{public Unity.Entities.Entity m_RoadEdge;public float m_CurvePosition;}
}
namespace Game.Prefabs{
    public struct PrefabRef{public Unity.Entities.Entity m_Prefab;}
    public struct BoundsData{public Unity.Mathematics.float3 max;}
    public struct ObjectGeometryData{public BoundsData m_Bounds;}
    public struct BuildingData{public Unity.Mathematics.int2 m_LotSize;}
}
namespace Game.Objects{public struct Transform{public Unity.Mathematics.float3 m_Position;}}
namespace AdvancedSchoolTab
{
    internal sealed class SchoolRow{
        internal Unity.Entities.Entity Entity,Road;internal Core.SchoolTier Tier;internal float RoadPosition;internal int? Students,Capacity,BaseCapacity;
    }
    internal sealed class HomeRow{
        internal Unity.Entities.Entity Entity,Road;internal float RoadPosition,MarkerHeight;internal Unity.Mathematics.float3 Position;
    }
    internal static class Mod{
        internal static readonly FixtureLog Log=new();
        internal sealed class FixtureLog{internal void Info(string s){} internal void Error(Exception e){}}
    }
}

// Native Options UI shapes, for testing the reset handler only.
namespace Colossal.IO.AssetDatabase {
    [AttributeUsage(AttributeTargets.Class)] public sealed class FileLocationAttribute:Attribute {public FileLocationAttribute(string path){}}
}
namespace Game.Modding {
    public interface IMod {}
    public abstract class ModSetting {
        protected ModSetting(IMod mod){}
        public abstract void SetDefaults();
        public int SaveCount {get;private set;}
        public void ApplyAndSave()=>SaveCount++;
    }
}
namespace Game.Settings {
    public sealed class SettingsUIGroupOrderAttribute:Attribute {public SettingsUIGroupOrderAttribute(params string[] names){}}
    public sealed class SettingsUIShowGroupNameAttribute:Attribute {public SettingsUIShowGroupNameAttribute(params string[] names){}}
    public sealed class SettingsUISectionAttribute:Attribute {public SettingsUISectionAttribute(string tab,string group){}}
    public sealed class SettingsUISliderAttribute:Attribute {public int min,max,step,scalarMultiplier;}
    public sealed class SettingsUIButtonAttribute:Attribute {}
}
