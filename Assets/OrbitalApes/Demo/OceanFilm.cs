#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class SurfaceReview
    {
        const int Cadence=24;
        static Viewpoint DirectionPoint(double3 worldNormal,double agl,double bearing,double tilt)
        {
            double2 uv=PlanetAtlas.UV(worldNormal);
            return new Viewpoint("Elyria",90-uv.y*180,uv.x*360-180,agl,bearing,tilt);
        }
        static double Bearing(double3 up,double3 dir)
        {
            var north=Tangent(up,new double3(0,1,0));
            return math.degrees(math.atan2(math.dot(dir,math.cross(up,north)),math.dot(dir,north)));
        }
        IEnumerator OceanMovie()
        {
            File.WriteAllText("settled.csv","name,chunks,pending,extra_s\n");
            const double dt=1d/Cadence;
            view.ShotPose=null;
            view.Explore();
            view.DrivingSurvey=true;
            var rig=view.Navigator;
            var beach=sites[4];
            var sea=math.normalize(beach*R+bearings[4]*5200);
            var ridge=sites[0];
            var overBay=DirectionPoint(sea,150,Bearing(sea,-bearings[4]),17);
            var saved=DirectionPoint(ridge,52000,Bearing(ridge,bearings[0]),80);
            // Exercise the runtime bookmark codec without overwriting user points.
            var book=new AurelisView.Book();
            book.items.Add(saved);
            string json=JsonUtility.ToJson(book);
            rig.Go(DirectionPoint(ridge,3400000,0,89));
            for(int i=0;i<200;i++) yield return null;
            using var track=new StreamWriter("track.csv");
            track.WriteLine("frame,lat,lon,agl,heading,tilt,mode,speed,limited");
            int frame=0;
            // Continuous command replay. Same rig, input integrator, planet and clock as F6.
            for(;frame<96*Cadence;frame++)
            {
                double t=frame*dt;
                switch(frame)
                {
                    case 0: rig.Fly(DirectionPoint(ridge,197000,0,88),12);break;
                    case 12*Cadence: rig.Fly(overBay,14);break;
                    case 26*Cadence: rig.SetMode(ExploreMode.Flight);break;
                    case 33*Cadence: rig.Fly(DirectionPoint(beach,46,Bearing(beach,bearings[4])+60,24),8);break;
                    case 41*Cadence: rig.Fly(DirectionPoint(ridge,780,Bearing(ridge,bearings[0])+118,24),12);break;
                    case 53*Cadence: rig.SetMode(ExploreMode.Surface);break;
                    case 61*Cadence: rig.Fly(saved,7);break;
                    case 68*Cadence: rig.Fly(DirectionPoint(ridge,3400000,0,89),7);break;
                    case 75*Cadence: rig.Fly(DirectionPoint(-ridge,3400000,180,89),10);break;
                    case 85*Cadence: rig.Fly(AurelisView.Book.Parse(json).items[0],11);break;
                }
                double3 keys=default;
                double2 look=default;
                if(t>=26 && t<33)
                {
                    keys.z=1;
                    look.x=.24*math.sin(math.PI*(t-26)/7);
                }
                if(t>=53 && t<61)
                {
                    keys.x=.85;keys.z=.45;
                    if(t>57) keys.y=.65;
                    look.x=-.26*math.sin(math.PI*(t-53)/8);
                }
                rig.Step(dt,keys,look,default,0);
                view.Clock.Seek(SimulationInstant.FromSeconds((decimal)t));
                yield return null;
                yield return end;
                var point=rig.Point("");
                track.WriteLine($"{frame},{point.lat:R},{point.lon:R},{point.agl:R},{point.bearing:R},{point.tilt:R},{rig.Mode},{rig.Speed:R},{rig.Limited}");
                Capture("f"+frame.ToString("D5"));
            }
            track.Flush();
            view.Clock.Seek(default);
            view.Focus("elyria");
            view.ShotPose=Pose;
            Glacier();
            int[] lengths={20,12,12,12,12,12,12};
            string[] light={"Direct","Sky","Local bounce","Bounce + AO","High"};
            int[] flags={202,138,194,66,0};
            double sunset=0;
            for(int s=0;s<43200;s+=30)
            {
                var sky=CelestialEphemeris.EvaluateAll(view.Catalogue,new SimulationInstant(s));
                var w=sky["elyria"];
                var L=math.mul(math.transpose(w.Rotation.Axes),math.normalize(sky[0].Position-w.Position));
                if(math.dot(sites[3],L)<0)
                {
                    sunset=s;
                    bearings[3]=Tangent(sites[3],L);
                    break;
                }
            }
            for(int part=0;part<lengths.Length;part++)
            {
                int count=lengths[part]*Cadence;
                for(int j=0;j<count;j++)
                {
                    double u=j/(count-1d),s=math.smoothstep(0,1,u);
                    int cut=0;
                    legend=null;
                    switch(part)
                    {
                        case 0:
                            Frame(2,32,28);
                            cut=flags[j/(4*Cadence)];
                            legend=light[j/(4*Cadence)];
                            break;
                        case 1:
                            Frame(2,32,28);
                            cut=u<.333?32:u<.667?8:0;
                            legend=u<.333?"Wide shadow footprint":u<.667?"Local shadows":"Local shadows + bounce";
                            break;
                        case 2:
                            Frame(4,4+50*(1-s),17);
                            yaw=1.5*s;
                            break;
                        case 3:
                            Frame(2,4+10*s,33);
                            yaw=.8*s-.35;
                            if(j<6*Cadence)
                            {
                                Frame(2,32,28);
                                cut=j<3*Cadence?256:512;
                                legend=cut==256?"Emitter: basalt":"Emitter: snow";
                            }
                            break;
                        case 4:
                            Frame(3,12+100*(1-s),18);
                            yaw=s-2;
                            break;
                        case 5:
                            Frame(3,250,6);
                            break;
                        default:
                            Frame(0,3200*math.pow(1700,s),35+54*math.smoothstep(0,.52,s));
                            break;
                    }
                    view.WideReview=cut==32;
                    Cuts(cut);
                    view.Clock.Seek(SimulationInstant.FromSeconds((decimal)(part==5?sunset-1700+1900*u:part>=2 && part<=4?j*dt:0)));
                    if(j==0)
                        yield return Still("Chapter"+part,150);
                    yield return null;
                    yield return end;
                    Capture("f"+(frame++).ToString("D5"));
                }
            }
            Cuts(0);
        }
    }
}
#endif
