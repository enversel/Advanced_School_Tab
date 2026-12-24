declare module "cs2/modding" {
  import { ComponentType } from "react";
  export interface ModuleRegistry {
    append(target: "Game", component: ComponentType<{}>): void;
    get(path: string, exportName: string): unknown;
    extend(path: string, exportName: string, replace: (original: ComponentType<any>)=>ComponentType<any>): void;
    find(query: string | RegExp): [string,...string[]][];
  }
  export type ModRegistrar = (registry: ModuleRegistry)=>void;
}
declare module "cs2/api" {
  export interface ValueBinding<T> { readonly value: T; }
  export function bindValue<T>(group:string,name:string,fallback:T):ValueBinding<T>;
  export function trigger(group:string,name:string,...args:any[]):void;
  export function useValue<T>(binding:ValueBinding<T>):T;
}
declare module "cs2/l10n" {
  export function useLocalization():{translate:(id:string,fallback?:string|null)=>string|null};
}
declare module "*.css";
