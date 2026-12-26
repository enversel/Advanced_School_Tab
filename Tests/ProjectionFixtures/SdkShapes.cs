// Test-only shapes. This validates which native projection calls and coordinates
// the adapter uses, not the actual Unity/CS2 rendering stack or SDK compatibility.
namespace Unity.Mathematics
{
    public struct float3
    {
        public float x,y,z;
        public float3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
    }
}
namespace UnityEngine
{
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
    }
    public struct Rect
    {
        public float x,y,width,height;
        public Rect(float x,float y,float width,float height)
        {this.x=x;this.y=y;this.width=width;this.height=height;}
    }
    public static class Screen { public static int width=2560,height=1080; }
    public class Camera
    {
        public static Camera main;
        public bool isActiveAndEnabled=true;
        public Rect rect=new Rect(0,0,1,1),pixelRect=new Rect(0,0,2560,1080);
        public object targetTexture;
        public int targetDisplay;
        public string name="fixture";
        public string cameraType="Game";
        public float fieldOfView=60;
        public bool orthographic;
        public int Calls { get; private set; }
        public int id;
        public Vector3 LastWorld;
        public Vector3 ViewportResult=new Vector3(.5f,.5f,2);
        public int GetInstanceID()=>id;
        public Vector3 WorldToViewportPoint(Vector3 p){++Calls;LastWorld=p;return ViewportResult;}
    }
}
namespace Game.Rendering
{
    public class CameraUpdateSystem { public UnityEngine.Camera activeCamera; }
}
namespace AdvancedSchoolTab
{
    internal static class Mod
    {
        internal static readonly FixtureLog Log=new FixtureLog();
    }
    internal sealed class FixtureLog
    {
        internal int Count;
        internal string Last;
        internal void Info(string message){++Count;Last=message;}
    }
}
