const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const ts=require("typescript");
const Module=require("node:module");
const React=require("react");
const {renderToStaticMarkup}=require("react-dom/server");
const values={EducationActive:false,FilterMask:7,Labels:"[]",CoverageBars:"[]",Hud:"{}"};
let translations={}, triggers=[];
function load(path,resolve){
  const output=ts.transpileModule(fs.readFileSync(require.resolve(path),"utf8"),{
    compilerOptions:{module:ts.ModuleKind.CommonJS,jsx:ts.JsxEmit.React,esModuleInterop:true}
  }).outputText;
  const m=new Module(path);
  m.require=resolve;
  m._compile(output,path+".js");
  return m.exports;
}
const policy=load("../src/policy.ts",require);
const art=load("../src/school-art.ts",require);
const cursorArt=load("../src/cursor-art.ts",require);
const capCopy=load("../src/capacity-text.ts",require);
let simulateHooks=false,simulateIndividual=false,simulateConfirm=false,simulateHover=null,boolHookIndex=0;
const ui=load("../src/index.tsx",id=>{
  if(id==="./policy")return policy;
  if(id==="./school-art")return art;
  if(id==="./cursor-art")return cursorArt;
  if(id==="./capacity-text")return capCopy;
  if(id==="react")return {...React,
    useState:initial=>simulateHooks?[typeof initial==="boolean"?(boolHookIndex++===0?simulateIndividual:simulateConfirm):initial===null?simulateHover:initial,()=>{}]:React.useState(initial),
    useRef:initial=>simulateHooks?{current:initial}:React.useRef(initial),
    useEffect:(fn,deps)=>{if(!simulateHooks)React.useEffect(fn,deps);}};

  if(id.endsWith(".css"))return {};
  if(id==="cs2/api")return {
    bindValue:(_,name,fallback)=>({name,fallback}),
    useValue:binding=>values[binding.name]??binding.fallback,
    trigger:(...args)=>triggers.push(args)
  };
  if(id==="cs2/l10n")return {useLocalization:()=>({translate:(key,fallback)=>translations[key]??fallback})};
  return require(id);
});
let HUD, Panel;
function Original(){return React.createElement("div",null,"Vanilla education panel");}
ui.default({
  append:(slot,component)=>{assert.equal(slot,"Game");HUD=component;},
  get:(path,name)=>name==="EducationInfoviewPanel"?Original:undefined,
  extend:(path,name,wrap)=>{assert.equal(name,"EducationInfoviewPanel");Panel=wrap(Original);},
  find:()=>[]
});
function render(Component){return renderToStaticMarkup(React.createElement(Component));}
test("CS2 stylesheet loader flag explicitly exported",()=>{
  assert.equal(ui.hasCSS,true);
});
test("inactive HUD adds no node to game layout",()=>{
  values.Hud="{}";values.Labels="[]";
  assert.equal(render(HUD),"");
});
test("without loaded CSS, saturated label stays absolute and bounded",()=>{
  values.Hud=JSON.stringify({mode:1,education:true});
  values.Labels=JSON.stringify([{id:"a",tier:1,x:.4,y:.5,name:"Example Elementary",students:2000,capacity:2000,ratio:1,selected:false}]);
  const html=render(HUD);
  assert.match(html,/class="ast-hudRoot" style="position:absolute/);
  assert.match(html,/class="ast-schoolBadge" style="position:absolute;width:1(?:68|69)rem;height:64rem/);
  assert.match(html,/left:40%;top:50%/);
  assert.match(html,/Example Elementary/);
  assert.match(html,/>100<\/span>/);
  assert.match(html,/2,000 \/ 2,000/);
  assert.match(html,/data:image\/png;base64/);
  assert.doesNotMatch(html,/class="ast-legend"/);
});
test("placement legend is absolute; actual native education component is preserved",()=>{
  values.Hud=JSON.stringify({mode:3,tier:1,eligible:4,total:18,threshold:100});
  assert.match(render(HUD),/class="ast-legend" style="position:absolute/);
  values.EducationActive=false;
  assert.equal(render(Panel),"<div>Vanilla education panel</div>");
  values.EducationActive=true;
  const html=render(Panel);
  assert.match(html,/Vanilla education panel/);
  assert.equal((html.match(/role="checkbox"/g)||[]).length,3);
});

test("cluster card shows weighted ratio and totals, not individual names",()=>{
  values.Hud=JSON.stringify({mode:1,education:true});
  values.Labels=JSON.stringify([
    {id:"a",tier:2,x:.5,y:.5,name:"First",students:277,capacity:1000,ratio:.277,selected:false},
    {id:"b",tier:2,x:.55,y:.5,name:"Second",students:660,capacity:1600,ratio:.4125,selected:false}
  ]);
  const html=render(HUD);
  assert.match(html,/2 · High schools/);assert.match(html,/937 \/ 2,600/);assert.match(html,/>36<\/span>/);
  assert.doesNotMatch(html,/First|Second/);
});
test("placement bars render opaque blue fills; absent outside placement",()=>{
  values.Labels="[]";values.CoverageBars=JSON.stringify([["home1",.42,.4,1],["home2",.5,.4,.5],["home3",.6,.4,0]]);
  values.Hud=JSON.stringify({mode:3,tier:1,education:true});
  let html=render(HUD);
  assert.equal((html.match(/class="ast-coverageBar"/g)||[]).length,3);
  assert.match(html,/width:100%;background-color:#299cff/);
  assert.match(html,/width:50%;background-color:#299cff/);
  assert.match(html,/width:0%;background-color:#299cff/);
  values.Hud=JSON.stringify({mode:1,education:true});
  assert.doesNotMatch(render(HUD),/class="ast-coverageBar"/);
});

test("forecast is incremental green and red frame only on shortage; dynamic cutoff legend",()=>{
  values.Labels="[]";
  values.Hud=JSON.stringify({mode:3,tier:4,education:true,preview:2,capacityReady:true,maxDistance:8000});
  values.CoverageBars=JSON.stringify([["home1",.42,.4,.25,.75,true],["home2",.5,.4,.5,.5,false]]);
  let html=render(HUD);
  assert.equal((html.match(/class="ast-previewGain"/g)||[]).length,1);
  assert.match(html,/left:25%;top:0;height:100%;width:50%;background-color:#40f077/);
  assert.match(html,/border:1rem solid #ff4856/);
  assert.match(html,/empty ≥8,000 m/);
  values.Hud=JSON.stringify({mode:3,tier:1,education:true,preview:0,capacityReady:false,maxDistance:250});
  values.CoverageBars=JSON.stringify([["home1",.42,.4,0,0,false]]);
  html=render(HUD);
  assert.doesNotMatch(html,/class="ast-previewGain"/);
  assert.match(html,/Full ≤62 m · empty ≥250 m/);
});

test("localized native labels, placement legend and group counts use game locale",()=>{
  translations={
    "AdvancedSchoolTab.LocaleId":"de-DE",
    "AdvancedSchoolTab.OnlyElementary":"Grundschulen anzeigen",
    "AdvancedSchoolTab.Coverage":"Straßenentfernung",
    "AdvancedSchoolTab.CoverageScale":"Voll ≤{0} m · leer ≥{1} m",
    "AdvancedSchoolTab.ElementaryGroup":"{0} · Grundschulen"
  };
  values.Hud=JSON.stringify({mode:3,tier:1,eligible:4,total:18,threshold:95,maxDistance:4000,education:true});
  values.Labels=JSON.stringify([
    {id:"localized1",tier:1,x:.55,y:.4,name:"Existing",students:1000,capacity:2000,ratio:.5,selected:false},
    {id:"localized2",tier:1,x:.55,y:.4,name:"Existing",students:1500,capacity:2000,ratio:.75,selected:false}
  ]);
  values.EducationActive=true;
  const html=render(HUD);
  assert.match(html,/2 · Grundschulen/);
  assert.match(html,/2\.500 \/ 4\.000/);
  assert.match(html,/Straßenentfernung/);
  assert.match(html,/4\.000 m/);
  assert.match(render(Panel),/Grundschulen anzeigen/);
  translations={};
});

const sampleSchool={id:"113:4",tier:1,x:.55,y:.55,name:"Dale Elementary",students:1531,capacity:1600,baseCapacity:1500,recommendedCapacity:1750,ratio:.956875,selected:false,capacityEditable:true};
function prepCapacity(state={},labels=[sampleSchool]){
  values.EducationActive=true;
  values.Hud=JSON.stringify({mode:1,education:true,optimizationReady:true,optimizationStatus:"ready",optimizationCount:1,...state});
  values.Labels=JSON.stringify(labels);values.CoverageBars="[]";translations={};triggers=[];
}
test("education optimization panel, localized warning, manual actions and placement lock",()=>{
  prepCapacity();
  let html=render(HUD);
  assert.match(html,/Optimize all school capacities/);assert.match(html,/Save your game before clicking/);
  assert.match(html,/Optimize individual school/);assert.match(html,/Decrease capacity by 100/);assert.match(html,/Increase capacity by 100/);
  assert.ok(html.includes("width:"+policy.labelWidth(sampleSchool,true,false)+"rem"));assert.match(html,/ast-saveWarning/);
  translations["AdvancedSchoolTab.LocaleId"]="ko-KR";
  html=render(HUD);
  assert.match(html,/모든 학교 인원 최적화/);assert.match(html,/누르기 전 꼭 저장해주세요/);assert.match(html,/개별 학교 인원 최적화/);
  prepCapacity({mode:3,tier:1});
  html=render(HUD);
  assert.doesNotMatch(html,/ast-capacityButton/);
  assert.match(html,/class="ast-optButton" disabled=""/);
  assert.match(html,/Finish placing before changing capacity/);
  values.EducationActive=false;
  assert.doesNotMatch(render(HUD),/ast-optPanel/);
});
test("range limits, malformed ids and aggregate labels do not expose unsafe adjustment",()=>{
  prepCapacity({},[{...sampleSchool,capacity:250}]);
  let html=render(HUD);
  assert.match(html,/aria-label="Decrease capacity by 100" disabled=""/);
  assert.doesNotMatch(html,/aria-label="Increase capacity by 100" disabled=""/);
  prepCapacity({},[{...sampleSchool,capacity:10000}]);
  html=render(HUD);assert.match(html,/aria-label="Increase capacity by 100" disabled=""/);
  prepCapacity({},[{...sampleSchool},{...sampleSchool,id:"114:4",x:.56}]);
  assert.doesNotMatch(render(HUD),/ast-capacityButton/);
  prepCapacity({},[{...sampleSchool,id:"fake"},{...sampleSchool,id:"115:4",capacityEditable:false,x:.8}]);
  assert.doesNotMatch(render(HUD),/ast-capacityButton/);
});
function inspectTree(node,all=[]){
  if(node?.type===HUD)boolHookIndex=0;
  if(Array.isArray(node)){for(const child of node)inspectTree(child,all);return all;}
  if(!node||typeof node!=="object"||!node.props)return all;
  if(typeof node.type==="function")return inspectTree(node.type(node.props),all);
  all.push(node);
  inspectTree(node.props.children,all);return all;
}
const event=()=>({preventDefault(){},stopPropagation(){}});
test("manual and global optimize event routes send exact backend payloads only when enabled",()=>{
  prepCapacity();simulateHooks=true;
  try {
    let nodes=inspectTree(React.createElement(HUD));
    const minus=nodes.find(n=>n.props["aria-label"]==="Decrease capacity by 100");
    const plus=nodes.find(n=>n.props["aria-label"]==="Increase capacity by 100");
    const all=nodes.find(n=>n.type==="button"&&n.props.children==="Optimize all school capacities");
    assert.ok(minus&&plus&&all);
    minus.props.onClick(event());plus.props.onClick(event());all.props.onClick(event());
    assert.ok(triggers.some(x=>x[1]==="AdjustCapacity"&&x[2]==="113:4|-1"));
    assert.ok(triggers.some(x=>x[1]==="AdjustCapacity"&&x[2]==="113:4|+1"));
    assert.ok(!triggers.some(x=>x[1]==="OptimizeAll"),"first click only asks for confirmation");
    simulateConfirm=true;
    nodes=inspectTree(React.createElement(HUD));
    nodes.find(n=>n.type==="button"&&String(n.props.children).startsWith("Apply estimate to")).props.onClick(event());
    assert.ok(triggers.some(x=>x[1]==="OptimizeAll"&&x[2]==="confirm"));
    simulateConfirm=false;
    prepCapacity({optimizationReady:false,optimizationStatus:"working"});
    nodes=inspectTree(React.createElement(HUD));
    nodes.find(n=>n.props.children==="Optimize all school capacities"&&n.type==="button").props.onClick(event());
    assert.equal(triggers.length,0);
  }finally{simulateHooks=false;simulateConfirm=false;}
});
test("individual mode routes only recommended real school id, no full-screen blocker",()=>{
  prepCapacity();simulateHooks=true;simulateIndividual=true;simulateHover="113:4";
  try{
    const nodes=inspectTree(React.createElement(HUD));
    const target=nodes.find(n=>n.props.className==="ast-schoolBadge ast-pickable");
    const root=nodes.find(n=>String(n.props.className).startsWith("ast-worldLabels"));
    assert.equal(root.props.style.pointerEvents,"none");
    assert.ok(target);assert.equal(target.props.style.pointerEvents,"auto");
    assert.ok(nodes.some(n=>n.props.className==="ast-pickerCursor"));
    assert.ok(nodes.some(n=>n.props.className==="ast-pickerArrow"&&n.props.src.startsWith("data:image/png;base64,")));
    assert.ok(nodes.some(n=>n.props.className==="ast-recommended"&&n.props.children==="1,750"));
    assert.ok(nodes.some(n=>n.props.role==="tooltip"));
    assert.equal(nodes.some(n=>n.props.className==="ast-capacityButton"),false);
    target.props.onClick(event());assert.deepEqual(triggers,[["AdvancedSchoolTab","OptimizeSchool","113:4|1750"]]);
  }finally{simulateHooks=false;simulateIndividual=false;simulateHover=null;}
});
test("all 10 supported locales provide every capacity UI item",()=>{
  for(const locale of capCopy.capacityLocales)for(const key of capCopy.capacityTextKeys)
    assert.equal(typeof capCopy.capacityText(locale,key),"string");
  assert.equal(capCopy.capacityText("ko-KR","Save"),"누르기 전 꼭 저장해주세요");
});

test("immature partial estimates permit individual selection but not bulk change",()=>{
  prepCapacity({optimizationReady:false,optimizationStatus:"partial",optimizationCount:1,optimizationExpected:3});
  const html=render(HUD);
  assert.match(html,/class="ast-optButton" disabled="">Optimize all school capacities/);
  assert.match(html,/aria-pressed="false">Optimize individual school/);
  assert.match(html,/1 \/ 3 schools estimated/);
});

test("mature partial estimates allow confirmed bulk on usable subset",()=>{
  prepCapacity({optimizationReady:true,optimizationStatus:"partial",optimizationCount:1,optimizationExpected:3});
  const html=render(HUD);
  assert.match(html,/class="ast-optButton">Optimize all school capacities/);
  assert.match(html,/1 \/ 3 schools estimated/);
});
