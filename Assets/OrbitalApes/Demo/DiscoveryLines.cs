using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // One batch of strokes under the controls. Points use the same top-left origin as OaControls.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class DiscoveryLines : MaskableGraphic
    {
        readonly List<(Vector2 a,Vector2 b,Color tint,float weight)> lines=new();
        public void Loop(Vector2 center,float rx,float ry,Color tint,float tilt=0,bool dotted=false)
        {
            float c=Mathf.Cos(tilt),s=Mathf.Sin(tilt);
            int steps=rx>80?128:32;
            Vector2 previous=default;
            for(int i=0;i<=steps;i++)
            {
                float t=2*Mathf.PI*i/steps;
                float x=rx*Mathf.Cos(t),y=ry*Mathf.Sin(t);
                var p=center+new Vector2(x*c-y*s,x*s+y*c);
                if(i!=0 && (!dotted || (i&1)==1))lines.Add((previous,p,tint,1.35f));
                previous=p;
            }
        }

        public void Outline(Rect area,Color tint)
        {
            const float r=27;
            Vector2 previous=new(area.xMax,area.yMax-r);
            for(int j=0;j<4;j++)
            {
                var center=new Vector2(j==1 || j==2?area.xMin+r:area.xMax-r,j>=2?area.yMin+r:area.yMax-r);
                for(int i=0;i<=10;i++)
                {
                    float t=(j+i*.1f)*Mathf.PI*.5f;
                    var point=center+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*r;
                    if(previous!=point)lines.Add((previous,point,tint,2));
                    previous=point;
                }
            }
            lines.Add((previous,new Vector2(area.xMax,area.yMax-r),tint,2));
        }

        public void Link(Vector2 a,Vector2 b,Color tint,bool dashed=false)
        {
            Vector2 half=new((b.x-a.x)*.46f,0);
            var previous=a;
            int n=Mathf.Clamp(Mathf.CeilToInt((b-a).magnitude/10),12,72);
            for(int i=1;i<=n;i++)
            {
                float u=(float)i/n,v=1-u;
                var p=v*v*v*a+3*u*v*v*(a+half)+3*u*u*v*(b-half)+u*u*u*b;
                lines.Add((previous,dashed?Vector2.Lerp(previous,p,.64f):p,tint,1.9f));
                previous=p;
            }
            var joint=(a+b)*.5f;
            Loop(joint,11,11,tint);
            Loop(joint,4,4,tint);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach(var (a,b,tint,w) in lines)
            {
                var n=new Vector2(b.y-a.y,a.x-b.x).normalized;
                Color clear=new(tint.r,tint.g,tint.b,0);
                int start=mesh.currentVertCount;
                Strip(-w*.5f-1,clear);
                Strip(-w*.5f,tint);
                Strip(w*.5f,tint);
                Strip(w*.5f+1,clear);
                void Strip(float d,Color col)
                {
                    int i=mesh.currentVertCount;
                    var x=a+n*d;var y=b+n*d;
                    mesh.AddVert(new Vector2(x.x,-x.y),col,Vector2.zero);
                    mesh.AddVert(new Vector2(y.x,-y.y),col,Vector2.zero);
                    if(i==start)return;
                    mesh.AddTriangle(i-2,i-1,i);
                    mesh.AddTriangle(i,i-1,i+1);
                }
            }
        }
    }

    // Crop the supplied artwork to its card without creating a mask, material or texture per tile.
    internal sealed class DiscoveryPrint : RawImage
    {
        public float Radius;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(!texture)return;
            var rect=rectTransform.rect;
            float radius=Mathf.Min(Radius,Mathf.Min(rect.width,rect.height)*.5f);
            float scale=Mathf.Max(rect.width/texture.width,rect.height/texture.height);
            Vector2 size=new(texture.width*scale,texture.height*scale);
            void Vertex(Vector2 d)=>mesh.AddVert(rect.center+d,color,new Vector2(.5f+d.x/size.x,.5f+d.y/size.y));
            Vertex(Vector2.zero);
            const int steps=6;
            for(int j=0;j<4;j++)
            {
                var center=new Vector2((j==1 || j==2?-1:1)*(rect.width*.5f-radius),
                    (j>=2?-1:1)*(rect.height*.5f-radius));
                for(int i=0;i<=steps;i++)
                {
                    float t=(j+i/(float)steps)*Mathf.PI*.5f;
                    Vertex(center+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*radius);
                    int v=mesh.currentVertCount-1;
                    if(v>1)mesh.AddTriangle(0,v,v-1);
                }
            }
            mesh.AddTriangle(0,1,mesh.currentVertCount-1);
        }
    }
}
