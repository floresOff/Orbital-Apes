using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Image=UnityEngine.UI.Image;
using static OrbitalApes.Demo.OaTheme;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    // One overlay canvas for the open windows. Positions are in the same
    // top-left reference pixels as the rest of OaControls, never raw mouse deltas.
    internal sealed class OaWindowDesk
    {
        internal readonly OaControls Ui;
        internal readonly RectTransform Layer;
        internal Func<Rect,float> Reserved;
        readonly List<OaToolWindow> windows=new();
        float width,height;

        internal OaWindowDesk(OaControls ui,string name)
        {
            Ui=ui;
            Layer=ui.Layer(name);
            // GraphicRaycaster compares sorting order before hierarchy depth.
            // A moved tool must capture the same pixels that it covers.
            var canvas=Layer.GetComponent<Canvas>();
            canvas.overrideSorting=true;
            canvas.sortingOrder=ui.Root.sortingOrder+1;
            width=ui.Width;height=ui.Height;
        }

        internal void Display(bool show,RectTransform page)
        {
            show&=windows.Count>0;
            if(show!=Layer.gameObject.activeSelf)Layer.gameObject.SetActive(show);
            if(!show)return;
            if(page && page.GetSiblingIndex()>Layer.GetSiblingIndex())Layer.SetAsLastSibling();
            if(Mathf.Approximately(width,Ui.Width) && Mathf.Approximately(height,Ui.Height))return;
            var old=new Vector2(width,height);
            width=Ui.Width;height=Ui.Height;
            Layer.sizeDelta=new Vector2(width,height);
            foreach(var item in windows)item.Resize(old,Layer.sizeDelta);
        }

        internal void Register(OaToolWindow item)=>windows.Add(item);
        internal void Forget(OaToolWindow item)=>windows.Remove(item);

        internal void Focus(OaToolWindow item)
        {
            if(windows.Count==0 || !item.Visible)return;
            if(windows[^1]!=item && windows.Remove(item))
            {
                windows.Add(item);
                item.Root.SetAsLastSibling();
            }
            item.Focused?.Invoke();
        }

        // Test the windows in draw order, including empty areas of the backing
        // plate. A press on a nested button won't bubble up past its Selectable.
        internal bool RaiseAt(Vector2 screen)
        {
            if(!Layer.gameObject.activeInHierarchy)return false;
            for(int i=windows.Count-1;i>=0;i--)
                if(windows[i].Contains(screen)){Focus(windows[i]);return true;}
            return false;
        }

        internal bool DismissTransient()
        {
            if(!Layer.gameObject.activeInHierarchy)return false;
            for(int i=windows.Count-1;i>=0;i--)
            {
                var item=windows[i];
                if(!item.Visible || item.Pinned)continue;
                item.Close();
                return true;
            }
            return false;
        }

        internal void Dispose()
        {
            windows.Clear();
            if(!Layer)return;
            Layer.gameObject.SetActive(false);
            Object.Destroy(Layer.gameObject);
        }

        internal Vector2 Fit(Vector2 at,Vector2 size)=>new(
            Mathf.Clamp(at.x,12,Mathf.Max(12,width-size.x-12)),
            Mathf.Clamp(at.y,12,Mathf.Max(12,height-size.y-12)));

        // Search on open only. Keep the vehicle and its controls clear by
        // default. Manual moves are bounded solely by the edge of the canvas.
        internal Vector2 Place(OaToolWindow item,Vector2 home,Vector2 size)
        {
            float best=float.PositiveInfinity;
            Vector2 result=default;
            void Try(float x,float y)
            {
                var candidate=Fit(new Vector2(x,y),size);
                float score=Vector2.Distance(candidate,home);
                var rect=new Rect(candidate,size);
                foreach(var other in windows)
                {
                    if(other==item || !other.Visible)continue;
                    var box=other.Bounds;
                    if(!rect.Overlaps(box))continue;
                    float dx=Mathf.Min(rect.xMax,box.xMax)-Mathf.Max(rect.xMin,box.xMin);
                    float dy=Mathf.Min(rect.yMax,box.yMax)-Mathf.Max(rect.yMin,box.yMin);
                    score+=4000+dx*dy;
                }
                score+=Reserved?.Invoke(rect)??0;
                if(score>=best)return;
                result=candidate;best=score;
            }
            Try(home.x,home.y);
            if(best<1)return result;
            Try(width-home.x-size.x,home.y);
            Try(32,168);Try(width-size.x-32,168);
            Try(width*.5f+96,128);Try(width*.5f-size.x-96,128);
            foreach(var other in windows)
            {
                if(other==item || !other.Visible)continue;
                var b=other.Bounds;
                Try(b.xMax+10,b.y);Try(b.x-size.x-10,b.y);
                Try(b.x,b.yMax+10);Try(b.x,b.y-size.y-10);
            }
            return result;
        }
    }

    internal sealed class OaWindowGrip : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal OaToolWindow Owner;
        Vector2 offset;
        bool active;
        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            e.eligibleForClick=false;
            Owner.Focus();
            // The local origin of the full-screen desk is its upper left.
            offset=Owner.Bounds.position-Pointer(e.pressPosition,e);
            active=true;
        }
        Vector2 Pointer(Vector2 position,PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Owner.Desk.Layer,position,e.pressEventCamera,out var pos);
            return new Vector2(pos.x,-pos.y);
        }
        public void OnDrag(PointerEventData e)
        {
            if(active && e.button==PointerEventData.InputButton.Left)
                Owner.Move(Pointer(e.position,e)+offset);
        }
        public void OnEndDrag(PointerEventData e)=>active=false;
        void OnDisable()=>active=false;
    }

    // The title and drag capture live longer than any particular readout.
    // Replacing a stage or changing a deployment command only rebuilds the body.
    internal sealed class OaToolWindow
    {
        internal readonly OaWindowDesk Desk;
        internal readonly RectTransform Root,Panel;
        internal RectTransform Content {get;private set;}
        internal bool Pinned {get;private set;}
        internal bool Folded {get;private set;}
        internal bool Visible=>Root && Root.gameObject.activeSelf;
        internal Action Closed,Focused,Collapsed;
        internal Action<bool> PinChanged;
        internal Rect Bounds=>new(at,Panel.sizeDelta);
        internal bool Contains(Vector2 screen)=>Visible && RectTransformUtility.RectangleContainsScreenPoint(Panel,screen);
        internal const float Bar=50;
        readonly float width;
        readonly Vector2 home;
        Vector2 at;
        float expanded;
        bool placed,closed;
        string title;
        string reading;
        Image pin,stripe,fold;
        UnityEngine.UI.Text caption;

        internal OaToolWindow(OaWindowDesk desk,string group,string name,string heading,float width,Vector2 home)
        {
            Desk=desk;this.width=width;this.home=home;title=heading;
            Root=OaControls.Node(desk.Layer,group,0,0,width,Bar);
            Panel=desk.Ui.Panel(Root,0,0,width,Bar);
            Panel.name=name;
            BuildHeader();
            Desk.Register(this);
        }

        void BuildHeader()
        {
            var ui=Desk.Ui;
            stripe=ui.Image(Panel,null,0,10,3,Bar-20,Line);
            ui.Icon(Panel,"GripVertical",16,25,18,Secondary);
            caption=ui.CaptionAt(Panel,title,32,25,width-174,17,null,700);
            var grab=ui.Hit(Panel,"Перенести",4,2,width-142,46,Focus,
                help:"Тяни за заголовок, чтобы переместить окно");
            grab.gameObject.AddComponent<OaWindowGrip>().Owner=this;
            fold=ui.Icon(Panel,"ChevronDown",width-116,25,18,Secondary);
            fold.rectTransform.pivot=Vector2.one*.5f;
            fold.rectTransform.anchoredPosition=new Vector2(width-116,-25);
            ui.Hit(Panel,"Свернуть",width-137,3,42,44,ToggleFold,
                liveHelp:()=>Folded?"Развернуть подробности":"Оставить только показание");
            pin=ui.Icon(Panel,"Pin",width-73,25,20,Secondary);
            ui.Hit(Panel,"Закрепить",width-94,3,42,44,()=>SetPin(!Pinned),
                liveHelp:()=>Pinned?"Открепить окно":"Оставить окно при выборе другого прибора");
            ui.Tool(Panel,"X",width-27,25,Close,"Закрыть окно");
            RefreshHeader();
        }

        internal void Focus()=>Desk.Focus(this);

        internal void SetPin(bool value)
        {
            if(closed || value==Pinned)return;
            Focus();
            Pinned=value;
            RefreshHeader();
            PinChanged?.Invoke(value);
        }

        internal void ToggleFold()
        {
            if(closed)return;
            Focus();
            Folded=!Folded;
            Content.gameObject.SetActive(!Folded);
            // Supply a reading in the click itself, even between telemetry ticks.
            if(Folded)Collapsed?.Invoke();
            ApplyBounds();
            RefreshHeader();
        }

        void RefreshHeader()
        {
            pin.sprite=Desk.Ui.Kit.Art(Pinned?"Icons/PinOff":"Icons/Pin");
            pin.color=Pinned?OaTheme.Focus:Secondary;
            stripe.color=Pinned?OaTheme.Focus:Line;
            caption.text=Folded && !string.IsNullOrEmpty(reading)?reading:title;
            fold.rectTransform.localRotation=Folded?Quaternion.Euler(0,0,90):Quaternion.identity;
        }

        internal void Summary(string value)
        {
            if(reading==value)return;
            reading=value;
            if(Folded)RefreshHeader();
        }

        internal RectTransform Rebuild(string heading=null)
        {
            if(heading!=null)title=heading;
            caption.fontSize=caption.resizeTextMaxSize=17+Desk.Ui.TextBoost;
            RefreshHeader();
            if(Content)
            {
                Content.gameObject.SetActive(false);
                Object.Destroy(Content.gameObject);
            }
            Content=OaControls.Node(Panel,"Показания",0,0,width,Bar);
            Content.gameObject.SetActive(!Folded);
            Desk.Ui.Rule(Content,13,Bar,width-26);
            return Content;
        }

        internal void SetHeight(float h)
        {
            expanded=Mathf.Max(h,Bar);
            Content.sizeDelta=new Vector2(width,expanded);
            if(!placed)
            {
                at=Desk.Place(this,home,Content.sizeDelta);
                placed=true;
            }
            ApplyBounds();
        }

        void ApplyBounds()
        {
            Root.sizeDelta=Panel.sizeDelta=new Vector2(width,Folded?Bar:expanded);
            Move(at);
        }

        internal void Resize(Vector2 old,Vector2 next)
        {
            Vector2 size=Panel.sizeDelta;
            float Shift(float x,float w,float before,float after)=>12+
                Mathf.InverseLerp(12,before-w-12,x)*Mathf.Max(0,after-w-24);
            Move(new Vector2(Shift(at.x,size.x,old.x,next.x),Shift(at.y,size.y,old.y,next.y)));
        }

        internal void Move(Vector2 pos)
        {
            at=Desk.Fit(pos,Panel.sizeDelta);
            Root.anchoredPosition=new Vector2(at.x,-at.y);
        }

        internal void Close()
        {
            if(closed)return;
            closed=true;
            Desk.Forget(this);
            if(Root)
            {
                Root.gameObject.SetActive(false);
                Object.Destroy(Root.gameObject);
            }
            Closed?.Invoke();
            Closed=Focused=Collapsed=null;
            PinChanged=null;
        }
    }
}
