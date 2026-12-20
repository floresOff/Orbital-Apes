using OrbitalApes.Celestial;
using UnityEngine;
using Unity.Mathematics;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        readonly Transform[] rig=new Transform[9];
        public double RigUs {get;private set;}
        static Mesh Spray()
        {
            var m=new Mesh{name="C1 ejecta"};
            var v=new Vector3[144*3];
            var indices=new int[v.Length];
            for(int i=0;i<v.Length;i++)
            {
                v[i]=new Vector3(i%3-1,i%3==1?1:-1,i/3);
                indices[i]=i;
            }
            m.vertices=v;m.triangles=indices;
            m.bounds=new Bounds(default,Vector3.one*42);
            return m;
        }
        Transform collar;
        void RenderC1(ProbeFlight sim)
        {
            long start=Watch.GetTimestamp();
            if(!rig[0])
            {
                for(int i=0;i<rig.Length;i++)
                {
                    if(i==0)
                    {
                        rig[0]=flightKit==null?Model("OA-C1 / 0",ZaryaHardware.StockReturn(),new Material(stockKit.Paint)):
                            Model("Заря • возвращение",PodMesh(sim.Stack),new Material(flightKit.Paint));
                        returnMeshes[0]=rig[0].GetComponent<MeshRenderer>();
                        returnMeshes[0].sharedMaterial.SetVector("_Motor",Vector4.zero);
                        continue;
                    }
                    var mat=new Material(Resources.Load<Shader>(i==8?"ReturnSpray":i==7?"AirWake":"ProbeHull"));
                    rig[i]=Model("OA-C1 / "+i,i==8?Spray():i==7?WakeMesh():
                        ProbeHull.Build(launch:i<=4?4:5),mat);
                    if(i<7)returnMeshes[i]=rig[i].GetComponent<MeshRenderer>();
                }
            }
            var s=sim.Recovery;
            if(flightKit!=null && s.ImpactImpulse>0 && s.Water && !collar)
            {
                collar=Model("Поплавок C1",VehicleTooling.Collar(),returnMeshes[0].sharedMaterial);
                returnMeshes[7]=collar.GetComponent<MeshRenderer>();
                collar.SetParent(rig[0],false);
                collar.localPosition=Vector3.down*.18f;
            }
            var inv=Quaternion.Inverse(transform.rotation);
            var centre=inv*Float(Snapshot[earth].Position-Eye.Global+sim.Working.Position);
            var pose=inv*Orient(sim.State.Attitude);
            var sun=new StellarLight(Snapshot,sim.State.Barycentric.Position);
            var light=inv*Float(sun.Direction);
            var up=inv*Float(math.normalize(sim.Working.Position));
            var flow=sim.Loads;
            recoveryGlow=RecoveryLightWeight(Vector3.Dot(up,light),flow.Air.Altitude);
            var downstream=flow.Speed>.1?inv*Float(-flow.Relative/flow.Speed):pose*Vector3.forward;
            float age=(float)sim.Elapsed;
            for(int i=0;i<rig.Length;i++)
            {
                var item=rig[i];
                var mat=(i<7?returnMeshes[i]:item.GetComponent<MeshRenderer>()).sharedMaterial;
                item.localPosition=centre;
                item.localRotation=pose*Quaternion.Euler(90,0,0);
                bool show=true;
                if(i==0)
                    mat.SetFloat("_Heat",Mathf.Clamp01(((float)sim.AirState.Heat.Surface-675)/600)*.65f);
                else if(i<=4)
                {
                    var leg=i==1?s.A:i==2?s.B:i==3?s.C:s.D;
                    var tip=Float(ProbeFlight.Foot(i-1,leg.Compression));
                    var root=Vector3.Scale(tip,new Vector3(.56f,.56f,0))-Vector3.forward*.3f;
                    var link=tip-root;
                    item.localPosition+=pose*root;
                    item.localRotation=pose*Quaternion.FromToRotation(Vector3.up,link);
                    item.localScale=new Vector3(1,link.magnitude,1);
                    show=(sim.Stack==null || sim.Stack.Landing.Legacy) && !leg.Condition.Failed;
                }
                else if(i<=6)
                {
                    var chute=i==5?s.Drogue:s.Main;
                    show=chute.Active || chute.Fill>0;
                    float open=Mathf.Sqrt((float)chute.Fill);
                    float radius=(i==5?2.45f:10.7f)*(.035f+.965f*open);
                    if(chute.Stage==Fabric.Torn) radius*=.62f;
                    var axis=downstream+.035f*Mathf.Sin(age*2)*(pose*Vector3.right);
                    item.localPosition+=pose*Vector3.forward*.94f;
                    if(!chute.Active)item.localPosition+=axis*(1-open)*18;
                    item.localRotation=Quaternion.FromToRotation(Vector3.up,axis);
                    item.localScale=new Vector3(radius,(i==5?6:20)*Mathf.SmoothStep(0,1,(float)chute.Age*2),radius);
                }
                else
                {
                    float glow=Mathf.SmoothStep(0,1,(float)flow.Flux/180000);
                    float elapsed=(float)(s.Timer-s.ImpactTime);
                    bool strike=i==8 && s.ImpactImpulse>0 && elapsed<2.8f;
                    show=strike || glow>.001f && (i==7 || s.Shield<18 && s.Shield>0);
                    item.localRotation=Quaternion.FromToRotation(Vector3.forward,strike?up:downstream);
                    if(strike) item.localPosition-=up*(s.Water?.6f:1.2f);
                    mat.SetVector("_Flow",new Vector4(glow,strike?elapsed:age,(float)math.saturate(flow.Mach/10),
                        strike?s.Water?2:1:0));
                }
                if(i<=6)
                {
                    var l=i==0?Float(sun.Direction):Quaternion.Inverse(item.localRotation)*light;
                    mat.SetVector("_LightDir",new Vector4(l.x,l.y,l.z,(float)sun.Visibility));
                }
                item.gameObject.SetActive(show);
            }
            PlaceCabin(sim,returnMeshes[0].sharedMaterial);
            RigUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }
    }
}
