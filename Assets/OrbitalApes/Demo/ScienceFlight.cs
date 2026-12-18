using System.Collections.Generic;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public SciencePayload Payload {get;private set;}
        ResearchArchive research;
        ResearchArchive.Reader loading;
        string ResearchPath=>Career?.ArchivePath??System.IO.Path.Combine(Application.persistentDataPath,"Research-Aurelis-1.log");
        public ResearchArchive Research
        {
            get
            {
                if(research==null)
                {
                    research=loading?.Finish()??new ResearchArchive(ResearchPath);
                    loading=null;
                }
                return research;
            }
        }

        void PrepareArchive()
        {
            if(research!=null || !AtCenter && loading==null)return;
            loading??=new ResearchArchive.Reader(ResearchPath);
            loading.Step();
            if(!loading.Done)return;
            research=loading.Finish();
            loading=null;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void ReviewArchive(ResearchArchive isolated)
        {
            if(Payload!=null)throw new System.InvalidOperationException("Set up the profile before flight");
            loading?.Dispose();
            loading=null;
            research=isolated;
        }
#endif
        bool scienceOpen;
        readonly List<Transform> solarWings=new();
        Mesh solarArray;

        static bool LostCargo(ProbeFlight sim)=>sim.Wrecked || sim.Recovery.Hull.Failed ||
            !sim.Recovery.Detached && sim.LastImpact.NormalSpeed>12;

        public static Survey SurveyPoint(TerrainColliders ground,double3 n)=>SampleHome(ground.Atlas,n,ground.BedHeight(n));

        static Survey SampleHome(PlanetAtlas atlas,double3 n,double bed)
        {
            var a=atlas.At(n);
            double height=atlas.Sample(n,PlanetAtlas.ReferenceRadius,out var normal);
            double slope=math.degrees(math.acos(math.clamp(math.dot(n,normal),-1,1)));
            if(atlas.Ocean(n))
                return new Survey(0,0,0,0,0,height,slope,double.IsFinite(bed)?math.max(0,-bed):-1);
            // The port grading can expose dry ground inside a coarse ocean texel.
            int water=a.Water==0 && bed>0?1:a.Water;
            return new Survey(a.Landmass,a.Biome,water,a.Climate,a.Relief,height,slope);
        }

        static SurveyWorlds ScienceSurfaces(PlanetAtlas atlas)=>new SurveyWorlds().WithSurface(
            PlanetScienceProfile.Home,n=>SampleHome(atlas,n,TerrainColliders.LocalBed(atlas,n)));

        SciencePayload CreatePayload(ProbeFlight sim,CelestialSnapshot date,TerrainColliders ground,string saved=null)
        {
            if(!SciencePayload.Installed(sim.Vehicle?.Stages[0]))return null;
            return new SciencePayload(Research,Venets.Up,null,
                ScienceSite.Accepted(date,sim),sim.Stack,sim.Recovery.Detached,LostCargo(sim),saved,ScienceSurfaces(ground.Atlas));
        }

#if DEVELOPMENT_BUILD
        internal double ScienceUs {get;private set;}
#endif
        void SyncPayload()
        {
            if(Payload==null || Payload.Broken)return;
#if DEVELOPMENT_BUILD
            long time=System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            var s=ContactFlight;
            Payload.Advance(ScienceSite.Accepted(Snapshot,s),s.Stack,s.Recovery.Detached,
                LostCargo(s),s.Mode==PhysicsMode.Rails);
#if DEVELOPMENT_BUILD
            ScienceUs=(System.Diagnostics.Stopwatch.GetTimestamp()-time)*1e6/System.Diagnostics.Stopwatch.Frequency;
#endif
        }

        void ReleasePayload()
        {
            if(Payload!=null)uiDirty=true;
            EndReadout();
            opticId=0;
            LastFrame=null;
            Payload=null;
            radar=null;
            globeTrial=null;
            scienceOpen=false;
            selectedReading=referenceReading=null;
            foreach(var t in solarWings)if(t)Destroy(t.gameObject);
            solarWings.Clear();
            ReleaseMechanisms();
            ClosePartCard();
            if(solarArray)Destroy(solarArray);
            solarArray=null;
        }

        void RenderPanels(VehicleStage stage)
        {
            ProjectBays(stage);
            int used=0;
            wingOwners.Clear();
            if(Payload!=null && Payload.Bus.Deployed)
            {
                foreach(var p in Payload.Bus.Parts)
                {
                    if(p.kind!=ModuleKind.SolarWing || !Payload.Bus.Extended(p.id))continue;
                    wingOwners.Add(p.id);
                    if(used==solarWings.Count)
                    {
                        if(!solarArray)solarArray=VehicleTooling.Wing();
                        var panel=Model("S8 • Луч",solarArray,flightKit.Paint);
                        panel.SetParent(satellite,false);
                        solarWings.Add(panel);
                    }
                    var t=solarWings[used++];
                    t.gameObject.SetActive(true);
                    ScienceBus.Normal(Payload.Site,p,out var radians);
                    t.SetLocalPositionAndRotation(p.position-stage.AxisOrigin,
                        p.rotation*Quaternion.AngleAxis((float)math.degrees(radians),Vector3.right));
                }
            }
            for(int i=used;i<solarWings.Count;i++)solarWings[i].gameObject.SetActive(false);
        }
    }
}
