using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // Three columns on the same logical canvas as the OA-UI-010 workshop.
        const float TilePitch=112,TileHeight=140,TileWidth=104;
        readonly HashSet<int> foldedGroups=new();
        PartSize? sizeFilter;
        bool showSizes;

        sealed class PartTile
        {
            public RectTransform Root;
            public WorkshopEntry Entry;
            public RawImage Thumb;
            public Image Favourite;
            public float Top;
            public bool Match;
        }

        static Color SizeInk(PartSize size)=>size switch
        {
            PartSize.XS=>Secondary, PartSize.S=>OaTheme.Focus, PartSize.M=>Accent,
            PartSize.L=>OaTheme.Axis, _=>Success
        };

        void CatalogPanel()
        {
            partsBin=null;
            if(catalogFolded)
            {
                var tab=ui.Panel(page,15,61,58,58,TileArt);
                ui.Tool(tab,"LayoutGrid",29,29,()=>{catalogFolded=false;uiDirty=true;},"Открыть каталог");
                return;
            }
            float height=H-78;
            var panel=ui.Panel(page,15,61,445,height);
            panel.name="Каталог";partsBin=panel;
            void Branches(bool open)
            {
                CancelDrag();
                library=open;overwriteBranch=-1;uiDirty=true;
            }
            ui.Icon(panel,library?"SquareStack":"Box",30,32,21,Lavender);
            ui.CaptionAt(panel,library?"СБОРКИ":"КАТАЛОГ ДЕТАЛЕЙ",51,32,191,16,Lavender,700);
            if(Career!=null && !library)
            {
                var stats=ui.Hit(panel,"Дерево технологий",236,10,140,44,()=>ShowAgency(AgencyPage.Tree),
                    Strip,"Открытые детали и как получить новые");
                ui.Icon(stats.transform,"Network",24,22,22,OaTheme.Focus);
                ui.CaptionAt(stats.transform,Career.Technology.Available+" / "+PartSpec.All.Count,37,22,93,17,
                    OaTheme.Focus,700,TextAnchor.MiddleCenter);
            }
            else ui.Rule(panel,242,32,72);
            ui.Tool(panel,"ChevronLeft",404,32,()=>{catalogFolded=true;uiDirty=true;},"Свернуть каталог");
            CatalogueStats(panel,height);
            if(library)
            {
                ui.Button(panel,"Детали",214,10,162,43,()=>Branches(false),false,"LayoutGrid");
                var bin=OaControls.Node(panel,"Библиотека",53,0,338,height-86);
                AssemblyShelf(bin,height-86);
                return;
            }
            var field=ui.Field(panel,search,18,61,405,false);
            field.name="Поиск деталей";
            field.characterLimit=32;
            var inputText=field.textComponent.rectTransform;
            inputText.sizeDelta=new Vector2(260,inputText.sizeDelta.y);
            inputText.anchoredPosition=new Vector2(46,inputText.anchoredPosition.y);
            var placeholder=ui.CaptionAt(field.transform,"Поиск деталей",46,21,260,18,Secondary,500);
            field.placeholder=placeholder;
            placeholder.enabled=search.Length==0;
            ui.Icon(field.transform,"Search",23,21,22,Secondary);
            var clear=ui.Hit(panel,"Очистить поиск",328,61,44,42,()=>field.text="",null,"Вернуться в раздел");
            ui.Icon(clear.transform,"X",22,21,19);
            var filter=ui.Hit(panel,"Фильтр размеров",373,61,50,42,()=>{
                showSizes=!showSizes;uiDirty=true;
            },null,"Размер детали по диаметру основания");
            var funnel=ui.Icon(filter.transform,"ListFilter",24,21,21,showSizes?Accent:Secondary);
            var tag=ui.CaptionAt(filter.transform,"",4,21,40,17,Accent,700,TextAnchor.MiddleCenter);
            const int columns=3;
            var chosen=new Image[WorkshopEntry.Groups.Length];
            var symbols=new Image[chosen.Length];
            var sizes=new Image[6];
            var counts=new int[chosen.Length];
            var labels=new UnityEngine.UI.Text[chosen.Length];
            float origin=showSizes?174:119;
            float visible=height-origin-91;
            var content=ui.Scroll(panel,81,origin-5,357,visible+12,0);
            var scroll=content.GetComponentInParent<ScrollRect>();
            scroll.GetComponent<Image>().color=Color.clear;
            scroll.inertia=false;
            scroll.scrollSensitivity=70;
            ui.ScrollGrip(scroll,338,6,visible);
            var rows=new List<PartTile>(WorkshopEntry.All.Length);
            var headers=new RectTransform[chosen.Length];
            var arrows=new RectTransform[chosen.Length];
            var heading=ui.CaptionAt(content,"",5,22,273,16,null,700);
            var count=ui.CaptionAt(content,"",274,22,50,15,Secondary,600,TextAnchor.MiddleRight);
            var empty=ui.CaptionAt(panel,"",95,origin+90,314,18,Secondary,600,TextAnchor.MiddleCenter);
            var note=ui.CaptionAt(panel,"Код детали открывает её параметры",91,origin+122,320,15,Secondary,500,TextAnchor.MiddleCenter);
            ui.Image(panel,Cell,18,origin,54,10*58);
            var favouriteMark=ui.Image(panel,"Panels/Slot_Selection",18,origin+8*58,54,52);
            Button reset=null;
            reset=ui.Button(panel,"Показать все детали",121,origin+151,264,48,()=>{
                sizeFilter=null;Choose(0);
            },false,"LayoutGrid");
            ui.Icon(panel,"Bookmark",45,origin+8*58+26,23);
            ui.Hit(panel,"Мои",18,origin+8*58,54,52,()=>Choose(-1),null,"Мои детали  ·  Добавить в избранное можно через код детали");
            ui.Icon(panel,"SquareStack",45,origin+9*58+26,23);
            ui.Hit(panel,"Сборки",18,origin+9*58,54,52,()=>Branches(true),null,"Готовые блоки и мои сборки");
            ui.Hit(panel,"Детали",12,8,198,45,()=>{sizeFilter=null;Choose(0);},null,"Показать весь каталог");

            for(int i=1;i<headers.Length;i++)
            {
                int group=i;
                var header=headers[i]=OaControls.Node(content,"Группа деталей",0,0,328,48);
                ui.CaptionAt(header,WorkshopEntry.Groups[i].ToUpperInvariant(),28,23,248,15,null,700);
                labels[i]=ui.CaptionAt(header,"",278,23,44,14,Secondary,600,TextAnchor.MiddleRight);
                arrows[i]=ui.Icon(header,"ChevronDown",12,23,17,Secondary).rectTransform;
                arrows[i].pivot=Vector2.one*.5f;
                arrows[i].anchoredPosition=new Vector2(12,-23);
                ui.Hit(header,"Раздел "+i,0,0,328,45,()=>{
                    if(!foldedGroups.Add(group))foldedGroups.Remove(group);
                    Filter(search);
                },null,"Свернуть или раскрыть раздел");
            }
            // One non-interactive readout shared by every tile. Keep the centre of
            // the hangar clear and the pointer on its original drag target.
            var hint=ui.Image(page,Sheet,473,150,324,Career==null?169:202).rectTransform;
            hint.name="Карточка каталога";
            var preview=OaControls.Node(hint,"Образец",14,12,70,70).gameObject.AddComponent<RawImage>();
            preview.raycastTarget=false;
            var nameLabel=ui.CaptionAt(hint,"",89,32,214,18,null,700);
            var codeLabel=ui.CaptionAt(hint,"",89,61,214,15,Lavender);
            ui.Rule(hint,18,89,287);
            var massLabel=ui.CaptionAt(hint,"",18,112,287,16,Secondary);
            var usageLabel=ui.CaptionAt(hint,"",18,140,287,17,Accent,700);
            var priceLabel=Career==null?null:ui.CaptionAt(hint,"",18,171,287,17,OaTheme.Focus,700);
            hint.gameObject.SetActive(false);
            PartTile hovered=null,shown=null;
            double reveal=0;
            onInstrument+=()=>{
                bool visibleNow=hovered!=null && ui.Tips && !InHand && CanCompare &&
                    hovered.Thumb && hovered.Root.gameObject.activeInHierarchy && Time.unscaledTimeAsDouble>=reveal;
                if(hint.gameObject.activeSelf!=visibleNow)hint.gameObject.SetActive(visibleNow);
                if(!visibleNow){shown=null;return;}
                hint.anchoredPosition=new Vector2(473,-Mathf.Clamp(61+origin+hovered.Top-listOffset,130,H-271));
                if(shown==hovered)return;
                shown=hovered;
                var spec=shown.Entry.Part;
                preview.texture=shown.Thumb.texture;
                nameLabel.text=spec.Name;
                codeLabel.text=$"{spec.Code}    /    {spec.Size}    /    Ø {spec.Radius*2:0.###} м";
                massLabel.text=$"Сухая масса    {spec.Dry:N1} кг";
                usageLabel.text=shown.Entry.Readout;
                if(priceLabel)
                {
                    bool ok=Career.EquipmentAvailable(spec.Kind);
                    priceLabel.text=!KnownPart(spec.Kind)?"Разработка   ·   "+Career.Technology.Project(spec.Kind).Title:
                        ok?"Базовая цена    "+Coins(LaunchQuote.BasePrice(spec)):
                        "Точная сборка   ·   "+Coins(LaunchQuote.BasePrice(spec));
                    priceLabel.color=ok?OaTheme.Focus:Warning;
                }
            };
            foreach(var entry in WorkshopEntry.All.OrderBy(e=>e.Group))
            {
                var spec=entry.Part;
                var row=OaControls.Node(content,spec.Name,0,0,TileWidth,TileHeight-8);
                var tile=new PartTile {Root=row,Entry=entry};
                rows.Add(tile);
                var probe=row.gameObject.AddComponent<OaHint>();
                probe.show=()=>{hovered=tile;reveal=Time.unscaledTimeAsDouble+.18;};
                probe.hide=()=>{if(hovered==tile)hovered=null;};
                void Gesture(Button button)
                {
                    var drag=button.gameObject.AddComponent<CatalogDrag>();
                    drag.begin=p=>BeginPart(spec.Kind,p);
                    drag.drag=PreviewDrop;
                    drag.drop=EndDrop;
                    drag.inspect=()=>Inspect(spec);
                }
                if(!KnownPart(spec.Kind))
                {
                    ui.Hit(row,"Как открыть "+spec.Code,0,0,TileWidth,TileHeight-8,()=>FindTechnology(spec.Kind),
                        null,"Найти в дереве технологий");
                    continue;
                }
                Gesture(ui.Hit(row,"Взять "+spec.Code,0,0,TileWidth,TileHeight-8,()=>TakePart(spec.Kind),null,
                    "Тяни в цех или на аппарат    ·    ПКМ осмотр"));
                Gesture(ui.Hit(row,"Осмотреть "+spec.Code,70,0,34,36,()=>Inspect(spec),null,
                    "Осмотреть модель и характеристики"));
                ui.Hit(row,spec.Code,70,94,34,38,()=>PlaceModule(spec.Kind),null,"Сразу добавить к выбранной детали");
                ui.Hit(row,"Сравнить "+spec.Code,0,94,70,38,()=>ComparePart(spec),null,"Параметры, сравнение и избранное");
                ui.Hit(row,"Размер "+spec.Code,0,0,38,35,()=>BySize(sizeFilter==spec.Size?null:spec.Size),null,
                    $"{spec.Size}    ·    Ø {spec.Radius*2:0.###} м    ·    Фильтр по размеру");
            }

            // Keep the command targets alive during drag. Create previews only
            // when their row approaches the clipped part of the list.
            void ShowRows()
            {
                foreach(var tile in rows)
                    if(tile.Root.gameObject.activeSelf && tile.Top+TileHeight>listOffset-24 && tile.Top<listOffset+visible+24)
                        PresentTile(tile);
            }
            void Filter(string value)
            {
                hovered=null;
                if(search!=value)listOffset=0;
                search=value;
                var terms=WorkshopEntry.Terms(value);
                bool browsing=terms.Length==0;
                bool all=browsing && partGroup==0;
                clear.gameObject.SetActive(value.Length>0);
                favouriteMark.enabled=partGroup<0 && browsing;
                funnel.enabled=!sizeFilter.HasValue;
                tag.text=sizeFilter?.ToString()??"";
                if(showSizes)
                    for(int i=0;i<sizes.Length;i++)sizes[i].enabled=(sizeFilter is { } size?(int)size+1:0)==i;
                int matched=0;
                Array.Clear(counts,0,counts.Length);
                foreach(var tile in rows)
                {
                    // The normal shelf contains real stock only. A specific search
                    // or category can still reveal and explain a future part.
                    tile.Match=MatchesShelf(tile.Entry,terms) && (!all || KnownPart(tile.Entry.Part.Kind));
                    if(!tile.Match)continue;
                    matched++;
                    counts[tile.Entry.Group]++;
                }
                heading.enabled=count.enabled=!all;
                for(int i=0;i<chosen.Length;i++)
                {
                    bool active=i==(browsing?partGroup:0);
                    chosen[i].enabled=active;
                    symbols[i].color=active?Accent:Secondary;
                    if(i==0)continue;
                    headers[i].gameObject.SetActive(all && counts[i]>0);
                    labels[i].text=counts[i].ToString("00");
                    arrows[i].localRotation=foldedGroups.Contains(i)?Quaternion.Euler(0,0,90):Quaternion.identity;
                }
                int previous=-1,col=0;
                float y=all?0:48;
                foreach(var tile in rows)
                {
                    int group=tile.Entry.Group;
                    if(all && tile.Match && previous!=group)
                    {
                        if(col!=0){y+=TileHeight;col=0;}
                        previous=group;
                        headers[group].anchoredPosition=new Vector2(0,-y);
                        y+=48;
                    }
                    bool show=tile.Match && !(all && foldedGroups.Contains(group));
                    tile.Root.gameObject.SetActive(show);
                    if(tile.Favourite)tile.Favourite.enabled=Favourite(tile.Entry.Part);
                    if(!show)continue;
                    tile.Top=y;
                    tile.Root.anchoredPosition=new Vector2(1+col*TilePitch,-y);
                    if(++col==columns){col=0;y+=TileHeight;}
                }
                if(col!=0)y+=TileHeight;
                heading.text=!browsing?"По всем разделам":partGroup<0?"Мои детали":WorkshopEntry.Groups[partGroup];
                count.text=matched.ToString("00");
                empty.text=browsing && partGroup<0?"Здесь пока пусто":"Ничего не найдено";
                empty.enabled=matched==0;
                note.enabled=empty.enabled && browsing && partGroup<0;
                reset.gameObject.SetActive(empty.enabled);
                scroll.StopMovement();
                content.sizeDelta=new Vector2(347,y);
                listOffset=Mathf.Clamp(listOffset,0,Mathf.Max(0,y-visible));
                content.anchoredPosition=new Vector2(0,listOffset);
                ShowRows();
            }
            void Choose(int group)
            {
                partGroup=group;listOffset=0;
                field.SetTextWithoutNotify("");
                if(group==0)foldedGroups.Clear();
                Filter("");
            }
            void BySize(PartSize? size)
            {
                sizeFilter=size;listOffset=0;
                Filter(search);
            }
            for(int i=0;i<chosen.Length;i++)
            {
                int group=i;
                chosen[i]=ui.Image(panel,"Panels/Slot_Selection",18,origin+i*58,54,52);
                symbols[i]=ui.Icon(panel,groupArt[i],45,origin+26+i*58,24);
                ui.Hit(panel,categoryCommands[i],18,origin+i*58,54,54,()=>Choose(group),null,WorkshopEntry.Groups[i]);
            }
            if(showSizes)
            {
                string[] limits={"Все размеры","до 0,625 м","до 1,5 м","до 2,5 м","до 3,75 м","свыше 3,75 м"};
                for(int i=0;i<sizes.Length;i++)
                {
                    PartSize? item=i==0?null:(PartSize)(i-1);
                    string name=item?.ToString()??"Все";
                    bool valid=item==null || rows.Any(t=>t.Entry.Part.Size==item);
                    float left=18+68*i;
                    ui.Image(panel,Cell,left,114,64,43);
                    sizes[i]=ui.Image(panel,"Panels/Slot_Selection",left,114,64,43);
                    ui.CaptionAt(panel,name,left,136,64,16,!valid?Disabled:item==null?OaTheme.Text:SizeInk(item.Value),700,TextAnchor.MiddleCenter);
                    ui.Hit(panel,"Класс "+name,left,114,64,43,valid?()=>BySize(item):null,null,
                        limits[i]+(valid?"":"  ·  Сейчас доступно в редакторе обтекателя"));
                }
            }
            Filter(search);
            shelved=()=>Filter(search);
            field.onValueChanged.AddListener(Filter);
            scroll.onValueChanged.AddListener(_=>{
                if(!content.gameObject.activeInHierarchy || Center?.Workshop==null)return;
                listOffset=Mathf.Max(0,content.anchoredPosition.y);
                ShowRows();
            });
        }

        void PresentTile(PartTile tile)
        {
            var row=tile.Root;
            var spec=tile.Entry.Part;
            if(!tile.Thumb)
            {
                var plate=ui.Image(row,Cell,0,0,TileWidth,TileHeight-8);
                plate.transform.SetAsFirstSibling();
                var highlight=ui.Image(row,"Panels/Slot_Selection",0,0,TileWidth,TileHeight-8);
                highlight.transform.SetSiblingIndex(1);
                highlight.enabled=Picked?.kind==spec.Kind;
                onPartSelection+=p=>highlight.enabled=p?.kind==spec.Kind;
                tile.Thumb=OaControls.Node(row,"Модель",9,9,86,86).gameObject.AddComponent<RawImage>();
                tile.Thumb.raycastTarget=false;
                if(KnownPart(spec.Kind))
                {
                    ui.Icon(row,"Search",88,16,15,Secondary);
                    ui.Icon(row,"Plus",87,112,18,Lavender);
                }
                else
                {
                    tile.Thumb.color=new Color(.64f,.7f,.77f,.58f);
                    ui.Icon(row,"Lock",86,111,18,Accent);
                }
                ui.Image(row,null,5,6,29,19,SizeInk(spec.Size));
                ui.CaptionAt(row,spec.Size.ToString(),5,15,29,14,Ink,700,TextAnchor.MiddleCenter);
                ui.CaptionAt(row,spec.Code,21,112,59,16,null,700,TextAnchor.MiddleCenter);
                tile.Favourite=ui.Icon(row,"Bookmark",14,112,15,Accent);
                tile.Favourite.enabled=Favourite(spec);
            }
            if(tile.Thumb.texture is not RenderTexture image || !image || !image.IsCreated())
                tile.Thumb.texture=Center.Workshop.Kit.Icon(spec);
        }

        void CatalogueStats(RectTransform panel,float height)
        {
            var plan=BuildPlan;
            float y=height-40;
            ui.Rule(panel,20,height-79,401);
            ui.Icon(panel,"Scale",34,y,22);
            ui.CaptionAt(panel,"Масса",56,y,86,17,Secondary);
            ui.CaptionAt(panel,$"{LaunchDrawing.InitialMass*.001:N2} т",120,y,102,18,null,700,TextAnchor.MiddleRight);
            ui.Image(panel,null,238,y-19,1,38,Line);
            ui.CaptionAt(panel,ShortStack?"TWR":"Тяга / вес",252,y,90,ShortStack?17:15,Secondary);
            ui.CaptionAt(panel,plan==null?"—":$"{plan.LaunchTwr:F2}",342,y,76,19,
                plan==null?Secondary:plan.LaunchTwr>1?Success:Warning,700,TextAnchor.MiddleRight);
            ui.Hit(panel,"Масса, т",17,y-29,217,58,ToggleAnalysis,null,"Масса с топливом. Показать характеристики");
            ui.Hit(panel,"Тяга / вес",244,y-29,183,58,ToggleAnalysis,null,"Тяга к весу. Для взлёта нужно больше единицы");
        }

        void ToggleAnalysis()
        {
            HidePartCommands();detailStats=!detailStats;uiDirty=true;
        }
    }
}
