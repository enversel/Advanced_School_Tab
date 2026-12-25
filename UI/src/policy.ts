export type Label = { id:string; name?:string|null; tier:number; students:number|null; capacity:number|null;
  ratio:number|null; x:number; y:number; selected:boolean; count?:number };
export type Hud = { mode?:number; tier?:number; threshold?:number; state?:number; eligible?:number;
  total?:number; missing?:number; unreachable?:number; students?:number; unknownHomes?:number;
  education?:boolean; panelConnected?:boolean; selectedName?:string|null; preview?:number; capacityReady?:boolean; missingDemand?:number; maxDistance?:number };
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

export const badgeWidth=184, badgeHeight=70, compactSize=30, barWidth=32, barHeight=8;
export function percent(ratio:number|null):number|null{
  return ratio==null||!Number.isFinite(ratio)?null:Math.max(0,Math.round(ratio*100));
}
export type Rect={left:number;top:number;right:number;bottom:number};
export type PlacedLabel={label:Label;compact:boolean;rect:Rect;anchorX:number;anchorY:number};
export type CoverageBar=[string,number,number,number,number?,boolean?]; // id, projected x/y, base fill, forecast fill, shortage
const intersects=(a:Rect,b:Rect)=>a.left<b.right&&b.left<a.right&&a.top<b.bottom&&b.top<a.bottom;
function metrics(width:number,height:number,rem:number,education:boolean,placement:boolean,panelRight=0){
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
export function layoutLabels(labels:Label[],width:number,height:number,rem:number,education:boolean,placement:boolean,panelRight=0):PlacedLabel[]{
  const {w,h,scale,protectedRects}=metrics(width,height,rem,education,placement,panelRight);
  const anchors=labels.filter(validLabel)
    .filter(l=>!protectedRects.some(r=>intersects(r,rectAt(w*l.x,h*l.y,1,1,0))))
    .sort((a,b)=>a.id.localeCompare(b.id));
  // Only really close same-tier schools combine. Full card-overlap alone is
  // not enough, and complete-link grouping prevents a chain of nearby schools
  // collapsing into one card across an entire neighbourhood.
  const groups:Label[][]=[];
  const close=(a:Label,b:Label)=>Math.abs(a.x-b.x)*w<=badgeWidth*.55*scale
    &&Math.abs(a.y-b.y)*h<=badgeHeight*.60*scale;
  for(const label of anchors){
    let best:Label[]|undefined,dist=Infinity;
    for(const group of groups){
      if(group[0].tier!==label.tier||!group.every(l=>close(l,label)))continue;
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
  const getRect=(x:number,y:number,compact:boolean)=>rectAt(x,y,(compact?compactSize:badgeWidth)*scale,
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
      const rect=getRect(x,y,compact);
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
export function layoutBars(bars:CoverageBar[],labels:PlacedLabel[],width:number,height:number,rem:number,education:boolean,panelRight=0):CoverageBar[]{
  const {w,h,scale,protectedRects}=metrics(width,height,rem,education,true,panelRight);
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
