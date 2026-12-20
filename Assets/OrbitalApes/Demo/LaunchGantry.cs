using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // One static batch in nozzle coordinates. Alpha stores the finish in its
    // low three bits, then yard, tower, low arm or high arm. No new clock.
    internal readonly struct LaunchGantry
    {
        internal const float Axis=-7.65f,Tower=-10.64f,Pitch=4.75f;
        internal readonly int Floors,Upper;
        internal readonly float WidthScale;
        readonly float height,shadow;

        readonly float topScale,head;
        public LaunchGantry(Bounds? vehicle,VehicleAssets kit=null,VehicleStage stage=null)
        {
            height=vehicle.HasValue?Mathf.Max(1,vehicle.Value.max.y):0;
            shadow=vehicle.HasValue?Mathf.Clamp(vehicle.Value.extents.z,.42f,2.4f):0;
            Upper=Mathf.Clamp(Mathf.FloorToInt((height-.76f)/Pitch),1,9);
            Floors=height==0?5:Mathf.Max(3,Upper+1);

            // Bound the *swept* horizontal radius as the arm swings past the
            // outside of an asymmetric booster or a fairing. Leave 24 cm.
            static float Fit(float limit)
            {
                float safe=limit-Axis-.24f;
                return safe<2?0:Mathf.Min(1,Mathf.Sqrt(safe*safe-.76f*.76f)/6.66f);
            }
            WidthScale=Fit(vehicle?.min.x??-1);
            topScale=WidthScale;
            head=Upper*Pitch+Mathf.Clamp(height-Upper*Pitch-2.75f,0,.92f);
            if(kit==null || stage==null || Upper<2)return;

            // The higher arm reaches past short boosters. Bound every oriented
            // mesh box crossing the arm. The exchange head can travel 92 cm
            // up its kingpin. Swing clear within the first 78 cm of ascent.
            float near=-.58f;
            foreach(var part in stage.Installed)
            {
                Bounds b=kit.InFlight(part,stage.Installed).bounds;
                Vector3 c=part.position-stage.AxisOrigin+part.rotation*b.center;
                Vector3 x=part.rotation*V.right*b.extents.x;
                Vector3 y=part.rotation*V.up*b.extents.y;
                Vector3 z=part.rotation*V.forward*b.extents.z;
                float dy=Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y);
                if(c.y+dy<head-1.85f || c.y-dy>head+1.32f)continue;
                near=Mathf.Min(near,c.x-Mathf.Abs(x.x)-Mathf.Abs(y.x)-Mathf.Abs(z.x));
            }
            topScale=Fit(near);
        }

        public Mesh Build(Material paint)
        {
            paint.SetVector("_Rig",new Vector4(Axis,height,shadow,Floors*Pitch));
            paint.SetVector("_Arms",height==0?Arms(0,12):Arms(0,0));
            return ProbeHull.Build(launch:2,gantry:this);
        }

        internal static Vector4 Arms(float spool,float distance)
        {
            float release=Mathf.SmoothStep(0,.35f,spool/.84f);
            float lift=Mathf.SmoothStep(0,1,distance/8);
            float opening=Mathf.Lerp(release,1,lift);
            float low=Mathf.SmoothStep(0,Mathf.PI*.5f,opening*1.17f);
            float high=Mathf.SmoothStep(0,Mathf.PI*.5f,Mathf.Max(opening,distance/.78f));
            return new Vector4(Mathf.Cos(low),Mathf.Sin(low),Mathf.Cos(high),Mathf.Sin(high));
        }

        // Import each source once per batch. Do not retain CPU copies on
        // the composed mesh. The .blend and FBX agree on metres and paint.
        readonly struct Piece
        {
            readonly V[] positions,normals;
            readonly Color32[] pigment;
            readonly int[] triangles;
            public Piece(string id)
            {
                Mesh source=Resources.Load<Mesh>(id);
                if(!source || !source.isReadable)throw new System.InvalidOperationException("Missing gantry "+id);
                positions=source.vertices;normals=source.normals;
                pigment=source.colors32;triangles=source.triangles;
                if(positions.Length!=normals.Length || pigment.Length!=positions.Length)
                    throw new System.InvalidOperationException("Incomplete gantry "+id);
            }
            public int Points=>positions.Length;
            public int Indices=>triangles.Length;
            public void Place(V origin,int group,float xScale,List<V> p,List<V> n,List<Color32> c,List<int> t)
            {
                int start=p.Count;
                for(int i=0;i<positions.Length;i++)
                {
                    V v=positions[i],d=normals[i];
                    if(xScale!=1)
                    {
                        v.x*=xScale;
                        d.x/=xScale;
                        d.Normalize();
                    }
                    Color32 tint=pigment[i];
                    tint.a=(byte)(tint.a+group*8);
                    p.Add(origin+v);n.Add(d);c.Add(tint);
                }
                foreach(int i in triangles)t.Add(start+i);
            }
        }

        internal void Complete(Mesh table,List<V> points,List<Color> basePaint,List<int> triangles)
        {
            var yard=new Piece("PadYard");
            var tower=new Piece("PadStorey");
            var crown=new Piece("PadControl");
            var link=new Piece("PadArm");
            bool lower=WidthScale>0,upper=Upper>1 && topScale>0;
            int count=(lower?1:0)+(upper?1:0);
            int vertices=points.Count+yard.Points+tower.Points*Floors+crown.Points+link.Points*count;
            int indices=triangles.Count+yard.Indices+tower.Indices*Floors+crown.Indices+link.Indices*count;
            var normals=new List<V>(vertices);
            table.GetNormals(normals);
            points.Capacity=vertices;triangles.Capacity=indices;
            var paint=new List<Color32>(vertices);
            foreach(Color c in basePaint)
            {
                Color32 color=c.gamma;
                color.a=(byte)(c.a<.2f?1:c.g>.8f && c.r<.2f?6:c.a>.6f?2:0);
                paint.Add(color);
            }
            yard.Place(V.zero,1,1,points,normals,paint,triangles);
            for(int i=0;i<Floors;i++)
                tower.Place(new V(Tower,i*Pitch,0),2,1,points,normals,paint,triangles);
            crown.Place(new V(Tower,Floors*Pitch,0),2,1,points,normals,paint,triangles);
            if(lower)link.Place(new V(Axis,Pitch,0),3,WidthScale,points,normals,paint,triangles);
            if(upper)link.Place(new V(Axis,head,0),4,topScale,points,normals,paint,triangles);
            table.Clear(false);
            table.name="Венец • Старт А";
            if(vertices>65535)table.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            table.SetVertices(points);
            table.SetColors(paint);
            table.SetNormals(normals);
            table.SetTriangles(triangles,0);
        }
    }
}
