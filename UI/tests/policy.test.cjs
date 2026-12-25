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
  assert.deepEqual(visible.map(x=>x.label.id),["cluster:A|B","C"]);
  const crowded=p.layoutLabels([l("A",.5,.5),l("B",.56,.5)],2048,864,1,true,false);
  assert.equal(crowded.length,1);assert.equal(crowded[0].label.count,2);assert.equal(crowded[0].compact,false);
  assert.equal(p.layoutLabels([l("scaled-panel",.30,.4)],2048,864,1,true,false,700).length,0);
});

test("same-school-tier totals and zoom-dependent split",()=>{
  const a={id:"a",tier:2,x:.5,y:.5,students:277,capacity:1000,ratio:.277,selected:false};
  const b={...a,id:"b",x:.56,students:660,capacity:1600,ratio:.4125};
  const merged=p.layoutLabels([a,b],2048,864,1,true,false);
  assert.equal(merged.length,1);assert.equal(merged[0].label.students,937);
  assert.equal(merged[0].label.capacity,2600);assert.equal(p.percent(merged[0].label.ratio),36);
  assert.equal(merged[0].label.count,2);
  const split=p.layoutLabels([a,{...b,x:.7}],2048,864,1,true,false);
  assert.equal(split.length,2);assert.ok(split.every(x=>!x.compact&&!x.label.count));
  assert.ok(p.layoutLabels([a,{...b,tier:1}],2048,864,1,true,false).every(x=>!x.label.count));
  const unknown=p.layoutLabels([a,{...b,capacity:null}],2048,864,1,true,false)[0].label;
  assert.equal(unknown.capacity,null);assert.equal(unknown.ratio,null);
  // Actual scaled cards also cluster at the same visible overlap.
  assert.equal(p.layoutLabels([a,b],2048,864,1.25,true,false).length,1);
});
test("distance bars respect UI and cards; dense view retains least served",()=>{
  const label={id:"school",tier:2,x:.65,y:.5,students:10,capacity:20,ratio:.5,selected:false};
  const cards=p.layoutLabels([label],2048,864,1,true,true);
  const bars=[["close",.4,.47,1],["far",.401,.47,0],["middle",.5,.6,.5],
    ["panel",.1,.4,.5],["underSchool",.65,.47,.2],["underTray",.5,.85,.2],["invalid",.7,.45,-.2]];
  const visible=p.layoutBars(bars,cards,2048,864,1,true);
  assert.deepEqual(visible.map(b=>b[0]),["far","middle"]);
  assert.equal(p.layoutBars([["close",.44,.47,1],["far",.401,.47,0]],[],2048,864,1,true).length,2);
});
