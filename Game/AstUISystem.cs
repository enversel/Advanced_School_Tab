using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.Serialization.Entities;
using Colossal.UI;
using Colossal.UI.Binding;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Simulation;
using Game.Net;
using Game.Notifications;
using Game.Prefabs;
using Game.Rendering;
using Game.Tools;
using Game.UI;
using Newtonsoft.Json;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Scripting;
using AdvancedSchoolTab.Core;
using School = Game.Buildings.School;
using SubLane = Game.Net.SubLane;
using Road = Game.Net.Road;
using Edge = Game.Net.Edge;
using Building = Game.Buildings.Building;
using Transform = Game.Objects.Transform;
using NetNode = Game.Net.Node;

namespace AdvancedSchoolTab
{
    internal sealed class LabelDto
    {
        public string id,name;
        public int tier,projectionGeneration;
        public int? students,capacity,recommendedCapacity,baseCapacity,eligibleDemand,unservedDemand,confirmedDemand,estimatedCapacity;
        public string optimizationReason;
        public float? upkeepPercent,groundX,groundY;
        public bool capacityEditable;
        public int optimizationRequestSerial;
        public double? ratio;
        public float x,y;
        public bool selected;
    }
    internal sealed class HudDto
    {
        public int mode,tier,threshold,state,eligible,total,missing,unreachable,students,unknownHomes,preview,missingDemand,maxDistance;
        public bool education,panelConnected,capacityReady,optimizationReady,optimizationAvailable;
        public int labelProjectionGeneration;
        public string optimizationStatus,optimizationMessage,optimizationAction,optimizationMode;
        public bool optimizationPaused;
        public int optimizationCount,optimizationExpected,optimizationApplied,optimizationActionSerial,optimizationRequestSerial;
        public int? optimizationObserved;
        public int? optimizationDemand,optimizationUnreachable;
        public string selectedName;
    }
    public sealed partial class AstUISystem : UISystemBase
    {
        private const string Group="AdvancedSchoolTab";
        private ToolSystem tools;
        private PrefabSystem prefabs;
        private NameSystem names;
        private EntityQuery schoolQuery, edgeQuery, nodeQuery, homeQuery, infoQuery, previewQuery;
        private InfoviewPrefab education;
        private SchoolRegistry registry;
        private AstCapacitySystem capacitySystem;
        private CapacityOptimizer optimizer;
        private SimulationSystem simulation;
        private CameraUpdateSystem cameras;
        private CoverageController coverage;
        private SchoolMarkerVisibility markers;
        private SchoolFilter filters=SchoolFilter.All;
        private AstMode mode;
        private SchoolTier placement;
        private Entity selected;
        private bool ready,panelConnected,loggedInfo;
        private double nextSchoolRefresh,nextResidences,nextLabel,nextBars;
        private string lastContext="";
        private string optimizationAction;
        private int optimizationApplied,optimizationActionSerial;
        private uint? lastSimulationFrame;
        private double lastSimulationAdvance;
        private string lastFault="",lastPreviewProbe="";
        private int missingHomes,totalStudents;
        private List<Shade> residenceShades=new List<Shade>();
        private ValueBinding<string> labelsBinding,hudBinding,barsBinding;
        private ValueBinding<int> filterBinding;
        private ValueBinding<bool> educationBinding;
        private string lastLabels="",lastHud="",lastBars="";
        private readonly ProjectionLog labelProjectionLog=new ProjectionLog(),barProjectionLog=new ProjectionLog(),markerDecisionLog=new ProjectionLog();
        private CameraProjection labelCamera;
        private bool hasLabelFrame;
        private int labelRegistered,labelEligible,labelFiltered,labelInvalid,labelProjected;
        private ProjectionCounts labelCounts;
        private double lastLabelUiProbe=double.NegativeInfinity;
        private int uiReceived,uiPlaced,uiRendered,uiWidth,uiHeight;
        private bool uiLayerOk;
        private int labelProjectionGeneration;
        private double markerHealthySince=double.NaN;
        internal IReadOnlyList<Shade> Shades => mode==AstMode.Selected?residenceShades:Array.Empty<Shade>();

