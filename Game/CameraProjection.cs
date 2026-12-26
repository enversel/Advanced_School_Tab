using System;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;
using AdvancedSchoolTab.Core;

namespace AdvancedSchoolTab
{
    // Never use the Cohtml rendering camera for world points, nor add our own
    // camera to the game. The actual active viewer already knows about any
    // camera-controller or projection-matrix override in the current frame.
    internal readonly struct CameraProjection
    {
        internal readonly Camera Camera;
        internal readonly Rect Rect;
        internal readonly string Source;
        internal readonly int CameraId;
        internal bool Ready => Camera!=null;
        private CameraProjection(Camera camera,Rect rect,string source)
        {
            Camera=camera;Rect=rect;Source=source;
            CameraId=camera!=null?camera.GetInstanceID():0;
        }
        private static bool TryRect(Camera camera,out Rect rect)
        {
            rect=default;
            if(camera==null||!camera.isActiveAndEnabled)return false;
            rect=camera.rect;
            return ViewportProjectionPolicy.ValidRect(rect.x,rect.y,rect.width,rect.height);
        }
        internal static CameraProjection Resolve(CameraUpdateSystem cameras)
        {
            var active=cameras?.activeCamera;
            if(TryRect(active,out var rect))return new CameraProjection(active,rect,"activeCamera");
            var main=UnityEngine.Camera.main;
            // Fallback only if the gameplay system has no usable active camera;
            // arbitrary enabled / texture-only preview cameras are not candidates.
            if(main!=null&&main.targetTexture==null&&TryRect(main,out rect))
                return new CameraProjection(main,rect,active==null?"main-fallback-missing-active":"main-fallback-invalid-active");
            return new CameraProjection(null,default,active==null?"missing-active-and-main":"invalid-active-and-main");
        }
        internal ProjectionResult Project(float3 position,out float x,out float y,out Vector3 viewport)
        {
            x=y=0;viewport=new Vector3(float.NaN,float.NaN,float.NaN);
            if(!ViewportProjectionPolicy.Finite(position.x)||!ViewportProjectionPolicy.Finite(position.y)||!ViewportProjectionPolicy.Finite(position.z))
                return ProjectionResult.InvalidWorld;
            if(!Ready)return ProjectionResult.InvalidViewport;
            viewport=Camera.WorldToViewportPoint(new Vector3(position.x,position.y,position.z));
            return ViewportProjectionPolicy.Normalize(viewport.x,viewport.y,viewport.z,
                Rect.x,Rect.y,Rect.width,Rect.height,out x,out y);
        }
        internal bool TryProject(float3 position,out float x,out float y)
            => Project(position,out x,out y,out _)==ProjectionResult.Visible;
        internal string Describe()
        {
            if(!Ready)return $"camera={Source}; screen={Screen.width}x{Screen.height}";
            return $"camera={Source}:{Camera.name}#{CameraId}; type={Camera.cameraType}; rect={Rect}; "+
                $"pixelRect={Camera.pixelRect}; display={Camera.targetDisplay}; screen={Screen.width}x{Screen.height}; "+
                $"fieldOfView={Camera.fieldOfView:F1}; ortho={Camera.orthographic}; targetTexture={Camera.targetTexture!=null}";
        }
    }

    internal sealed class ProjectionCounts
    {
        private readonly int[] counts=new int[6];
        internal int Total { get; private set; }
        internal int Visible => counts[(int)ProjectionResult.Visible];
        private float3 sampleWorld;
        private Vector3 sampleViewport;
        private ProjectionResult sampleResult;
        internal bool Project(CameraProjection camera,float3 position,out float x,out float y)
        {
            var result=camera.Project(position,out x,out y,out var viewport);
            ++counts[(int)result];++Total;
            if(Total==1){sampleWorld=position;sampleViewport=viewport;sampleResult=result;}
            return result==ProjectionResult.Visible;
        }
        internal string Describe() =>
            $"projected={Visible}/{Total}; reject invalidWorld={counts[(int)ProjectionResult.InvalidWorld]}, invalidViewport={counts[(int)ProjectionResult.InvalidViewport]}, behind={counts[(int)ProjectionResult.BehindCamera]}, outsideViewport={counts[(int)ProjectionResult.OutsideViewport]}, outsideDisplay={counts[(int)ProjectionResult.OutsideDisplay]}; sample "+(Total==0?"none":
                $"world=({sampleWorld.x:F1},{sampleWorld.y:F1},{sampleWorld.z:F1}) viewport=({sampleViewport.x:F3},{sampleViewport.y:F3},{sampleViewport.z:F2}) result={sampleResult}");
    }

    // Report health/camera transitions and bounded heartbeats; avoid logging on
    // every pan, zoom or per-label coordinate update. Pending transitions are
    // retried by the next frame instead of getting permanently swallowed.
    internal sealed class ProjectionLog
    {
        private string lastKey;
        private double last;
        internal void Reset(){lastKey=null;last=0;}
        internal void Report(double now,string key,Func<string> details)
        {
            if(lastKey!=null&&now-last<2d)return;
            if(key==lastKey&&now-last<60d)return;
            lastKey=key;last=now;
            Mod.Log.Info(details());
        }
    }
}
