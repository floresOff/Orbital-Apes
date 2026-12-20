using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool viewIllustration;

        void EvidencePanel(Transform card,Discovery d)
        {
            var source=d.Source;
            var kind=source.First.kind;
            bool available=d.Grants==0 && (d.Forecast!=null || source.Coverage>=2 &&
                kind is K.Gravimeter or K.Densimeter or K.Magnetometer or K.Telescope);
            bool show=available && !viewIllustration;
            if(!show)
            {
                PrintArt(card,Illustration(d),16,16,707,320);
                var legend=ui.Panel(card,38,38,169,42,Strip);
                ui.CaptionAt(legend,"Иллюстрация",10,21,149,16,Secondary,600,Middle);
            }
            if(!available)return;
            ui.Button(card,show?"Иллюстрация":"Показания",533,30,176,44,
                ()=>{viewIllustration=!viewIllustration;uiDirty=true;},false,show?"PhotoGallery":"ChartScatter");
            if(!show)return;

            var plot=OaControls.Node(card,"Точки из архива",135,92,570,183).gameObject.AddComponent<OaSciencePlot>();
            plot.ByRange=kind==K.Telescope;
            plot.ByLongitude=kind==K.Magnetometer;
            int channel=d.Kind==Inquiry.Polarity?1:0;
            // Plot coverage representatives, not repeated packets or invented samples.
            // Forecast checks are kept separate from the profile that produced the forecast.
            if(d.Forecast is { } forecast)
            {
                plot.Forecast=forecast;
                plot.Points.AddRange(forecast.Checks);
                plot.Focus=forecast.Worst;
            }
            else
            {
                var ordered=source.Samples.OrderBy(Evidence.Axis).ToArray();
                int n=Math.Min(256,ordered.Length);
                for(int i=0;i<n;i++)plot.Points.Add(ordered[i*(ordered.Length-1)/(n-1)]);
                plot.LogDensity=kind==K.Densimeter && plot.Points.All(r=>r.value>0) &&
                    plot.Points.Max(r=>r.value)>100*plot.Points.Min(r=>r.value);
            }
            plot.Select=r=>ChangeSciencePage(LabPage.Archive,r);
            plot.Plot(false,channel);
            bool log=plot.LogDensity || plot.Forecast!=null;
            string axis=plot.ByRange?"Дальность":plot.ByLongitude?"Долгота":"Высота";
            string X(double v)=>plot.ByLongitude?$"{v:F2}°":FieldNotes.Height(v);
            string Y(double v)=>FieldNotes.Number(log?Math.Pow(10,v):v);
            string title=ScienceTable.Channel(kind,channel)+(log?"    /    лог. шкала":"");
            ui.CaptionAt(card,title,33,51,471,20,null,700);
            ui.CaptionAt(card,Y(plot.High),13,101,110,16,Secondary,600,TextAnchor.MiddleRight);
            if(plot.High!=plot.Low)ui.CaptionAt(card,Y(plot.Low),13,266,110,16,Secondary,600,TextAnchor.MiddleRight);
            ui.CaptionAt(card,X(plot.Left),143,295,187,16,Secondary);
            ui.CaptionAt(card,axis,332,295,173,16,Secondary,600,Middle);
            if(plot.Right!=plot.Left)ui.CaptionAt(card,X(plot.Right),506,295,191,16,Secondary,600,TextAnchor.MiddleRight);
            string tip=plot.Forecast!=null?"Линия — прогноз до старта. Точки — новый рейс.":
                $"Текущий архив    /    {plot.Points.Count} из {source.Coverage} участков    /    Нажми точку для просмотра";
            ui.CaptionAt(card,tip,33,330,664,16,plot.Forecast!=null?OaTheme.Focus:Lavender,600,Middle);
        }
    }
}
