using UnityEngine;
using UnityEngine.UI;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    // Orthographic front hemisphere in vehicle axes. The rim, glass and
    // targeting reticle are the original OA artwork layered above this mesh.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OaHorizon : MaskableGraphic
    {
        const int Steps=72;
        static readonly Vector2[] Ring=Circle();
        // Colour samples from Navball/Complete-Ascent, before the glass overlay.
        static readonly Color32 SkyTop=new(56,69,182,255),SkyLow=new(76,118,234,255),
            GroundTop=new(145,80,51,255),GroundLow=new(122,67,49,255);
        Vector3 zenith=Vector3.up,north=Vector3.forward;

        static Vector2[] Circle()
        {
            var ring=new Vector2[Steps+1];
            for(int i=0;i<Steps;i++)
            {
                float t=2*Mathf.PI*i/Steps;
                ring[i]=new Vector2(Mathf.Cos(t),Mathf.Sin(t));
            }
            ring[Steps]=ring[0];
            return ring;
        }

        public void Set(double3 up,double3 pole)
        {
            var z=(Vector3)(float3)up;
            var n=(Vector3)(float3)pole;
            if((z-zenith).sqrMagnitude+(n-north).sqrMagnitude<1e-8f)return;
            zenith=z;
            north=n;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect=rectTransform.rect;
            var centre=rect.center;
            float radius=.5f*Mathf.Min(rect.width,rect.height);
            var east=Vector3.Cross(north,zenith);
            var vertical=new Vector2(zenith.x,zenith.y);
            vertical=vertical.sqrMagnitude>1e-8f?vertical.normalized:Vector2.up;
            var right=new Vector2(vertical.y,-vertical.x);

            void Strip(Vector2 from,Vector2 to,Color32 a,Color32 b,bool first)
            {
                int n=mesh.currentVertCount;
                mesh.AddVert(from,a,Vector2.zero);
                mesh.AddVert(to,b,Vector2.zero);
                if(first)return;
                mesh.AddTriangle(n-4,n-3,n);
                mesh.AddTriangle(n,n-3,n+1);
            }

            // In each chord the projected horizon is at -zenith.z of its
            // half-length. The two fills share exactly the same boundary.
            for(int i=0;i<=Steps/2;i++)
            {
                var x=centre+radius*Ring[i].x*right;
                var y=radius*Ring[i].y*vertical;
                var edge=x-y*zenith.z;
                Strip(x-y,edge,GroundLow,GroundTop,i==0);
                Strip(edge,x+y,SkyLow,SkyTop,i==0);
            }

            void Line(Vector2 a,Vector2 b,float width,Color32 ink)
            {
                var delta=b-a;
                if(delta.sqrMagnitude<.001f)return;
                var half=new Vector2(-delta.y,delta.x).normalized*(width*.5f);
                int n=mesh.currentVertCount;
                mesh.AddVert(a+half,ink,default);
                mesh.AddVert(a-half,ink,default);
                mesh.AddVert(b+half,ink,default);
                mesh.AddVert(b-half,ink,default);
                mesh.AddTriangle(n,n+1,n+2);
                mesh.AddTriangle(n+2,n+1,n+3);
            }

            void Arc(Vector3 axis,Vector3 a,Vector3 b,float width,byte alpha)
            {
                Color32 ink=OaTheme.Text;
                ink.a=alpha;
                var last=axis+a;
                for(int i=1;i<=Steps;i++)
                {
                    var next=axis+a*Ring[i].x+b*Ring[i].y;
                    var first=last;
                    last=next;
                    if(first.z<0 && next.z<0)continue;
                    if(first.z<0)first=Vector3.Lerp(first,next,-first.z/(next.z-first.z));
                    else if(next.z<0)next=Vector3.Lerp(first,next,first.z/(first.z-next.z));
                    Line(centre+(Vector2)first*radius,centre+(Vector2)next*radius,width,ink);
                }
            }

            // Each meridian has a visible half. Even a vertical rocket
            // retains a roll reference through north and the local frame.
            for(int i=0;i<Steps/2;i+=Steps/12)
                Arc(default,north*Ring[i].x+east*Ring[i].y,zenith,1,i==0?(byte)160:(byte)83);
            for(int i=Steps/12;i<=Steps/6;i+=Steps/12)
            {
                var axis=zenith*Ring[i].y;
                var a=north*Ring[i].x;
                var b=east*Ring[i].x;
                Arc(axis,a,b,1,92);
                Arc(-axis,a,b,1,92);
            }
            Arc(default,north,east,1.8f,248);
        }
    }
}
