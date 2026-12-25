const test=require("node:test");
const assert=require("node:assert/strict");
const fs=require("node:fs");
const ts=require("typescript");
const Module=require("node:module");
const output=ts.transpileModule(fs.readFileSync(require.resolve("../src/policy.ts"),"utf8"),{compilerOptions:{module:ts.ModuleKind.CommonJS}}).outputText;
const moduleInstance=new Module("policy");
moduleInstance._compile(output,"policy.js");
const p=moduleInstance.exports;
test("independent filter bits",()=>{
  assert.equal(p.toggle(7,1),6);assert.equal(p.toggle(6,2),4);assert.equal(p.toggle(4,4),0);assert.equal(p.toggle(0,1),1);
});
test("occupancy colors clamp and unknown remains distinct",()=>{
  assert.equal(p.badgeColor(0),"rgb(36,76,95)");
  assert.equal(p.badgeColor(1),"rgb(183,29,41)");
  assert.equal(p.badgeColor(1.5),p.badgeColor(1));
  assert.notEqual(p.badgeColor(.8),p.badgeColor(1));
  assert.equal(p.badgeColor(null),"#3b4653");
});
test("raw capacity and label validation",()=>{
  assert.equal(p.labelText(510,500),"510 / 500");assert.equal(p.labelText(null,500),"? / 500");
  assert.equal(p.validLabel({id:"1",tier:2,x:.5,y:.5}),true);
  assert.equal(p.validLabel({id:"1",tier:2,x:-.5,y:.5}),false);
  assert.deepEqual(p.parse("{",[]),[]);
});

test("occupancy numeric text preserves overflow and does not invent unknown ratio",()=>{
  assert.equal(p.percent(.956875),96);
  assert.equal(p.percent(.56),56);
  assert.equal(p.percent(1.25),125);
  assert.equal(p.percent(null),null);
});
test("protected vanilla panels and crowded school markers",()=>{
  const l=(id,x,y,selected=false)=>({id,tier:1,x,y,selected,students:100,capacity:120,ratio:.833});
  assert.equal(p.layoutLabels([l("under-panel",.18,.4)],2048,864,1,true,false).length,0);
  assert.equal(p.layoutLabels([l("under-tray",.5,.85)],2048,864,1,true,true).length,0);
  assert.equal(p.layoutLabels([l("under-top",.5,.04)],2048,864,1,true,false).length,0);
  const visible=p.layoutLabels([l("A",.5,.5),l("B",.5,.5,true),l("C",.8,.4)],2048,864,1,true,false);
  assert.deepEqual(visible.map(x=>x.label.id),["B","C"]);
  const crowded=p.layoutLabels([l("A",.5,.5),l("B",.56,.5)],2048,864,1,true,false);
  assert.equal(crowded.length,2);assert.equal(crowded[1].compact,true);
  assert.equal(p.layoutLabels([l("scaled-panel",.30,.4)],2048,864,1,true,false,700).length,0);
});
