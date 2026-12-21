using UnityEngine;
using UnityEngine.UI;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        float turnIncrement=90;

        void ToggleCameraPaper()
        {
            ClearBenchFlyouts();
            if(lensTool!=null)
            {
                if(lensTool.Folded)lensTool.ToggleFold();
                else lensTool.Close();
                return;
            }
            if(!CanCompare)return;
            lensTool=BenchPaper("Вид","Камера сборки","Камера",370,new Vector2(W*.5f+98,H-797));
            lensTool.Closed+=()=>{lensTool=null;readLens=null;};
            CameraControls(lensTool);
        }

        void ToggleTurnPaper()
        {
            ClearBenchFlyouts();
            if(turnTool!=null)
            {
                if(turnTool.Folded)turnTool.ToggleFold();
                else turnTool.Close();
                return;
            }
            if(!CanCompare || !InHand || buildTool!=BuildTool.Select)return;
            turnTool=BenchPaper("Стыковка","Ориентация детали","Поворот детали",370,new Vector2(W*.5f+98,H-706));
            turnTool.Closed+=()=>{turnTool=null;readTurns=null;};
            OrientationControls(turnTool);
        }

        // The inspector follows the selected module. Pinning keeps the tool and
        // its position. A destructive prompt only applies to this exact drawing.
        OaToolWindow selectionTool;
        VehiclePart benchSelection;
        VehicleDrawing inspectedDrawing;
        int inspectedScale;

        void HidePartCommands()
        {
            if(selectionTool==null)return;
            if(selectionTool.Pinned)benchSelection=null;
            else selectionTool.Close();
        }

        void TogglePartCommands(bool fromCard,bool reveal=false)
        {
            if(selectionTool!=null && !reveal)
            {
                if(selectionTool.Folded)selectionTool.ToggleFold();
                else selectionTool.Close();
                return;
            }
            if(Picked==null)return;
            CancelDrag();
            if(detailStats || snapMenu || showTree)uiDirty=true;
            detailStats=snapMenu=showTree=false;
            if(!CanCompare)return;
            if(selectionTool==null)
            {
                float x=fromCard?W-734:catalogFolded?96:475;
                selectionTool=BenchPaper("Выбор","Инспектор сборки","Выбор",340,new Vector2(x,fromCard?H-614:255));
                selectionTool.Closed+=()=>{selectionTool=null;benchSelection=null;inspectedDrawing=null;};
            }
            if(selectionTool.Folded)selectionTool.ToggleFold();
            selectionTool.Focus();
            PartCommands();
        }

        void RefreshSelectionTool()
        {
            var tool=selectionTool;
            if(tool==null)return;
            if(Picked==null){tool.Close();return;}
            if(tool.Visible==InHand)tool.Root.gameObject.SetActive(!InHand);
            if(InHand){benchSelection=null;return;}
            if(Picked!=benchSelection || Drawing!=inspectedDrawing || inspectedScale!=ui.TextBoost)
                PartCommands();
        }

        void PartCommands(int removeCount=0,bool removeTogether=false)
        {
            var part=benchSelection=Picked;
            var model=inspectedDrawing=Drawing;
            var tool=selectionTool;
            inspectedScale=ui.TextBoost;
            bool linked=Workbench.Partners>1;
            var panel=tool.Rebuild($"Выбор   /   {part.Spec.Code}   № {part.id}");
            tool.Summary(part.Spec.Code+"   № "+part.id);
            tool.SetHeight(removeCount>0?224:linked?495:443);
            bool Current()=>tool==selectionTool && tool.Visible && tool.Content==panel && panel &&
                panel.gameObject.activeInHierarchy && CanCompare && !InHand && !draggingEvent &&
                benchSelection==part && Picked==part && Drawing==model;

            void Run(System.Action action)
            {
                if(!Current())return;
                HidePartCommands();
                action();
                uiDirty=true;
            }
            if(removeCount>0)
            {
                ui.CaptionAt(panel,removeTogether?"Удалить группу целиком?":"Удалить ветвь целиком?",20,82,300,18,Warning,700);
                ui.CaptionAt(panel,$"{part.Spec.Code}   № {part.id}   ·   Всего деталей   {removeCount}",20,116,302,16,Secondary);
                ui.Button(panel,"Назад",15,151,143,49,()=>{if(Current())PartCommands();},false,"ArrowLeft");
                ui.Button(panel,"Удалить",166,151,159,49,()=>Remove(removeTogether),false,"Minus");
                return;
            }
            void Remove(bool together)
            {
                Run(()=>{
                    CancelDrag();
                    int before=Drawing.parts.Count;
                    Workbench.Delete(together);
                    RefreshDrawing($"Удалено деталей   {before-Drawing.parts.Count}   ·   Можно отменить",Drawing.parts.Count==0);
                });
            }
            void Request(bool together)
            {
                if(!Current())return;
                // Use the ordinary edit on a throwaway workshop to count precisely
                // the affected subtrees, including overlapping symmetry banks.
                var test=new VehicleWorkshop(Drawing,part.id);
                test.Delete(together);
                int n=Drawing.parts.Count-test.Drawing.parts.Count;
                if(n<=1){Remove(together);return;}
                PartCommands(n,together);
            }
            ui.CaptionAt(panel,part.Spec.Name,19,77,260,17,null,700);
            ui.Icon(panel,"LocateFixed",309,76,21,Lavender);
            ui.Hit(panel,"Приблизить выбор",285,53,48,46,()=>{if(Current())FrameVehicle(true);},null,"Приблизить деталь");
            bool node=part.parent!=0;
            void ActionRow(int row,string code,string title,string hint,System.Action command)
            {
                ui.Button(panel,title,14,101+row*52,312,46,command==null?null:()=>Run(command),false,code,false,hint).name=code;
            }
            ActionRow(0,"Copy","Копировать ветвь","Копия с дочерними деталями    Ctrl + D",()=>TakeBundle(Workbench.CaptureBranch()));
            ActionRow(1,"Target","Сделать корневой","Назначить началом сборки",node?()=>EditBranch(Workbench.Root):null);
            ActionRow(2,"Unlink","Отсоединить ветвь","Перетащи ветвь в свободное место",node?()=>EditBranch(
                ()=>Workbench.Park(V.right*(part.Spec.Radius+Drawing.Bounds().max.x-part.position.x+1))):null);
            ActionRow(3,"Minus","Извлечь из стыка","Сомкнуть секции сверху и снизу",
                node && Drawing.parts.Exists(p=>p.parent==part.id)?ExtractModule:null);
            ActionRow(4,"LayoutGrid","Действия в полёте","Назначить эту деталь в группу   ·   1–8",
                ()=>EditActions(false,0,part.id));
            ui.Rule(panel,18,367,304);
            ui.Button(panel,"Удалить ветвь",14,382,312,46,()=>Request(false),false,"X",false,"Только выбранная ветвь");
            if(linked)ui.Button(panel,"Удалить всю группу",14,434,312,46,()=>Request(true),false,"X",false,"Вместе с симметричными копиями");
        }

        void CameraControls(OaToolWindow paper)
        {
            var box=paper.Rebuild();
            ui.Button(box,"Весь аппарат",16,65,161,46,()=>FrameVehicle(),false,OaSymbols.Focus);
            var detail=ui.Button(box,"К детали",184,65,169,46,()=>FrameVehicle(true),false,"LocateFixed");
            ui.Button(box,"Спереди",16,117,108,44,()=>AimBay(0,0));
            ui.Button(box,"Сбоку",131,117,108,44,()=>AimBay(90,0));
            ui.Button(box,"Сверху",246,117,107,44,()=>AimBay(0,88));
            ui.Rule(box,18,176,334);
            UnityEngine.UI.Text Pair(float y,string label,string back,string next,System.Action<int> act)
            {
                var text=ui.CaptionAt(box,label,20,y+21,103,16,Secondary);
                ui.Button(box,back,130,y,108,42,()=>act(-1));
                ui.Button(box,next,245,y,108,42,()=>act(1));
                return text;
            }
            var range=Pair(190,"","Дальше","Ближе",n=>ZoomBay(n));
            float last=-1;
            readLens=()=>{
                detail.interactable=Picked!=null;
                if(insideRange==last)return;
                last=insideRange;
                range.text=$"{last:N1} м";
                paper.Summary("Камера   "+range.text);
            };
            Pair(238,"Обзор","Влево","Вправо",n=>AimBay(insideYaw+15*n,insidePitch));
            Pair(286,"Высота","Ниже","Выше",n=>AimBay(insideYaw,insidePitch+12*n));
            ui.CaptionAt(box,"Сдвиг",20,363,96,16,Secondary);
            void Shift(float x,string tip,float angle,int dx,int dy)
            {
                var arrow=ui.Icon(box,"ArrowLeft",x,363,19,Lavender).rectTransform;
                arrow.pivot=Vector2.one*.5f;
                arrow.anchoredPosition=new Vector2(x,-363);
                arrow.localRotation=Quaternion.Euler(0,0,angle);
                ui.Hit(box,"Сдвиг "+tip,x-24,340,48,46,()=>PanBay(dx*.13f,dy*.13f),null,"Сдвинуть камеру "+tip);
            }
            Shift(155,"влево",0,-1,0);Shift(212,"вверх",-90,0,1);
            Shift(268,"вниз",90,0,-1);Shift(325,"вправо",180,1,0);
            paper.SetHeight(399);
        }

        void TurnInHand(V axis,float angle)
        {
            handRotation=(handRotation*Quaternion.AngleAxis(angle,axis)).normalized;
            previewValid=false;
        }

        void OrientationControls(OaToolWindow paper)
        {
            var box=paper.Rebuild();
            ui.CaptionAt(box,"Шаг",20,87,85,16,Secondary);
            int i=0;
            foreach(int degrees in new[]{5,15,45,90})
            {
                ui.Button(box,degrees+"°",101+64*i++,65,60,44,()=>{turnIncrement=degrees;OrientationControls(paper);},
                    false,null,turnIncrement==degrees);
            }
            void AxisPair(string label,V axis,float x)
            {
                ui.CaptionAt(box,label,x,140,105,16,Secondary,600,TextAnchor.MiddleCenter);
                void Turn(int sign)=>TurnInHand(axis,sign*turnIncrement);
                ui.Button(box,"−",x,160,50,45,()=>Turn(-1)).name="Поворот "+label+" −";
                ui.Button(box,"+",x+55,160,50,45,()=>Turn(1)).name="Поворот "+label+" +";
            }
            AxisPair("X",V.right,16);
            AxisPair("Y",V.up,132);
            AxisPair("Z",V.forward,248);
            var angles=ui.CaptionAt(box,"",16,229,337,16,Lavender,600,TextAnchor.MiddleCenter);
            Quaternion seen=default;
            readTurns=()=>{
                if(seen==handRotation)return;
                seen=handRotation;
                var e=seen.eulerAngles;
                paper.Summary("Поворот    "+turnIncrement+"°");
                angles.text=$"X {Mathf.DeltaAngle(0,e.x):0}°      Y {Mathf.DeltaAngle(0,e.y):0}°      Z {Mathf.DeltaAngle(0,e.z):0}°";
            };
            ui.Button(box,"Сбросить",16,254,159,46,()=>{handRotation=Quaternion.identity;previewValid=false;});
            ui.Button(box,"Готово",184,254,169,46,()=>{if(paper.Pinned)paper.ToggleFold();else paper.Close();},false,"Check");
            paper.SetHeight(313);
        }

        // Use the same wheel units and angular travel as the flight camera.
        // Match the focus plane's apparent size across the wide-angle part of the track.
        static float WorkshopFov(float distance)=>Mathf.SmoothStep(46,74,Mathf.InverseLerp(66,108,distance));
        static float HalfFrame(float distance)=>distance*Mathf.Tan(WorkshopFov(distance)*(.5f*Mathf.Deg2Rad));

        void LimitBay()
        {
            bayTarget.x=Mathf.Clamp(bayTarget.x,-16,16);
            bayTarget.z=Mathf.Clamp(bayTarget.z,-16,16);
            bayTarget.y=Mathf.Clamp(bayTarget.y,.65f,136);
            // Clamp the requested angle too. Otherwise the wheel or a drag can
            // keep rotating through the floor for many degrees without feedback.
            float Limit(float ceiling)=>Mathf.Asin(Mathf.Clamp((ceiling-bayTarget.y)/insideRange,-1,1))*Mathf.Rad2Deg;
            insidePitch=Mathf.Clamp(insidePitch,Mathf.Max(-88,Limit(.64f)),Mathf.Min(88,Limit(141)));
            refreshMount=true;
        }

        void AimBay(float yaw,float pitch)
        {
            insideYaw=Mathf.Repeat(yaw+180,360)-180;
            insidePitch=pitch;
            LimitBay();
        }

        void OrbitBay(Vector2 delta)
        {
            float scale=Mathf.Rad2Deg/Mathf.Max(360,Screen.height);
            AimBay(insideYaw+delta.x*scale*4.8f,insidePitch-delta.y*scale*3.8f);
        }

        void PanBay(float dx,float dy)
        {
            bayTarget+=Quaternion.Euler(insidePitch,insideYaw,0)*new V(dx,dy,0)*(HalfFrame(insideRange)*2);
            LimitBay();
        }

        void ZoomBay(double steps,Vector2? anchor=null)
        {
            if(steps==0)return;
            float limit=inspection==null?1.2f:Mathf.Max(inspection.Height*.5f,inspection.Radius)+.12f;
            float scale=Mathf.Exp(Mathf.Clamp(-(float)steps*.17f,-.58f,.58f));
            float next=Mathf.Clamp(insideRange*scale,limit,inspection==null?108:40);
            if(anchor.HasValue && inspection==null && next!=insideRange)
            {
                var origin=Center.Workshop.Root.localPosition;
                var point=LocalPoint(anchor.Value,bayTarget-origin)+origin;
                bayTarget+=(point-bayTarget)*(1-HalfFrame(next)/HalfFrame(insideRange));
            }
            insideRange=next;
            LimitBay();
        }

        RectTransform partsBin;
        readonly System.Collections.Generic.HashSet<int> dragTree=new();
        bool hoveringBin;
        bool FromBench=>dragged && dragId!=0 && Workbench.Selected==dragId && !draggingPart.HasValue &&
                        !carrying && !onHandle && buildTool==BuildTool.Select;
        bool CanDiscard=>FromBench && !hide && !showFiles && !showTree && !stageDesk &&
                         !catalogFolded && !library && partsBin && partsBin.gameObject.activeInHierarchy;

        // Only the top raycast counts. A floating tool covering the shelf
        // is never a destructive drop zone.
        bool CatalogueHit=>uiObjects.Count>0 && uiObjects[0].gameObject.transform.IsChildOf(partsBin);
        bool OverCatalogue(Vector2 point)=>CanDiscard && !OverWorkbench(point) && CatalogueHit;

        void DiscardBranch()
        {
            int before=Drawing.parts.Count;
            CancelDrag();
            Workbench.Delete();
            RefreshDrawing($"Удалено деталей   {before-Drawing.parts.Count}   ·   Отменить   Ctrl + Z",Drawing.parts.Count==0);
        }

        void CatalogueDropTarget()
        {
            // Non-interactive paint above the catalogue keeps its hit geometry
            // intact. This is armed only by a real drag originating in 3D.
            if(catalogFolded || library || !partsBin)return;
            var tint=ui.Image(page,Sheet,15,61,445,H-78);
            var shade=tint.rectTransform;
            shade.name="Удаление в каталоге";
            var banner=ui.Image(shade,TileArt,22,(H-78)*.43f-70,401,144);
            var box=banner.rectTransform;
            var marker=ui.Icon(box,"X",47,54,30);
            var title=ui.CaptionAt(box,"",83,53,298,21,null,700);
            var info=ui.CaptionAt(box,"",32,102,340,16,Secondary,600,TextAnchor.MiddleCenter);
            shade.gameObject.SetActive(false);
            int lastCount=0;
            onInstrument+=()=>{
                bool shown=CanDiscard;
                if(shade.gameObject.activeSelf!=shown)shade.gameObject.SetActive(shown);
                if(!shown)return;
                ui.HideTip();
                bool hot=hoveringBin;
                tint.color=new Color(1,1,1,hot?.88f:.51f);
                marker.color=title.color=hot?Danger:OaTheme.Text;
                title.text=hot?"Отпусти, чтобы удалить":"Сюда для удаления";
                if(lastCount==dragTree.Count)return;
                lastCount=dragTree.Count;
                info.text=lastCount==1?"Выбрана одна деталь   ·   Esc отменит":$"Деталей в ветви    {lastCount}   ·   Esc отменит";
            };
        }

        void LaunchSelection()
        {
            int parked=Drawing.parts.Count-LaunchDrawing.parts.Count;
            if(parked<=0)return;
            var strip=ui.Panel(page,W*.5f-188,125,440,58,TileArt);
            ui.Icon(strip,"Rocket",27,29,20,Success);
            ui.CaptionAt(strip,"На старт   "+LaunchDrawing.parts.Count,47,29,108,16,null,700);
            ui.CaptionAt(strip,"В цехе   "+parked,155,29,96,16,Secondary);
            var choose=ui.Button(strip,"Сделать основной",254,7,179,44,()=>{
                if(Picked!=null && LaunchDrawing.Find(Picked.id)==null && !InHand)
                    EditBranch(()=>Workbench.SetLaunchStack(Picked.id));
            },false,"Target",false,"Назначить аппарат для выкатки. Остальные останутся в чертеже");
            var idle=ui.CaptionAt(strip,"Выбери другую сборку",246,29,180,15,Secondary);
            onInstrument+=()=>{
                bool visible=!InHand && !showFiles && !showTree;
                if(strip.gameObject.activeSelf!=visible)strip.gameObject.SetActive(visible);
                bool other=Picked!=null && LaunchDrawing.Find(Picked.id)==null;
                if(choose.gameObject.activeSelf!=other)
                {
                    choose.gameObject.SetActive(other);
                    idle.gameObject.SetActive(!other);
                }
            };
            idle.gameObject.SetActive(false);
        }

        void EmptyWorkshop()
        {
            bool example=NewCatalogue;
            float height=example?212:134;
            var empty=ui.Panel(page,W-313,H-height-17,296,height,TileArt);
            ui.Icon(empty,"FolderOpen",29,30,20,Lavender);
            ui.CaptionAt(empty,example?"Пример для сборки":"Начать с чертежа",51,30,229,18,null,700);
            if(example)
            {
                var suggestion=WorkshopSuggestion();
                ui.Button(empty,"Пример «"+suggestion.title+"»",14,54,268,48,()=>{
                    if(InBay && NewCatalogue && Drawing.parts.Count==0 && !InHand)suggestion.open();
                },false,"Rocket",false,"Можно изменить любую деталь. Оплата при выкатке.");
                ui.CaptionAt(empty,"Выкатка   ·   "+Coins(suggestion.price),16,122,264,16,
                    suggestion.price>Career.Balance?Warning:Secondary,600,TextAnchor.MiddleCenter);
            }
            ui.Button(empty,"Образцы и сохранения",14,height-73,268,56,()=>Files(true),false,"ChevronRight");
            onInstrument+=()=>{
                bool visible=!InHand;
                if(empty.gameObject.activeSelf!=visible)empty.gameObject.SetActive(visible);
            };
        }

        void WorkshopStrip()
        {
            CatalogueDropTarget();LaunchSelection();
            var lens=ui.Panel(page,BenchLeft+598,H-78,188,62,TileArt);
            ui.Icon(lens,"Minus",25,31,21,Secondary);
            ui.Hit(lens,"Обзор дальше",2,6,46,50,()=>ZoomBay(-1),null,"Отдалить камеру");
            ui.Icon(lens,"Plus",71,31,21,Secondary);
            ui.Hit(lens,"Обзор ближе",48,6,46,50,()=>ZoomBay(1),null,"Приблизить камеру");
            ui.Icon(lens,"Camera",117,31,23,OaTheme.Text);
            ui.Hit(lens,"Камера",94,6,46,50,ToggleCameraPaper,null,
                "Правая кнопка — обзор, средняя — сдвиг, колесо — масштаб");
            var cameraLine=ui.Image(lens,null,99,53,36,3,Accent);
            ui.Icon(lens,OaSymbols.Focus,163,31,23,OaTheme.Text);
            ui.Hit(lens,"В кадр",140,6,46,50,()=>FrameVehicle(),null,"Показать весь аппарат    F");
            var idle=ui.Panel(page,Mathf.Max(762,W*.5f-196),62,476,46,TileArt);
            var info=ui.CaptionAt(idle,"",15,23,446,16,Secondary,600,TextAnchor.MiddleCenter);
            var carry=ui.Panel(page,W*.5f-417,H-168,834,77,TileArt);
            var caption=ui.CaptionAt(carry,"",21,24,372,17,null,700);
            var detail=ui.CaptionAt(carry,"",21,52,372,16,Secondary);
            var place=ui.Button(carry,"Свободно",401,14,125,49,()=>{
                nextMount=freeMode?Mount.Bottom:Mount.Free;previewValid=false;
            },false,null,false,"Переключить свободную установку и сборку по узлам");
            var mode=place.GetComponentInChildren<UnityEngine.UI.Text>(true);
            var turn=ui.Button(carry,"Поворот",532,14,127,49,ToggleTurnPaper,
                false,"Rotate3D",false,"Повернуть деталь в руке");
            var turnLine=ui.Image(carry,null,540,59,111,3,OaTheme.Focus);
            ui.Icon(carry,"Icons/Flight/Camera",689,38,22);
            ui.Hit(carry,"Вид в руке",665,14,48,49,ToggleCameraPaper,null,"Управление камерой");
            ui.Button(carry,"Отмена",718,14,103,49,CancelDrag,false,null,false,"Вернуть деталь    Esc");
            onInstrument+=()=>{
                bool held=InHand;
                cameraLine.enabled=lensTool!=null;
                turnLine.enabled=turnTool!=null;
                if(held && idle.gameObject.activeSelf)idle.gameObject.SetActive(false);
                if(carry.gameObject.activeSelf!=held)carry.gameObject.SetActive(held);
                if(!held)
                {
                    bool message=notice!=null && (confirmPad || Time.unscaledTime<messageUntil);
                    bool saved=!message && Time.unscaledTime<saveUntil;
                    string body=message?notice:saved?saveMessage:Drawing.parts.Count==0?"Перетащи первую деталь из каталога в цех":
                        lensTool!=null?"Правая кнопка — обзор    ·    Колесо — зум":
                        buildTool!=BuildTool.Select?"Тяни за ось или используй кнопки у детали":
                        catalogFolded || library?"Открой каталог, чтобы взять деталь":null;
                    if(idle.gameObject.activeSelf!=(body!=null))idle.gameObject.SetActive(body!=null);
                    info.text=body??"";
                    info.color=message?OaTheme.Focus:saved?OaTheme.Text:Secondary;
                    return;
                }
                bool picking=buildTool==BuildTool.Select;
                place.interactable=turn.interactable=picking;
                mode.text=freeMode?"К узлам":"Свободно";
                if(!picking)
                {
                    string unit=buildTool==BuildTool.Translate?" м":"°";
                    caption.text=$"Ось {"XYZ"[axisFilter]}    {valueShown:+0.00;-0.00;0}{unit}";
                    detail.color=Secondary;
                    detail.text="Отпусти кнопку для установки";
                    return;
                }
                var item=draggingPart.HasValue?PartSpec.Get(draggingPart.Value):Drawing.Find(sourceId)?.Spec;
                caption.text=item==null?"Стыковка":item.Code+"   "+item.Name+"    /    "+item.Size;
                if(hoveringBin)
                {
                    detail.color=Danger;detail.text="Отпусти над каталогом для удаления";return;
                }
                if(hintReason!=null)
                {
                    detail.color=Warning;detail.text=hintReason;return;
                }
                var host=Drawing.Find(joinHost);
                detail.color=host!=null?Success:Secondary;
                if(host!=null)
                {
                    string joint=joinFace==Mount.Side?$"сбоку · {joinHeight:+0.00;-0.00;0} м":
                        joinFace==Mount.Top?"сверху":"снизу";
                    detail.text=$"{host.Spec.Code} {joint}    ·    "+(carrying?"Нажми для стыковки":"Отпусти для стыковки");
                }
                else if(Drawing.parts.Count==0)detail.text="Укажи место для первой детали";
                else if(freeMode)detail.text="Свободно    ·    Установка без соединения";
                else if(trial!=null || item==null)detail.text=carrying?"Нажми, чтобы оставить отдельно":
                    FromBench?"Оставить рядом   ·   В каталог для удаления":"Отпусти, чтобы оставить отдельно";
                else detail.text=MountAdvice(item.Kind);
            };
        }
    }
}
