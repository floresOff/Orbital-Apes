using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // One retained Image per panel. The same ray targets, button transitions and
    // font settings work for both the workshop instruments and flight hardware.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OaInstrumentFace : Image
    {
        internal enum Finish { Case, Key, Chosen, Command }
        internal Finish Style;
        public override Texture mainTexture=>Texture2D.whiteTexture;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r=rectTransform.rect;
            if(r.width<5 || r.height<5)return;
            bool key=Style!=Finish.Case;
            Color low=Color.Lerp(OaTheme.Ink,Color.black,.47f);
            Color high=Color.Lerp(OaTheme.Ink,OaTheme.Line,.22f);
            Color edge=Color.Lerp(OaTheme.Line,OaTheme.Secondary,.26f);
            float cut=key?5:10;
            switch(Style)
            {
                case Finish.Command:
                    low=Color.Lerp(OaTheme.Success,OaTheme.Focus,.36f);
                    high=OaTheme.Success;
                    edge=Color.Lerp(high,OaTheme.Text,.63f);
                    break;
                case Finish.Chosen:
                    low=Color.Lerp(OaTheme.Selected,OaTheme.Ink,.32f);
                    high=OaTheme.Selected;
                    edge=OaTheme.Lavender;
                    break;
                case Finish.Key:
                    high=Color.Lerp(OaTheme.Ink,OaTheme.Line,.76f);
                    low=Color.Lerp(OaTheme.Ink,OaTheme.Line,.22f);
                    edge=Color.Lerp(OaTheme.Line,OaTheme.Disabled,.35f);
                    break;
                default:
                    high.a=.964f;
                    low.a=.936f;
                    break;
            }
            // Six edges, sharp registration corners at top left and bottom right.
            // Draw the border as a ring so the transparent backing stays transparent.
            void Contour(float inset,Color top,Color bottom)
            {
                float a=r.xMin+inset,b=r.xMax-inset,c=r.yMin+inset,d=r.yMax-inset;
                float k=Mathf.Clamp(cut-inset*.586f,0,Mathf.Min(b-a,d-c)*.4f);
                var t=(Color32)(color*top);
                var u=(Color32)(color*bottom);
                mesh.AddVert(new Vector2(a,d),t,default);
                mesh.AddVert(new Vector2(b-k,d),t,default);
                mesh.AddVert(new Vector2(b,d-k),t,default);
                mesh.AddVert(new Vector2(b,c),u,default);
                mesh.AddVert(new Vector2(a+k,c),u,default);
                mesh.AddVert(new Vector2(a,c+k),u,default);
            }
            var lower=Color.Lerp(edge,low,.5f);
            float stroke=key?1.1f:1.55f;
            Contour(0,edge,lower);
            Contour(stroke,edge,lower);
            for(int i=0;i<6;i++)
            {
                int n=(i+1)%6;
                mesh.AddTriangle(i,n,i+6);
                mesh.AddTriangle(i+6,n,n+6);
            }
            Contour(stroke,high,low);
            for(int i=1;i<5;i++)mesh.AddTriangle(12,12+i,13+i);
        }
    }

    // Positive vertical speed rises from zero at three o'clock. Use a
    // signed logarithm so approach speeds and orbital ascent both register.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OaFlightDial : MaskableGraphic
    {
        const int Steps=36;
        int throttle=-1,climb=999;
        bool locked;
        internal void Read(double demand,double vertical,bool captive)
        {
            int a=Mathf.RoundToInt(Mathf.Clamp01((float)demand)*Steps);
            int b=Mathf.RoundToInt(Mathf.Sign((float)vertical)*Mathf.Clamp01(
                Mathf.Log10(1+Mathf.Abs((float)vertical))/3f)*(Steps/2));
            if(a==throttle && b==climb && captive==locked)return;
            throttle=a;climb=b;locked=captive;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 origin=rectTransform.rect.center;
            float radius=.5f*rectTransform.rect.width;
            void Band(Vector2 x,Vector2 y,float inner,float outer,Color32 ink)
            {
                int i=mesh.currentVertCount;
                mesh.AddVert(origin+x*inner,ink,default);
                mesh.AddVert(origin+y*inner,ink,default);
                mesh.AddVert(origin+y*outer,ink,default);
                mesh.AddVert(origin+x*outer,ink,default);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            Vector2 Point(float angle)=>new(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
            // No rectangle behind the rotor. Keep a dark rim and two independent instruments.
            Color32 carbon=Color.Lerp(OaTheme.Ink,Color.black,.55f);
            for(int i=0;i<96;i++)
                Band(Point(i*3.75f),Point((i+1)*3.75f),radius-47,radius-23,carbon);
            for(int side=-1;side<=1;side+=2)
            {
                float Angle(float t)=>(side>0?0:180)+side*(t-Steps*.5f)*2.8f;
                for(int i=0;i<Steps;i++)
                {
                    Band(Point(Angle(i)),Point(Angle(i+1)),radius-28,radius,carbon);
                    bool hot=side<0?i<throttle:climb>=0?i>=18 && i<18+climb:i>=18+climb && i<18;
                    var ink=side<0?(locked?OaTheme.Lavender:OaTheme.Focus):
                        climb<0?OaTheme.Warning:OaTheme.Accent;
                    Band(Point(Angle(i+.12f)),Point(Angle(i+.88f)),radius-22,radius-11,
                        hot?ink:Color.Lerp(OaTheme.Line,carbon,.32f));
                }
                for(int i=0;i<=Steps;i+=3)
                {
                    bool middle=i==18;
                    Band(Point(Angle(i-.11f)),Point(Angle(i+.11f)),radius-9,
                        radius-(i%9==0?1:5),middle?OaTheme.Text:OaTheme.Secondary);
                }
                float t=side<0?throttle:18+climb;
                if(t<0 || t>Steps)continue;
                Band(Point(Angle(t-.32f)),Point(Angle(t+.32f)),radius-24,radius-2,OaTheme.Text);
            }
        }
    }
}
