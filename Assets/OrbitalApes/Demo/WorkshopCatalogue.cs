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
        const float TilePitch=154,TileHeight=153;
        readonly HashSet<int> foldedGroups=new();

        sealed class PartTile
        {
            public RectTransform Root;
            public WorkshopEntry Entry;
            public RawImage Thumb;
            public Image Favourite;
            public float Top;
        }

        void CatalogPanel()
        {
            if(catalogFolded)
            {
                var tab=ui.Panel(page,24,112,64,64,TileArt);
                ui.Tool(tab,"LayoutGrid",32,32,()=>{catalogFolded=false;uiDirty=true;},"Открыть каталог");
                return;
            }
            float height=H-250;
            var panel=ui.Panel(page,24,112,338,height);
            void Tab(bool branches,bool saved=false)
            {
                if(library==branches && (branches || saved==(partGroup<0) && search.Length==0))return;
                CancelDrag();
                library=branches;overwriteBranch=-1;
                if(!branches)
                {
                    if(saved || partGroup<0){partGroup=saved?-1:0;listOffset=0;}
                    search="";
                }
                uiDirty=true;
            }
            ui.Button(panel,"Детали",10,10,89,42,()=>Tab(false),false,null,!library && partGroup>=0);
            ui.Button(panel,"Мои",104,10,70,42,()=>Tab(false,true),false,null,!library && partGroup<0,
                "Избранные детали. Чтобы добавить деталь, нажми её код");
            ui.Button(panel,"Сборки",179,10,96,42,()=>Tab(true),false,null,library);
            ui.Tool(panel,"ChevronLeft",303,31,()=>{catalogFolded=true;uiDirty=true;},"Свернуть каталог");
            if(library){AssemblyShelf(panel,height);return;}
            var field=ui.Field(panel,search,16,62,306,false);
            field.name="Поиск деталей";
            field.characterLimit=32;
            var inputText=field.textComponent.rectTransform;
            inputText.sizeDelta=new Vector2(242,inputText.sizeDelta.y);
            var placeholder=ui.CaptionAt(field.transform,"Название, код или назначение",14,21,245,16,Secondary);
            field.placeholder=placeholder;
            placeholder.enabled=search.Length==0;
            var glass=ui.Icon(panel,"Search",299,83,20,Secondary);
            var clear=ui.Hit(panel,"Очистить поиск",277,62,45,42,()=>field.text="",null,"Вернуться в раздел");
            ui.Icon(clear.transform,"X",22,21,19);
            var chosen=new Image[WorkshopEntry.Groups.Length];
            var symbols=new Image[chosen.Length];
            var heading=ui.CaptionAt(panel,"",16,182,201,16,null,700);
            var count=ui.CaptionAt(panel,"",227,182,90,15,Secondary,600,TextAnchor.MiddleRight);
            float visible=height-212;
            var content=ui.Scroll(panel,6,197,326,visible+12,0);
            var scroll=content.GetComponentInParent<ScrollRect>();
            scroll.inertia=false;
            scroll.scrollSensitivity=77;
            ui.ScrollGrip(scroll,307,6,visible);
            var rows=new List<PartTile>(WorkshopEntry.All.Length);
            var headers=new RectTransform[chosen.Length];
            var arrows=new RectTransform[chosen.Length];
            var empty=ui.CaptionAt(panel,"",18,252,302,18,Secondary,600,TextAnchor.MiddleCenter);
            var note=ui.CaptionAt(panel,"Код детали открывает её параметры",14,283,310,15,Secondary,500,TextAnchor.MiddleCenter);
            Button reset=null;
            reset=ui.Button(panel,"Показать все детали",43,309,252,48,()=>Choose(0),false,"LayoutGrid");

            // Keep the command targets alive during drag. Create previews only
            // when their row approaches the clipped part of the list.
            for(int i=1;i<headers.Length;i++)
            {
                int group=i;
                var header=headers[i]=OaControls.Node(content,"Группа деталей",0,0,304,42);
                ui.CaptionAt(header,WorkshopEntry.Groups[i],13,20,230,16,Secondary);
                arrows[i]=ui.Icon(header,"ChevronDown",277,20,18,Secondary).rectTransform;
                arrows[i].pivot=Vector2.one*.5f;
                arrows[i].anchoredPosition=new Vector2(277,-20);
                ui.Hit(header,"Раздел "+i,0,0,304,40,()=>{
                    if(!foldedGroups.Add(group))foldedGroups.Remove(group);
                    Filter(search);
                },null,"Свернуть или раскрыть раздел");
            }
            foreach(var entry in WorkshopEntry.All.OrderBy(e=>e.Group))
            {
                var spec=entry.Part;
                var row=OaControls.Node(content,spec.Name,0,0,149,TileHeight-5);
                rows.Add(new PartTile {Root=row,Entry=entry});
                void Gesture(Button button)
                {
                    var drag=button.gameObject.AddComponent<CatalogDrag>();
                    drag.begin=p=>BeginPart(spec.Kind,p);
                    drag.drag=PreviewDrop;
                    drag.drop=EndDrop;
                    drag.inspect=()=>Inspect(spec);
                }
                Gesture(ui.Hit(row,"Взять "+spec.Code,0,0,149,TileHeight-5,()=>TakePart(spec.Kind),null,
                    entry.Detail+"     /     Тяни на аппарат, ПКМ для осмотра"));
                Gesture(ui.Hit(row,"Осмотреть "+spec.Code,111,0,38,41,()=>Inspect(spec),null,
                    "Осмотреть модель и характеристики"));
                ui.Hit(row,spec.Code,109,47,40,40,()=>PlaceModule(spec.Kind),null,"Сразу добавить к выбранной детали");
                ui.Hit(row,"Сравнить "+spec.Code,0,0,53,39,()=>ComparePart(spec),null,"Параметры, сравнение и избранное");
            }
            void ShowRows()
            {
                foreach(var tile in rows)
                    if(tile.Root.gameObject.activeSelf && tile.Top+TileHeight>listOffset-24 && tile.Top<listOffset+visible+24)
                        PresentTile(tile);
            }
            void Filter(string value)
            {
                if(search!=value)listOffset=0;
                search=value;
                var terms=WorkshopEntry.Terms(value);
                bool browsing=terms.Length==0;
                bool all=browsing && partGroup==0;
                clear.gameObject.SetActive(value.Length>0);
                glass.enabled=value.Length==0;
                for(int i=0;i<chosen.Length;i++)
                {
                    bool active=i==(browsing?partGroup:0);
                    chosen[i].enabled=active;
                    symbols[i].color=active?Color.white:Secondary;
                    if(i==0)continue;
                    headers[i].gameObject.SetActive(all);
                    arrows[i].localRotation=foldedGroups.Contains(i)?Quaternion.Euler(0,0,90):Quaternion.identity;
                }
                int previous=-1,matched=0,col=0;
                float y=0;
                foreach(var tile in rows)
                {
                    int group=tile.Entry.Group;
                    if(all && previous!=group)
                    {
                        if(col!=0){y+=TileHeight;col=0;}
                        previous=group;
                        headers[group].anchoredPosition=new Vector2(0,-y);
                        y+=42;
                    }
                    bool match=MatchesShelf(tile.Entry,terms);
                    if(match)matched++;
                    bool show=match && !(all && foldedGroups.Contains(group));
                    tile.Root.gameObject.SetActive(show);
                    if(tile.Favourite)tile.Favourite.enabled=Favourite(tile.Entry.Part);
                    if(!show)continue;
                    tile.Top=y;
                    tile.Root.anchoredPosition=new Vector2(1+col*TilePitch,-y);
                    if(++col==2){col=0;y+=TileHeight;}
                }
                if(col!=0)y+=TileHeight;
                heading.text=!browsing?"По всем разделам":partGroup<0?"Мои детали":WorkshopEntry.Groups[partGroup];
                count.text=matched.ToString();
                empty.text=browsing && partGroup<0?"Здесь пока пусто":"Ничего не найдено";
                empty.enabled=matched==0;
                note.enabled=empty.enabled && browsing && partGroup<0;
                reset.gameObject.SetActive(empty.enabled);
                scroll.StopMovement();
                content.sizeDelta=new Vector2(316,y);
                listOffset=Mathf.Clamp(listOffset,0,Mathf.Max(0,y-visible));
                content.anchoredPosition=new Vector2(0,listOffset);
                ShowRows();
            }
            void Choose(int group)
            {
                var fromSaved=partGroup<0;
                partGroup=group;listOffset=0;
                field.SetTextWithoutNotify("");
                if(group==0)foldedGroups.Clear();
                Filter("");
                if(fromSaved)uiDirty=true;
            }
            for(int i=0;i<chosen.Length;i++)
            {
                int group=i;
                chosen[i]=ui.Image(panel,Active,10+i*40,117,38,44);
                symbols[i]=ui.Icon(panel,groupArt[i],29+i*40,139,22);
                ui.Hit(panel,groupArt[i],10+i*40,116,39,46,()=>Choose(group),null,WorkshopEntry.Groups[i]);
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
                ui.Image(row,Cell,0,0,149,TileHeight-5).transform.SetAsFirstSibling();
                var highlight=ui.Image(row,Active,0,0,149,TileHeight-5,new Color(1,1,1,.48f));
                highlight.enabled=Picked?.kind==spec.Kind;
                onPartSelection+=p=>highlight.enabled=p?.kind==spec.Kind;
                tile.Thumb=OaControls.Node(row,"Модель",23,3,88,88).gameObject.AddComponent<RawImage>();
                tile.Thumb.raycastTarget=false;
                ui.Icon(row,"Search",130,20,17,Secondary);
                ui.Icon(row,"Plus",129,67,22);
                ui.Image(row,null,5,6,43,26,new Color(Ink.r,Ink.g,Ink.b,.92f));
                ui.CaptionAt(row,spec.Code,5,19,43,15,OaTheme.Focus,700,TextAnchor.MiddleCenter);
                tile.Favourite=ui.Icon(row,"Tags",20,64,18,Warning);
                tile.Favourite.enabled=Favourite(spec);
                var title=ui.CaptionAt(row,tile.Entry.Title,5,106,139,16,null,600,TextAnchor.MiddleCenter);
                title.rectTransform.sizeDelta=new Vector2(139,40);
                title.rectTransform.anchoredPosition=new Vector2(5,-85);
                title.resizeTextMinSize=14;
                string detail=tile.Entry.Detail;
                if(detail.Length>15)detail=spec.SkinMount?"На корпус":$"{spec.Dry:0.##} кг";
                ui.CaptionAt(row,detail,5,133,139,14,Secondary,500,TextAnchor.MiddleCenter);
            }
            if(tile.Thumb.texture is not RenderTexture image || !image || !image.IsCreated())
                tile.Thumb.texture=Center.Workshop.Kit.Icon(spec);
        }
    }
}
