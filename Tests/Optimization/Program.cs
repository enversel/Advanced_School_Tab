using System;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using AdvancedSchoolTab;
using Unity.Entities;
using Game.Pathfind;
using Colossal.Mathematics;
using AdvancedSchoolTab.Core;
using Nearby=AdvancedSchoolTab.Core.DirectedNetwork.SchoolAccess;

static class Program
{
    static int checks;
    static void Check(bool value,string msg)
    {if(!value)throw new Exception(msg);checks++;}
    static void Equal(int? expected,int? got,string msg)=>Check(expected==got,msg+": "+got);
    static Entity E(int i)=>new Entity {Index=i,Version=1};
    static RawLane Lane(int id,Entity road,int a,int b,float length)
        =>new RawLane {Id=E(id),Road=road,Start=new PathNode(a),End=new PathNode(b),
            Mid=new PathNode(id+1000),Length=length,DeltaStart=0,DeltaEnd=1,
            EdgeAccess=road!=Entity.Null,
            Curve=new Bezier4x3{a=new(0,0,0),b=new(length/3,0,0),c=new(length*2/3,0,0),d=new(length,0,0)}};
    static void TestRoutingAdapter()
    {
        var road=E(100);var remote=E(200);
        var capture=new CaptureData();
        capture.Lanes.Add(Lane(1,road,1,2,1000));
        capture.Lanes.Add(Lane(2,remote,3,4,1000));
        capture.Homes.Add(new HomeRow{Entity=E(10),Road=road,RoadPosition=.4f});
        capture.Homes.Add(new HomeRow{Entity=E(20),Road=road,RoadPosition=.6f});
        capture.Homes.Add(new HomeRow{Entity=E(20),Road=road,RoadPosition=.6f});
        capture.Homes.Add(new HomeRow{Entity=E(30),Road=remote,RoadPosition=.5f});
        capture.Homes.Add(new HomeRow{Entity=E(40),Road=Entity.Null,RoadPosition=.5f});
        var graph=LaneNetwork.Build(capture,CancellationToken.None);
        var sites=new[]{new CoverageRequest.Site(E(51),road,.5f,100),
            new CoverageRequest.Site(E(52),road,.9f,100)};
        var demand=new Dictionary<Entity,int>{{E(10),2},{E(20),3},{E(30),10},{E(40),7},{E(99),4}};
        var allocation=graph.NearestDemand(capture,sites,demand,4000,CancellationToken.None,
            out int missing,out int missingSchools,out int unreachable);
        Check(allocation[E(51)]==2&&allocation[E(52)]==3,"nearest directed school ignores current capacity and deduplicates home");
        Check(missing==11&&missingSchools==0&&unreachable==10,"unknown origins separate from known unreachable route");
        var invalid=graph.NearestDemand(capture,new[]{sites[0],new CoverageRequest.Site(E(53),Entity.Null,.5f,100)},demand,
            4000,CancellationToken.None,out missing,out missingSchools,out unreachable);
        Check(invalid.Count==0&&missingSchools==1,"unknown school invalidates entire tier allocation");
        var cutoff=graph.NearestDemand(capture,sites,demand,250,CancellationToken.None,
            out missing,out missingSchools,out unreachable);
        Check(cutoff[E(51)]==2&&!cutoff.ContainsKey(E(52))&&unreachable==13,"distance limit excludes farther school");
        var weighted=graph.NearestWeightedDemand(capture,sites,new Dictionary<Entity,double>{{E(10),.5},{E(20),.35},{E(30),1.25}},
            4000,CancellationToken.None,out double weightedMissing,out int weightedSchools,out double weightedUnreachable);
        Check(weighted[E(51)]==.5&&weighted[E(52)]==.35&&weightedMissing==0&&weightedSchools==0&&weightedUnreachable==1.25,"weighted candidates preserve fractions and deduplicate homes");
        var catchment=graph.LocalCatchment(capture,sites,new[]{2,4},
            new Dictionary<Entity,double>{{E(10),2},{E(20),3.5},{E(30),8},{E(40),1}},
            4000,CancellationToken.None);
        Check(catchment.missingHomes==1&&catchment.missingSchools==0,"catchment missing access distinguished from no route");
        Check(catchment.planned.Assigned[0]==2&&catchment.planned.Assigned[1]==3.5&&catchment.planned.Unreachable==8,"local demand stable slots and no out-of-range attribution");
        // Construct the live observer against test shapes only: this exercises
        // compilation of the actual adapter without asserting SDK compatibility.
        using(var optimizer=new CapacityOptimizer(default,default,default,default,default,default,default,default,default))
        {
            Check(!optimizer.Ready&&!optimizer.CanApplyBulk&&optimizer.Status=="idle"&&
                optimizer.Recommended.Count==0,"cold observer has no estimates");
            optimizer.Tick(1,false,Array.Empty<SchoolRow>(),4000,4000,8000,0u);
            Check(optimizer.Recommended.Count==0&&optimizer.Status=="idle","off view exposes no stale estimates");
            optimizer.Reset();
            Check(optimizer.Expected==0&&optimizer.Recommended.Count==0&&!optimizer.Ready,"world reset clears observer");
        }
    }

