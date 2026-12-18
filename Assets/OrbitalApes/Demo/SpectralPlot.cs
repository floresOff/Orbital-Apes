using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // One UI mesh. A cursor edit never reads the camera or reloads the photo.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SpectralPlot : MaskableGraphic, IPointerDownHandler, IDragHandler
    {
        SpectralTrace current,reference;
        internal Action<int> Readout;
        public int Channel {get;private set;}
        internal int Step {get;private set;}
        internal int Floor {get;private set;}
        internal int Ceiling {get;private set;}
        internal static float X(double microns)=>(float)(Math.Log(microns/SpectralTrace.First)/Math.Log(100));

        internal void Show(SpectralTrace trace,SpectralTrace comparison,int sample)
        {
            current=trace;
            reference=comparison;
            int Power(SpectralTrace s)=>s!=null && s.Maximum>=0?
                (int)Math.Ceiling(Math.Log10(s.Total(s.Maximum))+.08):-18;
            Ceiling=Math.Max(-10,Math.Max(Power(current),Power(reference)));
            // Keep both maxima visible for widely separated exposures.
            int lowest=reference!=null && reference.Maximum>=0 && current.Maximum>=0?
                Math.Min(Power(current),Power(reference)):Ceiling;
            Step=Math.Max(1,(Ceiling-lowest+7)/6);
            Floor=Ceiling-6*Step;
            if(sample<0)sample=trace.Maximum>=0?trace.Maximum:SpectralTrace.Channel(.55);
            Inspect(sample);
        }

        public void Inspect(int bin)
        {
            Channel=Mathf.Clamp(bin,0,SpectralTrace.Bins-1);
            SetVerticesDirty();
            Readout?.Invoke(Channel);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,
               e.pressEventCamera,out var v))return;
            float fraction=Mathf.InverseLerp(rectTransform.rect.xMin,rectTransform.rect.xMax,v.x);
            int i=Mathf.RoundToInt((SpectralTrace.Bins-1)*fraction);
            if(i!=Channel)Inspect(i);
        }

        public void OnDrag(PointerEventData e)=>OnPointerDown(e);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(current==null)return;
            var bounds=rectTransform.rect;
            float l=bounds.xMin,b=bounds.yMin,w=bounds.width,h=bounds.height;
            void Quad(Vector2 p,Vector2 q,Vector2 u,Vector2 v,Color first,Color second)
            {
                int n=mesh.currentVertCount;
                mesh.AddVert(p,first,Vector2.zero);
                mesh.AddVert(q,first,Vector2.zero);
                mesh.AddVert(u,second,Vector2.zero);
                mesh.AddVert(v,second,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n+2,n+3,n);
            }
            void Bar(Vector2 a,Vector2 z,Color tone,float width,bool soft=true)
            {
                var dir=(z-a).normalized;
                var side=new Vector2(-dir.y,dir.x);
                Vector2 d=side*(width*.5f);
                a-=dir*.42f;z+=dir*.42f;
                Quad(a+d,z+d,z-d,a-d,tone,tone);
                if(!soft)return;
                Color clear=tone;clear.a=0;
                Quad(a+d,z+d,z+d+side,a+d+side,tone,clear);
                Quad(a-d,z-d,z-d-side,a-d-side,tone,clear);
            }
            float H(double value)=>b+h*Mathf.Clamp01((float)((Math.Log10(Math.Max(value,1e-40))-Floor)/(Ceiling-Floor)));
            float Left(int i)=>l+w*i/(SpectralTrace.Bins-1);
            // The interval marks the visible optical band. Outside this band
            // the registered frame remains the same ordinary colour image.
            float a=l+w*X(.4),z=l+w*X(.7);
            Color tint=OaTheme.Lavender;tint.a=.072f;
            Quad(new(a,b+h),new(z,b+h),new(z,b),new(a,b),tint,tint);
            var grid=OaTheme.Line;grid.a=.63f;
            for(int i=Floor;i<=Ceiling;i+=Step)
            {
                float y=b+h*(i-Floor)/(Ceiling-Floor);
                Bar(new(l,y),new(l+w,y),grid,1,false);
            }
            foreach(double wavelength in Ticks)
            {
                float x=l+w*X(wavelength);
                Bar(new(x,b),new(x,b+h),grid,1,false);
            }

            // Missing signal is a gap, never a measured zero. Components are
            // model estimates only on bins where the total passed threshold.
            void Line(SpectralTrace s,double[] part,Color tone,float width,bool dashed=false)
            {
                if(s==null)return;
                Vector2 prev=default;
                bool connected=false;
                for(int i=0;i<SpectralTrace.Bins;i++)
                {
                    if(!s.Detected(i)){connected=false;continue;}
                    var point=new Vector2(Left(i),H(part==null?s.Total(i):part[i]));
                    if(connected && (point.y>b || prev.y>b))
                    {
                        if(dashed)Bar(prev,Vector2.Lerp(prev,point,.54f),tone,width);
                        else Bar(prev,point,tone,width);
                    }
                    else if(point.y>b && (i+1==SpectralTrace.Bins || !s.Detected(i+1)))
                        Bar(point-Vector2.right*2,point+Vector2.right*2,tone,width);
                    prev=point;
                    connected=true;
                }
            }
            Line(reference,null,OaTheme.Lavender,2.4f,true);
            Line(current,null,OaTheme.Text,6);
            if(!current.star)Line(current,current.scatter,OaTheme.Focus,2.8f);
            Line(current,current.emission,OaTheme.Warning,2.8f);
            float cursor=Left(Channel);
            Bar(new(cursor,b),new(cursor,b+h),OaTheme.Text,1.3f);
            if(!current.Detected(Channel))return;
            var dot=new Vector2(cursor,H(current.Total(Channel)));
            var prior=Vector2.right*7;
            for(int i=1;i<=24;i++)
            {
                float angle=i*Mathf.PI/12;
                var next=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*7;
                Bar(dot+prior,dot+next,OaTheme.Text,3);
                prior=next;
            }
        }

        internal static readonly double[] Ticks={.28,.4,.7,1,2,4,7,10,18,28};
    }
}
