using System;
using System.Linq;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool globeChooser;
        SurveyPass globeTrial;
        bool trialFinished;
        public bool PreviewingSurvey=>scienceOpen && labPage==LabPage.Globe && globeTrial!=null;
        public int PreviewSamples=>globeTrial?.Rig.Records.Count??0;

        int SurveyBody(string id)
        {
            for(int i=0;i<Catalogue.Count;i++)if(Catalogue[i].Orbit!=null && Catalogue[i].Id==id)return i;
            return -1;
        }

        void SwitchWorld(int index)
        {
            if(Catalogue[index].Orbit==null)return;
            globeChooser=false;
            globeBody=Catalogue[index].Id;
            int layer=new PlanetScienceProfile(Catalogue[index]).Mapped?0:
                Array.FindIndex(surveyChannels,c=>c.Sensor==K.Gravimeter);
            for(int i=Research.Items.Count-1;i>=0;i--)
            {
                var r=Research.Items[i].Data;
                if(r.body!=globeBody || !SurveyGrid.Supports(r.kind))continue;
                layer=Array.FindIndex(surveyChannels,c=>c.Sensor==r.kind);break;
            }
            SelectLayer(layer,true);
        }

        // Keep the keyboard sequence and the chooser in the same orbital order.
        IEnumerable<int> SurveyChildren(int parent=-1)
        {
            return Enumerable.Range(0,Catalogue.Count)
                .Where(i=>Catalogue[i].Orbit!=null && (parent<0
                    ? Catalogue[Catalogue[i].Parent].Orbit==null : Catalogue[i].Parent==parent))
                .OrderBy(i=>Catalogue[i].Orbit.A);
        }

        void SurveyTitle(RectTransform root,bool allowSelection)
        {
            int index=SurveyBody(globeBody);
            var b=Catalogue[index];
            if(allowSelection)
            {
                void Step(int delta)
                {
                    var worlds=SurveyChildren().SelectMany(i=>SurveyChildren(i).Prepend(i)).ToArray();
                    int here=Array.IndexOf(worlds,index);
                    if(here>=0)SwitchWorld(worlds[(here+delta+worlds.Length)%worlds.Length]);
                }
                ui.Tool(root,"ChevronLeft",971,57,()=>Step(-1),"Предыдущий мир");
                ui.Tool(root,"ChevronRight",1413,57,()=>Step(1),"Следующий мир");
                ui.Hit(root,"Выбрать мир",997,19,390,75,()=>{globeChooser=true;uiDirty=true;},null,"Планеты и спутники");
                ui.Icon(root,"ChevronDown",1355,57,19,Secondary);
            }
            ui.Photo(root,b.Id,1035,29,55);
            ui.CaptionAt(root,b.Name,1099,57,235,26,null,700,Middle);
            if(globeTrial!=null)ui.CaptionAt(root,"Пробный виток    /    Без записи в архив",509,69,425,18,Warning,700);
        }

        void SurveyChooser(RectTransform root)
        {
            ui.Hit(root,"Закрыть список миров",0,0,1920,1080,CloseGlobe);
            ui.Image(root,null,0,0,1920,1080,new Color(Ink.r,Ink.g,Ink.b,.92f));
            ui.CaptionAt(root,"Миры Аурелиса",144,96,1000,34,null,700);
            ui.Tool(root,"X",1759,96,CloseGlobe,"Назад");
            int planet=0;
            foreach(int i in SurveyChildren())
            {
                var b=Catalogue[i];
                var tile=ui.Panel(root,140+415*(planet%4),170+407*(planet/4),393,385,CardArt);
                int world=i;
                ui.Photo(tile,b.Id,128,24,136);
                ui.CaptionAt(tile,b.Name,10,199,373,23,b.Id==globeBody?OaTheme.Focus:OaTheme.Text,700,Middle);
                ui.Hit(tile,"Мир "+b.Id,8,7,377,228,()=>SwitchWorld(world));
                int y=247;
                foreach(int j in SurveyChildren(i))
                {
                    var moon=Catalogue[j];
                    int sat=j;
                    ui.Photo(tile,moon.Id,39,y+6,44);
                    ui.CaptionAt(tile,moon.Name,103,y+28,241,18,moon.Id==globeBody?OaTheme.Focus:Secondary);
                    ui.Hit(tile,"Мир "+moon.Id,22,y,349,56,()=>SwitchWorld(sat));
                    y+=61;
                }
                planet++;
            }
        }

        void TrialControl(RectTransform root,Channel c)
        {
            int index=SurveyBody(globeBody);
            var body=Catalogue[index];
            bool trial=globeTrial!=null;
            string issue=SurveyWorlds.Limitation(body,c.Sensor,new PlanetScienceProfile(body).Mapped);
            void StartPass()
            {
                if(trial){globeTrial=null;globePick=-1;uiDirty=true;return;}
                var craft=c.Sensor==K.Magnetometer?CompassVehicle():ResearchVehicle();
                var stage=VehiclePlan.Compile(craft.Drawing).Stages[0];
                var worlds=ScienceSurfaces(elyria.Atlas);
                globeTrial=new SurveyPass(Snapshot,index,stage,c.Sensor,worlds,Venets.Up);
                trialFinished=false;
                globePick=-1;
                globePose.Aim(globeTrial.Rig.Site.Latitude,globeTrial.Rig.Site.Longitude);
                uiDirty=true;
            }
            ui.Button(root,trial?"К реальным данным":"Пробный виток",46,843,431,59,issue!=null&&!trial?null:StartPass,
                false,trial?"FolderOpen":"Orbit",false,"Отдельный расчёт по орбите без наград и записи в журнал");
            string description=issue??"Посмотри, что измерит прибор за виток. Архив останется прежним.";
            if(trial)
            {
                var pass=globeTrial;
                description=pass.Reason??$"Расчёт на высоте от {pass.Low/1000:N0} до {pass.High/1000:N0} км. Без влияния на полёт, очки и запасы.";
            }
            var info=Paragraph(root,description,61,922,393,107,17);
            if(issue!=null || trial && globeTrial.Reason!=null)info.color=Warning;
        }

        void SurveyOrbitStep(PlanetSurvey survey,SurveyInk ink,Action refresh)
        {
            var demo=globeTrial;
            if(demo==null || trialFinished || globeChooser || globeLayers || globePick>=0)return;
            demo.Advance(12);
            survey.Rebuild(demo.Rig.Archive,demo.Rig);
            ink.SetVerticesDirty();
            refresh?.Invoke();
            trialFinished=demo.Done;
        }
    }
}
