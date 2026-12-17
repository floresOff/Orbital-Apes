using System;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void OpenBudget()
        {
            programMessage=null;
            backWindow=window;
            OpenWindow(Window.Budget);
        }

        static string Coins(long value)=>$"{value:N0} БК";

        void BuildBudget(RectTransform p)
        {
            var c=Career;
            var grants=c.Fund;
            bool bay=InRoom && Center.RoomId==0 && Workbench!=null;
            var quote=bay?new LaunchQuote(Drawing):default;
            ui.CaptionAt(p,c.Name,29,133,623,19,Lavender,700);
            ui.CaptionAt(p,Coins(c.Balance),27,187,618,37,OaTheme.Focus,700);
            ui.CaptionAt(p,bay?"Стоимость выкатки    /    "+Coins(quote.Total):"Банкоины    /    Счёт программы",30,238,625,17,Secondary);
            void Amount(string key,string label,float y,Color? tone=null)
            {
                ui.CaptionAt(p,key,30,y,443,17,Secondary);
                ui.CaptionAt(p,label,461,y,197,18,tone,700,TextAnchor.MiddleRight);
            }
            if(bay)
            {
                Amount("Детали и сборка",Coins(quote.Hardware),296);
                Amount("Заправка",Coins(quote.Fuel),342);
                Amount("Подготовка площадки",Coins(quote.Pad),388);
                ui.Rule(p,27,420,633);
                bool enough=c.Balance>=quote.Total;
                Amount(enough?"Останется после выкатки":"Не хватает",Coins(Math.Abs(c.Balance-quote.Total)),457,
                    enough?Success:Warning);
                if(c.Shortfall==0)Paragraph(p,"До выкатки можно бесплатно менять конструкцию и заправку. Возврат к уже оплаченному аппарату бесплатный.",
                    30,497,623,95,16);
            }
            else
            {
                Amount("Стартовый грант",Coins(SpaceProgram.Seed),284);
                Amount($"Исследования    ·    {grants.Archive.Points} × {ScienceFund.PerPoint}",Coins(grants.Research),325);
                Amount($"Новые районы по приборам    ·    {grants.Areas} × {ScienceFund.PerSector}",Coins(grants.Cartography),366);
                Amount("Резервная поддержка",Coins(c.Support),407);
                Amount($"Выкатки    ·    {c.Launches}",Coins(-c.Expenses),448);
                ui.Rule(p,27,477,633);
                if(c.Shortfall==0)Paragraph(p,"Фонд платит за очки науки. Первый замер в каждом районе приносит доплату для каждого типа прибора.",
                    30,499,623,90,16);
            }
            if(programMessage!=null)ui.CaptionAt(p,programMessage,30,593,630,16,Lavender);
            if(c.Shortfall>0)
            {
                ui.CaptionAt(p,"Резерв фонда",30,516,296,16,Secondary);
                ui.CaptionAt(p,"Доступно   +"+Coins(c.Shortfall),30,548,296,18,null,700);
                ui.Button(p,$"Пополнить до {Coins(SpaceProgram.Reserve)}",342,504,317,57,()=>
                {
                    programMessage=c.Refill()?"Резерв получен":c.Error;
                    uiDirty=true;
                },false,"Plus");
            }
            ui.Button(p,"Сохранить программу",29,622,348,57,()=>CheckpointProgram(),false,"Save");
            ui.Button(p,"Готово",395,622,264,57,Back);
        }

        void ProgramEntry(RectTransform sheet)
        {
            if(Career==null)
            {
                ui.Rule(sheet,30,458,630);
                ui.CaptionAt(sheet,"Карьера",30,500,630,21,null,700);
                ui.CaptionAt(sheet,"Строй на гранты. Исследуй любые миры.",30,545,630,17,Secondary);
                ui.Button(sheet,"Мои программы",30,594,630,59,ProgramList,false,"FolderOpen");
            }
            else
            {
                ui.Button(sheet,"Счёт и сохранение",30,481,630,58,OpenBudget,false,"Save");
                ui.Button(sheet,"Мои программы",30,565,630,58,ProgramList,false,"FolderOpen");
            }
        }
    }
}
