using System;
using System.Collections.Generic;
using Game;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting;

namespace AdvancedSchoolTab
{
    public sealed partial class AstOverlaySystem : GameSystemBase
    {
        private AstUISystem ui;
        private OverlayRenderSystem overlay;
        private readonly Plane[] planes=new Plane[6];
        private readonly List<Shade> visible=new List<Shade>();
        private readonly Dictionary<(int,int),Shade> coarse=new Dictionary<(int,int),Shade>();
        private bool loggedError;
        [Preserve] protected override void OnCreate()
        {
            base.OnCreate();
            ui=World.GetOrCreateSystemManaged<AstUISystem>();
            overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();
        }
        [Preserve] protected override void OnUpdate()
        {
            if(!Mod.Loaded||ui.Shades.Count==0)return;
            try
            {
                var camera=CameraProjection.Camera;if(camera==null)return;
                GeometryUtility.CalculateFrustumPlanes(CameraProjection.Matrix(camera),planes);
                visible.Clear();
                foreach(var s in ui.Shades)
                {
                    var pos=new Vector3(s.Position.x,s.Position.y,s.Position.z);
                    if(GeometryUtility.TestPlanesAABB(planes,new Bounds(pos,new Vector3(s.Radius*2,100,s.Radius*2))))
                        visible.Add(s);
                }
                // Full-city views coarsen only if the visible marker count is extremely large.
                // Retain the darkest sample in each spatial cell rather than dropping homes.
                if(!ui.IsResidence&&visible.Count>12000)
                {
                    float cell=48;
                    do
                    {
                        coarse.Clear();
                        foreach(var s in visible)
                        {
                            var key=((int)math.floor(s.Position.x/cell),(int)math.floor(s.Position.z/cell));
                            if(!coarse.TryGetValue(key,out var old)||s.Alpha>old.Alpha)
                                coarse[key]=new Shade(s.Position,cell*.65f,s.Alpha,s.Unreachable);
                        }
                        cell*=2;
                    } while(coarse.Count>12000);
                    visible.Clear();visible.AddRange(coarse.Values);
                }
                if(visible.Count==0)return;
                var buffer=overlay.GetBuffer(out var dependency);
                dependency.Complete();
                foreach(var s in visible)
                {
                    Color color=ui.IsResidence?new Color(.10f,.74f,.94f,s.Alpha):
                        s.Unreachable?new Color(.12f,.07f,.15f,s.Alpha):new Color(0,0,0,s.Alpha);
                    buffer.DrawCircle(color,s.Position,s.Radius);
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
