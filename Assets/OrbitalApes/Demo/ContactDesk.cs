using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        ContactWindow contact;
        readonly List<Specimen> outgoing=new();
        int contactPage;
        bool returnToLab,waitingForContact;
        LabPage contactOrigin;
        ScienceReading previousPacket;
        SimulationInstant acquisition;
        const int PassRows=4;

        static string AirTime(double value)
        {
            int s=(int)Math.Ceiling(Math.Max(0,value));
            if(s>=3600)return $"{s/3600} ч {s/60%60:00} мин";
            return $"{s/60:00}:{s%60:00}";
        }

        static string RadioSize(double kib)=>kib>=1024?$"{kib/1024:N2} МиБ":$"{kib:N1} КиБ";

        void OpenContact()
        {
            if(Payload==null || Payload.Broken)return;
            returnToLab=scienceOpen;
            contactOrigin=labPage;
            previousPacket=selectedReading;
            if(!returnToLab)
            {
                SuspendPartCards();
                OpenScience(false);
            }
            if(!scienceOpen)return;
            contactPage=0;
            ChangeSciencePage(LabPage.Contact);
            RecomputeContact();
        }

        void RecomputeContact()
        {
            EndContactWait();
            contact=Payload?.NextContact();
            uiDirty=true;
        }

        void EndContactWait()
        {
            if(!waitingForContact)return;
            if(Clock.Rate==100)Clock.SetRate(0);
            waitingForContact=false;
            uiDirty=true;
        }

        void ReleaseRadioWindow()
        {
            EndContactWait();
            outgoing.Clear();
            contact=null;
            previousPacket=null;
        }

        void LeaveContact()
        {
            if(returnToLab)ChangeSciencePage(contactOrigin,previousPacket);
            else CloseScience();
        }

        bool CanWaitForContact()=>contact!=null && contact.Fits(Payload) && LaunchLab && !recoveryMission &&
            ContactFlight.CanDrift && ContactFlight.Recovery.Phase==ReturnPhase.None &&
            (waitingForContact || contact.Open-contact.Elapsed(Payload.Site)>.02) && Payload.Bus.Link.State!=LinkState.Ready;

        void BeginContactWait()
        {
            if(!CanWaitForContact())return;
            double offset=contact.Open+Math.Min(.01,.1*contact.Duration);
            acquisition=SimulationInstant.FromSeconds(contact.Epoch.Total+(decimal)offset);
            waitingForContact=true;
            Clock.SetRate(100);
            uiDirty=true;
        }

        // Called only after FlightTime has applied the normal warp limits.
        // Never set the craft's state or send a packet from the forecast.
        SimulationInstant ClampToContact(SimulationInstant requested)
        {
            if(!waitingForContact)return requested;
            if(Clock.Rate!=100 || !scienceOpen || labPage!=LabPage.Contact || !CanWaitForContact())
            {
                bool holding=Clock.Rate==100;
                EndContactWait();
                if(!holding)return requested;
                Clock.Seek(Snapshot.Instant);
                return Snapshot.Instant;
            }
            if(requested.Total<acquisition.Total)return requested;
            EndContactWait();
            Clock.Seek(acquisition);
            return acquisition;
        }

        void ContactKeys(Keyboard keys)
        {
            if(keys.escapeKey.wasPressedThisFrame || keys.nKey.wasPressedThisFrame)LeaveContact();
            else if(keys.spaceKey.wasPressedThisFrame && keys.ctrlKey.isPressed)ToggleContactTime();
        }

        void ToggleContactTime()
        {
            if(waitingForContact)EndContactWait();
            else
            {
                if(Clock.Paused)Clock.SetRate(1);else Clock.SetRate(0);
                uiDirty=true;
            }
        }

        void ContactDesk()
        {
            var lab=Payload;
            if(contact==null || lab==null || lab.Broken){CloseScience();return;}
            if(waitingForContact && (!CanWaitForContact() || Clock.Rate!=100))EndContactWait();
            var pass=contact;
            bool valid=pass.Fits(lab);
            double age=pass.Elapsed(lab.Site);
            bool before=valid && age<pass.Open;
            bool waiting=waitingForContact;
            bool paused=Clock.Paused;
            int sent=lab.Sent;
            var p=ui.Panel(page,36,(H-838)*.5f,616,838,Sheet);
            p.name="Сеанс Венца";
            ui.Icon(p,"RadioTower",40,43,26,Lavender);
            ui.CaptionAt(p,"Связь с Венцом",70,43,282,24,null,700);
            var speed=ui.CaptionAt(p,"",342,43,138,16,Secondary,600,TextAnchor.MiddleRight);
            ui.Tool(p,paused?"Play-Bold":"Pause",512,43,ToggleContactTime,"Время    Ctrl + Пробел");
            ui.Tool(p,"X",574,43,LeaveContact,"Закрыть    Esc");
            ui.Rule(p,24,80,568);
            var lead=ui.CaptionAt(p,"",28,117,391,26,null,700);
            if(valid)
            {
                double high=0;
                for(int i=0;i<ContactWindow.Strips;i++)high=Math.Max(high,pass.LinkAt(i).Elevation);
                ui.CaptionAt(p,before?(pass.Truncated?"Окно от ":"Окно ")+AirTime(pass.Duration):$"Пик   {high:0.#}°",
                    418,117,170,17,Secondary,600,TextAnchor.MiddleRight);
            }
            var mode=ui.CaptionAt(p,"",28,154,551,16,Secondary,500);
            ContactTrace trace=null;
            if(valid)
            {
                var rect=OaControls.Node(p,"Высота над горизонтом",68,191,520,101);
                trace=rect.gameObject.AddComponent<ContactTrace>();
                trace.Window=pass;trace.raycastTarget=false;
                for(int i=0;i<4;i++)ui.CaptionAt(p,i*30+"°",16,291-i*33,43,14,Secondary,500,TextAnchor.MiddleRight);
                ui.CaptionAt(p,pass.Open>0?"Вход":"Начало прогноза",68,315,144,14,Secondary);
                ui.CaptionAt(p,"Высота над Венцом",220,315,217,14,Secondary,500,Middle);
                ui.CaptionAt(p,pass.Truncated?"Предел прогноза":"Выход",433,315,155,14,Secondary,600,TextAnchor.MiddleRight);
            }
            else
            {
                ui.Icon(p,"RadioTower",76,239,60,Secondary);
                var reason=pass.Reason??"Прогноз устарел";
                ui.CaptionAt(p,reason,138,216,446,19,null,700);
                Paragraph(p,pass.Step>0 && !pass.Available?
                    $"Интервал поиска {AirTime(pass.Horizon)}. Можно оставить записи в очереди и вернуться позже.":
                    "Записи остаются на борту. Приём начнётся автоматически, когда появятся связь и питание.",
                    138,242,420,70,16);
            }

            ui.Rule(p,26,340,564);
            var ceiling=ui.CaptionAt(p,"",28,370,287,17,null,700);
            var power=ui.CaptionAt(p,"",314,370,275,16,Secondary,600,TextAnchor.MiddleRight);
            var hint=ui.CaptionAt(p,"",28,405,562,16,Secondary,500);
            bool waitOption=CanWaitForContact();
            ui.Button(p,waiting?"Прервать ожидание":waitOption?"Дождаться связи":"Обновить прогноз",
                24,433,283,50,waiting?EndContactWait:waitOption?BeginContactWait:RecomputeContact,
                waitOption && !waiting,waiting?"Pause":waitOption?"Play-Bold":"RotateCcw",false,
                waitOption?"Ускорить до 100× и остановиться при открытии канала. Выход отменит ожидание.":
                    "Пересчитать по текущей траектории и набору антенн");
            ui.Button(p,"Память аппарата",319,433,273,50,()=>ChangeSciencePage(LabPage.Cargo),false,OaSymbols.Memory);
            var list=ui.CaptionAt(p,"",28,523,399,18,null,700);
            lab.QueueView(outgoing);
            var order=outgoing.ToArray();
            int pages=Math.Max(1,(order.Length+PassRows-1)/PassRows);
            contactPage=Mathf.Clamp(contactPage,0,pages-1);
            if(pages>1)
            {
                ui.Button(p,"‹",430,505,42,38,contactPage>0?()=>{contactPage--;uiDirty=true;}:null);
                ui.CaptionAt(p,$"{contactPage+1} / {pages}",475,523,68,16,Secondary,600,Middle);
                ui.Button(p,"›",549,505,42,38,contactPage+1<pages?()=>{contactPage++;uiDirty=true;}:null);
            }
            if(order.Length==0)
            {
                ui.Icon(p,OaSymbols.Memory,305,605,32,Secondary);
                ui.CaptionAt(p,"Нет записей на отправку",22,654,570,19,null,700,Middle);
                ui.CaptionAt(p,"Выбери запись в памяти или добавь все сразу",22,690,570,16,Secondary,500,Middle);
            }
            for(int i=0;i<PassRows && contactPage*PassRows+i<order.Length;i++)
                PacketRow(p,order[contactPage*PassRows+i],contactPage*PassRows+i,548+i*51);
            ui.Rule(p,26,755,564);
            ui.Button(p,"Добавить все",24,772,275,44,()=>
            {
                lab.QueueAll();uiDirty=true;
            },false,OaSymbols.Upload,false,"Только данные. Содержимое проб нужно вернуть в капсуле.");
            ui.Button(p,lab.Relay?"Новые в очередь":"Сохранять на борту",310,772,282,44,()=>
            {
                lab.Relay=!lab.Relay;uiDirty=true;
            },false,null,lab.Relay,"Автоматическая постановка новых измерений в очередь передачи");

            onTelemetry+=()=>
            {
                if(Payload!=lab || contact!=pass)return;
                double t=pass.Elapsed(lab.Site);
                if(waitingForContact && Clock.Rate!=100)EndContactWait();
                double kib=lab.QueueView(outgoing);
                if(lab.Broken || outgoing.Count!=order.Length || lab.Sent!=sent ||
                   valid!=pass.Fits(lab) || valid && before!=(t<pass.Open) ||
                   waiting!=waitingForContact || paused!=Clock.Paused || waitOption!=CanWaitForContact())
                {
                    uiDirty=true;return;
                }
                speed.text=paused?"Пауза":$"{Clock.Rate}×";
                var link=lab.Bus.Link;
                var ready=link.State==LinkState.Ready;
                lead.text=valid?before?"До связи   "+AirTime(pass.Open-t):
                    (pass.Truncated?"На связи не менее   ":"До потери связи   ")+AirTime(pass.Close-t):
                    ready?"Венец на связи":"Нет связи";
                string range=$"{link.Distance/1000:N1} км";
                string live=ready?$"{PartSpec.Get(link.Antenna).Code}    ·    {link.Rate:N1} КиБ/с":
                    link.State==LinkState.Occulted?"Заслоняет "+link.Obstacle:RadioStatus();
                mode.text=live+"    /    "+range+$"    /    {link.Elevation:+0.0;-0.0;0}°";
                list.text=order.Length==0?"Очередь":$"В очереди    {order.Length}    /    {RadioSize(kib)}";
                if(valid)
                {
                    trace.Seek(before?-1:(float)((t-pass.Open)/pass.Duration));
                    var budget=pass.Budget(t,kib);
                    ceiling.text="За окно до "+RadioSize(budget.CapacityKiB);
                    power.text=order.Length==0?$"Заряд   {lab.Bus.Charge/3600:N2} Вт·ч":
                        $"Радио   {budget.TransmitJ/3600:N2} из {lab.Bus.Charge/3600:N2} Вт·ч";
                    bool shortage=budget.TransmitJ>lab.Bus.Charge;
                    hint.text=lab.Archive.Error!=null?"Архив не принимает данные":
                        lab.Bus.Capacity<=0?"Для передачи нужна батарея":
                        kib>budget.CapacityKiB?"Часть не успеет пройти. Выбери важную запись первой.":
                        shortage?"Без подзарядки батареи может не хватить.":
                        order.Length>0?"Очередь помещается при текущем заряде и без манёвров.":
                        $"Без манёвров    /    пик {pass.PeakRate:N1} КиБ/с";
                    hint.color=shortage || kib>budget.CapacityKiB || lab.Archive.Error!=null?Warning:Secondary;
                }
                else
                {
                    ceiling.text=$"Принято записей   {lab.Sent}";
                    power.text=$"Заряд   {lab.Bus.Charge/3600:N2} Вт·ч";
                    hint.text=RadioStatus();
                }
            };
        }

        void PacketRow(Transform parent,Specimen packet,int index,int y)
        {
            var lab=Payload;
            var data=packet.data;
            string name=data.Physical?"Паспорт пробы":PartSpec.Get(data.kind).Name;
            // The same subject can occur repeatedly, even at the same clock tick.
            int number=1;
            foreach(var record in lab.Records)
            {
                if(record==packet)break;
                number++;
            }
            if(data.HasImage)
            {
                var f=OpticalTrain.For(data.kind).Focal(data.Image.stop);
                string kind=!string.IsNullOrEmpty(data.Image.spectrum)?"Спектр":"Фото";
                name=kind+" "+number+"  ·  "+Subject(data.Image);
                name+=f>=1000?$"  f {f/1000:0.##} м":$"  f {f:0} мм";
            }
            else name+="  №"+number;
            ui.Hit(parent,"Прочитать "+data.id,55,y,347,44,()=>
            {
                if(Payload==lab && lab.Bus.Find(packet.carrier)!=null)ChangeSciencePage(LabPage.Cargo,data);
            },null,"Запись №"+number+"   ·   "+PartSpec.Get(data.kind).Name+"   ·   Открыть в памяти аппарата");
            ui.CaptionAt(parent,(index+1).ToString(),24,y+22,32,15,index==0?OaTheme.Focus:Secondary,600,Middle);
            ui.CaptionAt(parent,name,61,y+16,236,16,null,600);
            var label=ui.CaptionAt(parent,"",298,y+16,103,15,Secondary,500,TextAnchor.MiddleRight);
            var progress=ui.Meter(parent,61,y+36,340,3,Accent);
            if(index==0)ui.CaptionAt(parent,"Сначала",414,y+21,103,15,OaTheme.Focus,600,Middle);
            else ui.Button(parent,"В начало",414,y+2,112,39,()=>
            {
                if(Payload==lab && packet.pending && lab.SendFirst(packet)){contactPage=0;uiDirty=true;}
            },false,null,false,"Уже отправленная часть других записей сохранится");
            ui.Hit(parent,"Отложить "+data.id,538,y,51,43,()=>
            {
                if(Payload==lab && packet.pending && lab.Queue(packet,false))uiDirty=true;
            },null,"Снять с передачи. Оставить запись в памяти.");
            ui.Icon(parent,"X",564,y+22,17,Secondary);
            onTelemetry+=()=>
            {
                double part=packet.uploaded/packet.Size;
                label.text=RadioSize(packet.Size-packet.uploaded);
                progress(part);
            };
        }
    }
}
