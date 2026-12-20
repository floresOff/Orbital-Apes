using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool spectrumVisible,spectraOnly;
        int selectedChannel=-1;
        string compareId;
        static string Band(double um)=>um<.4?"Ультрафиолет":um<.7?"Видимый свет":
            um<2.5?"Ближний ИК":um<8?"Средний ИК":"Тепловой ИК";

        static string Signal(double x)
        {
            if(x==0)return "0";
            if(x<.001 || x>=10000)return x.ToString("0.00E+0");
            return x.ToString(x<.1?"0.00000":x<1?"0.000":"0.00");
        }

        void SpectrumDesk(RectTransform root,ExposureIndex.Entry entry,ExposureIndex index)
        {
            var reading=entry.Reading;
            var photo=reading.Image;
            var trace=photo.Spectrum;
            var comparison=index.All.FirstOrDefault(e=>e.Reading.id==compareId)?.Reading;
            if(comparison==null)compareId=null;
            bool pinned=reading.id==compareId;
            var other=pinned?null:comparison?.Image.Spectrum;

            var board=ui.Panel(root,40,144,1280,720,CardArt);
            ui.CaptionAt(board,"Спектр    /    "+photo.Main.name,34,50,545,29,null,700);
            ui.CaptionAt(board,"Яркость    ·    Вт / (м² · ср · мкм)    ·    логарифмические шкалы",36,96,690,16,Secondary,500);
            void Key(int x,Color ink,string label)
            {
                ui.Image(board,null,x,49,26,4,ink);
                ui.CaptionAt(board,label,x+36,51,190,17,ink);
            }
            Key(626,OaTheme.Text,"Сумма");
            if(!trace.star)Key(782,OaTheme.Focus,"Отражение");
            Key(1012,Warning,trace.star?"Излучение звезды":"Тепло");
            const int x0=116,y0=154,w=1109,h=359;
            var graph=OaControls.Node(board,"Каналы L6",x0,y0,w,h).gameObject.AddComponent<SpectralPlot>();
            graph.Show(trace,other,selectedChannel);
            for(int i=graph.Floor;i<=graph.Ceiling;i+=graph.Step)
            {
                float y=y0+h-h*(i-graph.Floor)/(float)(graph.Ceiling-graph.Floor);
                string value=i is >=-3 and <=3?Math.Pow(10,i).ToString("0.###"):"1E"+i;
                ui.CaptionAt(board,value,14,y,84,16,Secondary,500,TextAnchor.MiddleRight);
            }
            foreach(double um in SpectralPlot.Ticks)
            {
                float x=x0+w*SpectralPlot.X(um);
                ui.CaptionAt(board,um.ToString("0.##"),x-41,y0+h+33,82,16,Secondary,500,Middle);
            }

            ui.CaptionAt(board,"Длина волны, мкм",36,602,223,18);
            var contrast=ui.CaptionAt(board,"Нажми на график или выбери диапазон",248,602,521,16,Secondary,500);
            void Select(string label,int x,int width,int bin)
            {
                ui.Button(board,label,x,639,width,51,bin<0?null:()=>graph.Inspect(bin));
            }
            Select("Пик",35,102,trace.Maximum);
            Select("УФ",148,102,SpectralTrace.Channel(.32));
            Select("Видимый",261,141,SpectralTrace.Channel(.55));
            Select("Ближний ИК",413,168,SpectralTrace.Channel(1.45));
            Select("Тепловой ИК",592,165,SpectralTrace.Channel(12));
            if(compareId==null)
            {
                ui.Button(board,"Закрепить для сравнения",839,639,404,51,()=>
                    {compareId=reading.id;uiDirty=true;},false,"Pin",false,"Затем выбери другой снимок со спектром");
            }
            else
            {
                string label=pinned?"Выбери другой кадр L6":"Пунктир    /    "+comparison.Image.Main.name;
                ui.CaptionAt(board,label,779,602,465,17,Lavender,600,TextAnchor.MiddleRight);
                ui.Button(board,"Убрать сравнение",839,639,404,51,()=>{compareId=null;uiDirty=true;},false,"PinOff",true,
                    "Отпустить кадр    /    "+PlateDate(comparison));
            }

            var pane=ui.Panel(root,1344,144,536,895,CardArt);
            PlateView(pane,photo,32,28,472);
            ui.CaptionAt(pane,PartSpec.Get(reading.kind).Code+" + L6    /    "+PlateDate(reading),32,322,472,16,Secondary);
            var wavelength=ui.CaptionAt(pane,"",32,377,215,27,null,700);
            var band=ui.CaptionAt(pane,"",248,377,256,18,Lavender,600,TextAnchor.MiddleRight);
            void Pair(int y,string label,Color ink,out Action<string> assign)
            {
                ui.CaptionAt(pane,label,32,y,240,17,ink,500);
                var cell=ui.CaptionAt(pane,"",250,y,254,18,ink,600,TextAnchor.MiddleRight);
                assign=value=>cell.text=value;
            }
            Pair(431,"Сумма",OaTheme.Text,out var total);
            Pair(469,"Отражение",OaTheme.Focus,out var reflected);
            Pair(507,trace.star?"Звезда":"Тепло",Warning,out var thermal);
            if(other!=null)ui.CaptionAt(pane,"Пунктир",32,545,216,17,Lavender,500);
            var below=ui.CaptionAt(pane,"",32,545,472,16,other!=null?Lavender:Secondary,600,
                other!=null?TextAnchor.MiddleRight:TextAnchor.MiddleLeft);
            ui.Rule(pane,32,575,472);
            bool fit=trace.ColourTemperature(out double k);
            string hint=fit?(trace.star?"Излучение звезды в модели чёрного тела.":
                "Оценка по двум ИК-каналам без парникового эффекта. Температура поверхности может отличаться."):
                "Для оценки нужны два уверенных канала без сильной примеси отражённого света.";
            ui.CaptionAt(pane,fit?$"Цветовая температура    {k:N0} К":"Температура не определена",32,606,472,19,null,700);
            Paragraph(pane,hint,32,630,472,59,16);
            graph.Readout=i=>
            {
                selectedChannel=i;
                double um=SpectralTrace.Wavelength(i);
                bool ok=trace.Detected(i);
                wavelength.text=$"{um:F2} мкм";
                band.text=Band(um);
                total(ok?Signal(trace.Total(i)):"Ниже порога");
                if(other!=null)
                {
                    var test=trace.Compare(other,i,out double factor);
                    string multiplier=factor>10000?Signal(factor):factor.ToString(factor<2?"N2":"N1");
                    contrast.text=test switch
                    {
                        SpectralTrace.Contrast.Brighter=>"Ярче текущий кадр    × "+multiplier,
                        SpectralTrace.Contrast.Fainter=>"Ярче закреплённый кадр    × "+multiplier,
                        SpectralTrace.Contrast.Unresolved=>"Разница в пределах погрешности",
                        _=>"Для сравнения нужны два уверенных сигнала"
                    };
                }
                reflected(ok && !trace.star?Signal(trace.scatter[i]):"—");
                thermal(ok?Signal(trace.emission[i]):"—");
                below.text=other!=null?(other.Detected(i)?Signal(other.Total(i)):"Ниже порога"):
                    $"Сигнал / шум    {trace.ratio[i]:F1}      ·      Принято    {trace.Detections} из {SpectralTrace.Bins}";
            };
            graph.Inspect(graph.Channel);
            RecordControls(pane,entry);
        }
    }
}
