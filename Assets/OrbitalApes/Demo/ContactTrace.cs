using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // One retained mesh. The horizontal scale spans the usable part of one
    // pass. The vertical scale is elevation above the station in degrees.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ContactTrace : MaskableGraphic
    {
        internal ContactWindow Window;
        internal float Cursor=-1;
        internal void Seek(float value)
        {
            if(Mathf.Abs(value-Cursor)<.001f)return;
            Cursor=value;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(Window==null || !Window.Available)return;
            var bounds=rectTransform.rect;
            float w=bounds.width,h=bounds.height;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color low,Color high)
            {
                int n=mesh.currentVertCount;
                mesh.AddVert(a+bounds.min,low,default);
                mesh.AddVert(b+bounds.min,low,default);
                mesh.AddVert(c+bounds.min,high,default);
                mesh.AddVert(d+bounds.min,high,default);
                mesh.AddTriangle(n,n+2,n+1);
                mesh.AddTriangle(n,n+3,n+2);
            }
            void Bar(float x,float y,float dx,float dy,Color ink)=>
                Quad(new(x,y),new(x+dx,y),new(x+dx,y+dy),new(x,y+dy),ink,ink);
            var line=OaTheme.Line;
            var ink=OaTheme.Focus;
            for(int j=0;j<=3;j++)Bar(0,(h-1)*j/3,w,1,line);
            const int strips=ContactWindow.Strips;
            Vector2 Point(int i)
            {
                var radio=Window.LinkAt(Mathf.Clamp(i,0,strips-1));
                float a=radio.State==LinkState.Ready?Mathf.Clamp01((float)radio.Elevation/90):0;
                return new Vector2(w*Mathf.Clamp01((i+.5f)/strips),a*(h-5)+2);
            }
            var p=Point(-1);
            for(int i=0;i<=strips;i++)
            {
                var q=Point(i);
                Color color=q.x<Cursor*w?OaTheme.Secondary:ink;
                var shade=color;
                shade.a=.22f;
                var bottom=shade;
                bottom.a=.025f;
                Quad(new(p.x,0),new(q.x,0),q,p,bottom,shade);
                var d=q-p;
                Vector2 n=new Vector2(-d.y,d.x).normalized*1.6f;
                Quad(p-n,q-n,q+n,p+n,color,color);
                p=q;
            }
            if(Cursor>=0)Bar(Mathf.Clamp(Cursor*w,0,w-2),0,2,h,OaTheme.Text);
        }
    }
}
