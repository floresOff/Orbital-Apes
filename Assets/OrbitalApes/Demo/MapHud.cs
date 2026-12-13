using System;
using Unity.Mathematics;
using UnityEngine;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum Popup { None, Menu, Info, Objects, Options, Clock }
        Popup popup;
        readonly struct Pin
        {
            public readonly Vector2 Pixel;
            public readonly float Radius;
            public readonly double Depth;
            public Pin(Vector2 pixel,float radius,double depth)
            { Pixel=pixel; Radius=radius; Depth=depth; }
        }
        Pin[] pins;
        Rect[] names;
        float uiHeight=>Screen.height/UiScale;
        public double MarkerUs { get; private set; }
        public void ClosePopups()
        {
            popup=Popup.None;
            GUIFocusReset=true;
            editing=false;
        }
        public void ShowInfo() { popup=Popup.Info; elements=false; }
        void OpenMenu()=>popup=Popup.Menu;
        void Toggle(Popup next)
        {
            bool close=popup==next;
            ClosePopups();
            if (!close) popup=next;
        }

        // Hide labels behind physical discs. All tests are in the same inertial snapshot.
        bool Hidden(int index,double3 ray,double d)
        {
            for(int j=0;j<Catalogue.Count;j++)
            {
                if (index==j) continue;
                var v=Snapshot[j].Position-Eye.Global;
                double z=math.dot(v,ray);
                if (z>0 && z<d && math.lengthsq(v-z*ray)<Catalogue[j].Radius*Catalogue[j].Radius)
                    return true;
            }
            return false;
        }
        void ProjectPins()
        {
            long t=Watch.GetTimestamp();
            if (pins==null) { pins=new Pin[Catalogue.Count]; names=new Rect[pins.Length]; }
            var inverse=Quaternion.Inverse(transform.rotation);
            float f=Screen.height*.5f/Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
            for (int i=0;i<pins.Length;i++)
            {
                pins[i]=default;
                if (!FarVisible(i) && !(i==earth && Near)) continue;
                var delta=Snapshot[i].Position-Eye.Global;
                var local=inverse*Float(delta*RenderScale);
                if (local.z<lens.nearClipPlane) continue;
                Vector2 pos=new Vector2(Screen.width,Screen.height)*.5f+(Vector2)local*(f/local.z);
                double distance=math.length(delta);
                float r=(float)(Catalogue[i].Radius*RenderScale);
                float radius=r*f/Mathf.Sqrt(Mathf.Max(.000001f,local.z*local.z-r*r));
                if (pos.x< -radius || pos.x>Screen.width+radius || pos.y< -radius ||
                    pos.y>Screen.height+radius || Hidden(i,delta/distance,distance)) continue;
                pins[i]=new Pin(pos,radius,distance);
            }
            MarkerUs=(Watch.GetTimestamp()-t)*1e6/Watch.Frequency;
        }
        public int HitBody(Vector2 position)
        {
            if (!IsMap || !Chart.Shows(ChartLayers.Bodies) || pins==null) return -1;
            int hit=-1;
            float best=float.MaxValue;
            double front=double.MaxValue;
            for (int i=0;i<pins.Length;i++)
            {
                var p=pins[i];
                if (p.Depth<=0) continue;
                float d=Vector2.Distance(p.Pixel,position);
                if (d<=p.Radius && p.Depth<front) { hit=i; front=p.Depth; }
                else if (front==double.MaxValue && d<12*UiScale && d<best) { best=d; hit=i; }
            }
            return hit;
        }
        void Box(Rect r,Color color,float radius=8)
        {
            if (Event.current.type==EventType.Repaint)
                GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius);
        }
        bool Chip(float x,float y,float w,string title,bool active=false,float h=31)
        {
            var r=new Rect(x,y,w,h);
            bool hover=r.Contains(Event.current.mousePosition);
            Box(r,active ? new Color(.10f,.26f,.31f,.96f) : hover?Edge:new Color(.055f,.1f,.145f,.91f),6);
            Text(x,y+(h-24)*.5f,w,title,14,active?Mint:White,active,TextAnchor.MiddleCenter);
            if (!GUI.Button(r,GUIContent.none,GUIStyle.none)) return false;
            StopRoute();
            return true;
        }

        bool ChartArea(Vector2 p)
        {
            if (p.y<95 && (p.x<280 || p.x>width-342)) return false;
            return popup switch
            {
                Popup.Clock=>p.y<uiHeight-82,
                Popup.Menu=>p.x<width-242 || p.y>317,
                Popup.Options=>p.x<width-312 || p.y>466,
                Popup.Info=>p.x<width-318 || p.y>687,
                Popup.Objects=>p.x<width-258 || p.y>654,
                _=>true
            };
        }

        void DrawPins()
        {
            if (pins==null || !Chart.Shows(ChartLayers.Bodies)) return;
            var e=Event.current;
            var mouse=e.mousePosition;
            int hover=HitBody(new Vector2(mouse.x,uiHeight-mouse.y)*UiScale);
            Array.Clear(names,0,names.Length);
            for(int k=-1;k<pins.Length;k++)
            {
                if (k==Selected) continue;
                int i=k<0 ? Selected : k;
                var pin=pins[i];
                if (pin.Depth<=0) continue;
                var p=new Vector2(pin.Pixel.x,Screen.height-pin.Pixel.y)/UiScale;
                float r=pin.Radius/UiScale;
                bool lit=i==Selected || i==hover;
                if (r<6)
                {
                    float d=i==0 ? 5 : lit ? 4 : 3;
                    Box(new Rect(p.x-d-1,p.y-d-1,2*d+2,2*d+2),Panel,d+1);
                    Box(new Rect(p.x-d,p.y-d,2*d,2*d),hues[i],d);
                }
                if (lit && r<22)
                {
                    float w=Mathf.Max(9,r+4);
                    if (e.type==EventType.Repaint) GUI.DrawTexture(new Rect(p.x-w,p.y-w,2*w,2*w),Texture2D.whiteTexture,
                        ScaleMode.StretchToFill,true,0,Mint,1.3f,w);
                }
                if (r<9 && Chart.Shows(ChartLayers.Motion) && i>0 && lit)
                {
                    Vector3 v=Quaternion.Inverse(transform.rotation)*Float(Snapshot[i].Relative.Velocity);
                    var dir=new Vector2(v.x,-v.y).normalized;
                    for(int j=0;j<3;j++)
                    {
                        var pt=p+dir*(14+4*j);
                        Box(new Rect(pt.x-1,pt.y-1,2,2),Mint,1);
                    }
                }
                if (i!=hover && (!Chart.Shows(ChartLayers.Labels) || r>65 || (i!=Selected && Chart.Range>InnerLimit*5 && i>0 && Catalogue[i].Orbit.A<InnerLimit))) continue;
                float size=Catalogue[i].Name.Length*9+10;
                Rect title=new Rect(p.x+Mathf.Max(13,r+6),p.y-12,size,24);
                if (title.xMax>width-10) title.x=p.x-size-Mathf.Max(13,r+6);
                if (title.x<0 || title.y<0 || title.yMax>uiHeight || !ChartArea(title.center)) continue;
                bool overlap=false;
                for(int j=0;j<names.Length;j++)
                    if (names[j].width>0 && title.Overlaps(names[j])) overlap=true;
                if (overlap && i!=hover) continue;
                names[i]=title;
                if (title.Contains(mouse)) hover=i;
                if (hover==i) Box(title,Panel);
                Text(title.x+3,title.y,title.width,Catalogue[i].Name,14,lit?Mint:Dim,lit);
            }
            if (e.type!=EventType.MouseDown || e.button!=0 || !ChartArea(mouse)) return;
            if (hover<0) ClosePopups();
            else if (e.clickCount>=2) Approach(hover,hover==0 && Chart.Target!=0);
            else SelectBody(hover);
            e.Use();
        }

        void Presets(float x,float y)
        {
            if (Chip(x,y,126,"Игровые",!Units.Kilograms)) Units.Scientific(false);
            if (Chip(x+132,y,130,"Научные",Units.Kilograms)) Units.Scientific(true);
        }

        long lastSecond=long.MinValue;
        double lastRate=double.NaN, lastStep;
        string timeLabel, rateLabel, scaleLabel;
        bool lastLocal;
        DistanceUnit scaleUnit;
        void DrawMap()
        {
            var e=Event.current;
            if (e.type!=EventType.Repaint && !e.isMouse && popup!=Popup.Clock) return;
            DrawPins();
            long seconds=Snapshot.Instant.Seconds;
            if (timeLabel==null || seconds!=lastSecond)
            {
                lastSecond=seconds;
                long time=(seconds%43200+43200)%43200;
                long day=(long)Math.Floor(seconds/43200m)+1;
                timeLabel=$"AE0    /    День {day}     {time/3600:00}:{time/60%60:00}:{time%60:00}";
            }
            if (lastRate!=Clock.Rate)
            {
                lastRate=Clock.Rate;
                rateLabel=$"{lastRate:N0}×";
            }
            Box(new Rect(16,16,232,72),new Color(.024f,.052f,.085f,.86f));
            if (Chip(22,21,220,timeLabel,false,26)) Toggle(Popup.Clock);
            if (Chip(22,52,61,Clock.Paused?"Пуск":"Пауза",Clock.Paused,30)) Clock.Toggle();
            if (Chip(87,52,30,"−",false,30)) Clock.Step(-1);
            if (Chip(121,52,87,rateLabel,true,30)) Clock.Reverse();
            if (Chip(212,52,30,"+",false,30)) Clock.Step(1);
            if (Chip(width-321,16,114,"Вся система")) Approach(0,true);
            if (Chip(width-201,16,72,"Тела",popup==Popup.Objects)) Toggle(Popup.Objects);
            if (Chip(width-123,16,107,"Настройки",popup==Popup.Options)) Toggle(Popup.Options);
            Text(22,uiHeight-69,248,Catalogue[Chart.Target].Name,20,White,true);
            Text(22,uiHeight-42,590,"ПКМ   обзор     /     колесо   зум     /     двойной клик   фокус     /     M   выход",13,Dim);
            float x=width-236;
            if (e.type==EventType.Repaint)
            {
                double span=Chart.Range*.89045737*140/uiHeight;
                double pow=Math.Pow(10,Math.Floor(Math.Log10(span)));
                double step=(span/pow>=5?5:span/pow>=2?2:1)*pow;
                float len=(float)(140*step/span);
                float y=uiHeight-23;
                Fill(new Rect(width-24-len,y,len,1),Dim);
                Fill(new Rect(width-24-len,y-5,1,6),Dim);
                Fill(new Rect(width-24,y-5,1,6),Dim);
                bool local=Chart.Range<InnerLimit*.1;
                if (lastStep!=step || lastLocal!=local || scaleUnit!=Units.DistanceMode)
                {
                    scaleUnit=Units.DistanceMode;
                    lastStep=step;
                    lastLocal=local;
                    scaleLabel=Units.Distance(step,local);
                }
                Text(x,y-31,212,scaleLabel,14,Dim,false,TextAnchor.MiddleRight);
            }
            switch(popup)
            {
                case Popup.Clock:
                    TimePanel(uiHeight-80);
                    editing=GUI.GetNameOfFocusedControl()=="AE";
                    break;
                case Popup.Menu:
                    Box(new Rect(x,64,220,246),Panel);
                    Text(x+16,75,166,Catalogue[Selected].Name,21,hues[Selected],true);
                    if (Chip(x+179,74,30,"×")) ClosePopups();
                    if (Chip(x+12,116,196,"Сфокусироваться   F",true)) Approach(Selected);
                    if (Chip(x+12,153,196,"Информация")) ShowInfo();
                    if (Chip(x+12,190,196,"Следить   Y"))
                    {
                        if (Selected!=Chart.Target) Approach(Selected,HasMoons(Selected));
                        else CentreOnSelected(true);
                        ClosePopups();
                    }
                    if (Chip(x+12,227,196,Selected==0?"Вся система":"К родителю")) Up();
                    if (Chip(x+12,264,196,HasMoons(Selected)?"Все орбиты":"Обычный вид"))
                    {
                        if (HasMoons(Selected)) Approach(Selected,true);
                        else Focus(SelectedId);
                    }
                    break;
                case Popup.Info: Inspector(); break;
                case Popup.Objects:
                    Box(new Rect(x-10,64,230,568),Panel);
                    int row=0;
                    void Item(int i)
                    {
                        float left=x+(Catalogue[i].Parent>0?24:0);
                        if (Chip(left,76+row++*36,width-left-26,Catalogue[i].Name,i==Selected))
                            Approach(i,i==0);
                    }
                    for(int i=0;i<Catalogue.Count;i++)
                    {
                        if (Catalogue[i].Parent>0) continue;
                        Item(i);
                        if (i>0) for(int j=1;j<Catalogue.Count;j++) if (Catalogue[j].Parent==i) Item(j);
                    }
                    break;
                case Popup.Options:
                    x=width-292;
                    Box(new Rect(x-12,64,288,394),Panel);
                    Text(x,76,254,"Единицы",17,White,true);
                    Presets(x,111);
                    void Layer(int n,string name,ChartLayers flag)
                    {
                        if (Chip(x,164+n*37,262,name,Chart.Shows(flag))) Chart.Layers^=flag;
                    }
                    Layer(0,"Орбиты",ChartLayers.Orbits);
                    Layer(1,"Подписи",ChartLayers.Labels);
                    Layer(2,"Направления",ChartLayers.Motion);
                    if (Chip(x,290,262,"Поверхность Элирии")) ReturnToSurface();
                    if (Chip(x,328,262,"Обзор системы   T")) MapDemo();
                    if (Chip(x,366,262,"Диагностика тела")) Focus(SelectedId);
                    if (Chip(x,404,262,"Внутренние орбиты")) InnerMap();
                    break;
            }
        }
    }
}
