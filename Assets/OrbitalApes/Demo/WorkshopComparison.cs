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
        OaToolWindow loosePaper,lensTool,turnTool;
        Action readLens,readTurns;
        Action shelved;
        int paperScale;

        bool CanCompare=>InRoom && Center.RoomId==0 && !overlay && !hide && !scienceOpen && !stageDesk &&
            !planningScience && !FairingDeskOpen && inspection==null && !showFiles && !showTree &&
            !snapMenu;

        static bool Favourite(PartSpec p)=>PlayerPrefs.GetInt(FavouriteKey+p.Code,0)==1;

        bool MatchesShelf(WorkshopEntry item,string[] terms)=>
            (!sizeFilter.HasValue || item.Part.Size==sizeFilter) &&
            (partGroup<0 && terms.Length==0?Favourite(item.Part):item.Matches(terms,partGroup));

        bool BayWindowInput(Keyboard keys,Mouse mouse)
        {
            if(bayDesk==null || !CanCompare || draggingEvent)return false;
            if(mouse!=null && mouse.leftButton.wasPressedThisFrame)bayDesk.RaiseAt(mouse.position.ReadValue());
            return keys!=null && keys.escapeKey.wasPressedThisFrame && !BayTyping() && bayDesk.DismissTransient();
        }

        void ReleaseBayPapers()
        {
            shelved=null;
            if(bayDesk==null)return;
            bayDesk.Dispose();
            bayDesk=null;
            loosePaper=lensTool=turnTool=selectionTool=orderTool=null;
            inspectedOrder=null;
            inspectedDrawing=null;benchSelection=null;
            readLens=readTurns=null;
            specifications.Clear();
        }

        void RefreshBayPapers()
        {
            if(bayDesk==null)return;
            if(!InRoom || Center.RoomId!=0){ReleaseBayPapers();return;}
            if(orderTool!=null && inspectedOrder!=Drawing)orderTool.Close();
            if(!CanCompare || draggingEvent)
            {
                bayDesk.Display(false,page);
                return;
            }
            // Keep the work area clear during a drop. Leave the lens and
            // rotation controls reachable. Only pinned jigs survive a drop.
            bool turn=InHand && buildTool==BuildTool.Select;
            if(!turn && turnTool!=null && !turnTool.Pinned)turnTool.Close();
            if(turnTool!=null && turnTool.Visible!=turn)turnTool.Root.gameObject.SetActive(turn);
            foreach(var pair in specifications)
                if(pair.Value.Visible==InHand)pair.Value.Root.gameObject.SetActive(!InHand);
            if(orderTool!=null && orderTool.Visible==InHand)orderTool.Root.gameObject.SetActive(!InHand);
            bayDesk.Display(true,page);
            RefreshSelectionTool();
            if(paperScale!=ui.TextBoost)
            {
                paperScale=ui.TextBoost;
                foreach(var pair in specifications)BuildComparison(PartSpec.Get(pair.Key),pair.Value);
                if(lensTool!=null)CameraControls(lensTool);
                if(turnTool!=null)OrientationControls(turnTool);
                if(orderTool!=null && !orderTool.Folded)StageControls(inspectedStep);
            }
            readLens?.Invoke();
            if(turn)readTurns?.Invoke();
        }

        float BayReserved(Rect r)
        {
            float cost=0;
            if(r.xMin<470 || r.xMax>W-385)cost+=6000;
            if(r.yMin<126 || r.yMax>H-178)cost+=3500;
            if(r.xMax>W-566 && r.yMax>H-370)cost+=2400;
            if(r.xMin<W*.5f+86 && r.xMax>W*.5f-86)cost+=2000;
            return cost;
        }

        OaToolWindow BenchPaper(string group,string name,string title,float width,Vector2 at)
        {
            if(bayDesk==null)
            {
                bayDesk=new OaWindowDesk(ui,"Технические карточки"){Reserved=BayReserved};
                paperScale=ui.TextBoost;
            }
            loosePaper?.Close();
            var paper=new OaToolWindow(bayDesk,group,name,title,width,at);
            loosePaper=paper;
            paper.Closed=()=>{
                if(loosePaper==paper)loosePaper=null;
            };
            paper.PinChanged=pin=>{
                if(!pin)
                {
                    if(loosePaper!=paper)loosePaper?.Close();
                    loosePaper=paper;
                }
                else if(loosePaper==paper)loosePaper=null;
            };
            return paper;
        }

        void ClearBenchFlyouts()
        {
            if(snapMenu)uiDirty=true;
            HidePartCommands();snapMenu=false;
        }

        void ComparePart(PartSpec p)
        {
            CancelDrag();
            ClearBenchFlyouts();
            if(!CanCompare)return;
            if(specifications.TryGetValue(p.Kind,out var shown))
            {
                if(shown.Folded)shown.ToggleFold();
                else shown.Focus();
                return;
            }
            // On large-text layouts the right gap is wider than the left tool shelf.
            float x=W<1810?W-389-BayPaperWidth:475;
            var paper=BenchPaper("Сравнение","Паспорт "+p.Code,p.Code,BayPaperWidth,new Vector2(x,128));
            specifications.Add(p.Kind,paper);
            paper.Closed+=()=>specifications.Remove(p.Kind);
            BuildComparison(p,paper);
        }

        void BuildComparison(PartSpec p,OaToolWindow paper)
        {
            var body=paper.Rebuild($"Паспорт {p.Code}  ·  {p.Size}");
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
            var spec=ScienceSpec.For(p.Kind);
            string role=p.Kind switch
            {
                ModuleKind.FlightComputer=>"Управление без пилота",
                ModuleKind.Cabin=>"Возврат пилота и данных",
                ModuleKind.Recorder=>"Хранение измерений",
                ModuleKind.Battery or ModuleKind.PowerBank=>"Запас энергии",
                ModuleKind.Spectrograph=>"Спектр света",
                ModuleKind.Reflector=>"Выдвижная оптика",
                ModuleKind.Observatory=>"Дальние объекты",
                ModuleKind.Sampler=>"Грунт для возврата",
                _ when p.Lamp=>"Бортовое освещение",
                _ when spec.Area>0=>"Питание от звезды",
                _ when spec.Antenna=>"Передача данных",
                _ when p.Motor=>"Запуск по ступени",
                _ when p.Capacity>0=>"Хранение топлива",
                _=>WorkshopEntry.All.First(e=>e.Part==p).Detail
            };
            ui.CaptionAt(body,role,99,108,235,15,Secondary);
            ui.Rule(body,18,136,w-36);
            float y=157;
            string mass=p.Dry.ToString(p.Dry>=100?"N0":"0.##")+" кг";
            Row("Сухая масса",mass,ref y);
            if(Career!=null)Row("Базовая цена",Coins(LaunchQuote.BasePrice(p)),ref y);
            Row("Длина / Ø",$"{p.Height:0.##} / {2*p.Radius:0.##} м",ref y);
            string headline=mass;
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
                if(p.Lamp)
                {
                    var beam=LampSpec.For(p.Kind);
                    Row("Световой конус",$"{beam.Spread*2}°",ref y);
                    Row("Дальность",$"{beam.Reach} м",ref y);
                    Row("Потребление",headline=$"{beam.Watts:0} Вт",ref y);
                }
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
                if(p.Kind==ModuleKind.Spectrograph)
                {
                    Row("Каналов",SpectralTrace.Bins.ToString(),ref y);
                    Row("Волны",$"{SpectralTrace.First:0.##}–{SpectralTrace.Last:0.##} мкм",ref y);
                    Row("На спектр",headline=$"+{SpectralTrace.Joules} Дж",ref y);
                }
                if(p.Instrument)
                {
                    var experiment=OrbitalApes.Celestial.Experiment.For(p.Kind);
                    if(OpticalTrain.Fits(p.Kind))
                    {
                        var lens=OpticalTrain.For(p.Kind);
                        Row("Входной зрачок",$"Ø {lens.Aperture} мм",ref y);
                        Row("Фокус",$"{lens.First}–{lens.Last} мм",ref y);
                        string Degrees(int stop)=>(lens.WidthRad(stop)*180/Math.PI).ToString("0.###");
                        Row("Угол по ширине",$"{Degrees(0)}–{Degrees(OpticalTrain.Stops)}°",ref y);
                        Row("Размер кадра",headline=$"{lens.Width} × {lens.Height}",ref y);
                        Row("На снимок",$"{lens.Joules:N0} Дж",ref y);
                    }
                    else
                    {
                        if(p.Kind!=ModuleKind.Sampler)Row("Единица замера",experiment.Unit,ref y);
                        Row("Один замер",headline=$"{experiment.Joules:N0} Дж",ref y);
                    }
                    Row("Пакет",$"{experiment.KiB:N0} КиБ",ref y);
                }
                string note=p.Kind switch
                {
                    ModuleKind.FlightComputer or ModuleKind.Spectrograph=>MountAdvice(p.Kind),
                    ModuleKind.Reflector=>"Между секциями. Не закрой створки",
                    ModuleKind.Observatory=>"Сверху на C0, ферму или секцию",
                    _ when OpticalTrain.Fits(p.Kind)=>"Сбоку на баке, ферме или секции",
                    _=>string.IsNullOrEmpty(spec.Mounting)?MountAdvice(p.Kind):spec.Mounting
                };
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
            }),false,"Bookmark",saved);
            save.name="Подборка "+p.Code;
            ui.Button(body,"Взять",183,y,152,43,()=>Command(()=>{
                if(!paper.Pinned)paper.Close();
                TakePart(p.Kind);
            }),true,"MousePointer2").name="Со стола "+p.Code;
            paper.SetHeight(y+56);
        }
    }
}
