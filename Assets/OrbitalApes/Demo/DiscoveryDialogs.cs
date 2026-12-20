using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;
using Filter=OrbitalApes.Celestial.DiscoveryIndex.Filter;
using Phase=OrbitalApes.Celestial.DiscoveryIndex.Phase;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void StudioDialog()
        {
            // Cover the full viewport, including the letterbox on wider displays.
            ui.Image(page,null,0,0,W,H,new Color(Ink.r*.44f,Ink.g*.44f,Ink.b*.44f,.83f)).raycastTarget=true;
            var front=FitBoard(page,W,H);
            var modal=ui.Panel(front,454,117,1012,846,CardArt);
            ui.Tool(modal,"X",960,53,()=>ShowPopup(StudioPopup.None),"Закрыть    Esc");
            string title=studioPopup switch
            {
                StudioPopup.Search=>"Искать в выборке",StudioPopup.Filters=>"Фильтры программы",_=>"Как работать с открытиями"
            };
            ui.CaptionAt(modal,title,44,58,760,26,null,700);
            if(studioPopup==StudioPopup.Search)SearchCases(modal);
            else if(studioPopup==StudioPopup.Filters)FilterCases(modal);
            else
            {
                void Hint(int i,string key,string name,string text)
                {
                    int y=134+i*122;
                    ui.Icon(modal,key,74,y+27,35,OaTheme.Focus);
                    ui.CaptionAt(modal,name,125,y,809,22,null,700);
                    Paragraph(modal,text,126,y+24,812,70,19);
                }
                Hint(0,OaSymbols.Upload,"Доставь данные","Передай замер по радио или верни капсулу. Для пробы нужен целый контейнер. По радио приходит только её паспорт.");
                Hint(1,"FileSearch","Открой находку","На доске видны вопрос, единицы и исходные записи. В архиве изучи замер или серию. Фотографии на карточках иллюстративные.");
                Hint(2,"FlaskConical","Проверь идею","Собери разные показания. Точные требования есть в карточке. Кнопка проверки появится, когда данных будет достаточно.");
                Hint(3,"Network","Проследи связи","По пунктиру можно перейти к новым вопросам, другой гипотезе на тех же данных и основаниям вывода. Орбита вокруг портрета мира условная.");
                Hint(4,"Rocket","Собери экспедицию","План проверит приборы твоего чертежа на старте без подзарядки. Радиолиния рассчитана для прямой видимости. В цехе проверь этапы разделения.");
                ui.Button(modal,"К лаборатории",331,749,350,55,()=>ShowPopup(StudioPopup.None),true);
            }
        }

        void SearchCases(Transform panel)
        {
            var field=ui.Field(panel,selectionFilter.Search??"",48,110,914,false);
            field.characterLimit=64;
            var hint=ui.CaptionAt(panel,"Название, номер SC, прибор, мир или фраза из вывода",49,184,738,18,Secondary);
            var count=ui.CaptionAt(panel,"",774,184,187,17,OaTheme.Focus,600,TextAnchor.MiddleRight);
            RectTransform results=null;
            Filter query=default;
            void UpdateRows(string term,int pageNumber)
            {
                if(results){results.gameObject.SetActive(false);Destroy(results.gameObject);}
                results=OaControls.Node(panel,"Результаты",48,217,914,500);
                query=new Filter(selectionFilter.World,selectionFilter.Field,selectionFilter.Status,term);
                var rows=IndexBook.Select(query,studioTab==StudioTab.Journal);
                count.text="Найдено    "+rows.Count;
                hint.text=rows.Count==0?"Попробуй убрать часть слов или сбросить фильтры.":
                    "Название, номер SC, прибор, мир или фраза из вывода";
                for(int i=0;i<6 && pageNumber*6+i<rows.Count;i++)
                {
                    var item=rows[pageNumber*6+i];
                    var cell=ui.Hit(results,"Найти "+IndexBook.Code(item),0,82*i,914,74,()=>
                    {
                        selectionFilter=query;
                        Studio(StudioTab.Lab,item);
                    },SecondaryButton).transform;
                    PrintArt(cell,Illustration(item),8,7,90,60,10);
                    ui.CaptionAt(cell,item.Title,118,23,553,20,null,700);
                    ui.CaptionAt(cell,item.Subject+"    /    "+PartSpec.Get(item.Source.First.kind).Name+"    /    "+StatusOf(item),
                        118,50,612,16,Hue(item));
                    ui.CaptionAt(cell,IndexBook.Code(item),751,37,110,17,Lavender,700,TextAnchor.MiddleRight);
                    ui.Icon(cell,"ChevronRight",885,37);
                }
                PageStepper(results,457,510,pageNumber,(rows.Count+5)/6,next=>UpdateRows(term,next));
            }
            field.onValueChanged.AddListener(term=>UpdateRows(term,0));
            UpdateRows(field.text,0);
            field.ActivateInputField();
            ui.Button(panel,"Очистить",48,759,217,53,()=>{field.text="";field.ActivateInputField();},false,"X");
            ui.Button(panel,"Применить поиск",652,759,310,53,()=>{selectionFilter=query;Studio(studioTab);},true,"Search");
        }

        void FilterCases(Transform panel)
        {
            var book=IndexBook;
            var field=selectionFilter.Field;
            var world=selectionFilter.World;
            var status=selectionFilter.Status;
            Action update=null;
            Filter Selection()=>new(world,field,status,selectionFilter.Search);
            void Column(string title,int x,int n,Func<int,string> name,Func<int,bool> selected,Action<int> choose)
            {
                ui.CaptionAt(panel,title,x+8,137,264,21,null,700);
                bool scroll=n>9;
                var column=scroll?ui.Scroll(panel,x,170,302,527,n*57+10):
                    OaControls.Node(panel,title,x+5,175,292,520);
                for(int i=0;i<n;i++)
                {
                    int row=i;
                    var item=ui.Hit(column,"Фильтр "+name(i),4,4+57*i,284,49,()=>{choose(row);update();},SecondaryButton);
                    ui.CaptionAt(item.transform,name(i),46,25,225,17,null,600);
                    var check=ui.Icon(item.transform,"CircleCheck",24,25,18);
                    update+=()=>
                    {
                        bool on=selected(row);
                        item.image.sprite=ui.Kit.Art(on?Active:SecondaryButton);
                        check.color=on?OaTheme.Text:Disabled;
                    };
                }
            }
            Column("Мир",36,book.Worlds.Count+1,i=>i==0?"Все миры":book.Name(book.Worlds[i-1]),
                i=>i==0?world==null:world==book.Worlds[i-1],i=>world=i==0?null:book.Worlds[i-1]);
            Column("Дисциплина",351,BranchNames.Length,i=>BranchNames[i],i=>field==BranchMask(i),i=>field=BranchMask(i));
            Column("Состояние",666,PhaseNames.Length,i=>PhaseNames[i],i=>status==(Phase)i,i=>status=(Phase)i);
            ui.Button(panel,"Сбросить всё",46,754,252,58,()=>{selectionFilter=default;Studio(studioTab);},false,"Undo2");
            var apply=ui.Button(panel,"Показать",640,754,320,58,()=>{selectionFilter=Selection();Studio(studioTab);},true,"Check");
            var amount=apply.GetComponentInChildren<Text>();
            update+=()=>amount.text="Показать    "+book.Select(Selection(),studioTab==StudioTab.Journal).Count;
            update();
            if(!string.IsNullOrEmpty(selectionFilter.Search))
                ui.CaptionAt(panel,"Поиск    "+selectionFilter.Search,325,783,291,17,Lavender,600,Middle);
        }
    }
}
