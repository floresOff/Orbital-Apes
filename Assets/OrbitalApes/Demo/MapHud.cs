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
                if (i==0 && GroupFade(i)<=0) continue;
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
            var ray=math.normalize((double3)(float3)lens.ScreenPointToRay(position).direction);
            int hit=-1;
            float best=float.MaxValue;
            double front=double.MaxValue;
            for (int i=0;i<pins.Length;i++)
            {
                var p=pins[i];
                if (p.Depth<=0) continue;
                float d=Vector2.Distance(p.Pixel,position);
                double3 v=Snapshot[i].Position-Eye.Global;
                double z=math.dot(v,ray);
                double r=Catalogue[i].Radius;
                double chord=r*r-math.lengthsq(v-z*ray);
                if (z>0 && chord>=0)
                {
                    double entry=z-math.sqrt(chord);
                    if (entry<front) { hit=i; front=entry; }
                }
                else if (front==double.MaxValue && d<12*UiScale && d<best)
                { best=d; hit=i; }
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

        enum Glyph { System, Focus, Info, Settings, Pause, Play, Faster, Slower, Close, Tree, Track, Parent }
        Texture2D symbols;
        string tip;

        // Shared antialiased line atlas. Coordinates below are in a 24 x 24 design grid.
        static Texture2D Symbols()
        {
            const int size=48, count=12;
            var pixels=new Color32[size*size*count];
            int column=0;
            void Stroke(float x,float y,float a,float b,float ring=-1)
            {
                Vector2 start=new(x,y), dir=new(a-x,b-y);
                for(int v=0;v<size;v++)
                for(int u=0;u<size;u++)
                {
                    Vector2 p=new Vector2((u+.5f)*.5f,(v+.5f)*.5f)-start;
                    float d=ring>=0 ? Mathf.Abs(p.magnitude-ring) :
                        (p-dir*Mathf.Clamp01(Vector2.Dot(p,dir)/dir.sqrMagnitude)).magnitude;
                    int index=((size-1-v)*count+column)*size+u;
                    byte alpha=(byte)(255*Mathf.Clamp01((1.12f-d)*2));
                    pixels[index]=new Color32(255,255,255,Math.Max(alpha,pixels[index].a));
                }
            }
            void Ring(float x,float y,float r)=>Stroke(x,y,x,y,r);
            Ring(12,12,8); Ring(12,12,1.3f); Ring(18,6,1.9f);
            column++; Ring(12,12,7); Stroke(2,12,8,12); Stroke(16,12,22,12); Stroke(12,2,12,8); Stroke(12,16,12,22);
            column++; Ring(12,12,9); Ring(12,8,.35f); Stroke(12,11,12,16);
            column++;
            for(int j=0;j<3;j++)
            {
                int y=5+7*j,x=j==1?16:8;
                Stroke(3,y,x-2,y); Ring(x,y,2); Stroke(x+2,y,21,y);
            }
            column++; Stroke(8,5,8,19); Stroke(16,5,16,19);
            column++; Stroke(7,5,7,19); Stroke(7,5,19,12); Stroke(7,19,19,12);
            for (int sign=1;sign>=-1;sign-=2)
            {
                column++;
                for(int j=-7;j<=1;j+=8)
                {
                    int x=12+j*sign;
                    Stroke(x,6,x+6*sign,12); Stroke(x,18,x+6*sign,12);
                }
            }
            column++; Stroke(6,6,18,18); Stroke(6,18,18,6);
            column++; Ring(6,5,2); Stroke(6,7,6,19); Stroke(6,12,13,12); Stroke(6,19,13,19);
            Ring(15,12,2); Ring(15,19,2); Stroke(12,5,20,5);
            column++; Ring(15,12,5); Stroke(3,6,9,6); Stroke(2,12,6,12); Stroke(3,18,9,18);
            column++; Stroke(6,10,12,4); Stroke(18,10,12,4); Stroke(12,4,12,20);
            var sheet=new Texture2D(count*size,size,TextureFormat.RGBA32,false) { name="Map • controls" };
            sheet.SetPixels32(pixels);
            sheet.Apply(false,true);
            return sheet;
        }

        bool Icon(float x,float y,Glyph glyph,string tooltip,bool active=false)
        {
            var r=new Rect(x,y,38,38);
            bool hover=r.Contains(Event.current.mousePosition);
            if (hover && !(active && (glyph==Glyph.Tree || glyph==Glyph.Settings))) tip=tooltip;
            if (Event.current.type==EventType.Repaint)
            {
                if (!symbols) symbols=Symbols();
                if (active || hover) Box(r,hover?Edge:new Color(.06f,.23f,.25f),7);
                GUI.color=active || hover ? Mint : White;
                GUI.DrawTextureWithTexCoords(new Rect(x+7,y+7,24,24),symbols,new Rect((int)glyph/12f,0,1/12f,1));
                GUI.color=Color.white;
            }
            if (!GUI.Button(r,GUIContent.none,GUIStyle.none)) return false;
            StopRoute();
            return true;
        }

        bool ChartArea(Vector2 p)
        {
            if(ui!=null && (!LabOpen || LaunchLab)) return !PanelCovers(p);
            if(LabOpen && p.x<315 && p.y>74 && p.y<527) return false;
            if (p.y<63 && (p.x<597 || p.x>Screen.width/UiScale-185)) return false;
            return popup switch
            {
                Popup.Clock=>p.y<uiHeight-82,
                Popup.Menu=>p.x<width-242 || p.y>(Catalogue[Selected].Parent>0?272:163),
                Popup.Options=>p.x<width-312 || p.y>466,
                Popup.Info=>p.x<width-318 || p.y>687,
                Popup.Objects=>p.x<width-258 || p.y>654,
                _=>true
            };
        }

        // Wheel packets on Windows can carry a different pointer position from
        // the cursor currently painted by IMGUI. Use the last displayed pick.
        int displayedHit=-1;
        Vector2 displayedPointer;
        int displayedFrame=-1;

        void DrawPins()
        {
            if (pins==null || !Chart.Shows(ChartLayers.Bodies)) return;
            var e=Event.current;
            var mouse=e.mousePosition;
            int hover=HitBody(new Vector2(mouse.x,uiHeight-mouse.y)*UiScale);
            if (e.type==EventType.Repaint)
            {
                displayedHit=hover;
                displayedPointer=mouse;
                displayedFrame=Time.frameCount;
            }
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
                if (r<6 && i!=0)
                {
                    float d=lit ? 4 : 3;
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
                if (i!=hover && (i!=Selected || r>65 || !Chart.Shows(ChartLayers.Labels))) continue;
                float size=Catalogue[i].Name.Length*9+10;
                Rect title=new Rect(p.x+Mathf.Max(13,r+6),p.y-12,size,24);
                if (r>65 && i==hover) title.position=mouse+new Vector2(16,16);
                if (title.xMax>width-10) title.x=p.x-size-Mathf.Max(13,r+6);
                if (title.x<0 || title.y<0 || title.yMax>uiHeight || !ChartArea(title.center)) continue;
                bool overlap=false;
                for(int j=0;j<names.Length;j++)
                    if (names[j].width>0 && title.Overlaps(names[j])) overlap=true;
                if (overlap && i!=hover) continue;
                names[i]=title;
                if (hover==i) Box(title,Panel);
                Text(title.x+3,title.y,title.width,Catalogue[i].Name,14,lit?Mint:Dim,lit);
            }
            if (e.type!=EventType.MouseDown || e.button!=0 || !ChartArea(mouse)) return;
            ClickMap(hover,e.clickCount);
            e.Use();
        }

        public void ClickMap(int hover,int clicks)
        {
            probeSelected=false;
            if (hover<0) { Chart.Interrupt(); ClosePopups(); }
            else if (clicks>=2) Approach(hover,hover==0 && Chart.Target!=0);
            else SelectBody(hover);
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
            if(ui!=null && (!LabOpen || LaunchLab))
            {
                if(LaunchLab && probes[0].Prediction!=null && probes[0].Prediction.Ready) ProbePins();
                DrawPins();
                return;
            }
            if(LabOpen) DrawFlightPanel();
            if(ProbeFilm) return;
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
            tip=null;
            Box(new Rect(16,16,423,46),Panel);
            if(!LabOpen && Chip(451,20,143,"Зонд    F9",false,38)) RunTrial(Trial.Circle);
            if (Chip(20,20,211,timeLabel,popup==Popup.Clock,38)) Toggle(Popup.Clock);
            if (Icon(234,20,Clock.Paused?Glyph.Play:Glyph.Pause,Clock.Paused?"Продолжить":"Пауза",Clock.Paused)) Clock.Toggle();
            if (Icon(274,20,Glyph.Slower,"Медленнее")) Clock.Step(-1);
            if (Chip(313,20,82,rateLabel,true,38)) Clock.Reverse();
            if (Icon(396,20,Glyph.Faster,"Быстрее")) Clock.Step(1);
            Box(new Rect(width-181,16,165,46),Panel);
            if (Icon(width-177,20,Glyph.System,"Обзор системы")) Approach(0,true);
            if (Icon(width-137,20,Glyph.Focus,"Фокус на выборе")) {if(LabOpen && probeSelected) ChooseProbe(choice,true); else Approach(Selected);}
            if (Icon(width-97,20,Glyph.Tree,"Небесные тела",popup==Popup.Objects)) Toggle(Popup.Objects);
            if (Icon(width-57,20,Glyph.Settings,"Настройки",popup==Popup.Options)) Toggle(Popup.Options);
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
                    bool satellite=Catalogue[Selected].Parent>0;
                    Box(new Rect(x,70,220,satellite?200:91),Panel);
                    Text(x+16,79,156,Catalogue[Selected].Name,19,hues[Selected],true);
                    if (Icon(x+177,74,Glyph.Close,"Закрыть")) ClosePopups();
                    if (Icon(x+10,115,Glyph.Focus,"Сфокусироваться")) Approach(Selected);
                    if (Icon(x+63,115,Glyph.Info,"Информация")) ShowInfo();
                    bool tracking=Chart.Following && Chart.Target==Selected;
                    if (Icon(x+116,115,Glyph.Track,tracking?"Остановить слежение":"Следить",tracking))
                    {
                        CentreOnSelected(!tracking);
                        ClosePopups();
                    }
                    if (Icon(x+169,115,Glyph.Parent,"К родителю")) Up();
                    if(satellite && Catalogue[Selected].Parent>0)
                    {
                        Text(x+15,158,196,$"Освещено  {Phase(Selected).Fraction:P1}",14,White);
                        if(Chip(x+12,189,196,"В тень планеты")) NextEclipse(false);
                        if(Catalogue[Selected].Parent==earth && Chip(x+12,226,196,"На диске Аурелиса")) NextEclipse(true);
                    }
                    break;
                case Popup.Info: Inspector(); break;
                case Popup.Objects:
                    Box(new Rect(x-10,64,230,568),Panel);
                    int row=0;
                    void Item(int i)
                    {
                        float y=76+row++*36;
                        float left=x+ (i==0?0:Catalogue[i].Parent>0?42:16);
                        var r=new Rect(x,y,210,33);
                        bool active=i==Selected;
                        if (active || r.Contains(e.mousePosition)) Box(r,active?Edge:Panel);
                        if (Catalogue[i].Parent>0)
                        {
                            Fill(new Rect(x+23,y-18,1,35),Edge);
                            Fill(new Rect(x+23,y+16,12,1),Edge);
                        }
                        Box(new Rect(left+4,y+13,8,8),hues[i],4);
                        Text(left+22,y+4,142,Catalogue[i].Name,15,active?Mint:White,active);
                        if (GUI.Button(r,GUIContent.none,GUIStyle.none)) Approach(i,i==0);
                    }
                    EnsureOrder();
                    Item(0);
                    foreach(int i in planetOrder) if (Catalogue[i].Parent==0)
                    {
                        Item(i);
                        foreach(int j in planetOrder) if (Catalogue[j].Parent==i) Item(j);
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
            if (tip!=null && e.type==EventType.Repaint)
            {
                float w=tip.Length*8+32;
                float left=math.clamp(e.mousePosition.x-w*.5f,12,width-w-12);
                float y=e.mousePosition.y+26;
                Box(new Rect(left,y,w,30),Panel);
                Text(left,y+3,w,tip,14,White,false,TextAnchor.MiddleCenter);
            }
        }
    }
}
