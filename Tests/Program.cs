using System;
using System.Collections.Generic;
using System.Threading;
using AdvancedSchoolTab.Core;

static class Program
{
    static int count;
    static void Check(bool ok, string msg)
    { count++; if (!ok) throw new Exception(msg); }
    static void Equal(double expected, double actual, string msg)
    { Check(expected == actual || Math.Abs(expected - actual) < 1e-8, msg + ": " + actual); }
    static void Main()
    {
        var E=SchoolTier.Elementary; var H=SchoolTier.HighSchool; var C=SchoolTier.College;
        Check(SchoolPolicy.DefaultThreshold==95,"default");
        Check(SchoolPolicy.ClampThreshold(0)==1 && SchoolPolicy.ClampThreshold(101)==100,"clamp");
        Check(SchoolPolicy.Included(E,99,100,100),"99%");
        Check(!SchoolPolicy.Included(E,100,100,100),"100%");
        Check(!SchoolPolicy.Included(H,110,100,100),"over 100%");
        Check(SchoolPolicy.Included(E,399,500,80),"79.8%");
        Check(!SchoolPolicy.Included(E,400,500,80),"exact 80%");
        Check(!SchoolPolicy.Included(E,401,500,80),"over 80%");
        Check(SchoolPolicy.Included(E,400,600,80),"upgrade capacity");
        Check(SchoolPolicy.Included(C,999,100,80),"college unchanged");
        Check(!SchoolPolicy.Included(E,1,0,100),"zero capacity");
        Check(!SchoolPolicy.Included(E,null,100,100),"unknown students");
        Check(!SchoolPolicy.Included(E,5,null,100),"unknown capacity");
        Check(SchoolPolicy.Included(E,int.MaxValue-1,int.MaxValue,100),"overflow");
        Equal(.8,SchoolPolicy.Occupancy(400,500).Value,"actual ratio");
        Equal(2d/3,SchoolPolicy.Occupancy(400,600).Value,"capacity ratio");
        Equal(1,SchoolPolicy.Occupancy(510,500).Value,"clamped overfull");
        Check(SchoolPolicy.Occupancy(null,500)==null,"unknown");
        Check(SchoolPolicy.Visible(C,SchoolFilter.Higher) && SchoolPolicy.Visible(SchoolTier.University,SchoolFilter.Higher),"higher");
        Check(!SchoolPolicy.Visible(H,SchoolFilter.Elementary),"filter");
        Check(!SchoolPolicy.Visible(E,SchoolFilter.None),"none");
        Check(SchoolPolicy.Context(false,true,E,true)==AstMode.Off,"loading");
        Check(SchoolPolicy.Context(true,true,E,true)==AstMode.Placement,"placement wins");
        Check(SchoolPolicy.Context(true,false,SchoolTier.None,true)==AstMode.Off,"passive");
        Check(SchoolPolicy.Context(true,true,SchoolTier.None,true)==AstMode.Selected,"selected");
        Check(SchoolPolicy.Context(true,true,SchoolTier.None,false)==AstMode.Overview,"overview");
        Check(SchoolPolicy.Name("메리데일 거리",E,1,true)=="메리데일 초등학교","Korean road");
        Check(SchoolPolicy.Name("메리데일 거리",E,2,true)=="메리데일 제2초등학교","Korean ordinal");
        Check(SchoolPolicy.NextName("메리데일 거리",E,true,new HashSet<string>{"메리데일 초등학교"})=="메리데일 제2초등학교","dedupe");
        Check(SchoolPolicy.NextName("메리데일 거리",E,true,new HashSet<string>(),2)=="메리데일 제2초등학교","existing manually named school counts");
        Check(SchoolPolicy.Name("Meridale Street",E,1,false)=="Meridale Street Elementary School","English");
        Check(SchoolPolicy.Name("",E,1,true)==null,"no road");
        Check(SchoolPolicy.CoverageFill(100)>SchoolPolicy.CoverageFill(1000),"distance scale");
        Check(SchoolPolicy.CoverageFill(250)==1&&SchoolPolicy.CoverageFill(0)==1,"near full");
        Check(SchoolPolicy.CoverageFill(4000)==0&&SchoolPolicy.CoverageFill(5000)==0,"far empty");
        Check(SchoolPolicy.CoverageFill(double.PositiveInfinity)==0,"unreachable empty");
        Check(SchoolPolicy.CoverageFill(2125)==.5f,"linear halfway");
        Check(SchoolPolicy.DefaultRoadDistance(SchoolTier.Elementary)==4000&&SchoolPolicy.DefaultRoadDistance(SchoolTier.HighSchool)==4000,"school range defaults");
        Check(SchoolPolicy.DefaultRoadDistance(SchoolTier.College)==8000&&SchoolPolicy.DefaultRoadDistance(SchoolTier.University)==8000,"higher range defaults");
        Check(SchoolPolicy.ClampRoadDistance(249)==250&&SchoolPolicy.ClampRoadDistance(10001)==10000,"slider bounds");
        Check(SchoolPolicy.ClampRoadDistance(612)==500&&SchoolPolicy.ClampRoadDistance(625)==750,"250m quantization");
        Check(SchoolPolicy.CoverageFill(250,250)==0&&SchoolPolicy.CoverageFill(62,250)==1,"minimum range nondegenerate");
        Check(SchoolPolicy.CoverageFill(4000,8000)>0&&SchoolPolicy.CoverageFill(8000,8000)==0,"university cutoff");
        var cutoffFlags=CapacityAllocation.Shortages(new[]{1,1},new[]{0},new[]{new CapacityAllocation.Pair(0,0,7999),new CapacityAllocation.Pair(1,0,8000)},maxRoadDistance:8000);
        Check(cutoffFlags[0]&&!cutoffFlags[1],"capacity configurable cutoff");
        Check(SchoolPolicy.ResidenceAlpha(0)==0 && SchoolPolicy.ResidenceAlpha(8)>SchoolPolicy.ResidenceAlpha(1),"residence density");

        // one-way loop: 0 -> 1 -> 2 -> 0, and isolated 3 -> 4
        var net=new DirectedNetwork(5,new[]{new Arc(0,1,100),new Arc(1,2,250),new Arc(2,0,500),new Arc(3,4,40)});
        var result=net.ToSchools(new[]{new Access(0,60),new Access(1,200)});
        Equal(40,result.From(new Access(0,20)),"same lane ahead");
        Equal(210,result.From(new Access(0,90)),"not backwards on one-way");
        Equal(30,result.From(new Access(1,170)),"nearest");
        Equal(310,result.From(new Access(2,250)),"road detour");
        Equal(double.PositiveInfinity,result.From(new Access(3,20)),"disconnected");
        Equal(40,result.From(new[]{new Access(0,20),new Access(3,0)}),"multi-access");
        var filtered=net.ToSchools(new[]{new Access(1,200)});
        Equal(280,filtered.From(new Access(0,20)),"saturated nearest excluded");
        Equal(double.PositiveInfinity,net.ToSchools(Array.Empty<Access>()).From(new Access(0,0)),"no source");
        Equal(10,net.ToSchools(new[]{new Access(0,100)}).From(new Access(0,90)),"destination boundary");
        Equal(0,net.ToSchools(new[]{new Access(0,100)}).From(new Access(1,0)),"shared endpoint");
        var path=new DirectedNetwork(4,new[]{new Arc(0,1,50),new Arc(1,2,0),new Arc(2,3,40)});
        Equal(70,path.ToSchools(new[]{new Access(2,30)}).From(new Access(0,10)),"connector");
        // elevated and lower roads use different endpoint identities even where coordinates coincide.
        var overpass=new DirectedNetwork(4,new[]{new Arc(0,1,100),new Arc(2,3,100)});
        Equal(double.PositiveInfinity,overpass.ToSchools(new[]{new Access(1,50)}).From(new Access(0,50)),"no false overpass junction");
        var cancel=new CancellationToken(true);
        try { net.ToSchools(new[]{new Access(0,60)},cancel); Check(false,"cancel"); }
        catch(OperationCanceledException){Check(true,"cancel");}
        TestCapacityAllocation();
        Check(CapacityAdjustmentPolicy.Next(1600,1)==1700,"manual plus 100");
        Check(CapacityAdjustmentPolicy.Next(1600,-1)==1500,"manual minus 100");
        Check(CapacityAdjustmentPolicy.Next(300,-1)==250,"minimum endpoint");
        Check(CapacityAdjustmentPolicy.Next(9950,1)==10000,"maximum endpoint");
        Check(CapacityAdjustmentPolicy.Next(250,-1)==250&&CapacityAdjustmentPolicy.Next(10000,1)==10000,"range limits");
        Check(CapacityAdjustmentPolicy.Next(17500,-1)==10000&&CapacityAdjustmentPolicy.Next(17500,1)==17500,"vanilla oversized first step");
        Check(CapacityAdjustmentPolicy.Next(200,1)==300&&CapacityAdjustmentPolicy.Next(200,-1)==200,"vanilla small first step");
        Check(CapacityAdjustmentPolicy.Next(1600,0)==1600,"invalid direction");
        Check(CapacityAdjustmentPolicy.Offset(1600,2000)==400,"per-building delta");
        Check(CapacityAdjustmentPolicy.Effective(2100,400)==2500,"physical upgrade changes baseline");
        Check(CapacityAdjustmentPolicy.Effective(500,-600)==250,"negative delta clamp");
        Equal(1.25,CapacityAdjustmentPolicy.CostMultiplier(1600,2000),"upkeep proportion");
        Equal(.5,CapacityAdjustmentPolicy.CostMultiplier(1600,800),"upkeep decrease");
        Check(!CapacityAdjustmentPolicy.SafeAutomatic(1500,1400)&&CapacityAdjustmentPolicy.SafeAutomatic(1500,1600),"preserve enrolled");
        Check(!CapacityAdjustmentPolicy.SafeAutomatic(11000,10000),"above cap skip automation");
        foreach(var tier in new[]{SchoolTier.Elementary,SchoolTier.HighSchool,SchoolTier.College})
            Check(CapacityAdjustmentPolicy.MinimumFor(tier)==250&&CapacityAdjustmentPolicy.MaximumFor(tier)==10000,"non-university limits unchanged");
        var university=SchoolTier.University;
        Check(CapacityAdjustmentPolicy.Next(17500,-1,university)==17400&&CapacityAdjustmentPolicy.Next(17500,1,university)==17600,"large vanilla university +/-100");
        Check(CapacityAdjustmentPolicy.Next(800,-1,university)==750&&CapacityAdjustmentPolicy.Next(29950,1,university)==30000,"university endpoints");
        Check(CapacityAdjustmentPolicy.Next(750,-1,university)==750&&CapacityAdjustmentPolicy.Next(30000,1,university)==30000,"university boundary no-op");
        Check(CapacityAdjustmentPolicy.Offset(17500,20000,university)==2500&&CapacityAdjustmentPolicy.Effective(17500,2500,university)==20000,"university offset roundtrip");
        Check(CapacityAdjustmentPolicy.ScaleAmount(1000,15000,30000,tier:university)==2000,"university upkeep above old cap");
        Check(CapacityAdjustmentPolicy.SafeAutomatic(17500,19000,university)&&!CapacityAdjustmentPolicy.SafeAutomatic(30001,30000,university),"university auto protects enrollment");
        Console.WriteLine($"AST core: {count} checks passed.");
    }

