export type Label = { id:string; name?:string|null; tier:number; students:number|null; capacity:number|null;
  ratio:number|null; x:number; y:number; selected:boolean };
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

export const badgeWidth=184, badgeHeight=70, compactSize=30;
export function percent(ratio:number|null):number|null{
  return ratio==null||!Number.isFinite(ratio)?null:Math.max(0,Math.round(ratio*100));
}
export type Rect={left:number;top:number;right:number;bottom:number};
const intersects=(a:Rect,b:Rect)=>a.left<b.right&&b.left<a.right&&a.top<b.bottom&&b.top<a.bottom;
export function layoutLabels(labels:Label[],width:number,height:number,rem:number,education:boolean,placement:boolean,panelRight=0):{label:Label;compact:boolean}[]{
  const scale=Math.min(2.5,Math.max(.5,rem||1));
  const w=Math.max(1,width),h=Math.max(1,height);
  // The known vanilla UI bands remain reserved even if DOM introspection is
  // unavailable. Actual filter-panel bounds expand the exclusion on scaled UIs.
  const left=education?Math.max(w*.25,Math.min(w*.60,panelRight+8*scale),Math.min(w*.6,480*scale)):Math.max(w*.065,118*scale);
  const right=Math.max(w*.025,44*scale);
  const top=Math.max(h*.052,52*scale);
  const bottom=Math.max(h*.095,100*scale);
  const protectedRects:Rect[]=[
    {left:0,top:0,right:left,bottom:h},
    {left:0,top:0,right:w,bottom:top},
    {left:w-right,top:0,right:w,bottom:h},
    {left:0,top:h-bottom,right:w,bottom:h}
  ];
  if(placement){
    protectedRects.push({left:w*.24,top:h*.68,right:w*.76,bottom:h});
    protectedRects.push({left:w-Math.max(w*.17,330*scale),top:h-Math.max(h*.24,230*scale),right:w,bottom:h});
  }
  const taken:Rect[]=[];
  const result:{label:Label;compact:boolean}[]=[];
  const ordered=labels.filter(validLabel).slice().sort((a,b)=>Number(b.selected)-Number(a.selected)||a.id.localeCompare(b.id));
  for(const label of ordered){
    const x=w*label.x,y=h*label.y;
    for(const compact of [false,true]){
      const bw=(compact?compactSize:badgeWidth)*scale,bh=(compact?compactSize:badgeHeight)*scale;
      const rect={left:x-bw/2-3*scale,right:x+bw/2+3*scale,top:y-bh-3*scale,bottom:y+3*scale};
      if(protectedRects.some(r=>intersects(r,rect))||taken.some(r=>intersects(r,rect)))continue;
      taken.push(rect);result.push({label,compact});break;
    }
  }
  return result;
}
