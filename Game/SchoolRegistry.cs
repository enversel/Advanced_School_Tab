using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Game.Buildings;
using Game.Citizens;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Game.UI;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using School = Game.Buildings.School;
using Building = Game.Buildings.Building;
using Road = Game.Net.Road;
using PropertyRenter = Game.Buildings.PropertyRenter;
using Student = Game.Buildings.Student;
using Transform = Game.Objects.Transform;
using AdvancedSchoolTab.Core;

namespace AdvancedSchoolTab
{
    internal sealed class SchoolRow
    {
        internal Entity Entity, Road, Street;
        internal SchoolTier Tier;
        internal string Name;
        internal int? Students, Capacity, BaseCapacity;
        internal float3 Position;
        internal float RoadPosition;
        internal float MarkerHeight;
    }
    internal sealed class HomeRow
    {
        internal Entity Entity, Road;
        internal float RoadPosition;
        internal float3 Position;
        internal float MarkerHeight;
    }
    internal sealed class SchoolRegistry
    {
        private readonly EntityManager em;
        private readonly NameSystem names;
        private readonly EntityQuery schoolQuery;
        private readonly AstCapacitySystem capacitySystem;
        private readonly HashSet<Entity> encountered = new HashSet<Entity>();
        private readonly HashSet<Entity> pending = new HashSet<Entity>();
        private bool baseline;
        // A bounded snapshot, not a scan of all city residents. Only actual School.Student
        // buffers of the placement's education tier contribute, with global deduplication.
        private SchoolTier demandTier;
        private List<Entity> demandSchools;
        private int demandSchoolIndex,demandStudentIndex,demandMissing;
        private Dictionary<Entity,int> demandHomes;
        private HashSet<Entity> demandSeen;
        private DemandSnapshot demandResult;
        private double nextDemand;
        internal Dictionary<Entity, SchoolRow> Schools { get; private set; } = new Dictionary<Entity, SchoolRow>();
        internal SchoolRegistry(EntityManager em, NameSystem names, EntityQuery schoolQuery, AstCapacitySystem capacitySystem)
        { this.em = em; this.names = names; this.schoolQuery = schoolQuery; this.capacitySystem=capacitySystem; }

        internal void Reset()
        { Schools.Clear(); encountered.Clear(); pending.Clear(); baseline = false; StopDemand(); }

        internal bool Valid(Entity e) => e != Entity.Null && em.Exists(e) &&
            !em.HasComponent<Deleted>(e) && !em.HasComponent<Temp>(e);

        internal SchoolTier PrefabTier(Entity prefab)
        {
            return Valid(prefab) && em.HasComponent<SchoolData>(prefab)
                ? SchoolPolicy.Tier(em.GetComponentData<SchoolData>(prefab).m_EducationLevel) : SchoolTier.None;
        }

        internal void Refresh(bool allowNaming, bool includeStats)
        {
            var next = new Dictionary<Entity, SchoolRow>();
            using (var entities = schoolQuery.ToEntityArray(Allocator.Temp))
                foreach (var e in entities)
                {
                    if (!Valid(e)) continue;
                    var prefab = em.GetComponentData<PrefabRef>(e).m_Prefab;
                    var tier = PrefabTier(prefab);
                    // School prefab upgrades are not independent institutions.
                    if (tier == SchoolTier.None || em.HasComponent<Owner>(e)) continue;
                    var building = em.GetComponentData<Building>(e);
                    int? capacity = null;
                    if (includeStats && UpgradeUtils.TryGetCombinedComponent(em, e, prefab, out SchoolData combined) &&
                        combined.m_StudentCapacity >= 0)
                    {
                        capacity = combined.m_StudentCapacity;
                    }
                    int? enrolled = null;
                    if (includeStats && em.HasBuffer<Student>(e))
                    {
                        var unique = new HashSet<Entity>();
                        foreach (var student in em.GetBuffer<Student>(e, true))
                            if (Valid(student.m_Student)) unique.Add(student.m_Student);
                        enrolled = unique.Count;
                    }
                    var row = new SchoolRow
                    {
                        Entity = e, Tier = tier, Capacity = capacity, Students = enrolled,
                        BaseCapacity=includeStats?capacitySystem?.BaselineOf(e):null,
                        Name = includeStats ? names.GetRenderedLabelName(e) : null,
                        Position = em.GetComponentData<Transform>(e).m_Position, Road = building.m_RoadEdge,
                        RoadPosition = building.m_CurvePosition, Street = GetStreet(building.m_RoadEdge),
                        MarkerHeight = em.HasComponent<ObjectGeometryData>(prefab)
                            ? math.clamp(em.GetComponentData<ObjectGeometryData>(prefab).m_Bounds.max.y + 3f, 6f, 150f) : 12f
                    };
                    next[e] = row;
                    if (encountered.Add(e) && baseline) pending.Add(e);
                }
            encountered.RemoveWhere(e => !next.ContainsKey(e));
            pending.RemoveWhere(e => !next.ContainsKey(e));
            Schools = next;
            if (!baseline) { baseline = true; return; }
            if (allowNaming) ApplyPendingNames();
        }

