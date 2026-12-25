import React,{useEffect,useRef,useState} from "react";
import {ModRegistrar,ModuleRegistry} from "cs2/modding";
import {bindValue,trigger,useValue} from "cs2/api";
import {useLocalization} from "cs2/l10n";
import {badgeWidth,badgeHeight,compactSize,barWidth,barHeight,filterBits,Hud,Label,CoverageBar,labelText,localeInt,localePercent,parse,percent,layoutLabels,layoutBars} from "./policy";
import {schoolIcons,rings,unknownRing} from "./school-art";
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
function Labels(){
  const value=useValue(schoolLabels);
  const barValue=useValue(coverageBars);
  const state=parse<Hud>(useValue(hud),{});
  const t=useText();
  const locale=t("LocaleId","en-US");
  const ruler=useRef<HTMLDivElement|null>(null);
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
  const placed=layoutLabels(Array.isArray(parsed)?parsed:[],width,height,rem,!!state.education,state.mode===3,panelRight);
  const bars=layoutBars(Array.isArray(rawBars)?rawBars:[],placed,width,height,rem,!!state.education,panelRight);
  return <div className="ast-worldLabels" aria-hidden="true" style={worldLayer}>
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
    {placed.map(({label:l,compact})=>{
      const pct=percent(l.ratio);
      const art=schoolIcons[l.tier===1?0:l.tier===2?1:2];
      const name=(l.count||1)>1?t(types[l.tier]+"Group",groupNames[l.tier]).replace("{0}",localeInt(l.count||1,locale)):l.name?.trim()||t(types[l.tier],enTypes[l.tier]);
      const position={left:(100*l.x)+"%",top:(100*l.y)+"%"};
      if(compact)return <div key={l.id} className="ast-compactBadge" style={{...position,position:"absolute",width:compactSize+"rem",height:compactSize+"rem",transform:"translate(-50%,-100%)"}}><img src={art} className="ast-schoolIcon" alt=""/>{(l.count||1)>1&&<span className="ast-compactCount">{localeInt(l.count||1,locale)}</span>}</div>;
      return <div key={l.id} className={"ast-schoolBadge"+(l.selected?" ast-selected":"")}
        style={{...badgeLayout,...position}}>
        <div className="ast-labelCard">
          <div className="ast-labelRow"><img src={art} className="ast-schoolIcon" alt=""/><strong className="ast-schoolName">{name}</strong></div>
          <div className="ast-labelRow">
            <div className="ast-ring"><img src={pct===null?unknownRing:rings[Math.min(pct,100)]} alt=""/><span>{pct===null?"?":pct}</span></div>
            <strong className="ast-schoolCount">{labelText(l.students,l.capacity,locale)}</strong>
          </div>
        </div>
        <div className="ast-labelTail"/>
      </div>;
    })}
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
