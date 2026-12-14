using UnityEngine;
using UnityEngine.UI;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    internal sealed class OaHorizon : MaskableGraphic
    {
        Vector3 zenith;
        public void Set(double3 direction)
        {
            var next=(Vector3)(float3)direction;
            if(next==zenith) return;
            zenith=next;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float roll=Mathf.Abs(zenith.z)>.999999f?0:Mathf.Atan2(zenith.x,zenith.y);
            var centre=rectTransform.rect.center;
            var vertical=new Vector2(Mathf.Sin(roll),Mathf.Cos(roll));
            var right=new Vector2(vertical.y,-vertical.x);
            var sky=new Color32(87,87,201,255);
            var land=new Color32(71,63,79,255);
            for(int i=0;i<=80;i++)
            {
                float a=i*Mathf.PI/80;
                var x=centre+82*Mathf.Cos(a)*right;
                var y=82*Mathf.Sin(a)*vertical;
                var edge=x-y*zenith.z;
                void Strip(Vector2 from,Vector2 to,Color32 tint)
                {
                    int n=mesh.currentVertCount;
                    mesh.AddVert(from,tint,Vector2.zero);
                    mesh.AddVert(to,tint,Vector2.zero);
                    if(i==0) return;
                    mesh.AddTriangle(n-6,n-5,n);
                    mesh.AddTriangle(n,n-5,n+1);
                }
                Strip(x-y,edge,land);
                Strip(edge,x+y,sky);
                Strip(edge-vertical*.7f,edge+vertical*.7f,OaTheme.Text);
            }
        }
    }
}
