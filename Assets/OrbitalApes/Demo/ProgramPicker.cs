using System;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        SpaceProgram.PreviousGeneration backupPreview;

        void RecoveryPanel(RectTransform p)
        {
            var a=backupPreview;
            ui.Icon(p,"RotateCcw",57,171,37,Warning);
            ui.CaptionAt(p,"Предыдущая копия",95,170,545,23,null,700);
            var card=ui.Panel(p,28,219,632,148,TileArt);
            ui.CaptionAt(card,a.Name,23,36,350,21,null,700);
            ui.CaptionAt(card,Coins(a.Balance),378,36,229,19,Success,700,TextAnchor.MiddleRight);
            ui.CaptionAt(card,$"Сохранение   {a.Sequence}      /      Аппараты   {a.Launches}",23,83,585,17,Secondary);
            ui.CaptionAt(card,$"Наблюдения в архиве   {a.Observations}",23,117,580,17,Secondary);
            Paragraph(p,(a.Missing?"Основной файл отсутствует. ":"Повреждённый файл сохраним отдельно. ")+
                "Вернём программу к указанной записи. Более поздние изменения в цехе и полёте могут потеряться. Журнал исследований останется на месте.",
                30,388,625,120,18);
            ui.Button(p,"Восстановить копию",29,522,632,62,()=>
            {
                programMessage=a.Restore()?"Программа восстановлена. Её можно открыть.":
                    "Файлы изменились или заняты. Проверь копию снова.";
                backupPreview=null;uiDirty=true;
            },true,"RotateCcw");
            ui.Button(p,"Отмена",29,602,632,57,()=>{backupPreview=null;uiDirty=true;});
        }

        void ProgramList()
        {
            backupPreview=null;programSlot=-1;programMessage=null;
            backWindow=Window.Menu;
            OpenWindow(Window.Careers);
        }

        void CareerPicker(RectTransform p)
        {
            if(backupPreview!=null)RecoveryPanel(p);
            else if(programSlot>=0)
            {
                bool free=programSlot==0;
                ui.CaptionAt(p,free?"Свободная игра":creating?"Название программы":programName,30,143,623,23,null,700);
                if(creating)
                {
                    var name=ui.Field(p,programName,30,179,628,false);
                    name.name="Название программы";
                    name.characterLimit=SpaceProgram.NameLimit;
                    name.onValueChanged.AddListener(value=>programName=value);
                    ui.CaptionAt(p,"Стартовый грант   ·   цены и открытия одинаковые",30,267,620,17,Secondary);
                    void Grant(StartFunding grant,int x)
                    {
                        bool picked=startFunding==grant;
                        var button=ui.Button(p,$"{SpaceProgram.Endowment(grant):N0} БК",x,297,202,52,
                            ()=>{startFunding=grant;uiDirty=true;},picked,picked?"CircleCheck":null);
                        button.name="Грант "+SpaceProgram.Endowment(grant);
                    }
                    Grant(StartFunding.Small,30);
                    Grant(StartFunding.Standard,243);
                    Grant(StartFunding.Large,456);
                }
                else Paragraph(p,free?"В песочнице можно строить и запускать без бюджета. Прежние чертежи и исследования останутся в своём архиве.":
                    "Научный фонд платит за полученные данные и их изучение. Решай сам, куда лететь. Смету аппарата можно проверить в сборочном цехе.",
                    30,258,622,107,18);
                ui.Rule(p,27,373,633);
                var hint=Paragraph(p,Career!=null?"Перед переходом сохраним открытую карьеру.":
                    resumeSession?"Переход завершит текущий сеанс. Сохрани нужный полёт и чертёж в песочнице заранее.":
                    creating?"Собери первую ракету из четырёх деталей. Новые приборы откроются в полёте. Контракты по желанию.":
                    "Сохранения, журнал и блокнот каждой программы хранятся отдельно.",
                    30,401,622,87,17);
                if(Career==null && resumeSession)hint.color=Warning;
                ui.Button(p,free?"В песочницу":creating?$"Открыть с {SpaceProgram.Endowment(startFunding):N0} БК":"Продолжить карьеру",29,522,632,62,
                    ChangeProgram,true,"Play-Bold");
                ui.Button(p,"Другие программы",29,602,632,57,()=>{programSlot=-1;programMessage=null;uiDirty=true;});
            }
            else
            {
                ui.CaptionAt(p,"Карьера",30,139,620,23,null,700);
                ui.CaptionAt(p,"Каждая программа получает отдельный бюджет и архив.",30,179,620,17,Secondary);
                for(int index=1;index<=SpaceProgram.Slots;index++)
                {
                    int slotId=index;
                    SpaceProgram entry=null;
                    bool available=true;
                    try {entry=SpaceProgram.Open(ProgramRoot,index,Catalogue.Revision);}
                    catch(Exception e) when(ProgramFileError(e)){available=false;}
                    bool current=Career!=null && Career.Slot==slotId;
                    var backup=available || current?null:SpaceProgram.Previous(ProgramRoot,index,Catalogue.Revision);
                    var row=ui.Panel(p,27,214+(index-1)*100,636,87,TileArt);
                    string name=entry?.Name??"Новая карьера";
                    ui.CaptionAt(row,slotId.ToString("00"),22,42,50,19,Secondary,700);
                    ui.CaptionAt(row,available?name:backup?.Name??"Требуется проверка файла",75,29,486,20,
                        current?OaTheme.Focus:OaTheme.Text,700);
                    string sub=entry==null?"Грант на выбор    ·    от 12 000 до 50 000 БК":
                        current?"Сейчас открыта":$"Построено аппаратов   {entry.Launches}    /    Сохранение   {entry.Sequence}";
                    ui.CaptionAt(row,available?sub:backup!=null?"Есть проверенная копия   ·   посмотреть":"Этот слот защищён от перезаписи",
                        75,59,491,16,backup!=null?Warning:Secondary);
                    ui.Icon(row,backup!=null?"RotateCcw":!available?"Lock":entry==null?"Plus":"ChevronRight",587,43,22,backup!=null?Warning:Secondary);
                    ui.Hit(row,"Программа "+slotId,0,0,636,87,!available && backup==null?null:()=>
                    {
                        if(backup!=null){backupPreview=backup;programMessage=null;uiDirty=true;return;}
                        if(current){PlayWorld();return;}
                        creating=entry==null;
                        startFunding=StartFunding.Standard;
                        programSlot=slotId;
                        programName=entry?.Name??"Орбита-"+slotId.ToString("00");
                        programMessage=null;
                        uiDirty=true;
                    });
                }
                ui.Button(p,Career==null?"Продолжить в песочнице":"Вернуться в песочницу",29,546,632,55,()=>
                {
                    if(Career==null){if(resumeSession)PlayWorld();else OpenCenter();return;}
                    programSlot=0;creating=false;programMessage=null;uiDirty=true;
                },false,"House");
            }
            if(programMessage!=null)ui.CaptionAt(p,programMessage,30,680,632,15,Warning);
        }
    }
}
