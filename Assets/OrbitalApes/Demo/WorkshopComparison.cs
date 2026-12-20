using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    // Windows describe catalogue entries, never mutable parts in a particular
    // drawing. A player can keep a comparison through undo or a filter change.
    public sealed partial class AurelisView
    {
        const float BayPaperWidth=348;
        const string FavouriteKey="OA.UI.workshop.favourite.";
        OaWindowDesk bayDesk;
        readonly Dictionary<ModuleKind,OaToolWindow> specifications=new();
        OaToolWindow looseSpec;
        Action shelved;
        int paperScale;

        bool CanCompare=>InRoom && Center.RoomId==0 && !overlay && !hide && !scienceOpen && !stageDesk &&
            !planningScience && !FairingDeskOpen && inspection==null && !showFiles && !showTree &&
            !advancedTools && !snapMenu && bayFlyout==BayFlyout.None;

        static bool Favourite(PartSpec p)=>PlayerPrefs.GetInt(FavouriteKey+p.Code,0)==1;

        bool MatchesShelf(WorkshopEntry item,string[] terms)=>partGroup<0 && terms.Length==0?
            Favourite(item.Part):item.Matches(terms,partGroup);

        bool BayWindowInput(Keyboard keys,Mouse mouse)
        {
            if(bayDesk==null || !CanCompare || InHand || draggingEvent)return false;
            if(mouse!=null && mouse.leftButton.wasPressedThisFrame)bayDesk.RaiseAt(mouse.position.ReadValue());
            return keys!=null && keys.escapeKey.wasPressedThisFrame && !BayTyping() && bayDesk.DismissTransient();
        }

        void ReleaseBayPapers()
        {
            shelved=null;
            if(bayDesk==null)return;
            bayDesk.Dispose();
            bayDesk=null;
            looseSpec=null;
            specifications.Clear();
        }

        void RefreshBayPapers()
        {
            if(bayDesk==null)return;
            if(!InRoom || Center.RoomId!=0){ReleaseBayPapers();return;}
            if(!CanCompare || InHand || draggingEvent)
            {
                bayDesk.Display(false,page);
                return;
            }
            bayDesk.Display(true,page);
            if(paperScale==ui.TextBoost)return;
            paperScale=ui.TextBoost;
            foreach(var pair in specifications)BuildComparison(PartSpec.Get(pair.Key),pair.Value);
        }

        float BayReserved(Rect r)
        {
            float cost=0;
            if(r.xMin<443 || r.xMax>W-385)cost+=6000;
            if(r.yMin<106 || r.yMax>H-111)cost+=3500;
            if(r.xMin<W*.5f+86 && r.xMax>W*.5f-86)cost+=2000;
            return cost;
        }

        void ComparePart(PartSpec p)
        {
            CancelDrag();
            if(advancedTools || snapMenu)uiDirty=true;
            HidePartCommands();snapMenu=false;
            if(bayFlyout!=BayFlyout.None){bayFlyout=BayFlyout.None;uiDirty=true;}
            if(!CanCompare)return;
            if(specifications.TryGetValue(p.Kind,out var shown))
            {
                if(shown.Folded)shown.ToggleFold();
                else shown.Focus();
                return;
            }
            if(bayDesk==null)
            {
                bayDesk=new OaWindowDesk(ui,"Технические карточки"){Reserved=BayReserved};
                paperScale=ui.TextBoost;
            }
            looseSpec?.Close();
            var paper=new OaToolWindow(bayDesk,"Сравнение","Паспорт "+p.Code,p.Code,BayPaperWidth,new Vector2(448,128));
            specifications.Add(p.Kind,paper);
            looseSpec=paper;
            paper.Closed=()=>{
                specifications.Remove(p.Kind);
                if(looseSpec==paper)looseSpec=null;
            };
            paper.PinChanged=pin=>{
                if(!pin)
                {
                    if(looseSpec!=paper)looseSpec?.Close();
                    looseSpec=paper;
                }
                else if(looseSpec==paper)looseSpec=null;
            };
            BuildComparison(p,paper);
        }

        void BuildComparison(PartSpec p,OaToolWindow paper)
        {
            var body=paper.Rebuild(p.Code+"   /   Параметры");
            const int w=(int)BayPaperWidth;
            void Row(string caption,string value,ref float at)
            {
                ui.Value(body,caption,at,w).text=value;
                at+=27;
            }
            void Command(Action action)
            {
                if(!CanCompare || !paper.Visible || !body || !body.gameObject.activeInHierarchy ||
                   !specifications.TryGetValue(p.Kind,out var current) || current!=paper)return;
                paper.Focus();
                action();
            }
            var preview=OaControls.Node(body,"Деталь",13,54,78,78).gameObject.AddComponent<RawImage>();
            preview.texture=Center.Workshop.Kit.Icon(p);
            preview.raycastTarget=false;
            ui.Hit(body,"Модель "+p.Code,10,54,84,78,()=>Command(()=>Inspect(p)),null,"Осмотреть деталь со всех сторон");
            ui.CaptionAt(body,p.Name,99,81,237,17,null,700);
            var entry=WorkshopEntry.All.First(e=>e.Part==p);
            ui.CaptionAt(body,entry.Detail,99,108,235,15,Secondary);
            ui.Rule(body,18,136,w-36);
            float y=157;
            string mass=p.Dry.ToString(p.Dry>=100?"N0":"0.##")+" кг";
            Row("Сухая масса",mass,ref y);
            Row("Длина / Ø",$"{p.Height:0.##} / {2*p.Radius:0.##} м",ref y);
            string headline=mass;
            var spec=ScienceSpec.For(p.Kind);
            if(p.Motor)
            {
                var m=p.Engine;
                headline=$"{m.Thrust(101325,1)/1000:N1} кН";
                Row("Тяга у моря",headline,ref y);
                Row("В вакууме",$"{m.Thrust(0,1)/1000:N1} кН",ref y);
                Row("Расход",$"{m.Flow:N1} кг/с",ref y);
                Row("Импульс вак.",$"{m.VacuumIsp:N0} с",ref y);
                Row("Мин. тяга",m.Minimum.ToString("P0"),ref y);
                Row("Повторный пуск",m.Restart?"Есть":"Нет",ref y);
            }
            else if(p.Capacity>0)
            {
                headline=$"{p.Capacity:N0} кг";
                Row("Топливо",headline,ref y);
                Row("Полная масса",$"{p.Dry+p.Capacity:N0} кг",ref y);
                Row("Для приборов",p.RailHost?"Есть крепление":"—",ref y);
            }
            else
            {
                if(spec.BatteryJ>0)Row("Заряд",headline=$"{spec.BatteryJ/3600:N0} Вт·ч",ref y);
                if(spec.Slots>0)Row("Записей",spec.Slots.ToString(),ref y);
                if(p.Control)Row("Экипаж",p.Seats>0?"Один пилот":"Автоматика",ref y);
                if(spec.Area>0)
                {
                    Row("Площадь",headline=$"{spec.Area:N2} м²",ref y);
                    Row("КПД",spec.Efficiency.ToString("P0"),ref y);
                }
                if(spec.Antenna)
                {
                    Row("Дальность",$"{spec.Range/1000:N0} км",ref y);
                    Row("Потребление",headline=$"{spec.Watts:N0} Вт",ref y);
                    Row("До",$"{spec.Rate:N0} КиБ/с",ref y);
                }
                if(p.Instrument)
                {
                    var experiment=OrbitalApes.Celestial.Experiment.For(p.Kind);
                    Row("Один замер",headline=$"{experiment.Joules:N0} Дж",ref y);
                    Row("Пакет",$"{experiment.KiB:N0} КиБ",ref y);
                }
                string note=string.IsNullOrEmpty(spec.Mounting)?MountAdvice(p.Kind):spec.Mounting;
                if(!string.IsNullOrEmpty(note))
                {
                    ui.CaptionAt(body,note,18,y+3,w-36,15,Secondary);
                    y+=33;
                }
            }
            paper.Summary(p.Code+"    "+headline);
            bool saved=Favourite(p);
            var save=ui.Button(body,saved?"Убрать из моих":"В мои детали",13,y,163,43,()=>Command(()=>{
                if(saved)PlayerPrefs.DeleteKey(FavouriteKey+p.Code);
                else PlayerPrefs.SetInt(FavouriteKey+p.Code,1);
                PlayerPrefs.Save();
                shelved?.Invoke();
                BuildComparison(p,paper);
            }),false,"Tags",saved);
            save.name="Подборка "+p.Code;
            ui.Button(body,"Взять",183,y,152,43,()=>Command(()=>{
                if(!paper.Pinned)paper.Close();
                TakePart(p.Kind);
            }),true,"MousePointer2").name="Со стола "+p.Code;
            paper.SetHeight(y+56);
        }
    }
}
