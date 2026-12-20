using UnityEngine;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // Screen-space speech with a short tail. No raycast surfaces, font icons or
    // controls inside the animation. Pool this together with its caption.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CrewRadio : Image
    {
        static readonly Vector2[] outline={
            new(-132,49),new(132,49),new(149,32),new(149,-32),new(132,-49),
            new(-82,-49),new(-115,-49),new(-137,-49),
            new(-149,-37),new(-149,32)
        };

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            void Face(float k,Vector2 offset,Color32 paint)
            {
                offset+=rectTransform.rect.center;
                int start=m.currentVertCount;
                m.AddVert(offset,paint,Vector2.zero);
                for(int i=0;i<outline.Length;i++)m.AddVert(offset+k*outline[i],paint,Vector2.zero);
                for(int i=0;i<outline.Length;i++)
                    m.AddTriangle(start,start+i+1,start+(i+1)%outline.Length+1);
                m.AddVert(offset+k*new Vector2(-135,-72),paint,Vector2.zero);
                m.AddTriangle(start+6,start+outline.Length+1,start+7);
            }
            Face(1.026f,new Vector2(0,-4),new Color32(2,7,18,126));
            Face(1.01f,Vector2.zero,new Color32(146,199,232,169));
            Face(1,Vector2.zero,new Color32(11,26,47,251));
        }
    }
}
