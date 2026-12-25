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
        internal static System.Action RestoreSchoolMarkers;

        public void OnLoad(UpdateSystem updateSystem)
        {
            Settings = new Setting(this);
            Settings.RegisterInOptionsUI();
            AssetDatabase.global.LoadSettings(nameof(AdvancedSchoolTab), Settings, new Setting(this));
            Locale.Register(Settings);
            Loaded = true;
            updateSystem.UpdateAt<AstUISystem>(SystemUpdatePhase.UIUpdate);
            // Overlay buffer writers must run before the renderer consumes their commands.
            updateSystem.UpdateAt<AstOverlaySystem>(SystemUpdatePhase.UIUpdate);
            Log.Info("AST 0.1.0 test candidate loaded; passive education context, no toolbar button.");
        }

        public void OnDispose()
        {
            Loaded = false;
            RestoreSchoolMarkers?.Invoke(); RestoreSchoolMarkers=null;
            Settings?.UnregisterInOptionsUI();
            Settings = null;
            Log.Info("AST disposed.");
        }
    }
}
