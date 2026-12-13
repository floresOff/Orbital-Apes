using System;
using System.Globalization;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly Color Mint=new(.36f,.93f,.83f), Dim=new(.64f,.75f,.85f),
            Panel=new(.043f,.088f,.148f,.95f), Edge=new(.15f,.23f,.31f), White=new(.94f,.97f,1);
        GUIStyle label, entry;
        bool hide, editing, GUIFocusReset;
        string input="0", message="";
        const string SaveKey="Aurelis.clock.v1";
        float width;
        readonly Rect[] occupied=new Rect[32];
        int[] planetOrder;
        static readonly string[] Names={"Вся система","Внутренние","Спутники","Фокус","Свободный полёт","Поверхность"};

        void Fill(Rect area,Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(area,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }

        void Text(float x,float y,float w,string value,int size,Color color,bool bold=false,
            TextAnchor align=TextAnchor.MiddleLeft)
        {
            label.fontSize=size;
            label.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor=color;
            label.alignment=align;
            GUI.Label(new Rect(x,y,w,size+10),value,label);
        }

        bool Button(float x,float y,float w,string value,bool selected=false,float height=33)
        {
            var r=new Rect(x,y,w,height);
            bool hover=r.Contains(Event.current.mousePosition);
            Fill(r,selected ? Mint : hover ? new Color(.16f,.29f,.38f) : new Color(.088f,.153f,.224f));
            Text(x,y+(height-25)/2,w,value,15,selected ? Panel : White,selected,TextAnchor.MiddleCenter);
            bool click=GUI.Button(r,GUIContent.none,GUIStyle.none);
            if (click) { sequence=-1; GUI.FocusControl(null); tourStart=-1; message=""; }
            return click;
        }

        void Pick(int index)
        {
            sequence=-1;
            if (!IsMap) { Focus(Catalogue[index].Id); return; }
            Selected=index;
            if (Catalogue[index].Parent>0) Map(ObservatoryMode.Satellites);
            else if (!InChart(index)) Map(ObservatoryMode.System);
        }

        void OnGUI()
        {
            if (hide || Snapshot==null || Screen.height==0) return;
            if (label==null)
            {
                label=new GUIStyle(GUIStyle.none) {clipping=TextClipping.Clip};
                entry=new GUIStyle(GUI.skin.textField) {fontSize=16,alignment=TextAnchor.MiddleCenter};
            }
            if (GUIFocusReset) { GUI.FocusControl(null); GUIFocusReset=false; }
            float unit=Mathf.Min(Screen.height/810f,Screen.width/1320f);
            width=Screen.width/unit;
            float bottom=Screen.height/unit-80;
            var old=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(unit,unit,1));
            if (IsMap) MapLabels();
            Fill(new Rect(0,0,width,66),Panel);
            Fill(new Rect(0,65,width,1),Edge);
            Text(24,14,215,"А У Р Е Л И С",24,Mint,true);
            if (Button(240,16,108,"Система",Mode==ObservatoryMode.System)) Map(ObservatoryMode.System);
            if (Button(354,16,127,"Внутренние",Mode==ObservatoryMode.Inner)) Map(ObservatoryMode.Inner);
            if (Button(487,16,107,"Спутники",Mode==ObservatoryMode.Satellites)) Map(ObservatoryMode.Satellites);
            if (Button(600,16,99,"Фокус",Mode==ObservatoryMode.Focus)) Focus(SelectedId);
            if (Button(705,16,123,"Поверхность",Mode==ObservatoryMode.Surface)) Surface();
            if (Button(834,16,113,"Свободно",Mode==ObservatoryMode.Free)) Free();
            bool wasTour=Touring;
            if (Button(width-158,16,134,wasTour?"Стоп":"Демо   T",wasTour) && !wasTour) StartTour();
            Text(963,20,width-1134,IsMap?"СХЕМА   /   значки увеличены":"ОБЗОР   /   угловой масштаб",14,Dim);

            Fill(new Rect(20,90,201,584),Panel);
            Text(37,103,170,"КАТАЛОГ   /   15",14,Dim,true);
            if (planetOrder==null)
            {
                planetOrder=new int[Catalogue.Count];
                for(int i=0;i<planetOrder.Length;i++) planetOrder[i]=i;
                Array.Sort(planetOrder,(a,b)=>(Catalogue[a].Orbit?.A??0).CompareTo(Catalogue[b].Orbit?.A??0));
            }
            int row=0;
            void Item(int i,bool moon)
            {
                float y=139+row++*35;
                var r=new Rect(26,y,189,33);
                bool active=i==Selected;
                if (active || r.Contains(Event.current.mousePosition))
                    Fill(r,active ? new Color(.09f,.24f,.27f) : Edge);
                float left=moon?61:39;
                Fill(new Rect(left,y+13,7,7),hues[i]);
                Text(left+18,y+3,130,Catalogue[i].Name,moon?15:17,active?Mint:moon?Dim:White,active);
                if (GUI.Button(r,GUIContent.none,GUIStyle.none))
                {
                    tourStart=-1;
                    Pick(i);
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
                _ => "Выбор на карте    •    F   фокус    •    колесо   масштаб    •    стрелки вдоль орбит"
            };
            Text(x,bottom-41,width-480,tip,15,Dim);
            if (IsMap)
            {
                double metres=mapRange*130/(Screen.height*width/Screen.width/2);
                Fill(new Rect(width-194,bottom-23,130,2),Mint);
                Text(width-194,bottom-53,160,metres>1e10?$"{metres/Au:F2} а.е.":$"{metres/1000:N0} км",15,Mint);
            }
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

        void Inspector()
        {
            float x=width-266, y=90;
            var s=Snapshot[Selected];
            var b=s.Body;
            Fill(new Rect(x,y,246,b.Orbit==null?260:516),Panel);
            Text(x+17,y+14,210,b.Name,26,White,true);
            Text(x+17,y+54,213,Mode==ObservatoryMode.Focus && b.Parent>0 ? "Фокус / спутник" : Names[(int)Mode],15,Mint);
            float top=y+95;
            void Pair(string key,string value)
            {
                Text(x+17,top,82,key,15,Dim);
                Text(x+94,top,134,value,15,White,false,TextAnchor.MiddleRight);
                top+=29;
            }
            Pair("Радиус",$"{b.Radius/1000:N0} км");
            Pair("Скорость",$"{math.length(s.Velocity)/1000:N3} км/с");
            Pair("Модель",Near && Selected==earth ? elyria.Style==OrbitalApes.Planets.TerrainStyle.R2Balanced ? "R2 Balanced" : elyria.Style.ToString() : "Прототип");
            Pair("Оборот",$"{b.SpinPeriod/3600:N3} ч");
            Pair("Ось",$"{math.degrees(b.Tilt):F1}°   {(b.Sense<0?"обр.":"пр.")}");
            if (Mode==ObservatoryMode.Focus && Button(x+16,y+(b.Orbit==null?212:468),214,Mounted?"С телом   B":"Инерциально   B",Mounted))
                Mounted=!Mounted;
            if (b.Orbit==null) return;
            var o=b.Orbit;
            Pair("Центр",Catalogue[b.Parent].Name);
            Pair("a",$"{o.A/1000:N0} км");
            Pair("e",$"{o.E:F4}");
            Pair("i",$"{math.degrees(o.Inclination):F2}°");
            Pair("Ω / ω",$"{math.degrees(o.Node):F1}° / {math.degrees(o.Argument):F1}°");
            Pair("M₀",$"{math.degrees(o.MeanAtEpoch):F1}°");
            Pair("T",$"{o.Period/86400:N3} д");
            Pair("Радиус r",$"{s.Relative.Radius/1000:N0} км");
        }

        static readonly string[] seasons={"Весна","Лето","Осень","Зима"};
        static readonly string[] targets={"Горизонт","Аурелис","Селена","Фобрис"};
        string DayPhase()
        {
            if (Day.Polar) return Day.Daylight>0 ? "Полярный день" : "Полярная ночь";
            if (Math.Abs(Sky.Sun.Altitude)<=Sky.Sun.Diameter*.5) return Sky.Morning?"Рассвет":"Закат";
            if (!Sky.Sun.Above) return math.degrees(Sky.Sun.Altitude)>-6 ? "Сумерки" : "Ночь";
            if (Math.Abs(math.degrees(Sky.HourAngle))<2) return "Полдень";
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
            int seconds=(int)Math.Round(Sky.LocalDayFraction*43200)%43200;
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

        void MapLabels()
        {
            float x0=width/2, y0=Screen.height*width/Screen.width/2;
            float px=2*y0/1000;
            int labels=0;
            for (int i=0;i<models.Length;i++)
            {
                if (!InChart(i)) continue;
                if (i!=0 && Mode==ObservatoryMode.System && Catalogue[i].Orbit.A<2*Au) continue;
                var p=models[i].localPosition;
                float x=x0+p.x*px, y=y0-p.y*px;
                if (x<220 || x>width-247 || y<68 || y>2*y0-94) continue;
                float shift=i==MapParent ? 28 : 18;
                var area=new Rect(x-46,y+shift,92,24);
                for (int attempt=0;attempt<10;attempt++)
                {
                    bool overlap=false;
                    for (int j=0;j<labels;j++) overlap|=area.Overlaps(occupied[j]);
                    for (int j=0;j<models.Length;j++)
                        if (j!=i && InChart(j))
                        {
                            var q=models[j].localPosition;
                            overlap|=area.Overlaps(new Rect(x0+q.x*px-14,y0-q.y*px-13,28,26));
                        }
                    if (!overlap) break;
                    area.y=y+(attempt%2==0 ? -1 : 1)*(shift+27*(attempt/2+1));
                }
                occupied[labels++]=area;
                Text(area.x,area.y,92,Catalogue[i].Name,16,i==Selected?Mint:White,true,TextAnchor.MiddleCenter);
                if (GUI.Button(new Rect(x-15,y-15,30,30),GUIContent.none,GUIStyle.none) ||
                    GUI.Button(area,GUIContent.none,GUIStyle.none))
                { Pick(i); tourStart=-1; }
                if (i==MapParent) continue;
                var arrow=Chart(Snapshot[i].Relative.Velocity,0);
                float a=Mathf.Atan2(-arrow.y,arrow.x)*Mathf.Rad2Deg;
                var before=GUI.matrix;
                var arrowBase=before*Matrix4x4.TRS(new Vector3(x,y),Quaternion.Euler(0,0,a),Vector3.one);
                GUI.matrix=arrowBase;
                Fill(new Rect(13,-1,21,2),hues[i]);
                for (int sign=-1;sign<=1;sign+=2)
                {
                    GUI.matrix=arrowBase*Matrix4x4.TRS(new Vector3(34,0),Quaternion.Euler(0,0,sign*35),Vector3.one);
                    Fill(new Rect(-8,-1,8,2),hues[i]);
                }
                GUI.matrix=before;
            }
        }
    }
}
