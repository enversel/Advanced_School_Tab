using System;
using System.Threading;
using AdvancedSchoolTab;
using AdvancedSchoolTab.Core;
using Unity.Entities;
using Unity.Mathematics;
using Game.Pathfind;
using Colossal.Mathematics;

static class Program
{
    static int count;
    static void Check(bool ok,string label){count++;if(!ok)throw new Exception(label);}
    static Entity E(int id)=>new(){Index=id,Version=1};
    static PathNode N(int id)=>new(id);
    static RawLane Lane(int id,Entity road,PathNode a,PathNode mid,PathNode b,float length,bool both=false,float ds=0,float de=1)
        => new(){Id=E(id),Road=road,Start=a,Mid=mid,End=b,Length=length,EdgeAccess=road!=Entity.Null,
            DeltaStart=ds,DeltaEnd=de,BothWays=both,
            Curve=new Bezier4x3{a=new(0,0,0),b=new(length/3,0,0),c=new(length*2/3,0,0),d=new(length,0,0)}};
    static SchoolRow School(int id,Entity road,float t,int students=50,int capacity=100,SchoolTier tier=SchoolTier.Elementary)
        =>new(){Entity=E(id),Road=road,RoadPosition=t,Students=students,Capacity=capacity,Tier=tier};
    static HomeRow Home(int id,Entity road,float t)
        =>new(){Entity=E(id),Road=road,RoadPosition=t,Position=new(id,0,0),Radius=8};
    static void Main()
    {
        var s=new CaptureData();
        var road1=E(100);var road2=E(101);var over=E(103);
        s.Lanes.Add(Lane(1,road1,N(1),N(11),N(2),1000));
        s.Lanes.Add(Lane(2,road2,N(3),N(12),N(4),2000));
        s.Lanes.Add(Lane(4,Entity.Null,N(2),N(14),N(3),20));
        s.Lanes.Add(Lane(5,over,N(9),N(15),N(10),500));
        s.Homes.Add(Home(10,road1,.5f));
        s.Homes.Add(Home(20,road2,.1f));
        s.Homes.Add(Home(30,over,.2f));
        var model=LaneNetwork.Build(s,CancellationToken.None);
        var near=School(51,road1,.7f,80,100);
        var farther=School(52,road2,.8f,49,100);
        var a=model.Solve(s,CoverageRequest.Make(new[]{near,farther},SchoolTier.Elementary,100),CancellationToken.None);
        Check(a.EligibleSchools==2&&a.Unreachable==1&&a.Shades.Count==3,"valid topology");
        Check(Math.Abs(a.Shades[0].Alpha-SchoolPolicy.DistanceAlpha(200))<.001,"same lane near");
        Check(a.Shades[2].Unreachable,"overpass is not same graph");
        var b=model.Solve(s,CoverageRequest.Make(new[]{near,farther},SchoolTier.Elementary,80),CancellationToken.None);
        Check(b.EligibleSchools==1&&b.Shades[0].Alpha>a.Shades[0].Alpha,"threshold changes distance");
        near.Capacity=200;
        var c=model.Solve(s,CoverageRequest.Make(new[]{near,farther},SchoolTier.Elementary,80),CancellationToken.None);
        Check(c.EligibleSchools==2&&c.Shades[0].Alpha==a.Shades[0].Alpha,"upgrade restores near school");
        var excluded=model.Solve(s,CoverageRequest.Make(new[]{School(51,road1,.7f,100,100)},SchoolTier.Elementary,100),CancellationToken.None);
        Check(excluded.State==CoverageState.AllExcluded&&excluded.Shades.Count==3,"all excluded");
        var unknown=School(53,road1,.7f);unknown.Capacity=null;
        var missing=model.Solve(s,CoverageRequest.Make(new[]{unknown},SchoolTier.Elementary,100),CancellationToken.None);
        Check(missing.State==CoverageState.MissingData&&missing.Shades.Count==0,"unknown is not all excluded");
        var noSchool=model.Solve(s,CoverageRequest.Make(Array.Empty<SchoolRow>(),SchoolTier.Elementary,100),CancellationToken.None);
        Check(noSchool.State==CoverageState.NoSchools&&noSchool.Shades.Count==3,"no school");
        var reverse=new CaptureData();
        reverse.Lanes.Add(Lane(7,road1,N(1),N(7),N(2),1000,false,1,0));
        reverse.Homes.Add(Home(1,road1,.9f));reverse.Homes.Add(Home(2,road1,.1f));
        var r=LaneNetwork.Build(reverse,CancellationToken.None).Solve(reverse,CoverageRequest.Make(new[]{School(3,road1,.5f)},SchoolTier.Elementary,100),CancellationToken.None);
        Check(!r.Shades[0].Unreachable&&r.Shades[1].Unreachable,"reverse one-way edge delta");
        var two=new CaptureData();
        two.Lanes.Add(Lane(7,road1,N(1),N(7),N(2),1000,true,0,1));
        two.Homes.Add(Home(1,road1,.9f));two.Homes.Add(Home(2,road1,.1f));
        var t=LaneNetwork.Build(two,CancellationToken.None).Solve(two,CoverageRequest.Make(new[]{School(3,road1,.5f)},SchoolTier.Elementary,100),CancellationToken.None);
        Check(t.Unreachable==0&&t.Shades[0].Alpha==t.Shades[1].Alpha,"bidirectional");
        var mid=new CaptureData();
        mid.Lanes.Add(Lane(1,road1,N(1),N(10),N(2),1000));
        mid.Lanes.Add(Lane(2,road2,new PathNode(10,0,.5f),N(11),N(3),300));
        mid.Homes.Add(Home(1,road1,.4f));mid.Homes.Add(Home(2,road1,.7f));
        var m=LaneNetwork.Build(mid,CancellationToken.None).Solve(mid,CoverageRequest.Make(new[]{School(3,road2,.5f)},SchoolTier.Elementary,100),CancellationToken.None);
        Check(!m.Shades[0].Unreachable&&m.Shades[1].Unreachable,"mid-lane connection and direction");
        Console.WriteLine($"AST adapter fixtures: {count} checks passed (mock shapes, NOT game SDK).");
    }
}
