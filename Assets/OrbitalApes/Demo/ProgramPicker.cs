using System;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void ProgramList()
        {
            programSlot=-1;programMessage=null;
            backWindow=Window.Menu;
            OpenWindow(Window.Careers);
        }

        void CareerPicker(RectTransform p)
        {
            if(programSlot>=0)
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
                    var row=ui.Panel(p,27,214+(index-1)*100,636,87,TileArt);
                    string name=entry?.Name??"Новая карьера";
                    ui.CaptionAt(row,slotId.ToString("00"),22,42,50,19,Secondary,700);
                    ui.CaptionAt(row,available?name:"Требуется проверка файла",75,29,486,20,
                        current?OaTheme.Focus:OaTheme.Text,700);
                    string sub=entry==null?"Грант на выбор    ·    от 12 000 до 50 000 БК":
                        current?"Сейчас открыта":$"Построено аппаратов   {entry.Launches}    /    Сохранение   {entry.Sequence}";
                    ui.CaptionAt(row,available?sub:"Этот слот защищён от перезаписи",75,59,491,16,Secondary);
                    ui.Icon(row,entry==null?"Plus":"ChevronRight",587,43,22,Secondary);
                    ui.Hit(row,"Программа "+slotId,0,0,636,87,!available?null:()=>
                    {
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
