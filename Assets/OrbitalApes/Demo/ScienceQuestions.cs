using System.Linq;
using UnityEngine;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        int projectIndex;

        void StudyQuestions()
        {
            var book=Research.Projects;
            float h=H-154;
            var list=ui.Panel(page,32,126,477,h,CardArt);
            ui.CaptionAt(list,"Идеи для сравнения",25,40,325,22,null,700);
            ui.CaptionAt(list,$"{book.Count(i=>i.Complete)} / {book.Count}",338,40,111,20,Success,700,TextAnchor.MiddleRight);
            float step=(h-99)/book.Count;
            for(int i=0;i<book.Count;i++)
            {
                int index=i;
                var entry=book[i];
                var pick=ui.Hit(list,entry.Title,15,79+i*step,447,step-7,
                    ()=>{projectIndex=index;uiDirty=true;},i==projectIndex?Active:SecondaryButton);
                float mid=step/2-3;
                ui.CaptionAt(pick.transform,PartSpec.Get(entry.Sensor).Code,18,mid,49,17,i==projectIndex?OaTheme.Text:Lavender,700);
                ui.CaptionAt(pick.transform,entry.Title,70,mid,303,18,null,600);
                if(entry.Complete)ui.Icon(pick.transform,"CircleCheck",407,mid,24,Success);
                else ui.CaptionAt(pick.transform,entry.Progress+" / 2",376,mid,52,16,null,600,Middle);
            }

            var goal=book[projectIndex];
            float w=W-565;
            var panel=ui.Panel(page,533,126,w,h,CardArt);
            var instrumentSpec=PartSpec.Get(goal.Sensor);
            ui.Photo(panel,"elyria",37,33,110);
            ui.CaptionAt(panel,instrumentSpec.Code+"     /     "+instrumentSpec.Name,174,64,w-473,19,Lavender,700);
            ui.CaptionAt(panel,goal.Title,173,110,w-458,32,null,700);
            ui.CaptionAt(panel,(goal.Complete?"Получено    +":"За анализ    +")+goal.Reward, w-299,88,254,21,
                goal.Complete?Success:Lavender,700,TextAnchor.MiddleRight);
            ui.Rule(panel,36,173,w-72);
            Paragraph(panel,goal.Question,39,204,w-78,99,23);
            float tiled=(w-100)/2;
            void Evidence(bool end,float x)
            {
                var done=end?goal.Second:goal.First;
                var entry=done??Research.Items.FirstOrDefault(f=>!f.Studied && (!f.Data.Physical || f.Material)
                    && goal.Supports(f.Data,end))?.Data;
                var tile=ui.Panel(panel,x,309,tiled,197);
                ui.Icon(tile,done!=null?"CircleCheck":entry!=null?OaSymbols.Part(goal.Sensor):"CircleDashed",37,37,24,done!=null?Success:Lavender);
                ui.CaptionAt(tile,end?goal.SecondStep:goal.FirstStep,63,37,tiled-84,18,null,700);
                ui.CaptionAt(tile,entry==null?"Нужна запись":FieldNotes.Value(entry)+"    /    "+FieldNotes.Height(entry.altitude),
                    26,87,tiled-52,22,entry==null?Secondary:OaTheme.Focus,600);
                if(entry!=null)ui.Button(tile,done!=null?"Открыть запись":"Перейти к анализу",19,125,tiled-38,50,
                    ()=>ChangeSciencePage(LabPage.Archive,entry),done==null,"FileChartLine");
                else if(!atLaboratory && Payload.Bus.First(goal.Sensor)!=null)
                    ui.Button(tile,"Открыть прибор",19,125,tiled-38,50,()=>
                    {
                        instrument=goal.Sensor;ChangeSciencePage(LabPage.Sensors);
                    },false,OaSymbols.Part(goal.Sensor));
                else ui.CaptionAt(tile,"Подходит прибор "+instrumentSpec.Code,26,150,tiled-52,17,Secondary);
            }
            Evidence(false,36);Evidence(true,64+tiled);
            ui.CaptionAt(panel,goal.Complete?"Вывод по измерениям":"Один из способов проверки",
                39,562,w-78,24,goal.Complete?Success:Lavender,700);
            Paragraph(panel,goal.Conclusion??"Передай или верни обе записи и проведи анализ каждой в архиве. Записи можно собирать в разных полётах. После второго анализа здесь появится вывод по твоим числам.",
                39,604,w-78,h-715,21);
            ui.Rule(panel,37,h-105,w-74);
            if(!goal.Complete)
                ui.CaptionAt(panel,"Для физических проб требуется доставка контейнера на Элирию",39,h-54,w-78,17,Secondary);
            else ui.Button(panel,"Сравнить результаты",36,h-85,307,58,()=>
            {
                ChangeSciencePage(LabPage.Archive,goal.Second);
                referenceReading=goal.First;
                plotTime=false;
            },true,"ChartScatter");
        }
    }
}
