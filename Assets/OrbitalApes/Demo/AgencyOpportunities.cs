using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void OpenQuestion(Discovery study)
        {
            if(!AtCenter || study==null || !CanEnterPort(2))return;
            PlayWorld();
            SelectFacility(2);
            EnterFacility();
            CompleteTransition();
            OpenStudio();
            if(scienceOpen)StudioItem(study,study.Ready?StudioTab.Lab:StudioTab.Plan);
        }

        string OrderAdvice(ContractTerms t,Agreement job)
        {
            if(t.Question)
            {
                var node=Research.Graph.Find(t.question);
                if(node==null)return "Восстанови научный архив этой программы.";
                if(node.Resolved)return node.Result==Verdict.Confirmed?
                    "Наблюдения подтвердили гипотезу.":"Гипотеза опровергнута. Это тоже результат.";
                if(node.Ready)return "Уже можно проверить. Фонд принимает и опровержение.";
                if(contractTab==1)
                {
                    if(InBay && Drawing!=null)
                    {
                        var kit=new ScienceManifest(LaunchDrawing,BuildPlan,0,0,200000,Research.LinkEquipment);
                        var check=new ResearchMissionPlanner(node,kit);
                        return !check.Installed?"В чертеже нет нужного прибора. "+node.Progress:
                            !check.Storage?"Добавь память для серии.":
                            !check.Powered?"Не хватает энергии на всю серию.":
                            !check.Retrieval?"Проверь доставку в капсуле или радиосвязь.":
                            !check.Quiet?check.Interference:"Комплект на старте готов. "+node.Progress;
                    }
                    return "Исследование    /    "+node.Progress;
                }
            }
            if(t.sectors>0 && contractTab==1)
                return "Новые секторы   "+Career.Sectors(job)+" / "+t.sectors+
                    "     ·     Изучено   "+Career.Inspected(job)+" / "+t.sectors;
            if(t.Research && contractTab==1)
            {
                if(t.sectors==0 && !t.Question && !string.IsNullOrEmpty(t.target))
                    return "Выбери цель на астрокамере. Доставка снимка и замера равнозначна.";
                return "Нужна новая запись в архиве. Срока нет.";
            }
            if(!string.IsNullOrEmpty(t.reason))return t.reason;
            return t.Research?"Нужна новая запись в архиве. Срока нет.":t.singleAttempt?
                "Одна выкатка. Потеря или замена аппарата завершит попытку. Можно начать заново.":
                "Учитывается полёт, начатый после подписания. Премия — за тот же рейс.";
        }

        void BoardNext(RectTransform p)
        {
            var offers=Career.Notices;
            foreach(var t in offers)
            {
                if(string.IsNullOrEmpty(t.reason))continue;
                AgencyHeading(p,t.icon,"Есть предложение    /    "+t.title,0,446,1090);
                ui.CaptionAt(p,NoteLabel(t.reason,92),0,493,1116,18,Secondary);
                return;
            }
            AgencyHeading(p,"Compass","Свободное исследование",0,447,680);
            ui.CaptionAt(p,Research.Items.Count==0?"Попробуй измерить давление на площадке и передать показание в Венец.":
                "Новый район и анализ данных приносят финансирование, даже если ты летишь по своему плану.",
                0,497,1114,19);
        }

        void RecommendedOrder()
        {
            SetBoard(0);
            foreach(var t in Career.Notices)if(!string.IsNullOrEmpty(t.reason)){orderKey=t.id;break;}
            ShowAgency(AgencyPage.Contracts);
        }
    }
}
