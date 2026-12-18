using UnityEngine;
using UnityEngine.UI;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum BayFlyout { None, Camera, Part }
        BayFlyout bayFlyout;
        float turnIncrement=90;

        void ToggleBay(BayFlyout next)
        {
            bayFlyout=bayFlyout==next?BayFlyout.None:next;
            snapMenu=false;HidePartCommands();
            uiDirty=true;
        }

        bool commandsAtCard,removeTogether;
        int removeCount;
        void HidePartCommands()
        {
            advancedTools=false;
            removeCount=0;
        }
        void TogglePartCommands(bool fromCard)
        {
            if(advancedTools)HidePartCommands();
            else if(Picked!=null)
            {
                CancelDrag();
                detailStats=snapMenu=showTree=false;
                bayFlyout=BayFlyout.None;
                commandsAtCard=fromCard;
                advancedTools=true;
                removeCount=0;
            }
            uiDirty=true;
        }

        void PartCommands()
        {
            var part=Picked;
            if(part==null)return;
            bool linked=Workbench.Partners>1;
            float x=commandsAtCard?W-728:catalogFolded?96:447;
            float height=removeCount>0?218:linked?414:362;
            float top=commandsAtCard?H-192-height:catalogFolded?337:262;
            var panel=ui.Panel(page,x,top,340,height);
            ui.CaptionAt(panel,part.Spec.Code+"   "+part.Spec.Name,20,34,258,18,null,700);
            ui.Tool(panel,"X",307,34,()=>TogglePartCommands(false),"Закрыть");
            void Run(System.Action action)
            {
                HidePartCommands();
                action();
                uiDirty=true;
            }
            if(removeCount>0)
            {
                ui.CaptionAt(panel,removeTogether?"Удалить группу целиком?":"Удалить ветвь целиком?",20,87,300,18,Warning,700);
                ui.CaptionAt(panel,$"Всего деталей   ·   {removeCount}",20,118,302,16,Secondary);
                ui.Button(panel,"Назад",15,151,143,49,()=>{removeCount=0;uiDirty=true;},false,"ArrowLeft");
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
                // Use the ordinary edit on a throwaway workshop to count precisely
                // the affected subtrees, including overlapping symmetry banks.
                var test=new VehicleWorkshop(Drawing,part.id);
                test.Delete(together);
                int n=Drawing.parts.Count-test.Drawing.parts.Count;
                if(n<=1){Remove(together);return;}
                removeCount=n;removeTogether=together;uiDirty=true;
            }
            bool node=part.parent!=0;
            void ActionRow(int row,string code,string title,string hint,System.Action command)
            {
                ui.Button(panel,title,14,66+row*52,312,46,command==null?null:()=>Run(command),false,code,false,hint).name=code;
            }
            ActionRow(0,"Copy","Копировать ветвь","Копия с дочерними деталями    Ctrl + D",()=>TakeBundle(Workbench.CaptureBranch()));
            ActionRow(1,"Target","Сделать корневой","Назначить началом сборки",node?()=>EditBranch(Workbench.Root):null);
            ActionRow(2,"Unplug","Отсоединить ветвь","Оставить рядом без соединения",node?()=>EditBranch(
                ()=>Workbench.Edit(p=>{p.parent=0;p.bank=0;})):null);
            ActionRow(3,"Minus","Извлечь из стыка","Сомкнуть секции сверху и снизу",
                node && Drawing.parts.Exists(p=>p.parent==part.id)?ExtractModule:null);
            ui.Rule(panel,18,283,304);
            ui.Button(panel,"Удалить ветвь",14,296,312,46,()=>Request(false),false,"X",false,"Только выбранная ветвь");
            if(linked)ui.Button(panel,"Удалить всю группу",14,348,312,46,()=>Request(true),false,"X",false,"Вместе с симметричными копиями");
        }

        void CameraControls()
        {
            var box=ui.Panel(page,W*.5f+44,H-518,370,408);
            ui.Icon(box,"Icons/Flight/Camera",33,33,23,Lavender);
            ui.CaptionAt(box,"Камера",56,33,115,19,null,700);
            var range=ui.CaptionAt(box,"",177,33,127,17,Secondary,600,TextAnchor.MiddleRight);
            float last=-1;
            onInstrument+=()=>{
                if(insideRange==last)return;
                last=insideRange;range.text=$"{last:N1} м";
            };
            ui.Tool(box,"X",335,33,()=>ToggleBay(BayFlyout.Camera),"Закрыть");
            ui.Button(box,"Весь аппарат",16,65,161,46,()=>FrameVehicle(),false,"Scan");
            ui.Button(box,"К детали",184,65,169,46,Picked==null?null:()=>FrameVehicle(true),false,"LocateFixed");
            ui.Button(box,"Спереди",16,117,108,44,()=>AimBay(0,0));
            ui.Button(box,"Сбоку",131,117,108,44,()=>AimBay(90,0));
            ui.Button(box,"Сверху",246,117,107,44,()=>AimBay(0,88));
            ui.Rule(box,18,176,334);
            void Pair(float y,string label,string back,string next,System.Action<int> act)
            {
                ui.CaptionAt(box,label,20,y+21,103,16,Secondary);
                ui.Button(box,back,130,y,108,42,()=>act(-1));
                ui.Button(box,next,245,y,108,42,()=>act(1));
            }
            Pair(190,"Масштаб","Дальше","Ближе",n=>ZoomBay(n));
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
        }

        void TurnInHand(V axis,float angle)
        {
            handRotation=(handRotation*Quaternion.AngleAxis(angle,axis)).normalized;
            previewValid=false;
        }

        void OrientationControls()
        {
            var box=ui.Panel(page,W*.5f+44,H-430,370,320);
            ui.CaptionAt(box,"Поворот детали",21,33,264,19,null,700);
            ui.Tool(box,"X",335,33,()=>ToggleBay(BayFlyout.Part),"Закрыть");
            ui.CaptionAt(box,"Шаг",20,87,85,16,Secondary);
            int i=0;
            foreach(int degrees in new[]{5,15,45,90})
            {
                ui.Button(box,degrees+"°",101+64*i++,65,60,44,()=>{turnIncrement=degrees;uiDirty=true;},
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
            onInstrument+=()=>{
                if(seen==handRotation)return;
                seen=handRotation;
                var e=seen.eulerAngles;
                angles.text=$"X {Mathf.DeltaAngle(0,e.x):0}°      Y {Mathf.DeltaAngle(0,e.y):0}°      Z {Mathf.DeltaAngle(0,e.z):0}°";
            };
            ui.Button(box,"Сбросить",16,254,159,46,()=>{handRotation=Quaternion.identity;previewValid=false;});
            ui.Button(box,"Готово",184,254,169,46,()=>ToggleBay(BayFlyout.Part),false,"Check");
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

        void WorkshopStrip()
        {
            var idle=ui.Panel(page,W*.5f-376,H-90,752,66,TileArt);
            var legend=OaControls.Node(idle,"Работа с каталогом",0,0,427,66);
            void Hint(string icon,string action,float x,float size)
            {
                ui.Icon(legend,icon,x,33,18,Secondary);
                ui.CaptionAt(legend,action,x+19,33,size,16,Secondary);
            }
            Hint("Search","Осмотр",29,79);
            Hint("MousePointer2","Перетащить",135,118);
            Hint("Plus","Прикрепить",280,130);
            var info=ui.CaptionAt(idle,"",20,33,411,16,Secondary);
            ui.Button(idle,"Камера",445,10,151,46,()=>ToggleBay(BayFlyout.Camera),
                false,"Icons/Flight/Camera",bayFlyout==BayFlyout.Camera,bayFlyout==BayFlyout.Camera?null:"Правая кнопка — обзор, средняя — сдвиг, колесо — масштаб");
            ui.Button(idle,"В кадр",602,10,139,46,()=>FrameVehicle(),false,"Scan",false,"Показать весь аппарат    F");

            var carry=ui.Panel(page,W*.5f-417,H-101,834,77,TileArt);
            var caption=ui.CaptionAt(carry,"",21,24,372,17,null,700);
            var detail=ui.CaptionAt(carry,"",21,52,372,16,Secondary);
            var place=ui.Button(carry,"Свободно",401,14,125,49,()=>{
                nextMount=freeMode?Mount.Bottom:Mount.Free;previewValid=false;
            },false,null,false,"Переключить свободную установку и сборку по узлам");
            var mode=place.GetComponentInChildren<UnityEngine.UI.Text>(true);
            var turn=ui.Button(carry,"Поворот",532,14,127,49,()=>ToggleBay(BayFlyout.Part),
                false,"Rotate3D",bayFlyout==BayFlyout.Part,"Повернуть деталь в руке");
            ui.Tool(carry,"Icons/Flight/Camera",689,38,()=>ToggleBay(BayFlyout.Camera),"Управление камерой");
            ui.Button(carry,"Отмена",718,14,103,49,CancelDrag,false,null,false,"Вернуть деталь    Esc");
            onInstrument+=()=>{
                bool held=InHand;
                if(idle.gameObject.activeSelf==held)idle.gameObject.SetActive(!held);
                if(carry.gameObject.activeSelf!=held)carry.gameObject.SetActive(held);
                if(!held)
                {
                    bool message=notice!=null && (confirmPad || Time.unscaledTime<messageUntil);
                    string body=message?notice:Drawing.parts.Count==0?"Выбери первую деталь в каталоге":
                        bayFlyout==BayFlyout.Camera?"Правая кнопка — обзор    ·    Колесо — зум":
                        buildTool!=BuildTool.Select?"Тяни за ось или используй кнопки у детали":
                        catalogFolded || library?"Открой каталог, чтобы взять деталь":null;
                    if(legend.gameObject.activeSelf!=(body==null))legend.gameObject.SetActive(body==null);
                    info.text=body??"";
                    info.color=message?OaTheme.Focus:Secondary;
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
                caption.text=item==null?"Стыковка":item.Code+"   "+item.Name;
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
                else if(trial!=null || item==null)detail.text="Перемести в нужное место";
                else detail.text=MountAdvice(item.Kind);
            };
            if(bayFlyout==BayFlyout.Camera)CameraControls();
            if(bayFlyout==BayFlyout.Part)OrientationControls();
        }
    }
}
