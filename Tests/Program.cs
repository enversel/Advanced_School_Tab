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
        Check(SchoolPolicy.DefaultThreshold==100,"default");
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
        Console.WriteLine($"AST core: {count} checks passed.");
    }
}
