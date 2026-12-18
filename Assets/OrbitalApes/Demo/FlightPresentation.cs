using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using Timer=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal readonly FlightFeelSystem feel=new();
        internal readonly FeelSettings options=new();
        internal FlightShot shot;
        internal bool baseline;
        internal long shakeTicks,followTicks,smokeTicks,jetTicks;
        double previousFlight,frameDt,shotRange=1,aim,raise;
        Transform wash;
        Light ignition;
        Material gases,steam;
        EffectDetail plumeQuality,padQuality;

        public void CycleShot()
        {
            shot=(FlightShot)(((int)shot+1)%4);
            uiDirty=true;
        }

        void AdvanceFeel()
        {
            shakeTicks=followTicks=smokeTicks=jetTicks=0;
            if(!LaunchLab || baseline){Mix(default);return;}
            if(!CloseProbe || IsMap) Mix(default);
            var tick=Timer.GetTimestamp();
            var s=ContactFlight;
            var signals=FlightSignals.Read(s,Snapshot[earth].Rotation.Axes);
            frameDt=s.Elapsed>previousFlight?math.min(.1,Time.captureFramerate>0?Time.deltaTime:Time.unscaledDeltaTime):0;
            if(previousFlight<0 || previousFlight>s.Elapsed) feel.Prime(signals);
            previousFlight=s.Elapsed;
            feel.Sample(signals,frameDt,options);
            shakeTicks=Timer.GetTimestamp()-tick;
        }

        void FollowShot(ProbeFlight s,double3 axis,double3 up,ref double3 target,ref double range,ref double3 offset)
        {
            long tick=Timer.GetTimestamp();
            double blend=options.Reduced || frameDt<=0?1:1-math.exp(-frameDt/(.06+.29*options.Smoothness));
            double factor=shot switch{FlightShot.Close=>.59,FlightShot.Launch=>1.35,FlightShot.Orbit=>3.5,_=>1};
            shotRange+=blend*(factor-shotRange);
            double skirt=s.Stack==null?6.5:s.Stack.Passive?0:s.Stack.Height*.29;
            aim+=blend*((shot==FlightShot.Close && !s.Recovery.Detached?-skirt:0)-aim);
            raise+=blend*((shot==FlightShot.Launch?-.29:shot==FlightShot.Orbit?.37:0)-raise);
            range*=shotRange;
            // The close shot tracks the engine skirt, not the midpoint of the tank.
            target+=axis*aim;
            var dir=math.normalizesafe(math.normalize(offset)+up*raise);
            var shake=feel.Offset(options,dir,shot);
            offset=(dir+shake)*range;
            target+=shake*range*.37;
            if(frameDt<=0) Mix(default);
            else Mix(FlightMix.At(feel,options,s.Loads.Air.Density,range,
                    (float)math.dot(s.Local.Position-target,math.normalizesafe(math.cross(up,dir)))*2/(float)range));
            followTicks=Timer.GetTimestamp()-tick;
        }

        static Mesh Streams(bool smoke,EffectDetail quality)
        {
            int q=(int)quality;
            int n=smoke?1:14+10*q, m=smoke?1:18+14*q;
            int count=smoke?24*(1+q):q==0?2:3;
            var vertices=new Vector3[(n+1)*(m+1)*count];
            var uv=new Vector2[vertices.Length];
            var triangles=new int[n*m*6*count];
            int t=0,k=0;
            for(int j=0;j<count;j++)
            for(int y=0;y<=m;y++)
            for(int x=0;x<=n;x++,k++)
            {
                vertices[k]=smoke?new Vector3(Mathf.Repeat(j*.618034f,1),j*2.114f,0):new Vector3(j,0,0);
                uv[k]=smoke?new Vector2(2*x-1,2*y-1):new Vector2((float)x/n,(float)y/m);
                if(y==0 || x==0) continue;
                triangles[t++]=k-n-2;triangles[t++]=k-1;triangles[t++]=k;
                triangles[t++]=k-n-2;triangles[t++]=k;triangles[t++]=k-n-1;
            }
            return new Mesh{name=smoke?"Pad eddies":"Pressure shells",vertices=vertices,uv=uv,triangles=triangles,
                bounds=new Bounds(Vector3.zero,Vector3.one*112)};
        }

        void PrepareEffects()
        {
            previousFlight=-1;
            shotRange=1;aim=raise=0;
            shot=FlightShot.Follow;
            if(baseline)
            {
                jet=Model("Exhaust",WakeMesh(),new Material(Resources.Load<Shader>("Exhaust")));
                return;
            }
            gases=new Material(Resources.Load<Shader>("PressureJet"));
            steam=new Material(Resources.Load<Shader>("PadWash"));
            jet=Model("Exhaust",Streams(false,plumeQuality=options.Flame),gases);
            wash=Model("Wash",Streams(true,padQuality=options.Dust),steam);
            ignition=new GameObject("Nozzle light").AddComponent<Light>();
            ignition.transform.SetParent(jet,false);
            ignition.transform.localPosition=new Vector3(0,0,.62f);
            ignition.type=LightType.Point;
            ignition.shadows=LightShadows.None;
            ignition.range=12;
            ignition.color=new Color(1,.46f,.15f);
        }

        void PadEffects(ProbeFlight s,double3 site,double3 nozzle,float power)
        {
            long tick=Timer.GetTimestamp();
            void Refresh(Transform part,bool smoke,ref EffectDetail current,EffectDetail desired)
            {
                if(current==desired) return;
                var mesh=part.GetComponent<MeshFilter>();
                Destroy(mesh.sharedMesh);
                mesh.sharedMesh=Streams(smoke,current=desired);
            }
            Refresh(wash,true,ref padQuality,options.Dust);
            Refresh(jet,false,ref plumeQuality,options.Flame);
            var delta=nozzle-site;
            var normal=math.mul(Snapshot[earth].Rotation.Axes,s.Rack.c2);
            double distance=math.length(delta);
            double down=math.saturate(math.dot(normal,s.State.Attitude.c2));
            double gas=math.saturate(s.Loads.Air.Density);
            double strength=power*gas*(1-math.smoothstep(1,24,distance))*down*down;
            feel.Cloud+=(strength-feel.Cloud)*(1-math.exp(-frameDt/(strength>feel.Cloud?.12:.67)));
            if(feel.Cloud>.002 && distance<350)
            {
                wash.gameObject.SetActive(true);
                wash.localRotation=deck.localRotation;
                wash.localPosition=deck.localPosition;
                steam.SetVector("_Wash",new Vector4((float)feel.Cloud,(float)s.Elapsed,(int)padQuality,
                    (float)math.clamp(math.dot(s.Loads.Air.Wind,s.State.Attitude.c0),-5,5)));
            }
            smokeTicks=Timer.GetTimestamp()-tick;
            tick=Timer.GetTimestamp();
            float limit=distance<35 && down>.45?(float)math.max(.6,math.dot(delta,normal)/down):100;
            gases.SetVector("_Burn",new Vector4(power,(float)s.Elapsed,(float)(s.Loads.Air.Pressure/101325),limit));
            ignition.enabled=plumeQuality!=EffectDetail.Performance;
            ignition.intensity=power*(19+1.6f*Mathf.Sin(41*(float)s.Elapsed));
            jetTicks=Timer.GetTimestamp()-tick;
        }
    }
}
