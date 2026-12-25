// Complement the existing test-only adapter shapes for compile coverage.
// These are not (and cannot be used as) the native CS2 SDK.
namespace Game.Citizens
{
    public struct HasSchoolSeeker { public Unity.Entities.Entity m_Seeker; }
    public struct SchoolSeeker { public int m_Level; }
    public struct Student {}
    public struct HouseholdMember { public Unity.Entities.Entity m_Household; }
}
namespace Game.Buildings
{
    public struct PropertyRenter { public Unity.Entities.Entity m_Property; }
    public struct ResidentialProperty {}
}
