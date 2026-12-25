using System;
using System.Collections.Generic;
using Game.Prefabs;
using Game.Rendering;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedSchoolTab
{
    // Only the vanilla school location marker prefab is disabled. No warning
    // categories, icon entities, building data or other markers are removed.
    // Restore only the enable flags AST actually changed.
    internal sealed class SchoolMarkerVisibility
    {
        private readonly EntityManager em;
        private readonly EntityQuery query;
        private readonly NotificationIconRenderSystem renderer;
        private readonly PrefabSystem prefabs;
        private readonly HashSet<Entity> changed = new HashSet<Entity>();
        private bool active, failed;
        internal SchoolMarkerVisibility(EntityManager em, EntityQuery query, NotificationIconRenderSystem renderer, PrefabSystem prefabs)
        { this.em=em; this.query=query; this.renderer=renderer; this.prefabs=prefabs; }

        internal void SetActive(bool want)
        {
            if(!want)
            {
                active=false;
                if(changed.Count==0)return;
                try
                {
                    foreach(var entity in changed)
                        if(em.Exists(entity)&&em.HasComponent<NotificationIconDisplayData>(entity))
                            em.SetComponentEnabled<NotificationIconDisplayData>(entity,true);
                    renderer.DisplayDataUpdated();
                    Mod.Log.Info("AST restored vanilla school map markers: "+changed.Count);
                }
                catch(Exception error){Mod.Log.Error(error);}
                finally{changed.Clear();}
                return;
            }
            if(active||failed)return;
            active=true;
            try
            {
                using(var entities=query.ToEntityArray(Allocator.Temp))
                    foreach(var entity in entities)
                    {
                        if(em.GetComponentData<BuildingMarkerData>(entity).m_BuildingType!=BuildingType.School||
                           !em.HasComponent<NotificationIconDisplayData>(entity)||
                           !em.IsComponentEnabled<NotificationIconDisplayData>(entity))continue;
                        em.SetComponentEnabled<NotificationIconDisplayData>(entity,false);
                        changed.Add(entity);
                        if(em.HasComponent<PrefabData>(entity)&&prefabs.TryGetPrefab(em.GetComponentData<PrefabData>(entity),out PrefabBase prefab))
                            Mod.Log.Info("AST suppressed vanilla school map marker: "+prefab.name);
                    }
                if(changed.Count>0)renderer.DisplayDataUpdated();
                else Mod.Log.Warn("AST no enabled school location marker prefab matched; vanilla markers retained.");
            }
            catch(Exception error)
            {Mod.Log.Error(error);failed=true;SetActive(false);}
        }
    }
}
