import React,{useEffect} from "react";
import {ModRegistrar,ModuleRegistry} from "cs2/modding";
import {bindValue,trigger,useValue} from "cs2/api";
import {useLocalization} from "cs2/l10n";
import {badgeWidth,badgeHeight,compactSize,filterBits,Hud,Label,labelText,parse,percent,layoutLabels} from "./policy";
import {schoolIcons,rings,unknownRing} from "./school-art";
import "./styles.css";

const group="AdvancedSchoolTab";
const education=bindValue(group,"EducationActive",false);
const filters=bindValue(group,"FilterMask",7);
const schoolLabels=bindValue(group,"Labels","[]");
const hud=bindValue(group,"Hud","{}");
let panelFound=false;
let filterElement:HTMLDivElement|null=null;

function useText() {
  const {translate}=useLocalization();
  return (key:string, fallback:string)=>translate("AdvancedSchoolTab."+key,fallback)||fallback;
}
const types=["","Elementary","HighSchool","College","University"];
const enTypes=["","Elementary School","High School","College","University"];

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
  const state=parse<Hud>(useValue(hud),{});
  const t=useText();
  const parsed=parse<Label[]>(value,[]);
  if(!Array.isArray(parsed)||!parsed.length)return null;
  let width=1920,height=1080,rem=1;
  try{
    width=window.innerWidth||width;height=window.innerHeight||height;
    const v=parseFloat(getComputedStyle(document.documentElement).fontSize);
    if(Number.isFinite(v)&&v>0&&v<3)rem=v;
  }catch{}
  const placed=layoutLabels(parsed,width,height,rem,!!state.education,state.mode===3,nativePanelRight(width));
  return <div className="ast-worldLabels" aria-hidden="true" style={worldLayer}>
    {placed.map(({label:l,compact})=>{
      const pct=percent(l.ratio);
      const art=schoolIcons[l.tier===1?0:l.tier===2?1:2];
      const name=l.name?.trim()||t(types[l.tier],enTypes[l.tier]);
      const position={left:(100*l.x)+"%",top:(100*l.y)+"%"};
      if(compact)return <div key={l.id} className="ast-compactBadge" style={{...position,position:"absolute",width:compactSize+"rem",height:compactSize+"rem",transform:"translate(-50%,-100%)"}}><img src={art} className="ast-schoolIcon" alt=""/></div>;
      return <div key={l.id} className={"ast-schoolBadge"+(l.selected?" ast-selected":"")}
        style={{...badgeLayout,...position}}>
        <div className="ast-labelCard">
          <div className="ast-labelRow"><img src={art} className="ast-schoolIcon" alt=""/><strong className="ast-schoolName">{name}</strong></div>
          <div className="ast-labelRow">
            <div className="ast-ring"><img src={pct===null?unknownRing:rings[Math.min(pct,100)]} alt=""/><span>{pct===null?"?":pct}</span></div>
            <strong className="ast-schoolCount">{labelText(l.students,l.capacity)}</strong>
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
  useEffect(()=>{
    if(!state.education||state.panelConnected)return;
    if(!panelFound){trigger(group,"PanelProbe","missing");return;}
    const timer=setTimeout(()=>trigger(group,"PanelProbe","not-mounted"),1800);
    return ()=>clearTimeout(timer);
  },[state.education,state.panelConnected]);
  if(!state.mode)return null;
  const isPlacement=state.mode===3;
  const isSelected=state.mode===2&&!!state.selectedName;
  if(!isPlacement&&!isSelected)return null;
  const statuses=["","Calculating","NoSchools","AllExcluded","MissingData","Unsupported"];
  const messages=["","Calculating road network…","No schools of this type","No schools below exclusion threshold",
    "Some school or road access data is unavailable","Road data unavailable; see AST log"];
  return <div className="ast-legend" style={legendLayout}>
    {isPlacement&&<>
      <strong>{t("Coverage","Road distance to eligible schools")}</strong>
      <span>{t(types[state.tier||0],enTypes[state.tier||0])} · {state.eligible||0}/{state.total||0}</span>
      {(state.tier===1||state.tier===2)&&<span>{t("Threshold","Exclude at or above")} {state.threshold||100}%</span>}
      {!!state.state&&<span className="ast-warning">{t(statuses[state.state],messages[state.state])}</span>}
      {!!state.missing&&<span>{t("MissingData","Some school or road access data is unavailable")} ({state.missing})</span>}
      <div className="ast-distanceGradient"/>
      <span>{t("NearFar","Near → far")} · 0–4+ km</span>
      {!!state.unreachable&&<span><i className="ast-unreachable"/> {t("Unreachable","Unreachable road access")} ({state.unreachable})</span>}
    </>}
    {isSelected&&<>
      <strong>{state.selectedName}</strong>
      <span>{t("Residence","Homes of enrolled students")} · {state.students||0}</span>
      <div className="ast-densityGradient"/><span>{t("Density","Few → many students")}</span>
      {!!state.unknownHomes&&<span>{t("MissingHomes","Some residences are unknown")} ({state.unknownHomes})</span>}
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
