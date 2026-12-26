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
  assert.equal(crowded.length,2);assert.ok(crowded.every(x=>!x.compact&&!x.label.count));
  assert.ok(crowded.some(x=>x.label.x!==x.anchorX||x.label.y!==x.anchorY));
  assert.equal(p.layoutLabels([l("scaled-panel",.30,.4)],2048,864,1,true,false,700).length,0);
});

test("same-school-tier totals and zoom-dependent split",()=>{
  const a={id:"a",tier:2,x:.5,y:.5,students:277,capacity:1000,ratio:.277,selected:false};
  const b={...a,id:"b",x:.56,students:660,capacity:1600,ratio:.4125};
  const merged=p.layoutLabels([a,{...b,x:.54}],2048,864,1,true,false);
  assert.equal(merged.length,1);assert.equal(merged[0].label.students,937);
  assert.equal(merged[0].label.capacity,2600);assert.equal(p.percent(merged[0].label.ratio),36);
  assert.equal(merged[0].label.count,2);
  const split=p.layoutLabels([a,{...b,x:.7}],2048,864,1,true,false);
  assert.equal(split.length,2);assert.ok(split.every(x=>!x.compact&&!x.label.count));
  assert.ok(p.layoutLabels([a,{...b,tier:1}],2048,864,1,true,false).every(x=>!x.label.count));
  const unknown=p.layoutLabels([a,{...b,x:.54,capacity:null}],2048,864,1,true,false)[0].label;
  assert.equal(unknown.capacity,null);assert.equal(unknown.ratio,null);
  // Scaled cards may legitimately cluster at the same screen distance.
  assert.equal(p.layoutLabels([a,b],2048,864,1.25,true,false).length,1);
});
const overlap=(a,b)=>a.left<b.right&&b.left<a.right&&a.top<b.bottom&&b.top<a.bottom;
function noOverlap(placed){
  for(let i=0;i<placed.length;i++)for(let j=i+1;j<placed.length;j++)
    assert.equal(overlap(placed[i].rect,placed[j].rect),false);
}
test("crowded mixed-tier neighbourhood retains each tier and every grouped school",()=>{
  const label=(id,x,y,tier)=>({id,tier,x,y,students:100,capacity:120,ratio:.833,selected:false});
  const schools=[...Array.from({length:7},(_,i)=>label("High"+i,.56+(i-3)*.018,.49+((i%3)-1)*.025,2)),
    label("Elementary",.56,.49,1),label("University",.56,.49,4)];
  for(const rem of [1,1.25]){
    const placed=p.layoutLabels(schools,2048,864,rem,true,false);
    assert.deepEqual([...new Set(placed.map(x=>x.label.tier))].sort(),[1,2,4]);
    assert.equal(placed.reduce((n,x)=>n+(x.label.count||1),0),9);
    assert.equal(placed.reduce((n,x)=>n+x.label.students,0),900);
    assert.equal(placed.reduce((n,x)=>n+x.label.capacity,0),1080);
    for(const card of placed){
      const displacement=Math.hypot((card.label.x-card.anchorX)*2048,(card.label.y-card.anchorY)*864);
      assert.ok(displacement<=(card.compact?64:108)*rem+1e-6);
    }
    noOverlap(placed);
    assert.deepEqual(p.layoutLabels(schools.slice().reverse(),2048,864,rem,true,false),placed);
  }
});
test("same-location four tiers remain visible, including count-bearing compact groups",()=>{
  const l=(id,tier)=>({id,tier,x:.5,y:.5,students:100,capacity:120,ratio:.833,selected:false});
  const schools=[...Array.from({length:7},(_,i)=>l("h"+i,2)),l("e",1),l("u",4),l("c",3)];
  const placed=p.layoutLabels(schools,2048,864,1,true,false);
  assert.deepEqual(placed.map(x=>x.label.tier).sort(),[1,2,3,4]);
  const high=placed.find(x=>x.label.tier===2).label;
  assert.equal(high.count,7);assert.equal(high.students,700);assert.equal(high.capacity,840);
  noOverlap(placed);
});
test("same-tier proximity is not transitive across a long string of schools",()=>{
  const labels=Array.from({length:4},(_,i)=>({id:"s"+i,tier:1,x:.5+.04*i,y:.5,students:10,capacity:20,ratio:.5,selected:false}));
  const placed=p.layoutLabels(labels,2048,864,1,true,false);
  assert.equal(placed.reduce((n,x)=>n+(x.label.count||1),0),4);
  assert.ok(placed.every(x=>(x.label.count||1)<=2));
  noOverlap(placed);
});
test("mixed school pins near education UI never invade the protected panel",()=>{
  const l=tier=>({id:"s"+tier,tier,x:.36,y:.20,students:100,capacity:120,ratio:.833,selected:false});
  const placed=p.layoutLabels([1,2,3,4].map(l),2048,864,1,true,false,700);
  assert.deepEqual(placed.map(x=>x.label.tier).sort(),[1,2,3,4]);
  assert.ok(placed.every(x=>x.rect.left>=708&&x.rect.top>=52));
  noOverlap(placed);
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

test("numbers follow selected game locale independently of browser locale",()=>{
  assert.equal(p.labelText(1531,1600,"de-DE"),"1.531 / 1.600");
  assert.equal(p.labelText(1531,1600,"fr-FR"),"1\u00a0531 / 1\u00a0600");
  assert.equal(p.labelText(1531,1600,"zh-HANS"),"1,531 / 1,600");
  assert.equal(p.labelText(null,1600,"ko-KR"),"? / 1,600");
  assert.equal(p.localePercent(95,"fr-FR"),"95\u00a0%");
  assert.equal(p.localePercent(95,"pl-PL"),"95%");
});

test("capacity actions enforce identity, range, independent recommendation and upkeep",()=>{
  const l={id:"8:9",tier:1,x:.55,y:.5,students:100,capacity:1500,baseCapacity:1000,recommendedCapacity:1800,ratio:.1,selected:false,capacityEditable:true};
  assert.equal(p.adjustmentPayload(l,-1),"8:9|-1");
  assert.equal(p.adjustmentPayload(l,1),"8:9|+1");
  assert.equal(p.adjustmentPayload({...l,capacity:250},-1),null);
  assert.equal(p.adjustmentPayload({...l,capacity:10000},1),null);
  assert.equal(p.adjustmentPayload({...l,id:"cluster:8:9|1:2"},1),null);
  assert.equal(p.adjustmentPayload({...l,capacityEditable:false},1),null);
  assert.equal(p.canOptimizeSchool(l),true);assert.equal(p.capacityCostPercent(l),180);
  assert.equal(p.canOptimizeSchool({...l,recommendedCapacity:10001}),false);
  assert.equal(p.capacityCostPercent({...l,baseCapacity:0}),null);
  assert.equal(p.labelWidth(l,true,false),p.editableBadgeWidth);
  assert.equal(p.labelWidth(l,true,true),p.badgeWidth);
});
test("university manual and automatic limits are tier-aware",()=>{
  const u={id:"8:9",tier:4,x:.55,y:.5,students:15000,capacity:17500,baseCapacity:17500,recommendedCapacity:20000,ratio:.8,selected:false,capacityEditable:true};
  assert.equal(p.adjustmentPayload(u,-1),"8:9|-1");
  assert.equal(p.adjustmentPayload(u,1),"8:9|+1");
  assert.equal(p.adjustmentPayload({...u,capacity:750},-1),null);
  assert.equal(p.adjustmentPayload({...u,capacity:30000},1),null);
  assert.equal(p.canOptimizeSchool(u),true);
  assert.equal(p.canOptimizeSchool({...u,recommendedCapacity:30000}),true);
  assert.equal(p.canOptimizeSchool({...u,recommendedCapacity:30001}),false);
  assert.equal(p.hasRecommendation({...u,recommendedCapacity:749}),false);
  for(const tier of [1,2,3]){
    assert.equal(p.adjustmentPayload({...u,tier,capacity:10000},1),null);
    assert.equal(p.hasRecommendation({...u,tier}),false);
    assert.equal(p.adjustmentPayload({...u,tier,capacity:250},-1),null);
  }
});
test("optimization panel protects map labels and picker can decluster individual schools",()=>{
  const l={id:"1:2",tier:1,x:.55,y:.5,capacity:1000,recommendedCapacity:2000,capacityEditable:true,ratio:.5,students:500,selected:false};
  const panel=p.optimizationPanelRect(2048,864,1);
  const underPanel={...l,id:"8:2",x:(panel.left+10)/2048,y:(panel.top+10)/864};
  const schools=[l,{...l,id:"3:4",x:.555},underPanel];
  const normal=p.layoutLabels(schools,2048,864,1,true,false,0,true,false);
  assert.equal(normal.length,1);assert.equal(normal[0].label.count,2);
  const individual=p.layoutLabels(schools,2048,864,1,true,false,0,true,true);
  assert.equal(individual.length,2);assert.ok(individual.every(x=>!x.label.count));
  assert.ok(individual.every(x=>!overlap(x.rect,panel)));
  assert.equal(p.layoutOptimizationTargets(individual,2048,864,1).length,0);
  const isolated=p.layoutLabels([l],2048,864,1,true,false,0,true,true);
  assert.equal(p.layoutOptimizationTargets(isolated,2048,864,1).length,1);
});

test("compact labels size according to school name and remain bounded to 150 percent",()=>{
  const short={id:"1:2",tier:1,name:"데일 고등학교",students:1531,capacity:1600,capacityEditable:true,x:.5,y:.5,ratio:.95,selected:false};
  const long={...short,name:"독일식 애쉬리지 국제 초등학교 특별 교육 캠퍼스"};
  const enormous={...short,name:"긴 이름".repeat(50)};
  const a=p.labelWidth(short,true,false),b=p.labelWidth(long,true,false);
  assert.ok(a>=p.editableBadgeWidth&&a<240);
  assert.ok(b>a&&b<=p.editableBadgeWidth*1.5);
  assert.equal(p.labelWidth(enormous,true,false),Math.floor(p.editableBadgeWidth*1.5));
  assert.ok(p.labelWidth({...long,capacityEditable:false},true,false)<=p.badgeWidth*1.5);
  assert.equal(p.adjustmentPayload({...short,id:"cluster:1:2|2:3",count:2},1),null);
});

test("unestimated single schools remain inspectable but cannot apply",()=>{
  const l={id:"1:2",tier:1,x:.55,y:.5,capacity:1000,recommendedCapacity:null,capacityEditable:true,ratio:.5,students:500,selected:false};
  assert.equal(p.inspectableSchool(l),true);
  assert.equal(p.hasRecommendation(l),false);assert.equal(p.canOptimizeSchool(l),false);
  assert.equal(p.inspectableSchool({...l,id:"cluster:1:2|3:4",count:2}),false);
  assert.equal(p.canOptimizeSchool({...l,recommendedCapacity:400}),false);
  const isolated=p.layoutLabels([l],2048,864,1,true,false,0,true,true);
  assert.equal(p.layoutOptimizationTargets(isolated,2048,864,1).length,1);
});
