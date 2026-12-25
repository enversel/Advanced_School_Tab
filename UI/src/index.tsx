import React,{useEffect,useRef,useState} from "react";
import {ModRegistrar,ModuleRegistry} from "cs2/modding";
import {bindValue,trigger,useValue} from "cs2/api";
import {useLocalization} from "cs2/l10n";
import {badgeWidth,badgeHeight,compactSize,barWidth,barHeight,filterBits,Hud,Label,CoverageBar,labelText,localeInt,localePercent,parse,percent,layoutLabels,layoutBars,editableSchool,adjustmentPayload,canOptimizeSchool,capacityCostPercent,labelWidth,optimizationPanelRect,layoutOptimizationTargets,inspectableSchool,hasRecommendation,optimizationWidth,optimizationHeight} from "./policy";
import {schoolIcons,rings,unknownRing} from "./school-art";
import {capacityText,CapacityTextKey} from "./capacity-text";
import "./styles.css";

const group="AdvancedSchoolTab";
const education=bindValue(group,"EducationActive",false);
const filters=bindValue(group,"FilterMask",7);
const schoolLabels=bindValue(group,"Labels","[]");
const coverageBars=bindValue(group,"CoverageBars","[]");
const hud=bindValue(group,"Hud","{}");
let panelFound=false;
let filterElement:HTMLDivElement|null=null;

function useText() {
  const {translate}=useLocalization();
  return (key:string, fallback:string)=>translate("AdvancedSchoolTab."+key,fallback)||fallback;
}
const types=["","Elementary","HighSchool","College","University"];
const enTypes=["","Elementary School","High School","College","University"];
const groupNames=["","{0} · Elementary schools","{0} · High schools","{0} · Colleges","{0} · Universities"];

// These layout constraints intentionally live in JS as well as CSS. A missing
// stylesheet must never put dozens of badges into the vanilla Game flex layout.
const worldLayer:React.CSSProperties={position:"absolute",left:0,top:0,width:"100%",height:"100%",pointerEvents:"none"};
const badgeLayout:React.CSSProperties={position:"absolute",width:badgeWidth+"rem",height:badgeHeight+"rem",display:"flex",flexDirection:"column",transform:"translate(-50%,-100%)",color:"#eaf4fa",pointerEvents:"none",whiteSpace:"nowrap"};
const legendLayout:React.CSSProperties={position:"absolute",right:"46rem",bottom:"125rem",width:"270rem",maxWidth:"320rem",display:"flex",flexDirection:"column",padding:"8rem 12rem",backgroundColor:"rgba(17,37,50,.94)",color:"#e6f0f3",fontSize:"12rem",pointerEvents:"none"};

