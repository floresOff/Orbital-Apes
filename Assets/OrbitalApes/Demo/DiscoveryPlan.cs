using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // A pre-flight intention only. It never writes an invented lead to the archive.
        K? firstSensor;
        K? FirstGoal=>Research.Graph.Programs.Count==0?firstSensor:null;
        static string StarterSteps(K k)=>k switch
        {
            K.Gravimeter=>"Изучи два замера с разницей высот от 30 км.",
            K.Magnetometer=>"Сними три орбитальных сектора без тяги. Держи датчик подальше от двигателя и антенны.",
            _=>"Начни серию у старта. Второй замер сделай минимум на 2 км выше первого."
        };

        void ToWorkshop(Discovery d,K kind)
        {
            if(!AtCenter || !InRoom || Center.RoomId!=2 || (PortState.available&1)==0)return;
            if(d!=null && Research.Graph.Active!=d && !Research.Choose(d.Id))
            {
                uiDirty=true;
                return;
            }
            bool firstVisit=Workbench==null;
            CloseScience();
            SelectFacility(0);
            EnterFacility();
            CompleteTransition();
            if(firstVisit)LoadLab(kind==K.Magnetometer);
            firstSensor=d==null?kind:null;
            SciencePlan(true);
        }

        string WorkshopLabel(K k)=>Workbench!=null?"В цех   /   "+draftName:k==K.Magnetometer?"В цех с «Компасом»":"В цех со «Спектром»";

        void StudioEmpty(Transform root,bool journal)
        {
            if(selectionFilter.Active || journal)
            {
                var panel=ui.Panel(root,540,332,840,397,CardArt);
                ui.Icon(panel,journal?OaSymbols.Archive:"Search",420,73,54);
                ui.CaptionAt(panel,selectionFilter.Active?"В выборке нет исследований":"Пока нет выводов",44,154,752,32,null,700,Middle);
                Paragraph(panel,selectionFilter.Active?"Проверь фильтры мира, статуса, направления и поиска.":
                    "Зайди на доску и выбери готовую проверку. Даже опровергнутая гипотеза останется в журнале.",
                    67,205,706,90,21).alignment=Middle;
                ui.Button(panel,selectionFilter.Active?"Все исследования":"К доске",231,304,378,58,()=>
                {
                    selectionFilter=default;
                    Studio(StudioTab.Board);
                },true,"LayoutGrid");
                return;
            }
            if(!starterIdeas && studioTab!=StudioTab.Plan)
            {
                var panel=ui.Panel(root,164,203,1592,662,CardArt);
                PrintArt(panel,"probe",24,24,664,614,23);
                ui.CaptionAt(panel,"НАУЧНЫЙ ЦЕНТР    /    ВЕНЕЦ",761,110,713,17,Secondary);
                ui.CaptionAt(panel,"Свободная экспедиция",757,183,762,42,null,700);
                Paragraph(panel,"Установи прибор на аппарат. В полёте открой «Наука» и сними показания или включи съёмку по пути. Куда лететь и что изучать, решаешь ты.",
                    762,248,694,159,23);
                var own=Journal.Pinned;
                if(own!=null)ui.CaptionAt(panel,"Закреплено    ·    "+NoteLabel(own.Title,37),762,427,713,18,Lavender);
                string button=Journal.Pages.Count>0?"Мой блокнот":"Записать замысел";
                ui.Button(panel,Workbench==null?"Собрать с нуля":"Мой чертёж",758,478,345,66,FreeWorkshop,true,"Rocket");
                ui.Button(panel,button,1118,478,335,66,()=>OpenNotebook(),false,OaSymbols.Notebook);
                ui.Icon(panel,"FlaskConical",773,596,21,Secondary);
                ui.CaptionAt(panel,"Идеи для старта",801,596,371,18,Secondary);
                ui.Hit(panel,"Идеи для старта",753,570,264,52,()=>{starterIdeas=true;uiDirty=true;});
                return;
            }
            ui.Button(root,"К своим идеям",187,230,256,54,()=>Studio(StudioTab.Lab),false,"ArrowLeft");
            ui.CaptionAt(root,"Идеи для старта",540,260,840,32,null,700,Middle);
            void Trip(int i,string title,string illustration,K k,string goal)
            {
                var card=ui.Panel(root,188+i*521,337,502,538,CardArt);
                PrintArt(card,illustration,14,14,474,180);
                ui.CaptionAt(card,title,30,232,443,25,null,700);
                var part=PartSpec.Get(k);
                ui.CaptionAt(card,part.Code+"   /   "+part.Name,31,277,441,18,OaTheme.Focus,700);
                Paragraph(card,goal,31,317,441,66,20);
                Paragraph(card,StarterSteps(k),31,388,441,67,17);
                ui.Button(card,part.Code+"    /    "+WorkshopLabel(k),24,459,454,56,()=>ToWorkshop(null,k),false,OaSymbols.Part(k));
            }
            Trip(0,"Слои воздуха","air",K.Densimeter,"Как быстро разрежается воздух при подъёме?");
            Trip(1,"Сила притяжения","probe",K.Gravimeter,"Постоянно ли ускорение свободного падения?");
            Trip(2,"Карта поля","aurora",K.Magnetometer,"Как меняется тестовое поле вдоль орбиты?");
            ui.CaptionAt(root,Workbench==null?"Передай записи по радио или верни капсулу. В архиве проанализируй серию.":
                "В цехе откроется твой чертёж. Проверь приборы перед стартом. Образцы аппаратов есть в папке проектов.",
                160,922,1600,20,Lavender,600,Middle);
        }

        void StudyPlan(Transform root,Discovery d)
        {
            var r=d.Source.First;
            bool bench=d.Grants!=0;
            var preview=ui.Panel(root,46,242,506,685,CardArt);
            PrintArt(preview,Illustration(d),14,14,478,286);
            ui.CaptionAt(preview,d.Title,30,344,446,26,null,700);
            Paragraph(preview,d.Question,30,394,446,117,21);
            ui.Rule(preview,30,507,446);
            ui.CaptionAt(preview,IndexBook.Code(d)+"     /     "+StatusOf(d),32,550,448,18,Hue(d));
            ui.Button(preview,"К доске наблюдений",27,602,452,55,()=>Studio(StudioTab.Board,d),false,"LayoutGrid");
            GlobeCard(root,d,919,544,237);
            ui.CaptionAt(root,d.Progress,602,858,628,19,OaTheme.Focus,600,Middle);
            var right=ui.Panel(root,1287,242,588,685,CardArt);
            if(bench || d.Resolved)
            {
                ui.CaptionAt(right,bench?"Стендовое испытание":"Вывод сохранён",31,54,517,25,null,700);
                Paragraph(right,d.Conclusion??d.Conditions,31,120,518,196,22);
                if(d.Resolved)
                {
                    Paragraph(right,"Проверь исходные записи или выбери продолжение на карте открытий.",31,328,518,104,20);
                    ui.Button(right,"Прочитать вывод",27,603,534,54,()=>Studio(StudioTab.Journal,d),true,"BookOpenCheck");
                }
                else StudioAction(right,d,27,603,534);
                return;
            }

            var sensor=r.kind;
            VehicleDrawing drawing=Workbench!=null?LaunchDrawing:
                (sensor==K.Magnetometer?CompassVehicle():ResearchVehicle()).Drawing;
            bool valid=VehiclePlan.TryCompile(drawing,out var stage,out _,out _);
            const double range=200000;
            var light=new StellarLight(Snapshot,Snapshot["elyria"].Position,-1,false);
            var kit=new ScienceManifest(drawing,valid?stage:null,0,light.Flux,range,Research.LinkEquipment);
            string craft=Workbench!=null?draftName:sensor==K.Magnetometer?"Компас-01":"Спектр-03";
            var pane=OaControls.Node(right,"Комплектация",29,0,532,555);
            MissionReport(pane,d,kit);
            ui.CaptionAt(right,craft+"   /   "+(valid?"Старт   ·   связь до 200 км":"Черновик   ·   проверь сборку"),
                32,559,530,16,valid?Secondary:Warning,600,Middle);
            ui.Button(right,WorkshopLabel(sensor),27,603,534,54,()=>ToWorkshop(d,sensor),true,"Rocket",false,
                "Записать цель программы и открыть расчёт в цехе");
        }
    }
}
