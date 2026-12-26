// Complement the existing test-only adapter shapes for compile coverage.
// These are not (and cannot be used as) the native CS2 SDK.
namespace Game.Citizens
{
    public struct HasSchoolSeeker { public Unity.Entities.Entity m_Seeker; }
    public struct SchoolSeeker { public int m_Level; }
    public struct Student {public int m_Level;}
    public enum CitizenAge {Child,Teen,Adult,Elderly}
    public enum CitizenPseudoRandom {StudyWillingness}
    public struct Citizen {public short m_BirthDay;public byte m_WellBeing;public CitizenAge GetAge()=>0;public int GetEducationLevel()=>0;public int GetFailedEducationCount()=>0;public FakeRandom GetPseudoRandom(CitizenPseudoRandom kind)=>default;}
    public struct FakeRandom {public float NextFloat()=>0;}
    public struct HealthProblem {}
    public struct Worker {}
    public static class CitizenUtils {public static bool IsDead(HealthProblem p)=>false;}
    [System.Flags] public enum HouseholdFlags {Tourist=1,MovedIn=4}
    public struct Household {public HouseholdFlags m_Flags;}
    public struct HouseholdMember { public Unity.Entities.Entity m_Household; }
}
namespace Game.Buildings
{
    public struct PropertyRenter { public Unity.Entities.Entity m_Property; }
    public struct ResidentialProperty {}
}

namespace Game.Agents {public struct MovingAway {}}
namespace Game.Common {public struct TimeData {}}
namespace Game.Prefabs {public struct EducationParameterData {}}
namespace Game.City {public struct CityModifier {}}
namespace Game.Simulation {
    public class CitySystem {public Unity.Entities.Entity City{get;} public CitySystem(Unity.Entities.Entity city=default){City=city;}}
    public static class TimeSystem {public static int GetDay(uint f,Game.Common.TimeData d)=>0;}
    public static class ApplyToSchoolSystem {
        public static float GetEnteringProbability(Game.Citizens.CitizenAge age,bool worker,int level,int wellbeing,float willingness,System.Collections.Generic.List<Game.City.CityModifier> modifiers,ref Game.Prefabs.EducationParameterData p)=>0;
    }
}