function FilterRows() {
  const active=useValue(education);
  const mask=useValue(filters);
  const t=useText();
  useEffect(()=>{
    if(active)trigger(group,"PanelProbe","mounted");
  },[active]);
  if(!active)return null;
  const text=[t("OnlyElementary","Show elementary schools"),t("OnlyHigh","Show high schools"),t("OnlyHigher","Show colleges and universities")];
  return <div className="ast-filterRows" ref={element=>{filterElement=element;}} role="group" aria-label={t("FilterTitle","School display")}>
    {filterBits.map((bit,index)=><button key={bit} className="ast-filterRow" role="checkbox"
      aria-checked={(mask&bit)!==0} onClick={()=>trigger(group,"ToggleFilter",bit)}>
      <span className={"ast-checkbox"+((mask&bit)!==0?" ast-checked":"")}>{(mask&bit)!==0?"✓":""}</span>
      <span>{text[index]}</span>
    </button>)}
  </div>;
}
function nativePanelRight(width:number):number {
  // Read-only geometry. The AST filters are embedded inside the vanilla panel;
  // measure ancestors without changing its DOM or relying on hashed CSS names.
  let e:HTMLElement|null=filterElement,right=0;
  try{
    while(e){
      const r=e.getBoundingClientRect();
      if(r.left<width*.35&&r.width>150&&r.width<width*.60)right=Math.max(right,r.right);
      e=e.parentElement;
    }
  }catch{}
  return right;
}
type CapacityCopy=(key:CapacityTextKey)=>string;
function stopAction(event:React.SyntheticEvent){
  event.preventDefault();event.stopPropagation();
}
function reasonCopy(code:string|null|undefined,copy:CapacityCopy):string {
  // Machine tokens cross the binding; no raw English SDK reason enters the UI.
  const value=(code||"").toLowerCase().replace(/[\s_-]+/g,"");
  if(["paused","pause"].includes(value))return copy("Paused");
  if(["waiting","warmup","warming","observing","pending","immature"].includes(value))return copy("Waiting");
  if(["working","calculating","solving"].includes(value))return copy("Working");
  if(["nodemand","noobserved","unobserved","noseekers"].includes(value))return copy("NoDemand");
  if(["missingroad","noroad","unreachable","roadmissing","disconnected","unknownroad","unknownschool"].includes(value))return copy("MissingRoad");
  if(["partial","missingdata","unknown","unknownorigin","unknownhome","missinghome","insufficient","incomplete"].includes(value))return copy("Insufficient");
  if(["unsafe","toomany","aboveMax".toLowerCase(),"belowenrolled","invalid","oversized"].includes(value))return copy("Unsafe");
  if(value==="unsupported")return copy("Unsupported");
  return copy("Unavailable");
}
function actionCopy(state:Hud,copy:CapacityCopy,locale:string):string|null {
  switch(state.optimizationAction){
    case "applied":return copy("Applied").replace("{0}",localeInt(state.optimizationApplied??0,locale));
    case "unchanged":return copy("Unchanged");
    case "stale":return copy("Stale");
    case "rejected":return copy("Rejected");
    case "failed":return copy("Failed");
    case "unavailable":return copy("Unavailable")+" · "+copy("NoApply");
    default:return null;
  }
}
function OptimizationPanel({state,copy,locale,individual,enabledAll,enabledSingle,onToggle,onAll,left,top,confirmAll,feedback,pending,blocked}:{
  state:Hud;copy:CapacityCopy;locale:string;individual:boolean;enabledAll:boolean;enabledSingle:boolean;onToggle:()=>void;onAll:()=>void;left:number;top:number;confirmAll:boolean;
  feedback:string|null;pending:boolean;blocked:boolean;
}){
  const count=localeInt(state.optimizationCount??0,locale);
  const expected=localeInt(state.optimizationExpected??state.optimizationCount??0,locale);
  const placement=state.mode===3;
  const status=placement?copy("Placement"):state.optimizationStatus==="partial"?copy("Partial").replace("{0}",count).replace("{1}",expected):
    state.optimizationReady===true?copy("Ready").replace("{0}",count):reasonCopy(state.optimizationMessage||state.optimizationStatus,copy);
  const routeComputed=!placement&&(state.optimizationStatus==="ready"||state.optimizationStatus==="partial");
  const unavailableDetail=placement||enabledAll?null:
    state.optimizationStatus==="partial"?reasonCopy(state.optimizationMessage||"partial",copy):null;
  return <section className="ast-optPanel" style={{position:"absolute",left:left+"px",top:top+"px",width:optimizationWidth+"rem",height:optimizationHeight+"rem",boxSizing:"border-box",pointerEvents:"auto"}} aria-label={copy("Title")}
    onMouseDown={event=>event.stopPropagation()} onMouseUp={event=>event.stopPropagation()} onClick={event=>event.stopPropagation()}>
    <strong className="ast-optTitle">{copy("Title")}</strong>
    <button type="button" className={"ast-optButton"+(!enabledAll?" ast-optBlocked":"")+(confirmAll?" ast-optConfirm":"")} disabled={placement||pending} aria-disabled={!enabledAll||pending}
      title={!enabledAll?status:undefined} onClick={event=>{stopAction(event);if(!placement&&!pending)onAll();}}>{confirmAll?copy("ConfirmAll").replace("{0}",count):copy("All")}</button>
    <span className="ast-saveWarning">{copy("Save")}</span>
    <button type="button" className={"ast-optButton"+(individual?" ast-optActive":"")} aria-pressed={individual} disabled={!enabledSingle}
      onClick={event=>{stopAction(event);if(enabledSingle)onToggle();}}>{individual?copy("HoverSchool"):copy("Single")}</button>
    <span className="ast-optStatus">{status}</span>
    {!!unavailableDetail&&unavailableDetail!==status&&<span className="ast-optDetail">{unavailableDetail}</span>}
    {!placement&&!enabledAll&&state.optimizationPaused===true&&unavailableDetail!==copy("Paused")&&
      <span className="ast-optDetail">{copy("Paused")}</span>}
    {!placement&&typeof state.optimizationObserved==="number"&&state.optimizationObserved>=0&&
      <span className="ast-optObserved">{copy("Observed").replace("{0}",localeInt(state.optimizationObserved,locale))}</span>}
    {routeComputed&&typeof state.optimizationDemand==="number"&&Number.isFinite(state.optimizationDemand)&&state.optimizationDemand>=0&&
      <span className="ast-optObserved">{copy("TotalDemand").replace("{0}",localeInt(state.optimizationDemand,locale))}</span>}
    {routeComputed&&typeof state.optimizationUnreachable==="number"&&Number.isFinite(state.optimizationUnreachable)&&state.optimizationUnreachable>=0&&
      <span className="ast-optObserved">{copy("UnreachableDemand").replace("{0}",localeInt(state.optimizationUnreachable,locale))}</span>}
    {individual&&<span className="ast-optDetail">{copy("Hint")}</span>}
    {confirmAll&&<span className="ast-optDetail">{copy("ConfirmHint")}</span>}
    {!enabledAll&&!placement&&!individual&&!confirmAll&&!feedback&&<span className={"ast-optDetail"+(blocked?" ast-optAttention":"")}>{copy("BulkBlocked")}</span>}
    {!!feedback&&<span className="ast-optFeedback" role="status">{feedback}</span>}
  </section>;
}
function OptimizationTooltip({label,copy,locale,left,top,state,pending}:{label:Label;copy:CapacityCopy;locale:string;left:number;top:number;state:Hud;pending:boolean}){
  const apply=canOptimizeSchool(label);
  const recommended=hasRecommendation(label);
  const estimate=recommended?label.recommendedCapacity:
    typeof label.estimatedCapacity==="number"&&Number.isInteger(label.estimatedCapacity)&&label.estimatedCapacity>=0?label.estimatedCapacity:null;
  const lowerBound=apply&&!!label.optimizationReason&&["unknownorigin","unknownhome","missinghome","incomplete","partial","missingdata"].includes(label.optimizationReason.toLowerCase().replace(/[\s_-]+/g,""));
  const upkeep=capacityCostPercent(label);
  const reason=label.optimizationReason||(recommended&&!apply?"unsafe":
    state.optimizationMessage||state.optimizationStatus);
  return <div className="ast-optTooltip" role="tooltip" style={{position:"absolute",left:left+"px",top:top+"px",width:"252rem",pointerEvents:"none"}}>
    <strong>{label.name}</strong>
    <span>{copy("Recommended")}</span>
    {estimate!=null?<strong className={apply?"ast-recommended":"ast-noRecommendation"}>{localeInt(estimate,locale)}</strong>:
      <strong className="ast-noRecommendation">{copy("Unavailable")}</strong>}
    <span>{copy("Current")}: {label.capacity!=null?localeInt(label.capacity,locale):"?"}</span>
    {upkeep!==null&&<span>{copy("Upkeep")}: {localePercent(upkeep,locale)}</span>}
    {typeof label.eligibleDemand==="number"&&label.eligibleDemand>=0&&<span>{copy("Eligible").replace("{0}",localeInt(label.eligibleDemand,locale))}</span>}
    {typeof label.unservedDemand==="number"&&label.unservedDemand>=0&&<span>{copy("Unserved").replace("{0}",localeInt(label.unservedDemand,locale))}</span>}
    {typeof label.confirmedDemand==="number"&&label.confirmedDemand>=0&&<span>{copy("Confirmed").replace("{0}",localeInt(label.confirmedDemand,locale))}</span>}
    {lowerBound&&<span className="ast-optDetail">{copy("LowerBound")}</span>}
    {apply?<span className="ast-optApply">{pending?copy("Sending"):copy("Apply")}</span>:<>
      <span className="ast-optDetail">{reasonCopy(reason,copy)}</span>
      <span className="ast-optAttention">{copy("NoApply")}</span>
    </>}
  </div>;
}
function Labels(){
  const value=useValue(schoolLabels);
  const barValue=useValue(coverageBars);
  const state=parse<Hud>(useValue(hud),{});
  const activeEducation=useValue(education);
  const t=useText();
  const locale=t("LocaleId","en-US");
  const copy:CapacityCopy=key=>capacityText(locale,key);
  const ruler=useRef<HTMLDivElement|null>(null);
  const [individualRequested,setIndividual]=useState(false);
  const [confirmAll,setConfirmAll]=useState(false);
  const [hoverId,setHover]=useState<string|null>(null);
  const [actionUi,setActionUi]=useState<{pendingSerial:number|null;blocked:boolean;timedOut:boolean}>({pendingSerial:null,blocked:false,timedOut:false});
  const emptyAction=()=>({pendingSerial:null,blocked:false,timedOut:false});
  const showOptimization=activeEducation===true&&state.education===true;
  const allowMutation=showOptimization&&!!state.mode&&state.mode!==3;
  const bulkAllowed=allowMutation&&state.optimizationReady===true&&(state.optimizationCount??0)>0;
  // Inspection remains available with missing or still-calculating demand;
  // applying is a separate per-school validation, never inferred from hover.
  const pickerAllowed=allowMutation;
  const actionSerial=state.optimizationActionSerial??-1;
  const pending=actionUi.pendingSerial!==null&&actionUi.pendingSerial===actionSerial;
  const feedback=pending?copy("Sending"):actionUi.timedOut?copy("NoResponse"):confirmAll?null:actionUi.blocked?copy("BulkBlocked"):actionCopy(state,copy,locale);
  const individual=individualRequested&&pickerAllowed;
  const cancel=()=>{setIndividual(false);setHover(null);setConfirmAll(false);};
  useEffect(()=>{
    setConfirmAll(false);
    if(bulkAllowed)setActionUi(current=>current.blocked?emptyAction():current);
  },[bulkAllowed,state.optimizationCount,state.optimizationExpected]);
  useEffect(()=>{
    if(actionUi.pendingSerial!==null&&actionUi.pendingSerial!==actionSerial)setActionUi(emptyAction());
  },[actionSerial,actionUi.pendingSerial]);
  useEffect(()=>{
    if(!pending)return;
    const timer=setTimeout(()=>setActionUi({pendingSerial:null,blocked:false,timedOut:true}),5000);
    return()=>clearTimeout(timer);
  },[pending,actionSerial]);
  useEffect(()=>{
    if(!pickerAllowed){setIndividual(false);setHover(null);setActionUi(emptyAction());}
  },[pickerAllowed]);
  useEffect(()=>{
    if(!individual)return;
    const key=(event:KeyboardEvent)=>{if(event.key==="Escape")cancel();};
    document.addEventListener("keydown",key);
    return()=>document.removeEventListener("keydown",key);
  },[individual]);
  const [,reflow]=useState(0);
  useEffect(()=>{reflow(n=>n+1);},[]);
  const parsed=parse<Label[]>(value,[]);
  const rawBars=state.mode===3?parse<CoverageBar[]>(barValue,[]):[];
  let width=1920,height=1080,rem=1;
  try{
    width=window.innerWidth||width;height=window.innerHeight||height;
    // Cohtml rem units can differ from browser root font-size. Measure a real
    // 100rem ruler inside our layer; use the same coordinate system as cards.
    const rect=ruler.current?.getBoundingClientRect();
    const layer=ruler.current?.parentElement?.getBoundingClientRect();
    if(layer&&layer.width>0&&layer.height>0){width=layer.width;height=layer.height;}
    if(rect&&rect.width>0)rem=rect.width/100;
    else {
      const v=parseFloat(getComputedStyle(document.documentElement).fontSize);
      if(Number.isFinite(v)&&v>0&&v<4)rem=v;
    }
  }catch{}
  const panelRight=nativePanelRight(width);
  const placed=layoutLabels(Array.isArray(parsed)?parsed:[],width,height,rem,!!state.education,state.mode===3,panelRight,showOptimization,individual);
  const bars=layoutBars(Array.isArray(rawBars)?rawBars:[],placed,width,height,rem,!!state.education,panelRight,showOptimization);
  const panel=optimizationPanelRect(width,height,rem);
  const targets=individual?layoutOptimizationTargets(placed,width,height,rem,panelRight):[];
  const hovered=individual?placed.find(p=>p.label.id===hoverId&&inspectableSchool(p.label)):undefined;
  const hoverLeft=hovered?Math.max(panelRight+8*rem,Math.min(width-272*rem,hovered.rect.right+8*rem)):0;
  let hoverTop=hovered?Math.max(60*rem,Math.min(height-300*rem,hovered.rect.top)):0;
  if(hovered&&hoverLeft<panel.right&&hoverLeft+252*rem>panel.left&&hoverTop<panel.bottom)
    hoverTop=panel.bottom+8*rem;
  const applySchool=(l:Label,event:React.SyntheticEvent)=>{
    stopAction(event);
    if(individual&&!pending&&canOptimizeSchool(l)){
      setActionUi({pendingSerial:actionSerial,blocked:false,timedOut:false});
      trigger(group,"OptimizeSchool",l.id+"|"+l.recommendedCapacity);
    }
  };
  const adjustSchool=(l:Label,direction:-1|1,event:React.SyntheticEvent)=>{
    stopAction(event);const payload=adjustmentPayload(l,direction);
    if(allowMutation&&!individual&&!pending&&payload)trigger(group,"AdjustCapacity",payload);
  };
  const pickerEvents=(l:Label)=>{
    if(!individual||!inspectableSchool(l))return {};
    const inspect={
      tabIndex:0,"aria-label":(canOptimizeSchool(l)?copy("Apply"):copy("Recommended"))+" "+(l.name??""),
      onMouseEnter:()=>setHover(l.id),onMouseOver:()=>setHover(l.id),onMouseMove:()=>setHover(l.id),
      onMouseLeave:()=>setHover(id=>id===l.id?null:id),
      onFocus:()=>setHover(l.id),onBlur:()=>setHover(id=>id===l.id?null:id)
    };
    if(!canOptimizeSchool(l)||pending)return inspect;
    return {...inspect,role:"button",
      onMouseDown:stopAction,onMouseUp:stopAction,
      onClick:(event:React.MouseEvent)=>applySchool(l,event),
      onKeyDown:(event:React.KeyboardEvent)=>{if(event.key==="Enter"||event.key===" ")applySchool(l,event);}
    };
  };
  return <div className={"ast-worldLabels"+(individual?" ast-pickerActive":"")} style={worldLayer}>
    <div ref={ruler} style={{position:"absolute",width:"100rem",height:"1rem",visibility:"hidden",pointerEvents:"none"}}/>
    {bars.map(([id,x,y,fill,forecast,shortage])=>{
      const improved=Math.max(0,(forecast??fill)-fill);
      return <div key={id} className={"ast-coverageBar"+(shortage?" ast-shortage":"")} style={{position:"absolute",left:(100*x)+"%",top:(100*y)+"%",width:barWidth+"rem",height:barHeight+"rem",transform:"translate(-50%,-100%)",backgroundColor:"#152b40",border:"1rem solid "+(shortage?"#ff4856":"#9bd8ff"),boxSizing:"border-box",pointerEvents:"none"}}>
        <div style={{height:"100%",width:(100*fill)+"%",backgroundColor:"#299cff"}}/>
        {improved>0&&<div className="ast-previewGain" style={{position:"absolute",left:(100*fill)+"%",top:0,height:"100%",width:(100*improved)+"%",backgroundColor:"#40f077"}}/>}
      </div>;
    })}
    {placed.map(({label:l,anchorX,anchorY})=>{
      const dx=(l.x-anchorX)*width,dy=(l.y-anchorY)*height,len=Math.hypot(dx,dy);
      if(len<9*rem)return null;
      return <div key={"leader:"+l.id} style={{position:"absolute",left:(100*anchorX)+"%",top:(100*anchorY)+"%",width:len/rem+"rem",height:"1rem",backgroundColor:"rgba(218,232,244,.65)",transformOrigin:"0 50%",transform:"rotate("+Math.atan2(dy,dx)+"rad)",pointerEvents:"none"}}/>;
    })}
    {targets.map(({label:l,rect})=><div key={"target:"+l.id} className="ast-optimizationTarget" {...pickerEvents(l)}
      style={{position:"absolute",left:rect.left+"px",top:rect.top+"px",width:(rect.right-rect.left)+"px",height:(rect.bottom-rect.top)+"px",pointerEvents:"auto"}}/>)}
    {placed.map(({label:l,compact})=>{
      const pct=percent(l.ratio);
      const art=schoolIcons[l.tier===1?0:l.tier===2?1:2];
      const name=(l.count||1)>1?t(types[l.tier]+"Group",groupNames[l.tier]).replace("{0}",localeInt(l.count||1,locale)):l.name?.trim()||t(types[l.tier],enTypes[l.tier]);
      const position={left:(100*l.x)+"%",top:(100*l.y)+"%"};
      const pickable=individual&&inspectableSchool(l);
      const manual=allowMutation&&!individual&&!pending&&editableSchool(l);
      const cardWidth=labelWidth(l,!!state.education,state.mode===3);
      if(compact)return <div key={l.id} className={"ast-compactBadge"+(pickable?" ast-pickable":"")} {...pickerEvents(l)} style={{...position,position:"absolute",width:compactSize+"rem",height:compactSize+"rem",transform:"translate(-50%,-100%)",pointerEvents:pickable?"auto":"none"}}><img src={art} className="ast-schoolIcon" alt=""/>{(l.count||1)>1&&<span className="ast-compactCount">{localeInt(l.count||1,locale)}</span>}</div>;
      return <div key={l.id} className={"ast-schoolBadge"+(l.selected?" ast-selected":"")+(pickable?" ast-pickable":"")} {...pickerEvents(l)}
        style={{...badgeLayout,...position,width:cardWidth+"rem",pointerEvents:pickable?"auto":"none"}}>
        <div className="ast-labelCard" style={{width:cardWidth+"rem"}}>
          <div className="ast-labelRow"><img src={art} className="ast-schoolIcon" alt=""/><strong className="ast-schoolName">{name}</strong></div>
          <div className="ast-labelRow">
            <div className="ast-ring"><img src={pct===null?unknownRing:rings[Math.min(pct,100)]} alt=""/><span>{pct===null?"?":pct}</span></div>
            <strong className="ast-schoolCount">{labelText(l.students,l.capacity,locale)}</strong>
            {manual&&<div className="ast-capacityControls" style={{display:"flex",flexDirection:"row",pointerEvents:"auto"}} onMouseDown={stopAction} onMouseUp={stopAction}>
              <button type="button" className="ast-capacityButton" title={copy("Minus")} aria-label={copy("Minus")} disabled={!adjustmentPayload(l,-1)}
                onClick={event=>adjustSchool(l,-1,event)} style={{pointerEvents:"auto"}}>−</button>
              <button type="button" className="ast-capacityButton" title={copy("Plus")} aria-label={copy("Plus")} disabled={!adjustmentPayload(l,1)}
                onClick={event=>adjustSchool(l,1,event)} style={{pointerEvents:"auto"}}>+</button>
            </div>}
          </div>
        </div>
        <div className="ast-labelTail"/>
      </div>;
    })}
    {showOptimization&&<OptimizationPanel state={state} copy={copy} locale={locale} individual={individual} enabledAll={bulkAllowed} enabledSingle={pickerAllowed}
      left={panel.left} top={panel.top} confirmAll={confirmAll} feedback={feedback} blocked={actionUi.blocked} pending={pending}
      onAll={()=>{
        setIndividual(false);setHover(null);
        if(!bulkAllowed){setConfirmAll(false);setActionUi({pendingSerial:null,blocked:true,timedOut:false});return;}
        if(confirmAll){
          setConfirmAll(false);setActionUi({pendingSerial:actionSerial,blocked:false,timedOut:false});
          trigger(group,"OptimizeAll","confirm");
        }else{setActionUi(emptyAction());setConfirmAll(true);}
      }}
      onToggle={()=>{setConfirmAll(false);if(!pending)setActionUi(emptyAction());if(individual)cancel();else if(pickerAllowed){setHover(null);setIndividual(true);}}}/>}
    {hovered&&<OptimizationTooltip label={hovered.label} copy={copy} locale={locale} left={hoverLeft} top={hoverTop} state={state} pending={pending}/>}
  </div>;
}
function Legend(){
  const state=parse<Hud>(useValue(hud),{});
  const t=useText();
  const locale=t("LocaleId","en-US");
  useEffect(()=>{
    if(!state.education||state.panelConnected)return;
    if(!panelFound){trigger(group,"PanelProbe","missing");return;}
    const timer=setTimeout(()=>trigger(group,"PanelProbe","not-mounted"),1800);
    return ()=>clearTimeout(timer);
  },[state.education,state.panelConnected]);
  if(!state.mode)return null;
  const isPlacement=state.mode===3;
  const isSelected=state.mode===2&&!!state.selectedName;
  const maxDistance=state.maxDistance||(state.tier===3||state.tier===4?8000:4000);
  const fullDistance=Math.min(250,Math.floor(maxDistance/4));
  if(!isPlacement&&!isSelected)return null;
  const statuses=["","Calculating","NoSchools","AllExcluded","MissingData","Unsupported"];
  const messages=["","Calculating road network…","No schools of this type","No schools below exclusion threshold",
    "Some school or road access data is unavailable","Road data unavailable; see AST log"];
  return <div className="ast-legend" style={legendLayout}>
    {isPlacement&&<>
      <strong>{t("Coverage","Road distance to eligible schools")}</strong>
      <span>{t(types[state.tier||0],enTypes[state.tier||0])} · {localeInt(state.eligible||0,locale)}/{localeInt(state.total||0,locale)}</span>
      {(state.tier===1||state.tier===2)&&<span>{t("Threshold","Exclude at or above")} {localePercent(state.threshold||95,locale)}</span>}
      {!!state.state&&<span className="ast-warning">{t(statuses[state.state],messages[state.state])}</span>}
      {!!state.missing&&<span>{t("MissingData","Some school or road access data is unavailable")} ({localeInt(state.missing,locale)})</span>}
      <div className="ast-coverageLegend"><i style={{width:"100%"}}/><i style={{width:"55%"}}/><i style={{width:"8%"}}/></div>
      <span>{t("CoverageScale","Full ≤{0} m · empty ≥{1} m").replace("{0}",localeInt(fullDistance,locale)).replace("{1}",localeInt(maxDistance,locale))}</span>
      <span><i className="ast-greenSwatch"/> {t("PreviewGain","Green: predicted improvement")}</span>
      {state.preview===1&&<span className="ast-warning">{t("PreviewCalculating","Calculating placement preview…")}</span>}
      {!state.preview&&<span>{t("PreviewRoad","Connect preview to a road to estimate")}</span>}
      {state.preview===3&&<span className="ast-warning">{t("PreviewUnavailable","Preview road connection unavailable")}</span>}
      {state.capacityReady?<span><i className="ast-redSwatch"/> {t("CapacityShortage","Red frame: estimated seat shortage")}</span>:
        <span>{t("CapacityPending","Student/capacity estimate not yet available")}</span>}
      {!!state.missingDemand&&<span>{t("DemandMissing","Student residences unknown")} ({localeInt(state.missingDemand,locale)})</span>}
      {!!state.unreachable&&<span><i className="ast-unreachable"/> {t("Unreachable","Unreachable road access")} ({localeInt(state.unreachable,locale)})</span>}
    </>}
    {isSelected&&<>
      <strong>{state.selectedName}</strong>
      <span>{t("Residence","Homes of enrolled students")} · {localeInt(state.students||0,locale)}</span>
      <div className="ast-densityGradient"/><span>{t("Density","Few → many students")}</span>
      {!!state.unknownHomes&&<span>{t("MissingHomes","Some residences are unknown")} ({localeInt(state.unknownHomes,locale)})</span>}
    </>}
  </div>;
}
function HUD(){
  const state=parse<Hud>(useValue(hud),{});
  if(!state.mode)return null;
  return <div className="ast-hudRoot" style={worldLayer}><Labels/><Legend/></div>;
}

