export type Label = { id:string; projectionGeneration?:number; name?:string|null; tier:number; students:number|null; capacity:number|null;
  ratio:number|null; x:number; y:number; selected:boolean; count?:number; recommendedCapacity?:number|null; estimatedCapacity?:number|null; baseCapacity?:number|null;
  upkeepPercent?:number|null; capacityEditable?:boolean; groundX?:number|null; groundY?:number|null; optimizationReason?:string|null; optimizationRequestSerial?:number; eligibleDemand?:number|null; unservedDemand?:number|null; confirmedDemand?:number|null };
export type Hud = { mode?:number; tier?:number; threshold?:number; state?:number; eligible?:number;
  total?:number; missing?:number; unreachable?:number; students?:number; unknownHomes?:number;
  education?:boolean; panelConnected?:boolean; labelProjectionGeneration?:number; selectedName?:string|null; preview?:number; capacityReady?:boolean; missingDemand?:number; maxDistance?:number;
  optimizationReady?:boolean; optimizationAvailable?:boolean; optimizationMode?:"bulk"|"single"|null; optimizationRequestSerial?:number; optimizationStatus?:string; optimizationCount?:number; optimizationExpected?:number;
  optimizationPaused?:boolean; optimizationObserved?:number|null; optimizationDemand?:number|null; optimizationUnreachable?:number|null; optimizationMessage?:string|null;
  optimizationAction?:string|null; optimizationApplied?:number; optimizationActionSerial?:number };
export const filterBits = [1,2,4] as const;
export function toggle(mask:number,bit:number):number { return (mask^bit)&7; }
export function parse<T>(value:string, fallback:T):T {
  try { const parsed:unknown=JSON.parse(value);return parsed!==null&&typeof parsed==="object"?parsed as T:fallback; }
  catch { return fallback; }
}
export function validLabel(v:Label):boolean {
  return v!=null && typeof v.id==="string" && v.tier>=1&&v.tier<=4 &&
    Number.isFinite(v.x)&&Number.isFinite(v.y)&&v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1;
}
export function badgeColor(ratio:number|null):string {
  if(ratio==null||!Number.isFinite(ratio))return "#3b4653";
  const r=Math.max(0,Math.min(1,ratio));
  const mix=(a:number,b:number)=>Math.round(a+(b-a)*r);
  return "rgb("+mix(36,183)+","+mix(76,29)+","+mix(95,41)+")";
}
// CS2's game language can differ from the platform/browser default. Group
// whole counts explicitly so Cohtml's limited Intl support cannot change them.
export function localeInt(value:number,locale="en-US"):string {
  const language=locale.toLowerCase().split("-")[0];
  const separator=["de","es","pt"].includes(language)?".":["fr","pl","ru"].includes(language)?" ":",";
  return String(value).replace(/\B(?=(\d{3})+(?!\d))/g,separator);
}
export function localePercent(value:number,locale="en-US"):string {
  const language=locale.toLowerCase().split("-")[0];
  return localeInt(value,locale)+(["de","es","fr","ru"].includes(language)?" %":"%");
}
export function labelText(students:number|null, capacity:number|null,locale="en-US"):string {
  return (students===null?"?":localeInt(students,locale))+" / "+(capacity===null?"?":localeInt(capacity,locale));
}

