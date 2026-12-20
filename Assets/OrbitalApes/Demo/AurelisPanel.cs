using System;
using System.Globalization;
using Watch=System.Diagnostics.Stopwatch;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly Color Mint=OaTheme.Lavender, Dim=OaTheme.Secondary,
            Panel=OaTheme.Surface, Edge=OaTheme.Line, White=OaTheme.Text;
        GUIStyle label, entry;
        bool hide, editing, GUIFocusReset;
        string input="0", message="";
        string SaveKey=>Scoped("Aurelis.clock.v1");
        float width;

        int[] planetOrder;
        void EnsureOrder()
        {
            if (planetOrder==null)
            {
                planetOrder=new int[Catalogue.Count];
                for(int i=0;i<planetOrder.Length;i++) planetOrder[i]=i;
                Array.Sort(planetOrder,(a,b)=>(Catalogue[a].Orbit?.A??0).CompareTo(Catalogue[b].Orbit?.A??0));
            }
        }

        void Fill(Rect area,Color color)
        {
            if (Event.current.type!=EventType.Repaint) return;
            GUI.color=color;
            GUI.DrawTexture(area,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }

        void Text(float x,float y,float w,string value,int size,Color color,bool bold=false,
            TextAnchor align=TextAnchor.MiddleLeft)
        {
            if (Event.current.type!=EventType.Repaint) return;
            label.fontSize=size;
            label.font=OaKit.Shared.Face(bold?700:500);
            label.normal.textColor=color;
            label.alignment=align;
            GUI.Label(new Rect(x,y,w,size+10),value,label);
        }

        bool Button(float x,float y,float w,string value,bool selected=false,float height=33)
        {
            var r=new Rect(x,y,w,height);
            bool hover=r.Contains(Event.current.mousePosition);
            if(Event.current.type==EventType.Repaint)
            {
                var tint=selected?Mint:hover?OaTheme.Selected:Edge;
                GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,9);
                GUI.color=Color.white;
            }
            Text(x,y+(height-25)/2,w,value,15,selected ? Panel : White,selected,TextAnchor.MiddleCenter);
            bool click=GUI.Button(r,GUIContent.none,GUIStyle.none);
            if (click) { sequence=-1; GUI.FocusControl(null); tourStart=-1; message=""; }
            return click;
        }

        public double UiUs { get; private set; }
        public double SelectionUs { get; private set; }
        int uiFrame=-1;
        bool elements;
        static float UiScale => Mathf.Min(Screen.height/810f,Screen.width/1320f);
        void StopRoute()
        {
            mapDemo=-1;
            sequence=-1;
            tourStart=-1;
        }

        public void SelectBody(int index)
        {
            probeSelected=false;
            long start=Watch.GetTimestamp();
            StopRoute();
            if (!IsMap) Focus(Catalogue[index].Id);
            else { Chart.Interrupt(); Selected=index; OpenMenu(); }
            SelectionUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }

        public void CentreOnSelected(bool follow)
        {
            StopRoute();
            if (!IsMap) ToggleMap();
            Chart.Fly(Snapshot,Selected,Chart.Range,true,follow);
        }

        public void ReturnToSurface()
        {
            StopRoute();
            if (Site.Radius<=0) Surface();
            else
            {
                Mode=ObservatoryMode.Surface;
                Selected=earth;
                Mounted=false;
            }
            // A UI click can arrive after Tick but before LateUpdate builds the
            // local clock. Reuse this frame and the live atlas when already near.
            if(Near && elyria.Atlas)ObserveSite(Snapshot[earth]);
        }

        void OnGUI()
        {
            if (uiFrame!=Time.frameCount) { UiUs=0; uiFrame=Time.frameCount; }
            if (AtCenter || overlay || hide || QuietObservation || (LaunchLab && !legacyFlight && CloseProbe) || Snapshot==null || Screen.height==0 || Event.current.type==EventType.Layout) return;
            long start=Watch.GetTimestamp();
            DrawInterface();
            UiUs+=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }

        void DrawInterface()
        {
            if (label==null)
            {
                label=new GUIStyle(GUIStyle.none) {clipping=TextClipping.Clip};
                entry=new GUIStyle(GUI.skin.textField) {font=OaKit.Shared.regular,fontSize=16,alignment=TextAnchor.MiddleCenter};
            }
            if (GUIFocusReset) { GUI.FocusControl(null); GUIFocusReset=false; }
            float unit=UiScale;
            width=Screen.width/unit;
            float bottom=Screen.height/unit-80;
            var old=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(unit,unit,1));
            if(Exploring){SurveyPanel();GUI.matrix=old;return;}
            if(CloseProbe)
            {
                DrawFlightPanel();
                GUI.matrix=old;
                return;
            }
            if (IsMap)
            {
                DrawMap();
                GUI.matrix=old;
                return;
            }
            Fill(new Rect(0,0,width,66),Panel);
            Fill(new Rect(0,65,width,1),Edge);
            Text(24,14,215,"А У Р Е Л И С",24,Mint,true);
            if (Button(240,16,108,"Система",Mode==ObservatoryMode.System)) Map(ObservatoryMode.System);
            if (Button(354,16,127,"Внутренние",Mode==ObservatoryMode.Inner)) Map(ObservatoryMode.Inner);
            bool local=Catalogue[Selected].Parent>0 || Selected>0 && HasMoons(Selected);
            if (Button(487,16,107,local?"Спутники":"Луны Элирии",Mode==ObservatoryMode.Satellites)) Map(ObservatoryMode.Satellites);
            if (Button(600,16,99,"Фокус",Mode==ObservatoryMode.Focus)) Focus(SelectedId);
            if (Button(705,16,123,"Поверхность",Mode==ObservatoryMode.Surface)) ReturnToSurface();
            if (Button(834,16,113,"Свободно",Mode==ObservatoryMode.Free)) Free();
            bool wasTour=Touring;
            if (Button(width-158,16,134,wasTour?"Стоп":"Демо   T",wasTour) && !wasTour) StartTour();
            if(Button(953,16,146,"Облёт   F6")) Explore();

            Fill(new Rect(20,86,201,598),Panel);
            Fill(new Rect(20,86,201,2),Edge);
            Text(37,103,170,"КАТАЛОГ   /   15",14,Dim,true);
            EnsureOrder();
            int row=0;
            void Item(int i,bool moon)
            {
                float y=139+row++*35;
                var r=new Rect(26,y,189,33);
                bool active=i==Selected;
                if (active || r.Contains(Event.current.mousePosition))
                    Fill(r,active ? new Color(.09f,.24f,.27f) : Edge);
                if (active) Fill(new Rect(26,y,3,33),Mint);
                float left=moon?79:i==0?39:56;
                if (moon)
                {
                    Fill(new Rect(59,y-16,1,33),Edge);
                    Fill(new Rect(59,y+16,12,1),Edge);
                }
                Fill(new Rect(left,y+13,7,7),hues[i]);
                Text(left+18,y+3,130,Catalogue[i].Name,moon?15:17,active?Mint:moon?Dim:White,active);
                if (GUI.Button(r,GUIContent.none,GUIStyle.none))
                {
                    tourStart=-1;
                    SelectBody(i);
                }
            }
            Item(0,false);
            foreach (int i in planetOrder) if (Catalogue[i].Parent==0)
            {
                Item(i,false);
                foreach (int j in planetOrder) if (Catalogue[j].Parent==i) Item(j,true);
            }
            if (Mode==ObservatoryMode.Surface && Site.Radius>0) SunPanel();
            else Inspector();
            if (!IsMap)
            {
                float start=(width-642)/2;
                for(int i=0;i<shows.Length;i++)
                    if (Button(start+i*107,85,101,shows[i],sequence==i)) BeginShow(i);
            }
            float x=244;
            string tip=Mode switch
            {
                ObservatoryMode.Surface => $"U   {(custom?"Станция":AtlasGuide.Regions[region])}      I   {AtlasGuide.Clearances[tier]} м      G   Вид {display}      V   {elyria.Mode}     L   цель    •    ПКМ   обзор",
                ObservatoryMode.Free => $"WASD / Q E    {speed:N0} м/с    •    ПКМ   обзор    •    колесо   скорость",
                ObservatoryMode.Focus => $"B   {(Mounted?"С телом":"Инерциально")}    •    ПКМ   обзор     •     колесо   дистанция     •     {DistanceRadii:N2} R",
                _ => ""
            };
            Text(x,bottom-41,width-480,tip,15,Dim);
            TimePanel(bottom);
            editing=GUI.GetNameOfFocusedControl()=="AE";
            GUI.matrix=old;
        }

        void TimePanel(float y)
        {
            Fill(new Rect(0,y,width,80),Panel);
            Fill(new Rect(0,y,width,1),Edge);
            Text(25,y+9,273,Clock.Paused?"AE0   /   ПАУЗА":$"AE0   /   {Clock.Rate:N0} ×",15,Mint,true);
            Text(25,y+33,278,Snapshot.Instant+" с",17,White,true);
            if (Button(301,y+22,85,Clock.Paused?"Пуск":"Пауза",Clock.Paused)) Clock.Toggle();
            if (Button(392,y+22,50,"−")) Clock.Step(-1);
            if (Button(448,y+22,50,"+")) Clock.Step(1);
            if (Button(504,y+22,54,"1×")) Clock.SetRate(1);
            if (Button(564,y+22,95,"Реверс")) Clock.Reverse();
            if (Button(665,y+22,63,"AE0")) Clock.Seek(default);
            if (Button(734,y+22,65,"+ T") && Selected!=0) Clock.Jump(Catalogue[Selected].Orbit.Period);
            GUI.SetNextControlName("AE");
            input=GUI.TextField(new Rect(820,y+22,142,33),input,25,entry);
            if (Button(968,y+22,88,"К дате"))
            {
                if (decimal.TryParse(input.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out decimal t)
                    && t>=-1e18m && t<=1e18m) Clock.Seek(SimulationInstant.FromSeconds(t));
                else message="Ошибка даты";
            }
            Text(820,y+53,256,"секунды от AE0     "+message,12,Dim);
            if (Button(width-236,y+22,106,"Сохранить"))
            {
                PlayerPrefs.SetString(SaveKey,Clock.Save(Catalogue.Revision));
                PlayerPrefs.Save();
                message="Сохранено";
            }
            if (Button(width-124,y+22,100,"Загрузить"))
            {
                try { Clock.Restore(PlayerPrefs.GetString(SaveKey),Catalogue.Revision);message="Загружено"; }
                catch (Exception e) when (e is FormatException || e is OverflowException || e is ArgumentException)
                { message="Нет записи"; }
            }
        }

        public string BodyType => Catalogue[Selected].Id switch
        {
            "aurelis"=>"Звезда   /   M0 V",
            "titanor" or "kronos"=>"Газовый гигант   /   1 бар",
            "nerea"=>"Ледяной гигант   /   1 бар",
            "nox"=>"Ледяной мир",
            _=>Catalogue[Selected].Parent>0 ? "Спутник" : "Каменистая планета"
        };
        public int MoonCount => SatellitesOf(Selected);

        int SatellitesOf(int index)
        {
            int count=0;
            if (index>0) for(int i=1;i<Catalogue.Count;i++) if (Catalogue[i].Parent==index) count++;
            return count;
        }
        public string CurrentDistance => Selected==0 ? "—" :
            Units.Distance(Snapshot[Selected].Relative.Radius,Catalogue[Selected].Parent>0);

        void Inspector()
        {
            float x=width-314;
            var state=Snapshot[Selected];
            var b=state.Body;
            var o=b.Orbit;
            bool moon=b.Parent>0;
            Fill(new Rect(x,86,294,598),Panel);
            Fill(new Rect(x,86,294,2),hues[Selected]);
            Text(x+17,98,256,b.Name,26,White,true);
            Text(x+17,134,260,BodyType,15,hues[Selected]);
            if (Button(x+16,173,126,"Сводка",!elements,29)) elements=false;
            if (Button(x+148,173,130,"Орбита",elements,29)) elements=true;
            float top=212;
            void Pair(string key,string value)
            {
                Text(x+17,top,116,key,14,Dim);
                Text(x+122,top,155,value,15,White,false,TextAnchor.MiddleRight);
                top+=25;
            }
            Pair("Центр",b.Parent<0 ? "Барицентр" : Catalogue[b.Parent].Name);
            Pair("Полуось a",o==null?"—":Units.Distance(o.A,moon));
            Pair("Сейчас r",CurrentDistance);
            Pair("Период",o==null?"—":Units.Period(o.Period));
            Pair("Вращение",Units.Seconds?Units.Period(b.SpinPeriod):$"{b.SpinPeriod/3600:F5} ч");
            Fill(new Rect(x+16,top+4,262,1),Edge);
            top+=10;
            if (!elements)
            {
                Pair("Радиус",Units.Radius(b.Radius));
                Pair("Масса",Units.Mass(b.Mass));
                Pair("Ускорение g",Units.Gravity(b.Mu/(b.Radius*b.Radius)));
                if(!Units.Kilograms) Pair("Отн. g",$"{b.Mu/(b.Radius*b.Radius)/Units.GravityUnit:G5} gЭ");
                Pair("Спутники",MoonCount.ToString());
                Pair("Атмосфера",Selected==0?"Фотосфера":b.PressurePa>0?"Есть":"Нет");
                Pair("Ход времени",$"{Clock.Rate:N0} ×");
            }
            else
            {
                Pair("Скорость¹",$"{math.length(state.Velocity)/1000:N3} км/с");
                Pair("Наклон оси",$"{math.degrees(b.Tilt):F1}°   {(b.Sense<0?"обр.":"пр.")}");
                Pair("e",o==null?"—":$"{o.E:F5}");
                Pair("i",o==null?"—":$"{math.degrees(o.Inclination):F2}°");
                Pair("Ω / ω",o==null?"—":$"{math.degrees(o.Node):F1}° / {math.degrees(o.Argument):F1}°");
                Pair("M₀",o==null?"—":$"{math.degrees(o.MeanAtEpoch):F1}°");
            }
            Text(x+16,519,266,elements?"¹ В барицентре   /   "+Catalogue.Revision:
                Near && Selected==earth ? elyria.Style.ToString() : Catalogue.Revision,13,Dim);
            if (IsMap)
            {
                if (Button(x+16,550,262,"Сфокусироваться   F")) Approach(Selected);
                if (Icon(x+248,95,Glyph.Close,"Закрыть")) ClosePopups();
            }
            else
            {
                Presets(x+16,548);
                if (Mode==ObservatoryMode.Focus && Button(x+16,608,262,Mounted?"С телом   B":"Инерциально   B",Mounted))
                    Mounted=!Mounted;
                if (Button(x+16,646,262,"На карту   M",false,28)) ToggleMap();
            }
        }

        static readonly string[] seasons={"Весна","Лето","Осень","Зима"};
        static readonly string[] targets={"Горизонт","Аурелис","Селена","Фобрис"};
        // Use the same truncated local second in the port, observer and detail panel.
        TimeSpan SunClock(SolarGeometry sky)=>
            TimeSpan.FromSeconds(Math.Floor(sky.LocalDayFraction*Math.Round(calendar.MeanDay)));

        string DayPhase()
        {
            if (Day.Polar) return Day.Daylight>0 ? "Полярный день" : "Полярная ночь";
            if (Math.Abs(Sky.Sun.Altitude)<=Sky.Sun.Diameter*.5) return Sky.Morning?"Рассвет":"Закат";
            if (!Sky.Sun.Above) return math.degrees(Sky.Sun.Altitude)>-6 ? "Сумерки" : "Ночь";
            if (Math.Abs(math.degrees(Sky.HourAngle))<2) return "Полдень";
            // Label the high part of this site's actual solar arc as daytime.
            // Even short winter days use their own culmination, not a fixed wall clock.
            if (Sky.Sun.Altitude>=Day.NoonAltitude*.5) return "День";
            return Sky.Morning?"Утро":"Вечер";
        }

        // A shared vertical scale makes the four seasons comparable even while tracking.
        void AltitudePlot()
        {
            if (arcTarget<1 || Event.current.type!=EventType.Repaint) return;
            float x=width*.5f-238, y=Screen.height*width/Screen.width-298;
            Fill(new Rect(x-22,y,520,148),Panel);
            var colour=new Color(1,.76f,.41f);
            var sample=arcTarget==1?Sky.Sun:arcTarget==2?Selena:Phobris;
            Text(x,y+5,314,targets[arcTarget]+"    /    высота над горизонтом",15,White,true);
            Text(x+310,y+5,166,$"Ø {math.degrees(sample.Diameter):F3}°",15,colour,true,TextAnchor.MiddleRight);
            float zero=y+78;
            Fill(new Rect(x,zero,476,1),Dim);
            float phase=(float)((Snapshot.Instant.Total-Day.Start.Total)/(Day.End.Total-Day.Start.Total));
            float cursor=x+476*phase;
            Fill(new Rect(cursor,zero-43,1,86),Mint);
            for (int i=0;i<arc.Length;i++)
                Fill(new Rect(x+476f*i/(arc.Length-1)-2,zero-arc[i]*.47f-1,4,2.5f),arc[i]>=0?colour:Dim);
            Fill(new Rect(cursor-4,zero-(float)math.degrees(sample.Altitude)*.47f-4,8,8),Mint);
            Text(x,y+119,145,"Полночь",13,Dim);
            Text(x+162,y+119,152,"Полдень",13,Dim,false,TextAnchor.MiddleCenter);
            Text(x+338,y+119,138,"Полночь",13,Dim,false,TextAnchor.MiddleRight);
        }

        void SunPanel()
        {
            AltitudePlot();
            float x=width-278;
            Fill(new Rect(x,90,258,595),Panel);
            Text(x+16,100,226,"Элирия   /   "+DayPhase(),18,Mint,true);
            Text(x+16,132,226,$"φ {math.degrees(Site.Latitude):F3}°    λ {math.degrees(Site.Longitude):F3}°",15,White);
            Text(x+16,158,226,$"Оборот  {Catalogue[earth].SpinPeriod:N1} с",14,Dim);
            int seconds=(int)SunClock(Sky).TotalSeconds;
            Text(x+16,190,228,$"{seconds/3600:00}:{seconds/60%60:00}:{seconds%60:00}    {seasons[Sky.Season]} · С",22,White,true);
            Text(x+16,226,228,$"Свет  {Day.Daylight/3600:F2} ч    δ {math.degrees(Sky.Declination):F2}°",15,Dim);
            Text(x+16,250,228,$"Полдень  {math.degrees(Day.NoonAltitude):F2}°",15,Dim);
            Fill(new Rect(x+16,287,226,1),Edge);
            Text(x+16,298,228,"Объект          Высота        Азимут",14,Dim);
            void ObjectRow(int i,SkyDirection direction)
            {
                float y=330+(i-1)*37;
                if (Button(x+14,y,78,targets[i],Tracking==i,30)) Tracking=Tracking==i?0:i;
                Text(x+92,y,70,$"{math.degrees(direction.Altitude):F1}°",15,White,false,TextAnchor.MiddleRight);
                Text(x+167,y,72,$"{math.degrees(direction.Azimuth):F1}°",15,White,false,TextAnchor.MiddleRight);
            }
            ObjectRow(1,Sky.Sun);
            ObjectRow(2,Selena);
            ObjectRow(3,Phobris);
            Text(x+16,451,230,Day.Polar?"Нет восхода и заката":"К событию   /   центр диска",14,Dim);
            if (Button(x+14,487,73,"Восход")) GoToEvent(0);
            if (Button(x+92,487,77,"Полдень")) GoToEvent(2);
            if (Button(x+174,487,70,"Закат")) GoToEvent(1);
            Text(x+16,532,230,"Сезоны северного полушария",14,Dim);
            for (int i=0;i<4;i++)
                if (Button(x+14+i%2*117,565+i/2*38,113,seasons[i],Sky.Season==i)) GoToEvent(3+i);
            if (Button(x+14,642,230,"Сутки у Венца",sequence==1)) BeginShow(1);
        }

    }
}
