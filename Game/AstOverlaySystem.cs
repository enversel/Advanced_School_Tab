using System;
using System.Collections.Generic;
using Game;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting;
using AdvancedSchoolTab.Core;

namespace AdvancedSchoolTab
{
    public sealed partial class AstOverlaySystem : GameSystemBase
    {
        private AstUISystem ui;
        private OverlayRenderSystem overlay;
        private readonly Plane[] planes=new Plane[6];
        private readonly List<Shade> visible=new List<Shade>();
        private bool loggedError;
        private CameraUpdateSystem cameras;
        private readonly ProjectionLog overlayLog=new ProjectionLog();
        [Preserve] protected override void OnCreate()
        {
            base.OnCreate();
            ui=World.GetOrCreateSystemManaged<AstUISystem>();
            overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();
            cameras=World.GetExistingSystemManaged<CameraUpdateSystem>();
        }
        [Preserve] protected override void OnUpdate()
        {
            if(!Mod.Loaded||ui.Shades.Count==0){overlayLog.Reset();return;}
            try
            {
                if(cameras==null)cameras=World.GetExistingSystemManaged<CameraUpdateSystem>();
                var projection=CameraProjection.Resolve(cameras);
                double now=UnityEngine.Time.realtimeSinceStartupAsDouble;
                if(!projection.Ready)
                {
                    overlayLog.Report(now,projection.Source,()=>$"AST overlay: camera unavailable; homes={ui.Shades.Count}; "+projection.Describe());
                    return;
                }
                GeometryUtility.CalculateFrustumPlanes(projection.Camera,planes);
                // Native frustum only, never a depth/occlusion raycast.
                foreach(var plane in planes)
                {
                    var normal=plane.normal;
                    if(!ViewportProjectionPolicy.Finite(normal.x)||!ViewportProjectionPolicy.Finite(normal.y)||
                        !ViewportProjectionPolicy.Finite(normal.z)||!ViewportProjectionPolicy.Finite(plane.distance)||
                        normal.sqrMagnitude<=.0001f)
                    {
                        overlayLog.Report(now,$"{projection.Source}|{projection.CameraId}|invalid-frustum",()=>
                            $"AST overlay: invalid camera frustum; homes={ui.Shades.Count}; "+projection.Describe());
                        return;
                    }
                }
                visible.Clear();
                foreach(var s in ui.Shades)
                {
                    var pos=new Vector3(s.Position.x,s.Position.y,s.Position.z);
                    if(GeometryUtility.TestPlanesAABB(planes,new Bounds(pos,new Vector3(s.Radius*2,100,s.Radius*2))))
                        visible.Add(s);
                }
                overlayLog.Report(now,$"{projection.Source}|{projection.CameraId}|{visible.Count>0}",()=>
                {
                    var sample=ui.Shades[0].Position;
                    var viewportResult=projection.Project(sample,out _,out _,out var v);
                    return $"AST overlay: {visible.Count}/{ui.Shades.Count} visible homes; residence; {projection.Describe()}; "+
                        $"sample world=({sample.x:F1},{sample.y:F1},{sample.z:F1}) viewport=({v.x:F3},{v.y:F3},{v.z:F2}) result={viewportResult}";
                });
                if(visible.Count==0)return;
                var buffer=overlay.GetBuffer(out var dependency);
                dependency.Complete();
                foreach(var s in visible)
                {
                    // Selected-school student residences only; placement uses roof-level UI bars.
                    Color fill=new Color(.10f,.74f,.94f,math.max(.22f,s.Alpha));
                    Color outline=new Color(.25f,.85f,1f,.75f);
                    buffer.DrawCircle(outline,fill,.8f,OverlayRenderSystem.StyleFlags.Projected,default,s.Position,s.Radius*2f);
                }
                overlay.AddBufferWriter(default);
            }
            catch(Exception e)
            {
                if(!loggedError){loggedError=true;Mod.Log.Error(e);}
                Enabled=false;
            }
        }
    }
}
