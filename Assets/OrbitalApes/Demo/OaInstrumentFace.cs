using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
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
