using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // Bins give an overview of distribution. Each dot is at the measured
    // coordinates. No interpolation between passes, including at the limb.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class SurveyInk : MaskableGraphic
    {
        public SurveyGlobe Globe;
        [System.NonSerialized] public PlanetSurvey Survey;
        public int Selected=-1;
        public bool Grid=true;
        public static Color Ramp(float t)=>t<.5f?Color.Lerp(OaTheme.Lavender,OaTheme.Focus,2*t):
            Color.Lerp(OaTheme.Focus,OaTheme.Warning,2*t-1);
        // Keep sub-resolution fluctuations from painting a uniform orbit in unrelated colours.
        public static bool HasSpread(PlanetSurvey s)=>s.High>s.Low &&
            (s.Sensor!=ModuleKind.Gravimeter || Math.Round(s.High,4)>Math.Round(s.Low,4));

        public Color Colour(double v)
        {
            double lo=Survey.Low,hi=Survey.High;
            return Ramp(HasSpread(Survey)?(float)((v-lo)/(hi-lo)):.5f);
        }

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if(!Globe || Survey==null)return;
            var centre=Globe.Centre;
            float radius=Globe.Radius;
            var pose=Globe.Pose;
            var box=rectTransform.rect;
            Vector2 Point(Vector3 v)=>centre+new Vector2(v.x,v.y)*radius;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
            {
                int i=m.currentVertCount;
                m.AddVert(a,tint,Vector2.zero);m.AddVert(b,tint,Vector2.zero);
                m.AddVert(c,tint,Vector2.zero);m.AddVert(d,tint,Vector2.zero);
                m.AddTriangle(i,i+1,i+2);m.AddTriangle(i,i+2,i+3);
            }
            void Bar(Vector2 a,Vector2 b,float w,Color tint)
            {
                var d=(b-a).normalized;
                var n=new Vector2(-d.y,d.x)*(w*.5f);
                Quad(a-n,a+n,b+n,b-n,tint);
            }
            void Circle(Vector2 p,float r,float width,Color tint,int steps)
            {
                var last=Vector2.right;
                float low=r-width*.5f,high=r+width*.5f;
                for(int i=1;i<=steps;i++)
                {
                    float t=i*(2*Mathf.PI/steps);
                    var v=new Vector2(Mathf.Cos(t),Mathf.Sin(t));
                    Quad(p+last*low,p+last*high,p+v*high,p+v*low,tint);
                    last=v;
                }
            }

            // Fine graticule and a thin limb share the same projection as the data.
            if(radius<box.width)
            {
                Color limb=OaTheme.Lavender;
                limb.a=.085f;
                Circle(centre,radius+4,10,limb,192);
                limb.a=.65f;
                Circle(centre,radius,1.65f,limb,192);
            }
            if(Grid)
            {
                void GridLine(bool equator,Vector3 a,Vector3 b)
                {
                    if(a.z<0 || b.z<0)return;
                    Color c=OaTheme.Text;c.a=equator?.26f:.105f;
                    Bar(Point(a),Point(b),equator?1.4f:1,c);
                }
                for(int lon=-180;lon<180;lon+=30)
                {
                    var a=pose.Face(-90,lon);
                    for(int lat=-87;lat<=90;lat+=3)
                    {
                        var b=pose.Face(lat,lon);GridLine(false,a,b);a=b;
                    }
                }
                for(int lat=-75;lat<=75;lat+=15)
                {
                    var a=pose.Face(lat,-180);
                    for(int lon=-177;lon<=180;lon+=3)
                    {
                        var b=pose.Face(lat,lon);GridLine(lat==0,a,b);a=b;
                    }
                }
            }
            foreach(int id in Survey.Occupied)
            {
                SurveyGrid.Bounds(id,out var south,out var west,out var h,out var w);
                var r=Survey[id].Reading;
                var c=Colour(Survey.Value(r));
                c.a=.43f;
                int steps=w>300?36:w>20?4:1;
                // Keep gutters so a sampled sector cannot be read as a filled heightmap.
                for(int j=0;j<steps;j++)
                {
                    double a=west+w*(j==0 && steps==1?.045:(double)j/steps);
                    double b=west+w*(j==steps-1 && steps==1?.955:(double)(j+1)/steps);
                    double y=south+h*.045,z=south+h*.955;
                    var sw=pose.Face(y,a);var nw=pose.Face(z,a);
                    var ne=pose.Face(z,b);var se=pose.Face(y,b);
                    if(sw.z+nw.z+ne.z+se.z<=0)continue;
                    Quad(Point(sw),Point(nw),Point(ne),Point(se),c);
                }
            }
            foreach(int id in Survey.Occupied)
            {
                var entry=Survey[id];
                var r=entry.Reading;
                var v=pose.Face(r.latitude,r.longitude);
                if(v.z<=0)continue;
                var p=Point(v);
                if(!box.Contains(p))continue;
                var c=Colour(Survey.Value(r));
                float a=3.35f;
                if(id==Selected){a=5;Circle(p,12,2.1f,OaTheme.Text,28);}
                if(entry.OnBoard)Quad(p+Vector2.left*a*1.6f,p+Vector2.up*a*1.6f,p+Vector2.right*a*1.6f,p+Vector2.down*a*1.6f,c);
                else Bar(p-Vector2.right*a,p+Vector2.right*a,2*a,c);
            }
        }
    }
}
