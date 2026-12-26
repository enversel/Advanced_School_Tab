using System;

namespace AdvancedSchoolTab.Core
{
    internal enum ProjectionResult { Visible, InvalidWorld, InvalidViewport, BehindCamera, OutsideViewport, OutsideDisplay }

    // Unity returns viewport coordinates relative to the selected camera; the UI
    // covers the entire display. Keep the conversion pure and independently tested.
    internal static class ViewportProjectionPolicy
    {
        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool ValidRect(float x,float y,float w,float h) =>
            Finite(x)&&Finite(y)&&Finite(w)&&Finite(h)&&w>0f&&h>0f&&
            Finite(x+w)&&Finite(y+h)&&x<1f&&y<1f&&x+w>0f&&y+h>0f;

        internal static ProjectionResult Normalize(float vx,float vy,float vz,
            float rectX,float rectY,float rectW,float rectH,out float x,out float y)
        {
            x=y=0;
            if(!Finite(vx)||!Finite(vy)||!Finite(vz)||!ValidRect(rectX,rectY,rectW,rectH))
                return ProjectionResult.InvalidViewport;
            if(vz<=0f)return ProjectionResult.BehindCamera;
            if(vx<0f||vx>1f||vy<0f||vy>1f)return ProjectionResult.OutsideViewport;
            x=rectX+vx*rectW;
            y=1f-(rectY+vy*rectH);
            if(!Finite(x)||!Finite(y)||x<0f||x>1f||y<0f||y>1f)
            {x=y=0;return ProjectionResult.OutsideDisplay;}
            return ProjectionResult.Visible;
        }
        // These decisions affect only AST's own replacement of the native icons.
        // Missing camera, silent UI, projection rejected in full, or no laid-out
        // labels must never leave the user without the native fallback.
        internal static string MarkerDecision(bool panelConnected,bool cameraReady,
            bool uiFresh,bool uiLayerOk,int registered,int eligible,int filtered,
            int projected,int uiReceived,int uiPlaced,int uiRendered)
        {
            if(!panelConnected)return "panel-not-mounted";
            if(!cameraReady)return "camera-unavailable";
            if(!uiFresh)return "label-ui-no-heartbeat";
            if(!uiLayerOk)return "label-ui-layer-unavailable";
            if(registered<=0)return "no-schools";
            if(eligible==0)
                return filtered==registered
                    ?"suppressed-filter-empty":"no-eligible-schools";
            if(projected<=0)return "all-projections-rejected";
            if(uiReceived<=0)return "label-feed-empty";
            if(uiPlaced<=0)return "layout-excluded-all";
            if(uiRendered<=0)return "label-ui-not-rendered";
            return "suppressed-labels-rendered";
        }
        internal static bool Suppress(string reason) => reason=="suppressed-labels-rendered"||reason=="suppressed-filter-empty";
    }
}
