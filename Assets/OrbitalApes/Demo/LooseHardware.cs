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
            public Transform Contact;
            public MeshRenderer Wash;
            public Bounds Bounds;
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
            if(sectionShadow)Destroy(sectionShadow);
            if(footprint)Destroy(footprint);
            if(washPaint)Destroy(washPaint);
            washPaint=null;
            sectionShadow=null;
            footprint=null;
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
                var state=part.ForView(world.Body,Snapshot.Instant);
                var relative=world.Position-Eye.Global+state.Position;
                model.Body.SetLocalPositionAndRotation(inv*Float(relative),inv*Orient(state.Axes)*align);
                float heat=Mathf.Clamp(((float)state.Heat.Surface-630)/620,0,2);
                bool floating=part.Phase==SectionState.Afloat;
                Vector4 surface=floating?WaterPlane(state,world.Body.Radius):default;
                if(floating || heat!=model.Heat || part.Charred!=model.Charred)
                {
                    sectionPaint??=new MaterialPropertyBlock();
                    sectionPaint.Clear();
                    sectionPaint.SetVector(WaterPlaneId,surface);
                    sectionPaint.SetFloat(HeatId,model.Heat=heat);
                    model.Charred=part.Charred;
                    sectionPaint.SetFloat(SootId,model.Charred?1:0);
                    model.Surface.SetPropertyBlock(sectionPaint);
                }
                if(part.Phase==SectionState.Grounded && part.Strike.Target==ContactTarget.Rock)
                {
                    bool close=math.lengthsq(relative)<400*400;
                    if(!model.Contact && close)GroundMark(model);
                    if(model.Contact && model.Contact.gameObject.activeSelf!=close)
                        model.Contact.gameObject.SetActive(close);
                }
                if(floating)
                {
                    bool close=math.lengthsq(relative)<160*160;
                    if(close)WaterMark(model,surface);
                    if(model.Contact && model.Contact.gameObject.activeSelf!=close)
                        model.Contact.gameObject.SetActive(close);
                }
                PresentBurst(part,inv,ref bursts);
            }
            HideBursts(bursts);
        }

        Material washPaint;
        static readonly int WaterPlaneId=Shader.PropertyToID("_SectionWater");
        static readonly int WashId=Shader.PropertyToID("_Patch");
        static readonly int WaveId=Shader.PropertyToID("_Ripple");

        // Normal and water height are in the same local metres as the combined
        // vertex buffer, even after shifting the floating origin.
        static Vector4 WaterPlane(AirNode sample,double radius)
        {
            double length=math.length(sample.Position);
            var n=math.mul(math.transpose(sample.Axes),sample.Position/length);
            return new Vector4((float)n.x,(float)n.z,(float)-n.y,(float)(length-radius));
        }

        void WaterMark(LooseModel model,Vector4 plane)
        {
            if(!model.Contact)
            {
                PrepareFootprint();
                if(!washPaint)washPaint=new Material(Resources.Load<Shader>("SectionWash")){name="Отделение • вода"};
                model.Contact=Model("Ватерлиния",footprint,washPaint);
                model.Contact.SetParent(model.Body,false);
                model.Wash=model.Contact.GetComponent<MeshRenderer>();
                model.Bounds=model.Surface.GetComponent<MeshFilter>().sharedMesh.bounds;
            }
            Vector3 up=plane;
            var tangent=Vector3.ProjectOnPlane(Vector3.up,up);
            float slope=tangent.magnitude;
            if(slope<.01f)tangent=Vector3.ProjectOnPlane(Vector3.forward,up);
            var bounds=model.Bounds;
            var centre=bounds.center;
            var axis=tangent.normalized;
            float radius=Mathf.Max(.12f,Mathf.Max(bounds.extents.x,bounds.extents.z));
            float length=Mathf.Max(0,bounds.extents.y-radius*.64f);
            float middle=Vector3.Dot(centre,up)+plane.w;
            float side=up.y;
            float lo=-length,hi=length;
            if(Mathf.Abs(side)>.001f)
            {
                float crossing=-middle/side;
                float reach=radius*slope/Mathf.Abs(side);
                lo=Mathf.Clamp(crossing-reach,-length,length);
                hi=Mathf.Clamp(crossing+reach,-length,length);
            }
            float along=slope*(hi-lo)*.5f;
            float width=radius*2.15f;
            var offset=centre+axis*(slope*(hi+lo)*.5f)+up*(.032f-middle);
            model.Contact.SetLocalPositionAndRotation(offset,Quaternion.LookRotation(axis,up));
            model.Contact.localScale=new Vector3(width,1,width+along);
            float age=(float)(Snapshot.Instant.Total-model.Source.Strike.Time.Total);
            float light=Mathf.Clamp01(flightKit.Paint.GetVector("_LightDir").w);
            sectionPaint.Clear();
            sectionPaint.SetVector(WashId,new Vector4(along,width,radius,.16f+.84f*light));
            sectionPaint.SetVector(WaveId,new Vector4(age%120,Mathf.Exp(-age*.52f),0,0));
            model.Wash.SetPropertyBlock(sectionPaint);
        }

        Mesh footprint;
        Material sectionShadow;
        // A small local ambient shadow on the support plane. Once at rest
        // it shares the part transform even after an origin shift.
        void PrepareFootprint()
        {
            if(!footprint)
            {
                footprint=new Mesh{
                    name="Отделение • контакт",
                    vertices=new[]{new Vector3(-1,0,-1),new Vector3(1,0,-1),new Vector3(1,0,1),new Vector3(-1,0,1)},
                    triangles=new[]{0,1,2,0,2,3}};
                footprint.UploadMeshData(true);
                sectionShadow=new Material(Resources.Load<Shader>("SectionContact")){name="Отделение • опора"};
            }
        }

        void GroundMark(LooseModel model)
        {
            PrepareFootprint();
            var part=model.Source;
            var hit=part.Strike;
            var old=BodyRotation.At(Snapshot[earth].Body,hit.Time);
            var fixedUp=math.mul(math.transpose(old.Axes),hit.Normal);
            var world=BodyRotation.At(Snapshot[earth].Body,part.Instant);
            var normal=math.mul(world.Axes,fixedUp);
            var axis=math.mul(math.transpose(part.State.Axes),normal);
            var up=new Vector3((float)axis.x,(float)axis.z,-(float)axis.y);
            var tangential=Vector3.ProjectOnPlane(Vector3.up,up);
            float slope=tangential.magnitude;
            if(slope<.01f)tangential=Vector3.ProjectOnPlane(Vector3.forward,up);
            double clearance=math.dot(part.State.Position,normal)-math.dot(hit.Position,hit.Normal);
            var mark=model.Contact=Model("Тень у опоры",footprint,sectionShadow);
            mark.SetParent(model.Body,false);
            mark.SetLocalPositionAndRotation(up*((float)-clearance+.015f),Quaternion.LookRotation(tangential,up));
            var bounds=model.Surface.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
            float width=Mathf.Max(.17f,bounds.x,bounds.z);
            mark.localScale=new Vector3(1.65f*width,1,1.52f*width+slope*bounds.y);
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
            var sample=bit.ForView(Snapshot[earth].Body,Snapshot.Instant);
            var target=math.mul(math.transpose(Snapshot[earth].Rotation.Axes),sample.Position);
            var up=math.normalize(target);
            var east=math.normalizesafe(math.cross(new double3(0,1,0),up),forward);
            var side=east*math.cos(sectionAzimuth)+math.cross(up,east)*math.sin(sectionAzimuth);
            // Hold the site, in body-fixed coordinates, as the pieces scatter.
            // Neither the initial framing nor its relaxation depends on FPS.
            var hit=bit.Breakup.Target==ContactTarget.None?bit.Strike:bit.Breakup;
            double age=(double)(Snapshot.Instant.Total-hit.Time.Total);
            double weight=!hit.Ruptured?0:1-math.smoothstep(1.45,4.2,age);
            double spread=hit.Ignited?math.min(56,22+1.25*math.pow(hit.Fuel,.3333)):
                hit.Target==ContactTarget.Sea?37:25;
            if(weight>0 && hit.Target is ContactTarget.Rock or ContactTarget.Sea)
            {
                var old=BodyRotation.At(Snapshot[earth].Body,hit.Time);
                var site=math.mul(math.transpose(old.Axes),hit.Position);
                target=math.lerp(target,site+up*(spread*.105),weight);
            }
            bool afloat=bit.Phase==SectionState.Afloat;
            double range=math.max(spread*weight,math.max(afloat?29:7,bit.Extent*3.5))*sectionZoom;
            double elevation=math.min(1.49,sectionElevation+weight*.12+(afloat?.2:0));
            var offset=(side*math.cos(elevation)+up*math.sin(elevation))*range;
            offset+=up*math.max(0,1.3-Ground.SurfaceDistance(target+offset));
            SurveyPose(target+offset,-offset,up,44,range);
            return true;
        }
    }
}
