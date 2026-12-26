using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;

namespace AdvancedSchoolTab
{
    public sealed class Mod : IMod
    {
        internal static readonly ILog Log = LogManager.GetLogger("AdvancedSchoolTab.Mod").SetShowsErrorsInUI(false);
        internal static Setting Settings { get; private set; }
        internal static bool Loaded { get; private set; }
        internal static System.Action RestoreSchoolMarkers, RestoreCapacityCorrections;

        public void OnLoad(UpdateSystem updateSystem)
        {
            Settings = new Setting(this);
            Settings.RegisterInOptionsUI();
            AssetDatabase.global.LoadSettings(nameof(AdvancedSchoolTab), Settings, new Setting(this));
            Locale.Register(Settings);
            Loaded = true;
            updateSystem.UpdateAt<AstUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateBefore<AstCapacitySystem,AstUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<AstCapacitySystem>(SystemUpdatePhase.PreTool);
            updateSystem.UpdateBefore<AstCapacityBeforeSave,Game.Serialization.BeginPrefabSerializationSystem>(SystemUpdatePhase.Serialize);
            // Overlay buffer writers must run before the renderer consumes their commands.
            updateSystem.UpdateAt<AstOverlaySystem>(SystemUpdatePhase.UIUpdate);
            Log.Info("AST v0.2.1 loaded; coordinate-based labels, on-demand optimization and proportional upkeep/staff.");
        }

        public void OnDispose()
        {
            Loaded = false;
            // Economy/capacity cleanup cannot be skipped if an unrelated UI
            // marker system throws during the mod lifecycle.
            try { RestoreCapacityCorrections?.Invoke(); }
            catch (System.Exception e) { Log.Error(e); }
            finally { RestoreCapacityCorrections=null; }
            try { RestoreSchoolMarkers?.Invoke(); }
            catch (System.Exception e) { Log.Error(e); }
            finally { RestoreSchoolMarkers=null; }
            Settings?.UnregisterInOptionsUI();
            Settings = null;
            Log.Info("AST disposed.");
        }
    }
}