type Target={path:string;name:string};
function resolvePanel(registry:ModuleRegistry):Target|null{
  // Source-confirmed TrafficInfoviewPanel convention; exact Education/legend
  // exports are checked at runtime. Do not blindly replace any component.
  const candidates:Target[]=[
    {path:"game-ui/game/components/infoviews/active-infoview-panel/panels/education-infoview-panel.tsx",name:"EducationInfoviewPanel"},
    {path:"game-ui/game/components/infoviews/active-infoview-panel/infoview-legend.tsx",name:"InfoviewLegend"}
  ];
  for(const candidate of candidates) {
    try {if(typeof registry.get(candidate.path,candidate.name)==="function")return candidate;}catch{}
  }
  try{
    const names=registry.find(/infoview.*(education|legend)|(education|legend).*infoview/i)
      .flatMap(([path,...exports])=>exports
        .filter(name=>path.includes("/active-infoview-panel/")&&(name==="EducationInfoviewPanel"||name==="InfoviewLegend"))
        .map(name=>({path,name})));
    for(const name of ["EducationInfoviewPanel","InfoviewLegend"]){
      const found=names.filter(x=>x.name===name);
      if(found.length===1&&typeof registry.get(found[0].path,name)==="function")return found[0];
    }
  }catch{}
  return null;
}
const register:ModRegistrar=(registry)=>{
  registry.append("Game",HUD);
  const target=resolvePanel(registry);
  if(!target){
    console.warn("[AST] Education panel/legend export not found. No separate mod button will be added.");
    try { console.warn("[AST] infoview registry paths",registry.find(/infoview/i)); }catch{}
    return;
  }
  try{
    registry.extend(target.path,target.name,(Original)=>function Extended(props:any){
      return <><Original {...props}/><FilterRows/></>;
    });
    panelFound=true;console.log("[AST] native UI extension registered:",target.path,target.name);
  }catch(error){
    console.warn("[AST] native UI extension failed",error);
  }
};
export default register;
// Required by the CS2 UI module loader; the .css file alone is not sufficient.
export const hasCSS = true;
