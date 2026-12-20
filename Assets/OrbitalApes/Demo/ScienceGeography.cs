using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using Note=OrbitalApes.Demo.FieldNotes;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        Texture2D researchRelief;
        RectTransform recordLayer,locationLayer;
        int researchZoom=1;

        void Locations(bool show,ScienceReading pick=null)
        {
            if(!recordLayer)return;
            if(!show)
            {
                if(locationLayer)locationLayer.gameObject.SetActive(false);
                labPage=LabPage.Archive;
                recordLayer.gameObject.SetActive(true);
                if(pick!=null && pick!=selectedReading)
                {
                    unreadOnly=false;
                    ReadPacket(pick);
                }
                return;
            }
            if(selectedReading==null)return;
            labPage=LabPage.Locations;
            if(!locationLayer)
            {
                locationLayer=OaControls.Node(page,"География",0,0,W,H);
                DrawLocations();
            }
            recordLayer.gameObject.SetActive(false);
            locationLayer.gameObject.SetActive(true);
        }
        bool currentTrip;

        // One projection and one relief cache for the profile card and full chart.
        // On uncharted worlds only draw the graticule and real coordinates.
        ScienceMap ReadingMap(RectTransform panel,ScienceReading r,IReadOnlyList<Finding> readings,
            float left,float top,float width,int zoom,out RawImage picture)
        {
            float height=width*.5f;
            var plane=OaControls.Node(panel,"Поверхность",left,top,width,height);
            picture=plane.gameObject.AddComponent<RawImage>();
            picture.raycastTarget=false;
            var map=OaControls.Node(panel,"Измерения",left,top,width,height).gameObject.AddComponent<ScienceMap>();
            map.Entries=readings;
            map.Focus=r;
            picture.uvRect=map.SetArea(zoom);
            if(r.body==PlanetScienceProfile.Home)
            {
                if(!researchRelief)researchRelief=ScienceMap.Relief(elyria.Atlas);
                picture.texture=researchRelief;
            }
            else picture.color=Ink;
            return map;
        }

        void ShowReadingSite(RectTransform panel,Finding f,float width,float y,float end)
        {
            float size=Mathf.Min(width-60,2*(end-y));
            float top=y+(end-y-size*.5f)*.5f;
            var map=ReadingMap(panel,f.Data,new[]{f},(width-size)*.5f,top,size,1,out _);
            map.raycastTarget=false;
            ui.Hit(panel,"Место замера",26,top,width-52,end+49-top,()=>
            {
                researchZoom=1;
                currentTrip=plotTime;
                Locations(true);
            },null,"Показать место измерения во весь экран");
        }

        void DrawLocations()
        {
            var r=selectedReading??Research.Items.LastOrDefault()?.Data;
            if(r==null){ChangeSciencePage(LabPage.Archive);return;}
            var readings=Research.Items.Where(item=>r.SameChannel(item.Data) && (!currentTrip || item.Data.flight==r.flight))
                .OrderBy(item=>item.Data.Instant.Total).ToList();
            int index=readings.FindIndex(f=>f.Data.id==r.id);
            if(index<0){ChangeSciencePage(LabPage.Archive);return;}
            var spec=PartSpec.Get(r.kind);
            var rule=OrbitalApes.Celestial.Experiment.For(r.kind);
            float h=H-154,w=W-620;
            var panel=ui.Panel(locationLayer,32,126,w,h,CardArt);
            ui.Icon(panel,"Globe",44,42,29,Lavender);
            ui.CaptionAt(panel,r.name+"    /    "+spec.Name,79,42,w-600,23,null,700);
            ui.Button(panel,currentTrip?"Один полёт":"Все полёты",w-503,18,202,48,()=>
            {
                currentTrip=!currentTrip;
                locationLayer.gameObject.SetActive(false);
                Destroy(locationLayer.gameObject);
                locationLayer=null;
                Locations(true);
            },false,"Rocket",currentTrip);
            Action<int> ScaleMap=null;
            ui.Tool(panel,"Minus",w-248,42,()=>{ScaleMap(Math.Max(1,researchZoom/4));},"Отдалить");
            var factor=ui.CaptionAt(panel,researchZoom+"×",w-213,42,72,17,null,700,Middle);
            ui.Tool(panel,"Plus",w-111,42,()=>{ScaleMap(Math.Min(16,4*researchZoom));},"К выбранному замеру");
            ui.Tool(panel,"Map",w-45,42,()=>{ScaleMap(1);},"Весь мир");
            float width=Mathf.Min(w-66,2*(h-276)),height=width*.5f;
            float left=(w-width)*.5f,top=(h-height)/2-36;
            var map=ReadingMap(panel,r,readings,left,top,width,researchZoom,out var picture);
            string Lon(double a)
            {
                if(a>180)a-=360;
                if(a<-180)a+=360;
                return a.ToString("+0.#;-0.#;0")+"°";
            }
            var west=ui.CaptionAt(panel,Lon(map.West),left,top+height+28,192,15,Secondary);
            var middle=ui.CaptionAt(panel,Lon(map.Mid),w*.5f-100,top+height+28,200,15,Secondary,600,Middle);
            var east=ui.CaptionAt(panel,Lon(map.West+360/map.Zoom),w-left-203,top+height+28,203,15,Secondary,600,TextAnchor.MiddleRight);
            ScaleMap=zoom=>
            {
                researchZoom=zoom;
                factor.text=zoom+"×";
                picture.uvRect=map.SetArea(zoom);
                west.text=Lon(map.West);
                middle.text=Lon(map.Mid);
                east.text=Lon(map.West+360/map.Zoom);
                map.SetVerticesDirty();
            };
            map.Low=readings.Min(f=>f.Data.value);
            map.High=readings.Max(f=>f.Data.value);
            ui.Image(panel,null,left,h-103,13,13,Accent);
            ui.CaptionAt(panel,"Мин.   "+Note.Number(map.Low)+" "+rule.Unit,left+24,h-96,258,17,Lavender,600);
            ui.Image(panel,null,left+307,h-103,13,13,Warning);
            ui.CaptionAt(panel,"Макс.   "+Note.Number(map.High)+" "+rule.Unit,left+331,h-96,259,17,Warning,600);
            ui.CaptionAt(panel,$"Наблюдений   {readings.Count:N0}",w-left-272,h-96,272,18,null,700,TextAnchor.MiddleRight);
            ui.CaptionAt(panel,"Точки показывают место под аппаратом. Выбери точку или листай замеры по времени.",left,h-45,width,17,Secondary);
            var card=ui.Panel(locationLayer,W-564,126,532,h,CardArt);
            ui.CaptionAt(card,"Точка наблюдения",25,40,325,23,null,700);
            var position=ui.CaptionAt(card,$"{index+1}  /  {readings.Count}",339,40,164,18,Lavender,600,TextAnchor.MiddleRight);
            ui.Rule(card,26,79,480);
            var place=ui.CaptionAt(card,Note.Area(r),25,119,480,19,Lavender,600);
            var coordinates=ui.CaptionAt(card,Note.Coordinates(r.latitude,r.longitude),25,164,481,21,null,700);
            var date=ui.CaptionAt(card,$"{Note.Height(r.altitude)}    /    AE0   {r.Instant.Total:N2} с",25,207,484,17,Secondary);
            ui.Rule(card,25,244,480);
            ui.CaptionAt(card,rule.Channel+(r.kind==ModuleKind.Telescope?"   ·   "+r.targetName:""),25,290,484,18,Secondary);
            var reading=ui.CaptionAt(card,Note.Number(r.value)+" "+rule.Unit,25,343,482,32,OaTheme.Focus,700);
            var sky=ui.CaptionAt(card,$"Высота Аурелиса   {r.solarElevation:F1}°",25,398,481,18);
            ui.Rule(card,25,438,480);
            var selected=readings[index];
            var notes=Paragraph(card,selected.Studied?Note.Insight(r,selected.Material):Note.Hint(r.kind),25,470,484,h-640,18);
            void Go(int i)
            {
                if(i<0 || index==i)return;
                index=i;
                var entry=readings[i];
                map.Focus=r=entry.Data;
                position.text=$"{index+1}  /  {readings.Count}";
                place.text=Note.Area(r);
                coordinates.text=Note.Coordinates(r.latitude,r.longitude);
                date.text=$"{Note.Height(r.altitude)}    /    AE0   {r.Instant.Total:N2} с";
                reading.text=Note.Number(r.value)+" "+rule.Unit;
                sky.text=$"Высота Аурелиса   {r.solarElevation:F1}°";
                notes.text=entry.Studied?Note.Insight(r,entry.Material):Note.Hint(r.kind);
                ScaleMap(researchZoom);
            }
            map.Select=entry=>Go(readings.FindIndex(f=>f.Data==entry));
            void Move(int dir)=>Go((index+dir+readings.Count)%readings.Count);
            ui.Button(card,"Раньше",22,h-154,235,52,()=>Move(-1),false,"ChevronLeft");
            ui.Button(card,"Позже",270,h-154,235,52,()=>Move(1),false,"ChevronRight");
            ui.Button(card,"Открыть запись",22,h-86,484,59,()=>Locations(false,r),true,"FolderOpen");
        }
    }
}
