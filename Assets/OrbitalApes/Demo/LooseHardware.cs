using System.Collections.Generic;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        sealed class LooseModel
        {
            public LooseSection Source;
            public Transform Body;
            public MeshRenderer Surface;
            public float Heat=-1;
            public bool Charred;
        }

        readonly List<LooseModel> looseModels=new();
        MaterialPropertyBlock sectionPaint;
        int sectionIndex=-1,sectionRevision;
        double sectionAzimuth,sectionElevation,sectionZoom;
        static readonly int HeatId=Shader.PropertyToID("_Heat");
        static readonly int SootId=Shader.PropertyToID("_Damage");
        public bool WatchingSection=>sectionIndex>=0 && LaunchLab && sectionIndex<ContactFlight.Debris.Count;
        public int SectionIndex=>WatchingSection?sectionIndex:-1;
        public int SectionModelCount=>looseModels.Count;

        void Unproject(LooseModel item)
        {
            item.Body.gameObject.SetActive(false);
            Destroy(item.Body.GetComponent<MeshFilter>().sharedMesh);
            Destroy(item.Body.gameObject);
        }

        void ClearDiscard()
        {
            foreach(var item in looseModels)Unproject(item);
            looseModels.Clear();
            ClearBursts();
            sectionIndex=-1;
            sectionRevision=0;
        }

        // A slot survives a breakup. Its first fragment replaces it. Other
        // fragments append to the list and never recycle prior flight IDs.
        void ProjectSections(ProbeFlight sim)
        {
            var pieces=sim.Debris;
            if(AtCenter)
            {
                // A port visit suspends the same mission. Release only render
                // resources and recreate these from the saved simulation on return.
                if(looseModels.Count>0)ClearDiscard();
                return;
            }
            if(sectionRevision!=sim.DebrisRevision)
            {
                sectionRevision=sim.DebrisRevision;
                if(sectionIndex>=pieces.Count)sectionIndex=-1;
                uiDirty=true;
            }
            for(int i=looseModels.Count-1;i>=pieces.Count;i--)
            {
                Unproject(looseModels[i]);
                looseModels.RemoveAt(i);
            }
            if(pieces.Count==0){HideBursts(0);return;}
            var world=Snapshot[earth];
            var inv=Quaternion.Inverse(transform.rotation);
            var align=Quaternion.Euler(90,0,0);
            if(CloseProbe && (sim.Recovery.Detached || sim.Wrecked))
            {
                var sun=new StellarLight(Snapshot,sim.State.Barycentric.Position);
                flightKit.Light(Float(sun.Direction),(float)sun.Visibility);
            }
            int bursts=0;
            for(int i=0;i<pieces.Count;i++)
            {
                var part=pieces[i];
                var model=i<looseModels.Count?looseModels[i]:null;
                if(model==null || model.Source!=part)
                {
                    if(model!=null)Unproject(model);
                    var original=sim.Vehicle.Stages[part.SourceStage].Parts;
                    var mesh=flightKit.Combine(part.Parts,part.Origin,original);
                    mesh.name="Отделение • "+part.Name;
                    var body=Model(mesh.name,mesh,flightKit.Paint);
                    model=new LooseModel{Body=body,Surface=body.GetComponent<MeshRenderer>(),Source=part};
                    if(i==looseModels.Count)looseModels.Add(model);else looseModels[i]=model;
                }
                if(model.Body.gameObject.activeSelf!=CloseProbe)model.Body.gameObject.SetActive(CloseProbe);
                if(!CloseProbe)continue;
                var state=part.State;
                var relative=world.Position-Eye.Global+state.Position;
                model.Body.SetLocalPositionAndRotation(inv*Float(relative),inv*Orient(state.Axes)*align);
                float heat=Mathf.Clamp(((float)state.Heat.Surface-630)/620,0,2);
                if(heat!=model.Heat || part.Charred!=model.Charred)
                {
                    sectionPaint??=new MaterialPropertyBlock();
                    sectionPaint.SetFloat(HeatId,model.Heat=heat);
                    model.Charred=part.Charred;
                    sectionPaint.SetFloat(SootId,model.Charred?1:0);
                    model.Surface.SetPropertyBlock(sectionPaint);
                }
                PresentBurst(part,inv,ref bursts);
            }
            HideBursts(bursts);
        }

        public bool FollowDebris(int index)
        {
            if(!LaunchLab || index< -1 || index>=ContactFlight.Debris.Count ||
                (index<0 && ContactFlight.Wrecked))return false;
            if(!CloseProbe)WatchProbe();
            ClosePartCard();
            if(sectionIndex<0 && index>=0)
            {
                sectionAzimuth=ArcTilt;
                sectionElevation=.23;
                sectionZoom=1;
            }
            sectionIndex=index;
            uiDirty=true;
            return true;
        }

        void NextSection(int step)
        {
            int n=ContactFlight.Debris.Count;
            if(n!=0)FollowDebris(sectionIndex<0?(step<0?n-1:0):(sectionIndex+step+n)%n);
        }

        bool SectionInput(Keyboard keys)
        {
            if(ContactFlight.Debris.Count==0)return false;
            if(keys.leftBracketKey.wasPressedThisFrame)NextSection(-1);
            else if(keys.rightBracketKey.wasPressedThisFrame)NextSection(1);
            else if(keys.homeKey.wasPressedThisFrame && WatchingSection)FollowDebris(-1);
            else if(WatchingSection)
            {
                // An inspection is read-only. Clock, map, menus and mouse
                // navigation are still handled by the enclosing input layer.
                if(keys.ctrlKey.isPressed && keys.spaceKey.wasPressedThisFrame){Clock.Toggle();return true;}
                return keys.spaceKey.wasPressedThisFrame || keys.jKey.wasPressedThisFrame;
            }
            else return false;
            return true;
        }

        bool SectionPose(ProbeFlight sim)
        {
            if(sim.Wrecked && !WatchingSection && sim.Debris.Count>0)
                FollowDebris(sim.Debris.Count-1);
            if(!WatchingSection)return false;
            var bit=sim.Debris[sectionIndex];
            var target=math.mul(math.transpose(Snapshot[earth].Rotation.Axes),bit.State.Position);
            var up=math.normalize(target);
            var east=math.normalizesafe(math.cross(new double3(0,1,0),up),forward);
            var side=east*math.cos(sectionAzimuth)+math.cross(up,east)*math.sin(sectionAzimuth);
            // Keep the frame of the parent for the initial burst even when
            // the first surviving fragment is only a small coupler.
            double age=(double)(Snapshot.Instant.Total-bit.Breakup.Time.Total);
            double frame=bit.Breakup.Target==ContactTarget.None?0:14*(1-math.smoothstep(1.5,4,age));
            double range=math.max(frame,math.max(7,bit.Extent*3.5))*sectionZoom;
            var offset=(side*math.cos(sectionElevation)+up*math.sin(sectionElevation))*range;
            offset+=up*math.max(0,1.3-Ground.SurfaceDistance(target+offset));
            SurveyPose(target+offset,-offset,up,44,range);
            return true;
        }
    }
}
