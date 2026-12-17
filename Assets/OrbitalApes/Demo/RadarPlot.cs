using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // Azimuthal equidistant plot, centred on one actual H2 return. Blank space
    // conveys missing measurements. The dashed segment is a ruler, not a path.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class RadarPlot : MaskableGraphic,IPointerClickHandler,IScrollHandler
    {
        [NonSerialized] public RadarSurvey Survey;
        public double Extent;
        public int Selected;
        public Action<int> Pick,Zoom;
        const int Cells=90;
        readonly bool[] drawn=new bool[Cells*Cells];
        float Scale=>rectTransform.rect.width*.5f-16;

        bool Locate(int index,out Vector2 p)
        {
            var leg=Survey.Points[index].Leg;
            p=rectTransform.rect.center;
            if(!leg.Projectable || leg.Metres>Extent)return false;
            p+=new Vector2((float)(leg.East/Extent),(float)(leg.North/Extent))*Scale;
            return true;
        }

        public void OnScroll(PointerEventData e)
        {
            if(e.scrollDelta.y!=0)Zoom?.Invoke(e.scrollDelta.y>0?-1:1);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || Survey==null ||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var q))return;
            int k=-1;
            float closest=19*19;
            for(int i=0;i<Survey.Points.Count;i++)
            {
                if(!Locate(i,out var p))continue;
                float d=(p-q).sqrMagnitude;
                if(d>closest)continue;
                closest=d;
                k=i;
            }
            if(k>=0)Pick?.Invoke(k);
        }

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if(Survey==null || Extent<=0)return;
            var centre=rectTransform.rect.center;
            float radius=Scale;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color colour)
            {
                int i=m.currentVertCount;
                m.AddVert(a,colour,Vector2.zero);
                m.AddVert(b,colour,Vector2.zero);
                m.AddVert(c,colour,Vector2.zero);
                m.AddVert(d,colour,Vector2.zero);
                m.AddTriangle(i,i+1,i+2);
                m.AddTriangle(i,i+2,i+3);
            }
            void Bar(Vector2 a,Vector2 b,float width,Color colour)
            {
                Vector2 v=(b-a).normalized;
                var n=new Vector2(-v.y,v.x)*(.5f*width);
                Quad(a-n,a+n,b+n,b-n,colour);
            }
            Vector2 Axis(int tick,int total)
            {
                float t=2*Mathf.PI*tick/total;
                return new Vector2(Mathf.Sin(t),Mathf.Cos(t));
            }
            void Ring(Vector2 c,float r,float w,Color tint,int steps)
            {
                float r0=r-w*.5f,r1=r+w*.5f;
                var previous=Vector2.up;
                for(int i=1;i<=steps;i++)
                {
                    var v=Axis(i,steps);
                    Quad(c+previous*r0,c+previous*r1,c+v*r1,c+v*r0,tint);
                    previous=v;
                }
            }

            var faint=Color.Lerp(OaTheme.Ink,OaTheme.Line,.68f);
            var border=Color.Lerp(OaTheme.Line,OaTheme.Lavender,.4f);
            for(int k=1;k<=4;k++)Ring(centre,radius*k*.25f,1.4f,k==4?border:faint,128);
            for(int i=0;i<72;i++)
            {
                var v=Axis(i,72);
                if(i%9==0)Bar(centre,centre+v*radius,1.2f,faint);
                Bar(centre+v*(radius-(i%6==0?13:5)),centre+v*radius,1.5f,i%6==0?OaTheme.Secondary:border);
            }
            bool seen=Locate(Selected,out var pick);
            if(seen)
            {
                var v=(pick-centre).normalized;
                float far=(pick-centre).magnitude-13;
                for(float x=16;x<far;x+=14)Bar(centre+v*x,centre+v*Mathf.Min(far,x+7),1.8f,OaTheme.Lavender);
            }
            Array.Clear(drawn,0,drawn.Length);
            void Point(int i,Vector2 p,float size)
            {
                if(Survey.Points[i].Data.water==1)
                    Quad(p+Vector2.left*size,p+Vector2.up*size,p+Vector2.right*size,p+Vector2.down*size,OaTheme.Focus);
                else
                    Bar(p-Vector2.right*size*.85f,p+Vector2.right*size*.85f,1.7f*size,OaTheme.Accent);
            }
            // One return per screen cell plus the two explicit endpoints. Clicking
            // still searches all returns. At most 8100 quads plus reticle and grid.
            for(int i=Survey.Points.Count-1;i>=0;i--)
            {
                if(i==Survey.Origin || i==Selected || !Locate(i,out var pos))continue;
                var uv=(pos-centre)/(radius*2)+Vector2.one*.5f;
                int cell=Mathf.Clamp((int)(Cells*uv.x),0,Cells-1)+Cells*Mathf.Clamp((int)(Cells*uv.y),0,Cells-1);
                if(drawn[cell])continue;
                drawn[cell]=true;
                Point(i,pos,5);
            }
            Ring(centre,12,2,OaTheme.Secondary,32);
            Point(Survey.Origin,centre,7);
            if(!seen)return;
            Ring(pick,13,3,OaTheme.Text,32);
            Point(Selected,pick,8);
        }
    }
}