    static CapacityAllocation.Pair Pair(int home, int school, double distance)
        => new CapacityAllocation.Pair(home, school, distance);

    static void Shortages(int[] demand, int[] seats, CapacityAllocation.Pair[] pairs,
        string expected, string msg)
    {
        var actual = CapacityAllocation.Shortages(demand, seats, pairs);
        Check(actual.Length == demand.Length && actual.Length == expected.Length,
            msg + " length");
        string got = string.Concat(Array.ConvertAll(actual, value => value ? "1" : "0"));
        Check(got == expected, msg + ": " + got);
    }

    static void TestCapacityAllocation()
    {
        // Same school, nearest first; partially served homes are still red.
        var demand = new[] { 3, 5, 2 };
        var seats = new[] { 6 };
        Shortages(demand, seats,
            new[] { Pair(2, 0, 1200), Pair(1, 0, 300), Pair(0, 0, 100) },
            "011", "capacity closest first and partial");
        Check(demand[0] == 3 && demand[1] == 5 && demand[2] == 2 && seats[0] == 6,
            "capacity does not mutate caller snapshot");

        Shortages(new[] { 3, 2 }, new[] { 4, 1 },
            new[] { Pair(0, 0, 100), Pair(1, 0, 200), Pair(1, 1, 500) },
            "00", "capacity remaining students find fallback school");
        Shortages(new[] { 5 }, new[] { 2, 3 },
            new[] { Pair(0, 0, 200), Pair(0, 1, 300) },
            "0", "capacity household can split across schools");
        Shortages(new[] { 5 }, new[] { 2, 2 },
            new[] { Pair(0, 0, 200), Pair(0, 1, 300) },
            "1", "capacity insufficient even with fallback");

        Shortages(new[] { 3, 3 }, new[] { 3 },
            new[] { Pair(1, 0, 100), Pair(0, 0, 100) },
            "01", "capacity distance tie deterministic by home index");
        Shortages(new[] { 3, 3 }, new[] { 3 },
            new[] { Pair(0, 0, 100), Pair(1, 0, 100) },
            "01", "capacity distance tie independent of pair order");

        Shortages(new[] { 1, 1, 1, 1, 1, 0, -1 }, new[] { 0, -1 },
            new[] { Pair(0, 0, 3999.999), Pair(1, 0, 4000),
                Pair(2, 0, double.PositiveInfinity), Pair(3, 1, 100),
                Pair(4, 0, double.NaN), Pair(5, 0, 100), Pair(6, 0, 100),
                Pair(-1, 0, 100), Pair(7, 0, 100), Pair(1, -1, 0), Pair(1, 3, 0) },
            "1000000", "capacity below 4km, exact cutoff, unknown and zero demand");
        Shortages(new[] { 2, 3 }, Array.Empty<int>(), Array.Empty<CapacityAllocation.Pair>(),
            "00", "capacity no schools no evidence of shortage");
        Shortages(new[] { 2, 3 }, new[] { 10 },
            new[] { Pair(0, 0, 100), Pair(0, 0, 100), Pair(1, 0, 1000) },
            "00", "capacity duplicate pairs do not duplicate demand");
        Shortages(new[] { 2, 3 }, new[] { 2 },
            new[] { Pair(0, 0, 100), Pair(1, 0, 1000) },
            "01", "capacity baseline lacks seats");
        Shortages(new[] { 2, 3 }, new[] { 2, 3 },
            new[] { Pair(0, 0, 100), Pair(1, 0, 1000), Pair(1, 1, 200) },
            "00", "capacity preview expansion resolves shortage");
        Shortages(new[] { 1, 1 }, new[] { 1 },
            new[] { Pair(0, 0, -1), Pair(1, 0, 20) },
            "00", "capacity rejects negative distance");
        try
        {
            CapacityAllocation.Shortages(new[] { 1 }, new[] { 1 },
                new[] { Pair(0,0,10) }, new CancellationToken(true));
            Check(false, "capacity cancellation");
        }
        catch (OperationCanceledException) { Check(true, "capacity cancellation"); }
    }
}
