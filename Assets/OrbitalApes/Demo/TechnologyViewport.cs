using UnityEngine;
using UnityEngine.EventSystems;

namespace OrbitalApes.Demo
{
    // One clipped drawing. Zoom about the point under the cursor, not the
    // scene camera. Dragging a node pans and cancels that node's click.
    internal sealed class TechnologyViewport : MonoBehaviour, IScrollHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal sealed class Position
        {
            public float Scale=1;
            public Vector2 Shift;
        }
        RectTransform frame,page;
        Position state;
        Vector2 start,from;
        bool held;

        internal void Bind(RectTransform sheet,Position memory)
        {
            frame=(RectTransform)transform;page=sheet;state=memory;
            Apply(memory.Shift);
        }

        void Apply(Vector2 shift)
        {
            var limit=frame.rect.size*(state.Scale-1);
            state.Shift=new Vector2(Mathf.Clamp(shift.x,-limit.x,0),Mathf.Clamp(shift.y,0,limit.y));
            page.localScale=new Vector3(state.Scale,state.Scale,1);
            page.anchoredPosition=state.Shift;
        }

        internal void ResetView(){state.Scale=1;Apply(default);}

        internal void Zoom(float factor)=>Zoom(factor,frame.rect.center);

        void Zoom(float factor,Vector2 here)
        {
            float old=state.Scale;
            state.Scale=Mathf.Clamp(old*factor,1f,2.1f);
            Apply(here-(here-state.Shift)*(state.Scale/old));
        }

        bool Point(PointerEventData e,out Vector2 p)=>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(frame,e.position,e.pressEventCamera,out p);

        public void OnScroll(PointerEventData e)
        {
            if(!held && Point(e,out var p))Zoom(Mathf.Pow(1.14f,Mathf.Clamp(e.scrollDelta.y,-3,3)),p);
            e.Use();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            held=Point(e,out start);
            from=state.Shift;
            e.eligibleForClick=false;
        }

        public void OnDrag(PointerEventData e)
        {
            if(held && Point(e,out var p))Apply(from+p-start);
        }

        public void OnEndDrag(PointerEventData e)=>held=false;
    }
}
