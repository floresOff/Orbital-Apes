using System;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public enum LandingTest { Drop, Mountain, Seam, Rotation, Orbit, Entry, Bounce }

    public sealed partial class AurelisView
    {
        public TerrainColliders Ground {get;private set;}
        public bool GroundTrial=>Ground!=null;
        public ProbeFlight ContactFlight=>GroundTrial?probes[0].Physics:null;
        public LandingTest Landing {get;private set;}
        public double3 LandingSite {get;private set;}
        public float CameraPitch=.3f;
        double3 forward;
        int crossed;
        ChunkKey lastKey;
        static readonly string[] Experiments={"Свободное падение","Горный склон","Переход через стыки",
            "Вращение Элирии","Камера на орбите","Спуск из космоса","Стальная сфера"};

        void ReleaseContact()
        {
            if(!GroundTrial) return;
            Shader.SetGlobalVector("_ContactWS",Vector4.zero);
            Ground.Dispose();
            Ground=null;
            if(satellite) Destroy(satellite.gameObject);
            if(hardware) Destroy(hardware);
            if(hull) Destroy(hull);
            satellite=null;hardware=null;hull=null;
        }

        // Pick a reproducible daylight site on actual land. No change to the atlas.
        double3 FindLandingSite(LandingTest trial)
        {
            var planet=Snapshot[earth];
            var sun=math.mul(math.transpose(planet.Rotation.Axes),math.normalize(Snapshot[0].Position-planet.Position));
            var best=sun;
            double score=double.NegativeInfinity;
            for(int i=0;i<2400;i++)
            {
                var ray=PlanetAtlas.Direction(i*137.507764,trial==LandingTest.Rotation?0:(i%121)-60);
                double light=math.dot(sun,ray);
                if(light<.31 || Ground.Atlas.At(ray).Landmass==0) continue;
                double h=Ground.Atlas.Sample(ray,planet.Body.Radius,out var n);
                double angle=math.degrees(math.acos(math.clamp(math.dot(n,ray),0,1)));
                double merit=trial==LandingTest.Mountain?
                    h/1000-1.6*math.abs(angle-25)+math.dot(sun,n):
                    -angle+math.min(h,300)/600-math.abs(light-.63);
                if(trial==LandingTest.Drop) merit= -math.abs(angle-8)+h/2200+light;
                if(trial==LandingTest.Orbit) merit+=h/3700;
                if(trial==LandingTest.Seam && angle<1)
                {
                    var travel=math.normalize(math.cross(ray,new double3(0,1,0)));
                    double rough=0;
                    for(int j=0;j<=96;j+=2)
                    {
                        var dir=math.normalize(ray*(planet.Body.Radius+h)+travel*j);
                        rough=math.max(rough,math.distance(dir,Ground.SurfaceNormal(dir)));
                    }
                    merit+=50-90*rough;
                }
                if(merit>score){score=merit;best=ray;}
            }
            return best;
        }

        public void RunLanding(LandingTest test)
        {
            if((uint)test>=Experiments.Length) throw new ArgumentOutOfRangeException();
            StopRoute();
            ClosePopups();
            ReleaseProbes();
            Clock.SetRate(0);
            Clock.Seek(Snapshot.Instant);
            Experiment=Trial.Landing;
            Landing=test;
            flightNote=null;
            autoReference=MultiCheck=false;
            choice=crossed=0;
            reference=earth;
            Ground=new TerrainColliders(elyria.Atlas);
            LandingSite=FindLandingSite(test);
            lastKey=ChunkKey.Locate(LandingSite,TerrainColliders.Level,out _);
            var centre=Snapshot[earth];
            var up=LandingSite;
            forward=math.normalize(math.cross(up,math.abs(up.y)>.9?new double3(1,0,0):new double3(0,1,0)));
            var slope=Ground.SurfaceNormal(up);
            if(test==LandingTest.Mountain) forward=math.normalizesafe(slope-up*math.dot(slope,up),forward);
            double altitude=test switch {LandingTest.Drop=>1000,LandingTest.Entry=>160000,LandingTest.Bounce=>100,_=>0};
            double size=test==LandingTest.Entry?.67:test==LandingTest.Bounce?.55:1;
            double mass=test==LandingTest.Entry?270:test==LandingTest.Bounce?84:test==LandingTest.Drop?1850:420;
            double grip=test==LandingTest.Mountain?.33:test==LandingTest.Seam?.015:1.1;
            var speed=test==LandingTest.Entry?-2000*up:test==LandingTest.Seam?5*forward:double3.zero;
            var local=new Cartesian(up*(centre.Body.Radius+Ground.SurfaceHeight(up)+altitude+size),speed);
            var state=new ProbeState("OA-01",mass,Snapshot.Instant,local.ToUniverse(centre.FixedFrame),double3x3.identity,earth);
            var sim=new ProbeFlight(state,Snapshot,false,.02);
            sim.AttachSurface(Ground,size,new ContactMaterial(grip,test==LandingTest.Bounce?.68:test==LandingTest.Drop?.045:0));
            probes=new[]{new Track{Physics=sim,Position=state.Barycentric.Position,Caption=state.Id,Tint=Mint}};
            hardware=ProbeHull.Build(test);
            hull=new Material(Resources.Load<Shader>("ProbeHull"));
            satellite=Model("Landing • "+test,hardware,hull);
            routeRange=4100000;
            heading=0;tilt=25;
            CameraPitch=.35f;
            WatchProbe();
            Clock.SetRate(1);
        }

        void LandingPose()
        {
            var sim=ContactFlight;
            var rotation=Snapshot[earth].Rotation.Axes;
            var up=math.normalize(sim.Local.Position);
            var across=math.normalize(math.cross(up,forward));
            var along=math.cross(across,up);
            double a=ArcTilt;
            var side=across*math.cos(a)+along*math.sin(a);
            var camera=math.normalize(side+up*CameraPitch);
            double distance=10*Dolly;
            var offset=camera*distance;
            var eye=sim.Local.Position+offset;
            offset+=up*math.max(0,1.3-Ground.SurfaceDistance(eye));
            Eye.Global=probes[0].Position+math.mul(rotation,offset);
            transform.rotation=Quaternion.LookRotation(Float(-math.mul(rotation,offset)),Float(math.mul(rotation,up)));
            lens.nearClipPlane=(float)math.clamp(distance*.012,.065,4000);
        }

        void RenderLanding()
        {
            var sim=ContactFlight;
            var key=ChunkKey.Locate(sim.Local.Position,TerrainColliders.Level,out _);
            if(!lastKey.Equals(key)){lastKey=key;crossed++;}
            Shader.SetGlobalVector("_ContactWS",Vector4.zero);
            satellite.gameObject.SetActive(CloseProbe);
            if(!CloseProbe) return;
            var world=Snapshot[earth];
            var up=sim.Clearance<2?Ground.SurfaceNormal(sim.Local.Position):math.normalize(sim.Local.Position);
            var right=math.normalize(math.cross(up,forward));
            var axes=math.mul(world.Rotation.Axes,new double3x3(right,up,math.cross(right,up)));
            var position=probes[0].Position;
            satellite.localPosition=Quaternion.Inverse(transform.rotation)*Float(position-Eye.Global);
            satellite.localRotation=Quaternion.Inverse(transform.rotation)*Orient(axes);
            satellite.localScale=Vector3.one*(float)sim.FootRadius;
            var ws=transform.position+Float(position-Eye.Global);
            Shader.SetGlobalVector("_ContactWS",new Vector4(ws.x,ws.y,ws.z,(float)sim.FootRadius));
            Shader.SetGlobalVector("_ContactGridU",Vector4.zero);
            if(Landing==LandingTest.Seam)
            {
                var point=sim.Local.Position;
                var face=FacePatch.CubePoint(key.Face,0,0);
                double depth=math.dot(point,face);
                ChunkKey.Locate(point,key.Level,out var uv);
                Vector4 Gradient(double3 axis,double origin)
                {
                    var g=(axis-face*(math.dot(point,axis)/depth))*(key.Side*.5/depth);
                    var vec=Float(math.mul(world.Rotation.Axes,g));
                    return new Vector4(vec.x,vec.y,vec.z,(float)origin);
                }
                Shader.SetGlobalVector("_ContactGridU",Gradient(FacePatch.CubePoint(key.Face,1,0)-face,uv.x));
                Shader.SetGlobalVector("_ContactGridV",Gradient(FacePatch.CubePoint(key.Face,0,1)-face,uv.y));
            }
            var sun=new StellarLight(Snapshot,position);
            var light=Float(math.mul(math.transpose(axes),sun.Direction));
            hull.SetVector("_LightDir",new Vector4(light.x,light.y,light.z,(float)sun.Visibility));
        }

        void LandingPanel()
        {
            var sim=ContactFlight;
            var p=sim.Local.Position;
            var up=math.normalize(p);
            var normal=Ground.SurfaceNormal(p);
            double slope=math.degrees(math.acos(math.clamp(math.dot(up,normal),-1,1)));
            float y=CloseProbe?24:86;
            float bottom=Screen.height/UiScale-92;
            if(!ProbeFilm)
            {
                if(Chip(22,y+95,108,"Опыт  ›")){RunLanding((LandingTest)(((int)Landing+1)%7));return;}
                if(Chip(135,y+95,83,Clock.Paused?"Пуск":"Пауза")) Clock.Toggle();
                if(Chip(223,y+95,88,CloseProbe?"Карта":"Камера")){if(CloseProbe) CentreTrial();else WatchProbe();return;}
                if(Chip(316,y+95,80,"Выход")){EndTrial();return;}
                if(Chip(22,y+132,105,"Сохранить")) SaveFlight();
                if(Chip(132,y+132,105,"Загрузить")){LoadFlight();return;}
                if(Chip(242,y+132,74,"1×")) Clock.SetRate(1);
                if(Chip(321,y+132,75,"5×")) Clock.SetRate(5);
            }
            if(Event.current.type!=EventType.Repaint) return;
            Box(new Rect(22,y,383,82),Panel);
            Box(new Rect(22,y+10,4,62),Mint);
            Text(40,y+8,360,$"ЭЛИРИЯ    /    {(char)('A'+(int)Landing)}    /    {sim.Launch.Kilograms:F0} кг    /    {Clock.Rate}×",14,Ice,true);
            Text(40,y+38,358,Experiments[(int)Landing],23,White,true);
            string state=sim.Phase switch {ContactPhase.Resting=>"Опора",ContactPhase.Contact=>"Скольжение",
                ContactPhase.Impacted=>"Удар",ContactPhase.Approach=>"Сближение",_=>"Полёт"};
            double impulse=math.length(sim.LastImpact.Impulse);
            double gravity=Catalogue[earth].Mu/math.lengthsq(p);
            string note=Landing switch
            {
                LandingTest.Mountain=>$"Уклон {slope:F1}°     μ {sim.Material.Friction:F2}     {state}",
                LandingTest.Seam=>$"Смены участка   {crossed}     L{lastKey.Level}   {lastKey.X} / {lastKey.Y}",
                LandingTest.Rotation=>$"Инерциальная   {math.length(sim.State.Barycentric.Velocity):N1} м/с    ·    {sim.Elapsed:F1} с",
                LandingTest.Orbit=>$"Камера   {Dolly*.01:F2} км     ·     Опора   {sim.Phase}",
                LandingTest.Entry when impulse==0=>"Без сопротивления воздуха    ·    "+state,
                _=>impulse>0?$"Импульс   {impulse:N1} Н·с    ·    {state}":$"g   {gravity:F2} м/с²    ·    {state}"
            };
            Box(new Rect(22,bottom,680,72),Panel);
            Text(40,bottom+5,642,flightNote??note,16,Ice,true);
            Text(40,bottom+35,656,$"H   {sim.Clearance:N2} м      V   {math.length(sim.Local.Velocity):N2} м/с      V↑   {math.dot(up,sim.Local.Velocity):N2} м/с      Mesh   {Ground.FineCount}/{Ground.Count}",16,White,true);
            if(IsMap && ProjectProbe(sim.State.Barycentric.Position,out var pin,false)) Dot(pin,Mint,6);
            if(CloseProbe && Landing==LandingTest.Mountain)
            {
                var dir=Quaternion.Inverse(transform.rotation)*Float(math.mul(Snapshot[earth].Rotation.Axes,normal));
                var c=new Vector2(width*.5f,Screen.height/UiScale*.5f);
                Arrow(c,c+new Vector2(dir.x,-dir.y)*120,Mint);
            }
        }
    }
}
