using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;
using AdvancedSchoolTab.Core;

namespace AdvancedSchoolTab
{
    [FileLocation("ModsSettings/AdvancedSchoolTab/settings")]
    [SettingsUIGroupOrder(GroupCoverage)]
    [SettingsUIShowGroupName(GroupCoverage)]
    public sealed class Setting : ModSetting
    {
        public const string TabGeneral = "General";
        public const string GroupCoverage = "Coverage";
        private int threshold = SchoolPolicy.DefaultThreshold;
        public Setting(IMod mod) : base(mod) { }
        [SettingsUISection(TabGeneral, GroupCoverage)]
        [SettingsUISlider(min = 1, max = 100, step = 1, scalarMultiplier = 1)]
        public int CoverageExclusionPercent
        {
            get => threshold;
            set => threshold = SchoolPolicy.ClampThreshold(value);
        }
        public override void SetDefaults() => CoverageExclusionPercent = SchoolPolicy.DefaultThreshold;
    }
}