export const badgeWidth=168, editableBadgeWidth=194, badgeHeight=64, compactSize=30, barWidth=32, barHeight=8;
export const optimizationWidth=296, optimizationHeight=336;
export const minCapacity=250,maxCapacity=10000,capacityStep=100;
export function capacityBounds(tier:number): [number,number] {
  return tier===4?[750,30000]:[minCapacity,maxCapacity];
}
// The backend must independently re-check id index+version, mode, capacity,
// and recommendation at trigger dispatch. Never send a synthetic cluster id.
export function inspectableSchool(l:Label):boolean {
  return (l.count??1)===1 && /^\d+:\d+$/.test(l.id);
}
export function editableSchool(l:Label):boolean {
  return l.capacityEditable===true && inspectableSchool(l) &&
    typeof l.capacity==="number"&&Number.isInteger(l.capacity)&&l.capacity>=0;
}
export function adjustmentPayload(l:Label,direction:-1|1):string|null {
  if(!editableSchool(l))return null;
  const [min,max]=capacityBounds(l.tier);
  if(direction<0&&l.capacity!<=min||direction>0&&l.capacity!>=max)return null;
  return l.id+"|"+(direction>0?"+1":"-1");
}
export function hasRecommendation(l:Label):boolean {
  const [min,max]=capacityBounds(l.tier);
  return inspectableSchool(l)&&typeof l.recommendedCapacity==="number"&&
    Number.isInteger(l.recommendedCapacity)&&l.recommendedCapacity>=min&&l.recommendedCapacity<=max;
}
export function canOptimizeSchool(l:Label):boolean {
  return editableSchool(l)&&hasRecommendation(l)&&typeof l.students==="number"&&
    Number.isInteger(l.students)&&l.students>=0&&l.recommendedCapacity!>=l.students;
}
// Never show or submit a recommendation carried by an older HUD or label
// binding. The native trigger checks the same request serial and mode.
export function currentOptimizationLabel(l:Label,state:Hud):boolean{
  return state.optimizationMode==="single"&&
    (state.optimizationStatus==="ready"||state.optimizationStatus==="partial")&&
    Number.isInteger(state.optimizationRequestSerial)&&l.optimizationRequestSerial===state.optimizationRequestSerial;
}
export function capacityCostPercent(l:Label):number|null {
  return hasRecommendation(l)&&typeof l.baseCapacity==="number"&&Number.isFinite(l.baseCapacity)&&l.baseCapacity>0
    ?Math.round(l.recommendedCapacity!/l.baseCapacity*100):null;
}
// Text measurement shared by the map placement and rendered card. Do not use
// canvas/DOM widths (Gameface compatibility) or shrink readable enrollment.
function approximateTextWidth(value:string):number {
  let size=0;
  for(const ch of value){
    if(/\s/.test(ch))size+=4;
    else if(/[\u1100-\u11ff\u2e80-\u9fff\uac00-\ud7af\uf900-\ufaff\uff00-\uffef]/.test(ch))size+=14;
    else if(/[A-Z0-9А-ЯЁ]/.test(ch))size+=8.4;
    else if(/[,.:;|!ilI'\/]/.test(ch))size+=4.6;
    else size+=7.5;
  }
  return Math.ceil(size);
}
export function labelWidth(l:Label,education:boolean,placement:boolean):number{
  const editable=education&&!placement&&editableSchool(l);
  const minimum=editable?editableBadgeWidth:badgeWidth;
  const title=l.name?.trim()??"";
  const count=labelText(l.students,l.capacity);
  // 24rem icon + 5 gap + 12 horizontal padding. Two 22rem controls,
  // their individual margins, and 4rem block spacing only on editable cards.
  const needed=Math.max(41+approximateTextWidth(title),41+approximateTextWidth(count)+(editable?54:0));
  return Math.min(Math.floor(minimum*1.5),Math.max(minimum,needed));
}
export function percent(ratio:number|null):number|null{
  return ratio==null||!Number.isFinite(ratio)?null:Math.max(0,Math.round(ratio*100));
}
export type Rect={left:number;top:number;right:number;bottom:number};
export type PlacedLabel={label:Label;compact:boolean;rect:Rect;anchorX:number;anchorY:number};
export type CoverageBar=[string,number,number,number,number?,boolean?]; // id, projected x/y, base fill, forecast fill, shortage
const intersects=(a:Rect,b:Rect)=>a.left<b.right&&b.left<a.right&&a.top<b.bottom&&b.top<a.bottom;
export function optimizationPanelRect(width:number,height:number,rem:number):Rect {
  const scale=Math.min(4,Math.max(.25,rem||1));
  const right=width-Math.max(width*.025,44*scale)-8*scale;
  const top=Math.max(height*.052,52*scale)+8*scale;
  return {left:right-optimizationWidth*scale,right,top,bottom:top+optimizationHeight*scale};
}
function metrics(width:number,height:number,rem:number,education:boolean,placement:boolean,panelRight=0,optimization=false){
  const scale=Math.min(4,Math.max(.25,rem||1));
  const w=Math.max(1,width),h=Math.max(1,height);
  const left=education?Math.max(w*.25,Math.min(w*.60,panelRight+8*scale),Math.min(w*.6,480*scale)):Math.max(w*.065,118*scale);
  const right=Math.max(w*.025,44*scale);
  const top=Math.max(h*.052,52*scale);
  const bottom=Math.max(h*.095,100*scale);
  const protectedRects:Rect[]=[
    {left:0,top:0,right:left,bottom:h},{left:0,top:0,right:w,bottom:top},
    {left:w-right,top:0,right:w,bottom:h},{left:0,top:h-bottom,right:w,bottom:h}
  ];
  if(optimization)protectedRects.push(optimizationPanelRect(w,h,scale));
  if(placement){
    protectedRects.push({left:w*.24,top:h*.68,right:w*.76,bottom:h});
    protectedRects.push({left:w-Math.max(w*.17,330*scale),top:h-Math.max(h*.24,230*scale),right:w,bottom:h});
  }
  return {w,h,scale,protectedRects};
}
function rectAt(x:number,y:number,width:number,height:number,pad:number):Rect {
  return {left:x-width/2-pad,right:x+width/2+pad,top:y-height-pad,bottom:y+pad};
}
function aggregate(members:Label[]):Label {
  if(members.length===1)return members[0];
  const sum=(key:"students"|"capacity")=>members.every(l=>typeof l[key]==="number"&&Number.isFinite(l[key])&&l[key]!>=0)
    ?members.reduce((total,l)=>total+l[key]!,0):null;
  const students=sum("students"),capacity=sum("capacity");
  return {id:"cluster:"+members.map(l=>l.id).sort().join("|"),tier:members[0].tier,count:members.length,
    students,capacity,ratio:students===null||capacity===null?null:capacity===0?1:students/capacity,
    x:members.reduce((n,l)=>n+l.x,0)/members.length,y:members.reduce((n,l)=>n+l.y,0)/members.length,
    selected:members.some(l=>l.selected)};
}
export function layoutLabels(labels:Label[],width:number,height:number,rem:number,education:boolean,placement:boolean,panelRight=0,optimization=false,individual=false):PlacedLabel[]{
  const {w,h,scale,protectedRects}=metrics(width,height,rem,education,placement,panelRight,optimization);
  const anchors=labels.filter(validLabel)
    .filter(l=>!protectedRects.some(r=>intersects(r,rectAt(w*l.x,h*l.y,1,1,0))))
    .sort((a,b)=>a.id.localeCompare(b.id));
  // Only really close same-tier schools combine. Full card-overlap alone is
  // not enough, and complete-link grouping prevents a chain of nearby schools
  // collapsing into one card across an entire neighbourhood.
  const groups:Label[][]=[];
  const close=(a:Label,b:Label)=>Math.abs(a.x-b.x)*w<=184*.55*scale
    &&Math.abs(a.y-b.y)*h<=70*.60*scale;
  for(const label of anchors){
    let best:Label[]|undefined,dist=Infinity;
    for(const group of groups){
      if(individual||group[0].tier!==label.tier||!group.every(l=>close(l,label)))continue;
      const centre=aggregate(group);
      const d=(w*(label.x-centre.x))**2+(h*(label.y-centre.y))**2;
      if(d<dist){dist=d;best=group;}
    }
    if(best)best.push(label);else groups.push([label]);
  }
  const badges=groups.map(aggregate);
  // Reserve a compact representative before expanding any card, so a large
  // cluster can never obscure a nearby DIFFERENT school tier simply because
  // it was painted first. Process the least numerous tiers first, then
  // round-robin the remaining groups to keep this fair even when zoomed out.
  const queues=[1,2,3,4].map(t=>badges.filter(l=>l.tier===t&&!l.selected)
    .sort((a,b)=>(b.count||1)-(a.count||1)||a.id.localeCompare(b.id)))
    .sort((a,b)=>a.length-b.length);
  const ordered=badges.filter(l=>l.selected);
  while(queues.some(q=>q.length))for(const q of queues)if(q.length)ordered.push(q.shift()!);
  const placed:PlacedLabel[]=[];
  const getRect=(label:Label,x:number,y:number,compact:boolean)=>rectAt(x,y,(compact?compactSize:labelWidth(label,education,placement))*scale,
    (compact?compactSize:badgeHeight)*scale,4*scale);
  // Offsets in measured rem units, ordered by Euclidean displacement. Full
  // cards get enough room for a second row/column, compact pins stay close.
  // The final extent is bounded and no candidate can enter protected UI.
  const offsets=(compact:boolean):[number,number][]=>{
    const distances=compact?[0,19,38,57]:[0,24,48,72,96];
    const candidates:[number,number][]=[];
    for(const dx of distances)for(const dy of distances){
      if(Math.hypot(dx,dy)>(compact?64:108))continue;
      for(const x of dx===0?[0]:[-dx,dx])for(const y of dy===0?[0]:[-dy,dy])candidates.push([x,y]);
    }
    // Prefer slightly lifting a label over an equally far horizontal or
    // downward move, so roofs remain a strong visual association.
    return candidates.sort((a,b)=>Math.hypot(...a)-Math.hypot(...b)||a[1]-b[1]||a[0]-b[0]);
  };
  const compactOffsets=offsets(true),fullOffsets=offsets(false);
  function find(label:Label,anchorX:number,anchorY:number,compact:boolean,ignore?:PlacedLabel):PlacedLabel|undefined{
    for(const [dx,dy] of compact?compactOffsets:fullOffsets){
      const x=anchorX*w+dx*scale,y=anchorY*h+dy*scale;
      const rect=getRect(label,x,y,compact);
      if(protectedRects.some(r=>intersects(r,rect))||
        placed.some(p=>p!==ignore&&intersects(p.rect,rect)))continue;
      return {label:{...label,x:x/w,y:y/h},compact,rect,anchorX,anchorY};
    }
    return undefined;
  }
  // Fit all pins first. Distinct types sharing a roof position can each move
  // a small distance without needing an incorrect cross-tier merge.
  for(const label of ordered){
    const pin=find(label,label.x,label.y,true);
    if(pin)placed.push(pin);
  }
  // Prefer full individual or grouped cards, while retaining every existing
  // marker. A group that cannot fit a card remains a count-bearing pin.
  // Keep the same selected/rare-tier/round-robin ordering when expanding.
  // The majority tier should not consume every full-card slot, either.
  const upgrade=placed.slice();
  for(const pin of upgrade){
    const full=find(pin.label,pin.anchorX,pin.anchorY,false,pin);
    if(full)placed[placed.indexOf(pin)]=full;
  }
  return placed;
}
export function layoutBars(bars:CoverageBar[],labels:PlacedLabel[],width:number,height:number,rem:number,education:boolean,panelRight=0,optimization=false):CoverageBar[]{
  const {w,h,scale,protectedRects}=metrics(width,height,rem,education,true,panelRight,optimization);
  const bw=barWidth*scale,bh=barHeight*scale,cellW=bw+4*scale,cellH=bh+4*scale;
  const grid=new Map<string,Rect[]>();
  const result:CoverageBar[]=[];
  // All separately readable homes get their bar. If they collide at distant zoom,
  // keep the least-served home visible; zooming in restores individual bars.
  const ordered=bars.filter(b=>Array.isArray(b)&&typeof b[0]==="string"&&[b[1],b[2],b[3]].every(Number.isFinite)&&
    b[1]>=0&&b[1]<=1&&b[2]>=0&&b[2]<=1&&b[3]>=0&&b[3]<=1&&
    (b[4]===undefined||Number.isFinite(b[4])&&b[4]>=b[3]&&b[4]<=1))
    .sort((a,b)=>Number(!!b[5])-Number(!!a[5])||a[3]-b[3]||a[0].localeCompare(b[0]));
  for(const b of ordered){
    const x=b[1]*w,y=b[2]*h,r=rectAt(x,y,bw,bh,2*scale);
    if(protectedRects.some(p=>intersects(p,r))||labels.some(l=>intersects(l.rect,r)))continue;
    const cx=Math.floor(x/cellW),cy=Math.floor(y/cellH);
    let collision=false;
    for(let dx=-1;dx<=1;dx++)for(let dy=-1;dy<=1;dy++){
      if(grid.get((cx+dx)+":"+(cy+dy))?.some(q=>intersects(q,r)))collision=true;
    }
    if(collision)continue;
    const key=cx+":"+cy;
    const bucket=grid.get(key)||[];bucket.push(r);grid.set(key,bucket);
    result.push(b);
  }
  return result;
}


// A small clickable patch at an isolated projected school roof. Never use a
// full-screen pointer-events layer. Avoid ambiguous anchors or existing UI and
// labels; cards/pins remain the precise selection surface when roofs overlap.
export type OptimizationTarget={label:Label;rect:Rect};
export function layoutOptimizationTargets(placed:PlacedLabel[],width:number,height:number,rem:number,panelRight=0):OptimizationTarget[]{
  const {w,h,scale,protectedRects}=metrics(width,height,rem,true,false,panelRight,true);
  const r=20*scale;
  const candidates=placed.filter(p=>inspectableSchool(p.label)).map(p=>{
    const ax=p.anchorX*w,ay=p.anchorY*h;
    // Optional ground projection broadens the rooftop patch toward the actual
    // school when closely zoomed. Limit its extent and reject conflicts below.
    const gx=typeof p.label.groundX==="number"&&Number.isFinite(p.label.groundX)&&p.label.groundX>=0&&p.label.groundX<=1?
      ax+Math.max(-2*r,Math.min(2*r,p.label.groundX*w-ax)):ax;
    const gy=typeof p.label.groundY==="number"&&Number.isFinite(p.label.groundY)&&p.label.groundY>=0&&p.label.groundY<=1?
      ay+Math.max(-r,Math.min(4*r,p.label.groundY*h-ay)):ay;
    return {label:p.label,rect:{left:Math.min(ax,gx)-r,right:Math.max(ax,gx)+r,top:Math.min(ay,gy)-r*.25,bottom:Math.max(ay,gy)+r*1.25}};
  });
  return candidates.filter((c,i)=>!protectedRects.some(x=>intersects(c.rect,x))&&
    !placed.some(p=>p.label.id!==c.label.id&&intersects(c.rect,p.rect))&&
    !candidates.some((x,j)=>j!==i&&intersects(c.rect,x.rect)));
}
