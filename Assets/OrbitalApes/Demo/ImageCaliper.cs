using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace OrbitalApes.Demo
{
    // A non-destructive overlay. The original photograph is never modified.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ImageCaliper : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        internal Action<Vector2,Vector2,bool> Changed;
        int points;
        bool first;
        Vector2 a,b;
        Vector2 Unit(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var v);
            return Rect.PointToNormalized(rectTransform.rect,v);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Right){ResetMarks();return;}
            if(e.button!=PointerEventData.InputButton.Left)return;
            var p=Unit(e);
            var size=rectTransform.rect.size;
            float da=Vector2.Scale(p-a,size).magnitude,db=Vector2.Scale(p-b,size).magnitude;
            first=points!=1 && (points==0 || da<=db || db>32);
            if(points==0 || points>1 && Mathf.Min(da,db)>32){points=1;a=b=p;}
            else
            {
                if(first)a=p;else b=p;
                points=2;
            }
            Publish();
        }

        public void OnDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || points==0)return;
            if(points==1){points=2;first=false;}
            if(first)a=Unit(e);else b=Unit(e);
            Publish();
        }
        public void OnPointerUp(PointerEventData e){}
        public void ResetMarks(){points=0;Publish();}
        void Publish()
        {
            Changed?.Invoke(a,b,points==2);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(points==0)return;
            var area=rectTransform.rect;
            Vector2 x=Rect.NormalizedToPoint(area,a),y=Rect.NormalizedToPoint(area,b);
            void Bar(Vector2 from,Vector2 to,float width,Color32 ink)
            {
                var d=(to-from).normalized;
                var step=new Vector2(d.y,-d.x)*width*.5f;
                int i=vh.currentVertCount;
                vh.AddVert(from-step,ink,Vector2.zero);
                vh.AddVert(from+step,ink,Vector2.zero);
                vh.AddVert(to+step,ink,Vector2.zero);
                vh.AddVert(to-step,ink,Vector2.zero);
                vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
            }
            void Draw(float w,Color ink)
            {
                if(points==2)Bar(x,y,w,ink);
                for(int i=0;i<points;i++)
                {
                    var p=i==0?x:y;
                    Bar(p-Vector2.up*13,p+Vector2.up*13,w,ink);
                    Bar(p-Vector2.right*13,p+Vector2.right*13,w,ink);
                }
            }
            Draw(5,OaTheme.Ink);
            Draw(2,OaTheme.Focus);
        }
    }
}
