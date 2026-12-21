using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        sealed class FlightTool
        {
            internal bool Requested;
            internal bool Pinned=>Window?.Pinned==true;
            internal OaToolWindow Window;
            internal RectTransform Body;
            internal Action Update;
            internal int Signature;
            internal bool Dirty;
            internal void Close()
            {
                Requested=false;
                Window?.Close();
                Window=null;
                Body=null;
                Update=null;
            }
        }

        OaWindowDesk flightDesk;
        readonly FlightTool instruments=new(),cameraTool=new(),energyTool=new(),returnTool=new(),propulsionTool=new();
        FlightTool transientTool;
        double toolTick;
        float firstCommandTop,engineTop;

        bool CanSeeFlightTools=>!Outside && LaunchLab && CloseProbe && !IsMap && !overlay && !hide && !scienceOpen &&
            !stageDesk && !WatchingSection && !AtCenter && !legacyFlight && !ProbeFilm && !planningScience;

        float AvoidFlightControls(Rect box)
        {
            float cost=0;
            if(box.xMin<W*.5f+74 && box.xMax>W*.5f-74)cost+=1600;
            // A deployed instrument fills roughly the middle third in close view.
            if(box.xMin<W*.66f && box.xMax>W*.34f)cost+=1100;
            if(box.yMin<(TipArea?447:190) && box.xMin<412 || box.yMin<158 && box.xMax>W-460)cost+=4000;
            if(box.xMin<84 && box.yMin<403)cost+=6000;
            if(box.yMin<214 && box.xMax>W-460 && Payload!=null)cost+=4500;
            if(box.yMax>H-472 && box.xMin<358 || box.yMax>H-446 && box.xMin<500 ||
                box.yMax>H-291 && box.xMin<702)cost+=6000;
            // The step strip uses only the last 158 px. Preserve the space
            // beside it for power and engine windows, even with large type.
            if(box.yMax>firstCommandTop-6 && box.xMax>W-164 ||
                box.yMax>engineTop-6 && box.xMax>W-384)cost+=12000;
            if(box.yMax>H-108)cost+=6000;
            if(box.yMax>H-168 && box.xMax>708 && box.xMin<Mathf.Max(708,(W-RibbonWidth)*.5f)+RibbonWidth)cost+=6000;
            if(box.yMin<274 && box.xMax>W-370 && OfferReturn)cost+=3000;
            return cost;
        }

        bool OfferReturn=>ContactFlight is {CanRecover:true,CanDrift:true} s && s.Recovery.Phase==ReturnPhase.None;
        OaWindowDesk FlightDesk=>flightDesk??=new OaWindowDesk(ui,"Окна полёта"){Reserved=AvoidFlightControls};

        void RequestTool(FlightTool tool)
        {
            if(transientTool!=null && transientTool!=tool && !transientTool.Pinned)transientTool.Close();
            transientTool=tool.Pinned?null:tool;
            tool.Requested=true;
            tool.Window?.Focus();
            toolTick=0;
        }

        void ToggleTool(FlightTool tool)
        {
            if(tool.Requested)tool.Close();
            else RequestTool(tool);
        }

        void DefaultInstruments(bool show)
        {
            if(show)RequestTool(instruments);
            else if(!instruments.Pinned)instruments.Close();
        }

        void ReleaseFlightTools()
        {
            ClosePartCard();
            instruments.Close();
            crewTool.Close();
            cabin?.Dispose();cabin=null;
            cameraTool.Close();
            energyTool.Close();
            returnTool.Close();
            propulsionTool.Close();
            transientTool=null;
            flightDesk?.Dispose();
            flightDesk=null;
        }

        // Called before camera and part picking. Never start a view gesture on a window.
        bool FlightToolInput(Keyboard keys,Mouse mouse)
        {
            if(flightDesk==null || !CanSeeFlightTools)return false;
            if(mouse!=null && mouse.leftButton.wasPressedThisFrame)
                flightDesk.RaiseAt(mouse.position.ReadValue());
            return keys!=null && keys.escapeKey.wasPressedThisFrame && flightDesk.DismissTransient();
        }

        void ToolIndicator(Transform button,FlightTool tool)
        {
            var box=(RectTransform)button;
            var mark=ui.Image(button,null,9,box.sizeDelta.y-5,box.sizeDelta.x-18,2,OaTheme.Focus);
            mark.enabled=tool.Requested;
            onInstrument+=()=>{
                if(mark.enabled!=tool.Requested)mark.enabled=tool.Requested;
            };
        }

        void RefreshFlightTools()
        {
            if(!CanSeeFlightTools)
            {
                // An unpinned readout is a temporary inspection. Keep the default
                // instruments of the expanded layout and every explicitly pinned window.
                if((IsMap || scienceOpen || stageDesk || WatchingSection || planningScience) &&
                    transientTool is {Pinned:false} t && (t!=instruments || FocusInterface))t.Close();
                flightDesk?.Display(false,page);
                SuspendPartCards();
                return;
            }
            var s=ContactFlight;
            if(Payload==null || Payload.Broken)energyTool.Close();
            if(cabin==null || s.Wrecked || s.Vehicle?.Crewed==false)crewTool.Close();
            if(!OfferReturn)returnTool.Close();
            if(s.Recovery.Detached || s.Stack?.Passive==true)propulsionTool.Close();
            if(flightDesk==null && !instruments.Requested && !cameraTool.Requested &&
                !energyTool.Requested && !returnTool.Requested && !propulsionTool.Requested && !crewTool.Requested)return;
            FlightDesk.Display(true,page);
            bool tick=Time.unscaledTimeAsDouble>=toolTick;
            if(tick)toolTick=Time.unscaledTimeAsDouble+.1;
            void Refresh(FlightTool tool,string title,float width,Vector2 home,int key)
            {
                if(!tool.Requested)return;
                if(tool.Window==null)
                {
                    var panel=tool.Window=new OaToolWindow(FlightDesk,"Бортовой прибор",title,title,width,home);
                    // Only these panels defer formatting while open. A forecast
                    // already has a summary and must not run again on a fold.
                    if(tool==energyTool || tool==propulsionTool || tool==cameraTool)
                        panel.Collapsed=()=>tool.Update?.Invoke();
                    panel.Closed=()=>{
                        tool.Requested=false;
                        tool.Window=null;
                        tool.Update=null;
                        tool.Body=null;
                        if(transientTool==tool)transientTool=null;
                    };
                    panel.PinChanged=pinned=>{
                        if(pinned){if(transientTool==tool)transientTool=null;}
                        else RequestTool(tool);
                    };
                    tool.Dirty=true;
                }
                int signature=HashCode.Combine(key,ui.TextBoost,FocusInterface);
                if(tool.Dirty || signature!=tool.Signature)
                {
                    tool.Dirty=false;
                    tool.Signature=signature;
                    tool.Body=tool.Window.Rebuild(title);
                    tool.Update=null;
                    if(tool==instruments)InstrumentReadouts(tool,s);
                    if(tool==cameraTool)FlightCameraPanel(tool);
                    if(tool==energyTool)PowerDetails(tool,Payload);
                    if(tool==returnTool)PlanPanel(tool);
                    if(tool==propulsionTool)PropulsionDetails(tool,s);
                    if(tool==crewTool)CrewDetails(tool);
                    tool.Update?.Invoke();
                }
                else if(tick)tool.Update?.Invoke();
            }
            int shape=HashCode.Combine(s.StageIndex,s.Motor.Released,s.Recovery.Detached,
                s.Recovery.Phase!=ReturnPhase.None,s.NextEvent,stagingLocked);
            Refresh(instruments,s.Motor.Released?"Орбита и воздух":"Перед стартом",332,new Vector2(418,81),shape);
            Refresh(cameraTool,"Камера",332,H>=1052 && !TipArea?new Vector2(94,193):new Vector2(418,81),(int)shot);
            Vector2 Right(float width,float height,float top)
            {
                float margin=top+height>engineTop-6?390:top+height>firstCommandTop-6?170:20;
                return new Vector2(W-width-margin,top);
            }
            Refresh(energyTool,"Энергия борта",414,Right(414,Payload?.Lamps.Count>0?374:292,220),Payload?.Lamps.Count??0);
            Refresh(returnTool,"План спуска",360,Right(360,362,279),shape);
            Refresh(propulsionTool,"Двигатель",358,Right(358,416,220),shape);
            Refresh(crewTool,"Кабина",356,Right(356,Career==null?729:550,218),shape);
            RefreshPartCard();
            FlightDesk.Display(true,page);
        }
    }
}
