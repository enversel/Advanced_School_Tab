using System;
using System.Collections.Generic;
using System.Globalization;
using AdvancedSchoolTab.Core;
using Colossal;
using Colossal.Localization;
using Game.SceneFlow;

namespace AdvancedSchoolTab
{
    internal static class Locale
    {
        internal static string Active
        {
            get
            {
                // Do not depend on an unverified compile-time locale property.
                try
                {
                    var manager=GameManager.instance?.localizationManager;
                    if(manager!=null)
                    {
                        foreach(string member in new[]{"activeLocaleId","activeLocale"})
                        {
                            var prop=manager.GetType().GetProperty(member);
                            if(prop?.GetValue(manager) is string locale&&!string.IsNullOrEmpty(locale))
                                return LocaleCatalog.Canonical(locale);
                        }
                    }
                }
                catch {}
                return LocaleCatalog.Canonical(CultureInfo.CurrentUICulture.Name);
            }
        }
        internal static void Register(Setting setting)
        {
            var manager=GameManager.instance?.localizationManager;
            if(manager==null)return;
            // Game locale IDs are authoritative, including zh-HANS/zh-CN aliases.
            var locales=new HashSet<string>(manager.GetSupportedLocales(),StringComparer.OrdinalIgnoreCase);
            foreach(string locale in LocaleCatalog.Locales)locales.Add(locale);
            foreach(string locale in locales)
            {
                var entries=new Dictionary<string,string>();
                foreach(string key in LocaleCatalog.Keys)
                    entries["AdvancedSchoolTab."+key]=LocaleCatalog.Text(locale,key);
                string page=setting.id;
                entries["Options.SECTION["+page+"]"]="Advanced School Tab";
                entries["Options.TAB["+page+"."+Setting.TabGeneral+"]"]=LocaleCatalog.Text(locale,"General");
                entries["Options.GROUP["+page+"."+Setting.GroupCoverage+"]"]=LocaleCatalog.Text(locale,"Group");
                foreach(var item in new[]{
                    (nameof(Setting.CoverageExclusionPercent),"Option","OptionDesc"),
                    (nameof(Setting.ElementaryDistanceMeters),"ElementaryDistance","DistanceDesc"),
                    (nameof(Setting.HighSchoolDistanceMeters),"HighDistance","DistanceDesc"),
                    (nameof(Setting.HigherDistanceMeters),"HigherDistance","DistanceDesc"),
                    (nameof(Setting.ResetAccessibility),"ResetAccessibility","ResetAccessibilityDesc")})
                {
                    string path=page+"."+nameof(Setting)+"."+item.Item1;
                    entries["Options.OPTION["+path+"]"]=LocaleCatalog.Text(locale,item.Item2);
                    entries["Options.OPTION_DESCRIPTION["+path+"]"]=LocaleCatalog.Text(locale,item.Item3);
                }
                manager.AddSource(locale,new MemorySource(entries));
            }
        }
    }
}
