using System.Linq;
using UnityEngine;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly ScienceProgram[] programs={ScienceProgram.Air,ScienceProgram.Orbit,ScienceProgram.Descent};
        bool planTransmit;

        void ProgramsDesk()
        {
            var lab=Payload;
            float w=1560,h=804;
            var panel=ui.Panel(page,(W-w)*.5f,126+(H-154-h)*.5f,w,h,CardArt);
            ui.CaptionAt(panel,"Программы измерений",39,50,510,25,null,700);
            ui.CaptionAt(panel,"Запуск заменит текущие серии. Неустановленные приборы пропускаются.",40,90,985,18,Secondary);
            ui.Button(panel,planTransmit?"Новые замеры в эфир":"Хранить на борту",1186,31,335,59,
                ()=>{planTransmit=!planTransmit;uiDirty=true;},false,planTransmit?OaSymbols.Upload:OaSymbols.Memory,planTransmit);
            for(int i=0;i<programs.Length;i++)
            {
                var job=programs[i];
                var card=ui.Panel(panel,29+506*i,144,490,532,TileArt);
                ui.CaptionAt(card,job.Name,22,43,444,23,null,700);
                Paragraph(card,job.Goal,22,87,441,115,18);
                ui.Rule(card,22,193,443);
                int active=0,number=0;
                double watts=0,rate=0;
                foreach(var (sensor,period) in job.Steps)
                {
                    bool fitted=lab.Bus.First(sensor)!=null;
                    var part=PartSpec.Get(sensor);
                    var rule=OrbitalApes.Celestial.Experiment.For(sensor);
                    if(fitted)
                    {
                        active++;
                        watts+=(double)rule.Joules/period;
                        rate+=(double)rule.KiB/period;
                    }
                    int y=225+36*number++;
                    ui.CaptionAt(card,part.Code,24,y,47,17,fitted?Success:Secondary,700);
                    ui.CaptionAt(card,part.Name,87,y,229,17,fitted?OaTheme.Text:Secondary);
                    ui.CaptionAt(card,fitted?$"Шаг   {period} с":"Отсутствует",308,y,156,16,Secondary,500,TextAnchor.MiddleRight);
                }
                bool ready=active>0 && lab.Bus.Capacity>0;
                ui.CaptionAt(card,!ready?active==0?"Нет подходящих приборов":"Установи батарею":
                    $"Приборы   {watts:F1} Вт    /    поток   {rate:F1} КиБ/с",24,418,438,17,ready?Lavender:Warning,600);
                ui.Button(card,"Запустить    ·    "+active+" из "+job.Steps.Count,20,456,450,54,ready?()=>
                {
                    if(job.Apply(lab,planTransmit)==0)return;
                    instrument=job.Steps.First(s=>lab.Bus.First(s.sensor)!=null).sensor;
                    ChangeSciencePage(LabPage.Sensors);
                }:null,true,"Play-Bold");
            }
            ui.CaptionAt(panel,"Средняя нагрузка при работе всех доступных приборов. Расход антенны считается отдельно.",
                34,722,1018,17,Secondary);
            ui.CaptionAt(panel,"Текущая серия продолжает работать при закрытой панели.",34,758,960,16,Secondary);
            ui.Button(panel,"Остановить все серии",1176,711,342,58,lab.Automatic?()=>
            {
                lab.StopAll();
                ChangeSciencePage(LabPage.Sensors);
            }:null,false,"Pause");
        }
    }
}
