using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        readonly struct Channel
        {
            public readonly K Sensor;
            public readonly string Name,Unit,Hint;
            public readonly bool Slope;
            public Channel(K sensor,string name,string unit,string description,bool slope=false)
            {Sensor=sensor;Name=name;Unit=unit;Hint=description;Slope=slope;}
        }
        static readonly Channel[] surveyChannels={
            new(K.Radar,"Высота поверхности","м","H2 видит рельеф и поверхность воды с высоты до 250 км."),
            new(K.Thermometer,"Температура воздуха","°C","Термометр измеряет воздух на высоте полёта. В вакууме ждёт возвращения в атмосферу."),
            new(K.Radar,"Уклон суши","°","H2 измеряет местный уклон. Над водой данных об уклоне дна нет.",true),
            new(K.Barometer,"Давление","Па","Давление воздуха на высоте полёта."),
            new(K.Densimeter,"Плотность воздуха","кг/м³","Плотность газа на высоте прибора."),
            new(K.Anemometer,"Ветер","м/с","Скорость ветра относительно поверхности на высоте замера."),
            new(K.Gravimeter,"Гравитация","м/с²","Модель учитывает массу мира и расстояние до центра. На одной высоте притяжение везде одинаково."),
            new(K.Radiometer,"Свет Аурелиса","Вт/м²","Прямой поток в момент замера с учётом затенения."),
            new(K.Magnetometer,"Магнитное поле","мкТл","Тестовая модель поля. Сравнивай высоту и качество сигнала."),
            new(K.VacuumGauge,"Остаточный газ","Па","Вакуумметр работает при давлении не выше 1 000 Па.")
        };
        LabPage globeReturn;
        readonly GlobePose globePose=new();
        int globeChannel,globePick=-1;
        bool globeDirect,globeLayers,globeGrid,globeFollow;
        string globeBody;

        void OpenPlanetSurvey()
        {
            globeDirect=!scienceOpen;
            if(globeDirect)
            {
                if(!AtCenter || overlay || stageDesk)return;
                atLaboratory=true;
                scienceOpen=true;
                hide=false;
            }
            globeReturn=labPage;
            globeChooser=globeLayers=globeFollow=false;
            globePick=-1;
            var flight=atLaboratory?null:Payload;
            globeBody=flight?.Site.Body.Id??PlanetScienceProfile.Home;
            int layer=0;
            if(flight!=null)
            {
                int best=-1;
                for(int i=0;i<surveyChannels.Length;i++)
                {
                    K k=surveyChannels[i].Sensor;
                    if(flight.Bus.First(k)==null)continue;
                    int score=flight.Mapping(k)?4:k==K.Radar?3:flight.Blocked(k)==null?2:1;
                    if(score<=best)continue;
                    best=score;layer=i;
                }
            }
            else
            {
                for(int i=Research.Items.Count-1;i>=0;i--)
                {
                    var r=Research.Items[i].Data;
                    if(!SurveyGrid.Supports(r.kind) || SurveyBody(r.body)<0)continue;
                    globeBody=r.body;
                    layer=Array.FindIndex(surveyChannels,c=>c.Sensor==r.kind);
                    break;
                }
            }
            SelectLayer(layer,true);
            labPage=LabPage.Globe;
        }

        void SelectLayer(int index,bool centre=false)
        {
            globeTrial=null;
            globeChannel=index;
            globeLayers=false;
            globePick=-1;
            if(centre)
            {
                globeGrid=globeBody!=PlanetScienceProfile.Home;
                var flight=atLaboratory?null:Payload;
                if(flight!=null)globePose.Aim(flight.Site.Latitude,flight.Site.Longitude);
                else
                {
                    globePose.Aim(11,-83);
                    for(int i=Research.Items.Count-1;i>=0;i--)
                    {
                        var r=Research.Items[i].Data;
                        if(r.body!=globeBody || r.kind!=surveyChannels[index].Sensor)continue;
                        globePose.Aim(r.latitude,r.longitude);break;
                    }
                }
            }
            uiDirty=true;
        }

        void CloseGlobe()
        {
            if(globeChooser){globeChooser=false;uiDirty=true;return;}
            if(globeLayers){globeLayers=false;uiDirty=true;return;}
            if(globePick>=0){globePick=-1;uiDirty=true;return;}
            if(globeTrial!=null){globeTrial=null;uiDirty=true;return;}
            if(globeDirect)CloseScience();
            else {labPage=globeReturn;uiDirty=true;}
        }

        void GlobeKeys(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame){CloseGlobe();return;}
            if(k.ctrlKey.isPressed && k.spaceKey.wasPressedThisFrame && !atLaboratory)Clock.Toggle();
        }

        void PlanetDesk()
        {
            SkyBackdrop();
            var root=FitBoard(page,W,H);
            if(globeChooser){SurveyChooser(root);return;}
            var channel=surveyChannels[globeChannel];
            var survey=new PlanetSurvey(globeBody,channel.Sensor,channel.Slope);
            var flight=atLaboratory?null:Payload;
            if(globeTrial!=null)survey.Rebuild(globeTrial.Rig.Archive,globeTrial.Rig);
            else survey.Rebuild(Research,flight);
            bool home=globeBody==PlanetScienceProfile.Home;
            if(home && !researchRelief)researchRelief=ScienceMap.Relief(elyria.Atlas);
            var field=OaControls.Node(root,"Обзор съёмки",518,86,1348,868);
            field.gameObject.AddComponent<RectMask2D>();
            var globe=OaControls.Node(field,"Глобус",0,0,1348,868).gameObject.AddComponent<SurveyGlobe>();
            var ink=OaControls.Node(field,"Результаты",0,0,1348,868).gameObject.AddComponent<SurveyInk>();
            ink.raycastTarget=false;
            ink.Survey=survey;
            ink.Globe=globe;
            ink.Grid=globeGrid;
            if(globePick>=0 && survey[globePick].Reading==null)globePick=-1;
            ink.Selected=globePick;
            globe.Pose=globePose;
            globe.Relief=home?researchRelief:null;
            globe.Overlay=ink;
            globe.Point=id=>
            {
                if(globePick==id && !globeLayers)return;
                globePick=id;
                globeLayers=false;
                globeFollow=false;
                uiDirty=true;
            };
            var back=ui.Panel(root,46,38,413,72,TileArt);
            ui.Tool(back,"ArrowLeft",36,36,CloseGlobe,"Назад    Esc");
            ui.CaptionAt(back,"Планетарная съёмка",83,36,308,22,null,700);
            SurveyTitle(root,atLaboratory);
            var dock=ui.Panel(root,1638,39,232,64,TileArt);
            ui.Tool(dock,"Minus",33,32,()=>globe.Magnify(-1),"Отдалить");
            var zoom=ui.CaptionAt(dock,"",57,32,57,16,null,600,Middle);
            ui.Tool(dock,"Plus",138,32,()=>globe.Magnify(1),"Приблизить");
            ui.Tool(dock,"Globe",196,32,()=>{globePose.Aim(globePose.Latitude,globePose.Longitude);globe.Redraw();globe.Moved();},"Весь глобус");
            ui.Button(root,"Сетка",1712,967,158,51,()=>{globeGrid=!globeGrid;ink.Grid=globeGrid;ink.SetVerticesDirty();},
                false,"LayoutGrid",false,"Параллели и меридианы");
            ui.CaptionAt(root,"Вращай мышью    /    Масштаб колесом    /    Нажми на замер для подробностей",524,992,891,17,Secondary,500,Middle);

            var cursor=ui.Icon(field,"Crosshair",0,0,33,OaTheme.Text).rectTransform;
            cursor.gameObject.SetActive(flight!=null);
            UnityEngine.UI.Text followText=null;
            var follow=flight==null?null:ui.Button(root,"К аппарату",1440,967,252,51,()=>
            {
                globeFollow=!globeFollow;
                if(globeFollow){globePose.Aim(flight.Site.Latitude,flight.Site.Longitude,globePose.Zoom);globe.Redraw();}
                Status();
            },false,"LocateFixed");
            followText=follow?follow.GetComponentInChildren<UnityEngine.UI.Text>():null;
            void Status()
            {
                zoom.text=globePose.Zoom.ToString("0.#")+"×";
                if(followText)followText.text=globeFollow?"Отпустить":"К аппарату";
            }
            Status();
            globe.Moved=()=>{globeFollow=false;Status();};
            if(flight!=null && home)SurveyPassControls(root);

            SurveySidebar(root,channel,survey,flight,out var onSamplesChanged);
            if(globeLayers)LayerMenu(root,flight);
            if(globeTrial!=null)
            {
                onInstrument+=()=>SurveyOrbitStep(survey,ink,onSamplesChanged);
                return;
            }
            int old=flight?.Revision??-1,count=Research.Items.Count;
            bool scanning=flight?.Mapping(channel.Sensor)==true;
            bool available=flight?.Bus.First(channel.Sensor)!=null;
            onTelemetry+=()=>
            {
                if(flight!=null && flight.Site.Body.Id!=globeBody && SurveyBody(flight.Site.Body.Id)>=0)
                {
                    globeBody=flight.Site.Body.Id;
                    SelectLayer(globeChannel,true);return;
                }
                if(count!=Research.Items.Count || old!=(flight?.Revision??-1))
                {
                    if(scanning!=(flight?.Mapping(channel.Sensor)==true) || available!=(flight?.Bus.First(channel.Sensor)!=null))
                    {uiDirty=true;return;}
                    count=Research.Items.Count;
                    old=flight?.Revision??-1;
                    var before=globePick<0?default:survey[globePick];
                    survey.Rebuild(Research,flight);
                    if(globePick>=0 && (!ReferenceEquals(before.Reading,survey[globePick].Reading) ||
                        before.OnBoard!=survey[globePick].OnBoard)){uiDirty=true;return;}
                    onSamplesChanged?.Invoke();
                    ink.SetVerticesDirty();
                }
                if(flight==null)return;
                if(globeFollow && (Math.Abs(globePose.Latitude-flight.Site.Latitude)>.12/globePose.Zoom ||
                    Math.Abs(globePose.Longitude-flight.Site.Longitude)>.12/globePose.Zoom))
                {
                    globePose.Aim(flight.Site.Latitude,flight.Site.Longitude,globePose.Zoom);globe.Redraw();
                }
                var pos=globePose.Face(flight.Site.Latitude,flight.Site.Longitude);
                cursor.gameObject.SetActive(pos.z>0 && flight.Site.Body.Id==globeBody && !flight.Broken);
                cursor.anchoredPosition=globe.Project(pos)+new Vector2(-16.5f,16.5f);
            };
        }
    }
}