        private Entity GetStreet(Entity road)
        {
            if (!Valid(road) || !em.HasComponent<Road>(road) || !em.HasComponent<Aggregated>(road))
                return Entity.Null;
            var street = em.GetComponentData<Aggregated>(road).m_Aggregate;
            return Valid(street) ? street : Entity.Null;
        }
        private void ApplyPendingNames()
        {
            if(pending.Count==0)return;
            // Existing saves are baselined on map load. New buildings only.
            // Vanilla custom names persist and are never overwritten by AST.
            var done = new List<Entity>();
            var used = new Dictionary<(Entity, SchoolTier), HashSet<string>>();
            var existingCounts = new Dictionary<(Entity, SchoolTier), int>();
            foreach (var row in Schools.Values)
            {
                if (row.Street == Entity.Null) continue;
                var key = (row.Street, row.Tier);
                if (!pending.Contains(row.Entity)) { existingCounts.TryGetValue(key, out int n); existingCounts[key] = n + 1; }
                if (!names.TryGetCustomName(row.Entity, out var name) || string.IsNullOrWhiteSpace(name)) continue;
                if (!used.TryGetValue(key, out var set)) used[key] = set = new HashSet<string>(StringComparer.Ordinal);
                set.Add(name);
            }
            var ordered = new List<Entity>(pending);
            ordered.Sort((x,y) => x.Index.CompareTo(y.Index));
            string locale = Locale.Active;
            foreach (var entity in ordered)
            {
                if (!Schools.TryGetValue(entity, out var row)) { done.Add(entity); continue; }
                if (em.HasComponent<CustomName>(entity) || (names.TryGetCustomName(entity, out var existing) && !string.IsNullOrWhiteSpace(existing)))
                { if(row.Street!=Entity.Null){var known=(row.Street,row.Tier);existingCounts.TryGetValue(known,out int n);existingCounts[known]=n+1;} done.Add(entity); continue; }
                // Wait until the game has resolved the actual road aggregate.
                if (row.Street == Entity.Null) continue;
                string roadName = names.GetRenderedLabelName(row.Street);
                if (string.IsNullOrWhiteSpace(roadName) || roadName.Contains("Assets.") || roadName.Contains("Assets["))
                    continue;
                var key = (row.Street, row.Tier);
                if (!used.TryGetValue(key, out var set)) used[key] = set = new HashSet<string>(StringComparer.Ordinal);
                existingCounts.TryGetValue(key, out int count);
                var name = LocaleCatalog.NextSchoolName(roadName, row.Tier, locale, set, count + 1);
                if (string.IsNullOrEmpty(name)) continue;
                names.SetCustomName(entity, name);
                row.Name = name;
                set.Add(name); existingCounts[key] = count + 1; done.Add(entity);
                Mod.Log.Info("AST named newly placed school: " + name);
            }
            foreach (var entity in done) pending.Remove(entity);
        }

