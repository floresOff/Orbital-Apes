using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void CameraShelf(RectTransform p,ModuleKind kind)
        {
            var lab=Payload;
            var spec=OpticalTrain.For(kind);
            var all=lab.Bus.Parts.Where(q=>q.kind==kind).ToArray();
            int at=Mathf.Max(0,System.Array.FindIndex(all,q=>q.id==preferredLens));
            var part=all[at];
            var bay=lab.Bus.Bay(part.id);
            var place=ui.CaptionAt(p,"",28,81,510,17,Secondary);
            Paragraph(p,FieldNotes.Hint(kind),28,105,514,111,18);
            ui.Rule(p,28,234,514);
            void Row(int y,string label,string value)
            {
                ui.CaptionAt(p,label,28,y,221,17,Secondary);
                ui.CaptionAt(p,value,255,y,284,18,null,600,TextAnchor.MiddleRight);
            }
            Row(280,"Матрица",$"{spec.Width} × {spec.Height}");
            Row(323,"Диаметр",$"{spec.Aperture:N0} мм");
            Row(366,"Фокусное расстояние",$"{spec.First:N0} – {spec.Last:N0} мм");
            Row(409,"Энергия на кадр",$"{spec.Joules:N0} Дж");
            if(all.Length>1)ui.Button(p,$"Камера {at+1} из {all.Length}     /     № {part.id}",28,453,513,50,
                ()=>{preferredLens=all[(at+1)%all.Length].id;uiDirty=true;},false,"ArrowLeftRight",false,"Сменить экземпляр");
            float bottom=H-154;
            var message=ui.CaptionAt(p,"",28,bottom-242,512,17,Lavender);
            bool covered=lab.Bus.Enclosed(part.id);
            bool ready=bay==null || bay.Working && !bay.Moving;
            bool extending=bay?.Target==BayStop.Working;
            onTelemetry+=()=>
            {
                if(Payload!=lab || lab.Bus.Find(part.id)==null){uiDirty=true;return;}
                place.text=lab.Site.Body.Name+"    /    "+FieldNotes.Height(lab.Site.Air.Altitude);
                if(covered!=lab.Bus.Enclosed(part.id) || ready!=(bay==null || bay.Working && !bay.Moving))uiDirty=true;
                message.text=bay!=null && bay.Moving?$"Механизм    /    {bay.Progress:P0}    /    {lab.Bus.Charge/1000:N1} кДж":
                    lab.ExposureBlock(part.id)??$"Заряд   {lab.Bus.Charge/1000:N1} кДж";
            };
            if(covered)ui.Button(p,"Обзор закрыт обтекателем",28,bottom-202,514,57,null,false,"Fairing");
            else if(ready)ui.Button(p,"Видоискатель",28,bottom-202,514,57,()=>OpenOptics(part.id),true,CameraGlyph);
            else ui.Button(p,extending?"Вернуть в отсек":"Развернуть телескоп",28,bottom-202,514,57,()=>
            {
                lab.MoveBay(part.id,extending?BayStop.Stowed:BayStop.Working);
                uiDirty=true;
            },!extending,extending?"Combine":"Telescope");
            ui.Button(p,"Снимки",28,bottom-133,250,51,()=>ShowPictures(),false,OaSymbols.Gallery);
            ui.Button(p,lab.Relay?"Автосвязь   вкл":"Автосвязь   выкл",292,bottom-133,249,51,
                ()=>{lab.Relay=!lab.Relay;uiDirty=true;},false,OaSymbols.Upload,lab.Relay);
            if(ready && bay!=null)ui.Button(p,"Убрать и закрыть",28,bottom-72,514,49,
                ()=>{lab.MoveBay(part.id,BayStop.Stowed);uiDirty=true;},false,"Combine");
        }

        int preferredLens;
        RectTransform displayedPhoto;
        void RecordPreview(Transform parent,ScienceReading r,bool risk)
        {
            foreach(var key in film.Keys.Where(k=>k!=r.Image.digest).ToArray())
            {
                if(film[key])Destroy(film[key]);
                film.Remove(key);
            }
            thumbs.Clear();
            float width=Mathf.Min(W-1130,(H-(risk?580:425))*16/9);
            float top=130+(risk?129:0);
            displayedPhoto=ui.Panel(parent,(W-131-width)/2,top,width,width*9/16+78,CardArt);
            PlateView(displayedPhoto,r.Image,16,16,width-32);
            ui.Button(displayedPhoto,"Снимки",16,width*9/16+4,width-32,53,()=>ShowPictures(r),false,OaSymbols.Gallery);
        }

        // A photograph has optical metadata. It must not be plotted as an
        // angular-diameter sample simply because O1 supports both workflows.
        void PhotoReceipt(ScienceReading r)
        {
            float h=H-154;
            var panel=ui.Panel(recordLayer,W-602,126,570,h,CardArt);
            ReadingHeader(panel,r,570,true);
            ui.CaptionAt(panel,Subject(r.Image),28,492,514,23,null,700);
            Paragraph(panel,OpticalFinding(r),28,530,514,h-688,17);
            ui.Button(panel,"Открыть снимок",28,h-133,514,57,()=>ShowPictures(r),true,OaSymbols.Gallery);
            ui.Button(panel,"К экспедиции",28,h-68,514,48,()=>OpenNotebook(r),false,OaSymbols.Notebook);
        }
    }
}
