using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OrbitalApes.Demo
{
    // An orthographic sphere in the science canvas. It never moves the flight
    // camera, changes the floating origin or queues work in the terrain renderer.
    public sealed class GlobePose
    {
        public float Latitude {get;private set;}
        public float Longitude {get;private set;}
        public float Zoom {get;private set;}=1;
        Quaternion view=Quaternion.identity;

        public void Aim(double latitude,double longitude,float zoom=1)
        {
            Latitude=Mathf.Clamp((float)latitude,-90,90);
            Longitude=Mathf.Repeat((float)longitude+180,360)-180;
            Zoom=Mathf.Clamp(zoom,1,16);
            view=Quaternion.AngleAxis(Latitude,Vector3.right)*Quaternion.AngleAxis(-Longitude,Vector3.up);
        }

        public static Vector3 Direction(double latitude,double longitude)
        {
            double a=latitude*(Math.PI/180),b=longitude*(Math.PI/180),c=Math.Cos(a);
            return new Vector3((float)(c*Math.Sin(b)),(float)Math.Sin(a),(float)(c*Math.Cos(b)));
        }

        public Vector3 Face(Vector3 world)=>view*world;
        public Vector3 Face(double latitude,double longitude)=>Face(Direction(latitude,longitude));

        public bool At(Vector2 fromCentre,out double latitude,out double longitude)
        {
            latitude=longitude=0;
            float square=fromCentre.sqrMagnitude;
            if(square>1)return false;
            var u=Quaternion.Inverse(view)*new Vector3(fromCentre.x,fromCentre.y,Mathf.Sqrt(1-square));
            latitude=Math.Asin(Math.Clamp(u.y,-1,1))*(180/Math.PI);
            longitude=Math.Atan2(u.x,u.z)*(180/Math.PI);
            return true;
        }

        // Anchor the picked location under the wheel even away from the equator.
        public void Magnify(float factor,Vector2 at)
        {
            float before=Zoom,next=Mathf.Clamp(Zoom*factor,1,16);
            if(before==next)return;
            bool valid=At(at,out var latitude,out var longitude);
            Aim(Latitude,Longitude,next);
            if(!valid || !At(at*(before/next),out var a,out var b))return;
            Aim(Latitude+latitude-a,Longitude+Mathf.DeltaAngle((float)b,(float)longitude),next);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    sealed class SurveyGlobe : MaskableGraphic,IBeginDragHandler,IDragHandler,IScrollHandler,IPointerClickHandler
    {
        const int W=144,H=W/2;
        static readonly Vector3[] normals=Lattice();
        static Vector3[] Lattice()
        {
            var n=new Vector3[(W+1)*(H+1)];
            for(int j=0;j<=H;j++)
                for(int i=0;i<=W;i++)
                    n[j*(W+1)+i]=GlobePose.Direction(180d*j/H-90,360d*i/W-180);
            return n;
        }

        [System.NonSerialized] public GlobePose Pose;
        public Texture Relief;
        public SurveyInk Overlay;
        public Action Moved;
        public Action<int> Point;
        public override Texture mainTexture=>Relief?Relief:base.mainTexture;
        public float Radius=>rectTransform.rect.height*.454f*Pose.Zoom;
        public Vector2 Centre=>rectTransform.rect.center;
        public Vector2 Project(Vector3 v)=>Centre+new Vector2(v.x,v.y)*Radius;
        Vector2 previous;
        bool Cursor(PointerEventData e,out Vector2 q)=>RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform,e.position,e.pressEventCamera,out q);
        public void Redraw()
        {
            SetVerticesDirty();
            if(Overlay)Overlay.SetVerticesDirty();
        }
        public void OnBeginDrag(PointerEventData e)
        {
            Cursor(e,out previous);
            e.eligibleForClick=false;
        }
        public void OnDrag(PointerEventData e)
        {
            if(!Cursor(e,out var q))return;
            var delta=(q-previous)*(Mathf.Rad2Deg/Radius);
            previous=q;
            Pose.Aim(Pose.Latitude-delta.y,Pose.Longitude-delta.x/Mathf.Max(.22f,Mathf.Cos(Pose.Latitude*Mathf.Deg2Rad)),Pose.Zoom);
            Redraw();Moved?.Invoke();
        }
        public void Magnify(int step,Vector2 anchor=default)
        {
            Pose.Magnify(Mathf.Pow(1.35f,step),anchor);
            Redraw();Moved?.Invoke();
        }
        public void OnScroll(PointerEventData e)
        {
            if(Cursor(e,out var q) && e.scrollDelta.y!=0)Magnify(e.scrollDelta.y>0?1:-1,(q-Centre)/Radius);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if(e.dragging || !Cursor(e,out var q) || !Overlay)return;
            if(e.button==PointerEventData.InputButton.Right){Point?.Invoke(-1);return;}
            if(e.button!=PointerEventData.InputButton.Left)return;
            // Seek the actual measurement before falling back to its sector.
            int nearest=-1;
            float limit=16*16;
            var survey=Overlay.Survey;
            foreach(int id in survey.Occupied)
            {
                var r=survey[id].Reading;
                var face=Pose.Face(r.latitude,r.longitude);
                if(face.z<0)continue;
                float d=(Project(face)-q).sqrMagnitude;
                if(d>limit)continue;
                nearest=id;limit=d;
            }
            if(nearest<0 && Pose.At((q-Centre)/Radius,out double lat,out double lon))
            {
                int k=SurveyGrid.Index(lat,lon);
                if(survey[k].Reading!=null)nearest=k;
            }
            Point?.Invoke(nearest);
        }

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if(Pose==null)return;
            var centre=Centre;
            float radius=Radius;
            var axis=new Vector3(-.44f,.53f,.72f);
            for(int j=0;j<=H;j++)for(int i=0;i<=W;i++)
            {
                int k=j*(W+1)+i;
                var n=Pose.Face(normals[k]);
                var uv=new Vector2((float)i/W,(float)j/H);
                float facing=Mathf.Clamp01(n.z);
                float light=.48f+.51f*Mathf.Clamp01(Vector3.Dot(n,axis));
                float rim=Mathf.Pow(1-facing,4);
                var surface=Relief ? Color.white : Color.Lerp(OaTheme.Ink,OaTheme.Lavender,.24f);
                var tone=Color.Lerp(surface*light,OaTheme.Lavender,rim*(Relief ? .68f : .2f));
                tone.a=1;
                m.AddVert(centre+new Vector2(n.x,n.y)*radius,tone,uv);
                if(i==0 || j==0)continue;
                int a=k-W-2,b=a+1,c=k-1;
                // Keep the near hemisphere only. Winding tests also cover the
                // two pole fans and the duplicated UV seam without special cases.
                void Face(int l,int r,int t)
                {
                    var x=normals[l];
                    if(Pose.Face(Vector3.Cross(normals[r]-x,normals[t]-x)).z>=0)m.AddTriangle(l,t,r);
                }
                Face(a,b,k);Face(a,k,c);
            }
        }
    }
}
