using System;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public SolarGeometry Sky { get; private set; }
        public SkyDirection Selena { get; private set; }
        public SkyDirection Phobris { get; private set; }
        public SolarSite Site { get; private set; }
        public SolarDay Day { get; private set; }
        public double SolarUs { get; private set; }
        public bool Mounted { get; set; }
        public int Tracking { get; set; }
        public int Show => sequence;
        SolarCalendar calendar;
        readonly float[] arc=new float[65];
        int arcTarget=-1;
        double3 station;
        bool custom;
        float yaw,pitch;
        int sequence=-1, sceneStep=-1;
        double showStart;
        static readonly string[] worlds={"elyria","vespera","titanor","kronos","nerea"};
        static readonly string[] shows={"Оборот","Сутки","Сезоны","Полюс","Миры","Луны"};

        public void Observer(double longitudeDeg,double latitudeDeg,int height=1,int tracking=1)
        {
            Surface(0,height);
            station=PlanetAtlas.Direction(longitudeDeg,latitudeDeg);
            custom=true;
            Tracking=tracking;
        }

        void ObserveSite(BodyState world)
        {
            double3 ray=custom ? station : AtlasGuide.Ray(region);
            double radius=world.Body.Radius+elyria.Atlas.Elevation(ray)+AtlasGuide.Clearances[tier];
            bool changed=!Site.Radial.Equals(math.normalize(ray)) || Site.Radius!=radius;
            Site=new SolarSite(ray,radius);
            Sky=new SolarGeometry(Site,world.Rotation,world.Relative,Catalogue[0].Radius);
            Selena=Site.Observe(world,Snapshot["selena"]);
            Phobris=Site.Observe(world,Snapshot["phobris"]);
            bool refresh=changed || !Day.Contains(Snapshot.Instant);
            if (refresh) Day=calendar.Day(Site,Snapshot.Instant);
            int target=Tracking<2 ? 1 : Tracking;
            if (refresh || target!=arcTarget)
            {
                arcTarget=target;
                var moon=Catalogue[Catalogue.Index(target==2 ? "selena" : "phobris")];
                for(int i=0;i<arc.Length;i++)
                {
                    var t=SimulationInstant.FromSeconds(Day.Start.Total+
                        (Day.End.Total-Day.Start.Total)*i/(arc.Length-1));
                    double altitude;
                    if (target==1) altitude=calendar.At(Site,t).Sun.Altitude;
                    else
                    {
                        var r=BodyRotation.At(world.Body,t).Axes;
                        var up=math.mul(r,Site.Radial);
                        var v=moon.Orbit.Evaluate(t).Position-up*Site.Radius;
                        altitude=new SkyDirection(v,moon.Radius,up,math.mul(r,Site.East)).Altitude;
                    }
                    arc[i]=(float)math.degrees(altitude);
                }
            }
        }

        void PlaceObserver(BodyState world)
        {
            var axes=world.Rotation.Axes;
            var up=math.mul(axes,Site.Radial);
            Eye.Global=world.Position+up*Site.Radius;
            var east=math.mul(axes,Site.East);
            var north=math.cross(up,east);
            var look=Tracking switch {1=>Sky.Sun,2=>Selena,_=>Phobris};
            double az=Tracking==0 ? math.radians((double)yaw) : look.Azimuth;
            double alt=Tracking==0 ? math.radians((double)pitch) :
                Math.Clamp(look.Altitude,-.09,1.42);
            double3 tangent=north*Math.Cos(az)+east*Math.Sin(az);
            transform.rotation=Quaternion.LookRotation(Float(tangent*Math.Cos(alt)+up*Math.Sin(alt)),Float(up));
            // Narrow field for small physical disks. No enlargement of the body.
            lens.fieldOfView=Tracking>=2 ? 15 : Tracking==1 ? 34 : 56;
            if(Tracking==1 && SolarZoom)
            {
                lens.fieldOfView=3.6f;
                transform.rotation=Quaternion.LookRotation(Float(math.normalize(Snapshot[0].Position-Eye.Global)),Float(north));
            }
        }

        public void GoToEvent(int which)
        {
            sequence=-1;
            tourStart=-1;
            var t=Snapshot.Instant;
            SimulationInstant? next=which switch
            {
                0=>calendar.Next(Site,t,true),
                1=>calendar.Next(Site,t,false),
                2=>Day.Noon,
                _=>calendar.Quarter(t,which-3)
            };
            if (!next.HasValue) { message="Нет события"; return; }
            message="";
            Clock.SetRate(0);
            Clock.Seek(next.Value);
        }

        public void BeginShow(int id)
        {
            tourStart=-1;
            sequence=id;
            sceneStep=-1;
            showStart=Time.realtimeSinceStartupAsDouble;
            AdvanceShow();
        }

        internal void WorldPreview(int step)
        {
            Focus(worlds[step]);
            // Choose an illuminated viewing angle, independent of the spin axis.
            var dir=math.normalize(-Catalogue[Selected].Orbit.Evaluate(default).Position);
            longitude=(float)math.degrees(Math.Atan2(dir.x,-dir.z))+32;
            latitude=(float)math.degrees(Math.Asin(dir.y));
        }

        internal void MoonPreview(int step)
        {
            var moon=Snapshot.System[Catalogue.Index(step==0?"selena":"phobris")];
            var homeBody=Catalogue[earth];
            var fixedRay=math.mul(math.transpose(BodyRotation.At(homeBody,default).Axes),
                math.normalize(moon.Orbit.Evaluate(default).Position));
            Observer(math.degrees(Math.Atan2(fixedRay.x,-fixedRay.z))-25,
                math.degrees(Math.Asin(fixedRay.y)),1,step+2);
        }

        internal SimulationInstant SeasonalNoon(int quarter)
        {
            var date=calendar.Quarter(default,quarter);
            var site=new SolarSite(station,Catalogue[earth].Radius);
            var day=calendar.Day(site,date);
            if (day.Noon.Total<date.Total+3000)
                day=calendar.Day(site,SimulationInstant.FromSeconds(day.End.Total+1));
            return day.Noon;
        }

        void AdvanceShow()
        {
            if (sequence<0) return;
            double elapsed=Time.realtimeSinceStartupAsDouble-showStart;
            double segment=sequence switch {0=>14,1=>43.2,2=>6,3=>6,4=>6,_=>10};
            int step=(int)(elapsed/segment);
            if (step==sceneStep) return;
            sceneStep=step;
            if (step>=(sequence switch {2=>4,3=>2,4=>5,5=>2,_=>1}))
            {
                sequence=-1;
                Clock.SetRate(0);
                return;
            }
            Clock.Seek(default);
            switch (sequence)
            {
                case 0:
                    Focus("elyria");
                    Clock.SetRate(10000);
                    break;
                case 1:
                    Observer(-96.02051,4.96582,2);
                    var site=new SolarSite(station,Catalogue[earth].Radius);
                    Clock.Seek(calendar.Day(site,default).Start);
                    Clock.SetRate(1000);
                    break;
                case 2:
                case 3:
                    Observer(-96,sequence==2 ? 49 : 78,1);
                    var noon=SeasonalNoon(sequence==2 ? step : step*2+1);
                    Clock.Seek(SimulationInstant.FromSeconds(noon.Total-3000));
                    Clock.SetRate(1000);
                    break;
                case 4:
                    WorldPreview(step);
                    Clock.SetRate(step==1 ? 1000000 : 10000);
                    break;
                case 5:
                    MoonPreview(step);
                    Clock.SetRate(1000);
                    break;
            }
        }
    }
}