        [Preserve] protected override void OnCreate()
        {
            base.OnCreate();
            tools=World.GetOrCreateSystemManaged<ToolSystem>();
            prefabs=World.GetOrCreateSystemManaged<PrefabSystem>();
            names=World.GetOrCreateSystemManaged<NameSystem>();
            schoolQuery=GetEntityQuery(new EntityQueryDesc {
                All=new[]{ComponentType.ReadOnly<School>(),ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<PrefabRef>(),ComponentType.ReadOnly<Transform>()},
                None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Deleted>()}});
            edgeQuery=GetEntityQuery(new EntityQueryDesc {
                All=new[]{ComponentType.ReadOnly<Edge>(),ComponentType.ReadOnly<Road>(),ComponentType.ReadOnly<SubLane>()},
                None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Deleted>()}});
            nodeQuery=GetEntityQuery(new EntityQueryDesc {
                All=new[]{ComponentType.ReadOnly<NetNode>(),ComponentType.ReadOnly<SubLane>()},
                None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Deleted>()}});
            homeQuery=GetEntityQuery(new EntityQueryDesc {
                All=new[]{ComponentType.ReadOnly<ResidentialProperty>(),ComponentType.ReadOnly<Building>(),ComponentType.ReadOnly<Transform>()},
                None=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Deleted>()}});
            previewQuery=GetEntityQuery(new EntityQueryDesc {
                All=new[]{ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<PrefabRef>(),ComponentType.ReadOnly<Transform>()},
                None=new[]{ComponentType.ReadOnly<Deleted>(),ComponentType.ReadOnly<Owner>()}});
            infoQuery=GetEntityQuery(ComponentType.ReadOnly<InfoviewData>(),ComponentType.ReadOnly<PrefabData>());
            capacitySystem=World.GetOrCreateSystemManaged<AstCapacitySystem>();
            simulation=World.GetOrCreateSystemManaged<SimulationSystem>();
            cameras=World.GetExistingSystemManaged<CameraUpdateSystem>();
            var seekerQuery=GetEntityQuery(ComponentType.ReadOnly<Game.Citizens.HasSchoolSeeker>());
            var citizenQuery=GetEntityQuery(ComponentType.ReadOnly<Game.Citizens.Citizen>());
            var educationQuery=GetEntityQuery(ComponentType.ReadOnly<Game.Prefabs.EducationParameterData>());
            var timeQuery=GetEntityQuery(ComponentType.ReadOnly<Game.Common.TimeData>());
            optimizer=new CapacityOptimizer(EntityManager,edgeQuery,nodeQuery,homeQuery,seekerQuery,
                citizenQuery,educationQuery,timeQuery,World.GetOrCreateSystemManaged<Game.Simulation.CitySystem>());
            registry=new SchoolRegistry(EntityManager,names,schoolQuery,capacitySystem);
            coverage=new CoverageController(EntityManager,edgeQuery,nodeQuery,homeQuery);
            markers=new SchoolMarkerVisibility(EntityManager, GetEntityQuery(ComponentType.ReadOnly<BuildingMarkerData>(), ComponentType.ReadOnly<NotificationIconData>()), World.GetOrCreateSystemManaged<NotificationIconRenderSystem>(), World.GetOrCreateSystemManaged<IconClusterSystem>(), prefabs);
            Mod.RestoreSchoolMarkers=()=>markers?.SetActive(false);
            AddBinding(labelsBinding=new ValueBinding<string>(Group,"Labels","[]"));
            AddBinding(barsBinding=new ValueBinding<string>(Group,"CoverageBars","[]"));
            AddBinding(hudBinding=new ValueBinding<string>(Group,"Hud","{}"));
            AddBinding(filterBinding=new ValueBinding<int>(Group,"FilterMask",(int)SchoolFilter.All));
            AddBinding(educationBinding=new ValueBinding<bool>(Group,"EducationActive",false));
            AddBinding(new TriggerBinding<int>(Group,"ToggleFilter",ToggleFilter));
            AddBinding(new TriggerBinding<string>(Group,"PanelProbe",PanelProbe));
            AddBinding(new TriggerBinding<string>(Group,"LabelProbe",LabelProbe));
            AddBinding(new TriggerBinding<string>(Group,"AdjustCapacity",AdjustCapacity));
            AddBinding(new TriggerBinding<string>(Group,"RequestOptimization",RequestOptimization));
            AddBinding(new TriggerBinding<string>(Group,"OptimizeSchool",OptimizeSchool));
            AddBinding(new TriggerBinding<string>(Group,"OptimizeAll",OptimizeAll));
            Mod.Log.Info("AST bindings registered. Projection diagnostics v2; explicit optimization request protocol v1.");
        }
        protected override void OnGamePreload(Purpose purpose,GameMode gameMode)
        {
            base.OnGamePreload(purpose,gameMode);
            ready=false;ResetWorld();
        }
        protected override void OnGameLoadingComplete(Purpose purpose,GameMode gameMode)
        {
            base.OnGameLoadingComplete(purpose,gameMode);
            ready=gameMode==GameMode.Game;
            ResetWorld();
            if(ready)ResolveEducation();
        }
        private void ResetWorld()
        {
            registry?.Reset();coverage?.Stop();optimizer?.Reset();markers?.SetActive(false);
            panelConnected=false;
            education=null;loggedInfo=false;
            selected=Entity.Null;placement=SchoolTier.None;mode=AstMode.Off;
            nextSchoolRefresh=nextResidences=nextLabel=nextBars=0;
            ResetProjectionProbe();
            residenceShades.Clear();missingHomes=totalStudents=0;
            lastContext="";lastFault="";lastPreviewProbe="";
            optimizationAction=null;optimizationApplied=optimizationActionSerial=0;
            lastSimulationFrame=null;lastSimulationAdvance=0;
            filters=SchoolFilter.All;
            filterBinding?.Update((int)filters);
            PublishOff();
        }
        private bool CanEditCapacity()
            => ready && Mod.Loaded && tools.actionMode==GameMode.Game && education!=null &&
               tools.activeInfoview==education && PlacementTier()==SchoolTier.None && !(tools.activeTool is ObjectToolSystem) &&
               capacitySystem!=null && capacitySystem.Ready;
        private bool TrySchoolId(string id,out Entity e)
        {
            e=Entity.Null;
            if(string.IsNullOrEmpty(id)||id.Length>32)return false;
            var parts=id.Split(':');
            if(parts.Length!=2||!int.TryParse(parts[0],out int index)||!int.TryParse(parts[1],out int version))return false;
            e=new Entity{Index=index,Version=version};
            return registry.Valid(e)&&registry.Schools.ContainsKey(e);
        }
        private void OnCapacityChanged(bool keepIndividual=false)
        {
            // Refresh visible labels, costs and recommendation snapshot immediately.
            if(keepIndividual)optimizer?.Invalidate();else optimizer?.Reset();
            nextSchoolRefresh=nextLabel=nextBars=0;
            registry.Refresh(false,true);
        }
        private void AdjustCapacity(string payload)
        {
            if(!CanEditCapacity()||optimizer.Mode!=null||string.IsNullOrEmpty(payload)||payload.Length>36)return;
            var parts=payload.Split('|');
            if(parts.Length!=2||!TrySchoolId(parts[0],out var e))return;
            int direction=parts[1]=="+1"?1:parts[1]=="-1"?-1:0;
            if(direction==0||!capacitySystem.TryAdjust(e,direction))return;
            optimizationAction=null;optimizationApplied=0;
            OnCapacityChanged();
        }
        private void ReportOptimization(string action,int count=0)
        {
            optimizationAction=action;optimizationApplied=count;
            unchecked{optimizationActionSerial++;}
            Mod.Log.Info($"AST optimization command: {action}, {count} changes, snapshot {optimizer?.Status}, {optimizer?.Recommended.Count??0} recommendations.");
        }
        private void RequestOptimization(string command)
        {
            if(command!=null&&command.StartsWith("cancel|",StringComparison.Ordinal))
            {
                if(int.TryParse(command.Substring(7),out var serial)&&optimizer.Mode!=null&&optimizer.RequestSerial==serial)
                {optimizer.Reset();nextLabel=0;ReportOptimization("cancelled");}
                return;
            }
            if(!CanEditCapacity()||(command!="bulk"&&command!="single"))
            {ReportOptimization("rejected");return;}
            if(optimizer.Begin(command))
            {
                nextSchoolRefresh=nextLabel=0;
            }
            ReportOptimization("requested");
        }
        private bool ValidateOptimization(string expectedMode,int serial)
        {
            if(!CanEditCapacity()||!optimizer.Matches(expectedMode,serial)||!optimizer.HasResult)return false;
            // Read fresh school membership, current capacity, connection and
            // enrollment before each write, even if the usual polling is paused.
            registry.Refresh(false,true);nextLabel=0;
            return optimizer.Revalidate(UnityEngine.Time.realtimeSinceStartupAsDouble,registry.Schools.Values,
                Mod.Settings?.ElementaryDistanceMeters??4000,Mod.Settings?.HighSchoolDistanceMeters??4000,
                Mod.Settings?.HigherDistanceMeters??8000);
        }
        private void FinishOptimization(string action,int count=0)
        {
            ReportOptimization(action,count);
            optimizer.Reset();nextLabel=0;
        }
        private void OptimizeSchool(string id)
        {
            if(!CanEditCapacity()||string.IsNullOrEmpty(id)||id.Length>60)
            {ReportOptimization("rejected");return;}
            var fields=id.Split('|');
            if(fields.Length!=3||!int.TryParse(fields[1],out int shown)||!int.TryParse(fields[2],out int serial))
            {ReportOptimization("rejected");return;}
            if(!ValidateOptimization("single",serial)||!TrySchoolId(fields[0],out var e)||
                !optimizer.Recommended.TryGetValue(e,out int recommended)||shown!=recommended)
            {ReportOptimization("stale");return;}
            if(!capacitySystem.TryGetState(e,out var current))
            {optimizer.Invalidate();nextLabel=0;ReportOptimization("failed");return;}
            if(current.Effective==recommended){ReportOptimization("unchanged");return;}
            if(capacitySystem.TrySetBatch(new Dictionary<Entity,int>{{e,recommended}},true))
            {ReportOptimization("applied",1);OnCapacityChanged(true);}
            else {optimizer.Invalidate();nextLabel=0;ReportOptimization("failed");}
        }
        private void OptimizeAll(string confirmation)
        {
            var fields=(confirmation??"").Split('|');
            if(fields.Length!=2||fields[0]!="confirm"||!int.TryParse(fields[1],out int serial)||!CanEditCapacity())
            {ReportOptimization("rejected");return;}
            if(!ValidateOptimization("bulk",serial)||!optimizer.CanApplyBulk)
            {ReportOptimization("stale");return;}
            // Revalidate all members before touching any native data. Partial
            // snapshots may act on only the known subset; unknown schools stay intact.
            var rows=registry.Schools.Values.Where(row=>registry.Valid(row.Entity)).ToList();
            var recommendations=optimizer.Recommended;
            if(rows.Count==0||recommendations.Count==0||
                recommendations.Keys.Any(e=>!registry.Valid(e)||!registry.Schools.ContainsKey(e))||
                (optimizer.Ready&&(rows.Count!=recommendations.Count||
                    rows.Any(row=>!recommendations.ContainsKey(row.Entity)))))
            {optimizer.Invalidate();ReportOptimization("stale");return;}
            var changes=new Dictionary<Entity,int>();
            foreach(var pair in recommendations)
            {
                if(!capacitySystem.TryGetState(pair.Key,out var current))
                {FinishOptimization("failed");return;}
                if(current.Effective!=pair.Value)changes.Add(pair.Key,pair.Value);
            }
            if(changes.Count==0){FinishOptimization("unchanged");return;}
            if(capacitySystem.TrySetBatch(changes,true))
            {FinishOptimization("applied",changes.Count);OnCapacityChanged();}
            else FinishOptimization("failed");
        }
        private void ToggleFilter(int bit)
        {
            if(bit!=1&&bit!=2&&bit!=4)return;
            var next=(SchoolFilter)(((int)filters^bit)&(int)SchoolFilter.All);
            if(next==filters)return;
            filters=next;filterBinding.Update((int)filters);
            nextResidences=nextLabel=0;AdvanceLabelGeneration();
        }
        private void PanelProbe(string message)
        {
            if(message=="mounted") { panelConnected=true;Mod.Log.Info("AST education panel mounted."); }
            else if(message=="missing"||message=="not-mounted"){optimizer?.Reset();nextLabel=0;panelConnected=false;Mod.Log.Warn("AST native Education UI extension "+message+"; inspect UI module registry.");}
        }
        private void LabelProbe(string message)
        {
            if(mode==AstMode.Off||string.IsNullOrEmpty(message)||message.Length>128)return;
            var parts=message.Split('|');
            if(parts.Length!=7||!int.TryParse(parts[0],out int generation)||generation!=labelProjectionGeneration||
                !int.TryParse(parts[1],out int received)||!int.TryParse(parts[2],out int placed)||
                !int.TryParse(parts[3],out int rendered)||!int.TryParse(parts[4],out int width)||
                !int.TryParse(parts[5],out int height)||(parts[6]!="0"&&parts[6]!="1")||
                received<0||placed<0||rendered<0||width<0||height<0||width>100000||height>100000)return;
            uiReceived=received;uiPlaced=placed;uiRendered=rendered;uiWidth=width;uiHeight=height;
            uiLayerOk=parts[6]=="1"&&width>0&&height>0;
            lastLabelUiProbe=UnityEngine.Time.realtimeSinceStartupAsDouble;
        }
        private void AdvanceLabelGeneration()
        {
            // Health/context generation, not a per-frame sequence. An old HUD
            // probe must never suppress markers for a new context or camera.
            unchecked{labelProjectionGeneration++;}
            lastLabelUiProbe=double.NegativeInfinity;
            uiReceived=uiPlaced=uiRendered=uiWidth=uiHeight=0;uiLayerOk=false;markerHealthySince=double.NaN;
        }
        private void ResetProjectionProbe()
        {
            hasLabelFrame=false;labelCamera=default;labelCounts=null;
            labelRegistered=labelEligible=labelFiltered=labelInvalid=labelProjected=0;
            AdvanceLabelGeneration();
            labelProjectionLog.Reset();barProjectionLog.Reset();markerDecisionLog.Reset();
        }
        private CameraProjection ResolveCamera()
        {
            if(cameras==null)cameras=World.GetExistingSystemManaged<CameraUpdateSystem>();
            return CameraProjection.Resolve(cameras);
        }
        private static string LegacyCameraProbe()
        {
            // Diagnostics only: the pre-fix Cohtml camera must never influence
            // the chosen world projection, nor disable the AST update on error.
            try
            {
                var legacy=UIManager.defaultUISystem?.defaultUIView?.RenderingCamera;
                return legacy==null?"legacyUiCamera=none":$"legacyUiCamera={legacy.name}#{legacy.GetInstanceID()}, type={legacy.cameraType}";
            }
            catch(Exception error){return "legacyUiCamera=unavailable:"+error.GetType().Name;}
        }
        private void UpdateMarkerDecision(double now,SchoolFilter filter)
        {
            bool fresh=now-lastLabelUiProbe<=5d;
            var decision=ViewportProjectionPolicy.MarkerDecision(panelConnected,hasLabelFrame&&labelCamera.Ready,
                fresh,uiLayerOk,labelRegistered,labelEligible,labelFiltered,labelProjected,uiReceived,uiPlaced,uiRendered);
            bool suppress=ViewportProjectionPolicy.Suppress(decision);
            // Restore immediately on uncertainty; require a short healthy period
            // before suppressing again to avoid repeatedly rebuilding native
            // clusters while panning along the edge of the active viewport.
            if(!suppress)markerHealthySince=double.NaN;
            else
            {
                if(double.IsNaN(markerHealthySince))markerHealthySince=now;
                if(now-markerHealthySince<.25d){suppress=false;decision="healthy-debounce";}
            }
            markers?.SetActive(suppress);
            markerDecisionLog.Report(now,$"{decision}|{labelCamera.Source}|{labelCamera.CameraId}|{mode}|{filter}",()=>
                $"AST marker decision: {decision}; requestedSuppression={suppress}; suppressedPrefabs={markers?.SuppressedPrefabCount??0}; panel={panelConnected}; "+
                $"registered={labelRegistered}; eligible={labelEligible}; filtered={labelFiltered}; invalid={labelInvalid}; "+
                $"filter={(int)filter}; mode={mode}; generation={labelProjectionGeneration}; projected={labelProjected}; labelUI received={uiReceived}, laidOut={uiPlaced}, rendered={uiRendered}, layer={uiWidth}x{uiHeight}, layerOk={uiLayerOk}, heartbeat={fresh}; "+labelCamera.Describe());
        }
        private void ResolveEducation()
        {
            if(education!=null)return;
            // This is a proposed INTERNAL prefab ID, not translated text.
            // If it is absent on this game build, log exact available IDs and fail closed.
            if(prefabs.TryGetPrefab(new PrefabID(nameof(InfoviewPrefab),"Education"),out PrefabBase p)&&p is InfoviewPrefab view)
            {education=view;Mod.Log.Info("AST education infoview resolved: "+view.name);return;}
            if(loggedInfo)return;loggedInfo=true;
            var ids=new List<string>();
            using(var entities=infoQuery.ToEntityArray(Unity.Collections.Allocator.Temp))
                foreach(var e in entities)
                    if(prefabs.TryGetPrefab(EntityManager.GetComponentData<PrefabData>(e),out PrefabBase candidate))
                        ids.Add(candidate.name);
            Mod.Log.Warn("AST Education infoview ID not found. Available: "+string.Join(", ",ids));
        }
        private SchoolTier PlacementTier()
        {
            if(!(tools.activeTool is ObjectToolSystem objectTool) ||
                objectTool.actualMode!=ObjectToolSystem.Mode.Create||objectTool.isUpgradeMode)return SchoolTier.None;
            var active=tools.activePrefab;
            if(active==null||!prefabs.TryGetEntity(active,out var p)||!EntityManager.Exists(p)||
                EntityManager.HasComponent<ServiceUpgradeData>(p))return SchoolTier.None;
            return registry.PrefabTier(p);
        }
        private void PreviewProbe(string status)
        {
            if(lastPreviewProbe==status)return;
            lastPreviewProbe=status;Mod.Log.Info("AST placement preview: "+status);
        }
        private PreviewSite? ReadPreview(SchoolTier tier)
        {
            // Use the game's actual temporary building and its resolved road
            // connection. Do not infer an edge from mouse position or Euclidean
            // proximity (wrong for bridges, parallel roads and intersections).
            var active=tools.activePrefab;
            if(active==null||!prefabs.TryGetEntity(active,out var p)||!registry.Valid(p)||
                !EntityManager.HasComponent<SchoolData>(p)||registry.PrefabTier(p)!=tier){PreviewProbe("active school prefab unavailable");return null;}
            int capacity=EntityManager.GetComponentData<SchoolData>(p).m_StudentCapacity;
            if(capacity<=0){PreviewProbe("active school capacity unavailable");return null;}
            PreviewSite? found=null;int matches=0;
            using(var entities=previewQuery.ToEntityArray(Unity.Collections.Allocator.Temp))
                foreach(var e in entities)
                {
                    var temp=EntityManager.GetComponentData<Temp>(e);
                    if(temp.m_Original!=Entity.Null||(temp.m_Flags&TempFlags.Delete)!=0||
                        EntityManager.GetComponentData<PrefabRef>(e).m_Prefab!=p)continue;
                    matches++;var b=EntityManager.GetComponentData<Building>(e);var road=b.m_RoadEdge;
                    if(road==Entity.Null||!EntityManager.Exists(road))continue;
                    // The tool can reference a temporary copy of an existing road.
                    if(EntityManager.HasComponent<Temp>(road))road=EntityManager.GetComponentData<Temp>(road).m_Original;
                    if(!registry.Valid(road)||!EntityManager.HasComponent<Road>(road)||
                        !math.isfinite(b.m_CurvePosition)||b.m_CurvePosition<0||b.m_CurvePosition>1)continue;
                    var site=new PreviewSite(road,(float)Math.Round(b.m_CurvePosition,3),capacity,p);
                    if(found.HasValue&&!found.Value.Equals(site)){PreviewProbe("ambiguous temporary school buildings");return null;}
                    found=site;
                }
            PreviewProbe(found.HasValue?"resolved temporary school road connection":matches>0?"temporary school has no resolved car road":"no matching temporary school building");
            return found;
        }
        [Preserve] protected override void OnUpdate()
        {
            if(!Mod.Loaded||!ready||tools.actionMode!=GameMode.Game)
            {optimizer?.Reset();markers?.SetActive(false);if(mode!=AstMode.Off){coverage.Stop();registry.StopDemand();residenceShades.Clear();mode=AstMode.Off;} PublishOff();return;}
            try
            {
                double now=UnityEngine.Time.realtimeSinceStartupAsDouble;
                uint currentFrame=simulation.frameIndex;
                if(!lastSimulationFrame.HasValue||lastSimulationFrame.Value!=currentFrame)
                {lastSimulationFrame=currentFrame;lastSimulationAdvance=now;}
                ResolveEducation();
                bool edu=education!=null&&tools.activeInfoview==education;
                var currentTier=PlacementTier();
                bool showStats=edu||currentTier!=SchoolTier.None;
                if(now>=nextSchoolRefresh||(showStats&&mode==AstMode.Off))
                {
                    registry.Refresh(true,showStats);
                    nextSchoolRefresh=now+(showStats?1:3);
                }
                var selectedEntity=tools.selected;
                bool hasSchool=registry.Schools.TryGetValue(selectedEntity,out var school)&&registry.Valid(selectedEntity);
                AstMode next=SchoolPolicy.Context(true,edu,currentTier,hasSchool);
                if(next!=mode||selected!=selectedEntity||currentTier!=placement)
                {
                    if(mode==AstMode.Placement&&next!=AstMode.Placement){coverage.Stop();registry.StopDemand();lastPreviewProbe="";}
                    residenceShades.Clear();missingHomes=totalStudents=0;
                    nextResidences=nextLabel=nextBars=0;
                    if(next!=mode||currentTier!=placement)AdvanceLabelGeneration();
                    UpdateBars("[]");
                }
                mode=next;placement=currentTier;selected=selectedEntity;

                string context=$"{mode}|{placement}|{(hasSchool?selected.Index:-1)}";
                if(lastContext!=context)
                {lastContext=context;Mod.Log.Info("AST context: "+context);}
                if(educationBinding.value!=edu)educationBinding.Update(edu);
                optimizer.Tick(now,CanEditCapacity(),registry.Schools.Values,
                    Mod.Settings?.ElementaryDistanceMeters??4000,Mod.Settings?.HighSchoolDistanceMeters??4000,
                    Mod.Settings?.HigherDistanceMeters??8000,simulation.frameIndex);
                if(mode==AstMode.Off){markers?.SetActive(false);PublishOff();return;}

                if(mode==AstMode.Selected&&hasSchool&&SchoolPolicy.Visible(school.Tier,filters))
                {
                    if(now>=nextResidences)
                    {
                        var counts=registry.StudentHomes(school,out missingHomes,out totalStudents);
                        var marks=new List<Shade>(counts.Count);
                        foreach(var kv in counts)
                        {
                            if(!registry.Valid(kv.Key))continue;
                            var position=EntityManager.GetComponentData<Transform>(kv.Key).m_Position;
                            marks.Add(new Shade(position,7f,SchoolPolicy.ResidenceAlpha(kv.Value)));
                        }
                        residenceShades=marks;nextResidences=now+.8;
                    }
                }
                else { residenceShades.Clear();missingHomes=totalStudents=0; }

                int threshold=Mod.Settings?.CoverageExclusionPercent??SchoolPolicy.DefaultThreshold;
                int maxDistance=Mod.Settings?.DistanceFor(placement)??SchoolPolicy.DefaultRoadDistance(placement);
                if(mode==AstMode.Placement)
                {
                    var demand=registry.PollDemand(placement,now);
                    coverage.Tick(now,CoverageRequest.Make(registry.Schools.Values,placement,threshold,maxDistance),demand,ReadPreview(placement));
                    if(coverage.Result==null){UpdateBars("[]");barProjectionLog.Report(now,$"pending|{placement}",()=>$"AST coverage bars: awaiting coverage result; tier={placement}.");}
                    else if(now>=nextBars){PublishBars(now);nextBars=now+.06;}
                }
                else UpdateBars("[]");

                if(now>=nextLabel)
                {
                    PublishLabels(now,edu?filters:SchoolFilter.All);
                    nextLabel=now+.045;
                }
                UpdateMarkerDecision(now,edu?filters:SchoolFilter.All);
                var hud=new HudDto{mode=(int)mode,tier=(int)(mode==AstMode.Placement?placement:hasSchool?school.Tier:SchoolTier.None),
                    education=edu,panelConnected=panelConnected,threshold=threshold,maxDistance=maxDistance,labelProjectionGeneration=labelProjectionGeneration,
                    optimizationAvailable=CanEditCapacity(),
                    optimizationReady=CanEditCapacity()&&optimizer.CanApplyBulk,
                    optimizationMode=CanEditCapacity()?optimizer.Mode:null,optimizationRequestSerial=optimizer.RequestSerial,
                    optimizationStatus=CanEditCapacity()?optimizer.Status:"unavailable",
                    optimizationMessage=CanEditCapacity()?optimizer.Status:"unavailable",
                    optimizationPaused=now-lastSimulationAdvance>=3,optimizationObserved=optimizer.HasResult?(int?)optimizer.ObservedSeekers:null,
                    optimizationDemand=optimizer.TotalDemand,optimizationUnreachable=optimizer.UnreachableDemand,
                    optimizationAction=optimizationAction,optimizationApplied=optimizationApplied,optimizationActionSerial=optimizationActionSerial,
                    optimizationCount=CanEditCapacity()?optimizer.Recommended.Count:0,optimizationExpected=registry.Schools.Count,
                    state=(int)(mode==AstMode.Placement?coverage.State:CoverageState.Ready),
                    eligible=coverage.Result?.EligibleSchools??0,total=coverage.Result?.TotalSchools??0,
                    missing=(coverage.Result?.UnknownSchools??0)+(coverage.Result?.MissingSchoolAccess??0)+(coverage.Result?.MissingHomeAccess??0),
                    unreachable=coverage.Result?.Unreachable??0,students=totalStudents,unknownHomes=missingHomes,
                    preview=mode==AstMode.Placement?coverage.PreviewStatus:0,
                    capacityReady=mode==AstMode.Placement&&(coverage.Result?.CapacityReady??false),
                    missingDemand=mode==AstMode.Placement?(coverage.Result?.MissingDemand??0):0,
                    selectedName=mode==AstMode.Selected&&hasSchool&&SchoolPolicy.Visible(school.Tier,filters)?names.GetRenderedLabelName(selected):null};
                UpdateHud(JsonConvert.SerializeObject(hud));
            }
            catch(Exception error)
            {
                // No repeated error storms, stale overlay or writes after an unexpected SDK incompatibility.
                string key=error.GetType().FullName+":"+error.Message;
                if(lastFault!=key){lastFault=key;Mod.Log.Error(error);}
                coverage.Stop();registry.StopDemand();optimizer?.Reset();residenceShades.Clear();mode=AstMode.Off;markers?.SetActive(false);
                ready=false;PublishOff();
            }
        }
        private void PublishLabels(double now,SchoolFilter filter)
        {
            var previousCamera=labelCamera;bool previousFrame=hasLabelFrame,previousVisible=labelProjected>0;
            labelCamera=ResolveCamera();hasLabelFrame=true;
            labelRegistered=registry.Schools.Count;
            labelEligible=labelFiltered=labelInvalid=labelProjected=0;
            labelCounts=new ProjectionCounts();
            var rows=new List<LabelDto>();
            foreach(var row in registry.Schools.Values)
            {
                if(!registry.Valid(row.Entity)){labelInvalid++;continue;}
                if(!SchoolPolicy.Visible(row.Tier,filter)){labelFiltered++;continue;}
                labelEligible++;
                var p=row.Position; p.y+=row.MarkerHeight;
                if(!labelCounts.Project(labelCamera,p,out float x,out float y))continue;
                bool editable=CanEditCapacity()&&row.Students.HasValue&&row.Capacity.HasValue&&row.BaseCapacity.HasValue;
                int? recommendation=editable&&optimizer.Recommended.TryGetValue(row.Entity,out int proposed)?proposed:(int?)null;
                bool projectedGround=labelCamera.TryProject(row.Position,out float groundX,out float groundY);
                rows.Add(new LabelDto{id=row.Entity.Index+":"+row.Entity.Version,tier=(int)row.Tier,name=row.Name,
                    students=row.Students,capacity=row.Capacity,ratio=SchoolPolicy.Occupancy(row.Students,row.Capacity),
                    baseCapacity=row.BaseCapacity,recommendedCapacity=recommendation,capacityEditable=editable,optimizationRequestSerial=optimizer.RequestSerial,
                    optimizationReason=editable?
                        (optimizer.UnavailableReason.TryGetValue(row.Entity,out string reason)?reason:recommendation.HasValue?null:optimizer.Status):"unsupported",
                    estimatedCapacity=editable&&optimizer.EstimatedCapacity.TryGetValue(row.Entity,out int estimate)?(int?)estimate:null,
                    eligibleDemand=editable&&optimizer.EligibleDemand.TryGetValue(row.Entity,out int eligible)?(int?)eligible:null,
                    unservedDemand=editable&&optimizer.UnservedDemand.TryGetValue(row.Entity,out int shortage)?(int?)shortage:null,
                    confirmedDemand=editable&&optimizer.ConfirmedDemand.TryGetValue(row.Entity,out int confirmed)?(int?)confirmed:null,
                    upkeepPercent=row.BaseCapacity.HasValue&&row.Capacity.HasValue?(float?)(100*CapacityAdjustmentPolicy.CostMultiplier(row.BaseCapacity.Value,row.Capacity.Value)):null,
                    groundX=projectedGround?(float?)groundX:null,groundY=projectedGround?(float?)groundY:null,
                    x=x,y=y,selected=mode==AstMode.Selected&&selected==row.Entity});
            }
            // Retain selected labels and suppress extreme overlap. CSS uses percentages rather than
            // physical pixels, avoiding DPI inconsistency between Unity and Gameface.
            rows.Sort((a,b)=>
            {
                int c=b.selected.CompareTo(a.selected);
                return c!=0?c:string.CompareOrdinal(a.id,b.id);
            });
            // UI performs accurate label-rectangle overlap and native panel exclusion.
            labelProjected=rows.Count;
            if(previousFrame&&(previousCamera.CameraId!=labelCamera.CameraId||previousCamera.Source!=labelCamera.Source||
                previousVisible!=(labelProjected>0)))AdvanceLabelGeneration();
            foreach(var row in rows)row.projectionGeneration=labelProjectionGeneration;
            UpdateLabels(JsonConvert.SerializeObject(rows));
            labelProjectionLog.Report(now,$"{labelCamera.Source}|{labelCamera.CameraId}|{mode}|{(int)filter}|{labelRegistered>0}|{labelEligible>0}|{labelProjected>0}",()=>
                $"AST label projection: {labelCamera.Describe()}; {LegacyCameraProbe()}; mode={mode}, filter={(int)filter}, selected={selected.Index}:{selected.Version}; "+
                $"registered={labelRegistered}, eligible={labelEligible}, filtered={labelFiltered}, invalid={labelInvalid}; "+labelCounts.Describe());
        }
        private void PublishBars(double now)
        {
            var camera=ResolveCamera();
            var result=coverage.Result;
            if(result==null){UpdateBars("[]");return;}
            var counts=new ProjectionCounts();
            // Compact tuples limit binding size on large city views. Positions
            // use the same projection as the game-tested school label layer.
            var rows=new List<object[]>();
            foreach(var bar in coverage.DisplayBars)
            {
                if(!counts.Project(camera,bar.Position,out float x,out float y))continue;
                rows.Add(new object[]{bar.Entity.Index+":"+bar.Entity.Version,
                    Math.Round(x,5),Math.Round(y,5),Math.Round(bar.Fill,3),Math.Round(bar.Forecast,3),bar.Shortage});
            }
            barProjectionLog.Report(now,$"{camera.Source}|{camera.CameraId}|{placement}|{rows.Count>0}|{counts.Total>0}",()=>
                $"AST coverage bars: {rows.Count}/{result.Bars.Count} visible residences; tier={placement}; {camera.Describe()}; "+counts.Describe());
            UpdateBars(JsonConvert.SerializeObject(rows));
        }
        private void UpdateBars(string value)
        {if(value!=lastBars){lastBars=value;barsBinding?.Update(value);}}
        private void UpdateLabels(string value)
        {if(value!=lastLabels){lastLabels=value;labelsBinding?.Update(value);}}
        private void UpdateHud(string value)
        {if(value!=lastHud){lastHud=value;hudBinding?.Update(value);}}
        private void PublishOff()
        {
            if(hasLabelFrame||!double.IsNegativeInfinity(lastLabelUiProbe))ResetProjectionProbe();
            UpdateLabels("[]");UpdateBars("[]");UpdateHud("{}");
            if(educationBinding!=null&&educationBinding.value)educationBinding.Update(false);
        }
        [Preserve] protected override void OnDestroy()
        {
            markers?.SetActive(false);Mod.RestoreSchoolMarkers=null;coverage?.Dispose();optimizer?.Dispose();registry?.Reset();residenceShades.Clear();
            base.OnDestroy();
        }
    }
}
