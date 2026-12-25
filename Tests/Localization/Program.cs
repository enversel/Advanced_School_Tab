using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AdvancedSchoolTab;
using AdvancedSchoolTab.Core;
using Game.SceneFlow;

static class Program
{
    private static int checks;
    private static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
    static string Placeholders(string s)=>string.Join(",",Regex.Matches(s,@"\{\d+\}").Select(m=>m.Value).OrderBy(x=>x));
    static void Main()
    {
        Locale.Register(new Setting(null));
        var manager=GameManager.instance.localizationManager;
        Check(LocaleCatalog.Locales.Count==10,"exact ten catalogs");
        foreach(string locale in LocaleCatalog.Locales)
        {
            Check(manager.Sources.ContainsKey(locale),"registered "+locale);
            var dict=manager.Sources[locale].Entries;
            foreach(string key in LocaleCatalog.Keys)
            {
                string t=LocaleCatalog.Text(locale,key);
                Check(!string.IsNullOrWhiteSpace(t),locale+":"+key);
                Check(dict["AdvancedSchoolTab."+key]==t,"UI key mapping "+key);
                Check(Placeholders(LocaleCatalog.Text("en-US",key))==Placeholders(t),"placeholders "+key);
            }
            foreach(string prop in new[]{"CoverageExclusionPercent","ElementaryDistanceMeters","HighSchoolDistanceMeters","HigherDistanceMeters","ResetAccessibility"})
            {
                Check(dict.TryGetValue("Options.OPTION[AST.Setting."+prop+"]",out string label)&&!string.IsNullOrWhiteSpace(label),"native "+prop);
                Check(dict.TryGetValue("Options.OPTION_DESCRIPTION[AST.Setting."+prop+"]",out string desc)&&!string.IsNullOrWhiteSpace(desc),"native desc "+prop);
            }
            var tiers=new[]{SchoolTier.Elementary,SchoolTier.HighSchool,SchoolTier.College,SchoolTier.University};
            foreach(var tier in tiers)
            {
                string a=LocaleCatalog.SchoolName("Maple",tier,1,locale),b=LocaleCatalog.SchoolName("Maple",tier,2,locale);
                Check(a.Contains("Maple")&&a.Contains(LocaleCatalog.Text(locale,tier.ToString()))&&b!=a&&b.Contains("2"),locale+" name");
                Check(LocaleCatalog.NextSchoolName("Maple",tier,locale,new HashSet<string>{a})==b,locale+" duplicate");
            }
        }
        Check(manager.Sources["zh-CN"].Entries["AdvancedSchoolTab.Elementary"]=="小学","Chinese alias");
        Check(manager.Sources["it-IT"].Entries["AdvancedSchoolTab.HighSchool"]=="High School","English fallback");
        Check(LocaleCatalog.Canonical("zh-HANT")=="en-US"&&LocaleCatalog.Canonical("pt-PT")=="en-US","unrelated variants fallback");
        Check(LocaleCatalog.SchoolName("메리데일 거리",SchoolTier.Elementary,2,"ko-KR")=="메리데일 제2초등학교","Korean exact name");
        Check(LocaleCatalog.SchoolName("Meridale Street",SchoolTier.Elementary,1,"en-US")=="Meridale Street Elementary School","English exact name");
        Check(Locale.Active=="ko-KR","active game locale");
        manager.activeLocaleId="zh-CN";
        Check(Locale.Active=="zh-HANS","active alias");
        Console.WriteLine($"AST localization: {checks} checks passed (mock SDK registration; not real game).");
    }
}
