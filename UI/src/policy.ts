export type Label = { id:string; name?:string|null; tier:number; students:number|null; capacity:number|null;
  ratio:number|null; x:number; y:number; selected:boolean; count?:number };
export type Hud = { mode?:number; tier?:number; threshold?:number; state?:number; eligible?:number;
  total?:number; missing?:number; unreachable?:number; students?:number; unknownHomes?:number;
  education?:boolean; panelConnected?:boolean; selectedName?:string|null };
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
export function labelText(students:number|null, capacity:number|null):string {
  return (students===null?"?":students.toLocaleString())+" / "+(capacity===null?"?":capacity.toLocaleString());
}

export const badgeWidth=184, badgeHeight=70, compactSize=30, barWidth=32, barHeight=8;
export function percent(ratio:number|null):number|null{
  return ratio==null||!Number.isFinite(ratio)?null:Math.max(0,Math.round(ratio*100));
}
export type Rect={left:number;top:number;right:number;bottom:number};
export type PlacedLabel={label:Label;compact:boolean;rect:Rect};
export type CoverageBar=[string,number,number,number]; // id, projected x/y, fill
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
  const rect=(l:Label,compact=false)=>rectAt(w*l.x,h*l.y,(compact?compactSize:badgeWidth)*scale,
    (compact?compactSize:badgeHeight)*scale,4*scale);
  // Recompute from unmerged schools on every camera projection. Merge only same-tier
  // full cards whose rectangles overlap (including transitive overlaps).
  const groups=labels.filter(validLabel).filter(l=>!protectedRects.some(r=>intersects(r,rectAt(w*l.x,h*l.y,1,1,0))))
    .sort((a,b)=>a.id.localeCompare(b.id)).map(l=>[l]);
  for(let changed=true;changed;){
    changed=false;
    outer:for(let i=0;i<groups.length;i++){
      const a=aggregate(groups[i]),ar=rect(a);
      for(let j=i+1;j<groups.length;j++){
        if(groups[i][0].tier!==groups[j][0].tier)continue;
        const b=aggregate(groups[j]);
        if(intersects(ar,rect(b))||groups[i].some(x=>groups[j].some(y=>intersects(rect(x),rect(y))))){
          groups[i]=groups[i].concat(groups[j]);groups.splice(j,1);changed=true;break outer;
        }
      }
    }
  }
  const ordered=groups.map(aggregate).sort((a,b)=>Number(b.selected)-Number(a.selected)||Number(b.count||1)-Number(a.count||1)||a.id.localeCompare(b.id));
  const result:PlacedLabel[]=[];
  for(const label of ordered){
    for(const compact of [false,true]){
      // Never replace a multi-school group with an uninformative icon.
      // At tight zoom, reserve a full cluster card ahead of single badges.
      if(compact&&(label.count||1)>1)continue;
      const box=rect(label,compact);
      if(protectedRects.some(r=>intersects(r,box))||result.some(r=>intersects(r.rect,box)))continue;
      result.push({label,compact,rect:box});break;
    }
  }
  return result;
}
export function layoutBars(bars:CoverageBar[],labels:PlacedLabel[],width:number,height:number,rem:number,education:boolean,panelRight=0):CoverageBar[]{
  const {w,h,scale,protectedRects}=metrics(width,height,rem,education,true,panelRight);
  const bw=barWidth*scale,bh=barHeight*scale,cellW=bw+4*scale,cellH=bh+4*scale;
  const grid=new Map<string,Rect[]>();
  const result:CoverageBar[]=[];
  // All separately readable homes get their bar. If they collide at distant zoom,
  // keep the least-served home visible; zooming in restores individual bars.
  const ordered=bars.filter(b=>Array.isArray(b)&&typeof b[0]==="string"&&[b[1],b[2],b[3]].every(Number.isFinite)&&
    b[1]>=0&&b[1]<=1&&b[2]>=0&&b[2]<=1&&b[3]>=0&&b[3]<=1)
    .sort((a,b)=>a[3]-b[3]||a[0].localeCompare(b[0]));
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
