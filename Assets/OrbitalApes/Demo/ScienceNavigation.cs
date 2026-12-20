using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;

namespace OrbitalApes.Demo
{
    // A backdrop is not a full-screen selectable competing with its own dialog.
    internal sealed class ScienceBackdrop : MonoBehaviour,IPointerClickHandler
    {
        public Action Dismiss;
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left)Dismiss?.Invoke();
        }
    }

    public sealed partial class AurelisView
    {
        bool extraScience;

        // Only the active destination gets a filled tab. Counts are labels,
        // never part of a button's identity or of the simulation state.
        Label ScienceLink(Transform parent,string title,string glyph,float x,float y,float width,
            Action action,bool active=false,string id=null,bool count=false)
        {
            var b=ui.Hit(parent,id??title,x,y,width,48,action,active?Active:null).transform;
            ui.Icon(b,glyph,23,24,21,active?OaTheme.Text:Secondary);
            ui.CaptionAt(b,title,44,24,width-(count?93:54),18,
                active?OaTheme.Text:Secondary,active?700:600);
            return count?ui.CaptionAt(b,"",width-48,24,36,16,
                active?OaTheme.Text:Secondary,700,TextAnchor.MiddleRight):null;
        }

        void FlightScienceLinks(RectTransform bar)
        {
            ScienceLink(bar,"Приборы","Gauge",327,17,147,()=>ChangeSciencePage(LabPage.Sensors),
                labPage is LabPage.Sensors or LabPage.Programs);
            var held=ScienceLink(bar,"На борту",OaSymbols.Memory,480,17,180,()=>ChangeSciencePage(LabPage.Cargo),
                labPage==LabPage.Cargo,count:true);
            var stored=ScienceLink(bar,"Архив",OaSymbols.Archive,666,17,165,()=>ChangeSciencePage(LabPage.Archive),
                labPage is LabPage.Archive or LabPage.Locations,count:true);
            ScienceLink(bar,"Открытия","Network",837,17,164,()=>ChangeSciencePage(LabPage.Knowledge),
                labPage==LabPage.Knowledge);
            ScienceLink(bar,"Ещё","Ellipsis",1007,17,112,ShowScienceTools,extraScience || labPage==LabPage.Projects);
            int records=-1,archive=-1;
            string Count(int n)=>n>999?"999+":n.ToString();
            onTelemetry+=()=>
            {
                if(Payload==null)return;
                if(records!=Payload.Records.Count)held.text=Count(records=Payload.Records.Count);
                if(archive!=Research.Items.Count)stored.text=Count(archive=Research.Items.Count);
            };
        }

        void GroundScienceLinks(RectTransform bar,float x,float y)
        {
            bool studio=labPage==LabPage.Studio;
            void OpenLab()
            {
                if(studio){Studio(StudioTab.Lab);return;}
                var d=labPage==LabPage.Knowledge?Research.Graph.Find(inspected):
                    selectedReading==null?null:Research.Graph.Relevant(selectedReading,studioId);
                if(d!=null)StudioItem(d);else Studio(StudioTab.Lab);
            }
            ScienceLink(bar,"Лаборатория","Atom",x,y,201,OpenLab,studio);
            ScienceLink(bar,"Глобус","Globe",x+207,y,137,OpenPlanetSurvey,id:studio?"Глобус":"Съёмка");
            ScienceLink(bar,"Снимки",OaSymbols.Gallery,x+350,y,145,()=>ShowPictures(),id:studio?"Снимки":"Галерея");
            ScienceLink(bar,"Архив",OaSymbols.Archive,x+501,y,138,()=>
                ChangeSciencePage(LabPage.Archive,labPage is LabPage.Archive or LabPage.Locations?selectedReading:null),
                labPage is LabPage.Archive or LabPage.Locations);
            ScienceLink(bar,"Блокнот",OaSymbols.Notebook,x+645,y,151,()=>OpenNotebook());
            ScienceLink(bar,"Ещё","Ellipsis",x+805,y,119,ShowScienceTools,
                extraScience || labPage is LabPage.Projects or LabPage.Knowledge);
        }

        void ShowScienceTools()
        {
            extraScience=true;
            uiDirty=true;
        }

        void HideScienceTools()
        {
            extraScience=false;
            uiDirty=true;
        }

        void MoreScience()
        {
            // Modal tools cannot accidentally send or erase a packet below.
            foreach(Transform child in page)
            {
                if(!child.TryGetComponent<CanvasGroup>(out var group))group=child.gameObject.AddComponent<CanvasGroup>();
                group.interactable=false;
            }
            var shade=ui.Image(page,null,0,0,W,H,new Color(.03f,.03f,.05f,.66f));
            shade.raycastTarget=true;
            shade.gameObject.AddComponent<ScienceBackdrop>().Dismiss=HideScienceTools;
            int n=atLaboratory?2:labPage==LabPage.Sensors?3:4;
            int h=107+n*89;
            var box=ui.Panel(page,W*.5f-278,(H-h)*.5f,556,h,CardArt);
            ui.CaptionAt(box,"Инструменты",28,43,445,25,null,700);
            ui.Icon(box,"X",511,43,23,Secondary);
            ui.Hit(box,"Закрыть инструменты",487,20,48,46,HideScienceTools,null,"Назад");
            float y=83;
            void Option(string title,string icon,string text,Action go)
            {
                var cell=ui.Hit(box,title,20,y,516,81,()=>
                {
                    HideScienceTools();
                    go();
                },SecondaryButton).transform;
                ui.Icon(cell,icon,36,41,27);
                ui.CaptionAt(cell,title,72,26,408,19,null,700);
                ui.CaptionAt(cell,text,72,55,416,16,Secondary);
                ui.Icon(cell,"ChevronRight",485,41,18,Secondary);
                y+=89;
            }
            if(!atLaboratory)
            {
                Option("Блокнот",OaSymbols.Notebook,"Мой вопрос, приборы и записи",()=>OpenNotebook());
                Option("Снимки",OaSymbols.Gallery,"Галерея, объекты и спектры",()=>ShowPictures());
                if(labPage!=LabPage.Sensors)Option("Съёмка","Globe","Карта измерений и съёмка по пути",OpenPlanetSurvey);
            }
            else Option("Открытия","Network","Все связи между наблюдениями",()=>ChangeSciencePage(LabPage.Knowledge));
            Option("Идеи","MessageCircleQuestion","Что можно сравнить в своих данных",()=>ChangeSciencePage(LabPage.Projects));
        }
    }
}
