using System;
using System.Collections.Generic;

namespace Colossal { public sealed class MemorySource { public Dictionary<string,string> Entries; public MemorySource(Dictionary<string,string> entries){Entries=entries;} } }
namespace Colossal.Localization
{
    public sealed class LocalizationManager
    {
        public string activeLocaleId {get;set;}="ko-KR";
        public readonly Dictionary<string,Colossal.MemorySource> Sources=new Dictionary<string,Colossal.MemorySource>();
        public string[] GetSupportedLocales()=>new[]{"en-US","zh-CN","it-IT"};
        public void AddSource(string locale,Colossal.MemorySource source)=>Sources.Add(locale,source);
    }
}
namespace Game.SceneFlow
{
    public class GameManager
    {
        public static GameManager instance {get;}=new GameManager();
        public Colossal.Localization.LocalizationManager localizationManager {get;}=new Colossal.Localization.LocalizationManager();
    }
}
namespace Game.Modding {public interface IMod {}}
namespace Colossal.IO.AssetDatabase
{
    public sealed class FileLocationAttribute:Attribute {public FileLocationAttribute(string value){}}
}
namespace Game.Settings
{
    public abstract class ModSetting
    {
        public string id=>"AST";
        protected ModSetting(Game.Modding.IMod mod){}
        public void ApplyAndSave(){}
        public abstract void SetDefaults();
    }
    public sealed class SettingsUIGroupOrderAttribute:Attribute {public SettingsUIGroupOrderAttribute(params string[] names){}}
    public sealed class SettingsUIShowGroupNameAttribute:Attribute {public SettingsUIShowGroupNameAttribute(params string[] names){}}
    public sealed class SettingsUISectionAttribute:Attribute {public SettingsUISectionAttribute(string tab,string group){}}
    public sealed class SettingsUISliderAttribute:Attribute {public int min,max,step,scalarMultiplier;}
    public sealed class SettingsUIButtonAttribute:Attribute {}
}
