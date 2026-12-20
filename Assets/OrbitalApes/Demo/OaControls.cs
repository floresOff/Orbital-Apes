using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem.UI;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;
using Picture=UnityEngine.UI.Image;
using ActionButton=UnityEngine.UI.Button;

namespace OrbitalApes.Demo
{
    // Layouts.json uses top-left pixels. Each screen owns a retained, individually batched canvas.
    internal sealed class OaControls
    {
        internal readonly OaKit Kit=OaKit.Shared;
        internal readonly Canvas Root;
        internal Action Feedback;
        internal readonly RectTransform Frame;
        internal float Width,Height;
        internal bool Motion=true,Tips=true,Quiet,Instruments;
        internal int TextBoost;
        internal readonly GameObject Events;
        RectTransform tooltip;
        Label hint;
        public OaControls()
        {
            var root=new GameObject("Orbital Apes UI",typeof(RectTransform),typeof(Canvas));
            Root=root.GetComponent<Canvas>();
            Root.renderMode=RenderMode.ScreenSpaceOverlay;
            Root.sortingOrder=10;
            Frame=(RectTransform)root.transform;
            if(!EventSystem.current)
            {
                Events=new GameObject("UI Input",typeof(EventSystem),typeof(InputSystemUIInputModule));
                Events.transform.SetParent(Frame,false);
            }
        }

        public void Resize(float preference)
        {
            Root.scaleFactor=Scale(Screen.width,Screen.height,preference);
            Width=Screen.width/Root.scaleFactor;
            Height=Screen.height/Root.scaleFactor;
        }

        public static RectTransform Node(Transform parent,string title,float x,float y,float w,float h)
        {
            var go=new GameObject(title,typeof(RectTransform)){layer=5};
            var rt=(RectTransform)go.transform;
            rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.up;
            rt.sizeDelta=new Vector2(w,h);
            rt.anchoredPosition=new Vector2(x,-y);
            return rt;
        }

        public RectTransform Layer(string name)
        {
            var node=Node(Frame,name,0,0,Width,Height);
            node.gameObject.AddComponent<Canvas>();
            node.gameObject.AddComponent<GraphicRaycaster>();
            node.gameObject.AddComponent<CanvasGroup>();
            return node;
        }

        public Picture Image(Transform parent,string key,float x,float y,float w,float h,Color? tint=null)
        {
            var node=Node(parent,key??"Fill",x,y,w,h).gameObject;
            bool framed=Instruments && key!=null && (key.StartsWith("Panels/",StringComparison.Ordinal) ||
                key==Primary || key==Active || key==SecondaryButton || key==Cell);
            Picture pic;
            if(framed)
            {
                var face=node.AddComponent<OaInstrumentFace>();
                face.Style=key==Primary?OaInstrumentFace.Finish.Command:
                    key==Active?OaInstrumentFace.Finish.Chosen:
                    key==SecondaryButton || key==Cell?OaInstrumentFace.Finish.Key:OaInstrumentFace.Finish.Case;
                pic=face;
            }
            else pic=node.AddComponent<Picture>();
            pic.raycastTarget=false;
            if(!framed && key!=null)
            {
                pic.sprite=Kit.Art(key);
                if(pic.sprite.border.sqrMagnitude>0) pic.type=Picture.Type.Sliced;
            }
            pic.color=tint??Color.white;
            return pic;
        }

        public RectTransform Panel(Transform parent,float x,float y,float w,float h,string art=Sheet)
        {
            var pic=Image(parent,art,x,y,w,h);
            pic.raycastTarget=true;
            return pic.rectTransform;
        }

