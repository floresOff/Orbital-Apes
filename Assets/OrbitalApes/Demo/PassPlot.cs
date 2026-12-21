using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // One UI mesh over the same georeferenced relief as the science archive.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class PassPlot : MaskableGraphic,IPointerClickHandler
    {
        [NonSerialized] public FlightPass Track;
        public Action<int> Select;
        public int Head;

        public void OnPointerClick(PointerEventData e)
        {
            if(Track==null || e.button!=PointerEventData.InputButton.Left ||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                   rectTransform,e.position,e.pressEventCamera,out var q))return;
            var r=rectTransform.rect;
            Select?.Invoke(Track.Nearest((q.x-r.xMin)/r.width,(q.y-r.yMin)/r.height));
        }

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if(Track==null)return;
            var box=rectTransform.rect;
            var dark=OaTheme.Ink;

            Vector2 Point(int i)=>new(box.xMin+box.width*(float)Track[i].U,box.yMin+box.height*(float)Track[i].V);

            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
            {
                int n=m.currentVertCount;
                m.AddVert(a,tint,Vector2.zero);m.AddVert(b,tint,Vector2.zero);
                m.AddVert(c,tint,Vector2.zero);m.AddVert(d,tint,Vector2.zero);
                m.AddTriangle(n,n+1,n+2);m.AddTriangle(n,n+2,n+3);
            }

            void Line(Vector2 a,Vector2 b,float w,Color tint)
            {
                var v=(b-a).normalized;
                var normal=new Vector2(-v.y,v.x)*w;
                Quad(a-normal,a+normal,b+normal,b-normal,tint);
            }

            void Strip(Vector2 a,Vector2 b,Color tint)
            {
                Line(a,b,2.1f,dark);
                Line(a,b,1.25f,tint);
            }

            void Join(Vector2 a,Vector2 b,Color tint)
            {
                if(Mathf.Abs(a.x-b.x)<=box.width*.5f){Strip(a,b,tint);return;}
                // Split, don't draw a diagonal across the map at +/-180°.
                if(a.x<b.x)(a,b)=(b,a);
                float y=Mathf.Lerp(a.y,b.y,Mathf.InverseLerp(a.x,b.x+box.width,box.xMax));
                Strip(a,new Vector2(box.xMax,y),tint);
                Strip(new Vector2(box.xMin,y),b,tint);
            }

            for(int i=1;i<=FlightPass.Steps;i++)
            {
                Color tint=Track[i].Sight?OaTheme.Success:Track[i].Sunlit?OaTheme.Text:OaTheme.Lavender;
                Join(Point(i-1),Point(i),tint);
            }

            void Diamond(Vector2 p,float r,Color fill)=>Quad(p+Vector2.left*r,p+Vector2.up*r,p+Vector2.right*r,p+Vector2.down*r,fill);

            var receiver=new Vector2(box.center.x+(float)Track.BaseLongitude*box.width/360,
                box.center.y+(float)Track.BaseLatitude*box.height/180);
            Diamond(receiver,6.6f,dark);Diamond(receiver,4.6f,OaTheme.Success);
            var here=Point(0);
            var dir=Point(1)-here;
            if(Mathf.Abs(dir.x)>box.width*.5f)dir.x-=Mathf.Sign(dir.x)*box.width;
            dir.Normalize();
            var side=new Vector2(-dir.y,dir.x);
            void Arrow(float size,Color tint)=>Quad(here+dir*size,here-(dir+side*.82f)*size,
                here-dir*size*.48f,here-(dir-side*.82f)*size,tint);
            Arrow(9,dark);Arrow(6.7f,OaTheme.Focus);

            var next=Point(Head);
            Diamond(next,9,dark);Diamond(next,7,OaTheme.Warning);Diamond(next,3,dark);
        }
    }
}
