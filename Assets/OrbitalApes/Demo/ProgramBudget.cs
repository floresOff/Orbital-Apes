using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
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

        void BillValue(Transform p,string label,long amount,float x,float y,float width,Color? tone=null)
        {
            ui.CaptionAt(p,label,x,y,width-177,17,Secondary);
            ui.CaptionAt(p,Coins(amount),x+width-173,y,173,19,tone??OaTheme.Text,700,TextAnchor.MiddleRight);
        }

        void DrawInvoice(RectTransform p)
        {
            var quote=new LaunchQuote(Drawing);
            long balance=Career.Balance-quote.Total;
            bool affordable=balance>=0;
            AgencyTile(p,"На счёте","Gem",Coins(Career.Balance),0,0,350);
            AgencyTile(p,"Стоимость выкатки","Rocket",Coins(quote.Total),370,0,376,Accent);
            AgencyTile(p,affordable?"Останется":"Не хватает",affordable?"Check":"CircleAlert",
                Coins(Math.Abs(balance)),766,0,354,affordable?Success:Danger);
            AgencyHeading(p,"Scale","Расчёт    /    "+draftName,0,184,515);
            BillValue(p,"Детали",quote.Hardware,0,247,509);
            BillValue(p,"Сборка    ·    "+quote.Parts+" дет.",quote.Assembly,0,303,509);
            BillValue(p,"Заправка",quote.Fuel,0,359,509);
            BillValue(p,"Подготовка площадки",quote.Pad,0,415,509);
            ui.Rule(p,0,454,509);
            BillValue(p,"Итого",quote.Total,0,490,509,Accent);
            var card=ui.Panel(p,549,160,571,366,Strip);
            AgencyHeading(card,"Parts","Стоимость деталей",24,40,470);
            var parts=LaunchDrawing.parts.GroupBy(part=>part.Spec).Select(group=>{
                var spec=group.First().Spec;
                long sum=group.Sum(part=>LaunchQuote.HardwarePrice(part,LaunchDrawing));
                return (title:spec.Code+"   "+spec.Name+(group.Count()>1?"  × "+group.Count():""),sum);
            }).OrderByDescending(item=>item.sum).ToArray();
            if(parts.Length==0)ui.CaptionAt(card,"Добавь детали в цехе",24,112,515,18,Secondary);
            var body=ui.Scroll(card,22,78,527,262,Math.Max(250,parts.Length*49));
            if(parts.Length>5)ui.ScrollGrip(body.GetComponentInParent<UnityEngine.UI.ScrollRect>(),505,6,250);
            for(int i=0;i<parts.Length;i++)
                BillValue(body,parts[i].title,parts[i].sum,3,23+49*i,493);
            var need=Career.Needs(quote);
            if(Career.Technology.Missing(quote) is { } project)
            {
                ui.CaptionAt(p,"Нужна разработка   ·   "+project.Title+"    /    "+project.Codes,1,578,778,18,Warning);
                ui.Button(p,"К разработке",835,550,285,54,()=>FocusTree(project),false,"Network");
            }
            else if(Career.Missing(quote)!=Kit.None)
            {
                ui.CaptionAt(p,"Для доработки нужен стенд. Можно вернуть штатную деталь.",1,578,778,18,Warning);
                ui.Button(p,"К испытаниям",835,550,285,54,()=>ProjectsFor(Career.Missing(quote)),false,"Wrench");
            }
            else if(need!=GroundService.None)
            {
                ui.CaptionAt(p,NeedsMessage(need,quote),1,578,778,18,Warning);
                ui.Button(p,"Вложения",835,550,285,54,()=>InspectWorks(need),false,"Wrench");
            }
            else
            {
                ui.CaptionAt(p,$"Космодром готов   ·   {quote.Mass/1000:F1} т    /    {quote.Height:F1} м    /    {quote.Parts} дет.",1,578,777,18,Secondary);
                if(quote.Contains(ModuleKind.Cabin))
                {
                    var pilot=ui.Hit(p,"Экипаж выкатки",784,550,336,54,CrewDesk,Strip,"Назначить на следующую выкатку");
                    Portrait(pilot.transform,Career.Assigned,9,6,42);
                    ui.CaptionAt(pilot.transform,Career.Assigned.Name,62,27,230,17,null,700);
                    ui.Icon(pilot.transform,"ChevronRight",310,27,20,Lavender);
                }
                else ui.Button(p,"К финансам",868,550,252,54,OpenFinances,false,"ChartSpline");
            }
        }

        void OpenStatement(int index=-1)
        {
            ledgerFilter=0;
            ledgerPick=index;
            ShowAgency(AgencyPage.Statement);
        }

        void DrawFinances(RectTransform p)
        {
            var c=Career;
            AgencyTile(p,"Доступно","Gem",Coins(c.Balance),0,0,370,OaTheme.Focus);
            AgencyTile(p,"Поступления","ArrowDownRight",Coins(c.Receipts),390,0,355);
            AgencyTile(p,"Расходы","ArrowUpRight",Coins(c.Expenses),765,0,355);
            var graph=ui.Panel(p,0,158,546,364,Strip);
            AgencyHeading(graph,"ChartNoAxesCombined","Баланс после операции",24,41,390);
            int count=c.Payments;
            int first=Math.Max(0,count-10);
            long max=0;
            for(int i=first;i<count;i++)max=Math.Max(max,c.Payment(i).remaining);
            ui.CaptionAt(graph,Coins(max),24,96,338,16,Secondary);
            ui.Rule(graph,24,120,498);
            ui.Rule(graph,24,206,498);
            ui.Rule(graph,24,292,498);
            float step=498f/Math.Max(6,count-first);
            for(int i=first;i<count;i++)
            {
                int id=i;
                var entry=c.Payment(i);
                float height=max>0?172f*entry.remaining/max:0;
                var hit=ui.Hit(graph,"Операция "+(id+1),24+(i-first)*step,110,step,236,()=>OpenStatement(id),
                    null,BookingName(entry)+"    "+CashChange(entry.amount)+"\nОстаток   "+Coins(entry.remaining));
                float w=step*.54f;
                ui.Image(hit.transform,null,(step-w)/2,182-height,w,Mathf.Max(1,height),i==count-1?OaTheme.Focus:Lavender);
                ui.CaptionAt(hit.transform,(id+1).ToString("00"),0,208,step,15,Secondary,600,TextAnchor.MiddleCenter);
            }
            AgencyHeading(p,"FileChartLine","Источники средств",592,188,492);
            var f=c.Fund;
            BillValue(p,"Стартовый грант",SpaceProgram.Seed,592,232,522);
            BillValue(p,"Очки науки    × "+f.Archive.Points,f.Research,592,276,522);
            BillValue(p,"Новые районы    × "+f.Areas,f.Cartography,592,320,522);
            BillValue(p,"Поддержка фонда",c.Support,592,364,522);
            BillValue(p,"Возврат оборудования",c.Sum(AccountKind.Reuse),592,408,522);
            BillValue(p,"Первые достижения",c.Sum(AccountKind.Milestone),592,452,522);
            BillValue(p,"Контракты и премии",c.Sum(AccountKind.Contract)+c.Sum(AccountKind.Bonus),592,496,522);
            ui.CaptionAt(p,"Выбери столбец, чтобы открыть операцию.",0,577,673,17,Secondary);
            ui.Button(p,"История операций",798,550,322,54,()=>OpenStatement(),false,"ListTree");
        }

        static string BookingName(ProgramPayment bill)=>bill.kind switch
        {
            AccountKind.Endowment=>"Стартовый грант",
            AccountKind.Science=>"Фонд исследований",
            AccountKind.Support=>"Резервная поддержка",
            AccountKind.LegacyRollouts=>"Прошлые выкатки",
            AccountKind.Rollout=>"№ "+bill.launch.ToString("00")+"    "+(string.IsNullOrEmpty(bill.name)?"Выкатка":bill.name),
            AccountKind.Reuse=>"Возврат    /    № "+bill.launch.ToString("00"),
            AccountKind.Recruit=>"Найм    /    "+bill.name,
            AccountKind.Course=>"Курс    /    "+bill.name,
            AccountKind.Facility or AccountKind.Trial=>bill.name,
            AccountKind.Contract or AccountKind.Milestone=>bill.name,
            AccountKind.Bonus=>"Премия    /    "+bill.name,
            _=>"Операция"
        };

        static string BookingIcon(AccountKind kind)=>kind switch
        {
            AccountKind.Science=>"Microscope",AccountKind.Support=>"ShieldCheck",
            AccountKind.Facility=>"Warehouse",AccountKind.Trial=>"FlaskConical",
            AccountKind.Recruit or AccountKind.Course=>"UsersRound",
            AccountKind.Contract=>"ClipboardCheck",AccountKind.Bonus=>"Plus",AccountKind.Milestone=>"BadgeCheck",
            AccountKind.Rollout or AccountKind.LegacyRollouts=>"Rocket",AccountKind.Reuse=>"Parachute",_=>"Gem"
        };

        void DrawStatement(RectTransform p)
        {
            void Filter(string label,int key,float x,float width)
            {
                ui.Button(p,label,x,0,width,48,()=>{
                    ledgerFilter=key;ledgerPick=-1;uiDirty=true;
                },false,null,key==ledgerFilter);
            }
            Filter("Все",0,0,110);Filter("Доходы",1,120,136);Filter("Расходы",2,266,141);
            var ids=new List<int>();
            for(int i=Career.Payments-1;i>=0;i--)
                if(ledgerFilter==0 || (Career.Payment(i).amount>0)==(ledgerFilter==1))ids.Add(i);
            int index=ids.IndexOf(ledgerPick);
            if(index<0 && ids.Count>0){index=0;ledgerPick=ids[0];}
            const int size=6;
            int first=index/size*size;
            void Move(int i){ledgerPick=ids[i];uiDirty=true;}
            ui.Button(p,"",477,0,52,48,first>0?()=>Move(first-size):null,false,"ChevronLeft",false,"Более свежие").name="Назад по журналу";
            ui.Button(p,"",537,0,52,48,first+size<ids.Count?()=>Move(first+size):null,false,"ChevronRight",false,"Более ранние").name="Дальше по журналу";
            for(int i=first;i<Math.Min(ids.Count,first+size);i++)
            {
                int slot=i;
                int id=ids[i];
                var bill=Career.Payment(id);
                var row=ui.Hit(p,"Проводка "+(id+1),0,74+77*(i-first),591,68,()=>Move(slot),index==i?Active:Strip);
                ui.Icon(row.transform,BookingIcon(bill.kind),30,34,22,index==i?Accent:Secondary);
                ui.CaptionAt(row.transform,BookingName(bill),59,34,330,18,null,700);
                ui.CaptionAt(row.transform,CashChange(bill.amount),393,34,175,18,bill.amount>0?Success:OaTheme.Text,700,
                    TextAnchor.MiddleRight);
            }
            if(index<0)
                ui.CaptionAt(p,"Операций пока нет",0,140,590,19,Secondary);
            else
            {
                ui.CaptionAt(p,$"Операции   {first+1} – {Math.Min(first+size,ids.Count)}   из   {ids.Count}",
                    1,581,572,17,Secondary);
                DrawReceipt(ui.Panel(p,627,0,493,524,Strip),Career.Payment(ledgerPick));
            }
            ui.Button(p,"К финансам",817,552,302,52,OpenFinances,false,"ArrowLeft");
        }

        void DrawReceipt(RectTransform p,ProgramPayment b)
        {
            AgencyHeading(p,BookingIcon(b.kind),BookingName(b),25,48,447);
            ui.CaptionAt(p,CashChange(b.amount),24,117,445,34,b.amount>0?Success:OaTheme.Text,700);
            ui.Rule(p,24,164,445);
            if(b.kind==AccountKind.Rollout)
            {
                BillValue(p,"Детали",b.hardware,24,210,445);
                BillValue(p,"Сборка",b.assembly,24,268,445);
                BillValue(p,"Заправка",b.fuel,24,326,445);
                BillValue(p,"Площадка",b.pad,24,384,445);
            }
            else
            {
                string description=b.kind switch
                {
                    AccountKind.Science=>$"За полученные данные и анализ. Фонд платит {ScienceFund.PerPoint} БК за очко и "+
                        $"{ScienceFund.PerSector} БК за новый район для каждого типа прибора. Поступления объединяются до следующей записи.",
                    AccountKind.LegacyRollouts=>$"Всего выкаток в старой версии — {b.launch}. В сохранении есть их общая сумма без разбивки по деталям.",
                    AccountKind.Support=>"Резерв помогает запустить следующий аппарат после потери предыдущего. Это безвозмездная помощь.",
                    AccountKind.Reuse=>"После мягкого возвращения Венец компенсирует 45% стоимости уцелевших деталей капсулы. Расходы на топливо и работы не возмещаются.",
                AccountKind.Trial=>"Стендовое испытание и внедрение. Модификация доступна в цехе на совместимых деталях. Стоимость изготовления включается в смету каждой ракеты.",
                AccountKind.Recruit=>"Подготовка места и включение в отряд. Назначить на следующую выкатку можно в разделе «Экипаж».",
                AccountKind.Course=>"Занятия в лётной школе. Новый навык действует со следующей выкатки.",
                    AccountKind.Facility=>"Оборудование введено в строй. Подробности и управление доступны в инфраструктуре Венца. Абонентской платы нет.",
                    AccountKind.Contract=>"Выплата за выполненный контракт. Условия и итоги останутся в истории заказов.",
                    AccountKind.Bonus=>"Премия за дополнительную задачу по контракту. Основная сумма записана отдельно.",
                    AccountKind.Milestone=>"Государственная программа. Выплата за первое достижение начислена независимо от контрактов.",
                    _=>"Первоначальное финансирование программы. Потрать его на свои первые запуски или исследования."
                };
                Paragraph(p,description,24,201,440,209,18);
            }
            ui.Rule(p,24,435,445);
            BillValue(p,"После операции",b.remaining,24,478,445,OaTheme.Focus);
        }
    }
}
