export type Label = { id:string; tier:number; students:number|null; capacity:number|null;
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
