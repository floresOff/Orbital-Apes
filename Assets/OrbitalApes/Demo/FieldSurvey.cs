using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly double[] surveyRanges={25,50,100,150,250,350,500,650,800,1000,1500,2500,5000,7500,10000,15000,25000,50000,100000,150000,250000,500000,750000,1000000,1500000,2000000,3000000,4000000,6000000,10000000,15000000,25000000,50000000,100000000,150000000,250000000,500000000};
        static readonly double[] surveyCircles={25,100,500,2000,10000};
        const int RadarRows=8;
        RadarSurvey radar;
        BodyDefinition radarWorld;
        int radarPick,radarPage,radarZoom,radarCircle=1;
        string radarNote;
        bool radarFlight,radarDirect;
        LabPage radarFrom;
        static string LengthText(double metres)=>metres<1000?$"{metres:N1} м":$"{metres/1000:N2} км";
        static string HeadingText(SurfaceLeg leg)=>leg.AzimuthDegrees is double a?$"{Math.Round(a,1)%360:000.0}°":"—";
        static string SurfaceName(ScienceReading r)=>r.water switch{0=>"Океан",2=>"Озеро",_=>"Суша"};

        void OpenRadar(ScienceReading r,string note=null)
        {
            if(!RadarSurvey.Accepts(r) || Research.Lookup(r.id)==null)return;
            int world=0;
            while(world<Catalogue.Count && Catalogue[world].Id!=r.body)world++;
            if(world==Catalogue.Count || Catalogue[world].Orbit==null)return;
            radarWorld=Catalogue[world];
            radarDirect=!scienceOpen;
            if(radarDirect)
            {
                if(Payload!=null)OpenScience(false);
                else if(LaunchLab && !overlay && !stageDesk)
                {
                    // Stored ground fix is also useful to a later craft without a laboratory.
                    atLaboratory=false;
                    scienceOpen=true;
                }
            }
            if(!scienceOpen)return;
            radarFrom=labPage;
            radarFlight=false;
            radarNote=note;
            labPage=LabPage.Radar;
            CentreRadar(r.id,r.id,true);
        }

        void CentreRadar(string centre,string selected,bool all=false)
        {
            var note=Journal.Find(radarNote);
            radar=new RadarSurvey(Research,centre,radarWorld.Radius,radarFlight,note);
            radarPick=radar.IndexOf(selected);
            if(radarPick<0)radarPick=radar.Origin;
            radarPage=radarPick/RadarRows;
            FitRadar(all);
        }

        void FitRadar(bool all)
        {
            double extent=all?radar.Span:radar.Points[radarPick].Leg.Metres;
            radarZoom=0;
            while(radarZoom<surveyRanges.Length-1 && surveyRanges[radarZoom]<extent*1.04)radarZoom++;
            uiDirty=true;
        }

        void PickRadar(int index)
        {
            if(index<0 || index>=radar.Points.Count || index==radarPick)return;
            radarPick=index;
            radarPage=index/RadarRows;
            if(radar.Points[index].Leg.Metres>surveyRanges[radarZoom])FitRadar(false);
            uiDirty=true;
        }

        bool ZoomRadar(int step)
        {
            int z=Mathf.Clamp(radarZoom+step,0,surveyRanges.Length-1);
            if(z==radarZoom)return false;
            radarZoom=z;
            return true;
        }

        void LeaveRadar()
        {
            radar=null;
            if(radarDirect)CloseScience();
            else {labPage=radarFrom;uiDirty=true;}
        }

        void RadarKeys(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame){LeaveRadar();return;}
            if(k.upArrowKey.wasPressedThisFrame)PickRadar(radarPick-1);
            if(k.downArrowKey.wasPressedThisFrame)PickRadar(radarPick+1);
            if(k.ctrlKey.isPressed && k.spaceKey.wasPressedThisFrame && !atLaboratory)Clock.Toggle();
        }

        void FieldDesk()
        {
            if(radar==null){ChangeSciencePage(LabPage.Archive);return;}
            if(atLaboratory)SkyBackdrop();
            else ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.7f)).raycastTarget=true;
            var root=FitBoard(page,W,H);
            var head=ui.Panel(root,46,36,416,75,TileArt);
            ui.Tool(head,"ArrowLeft",37,37,LeaveRadar,"Вернуться    Esc");
            ui.CaptionAt(head,"Разведка поверхности",80,37,316,23,null,700);
            var a=radar.Points[radar.Origin];
            var b=radar.Points[radarPick];
            var note=Journal.Find(radarNote);
            ui.Photo(root,radarWorld.Id,496,42,60);
            ui.CaptionAt(root,radarWorld.Name+"     /     Радиовысотомер H2",575,55,655,22,null,700);
            string track=note==null?"Порядок приёма в архиве":NoteLabel(note.Title,56);
            ui.CaptionAt(root,track,575,90,730,17,Secondary);
            ui.Button(root,"Открыть замер",1362,44,240,57,!atLaboratory && Payload==null?null:()=>
            {
                radar=null;
                ChangeSciencePage(LabPage.Archive,b.Data);
            },false,"FolderOpen");
            if(!atLaboratory)
            {
                var clock=ui.Button(root,"Пауза",1622,44,250,57,()=>{Clock.Toggle();uiDirty=true;},false,Clock.Paused?"Play-Bold":"Pause");
                var label=clock.GetComponentInChildren<UnityEngine.UI.Text>();
                onTelemetry+=()=>label.text=Clock.Paused?"Продолжить":Clock.Rate+"×    Пауза";
            }
            else ui.Button(root,"На карте мира",1622,44,250,57,()=>
            {
                radar=null;
                currentTrip=false;researchZoom=1;
                ChangeSciencePage(LabPage.Locations,b.Data);
            },false,"Map");
            var list=ui.Panel(root,46,141,416,883,CardArt);
            int count=radar.Points.Count;
            ui.CaptionAt(list,$"Замеры    {count:N0}",26,44,196,21,null,700);
            ui.Button(list,radarFlight?"Полёт А":"Все полёты",219,19,177,49,()=>
            {
                radarFlight=!radarFlight;
                CentreRadar(a.Data.id,b.Data.id,true);
            },false,null,radarFlight,"Показать только полёт опорной точки А в текущей подборке");
            ui.Rule(list,25,87,366);
            for(int i=0;i<RadarRows;i++)
            {
                int index=RadarRows*radarPage+i;
                if(index>=count)break;
                var point=radar.Points[index];
                var d=point.Data;
                bool selected=index==radarPick;
                var row=ui.Hit(list,"Пункт "+point.Number,14,100+86*i,388,79,()=>PickRadar(index),
                    selected?Active:null,FieldNotes.Coordinates(d.latitude,d.longitude)).transform;
                string tag=index==radar.Origin?"А":selected?"Б":"";
                string extra=d.water==1?$"Уклон {d.third:F1}°":d.waterDepth>0?"Глубина "+LengthText(d.waterDepth):"Отражение от воды";
                ui.CaptionAt(row,$"{point.Number:00}    {SurfaceName(d)}",19,23,176,19,null,700);
                ui.CaptionAt(row,LengthText(d.aux),211,23,156,18,null,600,TextAnchor.MiddleRight);
                ui.CaptionAt(row,extra,19,55,273,16,selected?OaTheme.Text:Secondary);
                ui.CaptionAt(row,tag,290,55,76,15,selected?OaTheme.Text:Lavender,700,TextAnchor.MiddleRight);
                if(Journal.Waypoint?.id==d.id)ui.Icon(row,"Target",315,55,19,selected?OaTheme.Text:OaTheme.Focus);
            }
            ui.Rule(list,25,796,366);
            ui.Button(list,"‹",24,813,74,49,radarPage==0?null:()=>{radarPage--;uiDirty=true;});
            ui.CaptionAt(list,$"{radarPage+1}     /     {(count+RadarRows-1)/RadarRows}",107,838,201,18,Secondary,600,Middle);
            ui.Button(list,"›",318,813,74,49,(radarPage+1)*RadarRows>=count?null:()=>{radarPage++;uiDirty=true;});
            FieldChart(root,a,b);
            FieldCard(root,a,b);
        }
    }
}
