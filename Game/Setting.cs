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
        private int elementaryDistance=SchoolPolicy.DefaultRoadDistance(SchoolTier.Elementary);
        private int highDistance=SchoolPolicy.DefaultRoadDistance(SchoolTier.HighSchool);
        private int higherDistance=SchoolPolicy.DefaultRoadDistance(SchoolTier.University);
        public Setting(IMod mod) : base(mod) { }
        [SettingsUISection(TabGeneral, GroupCoverage)]
        [SettingsUISlider(min = 1, max = 100, step = 1, scalarMultiplier = 1)]
        public int CoverageExclusionPercent
        {
            get => threshold;
            set => threshold = SchoolPolicy.ClampThreshold(value);
        }
        [SettingsUISection(TabGeneral, GroupCoverage)]
        [SettingsUISlider(min = 250, max = 10000, step = 250, scalarMultiplier = 1)]
        public int ElementaryDistanceMeters
        {get=>elementaryDistance;set=>elementaryDistance=SchoolPolicy.ClampRoadDistance(value);}
        [SettingsUISection(TabGeneral, GroupCoverage)]
        [SettingsUISlider(min = 250, max = 10000, step = 250, scalarMultiplier = 1)]
        public int HighSchoolDistanceMeters
        {get=>highDistance;set=>highDistance=SchoolPolicy.ClampRoadDistance(value);}
        [SettingsUISection(TabGeneral, GroupCoverage)]
        [SettingsUISlider(min = 250, max = 10000, step = 250, scalarMultiplier = 1)]
        public int HigherDistanceMeters
        {get=>higherDistance;set=>higherDistance=SchoolPolicy.ClampRoadDistance(value);}
        // Native action button at the end of the Coverage group; not a saved toggle.
        [SettingsUISection(TabGeneral, GroupCoverage)]
        [SettingsUIButton]
        public bool ResetAccessibility
        {
            set
            {
                if (!value) return;
                SetDefaults();
                ApplyAndSave();
            }
        }
        internal int DistanceFor(SchoolTier tier)=>tier==SchoolTier.Elementary?ElementaryDistanceMeters:
            tier==SchoolTier.HighSchool?HighSchoolDistanceMeters:HigherDistanceMeters;
        public override void SetDefaults()
        {
            CoverageExclusionPercent=SchoolPolicy.DefaultThreshold;
            ElementaryDistanceMeters=SchoolPolicy.DefaultRoadDistance(SchoolTier.Elementary);
            HighSchoolDistanceMeters=SchoolPolicy.DefaultRoadDistance(SchoolTier.HighSchool);
            HigherDistanceMeters=SchoolPolicy.DefaultRoadDistance(SchoolTier.University);
        }
    }
}
