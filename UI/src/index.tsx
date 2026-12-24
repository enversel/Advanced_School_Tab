import React,{useEffect} from "react";
import {ModRegistrar,ModuleRegistry} from "cs2/modding";
import {bindValue,trigger,useValue} from "cs2/api";
import {useLocalization} from "cs2/l10n";
import {badgeColor,filterBits,Hud,Label,labelText,parse,validLabel} from "./policy";
import "./styles.css";

const group="AdvancedSchoolTab";
const education=bindValue(group,"EducationActive",false);
const filters=bindValue(group,"FilterMask",7);
const schoolLabels=bindValue(group,"Labels","[]");
const hud=bindValue(group,"Hud","{}");
let panelFound=false;

function useText() {
  const {translate}=useLocalization();
  return (key:string, fallback:string)=>translate("AdvancedSchoolTab."+key,fallback)||fallback;
}
const types=["","Elementary","HighSchool","College","University"];
const enTypes=["","Elementary School","High School","College","University"];

function FilterRows() {
  const active=useValue(education);
  const mask=useValue(filters);
  const t=useText();
  useEffect(()=>{
    if(active)trigger(group,"PanelProbe","mounted");
  },[active]);
  if(!active)return null;
  const text=[t("OnlyElementary","Show elementary schools"),t("OnlyHigh","Show high schools"),t("OnlyHigher","Show colleges and universities")];
  return <div className="ast-filterRows" role="group" aria-label={t("FilterTitle","School display")}>
    {filterBits.map((bit,index)=><button key={bit} className="ast-filterRow" role="checkbox"
      aria-checked={(mask&bit)!==0} onClick={()=>trigger(group,"ToggleFilter",bit)}>
      <span className={"ast-checkbox"+((mask&bit)!==0?" ast-checked":"")}>{(mask&bit)!==0?"✓":""}</span>
      <span>{text[index]}</span>
    </button>)}
  </div>;
}
function Labels(){
  const value=useValue(schoolLabels);
  const t=useText();
  const parsed=parse<Label[]>(value,[]);
  if(!Array.isArray(parsed))return null;
  return <div className="ast-worldLabels" aria-hidden="true">
    {parsed.filter(validLabel).map(l=><div key={l.id} className={"ast-schoolBadge"+(l.selected?" ast-selected":"")}
      style={{left:(100*l.x)+"%",top:(100*l.y)+"%",backgroundColor:badgeColor(l.ratio)}}>
      <span>{t(types[l.tier],enTypes[l.tier])}</span><strong>{labelText(l.students,l.capacity)}</strong>
    </div>)}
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
  const statuses=["","Calculating","NoSchools","AllExcluded","MissingData","Unsupported"];
  const messages=["","Calculating road network…","No schools of this type","No schools below exclusion threshold",
    "Some school or road access data is unavailable","Road data unavailable; see AST log"];
  return <div className="ast-legend">
    {state.education&&!state.panelConnected&&<div className="ast-warning">{t("FilterUnavailable","Education panel integration unavailable; see AST log")}</div>}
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
function HUD(){return <><Labels/><Legend/></>;}

type Target={path:string;name:string};
function resolvePanel(registry:ModuleRegistry):Target|null{
  // Source-confirmed TrafficInfoviewPanel convention; exact Education/legend
  // exports are checked at runtime. Do not blindly replace any component.
  const candidates:Target[]=[
    {path:"game-ui/game/components/infoviews/active-infoview-panel/infoview-legend.tsx",name:"InfoviewLegend"},
    {path:"game-ui/game/components/infoviews/active-infoview-panel/panels/education-infoview-panel.tsx",name:"EducationInfoviewPanel"}
  ];
  for(const candidate of candidates) {
    try {if(typeof registry.get(candidate.path,candidate.name)==="function")return candidate;}catch{}
  }
  try{
    const names=registry.find(/infoview.*(education|legend)|(education|legend).*infoview/i)
      .flatMap(([path,...exports])=>exports
        .filter(name=>path.includes("/active-infoview-panel/")&&(name==="EducationInfoviewPanel"||name==="InfoviewLegend"))
        .map(name=>({path,name})));
    for(const name of ["InfoviewLegend","EducationInfoviewPanel"]){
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
