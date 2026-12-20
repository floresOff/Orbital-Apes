using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        LabPage rollOrigin;
        ScienceReading previousReading;
        string photoId,subjectId,photoError;
        K? cameraKind;
        bool oldest,aboardOnly,fullPhoto;
        int subjectIndex;
        List<ExposureIndex.Entry> roll;
        readonly Dictionary<string,Texture2D> film=new();
        readonly List<(RawImage raw,PhotoPlate frame)> thumbs=new();

        void ShowPictures(ScienceReading selected=null)
        {
            if(labPage!=LabPage.Gallery)
            {
                rollOrigin=labPage;
                previousReading=selectedReading;
            }
            photoId=selected?.id;
            cameraKind=null;
            subjectId=photoError=null;
            aboardOnly=oldest=fullPhoto=rulerVisible=spectrumVisible=spectraOnly=false;
            compareId=null;
            selectedChannel=-1;
            subjectIndex=0;
            ChangeSciencePage(LabPage.Gallery);
        }

        void BackFromRoll()
        {
            if(fullPhoto){fullPhoto=false;uiDirty=true;return;}
            if(spectrumVisible){spectrumVisible=false;uiDirty=true;return;}
            if(rollOrigin==LabPage.Finder && OpenOptics(opticId,requestSpectrum))return;
            ChangeSciencePage(rollOrigin==LabPage.Finder?LabPage.Sensors:rollOrigin,previousReading);
        }

        void Slide(int sign)
        {
            if(roll==null || roll.Count<2)return;
            int at=roll.FindIndex(e=>e.Reading.id==photoId);
            photoId=roll[(at+sign+roll.Count)%roll.Count].Reading.id;
            subjectIndex=0;
            photoError=null;
            uiDirty=true;
        }

        void GalleryKeys(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame){BackFromRoll();return;}
            if(k.nKey.wasPressedThisFrame){CloseScience();return;}
            if(k.leftArrowKey.wasPressedThisFrame)Slide(-1);
            if(k.rightArrowKey.wasPressedThisFrame)Slide(1);
            if(k.enterKey.wasPressedThisFrame && roll?.Count>0){fullPhoto=!fullPhoto;uiDirty=true;}
            if(!atLaboratory && k.ctrlKey.isPressed && k.spaceKey.wasPressedThisFrame)Clock.Toggle();
        }

        static string Subject(PhotoPlate photo)=>photo.Main?.name??"Без объекта";
        static string PlateDate(ScienceReading r)=>$"AE0   {(r.seconds<0?"":"+")}{r.Instant.Total:N2} с";

        void FreeFilm()
        {
            foreach(var image in film.Values)if(image)Destroy(image);
            film.Clear();
            thumbs.Clear();
            roll=null;
            displayedPhoto=null;
        }

        Texture2D LoadFrame(PhotoPlate plate)
        {
            if(film.TryGetValue(plate.digest,out var pic))return pic;
            var bytes=Research.Photos.Read(plate);
            if(bytes!=null)
            {
                pic=new Texture2D(2,2,TextureFormat.RGB24,false){name="Кадр наблюдений"};
                if(!pic.LoadImage(bytes,true) || pic.width!=plate.width || pic.height!=plate.height)
                {
                    Destroy(pic);
                    pic=null;
                }
            }
            film.Add(plate.digest,pic);
            return pic;
        }

        void RefreshFilm()
        {
            if(!scienceOpen || labPage!=LabPage.Gallery)
            {
                if((roll!=null || film.Count>0) && (!displayedPhoto || !displayedPhoto.gameObject.activeInHierarchy))FreeFilm();
                return;
            }
            if(overlay)return;
            for(int i=0;i<thumbs.Count;i++)
            {
                var slot=thumbs[i];
                if(!slot.raw || slot.raw.texture)continue;
                bool cached=film.ContainsKey(slot.frame.digest);
                var texture=LoadFrame(slot.frame);
                if(texture)
                {
                    slot.raw.texture=texture;
                    slot.raw.color=Color.white;
                }
                if(!cached)break; // At most one extra JPEG per frame.
            }
        }

        void PlateView(Transform p,PhotoPlate photo,float x,float y,float width,bool thumb=false)
        {
            var slot=OaControls.Node(p,thumb?"Миниатюра":"Фотография",x,y,width,width*9/16);
            var image=slot.gameObject.AddComponent<RawImage>();
            image.raycastTarget=false;
            image.color=Ink;
            if(thumb)thumbs.Add((image,photo));
            else
            {
                image.texture=LoadFrame(photo);
                if(image.texture)image.color=Color.white;
                else ui.CaptionAt(slot,"Нет файла снимка. Карточка наблюдения сохранена.",0,width*9/32,width,20,Warning,600,Middle);
            }
        }

        void PictureDesk()
        {
            SkyBackdrop();
            var root=FitBoard(page,W,H);
            var index=new ExposureIndex(Research,atLaboratory?null:Payload);
            roll=index.Select(subjectId,cameraKind,aboardOnly,oldest,spectraOnly);
            int position=Math.Max(0,roll.FindIndex(e=>e.Reading.id==photoId));
            var selected=roll.Count==0?null:roll[position];
            photoId=selected?.Reading.id;
            if(selected?.Reading.Image.Spectrum==null)spectrumVisible=false;
            int left=Mathf.Clamp(position-2,0,Math.Max(0,roll.Count-6));
            var displayed=roll.Skip(left).Take(6).ToArray();
            foreach(var key in film.Keys.Where(k=>!displayed.Any(e=>e.Reading.Image.digest==k)).ToArray())
            {
                if(film[key])Destroy(film[key]);
                film.Remove(key);
            }
            thumbs.Clear();
            if(fullPhoto && selected!=null)
            {
                PlateView(root,selected.Reading.Image,0,0,1920);
                ui.Hit(root,"Вернуть описание",0,0,1920,1080,BackFromRoll).targetGraphic.color=Color.clear;
                return;
            }
            var head=ui.Panel(root,40,32,1840,84,TileArt);
            ui.Tool(head,"ArrowLeft",46,42,BackFromRoll,"Назад    Esc");
            ui.CaptionAt(head,"Снимки",96,42,212,25,null,700);
            ui.CaptionAt(head,$"{(roll.Count==0?0:position+1)}    /    {roll.Count}",270,43,177,17,Secondary);
            void Filter()
            {
                photoId=photoError=null;
                subjectIndex=0;
                uiDirty=true;
            }
            string subject=subjectId==null?"Все объекты":subjectId.Length==0?"Без объекта":
                index.All.SelectMany(e=>e.Reading.Image.bodies).FirstOrDefault(b=>b.id==subjectId)?.name??"Нет объекта";
            ui.Button(head,subject,426,16,254,52,()=>
            {
                int i=subjectId==null?0:Array.IndexOf(index.Subjects,subjectId)+1;
                subjectId=subjectId==""?null:i<index.Subjects.Length?index.Subjects[i]:"";
                Filter();
            },false,"Globe",subjectId!=null,"По всем телам в кадре");
            ui.Button(head,spectraOnly?"Со спектром":cameraKind.HasValue?PartSpec.Get(cameraKind.Value).Code:"Все камеры",692,16,209,52,()=>
            {
                int i=cameraKind.HasValue?Array.IndexOf(index.Instruments,cameraKind.Value)+1:0;
                bool showTrace=!spectraOnly && !cameraKind.HasValue && index.All.Any(e=>e.Reading.Image.Spectrum!=null);
                spectraOnly=showTrace;
                cameraKind=!showTrace && i<index.Instruments.Length?index.Instruments[i]:null;
                Filter();
            },false,CameraGlyph,cameraKind!=null || spectraOnly,"По прибору или наличию спектра");
            ui.Button(head,oldest?"Сначала старые":"Сначала новые",913,16,227,52,
                ()=>{oldest=!oldest;Filter();},false,"Icons/Flight/Clock");
            if(!atLaboratory)ui.Button(head,"Не переданы",1152,16,206,52,()=>{aboardOnly=!aboardOnly;Filter();},false,OaSymbols.Memory,aboardOnly);
            ui.Tool(head,"X",1793,42,CloseScience,"Закрыть    N");
            if(selected==null)
            {
                ui.CaptionAt(root,index.All.Count==0?"Пока нет снимков":"Нет снимков с такими условиями",302,465,1316,34,null,700,Middle);
                ui.CaptionAt(root,index.All.Count==0?"В полёте нажми ПКМ на камере и открой видоискатель. Передай снимок или верни его в Венец.":
                    "Смени объект или выбери все камеры.",250,541,1420,21,Secondary,500,Middle);
                if(index.All.Count>0)ui.Button(root,"Сбросить фильтры",816,621,288,56,()=>ShowPictures(),true);
                return;
            }
            if(selected.Reading.Image.Spectrum!=null)
                ui.Button(head,spectrumVisible?"К снимку":"Спектр",1370,16,162,52,()=>
                {
                    spectrumVisible=!spectrumVisible;
                    rulerVisible=false;
                    uiDirty=true;
                },false,OaSymbols.Spectrum,spectrumVisible,"Открыть измерение L6");
            ui.Button(head,"Линейка",1544,16,183,52,()=>
            {
                spectrumVisible=false;
                rulerVisible=!rulerVisible;
                uiDirty=true;
            },false,"Crosshair",rulerVisible);
            if(spectrumVisible)SpectrumDesk(root,selected,index);
            else PlateView(root,selected.Reading.Image,40,144,1280);
            if(rulerVisible && film[selected.Reading.Image.digest])
            {
                DrawRuler(root,selected.Reading);
                PhotoDetails(root,selected);
                return;
            }
            if(!spectrumVisible)ui.Hit(root,"Во весь экран",40,144,1280,720,()=>{fullPhoto=true;uiDirty=true;},null,"Во весь экран    Enter").targetGraphic.color=Color.clear;
            ui.Tool(root,"ChevronLeft",66,978,()=>Slide(-1),"Назад   ←");
            ui.Tool(root,"ChevronRight",1293,978,()=>Slide(1),"Вперёд   →");
            for(int i=0;i<displayed.Length;i++)
            {
                var r=displayed[i].Reading;
                int x=104+194*i;
                PlateView(root,r.Image,x,905,176,true);
                ui.CaptionAt(root,Subject(r.Image),x,1031,176,16,r.id==photoId?OaTheme.Text:Secondary,600,Middle);
                if(r.Image.Spectrum!=null)
                {
                    ui.Image(root,null,x+6,911,40,24,Ink);
                    ui.CaptionAt(root,"L6",x+6,923,40,14,OaTheme.Focus,700,Middle);
                }
                if(r.id==photoId)ui.Image(root,null,x,1006,176,3,Lavender);
                ui.Hit(root,"Кадр "+i,x,905,176,144,()=>{photoId=r.id;subjectIndex=0;photoError=null;uiDirty=true;});
            }
            if(!spectrumVisible)PhotoDetails(root,selected);
        }
        bool rulerVisible;
        ImageSubject SelectedSubject(PhotoPlate photo)=>
            photo.bodies.Length==0?null:photo.bodies[subjectIndex%photo.bodies.Length];

        void DrawRuler(RectTransform root,ScienceReading r)
        {
            var pane=ui.Panel(root,40,878,1280,161,TileArt);
            var caliper=OaControls.Node(root,"Угловая линейка",40,144,1280,720).gameObject.AddComponent<ImageCaliper>();
            var lens=OpticalTrain.For(r.kind);
            int stop=r.Image.stop;
            var angular=ui.CaptionAt(pane,"Укажи две точки или протяни отрезок",32,50,895,24,null,700);
            const string tips="Концы отрезка можно двигать. ПКМ сбрасывает измерение.";
            var estimate=ui.CaptionAt(pane,tips,32,104,973,17,Secondary);
            ui.Button(pane,"Сбросить",1041,53,206,53,caliper.ResetMarks,false,"Undo2");
            caliper.Changed=(a,b,ready)=>
            {
                if(!ready){angular.text="Укажи две точки или протяни отрезок";estimate.text=tips;return;}
                var size=new OpticalRuler(lens,stop,new double2(a.x,a.y),new double2(b.x,b.y));
                angular.text=$"{size.Degrees:F5}°    /    {size.ArcSeconds:N2}″    /    {size.Pixels:N1} пикс.";
                if(!size.Resolved)estimate.text="Меньше разрешения оптики. Увеличь отрезок.";
                else if(SelectedSubject(r.Image) is {edge:false} subject && !(r.Image.footprint && r.Image.Main==subject))
                    estimate.text=$"Если это края диска «{subject.name}», его диаметр около {size.LimbDiameter(subject.distance)*.001:N1} км.";
                else estimate.text=tips;
            };
        }

        static string OpticalFinding(ScienceReading r,ImageSubject visible=null)
        {
            var photo=r.Image;
            var subject=visible??photo.Main;
            if(subject==null)return "В поле зрения нет различимого диска или поверхности. Попробуй убрать край аппарата из кадра или увеличить фокусное расстояние.";
            if(photo.clipped>.995)return "Пересвет почти по всей матрице. Уменьши долю яркого диска в кадре.";
            if(photo.light<.008)return "Для изучения поверхности мало света. Сравни этот же вид на дневной стороне.";
            if(photo.footprint && subject==photo.Main)return $"Центр кадра на опорной сфере, сектор {photo.Area}. Координаты приближённые, высота местного рельефа в пересечении не учтена.";
            if(subject.edge)return "Граница объекта выходит из кадра. Для замера полного диска уменьши зум.";
            double nominal=2*subject.distance*Math.Sin(subject.diameter*Math.PI/360)*.001;
            double pixels=2*Math.Tan(subject.diameter*Math.PI/360)/OpticalTrain.For(r.kind).Pitch(photo.stop);
            if(pixels<8)return "Слишком мало пикселей для надёжной оценки формы. Попробуй более длинный фокус.";
            return $"При такой дальности диаметр по каталогу {nominal:N0} км занимает около {pixels:N0} пикс. На кадре видимый размах {subject.Span:N0} пикс. Сравни контур при другом ракурсе.";
        }

        void PhotoDetails(Transform root,ExposureIndex.Entry entry)
        {
            var r=entry.Reading;
            var photo=r.Image;
            var pane=ui.Panel(root,1344,144,536,895,CardArt);
            var train=OpticalTrain.For(r.kind);
            var spec=PartSpec.Get(r.kind);
            var subject=SelectedSubject(photo);
            ui.CaptionAt(pane,subject?.name??"Без объекта",32,54,337,30,null,700);
            if(photo.bodies.Length>1)
                ui.Button(pane,$"{subjectIndex+1} / {photo.bodies.Length}    ›",374,31,130,48,
                    ()=>{subjectIndex=(subjectIndex+1)%photo.bodies.Length;uiDirty=true;},false,null,false,"Другой объект в кадре");
            ui.CaptionAt(pane,PlateDate(r),32,103,452,16,Secondary);
            ui.Rule(pane,32,144,472);
            void Pair(int y,string label,string value)
            {
                ui.CaptionAt(pane,label,32,y,172,17,Secondary,500);
                ui.CaptionAt(pane,value,203,y,301,17,null,600,TextAnchor.MiddleRight);
            }
            Pair(185,"Снято с",r.name+"    /    "+FieldNotes.Height(r.altitude));
            Pair(227,"Прибор",spec.Code+"    "+spec.Name);
            Pair(269,"Файл",$"{photo.width} × {photo.height}    /    {(photo.bytes+1023)/1024:N0} КиБ");
            Pair(311,"Фокус и поле",$"{train.Focal(photo.stop):N0} мм    /    {r.aux:F3}°");
            Pair(353,"Шаг пикселя",$"{FieldNotes.Number(r.value)}″");
            Pair(395,"Азимут и высота",$"{photo.bearing:F2}°    /    {photo.elevation:F2}°");
            if(subject!=null)
            {
                Pair(437,"Доля кадра",$"{subject.Coverage(photo.width,photo.height)*100:N3} %");
                if(photo.footprint && subject==photo.Main)
                    Pair(479,"Центр",$"{photo.latitude:+0.000;-0.000;0}°   /   {photo.longitude:+0.000;-0.000;0}°");
                else Pair(479,"Диск по модели",$"{subject.diameter:F4}°");
            }
            ui.Rule(pane,32,522,472);
            Paragraph(pane,OpticalFinding(r,subject),32,553,472,124,18);
            RecordControls(pane,entry);
        }

        void RecordControls(Transform pane,ExposureIndex.Entry entry)
        {
            var r=entry.Reading;
            var photo=r.Image;
            var state=ui.CaptionAt(pane,"",32,703,472,17,Lavender);
            bool intact=film.TryGetValue(photo.digest,out var pic) && pic;
            if(entry.Receipt is { } receipt)
            {
                int points=Research.Possible(r,receipt.Returned,true);
                state.text=photoError??$"Архив Венца    /    +{receipt.Total} науки";
                if(receipt.Studied)
                    ui.Button(pane,"К экспедиции",32,747,472,56,()=>OpenNotebook(r),false,OaSymbols.Notebook);
                else ui.Button(pane,points>0?$"Изучить    +{points} науки":"Изучить",32,747,472,56,
                    intact?()=>{photoError=Research.Study(r.id)?null:Research.Error??Research.Photos.Error;uiDirty=true;}:null,
                    true,"Microscope");
                ui.Button(pane,"В архив",32,818,472,48,()=>ChangeSciencePage(LabPage.Archive,r),false,OaSymbols.Archive);
            }
            else if(entry.Packet is { } packet)
            {
                bool pending=packet.pending;
                var set=ui.Meter(pane,32,727,472,5,Accent);
                ui.Button(pane,pending?"Приостановить":"Передать в Венец",32,747,472,56,
                    intact?()=>{Payload.Queue(packet,!packet.pending);uiDirty=true;}:null,!pending,pending?"CircleMinus":OaSymbols.Upload);
                ui.Button(pane,"Управлять записью",32,818,472,48,()=>ChangeSciencePage(LabPage.Cargo,r),false,OaSymbols.Memory);
                onTelemetry+=()=>
                {
                    if(Payload==null)return;
                    if(packet.sent || !Payload.Records.Contains(packet) || packet.pending!=pending){uiDirty=true;return;}
                    double part=packet.uploaded/packet.Size;
                    set(part);
                    state.text=packet.pending?$"{part:P0}    /    "+(Payload.RadioLoad>0?"Идёт передача":"Ожидание связи"):
                        $"Пакет    /    {packet.Size:N0} КиБ    /    на борту {Payload.Bus.Find(packet.carrier)?.Spec.Code}";
                };
            }
        }
    }
}