        internal void StopDemand()
        {
            demandTier=SchoolTier.None;demandSchools=null;demandHomes=null;demandSeen=null;
            demandResult=null;nextDemand=0;demandSchoolIndex=demandStudentIndex=demandMissing=0;
        }
        internal DemandSnapshot PollDemand(SchoolTier tier,double now)
        {
            if(tier!=demandTier){StopDemand();demandTier=tier;}
            if(demandSchools==null&&now>=nextDemand)
            {
                demandSchools=Schools.Values.Where(s=>s.Tier==tier).Select(s=>s.Entity)
                    .OrderBy(e=>e.Index).ToList();
                demandSchoolIndex=demandStudentIndex=demandMissing=0;
                demandHomes=new Dictionary<Entity,int>();demandSeen=new HashSet<Entity>();
            }
            if(demandSchools==null)return demandResult;
            var clock=Stopwatch.StartNew();int processed=0;
            while(demandSchoolIndex<demandSchools.Count)
            {
                var school=demandSchools[demandSchoolIndex];
                if(!Valid(school)||!em.HasBuffer<Student>(school))
                {demandSchoolIndex++;demandStudentIndex=0;continue;}
                var buffer=em.GetBuffer<Student>(school,true);
                while(demandStudentIndex<buffer.Length)
                {
                    var citizen=buffer[demandStudentIndex++].m_Student;
                    if(Valid(citizen)&&demandSeen.Add(citizen))
                    {
                        if(TryStudentHome(citizen,out var home))
                        {demandHomes.TryGetValue(home,out int n);demandHomes[home]=n+1;}
                        else demandMissing++;
                    }
                    if(++processed>=800||((processed&63)==0&&clock.ElapsedMilliseconds>=3))return demandResult;
                }
                demandSchoolIndex++;demandStudentIndex=0;
            }
            var fresh=new DemandSnapshot(demandHomes,demandMissing,demandSeen.Count);
            if(!fresh.Same(demandResult))
            {
                demandResult=fresh;
                Mod.Log.Info($"AST student demand: tier={tier}, actual enrolled {fresh.Total}, {fresh.Homes.Count} homes, {fresh.Missing} unknown residences.");
            }
            demandSchools=null;demandHomes=null;demandSeen=null;nextDemand=now+12;
            return demandResult;
        }
        private bool TryStudentHome(Entity citizen,out Entity home)
        {
            home=Entity.Null;
            if(!em.HasComponent<HouseholdMember>(citizen))return false;
            var household=em.GetComponentData<HouseholdMember>(citizen).m_Household;
            if(!Valid(household)||!em.HasComponent<PropertyRenter>(household))return false;
            home=em.GetComponentData<PropertyRenter>(household).m_Property;
            return Valid(home)&&em.HasComponent<ResidentialProperty>(home)&&em.HasComponent<Transform>(home);
        }
        internal Dictionary<Entity, int> StudentHomes(SchoolRow school, out int missing, out int total)
        {
            var result = new Dictionary<Entity, int>();
            var seen = new HashSet<Entity>();
            missing = total = 0;
            if (!Valid(school.Entity) || !em.HasBuffer<Student>(school.Entity)) return result;
            foreach (var entry in em.GetBuffer<Student>(school.Entity, true))
            {
                var citizen = entry.m_Student;
                if (!Valid(citizen) || !seen.Add(citizen)) continue;
                total++;
                if (!em.HasComponent<HouseholdMember>(citizen)) { missing++; continue; }
                var household = em.GetComponentData<HouseholdMember>(citizen).m_Household;
                if (!Valid(household) || !em.HasComponent<PropertyRenter>(household)) { missing++; continue; }
                var home = em.GetComponentData<PropertyRenter>(household).m_Property;
                if (!Valid(home) || !em.HasComponent<ResidentialProperty>(home) ||
                    !em.HasComponent<Transform>(home)) { missing++; continue; }
                result.TryGetValue(home,out int count);
                result[home] = count + 1;
            }
            return result;
        }
    }
}
