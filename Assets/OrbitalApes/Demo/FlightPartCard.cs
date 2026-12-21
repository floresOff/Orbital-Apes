using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using Label=UnityEngine.UI.Text;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const float CardWidth=354;
        readonly List<PartCard> partCards=new();
        PartCard selectedModule,closeModule;
        RectTransform partMarker;
        bool inspectClose=>closeModule!=null;
        double cardNext;

        // A button belongs to one compiled module on one flight. Focusing a
        // different card must never change the receiver of an existing action.
        sealed class PartCard
        {
            readonly AurelisView view;
            internal readonly ProbeFlight Craft;
            internal readonly OaToolWindow Window;
            internal VehiclePart Part;
            internal int Signature;
            internal bool Dirty=true;
            internal string Notice;
            internal Action Update;
            internal RectTransform Body;
            internal float Y;
            internal Label Headline;
            int build;

            internal PartCard(AurelisView view,VehiclePart item,Vector2 at)
            {
                this.view=view;
                Craft=view.ContactFlight;
                Part=item;
                Window=new OaToolWindow(view.FlightDesk,"Управление модулем",
                    "Модуль "+item.id+" • "+item.Spec.Code,item.Spec.Code+"   "+item.Spec.Name,CardWidth,at);
                Window.Focused=()=>view.selectedModule=this;
                Window.Closed=()=>view.ForgetPart(this);
                Window.Collapsed=ReadFolded;
                Window.PinChanged=pin=>{if(!pin)view.CloseTemporaryPart(this);};
            }

            internal void ReadFolded()
            {
                if(Headline)Window.Summary($"{Part.Spec.Code} №{Part.id}   {Headline.text}");
            }

            internal bool Valid(VehiclePart p)=>Window.Visible && view.CanInspect &&
                Craft==view.ContactFlight && Part==p && view.Attached(p.id)==p;

            internal void Build()
            {
                Dirty=false;
                build++;
                Update=null;
                Headline=null;
                Body=Window.Rebuild();
                Y=70;
            }

            internal void Reading(string caption,Func<string> read,Color? tint=null,bool summary=false)
            {
                view.ui.CaptionAt(Body,caption,18,Y,138,15,Secondary,500);
                var value=view.ui.CaptionAt(Body,"",158,Y,178,16,tint,600,TextAnchor.MiddleRight);
                if(!Headline || summary)Headline=value;
                Update+=()=>value.text=read();
                Y+=26;
            }

            internal void Meter(Func<double> value)
            {
                var meter=view.ui.Meter(Body,18,Y-6,318,4,OaTheme.Focus);
                Update+=()=>meter(value());
                Y+=13;
            }

            internal void Order(bool accepted)
            {
                if(!accepted)Notice=view.Payload?.Message??"Команда недоступна";
            }

            internal void Button(string text,Action action,bool prominent=false,string icon=null,string tip=null,
                float x=14,float width=326,bool stay=false,bool lit=false)
            {
                var owner=Part;
                int source=build;
                void Run()
                {
                    if(source!=build || !Valid(owner))return;
                    Window.Focus();
                    Notice=null;
                    action();
                    Dirty=true;
                }
                view.ui.Button(Body,text,x,Y,width,39,action==null?null:Run,prominent,icon,lit,tip);
                if(!stay)Y+=45;
            }
        }

        void ForgetPart(PartCard card)
        {
            partCards.Remove(card);
            if(closeModule==card)closeModule=null;
            if(selectedModule==card)selectedModule=partCards.Count>0?partCards[^1]:null;
            card.Update=null;
            if(partCards.Count==0 && partMarker)partMarker.gameObject.SetActive(false);
        }

        void CloseTemporaryPart(PartCard keep=null)
        {
            for(int i=partCards.Count-1;i>=0;i--)
            {
                var c=partCards[i];
                if(c!=keep && !c.Window.Pinned)c.Window.Close();
            }
        }

        void ClosePartCard()
        {
            while(partCards.Count>0)partCards[^1].Window.Close();
            if(partMarker)Destroy(partMarker.gameObject);
            partMarker=null;
            selectedModule=closeModule=null;
            pointerHits.Clear();
        }

        void SuspendPartCards()
        {
            if(partCards.Count==0)return;
            if(!LaunchLab || ContactFlight.Wrecked){ClosePartCard();return;}
            CloseTemporaryPart();
            closeModule=null;
        }

        bool SelectModule(VehiclePart item,Vector2 screen)
        {
            if(item==null){CloseTemporaryPart();return false;}
            foreach(var other in partCards)
            {
                if(other.Part.id!=item.id)continue;
                if(other==selectedModule && !other.Window.Pinned)
                {
                    other.Window.Close();
                    return false;
                }
                other.Window.Focus();
                if(other.Window.Folded)other.Window.ToggleFold();
                return true;
            }
            CloseTemporaryPart();
            var point=new Vector2(screen.x,Screen.height-screen.y)/ui.Root.scaleFactor;
            float gap=Mathf.Min(116,W*.057f);
            var home=new Vector2(point.x+gap+CardWidth<W-24?point.x+gap:point.x-CardWidth-gap,point.y-47);
            if(item.kind is K.Cabin or K.LandingLeg)
                home=new Vector2(W-CardWidth-178,OfferReturn?276:Payload!=null?218:164);
            selectedModule=new PartCard(this,item,home);
            partCards.Add(selectedModule);
            if(!partMarker)
            {
                partMarker=ui.Icon(FlightDesk.Layer,"Crosshair",0,0,30,OaTheme.Focus).rectTransform;
                partMarker.SetAsFirstSibling();
            }
            cardNext=0;
            return true;
        }

        void RefreshPartCard()
        {
            if(partCards.Count==0)return;
            if(!CanInspect)
            {
                SuspendPartCards();
                foreach(var c in partCards)c.Window.Root.gameObject.SetActive(false);
                if(partMarker)partMarker.gameObject.SetActive(false);
                return;
            }
            var s=ContactFlight;
            bool tick=Time.unscaledTimeAsDouble>=cardNext;
            if(tick)cardNext=Time.unscaledTimeAsDouble+.1;
            for(int i=partCards.Count-1;i>=0;i--)
            {
                var c=partCards[i];
                var p=Attached(c.Part.id);
                if(s!=c.Craft || p==null || p.kind!=c.Part.kind){c.Window.Close();continue;}
                if(!c.Window.Visible)c.Window.Root.gameObject.SetActive(true);
                if(c.Part!=p){c.Part=p;c.Dirty=true;c.Notice=null;}
                var bay=Payload?.Bus.Bay(p.id);
                int local=HashCode.Combine(bay?.Target,bay?.Moving,bay?.Working,Payload?.Bus.Extended(p.id),
                    Payload?.Bus.Connected(p.id),Payload?.PreferRecorder,Payload?.Broken,c==closeModule);
                int ship=HashCode.Combine(s.Motor.Waiting,s.Orders.Ignition,stagingLocked,s.NextEvent,
                    s.Recovery.Main.Stage,s.Recovery.Drogue.Stage,s.Recovery.Manual,HashCode.Combine(s.Mode,s.Recovery.Request));
                int key=HashCode.Combine(ui.TextBoost,FocusInterface,s.StageIndex,s.Recovery.Detached,local,ship);
                if(p.Spec.Lamp && Payload?.Lamp(p.id) is { } lamp)
                    key=HashCode.Combine(key,lamp.Mode,lamp.Tint,lamp.Low,lamp.Pitch,lamp.Enabled(Payload.Site.SolarElevation));
                int gear=p.kind==K.LandingLeg?s.Stack.Landing.Index(p.id):-1;
                if(gear>=0)
                {
                    var leg=s.Recovery.Support(gear);
                    key=HashCode.Combine(key,leg.Mode,leg.Out,leg.Condition.Failed,s.GearLocked);
                }
                if(p.kind==K.Cabin)
                {
                    key=HashCode.Combine(key,CanUnseal(s),s.GearLocked,hatchOpen);
                    for(int j=0;j<s.Stack.Landing.Parts.Count;j++)key=HashCode.Combine(key,(int)s.Recovery.Support(j).Mode);
                }
                bool rebuild=c.Dirty || c.Signature!=key;
                if(rebuild)
                {
                    c.Signature=key;
                    BuildPartCard(c,p);
                }
                if(rebuild || tick)
                {
                    c.Update?.Invoke();
                    if(c.Window.Folded)c.ReadFolded();
                }
            }
            if(selectedModule==null || !partMarker)return;
            var v=lens.WorldToScreenPoint(PartRoot.TransformPoint(selectedModule.Part.position-PartOrigin));
            partMarker.gameObject.SetActive(!inspectClose && v.z>0 && lens.pixelRect.Contains(v));
            partMarker.anchoredPosition=new Vector2(v.x/ui.Root.scaleFactor-15,
                (v.y-Screen.height)/ui.Root.scaleFactor+15);
        }

        void BuildPartCard(PartCard card,VehiclePart p)
        {
            card.Build();
            var parent=card.Body;
            ui.Icon(parent,p.kind==K.SolarWing && Payload?.Bus.Extended(p.id)==true?OaSymbols.Solar:OaSymbols.Part(p.kind),26,card.Y,19);
            ui.CaptionAt(parent,PartNumber(p),44,card.Y,169,14,Secondary,500);
            ui.CaptionAt(parent,$"{p.Spec.Dry:N1} кг",217,card.Y,119,15,Secondary,600,TextAnchor.MiddleRight);
            card.Y+=27;
            ModuleContent(card,p);
            if(card.Notice!=null)
            {
                ui.CaptionAt(parent,card.Notice,18,card.Y,318,15,Warning,600);
                card.Y+=27;
            }
            bool near=closeModule==card;
            bool wing=near && p.kind==K.SolarWing;
            if(wing)ui.Button(parent,"Ячейки",194,card.Y,93,37,()=>{
                if(card.Valid(p) && closeModule==card)ShowCells();
            },false,null,false,"Один раз повернуть камеру к рабочей стороне панели");
            ui.Button(parent,near?"Весь аппарат":"Приблизить",14,card.Y,wing?174:273,37,()=>{
                if(!card.Valid(p))return;
                card.Window.Focus();
                InspectDistance(card);
            },false,"LocateFixed",near,"Фокус на выбранном модуле. Колесо и ПКМ меняют ракурс");
            ui.Button(parent,"",293,card.Y,47,37,()=>{
                if(card.Valid(p))EditActions(true,0,p.id);
            },false,"LayoutGrid",false,"Настроить группу для этого модуля").name="Назначить в группу";
            card.Window.SetHeight(card.Y+51);
        }

        string PartNumber(VehiclePart item)
        {
            int n=0,number=0;
            foreach(var p in ContactFlight.Stack.Parts)
            {
                if(p.kind!=item.kind || ContactFlight.Recovery.Detached && !ContactFlight.Stack.IsReturned(p))continue;
                n++;
                if(p==item)number=n;
            }
            return n>1?$"Модуль {number} из {n}   ·   №{item.id}":$"Модуль №{item.id}";
        }
    }
}
