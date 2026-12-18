using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using Picture=UnityEngine.UI.Image;

namespace OrbitalApes.Demo
{
    // One retained overlay. Pulling on its title pins it. Selection never
    // rebuilds the flight HUD or toggles the simulation clock.
    internal sealed class CardDrag : MonoBehaviour,IDragHandler
    {
        internal Action<Vector2> Drag;
        public void OnDrag(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left)Drag?.Invoke(e.delta);
        }
    }

    public sealed partial class AurelisView
    {
        const float CardWidth=336;
        RectTransform cardPage,partCard,partMarker;
        Vector2 partAnchor,cardPlace;
        bool cardDirty;
        string cardNotice;
        int cardSignature;
        double cardNext;
        Action cardInfo;
        float cardY;
        Picture cardPin;

        void ClosePartCard()
        {
            if(cardPage){cardPage.gameObject.SetActive(false);Destroy(cardPage.gameObject);}
            cardPage=partCard=partMarker=null;
            partPinned=inspectClose=cardDirty=false;
            cardInfo=null;
            cardPin=null;
            cardNotice=null;
            inspectedPart=null;
            cardPlace=default;
            pointerHits.Clear();
        }

        void LocateCard()
        {
            float h=partCard.sizeDelta.y;
            cardPlace.x=Mathf.Clamp(cardPlace.x,12,W-CardWidth-12);
            cardPlace.y=Mathf.Clamp(cardPlace.y,12,H-h-12);
            partCard.anchoredPosition=new Vector2(cardPlace.x,-cardPlace.y);
        }

        // Expensive layout only on change. Values below update at 10 Hz.
        void RefreshPartCard()
        {
            var p=inspectedPart;
            if(p==null)return;
            if(!CanInspect || Attached(p.id)!=p)
            {
                ClosePartCard();
                return;
            }
            var s=ContactFlight;
            var bay=Payload?.Bus.Bay(p.id);
            var signature=HashCode.Combine(W,H,ui.TextBoost,FocusInterface,s.StageIndex,s.NextEvent,
                HashCode.Combine(bay?.Target,bay?.Moving,bay?.Working,s.Recovery.Detached,s.Motor.Waiting,
                    s.Orders.Ignition,stagingLocked,Payload?.Bus.Extended(p.id)));
            if(cardDirty || signature!=cardSignature || !cardPage)
            {
                cardSignature=signature;
                cardDirty=false;
                BuildPartCard(p);
            }
            if(cardPage.GetSiblingIndex()<page.GetSiblingIndex())cardPage.SetAsLastSibling();
            if(Time.unscaledTimeAsDouble>=cardNext)
            {
                cardNext=Time.unscaledTimeAsDouble+.1;
                cardInfo?.Invoke();
            }
            var v=lens.WorldToScreenPoint(PartRoot.TransformPoint(p.position-PartOrigin));
            partMarker.gameObject.SetActive(!inspectClose && v.z>0 && lens.pixelRect.Contains(v));
            partMarker.anchoredPosition=new Vector2(v.x/ui.Root.scaleFactor-15,
                (v.y-Screen.height)/ui.Root.scaleFactor+15);
        }

        void BuildPartCard(VehiclePart p)
        {
            if(cardPage){cardPage.gameObject.SetActive(false);Destroy(cardPage.gameObject);}
            cardInfo=null;
            cardNext=0;
            cardPage=ui.Layer("Управление модулем");
            partMarker=ui.Icon(cardPage,"Crosshair",0,0,30,OaTheme.Focus).rectTransform;
            partCard=ui.Panel(cardPage,0,0,CardWidth,280,Sheet);
            partCard.name="Модуль "+p.id+" • "+p.Spec.Code;
            ui.CaptionAt(partCard,p.Spec.Code,16,24,37,16,Lavender,700);
            ui.CaptionAt(partCard,p.Spec.Name,54,24,188,18,null,700);
            var drag=ui.Hit(partCard,"Перенести",6,2,232,44,()=>{}).gameObject.AddComponent<CardDrag>();
            drag.Drag=delta=>
            {
                cardPlace+=new Vector2(delta.x,-delta.y)/ui.Root.scaleFactor;
                partPinned=true;
                cardPin.color=OaTheme.Focus;
                LocateCard();
            };
            cardPin=ui.Icon(partCard,"Magnet",263,24,19,partPinned?OaTheme.Focus:Secondary);
            ui.Hit(partCard,"Закрепить",241,2,42,43,()=>
            {
                partPinned=!partPinned;
                cardPin.color=partPinned?OaTheme.Focus:Secondary;
            },null,"Закрепить меню   ·   Можно перетащить за заголовок");
            ui.Tool(partCard,"X",309,24,ClosePartCard,"Закрыть   ·   Esc");
            ui.Rule(partCard,15,48,306);
            cardY=68;
            ui.CaptionAt(partCard,PartNumber(p),18,cardY,169,14,Secondary,500);
            ui.CaptionAt(partCard,$"{p.Spec.Dry:N1} кг",191,cardY,127,15,Secondary,600,TextAnchor.MiddleRight);
            cardY+=27;
            ModuleContent(p);
            if(cardNotice!=null)
            {
                ui.CaptionAt(partCard,cardNotice,18,cardY,300,15,Warning,600);
                cardY+=27;
            }
            bool wing=inspectClose && p.kind==K.SolarWing;
            if(wing)ui.Button(partCard,"Ячейки",206,cardY,116,37,ShowCells,
                false,null,false,"Один раз повернуть камеру к рабочей стороне панели");
            ui.Button(partCard,inspectClose?"Весь аппарат":"Приблизить",14,cardY,wing?184:308,37,InspectDistance,
                false,"LocateFixed",inspectClose,"Фокус на выбранном модуле. Колесо и ПКМ меняют ракурс");
            cardY+=51;
            partCard.sizeDelta=new Vector2(CardWidth,cardY);
            if(cardPlace==default)
            {
                var x=partAnchor.x/ui.Root.scaleFactor;
                var y=(Screen.height-partAnchor.y)/ui.Root.scaleFactor;
                float gap=Mathf.Min(116,W*.057f);
                cardPlace=new Vector2(x+gap+CardWidth<W-24?x+gap:x-CardWidth-gap,y-47);
            }
            LocateCard();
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

        void ReadingRow(string caption,Func<string> read,Color? tint=null)
        {
            ui.CaptionAt(partCard,caption,18,cardY,136,15,Secondary,500);
            var value=ui.CaptionAt(partCard,"",156,cardY,162,16,tint,600,TextAnchor.MiddleRight);
            cardInfo+=()=>value.text=read();
            cardY+=26;
        }

        void DeviceMeter(Func<double> value)
        {
            var meter=ui.Meter(partCard,18,cardY-6,300,4,OaTheme.Focus);
            cardInfo+=()=>meter(value());
            cardY+=13;
        }

        void DeviceButton(string text,Action action,bool prominent=false,string icon=null,string tip=null)
        {
            // Validate against the committed stage again, including when a
            // split occurred between the input event and LateUpdate.
            var owner=inspectedPart;
            void Run()
            {
                if(!CanInspect || owner!=inspectedPart || Attached(owner.id)!=owner)return;
                cardNotice=null;
                action();
                cardDirty=true;
            }
            ui.Button(partCard,text,14,cardY,308,39,action==null?null:Run,prominent,icon,false,tip);
            cardY+=45;
        }
    }
}
