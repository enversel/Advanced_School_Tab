const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const ts=require("typescript");
const Module=require("node:module");
const React=require("react");
const {renderToStaticMarkup}=require("react-dom/server");
const values={EducationActive:false,FilterMask:7,Labels:"[]",Hud:"{}"};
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
  if(id==="cs2/l10n")return {useLocalization:()=>({translate:(_,fallback)=>fallback})};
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
