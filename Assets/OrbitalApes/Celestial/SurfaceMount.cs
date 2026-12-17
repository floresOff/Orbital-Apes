using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Celestial
{
    // Geometry is in drawing space. Capture the skin, not the circumscribed
    // box: a diagonal view must not pull the mount towards an invisible corner.
    public readonly struct SurfaceMount
    {
        public readonly float Range,Azimuth,Height;
        public readonly bool End;
        public SurfaceMount(float range,float angle,float height,bool end=false)
        {
            Range=range;Azimuth=angle;Height=height;End=end;
        }
        public static float Angle(V local)=>Mathf.Atan2(-local.z,local.x)*Mathf.Rad2Deg;

        // Intersect a closed finite cylinder in part space. Optional margin
        // is used only to retain an already acquired rail at the silhouette.
        public static bool Intersect(Ray ray,VehiclePart part,out SurfaceMount hit,float margin=0)
        {
            var inv=Quaternion.Inverse(part.rotation);
            var o=inv*(ray.origin-part.position);
            var d=inv*ray.direction;
            float radius=part.Spec.Radius,half=part.Spec.Height*.5f;
            float a=d.x*d.x+d.z*d.z;
            float t=float.PositiveInfinity;
            bool cap=false;
            if(a>1e-10f)
            {
                // Closest point to axis avoids cancellation at far zoom.
                float centre=-(o.x*d.x+o.z*d.z)/a;
                var closest=o+centre*d;
                float residual=radius*radius-closest.x*closest.x-closest.z*closest.z;
                if(residual>=-margin*(2*radius+margin))
                {
                    float chord=Mathf.Sqrt(Mathf.Max(0,residual)/a);
                    float root=centre-chord;
                    if(root<0)root=centre+chord;
                    if(root>=0 && Mathf.Abs(o.y+root*d.y)<=half+margin)t=root;
                }
            }
            if(Mathf.Abs(d.y)>1e-6f)
            {
                float near=((d.y>0?-half:half)-o.y)/d.y;
                float far=((d.y>0?half:-half)-o.y)/d.y;
                float plane=near>=0?near:far;
                if(plane>=0 && plane<t)
                {
                    var q=o+d*plane;
                    if(q.x*q.x+q.z*q.z<=radius*radius){t=plane;cap=true;}
                }
            }
            hit=default;
            if(float.IsInfinity(t))return false;
            V p=o+t*d;
            hit=new SurfaceMount(t,Angle(p),Mathf.Clamp(p.y,-half,half),cap);
            return true;
        }

        // Height is measured parallel to the parent axis, from its centre.
        // Leave the exact tangent even when angle snapping is enabled.
        public float Offset(VehiclePart p,float step)
        {
            float h=step>0?Mathf.Round(Height/step)*step:Height;
            float bound=p.Spec.Height*.5f;
            return Mathf.Clamp(h,-bound,bound);
        }
        public float Bearing(float step)=>step>0?Mathf.Round(Azimuth/step)*step:Azimuth;
    }
}
