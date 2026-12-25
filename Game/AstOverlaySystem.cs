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
        private int lastLoggedCount=-1;
        [Preserve] protected override void OnCreate()
        {
            base.OnCreate();
            ui=World.GetOrCreateSystemManaged<AstUISystem>();
            overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();
        }
        [Preserve] protected override void OnUpdate()
        {
            if(!Mod.Loaded||ui.Shades.Count==0){lastLoggedCount=-1;return;}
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
                if(lastLoggedCount<0||(lastLoggedCount==0&&visible.Count>0))
                { Mod.Log.Info($"AST overlay: {visible.Count}/{ui.Shades.Count} visible homes; {(ui.IsResidence?"residence":"coverage")}."); lastLoggedCount=visible.Count; }
                if(visible.Count==0)return;
                var buffer=overlay.GetBuffer(out var dependency);
                dependency.Complete();
                foreach(var s in visible)
                {
                    // The basic overload uses diameter, not radius. Explicit projected style
                    // drapes the marks on terrain and makes a visible contrast even at night.
                    float shade=math.saturate(1f-s.Alpha);
                    float gray=math.lerp(.035f,.76f,shade*shade);
                    Color fill=ui.IsResidence?new Color(.10f,.74f,.94f,math.max(.22f,s.Alpha)):
                        s.Unreachable?new Color(.12f,.07f,.15f,.88f):new Color(gray,gray,gray,.78f);
                    Color outline=ui.IsResidence?new Color(.25f,.85f,1f,.75f):new Color(.67f,.72f,.78f,.58f);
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
