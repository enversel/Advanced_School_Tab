const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const ts=require("typescript");
const Module=require("node:module");
const React=require("react");
const {renderToStaticMarkup}=require("react-dom/server");
const values={EducationActive:false,FilterMask:7,Labels:"[]",CoverageBars:"[]",Hud:"{}"};
let translations={};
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
const ui=load("../src/index.tsx",id=>{
  if(id==="./policy")return policy;
  if(id==="./school-art")return art;
  if(id.endsWith(".css"))return {};
  if(id==="cs2/api")return {
    bindValue:(_,name,fallback)=>({name,fallback}),
    useValue:binding=>values[binding.name]??binding.fallback,
    trigger:()=>{}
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
  assert.match(html,/class="ast-schoolBadge" style="position:absolute;width:184rem;height:70rem/);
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
