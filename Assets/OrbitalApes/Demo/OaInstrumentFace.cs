using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // One static dial. Only the two arcs move. Both pairs of sprites in the
    // approved sheet share the same 420 px origin, including the empty centre.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OaFlightDial : MaskableGraphic
    {
        Image throttle,climb;
        internal void Build(OaControls ui)
        {
            raycastTarget=false;
            Image Scale(string stem,Image.Origin360 start)
            {
                ui.Image(transform,"Flight/"+stem+"Track",0,0,420,420);
                var ink=ui.Image(transform,"Flight/"+stem+"Fill",0,0,420,420);
                ink.type=Image.Type.Filled;
                ink.fillMethod=Image.FillMethod.Radial360;
                ink.fillOrigin=(int)start;
                ink.fillAmount=0;
                return ink;
            }
            throttle=Scale("Throttle",Image.Origin360.Bottom);
            climb=Scale("Climb",Image.Origin360.Right);
        }

        internal void Read(double demand,double vertical)
        {
            // The printed arcs span roughly +/-42 degrees. Both stay pinned
            // to a single zero even when the reference is switched to orbit.
            float thrust=Mathf.Clamp01((float)demand);
            throttle.fillAmount=thrust>0?(48+84*thrust)/360:0;
            climb.fillClockwise=vertical<0;
            climb.fillAmount=42f/360*Mathf.Clamp01(Mathf.Log10(1+Mathf.Abs((float)vertical))/3);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 origin=rectTransform.rect.center;
            Vector2 Polar(float degrees)
            {
                var a=degrees*Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            }
            void Band(float left,float right,float inner,float outer,Color32 ink)
            {
                Vector2 x=Polar(left),y=Polar(right);
                int i=mesh.currentVertCount;
                mesh.AddVert(origin+x*inner,ink,default);
                mesh.AddVert(origin+y*inner,ink,default);
                mesh.AddVert(origin+y*outer,ink,default);
                mesh.AddVert(origin+x*outer,ink,default);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            Color32 carbon=Color.Lerp(OaTheme.Ink,Color.black,.42f);
            for(int side=0;side<=180;side+=180)
            {
                for(int i=-48;i<48;i+=2)
                    Band(side+i,side+i+2,159,209,carbon);
                for(int i=-4;i<=4;i++)
                {
                    float tick=side+i*10.5f;
                    Band(tick-.32f,tick+.32f,i%2==0?167:173,182,OaTheme.Secondary);
                }
            }
        }
    }
}