        public void Rule(Transform p,float x,float y,float width)=>Image(p,null,x,y,width,1,Line);
        public Label CaptionAt(Transform p,string value,float x,float y,float w,int size=16,Color? color=null,
            int weight=600,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            int fontSize=size+(size<=24?TextBoost:0);
            float h=fontSize*1.65f;
            var t=Node(p,"Label",x,y-h*.5f,w,h).gameObject.AddComponent<Label>();
            // Preserve the hierarchy of headings, selected rows, primary actions and warning text.
            bool secondary=Quiet && weight==600 && (color==Secondary || color==Lavender);
            t.font=Kit.Face(secondary?500:weight);
            t.fontSize=fontSize;
            t.color=color??OaTheme.Text;
            t.supportRichText=false;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;
            t.verticalOverflow=VerticalWrapMode.Truncate;
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=Math.Min(fontSize,Math.Max(12,fontSize*2/3));
            t.resizeTextMaxSize=fontSize;
            t.alignment=anchor;
            t.raycastTarget=false;
            t.text=value;
            return t;
        }

        public Label Value(Transform p,string key,float y,float w=340)
        {
            CaptionAt(p,key,21,y,w*.43f,15,Secondary,500);
            return CaptionAt(p,"",w*.49f,y,w*.51f-21,16,null,700,TextAnchor.MiddleRight);
        }

        public Picture Icon(Transform p,string key,float x,float y,float size=22,Color? color=null)=>
            Image(p,key.Contains("/")?key:"Icons/Common/"+key,x-size*.5f,y-size*.5f,size,size,color??Lavender);

        public void Photo(Transform p,string id,float x,float y,float size)
        {
            var pic=Node(p,id,x,y,size,size).gameObject.AddComponent<OaDisc>();
            pic.texture=Kit.Body(id);
            pic.crop=id=="kronos"?1:id=="aurelis"?.73f:.81f;
            pic.raycastTarget=false;
        }

        public ActionButton Hit(Transform p,string label,float x,float y,float w,float h,Action action,
            string background=null,string help=null,Func<string> liveHelp=null)
        {
            var skin=Image(p,background,x,y,w,h,background==null?Color.clear:Color.white);
            skin.name=label;
            skin.raycastTarget=true;
            var b=skin.gameObject.AddComponent<ActionButton>();
            b.targetGraphic=skin;
            if(background==null)
            {
                skin.color=Color.white;
                var colors=b.colors;
                colors.normalColor=colors.disabledColor=Color.clear;
                colors.selectedColor=colors.highlightedColor=new Color(Accent.r,Accent.g,Accent.b,.19f);
                colors.pressedColor=new Color(Accent.r,Accent.g,Accent.b,.36f);
                colors.fadeDuration=Motion?.09f:0;
                b.colors=colors;
                skin.CrossFadeColor(Color.clear,0,true,true);
            }
            else
            {
                var colors=b.colors;
                colors.highlightedColor=colors.selectedColor=new Color(.91f,.93f,1);
                colors.pressedColor=Lavender;
                colors.fadeDuration=Motion?.1f:0;
                b.colors=colors;
            }
            if(action==null) b.interactable=false;
            else b.onClick.AddListener(()=>{HideTip();Feedback?.Invoke();action();});
            if(help!=null || liveHelp!=null)
            {
                var hover=skin.gameObject.AddComponent<OaHint>();
                hover.show=()=>{
                    if(!Tips)return;
                    tipSource=skin.rectTransform;
                    tipText=liveHelp?.Invoke()??help;
                    tipAt=Time.unscaledTimeAsDouble+.42;
                };
                hover.hide=HideTip;
            }
            return b;
        }

        public ActionButton Button(Transform p,string title,float x,float y,float w,float h,Action action,
            bool primary=false,string icon=null,bool selected=false,string tip=null)
        {
            string key=primary?Primary:selected?Active:SecondaryButton;
            var b=Hit(p,title,x,y,w,h,action,key,tip);
            bool low=Quiet && !selected && !primary;
            Color fg=action==null?Disabled:primary?Ink:OaTheme.Text;
            if(icon!=null) Icon(b.transform,icon,25,h/2,20,primary?Ink:low?Secondary:Lavender);
            float inset=icon==null?8:42;
            CaptionAt(b.transform,title,inset,h/2,w-inset-8,primary?18:16,fg,low?600:700,TextAnchor.MiddleCenter);
            return b;
        }

        public void Tool(Transform p,string key,float x,float y,Action action,string tip)
        {
            Icon(p,key,x,y,23,Quiet?Secondary:OaTheme.Text);
            Hit(p,key,x-24,y-23,48,46,action,null,tip);
        }

