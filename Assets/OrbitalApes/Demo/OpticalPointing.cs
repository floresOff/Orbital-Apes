using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        int opticId,opticalZoom,aimTarget=-1;
        double azimuth,altitude;
        bool dirtyOptics,shutter,requestSpectrum,shutterSpectrum;
        public bool MeasuringSpectrum=>requestSpectrum && Payload?.Spectrometer(opticId)!=null;
        string ExposureWarning(bool spectral)=>spectral?Payload.SpectrumBlock(opticId):Payload.ExposureBlock(opticId);

        void ToggleSpectrum()
        {
            if(shutter || !FinderActive || Payload.Spectrometer(opticId)==null)return;
            requestSpectrum=!requestSpectrum;
            opticNote=null;
            uiDirty=true;
        }
        string opticNote;
        LensPose boresight,requestedPose;
        bool stopReached;
        public int InstrumentId=>opticId;
        public int ZoomStop=>opticalZoom;
        public int TrackingBody=>aimTarget;
        public LensPose Sight=>boresight;
        public ScienceReading LastFrame {get;private set;}
        bool FinderActive=>scienceOpen && labPage==LabPage.Finder && !atLaboratory && opticId>0;
        VehiclePart SelectedLens=>Payload?.Bus.Find(opticId);

        public bool OpenOptics(int part,bool measure=false)
        {
            if(!LaunchLab || Payload==null || Payload.Broken || overlay || stageDesk ||
                Payload.Bus.Find(part) is not { } p || Payload.Bus.Enclosed(part) || !OpticalTrain.Fits(p.kind))return false;
            if(p.kind==K.Reflector && Payload.Bus.Bay(part) is not {Working:true,Moving:false})return false;
            if(!CloseProbe || IsMap)WatchProbe();
            SuspendPartCards();
            OpenScience(false);
            instrument=p.kind;
            requestSpectrum=measure && Payload.Spectrometer(part)!=null;
            if(opticId!=part)
            {
                opticId=part;
                aimTarget=-1;
                opticalZoom=0;
                var site=Payload.Site;
                var ray=p.kind==K.PanCamera?V.right:V.up;
                if(p.kind==K.Reflector)ray=Quaternion.AngleAxis((float)OpticalBay.ParkTilt,V.back)*ray;
                var start=new LensPose(site,default,0,0,direction:RayInSpace(site,p.rotation*ray));
                azimuth=start.Bearing;
                altitude=start.Elevation;
                LastFrame=null;
            }
            opticNote=null;
            shutter=false;
            dirtyOptics=true;
            ChangeSciencePage(LabPage.Finder);
            PrepareReadout();
            return true;
        }

        int NextLens()
        {
            if(Payload==null || Payload.Broken)return 0;
            var parts=Payload.Bus.Parts;
            int current=0;
            while(current<parts.Count && parts[current].id!=opticId)current++;
            if(current==parts.Count)return 0;
            for(int offset=1;offset<parts.Count;offset++)
            {
                var part=parts[(current+offset)%parts.Count];
                if(!OpticalTrain.Fits(part.kind) || Payload.Bus.Enclosed(part.id))continue;
                if(part.kind==K.Reflector && Payload.Bus.Bay(part.id) is not {Working:true,Moving:false})continue;
                return part.id;
            }
            return 0;
        }

        void CycleLens()
        {
            if(shutter)return;
            int next=NextLens();
            var target=aimTarget;
            var before=boresight;
            if(next==0 || !OpenOptics(next))return;
            preferredLens=next;
            if(target>=0)AimAt(target);
            else SetPointing(before.Bearing,before.Elevation,0);
            uiDirty=true;
        }

        public void SetPointing(double bearing,double elevation,int step,int target=-1)
        {
            if(!FinderActive || !double.IsFinite(bearing) || !double.IsFinite(elevation) ||
                target < -1 || target>=Catalogue.Count)return;
            azimuth=(bearing%360+360)%360;
            altitude=math.clamp(elevation,-90,90);
            opticalZoom=math.clamp(step,0,OpticalTrain.Stops);
            aimTarget=target;
            dirtyOptics=true;
            opticNote=null;
        }

        public bool TakePhoto()
        {
            if(!FinderActive || shutter || overlay || SelectedLens==null)return false;
            shutterSpectrum=MeasuringSpectrum;
            opticNote=ExposureWarning(shutterSpectrum);
            if(opticNote!=null)return false;
            shutter=true;
            return true;
        }

        static double3 RayInSpace(in ScienceSite site,V local)=>
            math.mul(site.Attitude,new double3(local.x,-local.z,local.y));

        // Convert relative to the accepted stack centre, before projecting into
        // float render space. A free camera or an origin shift cannot aim a lens.
        LensPose SightLine(VehiclePart p,out Quaternion aim,out LensPose wanted,out bool limit)
        {
            var site=Payload.Site;
            var stage=ContactFlight.Stack;
            V mount=p.position-stage.AxisOrigin-V.up*(float)ContactFlight.Motor.Mass.Centre;
            var entry=Float(OpticalTrain.For(p.kind).Pupil);
            bool carriage=p.kind==K.Reflector;
            var pivot=mount+p.rotation*(carriage?V.right*(float)OpticalBay.Stroke:entry);
            var offset=RayInSpace(site,pivot);
            wanted=new LensPose(site,offset,azimuth,altitude,aimTarget);
            aim=Quaternion.identity;
            limit=false;
            if(p.kind==K.Observatory)
            {
                var axis=RayInSpace(site,p.rotation*V.up);
                return new LensPose(site,offset,azimuth,altitude,direction:axis);
            }
            if(!carriage)return wanted;
            var f=math.mul(math.transpose(site.Attitude),wanted.Forward);
            var local=Quaternion.Inverse(p.rotation)*new V((float)f.x,(float)f.z,(float)-f.y);
            float yaw=Mathf.Atan2(-local.z,local.x)*Mathf.Rad2Deg;
            float tilt=V.Angle(V.up,local);
            limit=tilt>120.001f;
            aim=Quaternion.AngleAxis(yaw,V.up)*Quaternion.AngleAxis(Mathf.Min(tilt,120),V.back);
            var direction=math.normalize(RayInSpace(site,p.rotation*(aim*V.up)));
            return new LensPose(site,offset+entry.y*direction,azimuth,altitude,direction:direction);
        }

        // O5 is a fixed optical tube. Send a demand to the flight controller,
        // never rotate the craft or its image just to centre a selected body.
        bool SlewTelescope()
        {
            var s=ContactFlight;
            if(!FinderActive || SelectedLens is not {kind:K.Observatory} p ||
                !s.Motor.Released || s.Motor.Phase!=LaunchPhase.Hand ||
                s.Mode!=PhysicsMode.Active || s.Stack==null || s.Recovery.Phase!=ReturnPhase.None)return false;
            var pose=SightLine(p,out _,out var desired,out _);
            var turn=Quaternion.FromToRotation(Float(pose.Forward),Float(desired.Forward));
            double3 Axis(double3 v)=>(double3)(float3)(turn*Float(v));
            var orders=s.Orders;
            var forward=math.normalize(Axis(s.State.Attitude.c2));
            var right=math.normalize(math.cross(Axis(s.State.Attitude.c1),forward));
            orders.Hold=new double3x3(right,math.cross(forward,right),forward);
            orders.Assist=aimTarget>=0?Sas.Track:Sas.Hold;
            orders.TargetBody=aimTarget;
            orders.Bore=math.normalize(math.mul(math.transpose(s.State.Attitude),pose.Forward));
            orders.Stick=default;
            s.Command(Snapshot,orders);
            return true;
        }
    }
}