    static void TestOnDemandLifecycle(SchoolTier tier=SchoolTier.Elementary)
    {
        var road=E(100);var lane=E(101);var house=E(102);var household=E(103);
        var citizen=E(104);var city=E(105);var schoolEntity=E(106);
        var data=new Dictionary<Entity,Dictionary<Type,object>>();
        void Add(Entity e,params object[] values)=>data[e]=values.ToDictionary(v=>v.GetType());
        Add(road,new List<Game.Net.SubLane>{new(){m_SubLane=lane,m_PathMethods=PathMethod.Road}});
        Add(lane,new Game.Net.CarLane(),new Game.Net.Lane{m_StartNode=new PathNode(1),m_EndNode=new PathNode(2),m_MiddleNode=new PathNode(3)},
            new Game.Net.Curve{m_Length=1000,m_Bezier=Lane(1,road,1,2,1000).Curve},
            new Game.Net.EdgeLane{m_EdgeDelta=new Unity.Mathematics.float2(0,1)});
        Add(house,new Game.Buildings.ResidentialProperty(),new Game.Buildings.Building{m_RoadEdge=road,m_CurvePosition=.25f},
            new Game.Objects.Transform());
        Add(household,new Game.Citizens.Household{m_Flags=Game.Citizens.HouseholdFlags.MovedIn},
            new Game.Buildings.PropertyRenter{m_Property=house});
        Add(citizen,new Game.Citizens.Citizen{m_BirthDay=-20},new Game.Citizens.HouseholdMember{m_Household=household});
        Add(city,new List<Game.City.CityModifier>());
        var rows=new[]{new SchoolRow{Entity=schoolEntity,Road=road,RoadPosition=.75f,Tier=tier,Students=0,Capacity=1000,BaseCapacity=1000}};
        var em=new EntityManager(data);
        using var opt=new CapacityOptimizer(em,new EntityQuery(road),default,new EntityQuery(house),default,
            new EntityQuery(citizen),new EntityQuery(E(107)),new EntityQuery(E(108)),new Game.Simulation.CitySystem(city));
        EntityQuery.Enumerations=0;
        for(int i=0;i<10;i++)opt.Tick(i*20,true,rows,4000,4000,8000,0);
        Check(EntityQuery.Enumerations==0&&opt.Status=="idle"&&opt.Recommended.Count==0,"education tab idle: no citizen or road capture");
        Check(!opt.Begin("bad"),"invalid request mode rejected");
        Check(opt.Begin("bulk"),"bulk starts fresh");
        var bulkSerial=opt.RequestSerial;
        Check(!opt.Begin("bulk")&&opt.RequestSerial==bulkSerial,"duplicate bulk request idempotent");
        Check(!opt.Revalidate(0,rows,4000,4000,8000),"working estimate never applies");
        void Finish(double at)
        {
            for(int i=0;i<400&&!opt.HasResult;i++)
            {opt.Tick(at+i*.001,true,rows,4000,4000,8000,0);Thread.Sleep(1);}
            Check(opt.HasResult&&opt.Ready&&opt.Recommended[schoolEntity]==CapacityAdjustmentPolicy.MinimumFor(tier),"one native shaped calculation ready while paused");
        }
        Finish(200);
        Check(opt.CanApplyBulk&&opt.Matches("bulk",bulkSerial)&&!opt.Matches("single",bulkSerial),"bulk result has correct mode and serial");
        Check(EntityQuery.Enumerations==4,"one citizen, edge, node and home enumeration per request");
        for(int i=0;i<10;i++)opt.Tick(201+i*8,true,rows,4000,4000,8000,0);
        Check(EntityQuery.Enumerations==4&&opt.HasResult,"completed bulk snapshot performs no periodic scans");
        Check(opt.Revalidate(285,rows,4000,4000,8000),"completed snapshot revalidates without recapture");
        Check(!opt.Revalidate(286,rows,3000,4000,8000)&&opt.Status=="stale"&&opt.Recommended.Count==0,
            "changed limits invalidate snapshot without recapture");
        opt.Tick(287,true,rows,3000,4000,8000,0);
        Check(EntityQuery.Enumerations==4,"stale snapshot does not automatically rerun");
        // New request, no stale bulk consent accepted.
        Check(opt.Begin("single")&&opt.RequestSerial!=bulkSerial&&!opt.Matches("bulk",bulkSerial),"individual request starts its own snapshot");
        Finish(290);
        int singleSerial=opt.RequestSerial;
        Check(opt.Matches("single",singleSerial)&&EntityQuery.Enumerations==8,"individual also performs just one citywide capture");
        // A new capacity or school membership makes any old whole-city recommendation stale.
        rows[0].Capacity=1100;
        Check(!opt.Revalidate(291,rows,4000,4000,8000)&&opt.Status=="stale","capacity changed since estimate; apply rejected");
        Check(opt.Begin("single")&&opt.RequestSerial!=singleSerial,"explicit recalculate re-arms stale individual picker");
        Finish(292);
        Check(!opt.Revalidate(292+CapacityOptimizer.SnapshotLifetimeSeconds+1,rows,4000,4000,8000)
            &&opt.Status=="stale","expired snapshot cannot apply");
        Check(opt.Begin("bulk"),"restart after stale");
        opt.Tick(420,true,rows,4000,4000,8000,0);
        opt.Reset(); // cancellation during background solver / native capture
        int cancelled=EntityQuery.Enumerations;
        for(int i=0;i<10;i++)opt.Tick(421+i,true,rows,4000,4000,8000,0);
        Check(opt.Mode==null&&opt.Status=="idle"&&!opt.HasResult&&EntityQuery.Enumerations==cancelled,
            "cancel prevents completion and no scan resumes in education tab");
        Check(opt.Begin("single"),"fresh request after cancellation");
        opt.Tick(445,true,rows,4000,4000,8000,0);
        opt.Tick(446,false,rows,4000,4000,8000,0);
        Check(opt.Mode==null&&opt.Recommended.Count==0,"closing education clears inflight request");
        cancelled=EntityQuery.Enumerations;
        opt.Tick(450,true,rows,4000,4000,8000,0);
        Check(EntityQuery.Enumerations==cancelled&&opt.Status=="idle","reopen does not restore cancelled request");
    }