        public Action<double> Meter(Transform parent,float x,float y,float width,float height,Color tint,
            Func<double,Color> color=null)
        {
            Image(parent,null,x,y,width,height,Line);
            var bar=Image(parent,null,x,y,width,height,tint);
            var fill=bar.rectTransform;
            return fraction=>{
                fill.sizeDelta=new Vector2(width*Mathf.Clamp01((float)fraction),height);
                if(color!=null)bar.color=color(fraction);
            };
        }

        public void Check(Transform parent,string title,float x,float y,bool value,Action toggle)
        {
            Image(parent,Cell,x,y,34,34);
            if(value) Icon(parent,"Check",x+17,y+17);
            CaptionAt(parent,title,x+48,y+17,312);
            Hit(parent,title,x,y-4,350,42,toggle);
        }

        public void Switch(Transform p,string title,float y,float width,bool value,Action toggle)
        {
            CaptionAt(p,title,22,y,width-110);
            Image(p,value?"Controls/Switch-On":"Controls/Switch-Off",width-73,y-14,50,28);
            Hit(p,title,12,y-21,width-24,42,toggle);
        }

        public void Slider(Transform p,string title,float y,float min,float max,float current,Action<float> apply)
        {
            CaptionAt(p,title,26,y,235);
            var slider=Range(p,title,286,y,290,min,max,current);
            var value=CaptionAt(p,current.ToString("0.00"),594,y,68,16,Lavender,700,TextAnchor.MiddleRight);
            slider.onValueChanged.AddListener(v=>{value.text=v.ToString("0.00");apply(v);});
        }

        public UnityEngine.UI.Slider Range(Transform p,string title,float x,float y,float width,
            float min,float max,float current,bool drawLine=true)
        {
            var track=Node(p,title,x,y-17,width,34);
            var back=Image(track,null,0,0,width,34,Color.clear);
            if(drawLine)Image(track,null,0,14,width,6,Line);
            back.raycastTarget=true;
            var handle=Image(track,"Controls/Active-50x28-r14",0,3,23,28);
            handle.rectTransform.pivot=new Vector2(.5f,.5f);
            handle.rectTransform.anchoredPosition=Vector2.zero;
            handle.raycastTarget=true;
            var slider=track.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.minValue=min;slider.maxValue=max;
            slider.handleRect=handle.rectTransform;
            // Slider stretches the handle vertically across the track.
            handle.rectTransform.sizeDelta=new Vector2(23,-8);
            slider.targetGraphic=handle;
            slider.SetValueWithoutNotify(current);
            return slider;
        }

        public InputField Field(Transform p,string value,float x,float y,float w,bool numeric)
        {
            var area=Image(p,Cell,x,y,w,42);
            area.raycastTarget=true;
            var field=area.gameObject.AddComponent<InputField>();
            field.targetGraphic=area;
            field.textComponent=CaptionAt(area.transform,"",14,21,w-28);
            field.textComponent.resizeTextForBestFit=false;
            field.contentType=numeric?InputField.ContentType.DecimalNumber:InputField.ContentType.Standard;
            field.text=value;
            return field;
        }

        public RectTransform Scroll(Transform p,float x,float y,float w,float h,float contentHeight)
        {
            var surface=Panel(p,x,y,w,h);
            var scroll=surface.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal=false;scroll.scrollSensitivity=32;
            scroll.viewport=Node(surface,"Viewport",5,6,w-10,h-12);
            scroll.viewport.gameObject.AddComponent<RectMask2D>();
            scroll.content=Node(scroll.viewport,"Rows",0,0,w-10,contentHeight);
            scroll.movementType=ScrollRect.MovementType.Clamped;
            return scroll.content;
        }

