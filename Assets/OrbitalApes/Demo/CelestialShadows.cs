using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public bool SpatialShadows=true;
        public bool ShowRings=true;
        public const float InnerRing=1.24f,OuterRing=2.30f;
        const float HalfDepth=.00002f;
        readonly Vector4[] blockers=new Vector4[14];
        static readonly int Blockers=Shader.PropertyToID("_Blocker"), Count=Shader.PropertyToID("_BlockerCount"),
            StarPosition=Shader.PropertyToID("_SolarVector"), Belt=Shader.PropertyToID("_RingBelt");
        Material ringIce;
        Mesh belt;
        Transform ring;
        int kronos;

        public bool SolarZoom { get; private set; }
        public bool NextEclipse(bool solar)
        {
            int moon=Selected,parent=Catalogue[moon].Parent;
            if(parent<=0 || solar && parent!=earth) return false;
            var solver=new EclipseEventSolver(Catalogue,solar?parent:moon,solar?moon:parent);
            var start=Snapshot.Instant;
            double span=Math.Min(Catalogue[parent].Orbit.Period*1.1,Catalogue[moon].Orbit.Period*100);
            foreach(var ev in solver.Search(start,SimulationInstant.FromSeconds(start.Total+(decimal)span)))
            {
                if(ev.Closest.Total<=start.Total) continue;
                var frame=CelestialEphemeris.EvaluateAll(Catalogue,ev.Closest);
                if(solar)
                {
                    if(!DiscAlignment.Axis(frame,parent,moon,out var point)) continue;
                    var site=new SolarSite(point,Catalogue[parent].Radius);
                    Observer(math.degrees(site.Longitude),math.degrees(site.Latitude),0,1);
                    SolarZoom=true;
                }
                else
                {
                    Focus(Catalogue[moon].Id);
                    var dir=math.normalize(frame[0].Position-frame[moon].Position);
                    longitude=(float)math.degrees(Math.Atan2(dir.x,-dir.z));
                    latitude=(float)math.degrees(Math.Asin(dir.y));
                }
                sequence=-1; tourStart=-1; mapDemo=-1;
                Clock.SetRate(0);
                Clock.Seek(ev.Closest);
                ClosePopups();
                return true;
            }
            tip="В интервале нет события";
            return false;
        }

        public Transform Ring=>ring;
        public MoonPhase Phase(int i)=>new(Snapshot,i,Eye.Global);

        internal void BindShadow(Material m,int receiver,double3x3 basis,double extent=1.1)
        {
            var body=Snapshot[receiver];
            double radius=body.Body.Radius;
            var sun=Snapshot[0].Position-body.Position;
            double distance=math.length(sun);
            var axis=sun/distance;
            var local=Float(math.mul(basis,sun/radius));
            m.SetVector(StarPosition,new Vector4(local.x,local.y,local.z,(float)(Catalogue[0].Radius/radius)));
            int count=0;
            if(SpatialShadows)
                for(int i=1;i<Catalogue.Count;i++)
                {
                    if(i==receiver) continue;
                    var v=Snapshot[i].Position-body.Position;
                    double z=math.dot(v,axis),r=Catalogue[i].Radius;
                    if(z< -extent*radius || z>=distance) continue;
                    // Conservative penumbra bound for the entire receiver, including air or rings.
                    double limit=extent*radius+r+math.length(v)*Catalogue[0].Radius/distance;
                    if(math.lengthsq(math.cross(v,axis))>limit*limit*1.001) continue;
                    var p=Float(math.mul(basis,v/radius));
                    blockers[count++]=new Vector4(p.x,p.y,p.z,(float)(r/radius));
                }
            m.SetInt(Count,count);
            if(count>0) m.SetVectorArray(Blockers,blockers);
        }

        void CreateRings()
        {
            kronos=Catalogue.Index("kronos");
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if(EclipseReview.Control=="noRings"){ShowRings=false;return;}
#endif
            ringIce=new Material(Resources.Load<Shader>("KronosRings"));
            const int segments=768;
            var vertices=new Vector3[segments*4];
            var triangles=new int[segments*24];
            for(int i=0;i<segments;i++)
            {
                float a=2*Mathf.PI*i/segments;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                for(int j=0;j<4;j++)
                {
                    int u=i*4+j,v=i*4+(j+1)%4;
                    int x=(u+4)%vertices.Length,y=(v+4)%vertices.Length;
                    vertices[u]=radial*(j==0||j==3?InnerRing:OuterRing)+Vector3.up*(j<2?HalfDepth:-HalfDepth);
                    int k=6*u;
                    triangles[k]=u; triangles[k+1]=x; triangles[k+2]=v;
                    triangles[k+3]=v; triangles[k+4]=x; triangles[k+5]=y;
                }
            }
            belt=new Mesh{name="Kronos equatorial sheet",vertices=vertices,triangles=triangles};
            belt.RecalculateBounds();
            belt.UploadMeshData(true);
            ring=Model("Kronos • ice",belt,ringIce);
            ring.SetParent(models[kronos],false);
        }

        void ProjectRings(Vector4 sun,Vector3 eye,Vector4 flux,double3x3 basis)
        {
            if(ring) ring.gameObject.SetActive(ShowRings);
            if(!ShowRings){paints[kronos].SetVector(Belt,Vector4.zero);return;}
            var band=new Vector4(InnerRing,OuterRing,HalfDepth,0);
            paints[kronos].SetVector(Belt,SpatialShadows?band:Vector4.zero);
            ringIce.SetVector(Belt,band);
            ringIce.SetVector(SunOS,sun);
            ringIce.SetVector("_EyeOS",eye);
            ringIce.SetVector("_StarFlux",flux);
            ringIce.SetFloat("_PlanetShadow",SpatialShadows?1:0);
            BindShadow(ringIce,kronos,basis,OuterRing);
        }
    }
}
