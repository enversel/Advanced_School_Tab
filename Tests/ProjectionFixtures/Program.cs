using System;
using AdvancedSchoolTab.Core;
using AdvancedSchoolTab;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;

static class Program
{
    static int checks;
    static void Check(bool ok,string description)
    {checks++;if(!ok)throw new Exception(description);}
    static bool Near(float a,float b)=>Math.Abs(a-b)<1e-6f;
    static void Main()
    {
        Camera.main=new Camera{id=2,ViewportResult=new Vector3(.8f,.9f,12)};
        var active=new Camera{id=1,ViewportResult=new Vector3(.2f,.3f,6)};
        var system=new CameraUpdateSystem{activeCamera=active};
        var frame=CameraProjection.Resolve(system);
        Check(frame.Ready&&frame.Camera==active&&frame.Source=="activeCamera","active gameplay camera takes precedence");
        Check(frame.TryProject(new float3(100,20,-100),out float x,out float y)&&Near(x,.2f)&&Near(y,.7f),"native viewport coordinates and CSS Y flip");
        Check(active.Calls==1&&Camera.main.Calls==0&&active.LastWorld.z==-100&&active.LastWorld.x==100,"native projection uses provided world XYZ without substitute camera");
        active.rect=new Rect(.25f,.20f,.50f,.60f);
        frame=CameraProjection.Resolve(system);
        Check(frame.TryProject(new float3(100,20,-100),out x,out y)&&Near(x,.35f)&&Near(y,.62f),"partial camera rect maps to full display");
        active.ViewportResult=new Vector3(.2f,.3f,-1f);
        Check(frame.Project(new float3(1,2,3),out _,out _,out _)==ProjectionResult.BehindCamera,"behind rejected");
        active.ViewportResult=new Vector3(1.1f,.3f,1f);
        Check(frame.Project(new float3(1,2,3),out _,out _,out _)==ProjectionResult.OutsideViewport,"camera viewport outside rejected");
        active.ViewportResult=new Vector3(float.NaN,.3f,1f);
        Check(frame.Project(new float3(1,2,3),out _,out _,out _)==ProjectionResult.InvalidViewport,"invalid projected value rejected");
        int calls=active.Calls;
        Check(frame.Project(new float3(1,float.PositiveInfinity,3),out _,out _,out _)==ProjectionResult.InvalidWorld&&active.Calls==calls,"invalid world values do not reach native API");
        active.rect=new Rect(-.25f,.2f,1,.5f);
        active.ViewportResult=new Vector3(.1f,.5f,1f);
        frame=CameraProjection.Resolve(system);
        Check(frame.Project(new float3(1,2,3),out _,out _,out _)==ProjectionResult.OutsideDisplay,"partially off-display camera rect still clips actual screen");
        active.rect=new Rect(0,0,0,1);
        Check(CameraProjection.Resolve(system).Camera==Camera.main,"invalid active viewport falls back to main");
        active.rect=new Rect(0,0,1,1);
        active.isActiveAndEnabled=false;
        Check(CameraProjection.Resolve(system).Camera==Camera.main,"disabled active camera fallback");
        Camera.main.targetTexture=new object();
        Check(!CameraProjection.Resolve(system).Ready,"no fallback to offscreen texture camera");
        system.activeCamera=null;Camera.main=null;
        frame=CameraProjection.Resolve(system);
        Check(!frame.Ready&&frame.Project(new float3(1,2,3),out _,out _,out _)==ProjectionResult.InvalidViewport,"missing camera fails closed");
        Check(!ViewportProjectionPolicy.ValidRect(float.NaN,0,1,1)&&!ViewportProjectionPolicy.ValidRect(0,0,0,1),"invalid rect policy");
        string Decision(bool panel=true,bool camera=true,bool fresh=true,bool layer=true,int registered=4,int eligible=4,int filtered=0,
            int projected=4,int received=4,int laidOut=3,int rendered=3)
            =>ViewportProjectionPolicy.MarkerDecision(panel,camera,fresh,layer,registered,eligible,filtered,projected,received,laidOut,rendered);
        Check(ViewportProjectionPolicy.Suppress(Decision()),"valid AST labels replace vanilla");
        Check(!ViewportProjectionPolicy.Suppress(Decision(panel:false)),"panel not mounted retains native");
        Check(!ViewportProjectionPolicy.Suppress(Decision(camera:false)),"missing camera retains native");
        Check(!ViewportProjectionPolicy.Suppress(Decision(fresh:false)),"expired label UI heartbeat retains native");
        Check(!ViewportProjectionPolicy.Suppress(Decision(layer:false)),"invisible label UI retains native");
        Check(!ViewportProjectionPolicy.Suppress(Decision(registered:0,eligible:0,projected:0,received:0,laidOut:0,rendered:0)),"no schools retains native");
        Check(!ViewportProjectionPolicy.Suppress(Decision(projected:0,received:0,laidOut:0,rendered:0)),"all offscreen/invalid retains native (conservative)");
        Check(!ViewportProjectionPolicy.Suppress(Decision(received:0,laidOut:0,rendered:0)),"missing label binding retains native");
        Check(!ViewportProjectionPolicy.Suppress(Decision(laidOut:0,rendered:0)),"all labels excluded by UI layout retains native");
        Check(!ViewportProjectionPolicy.Suppress(Decision(rendered:0)),"React label layer did not mount drawable badges retains native");
        Check(ViewportProjectionPolicy.Suppress(Decision(eligible:0,filtered:4,projected:0,received:0,laidOut:0,rendered:0)),"deliberate no-school filter does not leak native icons");
        Check(ViewportProjectionPolicy.Suppress(Decision(eligible:0,filtered:4,projected:0,received:4,laidOut:3,rendered:3)),"deliberately filtered all do not leak native icons while UI count transitions");
        Check(!ViewportProjectionPolicy.Suppress(Decision(eligible:0,filtered:4,projected:0,fresh:false)),"filtered all is not mistaken for fresh UI");
        Check(!ViewportProjectionPolicy.Suppress(Decision(eligible:0,filtered:3,projected:0,received:0,laidOut:0,rendered:0)),"missing invalid entity is not intentional filter");
        var log=new ProjectionLog();
        log.Report(0,"healthy",()=>"first");
        log.Report(.1,"bad",()=>"too soon");
        Check(Mod.Log.Count==1&&Mod.Log.Last=="first","rate limiting");
        log.Report(2,"bad",()=>"pending transition");
        Check(Mod.Log.Count==2&&Mod.Log.Last=="pending transition","transition eventually logged");
        log.Report(30,"bad",()=>"same state");
        Check(Mod.Log.Count==2,"same state throttled");
        log.Report(62,"bad",()=>"heartbeat");
        Check(Mod.Log.Count==3&&Mod.Log.Last=="heartbeat","60s heartbeat");
        log.Reset();
        log.Report(63,"bad",()=>"new context");
        Check(Mod.Log.Count==4,"new context first diagnostic");
        Console.WriteLine($"AST projection fixtures: {checks} checks passed.");
    }
}
