using System;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public enum AirTrial { Fall, Shapes, Glider, Wind, Entry, Shields, Rotation }

    public sealed partial class AurelisView
    {
        public AirTrial AirCase {get;private set;}
        public bool AirLab=>articles!=null;
        public ProbeFlight AirProbe(int index)=>probes[index].Physics;
        internal bool ProfilePage,DisableWake;
        Transform[] articles,plumes;
        Mesh wake;
        static readonly string[] AirTitles={"Свободное падение","Сопротивление формы","Планер без тяги",
            "Боковой снос","Вход в атмосферу","Тепловая инерция","Вращение атмосферы"};
        static int AirCount(AirTrial t)=>t switch { AirTrial.Shapes=>3,AirTrial.Glider or AirTrial.Entry=>1,_=>2 };

        void ReleaseAir()
        {
            if(!AirLab) return;
            foreach(var a in articles) if(a)
            {
                Destroy(a.GetComponent<MeshFilter>().sharedMesh);
                Destroy(a.GetComponent<MeshRenderer>().sharedMaterial);
                Destroy(a.gameObject);
            }
            foreach(var a in plumes) if(a)
            {
                Destroy(a.GetComponent<MeshRenderer>().sharedMaterial);
                Destroy(a.gameObject);
            }
            Destroy(wake);
            articles=plumes=null;
            ProfilePage=false;
        }

        public void RunAir(AirTrial test)=>RunAir(test,0);

        internal void RunAir(AirTrial test,int fleet)
        {
            if((uint)test>=AirTitles.Length) throw new ArgumentOutOfRangeException();
            StopRoute();
            ClosePopups();
            ReleaseProbes();
            Clock.SetRate(0);
            Clock.Seek(Snapshot.Instant);
            Experiment=Trial.Landing;
            AirCase=test;
            flightNote=null;
            autoReference=MultiCheck=false;
            choice=chartSize=0;
            reference=earth;
            Ground=new TerrainColliders(elyria.Atlas);
            var centre=Snapshot[earth];
            var place=Preset(test==AirTrial.Glider?4:3);
            var up=LandingSite=test==AirTrial.Glider || test==AirTrial.Wind
                ?PlanetAtlas.Direction(place.lon,place.lat):FindLandingSite(LandingTest.Rotation);
            forward=math.normalize(math.cross(up,new double3(0,1,0)));
            int count=fleet>0?fleet:AirCount(test);
            articles=new Transform[count];
            plumes=new Transform[count];
            probes=new Track[count];
            wake=WakeMesh();
            for(int i=0;i<count;i++)
            {
                bool control=i==0;
                var shape=AirShape.Capsule;
                var material=Skin.Metal;
                double kg=640,area=Math.PI,height=5300,down=2,along=0,inertia=480;
                bool wind=false,enabled=true;
                string label=control?"Без сил воздуха":"С воздухом";
                switch(test)
                {
                    case AirTrial.Fall: enabled=!control;break;
                    case AirTrial.Shapes:
                        shape=i==0?AirShape.Sphere:i==1?AirShape.Cone:AirShape.Capsule;
                        label=i==0?"Сфера":i==1?"Конус":"Капсула";
                        down=185;height=7400;
                        break;
                    case AirTrial.Glider:
                        label="Планер";shape=AirShape.Wing;
                        kg=350;area=11;inertia=340;along=45;height=410;
                        break;
                    case AirTrial.Wind:
                        label=control?"Штиль":"Ветер";
                        wind=!control;kg=52;height=645;shape=AirShape.Sphere;
                        break;
                    case AirTrial.Entry:
                        label="Спуск";height=106000;down=1400;along=3230;
                        kg=1520;inertia=1080;wind=true;
                        break;
                    case AirTrial.Shields:
                        label=control?"Металл":"Теплозащита";
                        material=control?Skin.Metal:Skin.Shield;
                        height=64000;along=2870;down=1050;kg=1520;inertia=1080;
                        break;
                    case AirTrial.Rotation:
                        label=control?"На грунте":"В полёте";
                        height=control?.01:1200;down=0;along=control?0:170;
                        break;
                }
                if(fleet>0)
                {
                    if(test==AirTrial.Fall){enabled=true;wind=true;down=170;}
                    if(test==AirTrial.Wind){height=125;down=0;wind=true;}
                    if(test==AirTrial.Shields){height=39000;along=2980;down=920;}
                }
                bool wing=shape==AirShape.Wing;
                var model=new Airframe(shape,area,.55,inertia,material,wind,enabled,
                    stallEpoch:wing?Snapshot.Instant:null);
                var pos=up*(centre.Body.Radius+Ground.SurfaceHeight(up)+height+1)+forward*((i-.5*(count-1))*4);
                if(fleet>0)
                    pos=up*(centre.Body.Radius+Ground.SurfaceHeight(up)+height+1)+
                        forward*(4*(i%10))+math.cross(up,forward)*(5*(i/10));
                var vel=along*forward-down*up;
                var nose=math.normalizesafe(vel,forward);
                var right=math.normalize(math.cross(math.abs(math.dot(nose,up))<.95?up:forward,nose));
                var top=math.cross(nose,right);
                double pitch=wing?model.Trim:0;
                var axes=new double3x3(right,top*math.cos(pitch)-nose*math.sin(pitch),
                    nose*math.cos(pitch)+top*math.sin(pitch));
                var state=new ProbeState("AIR-"+i,kg,Snapshot.Instant,new Cartesian(pos,vel).ToUniverse(centre.FixedFrame),
                    math.mul(centre.Rotation.Axes,axes),earth);
                var sim=new ProbeFlight(state,Snapshot,false,.02);
                sim.AttachAir(model);
                sim.AttachSurface(Ground,1,new ContactMaterial(.78,.02));
                probes[i]=new Track{Physics=sim,Position=state.Barycentric.Position,Caption=label,
                    Tint=i==0?Mint:i==1?new Color(1,.74f,.38f):White};
                var mesh=ProbeHull.Build(shape==AirShape.Sphere?LandingTest.Bounce:LandingTest.Drop,wing,shape==AirShape.Cone);
                articles[i]=Model(label,mesh,new Material(Resources.Load<Shader>("ProbeHull")));
                plumes[i]=Model("Hot flow",wake,new Material(Resources.Load<Shader>("AirWake")));
            }
            if(fleet==0 && (test==AirTrial.Fall || test==AirTrial.Wind || test==AirTrial.Shapes)) choice=1;
            routeRange=4100000;
            heading=0;tilt=25;
            WatchProbe();
            CameraPitch=.23f;
            if(test==AirTrial.Glider) ArcTilt=-1.05f;
            Clock.SetRate(1);
        }

        void AirPose()
        {
            var sim=probes[choice].Physics;
            var up=math.normalize(sim.Local.Position);
            var across=math.normalize(math.cross(up,forward));
            var side=across*math.cos(ArcTilt)+math.cross(across,up)*math.sin(ArcTilt);
            var distance=Dolly*(AirCase==AirTrial.Glider?15:AirCase==AirTrial.Shapes?16:9);
            var offset=math.normalize(side+up*CameraPitch)*distance;
            var target=sim.Local.Position;
            if(AirCase==AirTrial.Shields && probes.Length==2)
            {
                target=(AirProbe(0).Local.Position+AirProbe(1).Local.Position)*.5;
                offset*=1.32;
            }
            offset+=up*math.max(0,1.3-Ground.SurfaceDistance(target+offset));
            SurveyPose(target+offset,-offset,up,46,distance);
        }

        void RenderAir()
        {
            for(int i=0;i<articles.Length;i++)
            {
                var a=articles[i];
                var tail=plumes[i];
                a.gameObject.SetActive(CloseProbe);
                tail.gameObject.SetActive(false);
                if(!CloseProbe) continue;
                var p=probes[i];
                var sim=p.Physics;
                var f=sim.Loads;
                var inv=Quaternion.Inverse(transform.rotation);
                a.localPosition=inv*Float(p.Position-Eye.Global);
                var shape=sim.Aircraft.Shape;
                var pose=Orient(sim.State.Attitude)*Quaternion.Euler(shape==AirShape.Wing?0:shape==AirShape.Cone?90:-90,0,0);
                a.localRotation=inv*pose;
                var sun=new StellarLight(Snapshot,p.Position);
                var l=Quaternion.Inverse(pose)*Float(sun.Direction);
                var paint=a.GetComponent<MeshRenderer>().sharedMaterial;
                paint.SetVector("_LightDir",new Vector4(l.x,l.y,l.z,(float)sun.Visibility));
                paint.SetFloat("_Heat",DisableWake?0:Mathf.Clamp(((float)sim.AirState.Heat.Surface-630)/620,0,2));
                float glow=Mathf.SmoothStep(0,1,(float)f.Flux/260000);
                if(glow<.002f || DisableWake) continue;
                tail.gameObject.SetActive(true);
                tail.localPosition=a.localPosition;
                tail.localRotation=inv*Quaternion.LookRotation(Float(-f.Relative),Float(sim.Working.Position));
                tail.GetComponent<MeshRenderer>().sharedMaterial.SetVector("_Flow",
                    new Vector4(glow,(float)sim.Elapsed,(float)math.saturate(f.Mach/12),0));
            }
        }

        // Axis +Z points downstream. uv.y is normalised travel along the wake.
        static Mesh WakeMesh()
        {
            const int n=48;
            var v=new Vector3[(n+1)*3];
            var uv=new Vector2[v.Length];
            var ix=new int[n*12];
            for(int j=0;j<=n;j++)
            for(int k=0;k<3;k++)
            {
                float a=2*Mathf.PI*j/n,r=k==0?.04f:k==1?1.19f:2.9f;
                int t=j*3+k;
                v[t]=new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),k==0?-1.12f:k==1?-.61f:12);
                uv[t]=new Vector2((float)j/n,k==0?0:k==1?.09f:1);
                if(k==2 || j==n) continue;
                int b=(j*2+k)*6;
                ix[b]=t;ix[b+1]=t+3;ix[b+2]=t+1;
                ix[b+3]=t+3;ix[b+4]=t+4;ix[b+5]=t+1;
            }
            var m=new Mesh{name="Shock envelope"};
            m.vertices=v;m.uv=uv;m.triangles=ix;
            m.UploadMeshData(true);
            return m;
        }
    }
}