        // Keep a generous pointer area around the thin rail. As a child of the
        // ScrollRect it also forwards wheel events to the same viewport.
        public void ScrollGrip(ScrollRect list,float x,float y,float h)
        {
            var track=Image(list.transform,null,x,y,18,h,Color.clear);
            track.name="Прокрутка";
            track.raycastTarget=true;
            var grip=Node(track.transform,"Ползунок",0,0,0,0);
            var rail=Image(grip,null,7,0,4,0,Secondary);
            rail.rectTransform.anchorMin=Vector2.zero;
            var bar=track.gameObject.AddComponent<Scrollbar>();
            bar.direction=Scrollbar.Direction.BottomToTop;
            bar.handleRect=grip;
            bar.targetGraphic=rail;
            bar.navigation=new Navigation {mode=Navigation.Mode.None};
            var colors=bar.colors;
            colors.normalColor=new Color(1,1,1,.48f);
            colors.fadeDuration=Motion?.09f:0;
            bar.colors=colors;
            list.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            list.verticalScrollbar=bar;
        }

        // One timer for the entire interface. Crossing a bank of instruments
        // should not flash a succession of hints across the player's view.
        // A stack of controls can reserve the column beside it for hints.
        public RectTransform HintRail;
        RectTransform tipSource;
        string tipText;
        double tipAt;
        public void HideTip()
        {
            tipSource=null;
            tipText=null;
            if(tooltip)tooltip.gameObject.SetActive(false);
        }

        internal void RefreshTip()
        {
            if(tipText==null)return;
            if(!Tips || !tipSource || !tipSource.gameObject.activeInHierarchy){HideTip();return;}
            if(Time.unscaledTimeAsDouble<tipAt || tooltip && tooltip.gameObject.activeSelf)return;
            ShowTip(tipSource,tipText);
        }
        void ShowTip(RectTransform button,string value)
        {
            if(!Tips) return;
            if(!tooltip)
            {
                tooltip=Panel(Frame,0,0,310,48,Strip);
                tooltip.GetComponent<Picture>().raycastTarget=false;
                hint=CaptionAt(tooltip,"",10,24,290,16,null,600,TextAnchor.MiddleCenter);
            }
            hint.text=value;
            float w=Mathf.Clamp(Mathf.Ceil(hint.preferredWidth)+36,184,Mathf.Min(492,Width-16));
            var label=hint.rectTransform;
            label.sizeDelta=new Vector2(w-28,48);
            float h=Mathf.Clamp(Mathf.Ceil(hint.preferredHeight)+16,42,128);
            tooltip.sizeDelta=new Vector2(w,h);
            // Node uses a top-left pivot. Anchor the label to the inner top edge.
            label.sizeDelta=new Vector2(w-28,h-16);
            label.anchoredPosition=new Vector2(14,-8);
            var pt=button.TransformPoint(button.rect.center)/Root.scaleFactor;
            float margin=button.rect.height*.5f+8;
            float y=pt.y>h+margin+8?pt.y-margin:pt.y+margin+h;
            float x=pt.x-w/2;
            if(HintRail && button.IsChildOf(HintRail))
            {
                float edge=HintRail.TransformPoint(new Vector3(HintRail.rect.xMin,0,0)).x/Root.scaleFactor;
                if(edge>w+24){x=edge-w-14;y=pt.y+h/2;}
            }
            tooltip.anchoredPosition=new Vector2(Mathf.Clamp(x,8,Width-w-8),Mathf.Clamp(y,h+8,Height-8)-Height);
            tooltip.SetAsLastSibling();
            tooltip.gameObject.SetActive(true);
        }
    }

    internal sealed class OaHint : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler
    {
        public Action show,hide;
        public void OnPointerEnter(PointerEventData e)=>show();
        public void OnPointerExit(PointerEventData e)=>hide();
    }

    // Circular crop of a real photograph, no geometry or masking on the 3D map.
    internal sealed class OaDisc : RawImage
    {
        internal float crop;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=rectTransform.rect;
            mesh.AddVert(rect.center,color,new Vector2(.5f,.5f));
            for(int i=0;i<48;i++)
            {
                float a=i*Mathf.PI/24;
                var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.5f;
                mesh.AddVert(rect.center+Vector2.Scale(rect.size,d),color,d*crop+new Vector2(.5f,.5f));
                mesh.AddTriangle(0,i+1,(i+1)%48+1);
            }
        }
    }
}
