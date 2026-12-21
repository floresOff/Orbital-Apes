using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    // One bounded list shared by the hull, vegetation and the actual terrain.
    // Sky and distant planets never receive a local cone.
    public sealed partial class AurelisView
    {
        const int LampBudget=8;
        readonly Vector4[] emitters=new Vector4[LampBudget],shafts=new Vector4[LampBudget],colours=new Vector4[LampBudget];
        int lampCount;
        static readonly int NightKey=Shader.PropertyToID("_OAAfterdark"),NightUp=Shader.PropertyToID("_OAField"),
            BeamStart=Shader.PropertyToID("_OABeamStart"),BeamAxis=Shader.PropertyToID("_OABeamAxis"),
            BeamTint=Shader.PropertyToID("_OABeamTint"),Beams=Shader.PropertyToID("_OABeamCount"),
            TouchLight=Shader.PropertyToID("_OATouch");
        static readonly int VistaSegment=Shader.PropertyToID("_OAObserver");

        public int VisibleLamps=>lampCount;
        public float NightAdaptation {get;private set;}
        public bool LandingBeam {get;private set;}

        static Vector4 Four(Vector3 v,float w)=>new(v.x,v.y,v.z,w);
        static void ClearFlightLights()
        {
            Shader.SetGlobalFloat(Beams,0);
            Shader.SetGlobalVector(NightKey,Vector4.zero);
            Shader.SetGlobalVector(TouchLight,Vector4.zero);
            Shader.SetGlobalVector(VistaSegment,Vector4.zero);
            Shader.SetGlobalVector(FootShade,Vector4.zero);
        }

        // Stabilised landing optics, rated for the last few hundred metres.
        public static float ApproachStrength(double metres,float night)
            =>night*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(185,380,(float)metres)));

        void EmitBeam(Vector3 source,Vector3 direction,Vector3 tint,float reach,float halfAngle)
        {
            if(lampCount>=LampBudget || direction.sqrMagnitude<.1f || tint.sqrMagnitude<1e-6f)return;
            emitters[lampCount]=Four(source,1/(reach*reach));
            shafts[lampCount]=Four(direction.normalized,Mathf.Cos(halfAngle*Mathf.Deg2Rad));
            colours[lampCount++]=Four(tint,Mathf.Cos(halfAngle*.49f*Mathf.Deg2Rad));
        }

        void MoonKey(double3 normal,out Vector3 direction,out float energy)
        {
            var key=normal;
            double power=0;
            void Consider(int id)
            {
                var body=Snapshot[id];
                var rel=body.Position-Eye.Global;
                double ratio=body.Body.Radius/math.length(rel);
                var axis=math.normalize(rel);
                double incidence=math.dot(normal,axis);
                if(incidence<=0)return;
                double phase=math.saturate(.5-.5*math.dot(axis,math.normalize(Snapshot[0].Position-body.Position)));
                double f=ratio*ratio*phase*math.smoothstep(0,.17,incidence);
                if(f>power){power=f;key=axis;}
            }
            Consider(Catalogue.Index("selena"));
            Consider(Catalogue.Index("phobris"));
            energy=(float)math.saturate(power*36000);
            direction=Float(key);
        }

        // The same observer segment can serve the astronaut camera. Vector in
        // camera-relative Unity world axes. Never edit the deterministic biome.
        void ScreenNearPlants(Camera camera,ProbeFlight ship)
        {
            if(!ship.Recovery.Detached || !rig[0] || !rig[0].gameObject.activeInHierarchy)return;
            var target=rig[0].position+rig[0].up*.40f;
            float radius=1.46f;
            if(InspectClose && closeModule?.Part is { } p)
            {
                target=rig[0].TransformPoint(p.position-PartOrigin);
                radius=p.kind==ModuleKind.Cabin?1.46f:.87f;
            }
            Vector3 line=target-camera.transform.position;
            if(line.sqrMagnitude<=65*65)
                Shader.SetGlobalVector(VistaSegment,Four(line,radius));
        }

        void FlightLights(Camera camera)
        {
            ClearFlightLights();
            if(camera!=lens)return;
            lampCount=0;
            NightAdaptation=0;
            LandingBeam=false;
            if(!LaunchLab || !CloseProbe || IsMap || !nearAtlas || WatchingSection || Snapshot==null)return;
            var ship=ContactFlight;
            var world=Snapshot[earth];
            var eye=Eye.Global-world.Position;
            var radial=math.normalize(eye);
            var up=Float(radial);
            double distance=math.length(eye)-world.Body.Radius;
            float elevation=(float)math.dot(radial,math.normalize(Snapshot[0].Position-Eye.Global));
            float dark=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.15f,-.015f,elevation));
            NightAdaptation=dark*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(13000,26000,(float)distance)));
            Vector3 key=up;
            float reflection=0;
            if(NightAdaptation>0)MoonKey(radial,out key,out reflection);
            Shader.SetGlobalVector(NightKey,Four(key,NightAdaptation));
            Shader.SetGlobalVector(NightUp,Four(up,reflection));
            if(ship.Wrecked)return;

            if(ship.Recovery.Detached && rig[0] && rig[0].gameObject.activeInHierarchy)
            {
                ScreenNearPlants(camera,ship);
                var centre=rig[0].position-camera.transform.position;
                float low=1-Mathf.InverseLerp(.2f,3.8f,(float)ship.Clearance);
                Shader.SetGlobalVector(TouchLight,Four(centre,low));
                float a=ApproachStrength(ship.Clearance,NightAdaptation);
                if(a>.001f)
                {
                    // Long throw and a warm, wide landing pool on the same downward axis.
                    LandingBeam=true;
                    EmitBeam(centre+up*.62f,-up,new Vector3(4.15f,4.35f,4.51f)*a,370,23);
                    EmitBeam(centre+up*1.02f,-up,new Vector3(3.29f,2.52f,1.66f)*a,29,76);
                }
            }
            PilotLight(camera);
            AppendFloodlights(camera);
            if(lampCount==0)return;
            Shader.SetGlobalVectorArray(BeamStart,emitters);
            Shader.SetGlobalVectorArray(BeamAxis,shafts);
            Shader.SetGlobalVectorArray(BeamTint,colours);
            Shader.SetGlobalFloat(Beams,lampCount);
        }

        partial void AppendFloodlights(Camera camera);
    }
}
