using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // All coordinates are fractions of the sensor, independent of Canvas scale.
    public sealed class FinderPad : RawImage, IDragHandler, IScrollHandler, IPointerClickHandler
    {
        internal Action<Vector2> Aim;
        internal Action<int> Zoom;

        Vector2 Unit(Vector2 screen,Camera camera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screen,camera,out var point);
            return Rect.PointToNormalized(rectTransform.rect,point);
        }

        public void OnDrag(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left)
                Aim?.Invoke(Unit(e.position-e.delta,e.pressEventCamera)-Unit(e.position,e.pressEventCamera));
        }

        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left && !e.dragging && (e.position-e.pressPosition).sqrMagnitude<25)
                Aim?.Invoke(Unit(e.position,e.pressEventCamera)-Vector2.one*.5f);
        }

        public void OnScroll(PointerEventData e)
        {
            if(e.scrollDelta.y!=0)Zoom?.Invoke(Math.Sign(e.scrollDelta.y));
        }
    }
}