    static void Main()
    {
        Equal(750,CapacityOptimization.Recommend(0,0,SchoolTier.University),"university minimum");
        Equal(16500,CapacityOptimization.Recommend(15000,0,SchoolTier.University),"university recommendation above 10000");
        Equal(30000,CapacityOptimization.Recommend(29500,0,SchoolTier.University),"university headroom cap");
        Equal(null,CapacityOptimization.Recommend(30001,0,SchoolTier.University),"over 30000 enrollment rejected");
        Equal(null,CapacityOptimization.Recommend(29999,2,SchoolTier.University),"over 30000 demand rejected");
        Equal(18000,CapacityOptimization.RecommendLocal(17999,1000,SchoolTier.University),"university enrolled floor");
        Equal(750,CapacityOptimization.RecommendLocal(0,0,SchoolTier.University),"university local floor");
        Equal(250,CapacityOptimization.RecommendLocal(0,0,SchoolTier.College),"college unchanged");
        Equal(250,CapacityOptimization.Recommend(0,0),"zero demand lower bound");
        Equal(250,CapacityOptimization.Recommend(227,0),"exact 10% below minimum");
        Equal(300,CapacityOptimization.Recommend(228,0),"round up after minimum");
        Equal(2200,CapacityOptimization.Recommend(1531,380),"real plus observed demand");
        Equal(10000,CapacityOptimization.Recommend(9500,0),"headroom cap");
        Equal(10000,CapacityOptimization.Recommend(10000,0),"exact upper enrolled");
        Equal(null,CapacityOptimization.Recommend(10001,0),"oversized current enrolled");
        Equal(null,CapacityOptimization.Recommend(9999,2),"oversized demand no silent loss");
        Equal(null,CapacityOptimization.Recommend(1,int.MaxValue),"overflow safe");
        Equal(null,CapacityOptimization.Recommend(-1,0),"invalid enrollment");
        Equal(null,CapacityOptimization.Recommend(5,-1),"invalid demand");
        Check(!CapacityOptimization.CanRecommend(null,500,1,true,out _),"unknown enrolled rejected");
        Check(!CapacityOptimization.CanRecommend(1000,null,1,true,out _),"unknown capacity rejected");
        Check(!CapacityOptimization.CanRecommend(100,1500,0,false,out _),"incomplete observations never shrink");
        Check(CapacityOptimization.CanRecommend(100,1500,0,true,out var shrink)&&shrink==250,"mature observations can shrink");
        Check(CapacityOptimization.CanRecommend(1000,1000,200,false,out var growth)&&growth==1400,"observed increase allowed");
        Equal(2,CapacityOptimization.CountExpected(1.6),"ceil aggregate once");
        Equal(1,CapacityOptimization.CountExpected(1.00000001),"ignore floating point noise");
        Equal(0,CapacityOptimization.CountExpected(0),"verified zero stays zero");
        Check(Math.Abs(CapacityOptimization.CollegeWeight(.2,.5)-.4)<1e-9,"higher education mutually exclusive");
        Check(CapacityOptimization.CollegeWeight(1,.5)==0,"university preference prevents duplicate candidates");
        Equal(300,CapacityOptimization.EstimatedUnserved(1500,1600,400),"only candidates beyond free seats unserved");
        Equal(0,CapacityOptimization.EstimatedUnserved(1500,2600,400),"current free seats absorb demand");
        Equal(2200,CapacityOptimization.Recommend(1531,380),"recommendation independent of current capacity");
        Equal(1800,CapacityOptimization.RecommendLocal(1583,1600),"headroom based on local demand not manual capacity");
        Equal(1600,CapacityOptimization.RecommendLocal(1583,900),"actual current enrolled floor, not additional demand");
        Equal(null,CapacityOptimization.RecommendLocal(10001,1000),"oversized current enrollment unsafe");
        var closest=new[]{new CapacityAllocation.Pair(0,0,100),new CapacityAllocation.Pair(1,0,200),
            new CapacityAllocation.Pair(0,1,300),new CapacityAllocation.Pair(1,1,500)};
        var demandLocal=new[]{3d,5d,4d};
        var plan=CapacityAllocation.AllocateWeighted(demandLocal,new[]{4,2},closest);
        Check(plan.Assigned[0]==4&&plan.Assigned[1]==2&&plan.ShortageByNearest[0]==2&&plan.Unreachable==4,
            "shortfall apportioned to nearest only after exhausting local alternative seats");
        var red=CapacityAllocation.Shortages(new[]{3,5,4},new[]{4,2},closest);
        Check(!red[0]&&red[1]&&!red[2],"weighted residual agrees with red borders on actual integral residents");
        var fixedPlan=CapacityAllocation.AllocateWeighted(demandLocal,new[]{4,2},closest);
        var resized=CapacityAllocation.AllocateWeighted(demandLocal,new[]{8,8},closest);
        Check(plan.Assigned.SequenceEqual(fixedPlan.Assigned)&&plan.ShortageByNearest.SequenceEqual(fixedPlan.ShortageByNearest)&&
            resized.ShortageByNearest.Sum()==0,"same original capacities yield idempotent target while live shortages respond");
        Check(CapacityOptimization.ValidDistance(3999,4000),"within route limit");
        Check(!CapacityOptimization.ValidDistance(4000,4000),"exact cutoff excluded");
        Check(!CapacityOptimization.ValidDistance(double.PositiveInfinity,4000),"unreachable excluded");
        var net=new DirectedNetwork(4,new[]{new Arc(0,1,100),new Arc(1,2,100),new Arc(2,3,100)});
        var schools=new[]{new Nearby(1,new Access(1,30)),new Nearby(0,new Access(1,30)),
            new Nearby(2,new Access(2,20)),new Nearby(3,new Access(0,10))};
        var nearest=net.ToNearestSchools(schools,4000);
        Check(nearest.From(new Access(0,0)).SchoolIndex==3,"same lane first school");
        Check(nearest.From(new Access(0,20)).SchoolIndex==0,"behind is not reachable and exact tie deterministic");
        Check(nearest.From(new Access(0,20)).Distance==110,"directed distance");
        Check(nearest.From(new Access(1,40)).SchoolIndex==2,"next ahead");
        Check(nearest.From(new Access(2,70)).SchoolIndex<0,"directed unreachable");
        Check(nearest.From(new[]{new Access(0,20),new Access(2,10)}).SchoolIndex==2,"multiple access roads");
        Check(net.ToNearestSchools(schools,250).From(new Access(0,20)).SchoolIndex==0,"configured cutoff");
        // Oracle: independently route to each school on a network with directed
        // detours, zero-length connections and widely separated same-arc destinations.
        var oracle=new DirectedNetwork(6,new[]{new Arc(0,1,1000),new Arc(1,2,400),new Arc(2,3,0),
            new Arc(3,1,500),new Arc(3,4,1000),new Arc(4,5,300),new Arc(5,2,700)});
        var sites=new[]{new Nearby(0,new Access(0,950)),new Nearby(0,new Access(3,200)),
            new Nearby(1,new Access(4,750)),new Nearby(2,new Access(1,50)),new Nearby(2,new Access(5,10)),
            new Nearby(3,new Access(1,50))};
        var caps=new[]{250,1000,4000};
        var lengths=new[]{1000,400,0,500,1000,300,700};
        foreach(var limit in caps)
        {
            var all=oracle.ToNearestSchools(sites,limit);
            var reference=Enumerable.Range(0,4).Select(id=>oracle.ToSchools(sites.Where(s=>s.SchoolIndex==id).Select(s=>s.Access))).ToArray();
            for(int arc=0;arc<lengths.Length;arc++)for(int i=0;i<=10;i++)
            {
                var home=new Access(arc,lengths[arc]*i/10d);
                double best=double.PositiveInfinity;int id=-1;
                for(int j=0;j<reference.Length;j++)
                {
                    var d=reference[j].From(home);
                    if(d<best&&d<limit){best=d;id=j;}
                }
                var result=all.From(home);
                Check(result.SchoolIndex==id&&result.Distance==best,$"oracle {limit}/{arc}/{i}");
            }
        }
        try {net.ToNearestSchools(schools,4000,new CancellationToken(true));Check(false,"cancellation");}
        catch(OperationCanceledException){Check(true,"cancellation");}
        TestRoutingAdapter();
        TestOnDemandLifecycle();TestOnDemandLifecycle(SchoolTier.University);
        Console.WriteLine($"AST optimization: {checks} checks passed (mock SDK shapes for adapter, NOT game SDK).");
    }
}
