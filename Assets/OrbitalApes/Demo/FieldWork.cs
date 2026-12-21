using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using Page=OrbitalApes.Celestial.ExpeditionNotebook.Page;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public Page NearestFlag {get;private set;}
        double flagRange;

        void ScanFlags()
        {
            Page best=null;
            flagRange=1000;
            if(Outside && !Excursion.space)
            {
                var journal=Journal;
                for(int i=0;i<journal.Count;i++)
                {
                    var p=journal.At(i);
                    if(!p.Flag.Placed || p.Flag.World!=SuitWorld.World.Body.Id)continue;
                    double dr=math.distance(p.Flag.Root,Excursion.boots);
                    if(dr<flagRange){flagRange=dr;best=p;}
                }
            }
            if(best!=NearestFlag){NearestFlag=best;uiDirty=true;}
        }

        bool FlagBase(out ExpeditionNotebook.Marker flag)
        {
            flag=default;
            var c=Excursion;
            if(c==null || c.mode!=SuitMode.Walk)return false;
            var up=math.normalize(c.boots);
            var side=math.cross(up,c.forward);
            var p=c.boots+c.forward*.32+side*.37;
            var at=SuitWorld.Footing(p,out bool wet);
            if(wet || math.distance(p,at)>.25 || math.lengthsq(SuitWorld.FromHull(at))<1.38)return false;
            if(NearestFlag!=null && math.distance(NearestFlag.Flag.Root,at)<1.25)return false;
            var heading=SuitEnvironment.Tangent(c.forward,math.normalize(at));
            flag=new ExpeditionNotebook.Marker(SuitWorld.World.Body.Id,at,heading);
            return true;
        }

        public bool UseMeter(K kind)
        {
            if(!Outside || !Excursion.HandsFree || !FieldBag.Meter(kind))return false;
            fieldKit.tool=kind;
            return WorkOutside(FieldTask.Observe);
        }

        public bool WorkOutside(FieldTask task,string title=null)
        {
            if(!Outside || !Excursion.HandsFree)return false;
            var c=Excursion;
            bool Report(string issue){FlightMessage(issue);return false;}
            if(task==FieldTask.Link)
            {
                if(fieldKit.sending){fieldKit.sending=false;uiDirty=true;return true;}
                if(fieldKit.Pending(Research)==0)return Report("Нет новых записей для передачи");
            }
            if(task==FieldTask.Flag)
            {
                if(!FlagBase(out _))return Report("Нужно свободное место на суше");
                if(string.IsNullOrWhiteSpace(title) || title.Length>32 || Array.Exists(title.ToCharArray(),char.IsControl))
                    return Report("Укажи название до 32 символов");
            }
            if(task==FieldTask.Stow && (NearestFlag==null || flagRange>1.3))
                return Report("Подойди к флагу");
            var ability=CrewExcursion.Required(task);
            if(ability!=0)
            {
                if((FlightSkills&ability)==0)return Report("Нужен специалист   ·   "+CrewRoster.Title(ability));
                if(!c.OnDeck)return Report("Спустись на поверхность");
                if(fieldKit.data.Count+2>FieldBag.Limit)return Report("Нужно два места в ранце");
                string issue=task==FieldTask.Strata?SuitSite.Blocked(K.Sampler,true):SuitSite.Blocked(K.Barometer,true);
                if(issue!=null)return Report(issue);
            }
            if(task==FieldTask.Observe || task==FieldTask.Sample)
            {
                if(fieldKit.data.Count>=FieldBag.Limit)return Report("Регистратор полон. Вернись с записями в кабину");
                string issue=SuitSite.Blocked(task==FieldTask.Sample?K.Sampler:fieldKit.tool,true);
                if(issue!=null)return Report(issue);
            }
            if(c.energy<CrewExcursion.Cost(task))return Report("Мало заряда. Вернись в кабину");
            if(!c.BeginTask(task,title))return false;
            uiDirty=true;
            return true;
        }

        void FinishWork(FieldTask task)
        {
            switch(task)
            {
                case FieldTask.Strata:
                case FieldTask.Habitat:
                    var role=CrewExcursion.Required(task);
                    if((FlightSkills&role)==0 || !Excursion.OnDeck ||
                        !fieldKit.Pair(SuitSite,SurveyPoint(Ground,SuitSite.FixedUp),task))
                    {FlightMessage("Не удалось получить пару показаний");return;}
                    crewWork|=role;
                    fieldFold=false;selectedSample=-1;
                    FlightMessage(ReadingLine(fieldKit.data[^2])+"   ·   "+ReadingLine(fieldKit.data[^1]));
                    break;
                case FieldTask.Sample:
                case FieldTask.Observe:
                    Survey survey=Excursion.space?default:SurveyPoint(Ground,SuitSite.FixedUp);
                    if(!fieldKit.Measure(SuitSite,survey,task==FieldTask.Sample))
                        {FlightMessage("Сейчас замер недоступен");return;}
                    var r=fieldKit.data[^1];
                    fieldFold=false;selectedSample=-1;
                    FlightMessage(r.Physical?"Образец в ранце   ·   доставь его в кабину":ReadingLine(r));
                    break;
                case FieldTask.Link:
                    fieldKit.sending=true;
                    FlightMessage(SuitLink.State==LinkState.Ready?"Передаю данные":"Отправлю при появлении связи");
                    break;
                case FieldTask.Flag:
                    if(!FlagBase(out var anchor)){FlightMessage("Сместись на ровное место");return;}
                    ScienceSite.Coordinates(math.normalize(anchor.Root),out var lat,out var lon);
                    var p=Journal.Plant(Excursion.inscription,
                        $"{SuitSite.Body.Name}   ·   {lat:F5}°   {lon:F5}°\n{CrewName}   ·   высота {math.length(anchor.Root)-SuitWorld.Radius:F1} м",anchor);
                    FlightMessage(p==null?Journal.Error??"Не удалось сохранить флаг":"Флаг в журнале   ·   "+p.Title);
                    ScanFlags();
                    break;
                case FieldTask.Stow:
                    if(NearestFlag!=null && flagRange<=1.3)
                        FlightMessage(Journal.PackFlag(NearestFlag.Id)?"Флаг снят. Запись осталась в журнале":"Не удалось снять флаг");
                    ScanFlags();
                    break;
            }
        }

        static string ReadingLine(ScienceReading r)=>r.kind switch
        {
            K.Sampler=>r.mode==SiteMode.Water?"Проба воды":"Проба грунта",
            K.Thermometer=>$"Воздух   {r.value-273.15:0.0} °C",
            K.Barometer=>$"Давление   {r.value/1000:0.00} кПа",
            K.VacuumGauge when r.value==0=>"Вакуум   0 Па",
            K.VacuumGauge=>$"Вакуум   {r.value:0.##E+0} Па",
            _=>$"Поле   {r.value:0.0000} м/с²"
        };

        void AskFlag()
        {
            if(!FlagBase(out _)){FlightMessage("Нужно ровное место у ног");return;}
            proposedName="Здесь "+CrewName;
            namingFlag=true;
            suitInput=default;
            uiDirty=true;
        }

        void CancelFlag()
        {
            flagCaption=null;
            proposedName=null;
            namingFlag=false;
            uiDirty=true;
        }

        void ConfirmFlag()
        {
            if(!namingFlag || !flagCaption)return;
            if(WorkOutside(FieldTask.Flag,flagCaption.text))CancelFlag();
        }
    }
}
