using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // One retained UI mesh. Point spacing comes from actual altitude or elapsed time,
    // never from the index in a list. A selection does not interpolate missing samples.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OaSciencePlot : MaskableGraphic, IPointerClickHandler
    {
        public readonly List<ScienceReading> Points=new();
        public ScienceReading Focus;
        [NonSerialized] public DensityForecast Forecast;
        public bool LogDensity,ByRange,ByLongitude;
        double Ordinate(ScienceReading r)=>Forecast!=null || LogDensity?Math.Log10(r.value):ScienceTable.Value(r,channel);
        public Action<ScienceReading> Select;
        public double Low,High,Left,Right;
        AscentLog trace;
        bool pressure;
        int marked;
        public Action<int> InspectSample;
        float Value(FlightSample s)=>pressure?s.pascals:s.metres;
        Vector2 Sample(int i)=>At(trace[i].seconds,Value(trace[i]));

        public void Plot(AscentLog log,bool dynamicPressure,int index)
        {
            trace=log;pressure=dynamicPressure;
            Low=Left=0;High=Right=1;
            for(int i=0;i<log.Count;i++)
            {
                Low=Math.Min(Low,Value(log[i]));
                High=Math.Max(High,Value(log[i]));
                Right=Math.Max(Right,log[i].seconds);
            }
            marked=Math.Clamp(index,0,log.Count-1);
            SetVerticesDirty();
        }
        public bool SameReadout {get;private set;}
        bool time;
        int channel;
        double X(ScienceReading r)=>ByRange?r.range:ByLongitude?r.longitude:time?(double)(r.Instant.Total-Points[0].Instant.Total):r.altitude;
        public void Plot(bool elapsed,int axis=0,bool matchDisplay=false)
        {
            channel=axis;
            time=elapsed;
            Low=Left=double.PositiveInfinity;
            High=Right=double.NegativeInfinity;
            foreach(var r in Points)
            {
                double x=X(r);
                double y=Ordinate(r);
                Low=Math.Min(Low,y);High=Math.Max(High,y);
                Left=Math.Min(Left,x);Right=Math.Max(Right,x);
            }
            if(Forecast!=null)
            {
                Left=Forecast.Bottom.altitude;
                Right=Forecast.Top.altitude;
                for(int i=0;i<=128;i++)
                {
                    double y=ForecastPoint(i);
                    Low=Math.Min(Low,y);High=Math.Max(High,y);
                }
            }
            // The profile and the instrument use the same public precision.
            // Avoid stretching sub-display jitter over the full chart. Raw values,
            // exports, calibrated plots and regression models stay untouched.
            SameReadout=matchDisplay && Points.Count>0 && Forecast==null && !LogDensity &&
                FieldNotes.Number(Low)==FieldNotes.Number(High);
            SetVerticesDirty();
        }
        double ForecastPoint(int i)=>Math.Log10(Forecast.Predict(i==128?Right:Left+(Right-Left)*i/128));
        Vector2 At(ScienceReading r)=>At(X(r),Ordinate(r));
        Vector2 At(double valueX,double valueY)
        {
            Rect rect=rectTransform.rect;
            float x=Right-Left<.0001?.5f:(float)((valueX-Left)/(Right-Left));
            float y=SameReadout || High-Low<1e-12?.5f:(float)((valueY-Low)/(High-Low));
            return new Vector2(rect.xMin+8+x*(rect.width-16),rect.yMin+8+y*(rect.height-16));
        }
        public void OnPointerClick(PointerEventData e)
        {
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform,e.position,e.pressEventCamera,out var q))return;
            if(trace!=null)
            {
                int next=0;
                for(int i=1;i<trace.Count;i++)
                    if(Math.Abs(Sample(i).x-q.x)<Math.Abs(Sample(next).x-q.x))next=i;
                marked=next;
                InspectSample?.Invoke(next);
                SetVerticesDirty();
                return;
            }
            if(Select==null)return;
            float distance=32*32;
            ScienceReading closest=null;
            foreach(var r in Points)
            {
                float d=(At(r)-q).sqrMagnitude;
                if(d>distance)continue;
                distance=d;closest=r;
            }
            if(closest!=null)Select(closest);
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=rectTransform.rect;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
            {
                int n=mesh.currentVertCount;
                mesh.AddVert(a,tint,Vector2.zero);mesh.AddVert(b,tint,Vector2.zero);
                mesh.AddVert(c,tint,Vector2.zero);mesh.AddVert(d,tint,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
            }
            void Bar(Vector2 a,Vector2 b,float thickness,Color tint)
            {
                Vector2 v=(b-a).normalized;
                var h=new Vector2(-v.y,v.x)*(thickness*.5f);
                Quad(a+h,b+h,b-h,a-h,tint);
            }
            void Dot(Vector2 p,float size,Color tint)
            {
                var h=new Vector2(size,0);
                var v=new Vector2(0,size);
                Quad(p-h,p+v,p+h,p-v,tint);
            }
            for(int i=0;i<5;i++)
            {
                float x=rect.xMin+8+(rect.width-16)*i/4;
                float y=rect.yMin+8+(rect.height-16)*i/4;
                Bar(new Vector2(x,rect.yMin+8),new Vector2(x,rect.yMax-8),1,OaTheme.Line);
                Bar(new Vector2(rect.xMin+8,y),new Vector2(rect.xMax-8,y),1,OaTheme.Line);
            }
            if(trace!=null)
            {
                for(int i=1;i<trace.Count;i++)
                {
                    var p0=Sample(i-1);var p1=Sample(i);
                    Color shade=OaTheme.Focus;shade.a=.10f;
                    Quad(new Vector2(p0.x,rect.yMin+8),p0,p1,new Vector2(p1.x,rect.yMin+8),shade);
                    Bar(p0,p1,2.5f,OaTheme.Focus);
                }
                var cross=Sample(marked);
                Bar(new Vector2(cross.x,rect.yMin+8),new Vector2(cross.x,rect.yMax-8),1.5f,OaTheme.Accent);
                for(int i=0;i<trace.Count;i++)Dot(Sample(i),3,OaTheme.Focus);
                Dot(cross,8,OaTheme.Accent);
                Dot(cross,3,OaTheme.Ink);
                return;
            }
            if(Forecast!=null)
            {
                Vector2 prev=At(Left,ForecastPoint(0));
                for(int i=1;i<=128;i++)
                {
                    Vector2 next=At(Left+(Right-Left)*i/128,ForecastPoint(i));
                    Bar(prev,next,3,OaTheme.Focus);
                    prev=next;
                }
            }
            for(int i=0;i<Points.Count;i++)
            {
                var p=At(Points[i]);
                if(time && i>0 && Points[i].flight==Points[i-1].flight && Points[i].Instant.Total-Points[i-1].Instant.Total<=120)
                    Bar(At(Points[i-1]),p,2,OaTheme.Accent);
                Dot(p,4.7f,OaTheme.Lavender);
            }
            if(Focus!=null)
            {
                Dot(At(Focus),9,OaTheme.Focus);
                Dot(At(Focus),4,OaTheme.Ink);
            }
        }
    }
}
