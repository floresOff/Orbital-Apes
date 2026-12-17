using System;
using System.Collections.Generic;
using System.Globalization;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public SurveyRig Navigator {get;private set;}
        public bool Exploring=>Mode==ObservatoryMode.Exploration && !LabOpen;
        PlanetAtlas surveyAtlas;
        bool inputSurvey,folded;
        string location="",bookmarkTitle="Ракурс",warning="";
        int selectedMark;
        float flySeconds=12;
        readonly string[] boxes=new string[6];
        static readonly string[] captions={"Широта","Долгота","Над землёй, м","Курс","Вниз, °","FOV"};
        static readonly string[] methods={"Орбита","Полёт","Рельеф"};
        const string MarkKey="Aurelis.elyria.survey.v1";
        [Serializable] public sealed class Book
        {
            public List<Viewpoint> items=new();
            public static Book Parse(string json)
            {
                if(string.IsNullOrEmpty(json)) return new Book();
                try
                {
                    var b=JsonUtility.FromJson<Book>(json);
                    if(b?.items==null) return new Book();
                    b.items.RemoveAll(v=>!v.Valid || string.IsNullOrWhiteSpace(v.name));
                    return b;
                }
                catch(ArgumentException){return new Book();}
            }
            public void Write(string key=MarkKey)=>PlayerPrefs.SetString(key,JsonUtility.ToJson(this));
        }
        Book book;
        // AE0 field survey plus the established AtlasGuide stops.
        public static Viewpoint Preset(int i)
        {
            Viewpoint Stop(int j,string title)=>At(AtlasGuide.Ray(j),title,800);
            return i switch {
                0=>Stop(0,"Элун"),
                1=>At(new double3(.82664006372313248,-.17836648666943589,-.53371490655687825),"Дюны",42),
                2=>At(new double3(.2619465019618657,.84675620375071148,-.46302047635026455),"Ледник",55),
                3=>At(new double3(.43909148864925707,.71706589129398,-.54130875860136374),"Равнина",24),
                4=>At(new double3(.46597963857292218,.70602860436314407,-.533279088523523),"Пляж",60),
                5=>At(new double3(-.830236038843645,-.11667512807495274,-.54506424785882523),"Остров",50000),
                6=>Stop(6,"Вулкан"),
                7=>Stop(3,"Анара"),
                8=>Stop(5,"Нивар"),
                _=>throw new ArgumentOutOfRangeException(nameof(i))
            };
        }
        static Viewpoint At(double3 n,string name,double metres)
        {
            var uv=PlanetAtlas.UV(n);
            return new Viewpoint(name,90-uv.y*180,uv.x*360-180,metres,0,metres>=5000?78:26);
        }

        public void Explore()
        {
            if(LabOpen) return;
            StopRoute();
            ClosePopups();
            if(Navigator==null)
            {
                surveyAtlas=elyria.Atlas.WithDetail(DetailMode.Full);
                Navigator=new SurveyRig(surveyAtlas,elyria.RadiusMetres){
                    Gain=PlayerPrefs.GetFloat("OA.UI.speed",1),
                    Sensitivity=PlayerPrefs.GetFloat("OA.UI.look",.16f)};
                book=Book.Parse(PlayerPrefs.GetString(Scoped(MarkKey),""));
            }
            Mode=ObservatoryMode.Exploration;
            folded=FocusInterface;
            Selected=earth;Mounted=false;
            editing=inputSurvey=false;
            ReadPoint();
        }

        void SurveyPose()=>SurveyPose(Navigator.Position,Navigator.Forward,Navigator.Top,Navigator.Fov,Navigator.Clearance);

        void SurveyPose(double3 point,double3 look,double3 top,double fov,double clearance)
        {
            var axes=Snapshot[earth].Rotation.Axes;
            Eye.Global=home.Global+math.mul(axes,point);
            transform.rotation=Quaternion.LookRotation(Float(math.mul(axes,look)),
                Float(math.mul(axes,top)));
            lens.fieldOfView=(float)fov;
            lens.nearClipPlane=(float)math.clamp(clearance*.009,.06,40000);
        }

        internal bool DrivingSurvey;
        void SurveyInput(Keyboard k,Mouse m)
        {
            if(DrivingSurvey) return;
            var rig=Navigator;
            if(k.oKey.wasPressedThisFrame) rig.Orbit(default);
            if(k.tabKey.wasPressedThisFrame) folded=!folded;
            int Axis(Key a,Key b)=>(k[a].isPressed?1:0)-(k[b].isPressed?1:0);
            double3 keys=new(Axis(Key.D,Key.A),(k.spaceKey.isPressed?1:0)-(k.ctrlKey.isPressed?1:0),Axis(Key.W,Key.S));
            double2 look=default,pan=default;
            double wheel=0;
            if(m!=null)
            {
                var cursor=m.position.ReadValue();
                bool over=!hide && (QuietObservation?
                    UnityEngine.EventSystems.EventSystem.current && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject():
                    cursor.x<382*UiScale && Screen.height-cursor.y<(folded?149:758)*UiScale);
                if(!over)
                {
                    double2 delta=(float2)m.delta.ReadValue();
                    if(m.rightButton.isPressed) look=delta*rig.Sensitivity;
                    if(m.middleButton.isPressed) pan=delta/Screen.height;
                    wheel=math.clamp(m.scroll.y.ReadValue(),-10,10);
                    if(math.abs(wheel)>5) wheel=math.sign(wheel);
                    if(m.leftButton.wasPressedThisFrame)
                    {
                        var dir=(double3)(float3)lens.ScreenPointToRay(cursor).direction;
                        warning=rig.Pick(math.mul(math.transpose(Snapshot[earth].Rotation.Axes),dir))?"":"Вне поверхности";
                    }
                }
            }
            if(math.any(keys!=0)||math.any(look!=0)||math.any(pan!=0)||wheel!=0) location="";
            rig.Step(Time.unscaledDeltaTime,keys,look,pan,wheel,k.shiftKey.isPressed);
        }

        void ReadPoint()
        {
            var p=Navigator.Point("");
            int i=0;
            foreach(double x in new[]{p.lat,p.lon,p.agl,p.bearing,p.tilt,p.fov})
                boxes[i++]=x.ToString("G14",CultureInfo.InvariantCulture);
        }

        void Visit(Viewpoint p,bool fly)
        {
            if(!p.Valid){warning="Проверь координаты, высоту и FOV";return;}
            if(fly) Navigator.Fly(p,flySeconds);else Navigator.Go(p);
            location=p.name;warning="";
            if(!fly) ReadPoint();
        }

        void SurveyPanel()
        {
            var r=Navigator;
            var here=r.Point("");
            Fill(new Rect(18,18,358,folded?124:732),Panel);
            Fill(new Rect(18,18,358,2),Mint);
            Text(33,28,320,"Э Л И Р И Я    /    "+methods[(int)r.Mode]+"      "+GroundQuality,16,Mint,true);
            Text(33,54,324,$"{here.lat:F4}°   {here.lon:F4}°     {r.Clearance:N1} м",16,White);
            Text(33,80,330,$"{r.Speed:N1} м/с    ×{r.Gain:F2}    {location}",14,White);
            Text(33,106,327,r.Limited?"Предел высоты  •  1 м":warning!=""?warning:"Tab  Панель      H  Скрыть      M  Карта",14,Dim);
            if(folded) return;
            for(int i=0;i<3;i++)
                if(Button(32+111*i,143,105,methods[i],(int)r.Mode==i)) r.SetMode((ExploreMode)i);
            Text(33,180,329,"ПКМ  Обзор    ЛКМ  Цель    СКМ  Панорама",14,Dim);
            Text(33,203,329,"WASD    Space / Ctrl    Shift    P  Пауза",14,Dim);
            if(Button(32,233,128,"Сглаживание",r.Smooth)) r.Smooth=!r.Smooth;
            Text(171,237,80,"Мышь",14,White);
            r.Sensitivity=GUI.HorizontalSlider(new Rect(235,245,120,18),(float)r.Sensitivity,.03f,.5f);
            for(int i=0;i<6;i++)
            {
                int x=33+110*(i%3),y=273+54*(i/3);
                Text(x,y,108,captions[i],13,Dim);
                GUI.SetNextControlName("survey"+i);
                boxes[i]=GUI.TextField(new Rect(x,y+21,103,30),boxes[i],22,entry);
            }
            if(Button(32,387,105,"Считать")) ReadPoint();
            void Enter(bool fly)
            {
                double Number(int i)=>double.TryParse(boxes[i].Replace(',','.'),NumberStyles.Float,
                    CultureInfo.InvariantCulture,out double v)?v:double.NaN;
                Visit(new Viewpoint("Точка",Number(0),Number(1),Number(2),Number(3),Number(4),Number(5)),fly);
            }
            if(Button(143,387,105,"Перейти")) Enter(false);
            if(Button(254,387,105,r.Flying?"Стоп":"Лететь"))
            {
                if(r.Flying)r.Stop();else Enter(true);
            }
            Text(33,426,132,$"Перелёт  {flySeconds:F0} с",14,White);
            flySeconds=GUI.HorizontalSlider(new Rect(172,437,183,18),flySeconds,2,60);
            for(int i=0;i<9;i++)
                if(Button(32+111*(i%3),459+36*(i/3),105,Preset(i).name)) Visit(Preset(i),false);
            GUI.SetNextControlName("surveyMark");
            bookmarkTitle=GUI.TextField(new Rect(33,578,207,31),bookmarkTitle,24,entry);
            if(Button(248,577,111,"Сохранить") && !string.IsNullOrWhiteSpace(bookmarkTitle))
            {
                var p=r.Point(bookmarkTitle.Trim());
                book.items.Add(p);selectedMark=book.items.Count-1;
                location=p.name;book.Write(Scoped(MarkKey));PlayerPrefs.Save();
            }
            if(book.items.Count>0)
            {
                int size=book.items.Count;
                if(Button(33,619,39,"‹")) selectedMark=(selectedMark+size-1)%size;
                if(Button(320,619,39,"›")) selectedMark=(selectedMark+1)%size;
                var mark=book.items[selectedMark];
                Text(78,622,237,mark.name,15,Mint,true,TextAnchor.MiddleCenter);
                if(Button(32,658,105,"Открыть")) Visit(mark,false);
                if(Button(143,658,105,"Лететь")) Visit(mark,true);
                if(Button(254,658,105,"Удалить"))
                {
                    book.items.RemoveAt(selectedMark);selectedMark=0;book.Write(Scoped(MarkKey));PlayerPrefs.Save();location="";
                }
            }
            if(Button(32,702,160,"Луны Элирии")) Map(ObservatoryMode.Satellites);
            if(Button(199,702,160,"Фокус   F6")) Focus("elyria");
            inputSurvey=Exploring && GUI.GetNameOfFocusedControl().StartsWith("survey",StringComparison.Ordinal);
        }
    }
}
