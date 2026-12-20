using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const string CameraGlyph="Icons/Flight/Camera";
        bool sightMarks=true;

        void AimBy(Vector2 step)
        {
            if(!FinderActive || SelectedLens==null || step==Vector2.zero)return;
            var aim=new LensPose(Payload.Site,default,azimuth,altitude,aimTarget);
            var spec=OpticalTrain.For(instrument);
            var dir=aim.Ray(step.x*2*math.tan(spec.WidthRad(opticalZoom)/2),step.y*2*math.tan(spec.HeightRad(opticalZoom)/2));
            var moved=new LensPose(Payload.Site,default,aim.Bearing,aim.Elevation,direction:dir);
            SetPointing(moved.Bearing,moved.Elevation,opticalZoom);
        }

        void ChangeStop(int delta)=>SetPointing(azimuth,altitude,opticalZoom+delta,aimTarget);

        void AimAt(int target)
        {
            if(!FinderActive || SelectedLens==null)return;
            if(target<0)SetPointing(boresight.Bearing,boresight.Elevation,opticalZoom);
            else
            {
                var site=Payload.Site;
                double d=math.distance(site.Observer,Snapshot[target].Position);
                var angle=2*math.asin(math.saturate(Catalogue[target].Radius/d));
                var spec=OpticalTrain.For(instrument);
                SetPointing(azimuth,altitude,spec.Suggested(angle),target);
            }
        }

        void FinderKeys(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame){CloseScience();return;}
            if(k.tabKey.wasPressedThisFrame){CycleLens();return;}
            if(k.ctrlKey.isPressed && k.spaceKey.wasPressedThisFrame){Clock.Toggle();return;}
            if(k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)TakePhoto();
            if(k.equalsKey.wasPressedThisFrame)ChangeStop(1);
            if(k.minusKey.wasPressedThisFrame)ChangeStop(-1);
            float x=(k.dKey.isPressed || k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed || k.leftArrowKey.isPressed?1:0);
            float y=(k.wKey.isPressed || k.upArrowKey.isPressed?1:0)-(k.sKey.isPressed || k.downArrowKey.isPressed?1:0);
            if(x!=0 || y!=0)AimBy(new Vector2(x,y)*((k.shiftKey.isPressed?.08f:.65f)*Mathf.Min(.12f,Time.unscaledDeltaTime)));
        }

        void FinderDesk()
        {
            if(SelectedLens is not { } part || Payload.Broken){CloseScience();return;}
            SkyBackdrop();
            var root=FitBoard(page,W,H);
            var spec=OpticalTrain.For(part.kind);
            var top=ui.Panel(root,40,32,1840,84,TileArt);
            ui.Tool(top,"ArrowLeft",44,42,()=>ChangeSciencePage(LabPage.Sensors),"К приборам");
            bool canMeasure=Payload.Spectrometer(opticId)!=null;
            bool spectral=MeasuringSpectrum;
            ui.CaptionAt(top,part.Spec.Code+"    /    "+part.Spec.Name,96,42,canMeasure?340:532,24,null,700);
            if(canMeasure)ui.Button(top,"Спектр",454,16,198,52,ToggleSpectrum,false,OaSymbols.Spectrum,spectral,
                "Записать 65 каналов с основного объекта вместе с кадром    /    +620 Дж");
            var context=ui.CaptionAt(top,"",684,42,462,17,Secondary,600,Middle);
            var pause=ui.Icon(top,"Pause",1178,42,22);
            ui.Hit(top,"Пауза",1154,18,48,48,()=>Clock.Toggle(),null,"Пауза    Ctrl + Пробел");
            if(NextLens()!=0)ui.Button(top,"Сменить",1293,16,207,52,CycleLens,false,CameraGlyph,false,"Другой прибор    Tab");
            ui.Button(top,"Снимки",1512,16,218,52,()=>ShowPictures(LastFrame),false,OaSymbols.Gallery);
            ui.Tool(top,"X",1793,42,CloseScience,"Закрыть    Esc");

            var tube=OaControls.Node(root,"Поле зрения",40,143,1408,792);
            ui.Image(tube,null,0,0,1408,792,Ink);
            var pad=OaControls.Node(tube,"Объектив",0,0,1408,792).gameObject.AddComponent<FinderPad>();
            finderOutput=pad;
            pad.Aim=AimBy;
            pad.Zoom=ChangeStop;
            pad.texture=monitor;
            pad.color=monitor?Color.white:Color.clear;
            if(sightMarks)
            {
                // Screen-space sight never enters the saved frame.
                foreach(int sign in new[]{-1,1})
                {
                    ui.Image(tube,null,692+sign*28,395,24,2,OaTheme.Text);
                    ui.Image(tube,null,703,384+sign*28,2,24,OaTheme.Text);
                }
            }

            var side=ui.Panel(root,1472,140,408,800,CardArt);
            ui.CaptionAt(side,"Наведение",28,46,296,22,null,700);
            ui.Tool(side,sightMarks?"Crosshair":"LocateFixed",356,46,()=>{sightMarks=!sightMarks;uiDirty=true;},"Прицел");
            void Step(int sign)
            {
                int index=aimTarget<0?Payload.Site.Primary:aimTarget;
                AimAt((index+sign+Catalogue.Count)%Catalogue.Count);
            }
            ui.Button(side,"‹",26,90,54,56,()=>Step(-1));
            var body=ui.Button(side,"Автовыбор",88,90,232,56,()=>
            {
                int start=aimTarget<0?Payload.Site.Primary:aimTarget;
                AimAt(ScienceSky.Next(Payload.Site,start,1,true));
            },false,"Target",false,"Следующее тело над горизонтом").GetComponentInChildren<Text>();
            ui.Button(side,"›",328,90,54,56,()=>Step(1));
            var mode=ui.CaptionAt(side,"",27,181,354,16,Secondary);
            ui.Button(side,"Горизонт",26,211,172,46,()=>SetPointing(boresight.Bearing,0,opticalZoom));
            ui.Button(side,"Вручную",208,211,174,46,()=>AimAt(-1));
            var angles=ui.CaptionAt(side,"",27,299,354,18);
            ui.Rule(side,28,338,352);
            ui.CaptionAt(side,"Увеличение",28,378,267,20,null,700);
            var zoom=ui.CaptionAt(side,"",260,378,116,20,Lavender,700,TextAnchor.MiddleRight);
            ui.Tool(side,"Minus",47,432,()=>ChangeStop(-1),"Отдалить");
            ui.Tool(side,"Plus",358,432,()=>ChangeStop(1),"Приблизить");
            var stops=new Image[OpticalTrain.Stops+1];
            for(int i=0;i<stops.Length;i++)
            {
                int step=i;
                int x=86+i*35;
                stops[i]=ui.Image(side,null,x,429,27,6,Line);
                ui.Hit(side,"Фокус "+i,x-3,410,34,44,()=>ChangeStop(step-opticalZoom));
            }
            var detail=ui.CaptionAt(side,"",27,491,354,16,Secondary);
            int cost=spec.Joules+(spectral?SpectralTrace.Joules:0);
            string capture=spectral?"Кадр и 65 каналов":$"{spec.Width} × {spec.Height}";
            ui.CaptionAt(side,$"{capture}    /    {cost} Дж",27,531,354,16,spectral?OaTheme.Focus:Secondary);
            bool fixedAxis=part.kind==K.Observatory;
            if(fixedAxis)ui.Button(side,"Навести аппарат",26,568,356,50,()=>
            {
                opticNote=SlewTelescope()?(aimTarget>=0?"Слежение SAS    /    "+Catalogue[aimTarget].Name:"Задано направление SAS"):"Нужен ручной полёт вне рельсов";
            },false,"Orbit");
            else ui.CaptionAt(side,part.kind==K.Reflector?"Выдвижная платформа    /    до 120°":"Поворотная оптика",27,594,354,16,Secondary);
            ui.Rule(side,28,649,352);
            var charge=ui.CaptionAt(side,"",27,687,354,16,Secondary);
            var trigger=ui.Button(side,spectral?"Снять спектр":"Сделать снимок",26,719,356,58,()=>TakePhoto(),true,spectral?OaSymbols.Spectrum:CameraGlyph,false,"Снимок    Пробел");
            ui.CaptionAt(root,"Наведение мышью или WASD     /     Зум колесом     /     Снимок пробелом",45,996,940,17,Secondary);
            var status=ui.CaptionAt(root,"",957,996,487,18,Lavender,600,TextAnchor.MiddleRight);
            if(LastFrame!=null)ui.Button(root,"Последний снимок",1472,968,408,56,()=>ShowPictures(LastFrame),false,OaSymbols.Gallery);
            onTelemetry+=()=>
            {
                if(Payload==null || !FinderActive)return;
                context.text=$"{Payload.Site.Body.Name}    /    {FieldNotes.Height(Payload.Site.Air.Altitude)}     /     {(Clock.Paused?"Пауза":Clock.Rate+"×")}";
                pause.sprite=ui.Kit.Art("Icons/Common/"+(Clock.Paused?"Play-Bold":"Pause"));
                if(monitor){pad.texture=monitor;pad.color=Color.white;}
                body.text=aimTarget<0?"Свободно":Catalogue[aimTarget].Name;
                double angle=math.degrees(math.acos(math.clamp(math.dot(boresight.Forward,requestedPose.Forward),-1,1)));
                string cover=aimTarget<0 || aimTarget==Payload.Site.Primary?null:new ScienceSky(Payload.Site,aimTarget).Obstacle;
                bool tooBig=aimTarget>=0 && aimTarget!=Payload.Site.Primary &&
                    2*math.asin(math.saturate(Catalogue[aimTarget].Radius/math.distance(Payload.Site.Observer,Snapshot[aimTarget].Position)))>
                        spec.HeightRad(opticalZoom);
                mode.text=stopReached?"Предел поворота трубы":cover!=null?"Центр закрывает "+cover:
                    fixedAxis && (angle>.01 || !tooBig)?$"До цели   {angle:F2}°":tooBig?"Диск выходит за границы кадра":aimTarget<0?"Щёлкни по точке в кадре":"Слежение за центром диска";
                mode.color=stopReached || cover!=null || tooBig?Warning:Secondary;
                angles.text=$"Азимут   {boresight.Bearing:F1}°      Высота   {boresight.Elevation:F1}°";
                zoom.text=$"{spec.Focal(opticalZoom)/spec.First:F1}×";
                for(int i=0;i<stops.Length;i++)stops[i].color=i<=opticalZoom?Lavender:Line;
                detail.text=$"{spec.Focal(opticalZoom):N0} мм    /    Поле {math.degrees(spec.WidthRad(opticalZoom)):F3}°";
                var warning=ExposureWarning(spectral);
                charge.text=warning??$"Заряд   {Payload.Bus.Charge/1000:N1} кДж";
                charge.color=warning!=null?Warning:Secondary;
                trigger.interactable=warning==null && !shutter;
                status.text=warning==opticNote?"":opticNote??"";
            };
        }
    }
}
