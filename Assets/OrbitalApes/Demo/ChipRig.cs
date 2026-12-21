using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

#if UNITY_EDITOR
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("OrbitalApes.PlayTests")]
#endif

namespace OrbitalApes.Demo
{
    // One authored skeleton for the portrait, hatch, surface and free flight.
    // Motion is sampled in place. The simulation owns the root at all times.
    internal enum CrewMotion
    {
        Idle,Walk,Run,CrouchWalk,Climb,Airborne,Grab,Drift,Thrust,Brake,Swim,
        InSeat,Acceleration,Weightless,Alarm,Wave,Salute,Survey,Sample,Service,
        Flag,Jump,Land,Egress,Board,PushOff,Checklist,Lookout,Touchdown
    }

    internal sealed class ChipRig : IDisposable
    {
        internal readonly GameObject Model;
        internal readonly Transform Head,Chest,RightHand,LeftHand,LeftFoot,RightFoot;
        internal readonly SkinnedMeshRenderer Skin;
        internal readonly Renderer Helmet,Pack,Glass,Sampler;
        MeshRenderer reader;
        internal readonly Material Cloth,Hardware,Visor;
        readonly AnimationClip[] clips;
        readonly AnimationClipPlayable[] tracks;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        int previous=-1,active=-1;
        double previousSeconds,seconds;
        float transition;
        static readonly int LookId=Shader.PropertyToID("_Gaze"),
            MoodId=Shader.PropertyToID("_Mood"),SunId=Shader.PropertyToID("_SunRay");

        internal ChipRig(int layer,bool cabin,int portrait=0)
        {
            Model=Object.Instantiate(Resources.Load<GameObject>("Chip"));
            Model.name=cabin?"Чип • кабина":"Чип • выход";
            try
            {
                foreach(var t in Model.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.layer=layer;
                    switch(t.name)
                    {
                        case "Head":Head=t;break;
                        case "Spine1":Chest=t;break;
                        case "RightHand":RightHand=t;break;
                        case "LeftHand":LeftHand=t;break;
                        case "LeftFoot":LeftFoot=t;break;
                        case "RightFoot":RightFoot=t;break;
                    }
                }
                var shader=Resources.Load<Shader>("CrewSuit");
                Cloth=new Material(shader){name="Чип • костюм",mainTexture=Resources.Load<Texture2D>("ChipColor")};
                Hardware=new Material(shader){name="Чип • эмаль"};
                Visor=new Material(Resources.Load<Shader>("CrewGlass")){name="Чип • визор"};
                Hardware.SetFloat("_Enamel",1);
                Cloth.SetFloat("_Cabin",cabin?1:0);
                Hardware.SetFloat("_Cabin",cabin?1:0);
                foreach(var r in Model.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode=ShadowCastingMode.Off;
                    r.receiveShadows=false;
                    switch(r.name)
                    {
                        case "ChipBody":
                            Skin=(SkinnedMeshRenderer)r;
                            r.sharedMaterial=Cloth;
                            Skin.updateWhenOffscreen=true;
                            continue;
                        case "Visor":Glass=r;break;
                        case "Helmet":Helmet=r;break;
                        case "LifePack":Pack=r;break;
                        case "Sampler":Sampler=r;break;
                    }
                    r.sharedMaterial=r==Glass?Visor:Hardware;
                }
                if(!Skin || !Head || !LeftHand || !RightHand || !LeftFoot || !RightFoot ||
                    !Helmet || !Pack || !Glass || !Sampler || !Chest)throw new InvalidOperationException("Incomplete flight suit");
                Equip(!cabin,!cabin,false);
            CrewAppearance.Fit(this,portrait,layer);
                var animator=Model.GetComponent<Animator>();
                animator.applyRootMotion=false;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                clips=new AnimationClip[Enum.GetValues(typeof(CrewMotion)).Length];
                foreach(var c in Resources.LoadAll<AnimationClip>("Chip"))
                    if(Enum.TryParse(c.name,out CrewMotion m))clips[(int)m]=c;
                tracks=new AnimationClipPlayable[clips.Length];
                graph=PlayableGraph.Create("OA • crew suit");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                mixer=AnimationMixerPlayable.Create(graph,clips.Length);
                var output=AnimationPlayableOutput.Create(graph,"Pilot",animator);
                output.SetSourcePlayable(mixer);
                for(int i=0;i<clips.Length;i++)
                {
                    if(!clips[i])throw new InvalidOperationException("Missing crew motion "+(CrewMotion)i);
                    var track=tracks[i]=AnimationClipPlayable.Create(graph,clips[i]);
                    track.SetApplyFootIK(false);
                    track.SetSpeed(0);
                    graph.Connect(track,0,mixer,i);
                    mixer.SetInputWeight(i,0);
                }
                graph.Play();
                Pose(cabin?CrewMotion.InSeat:CrewMotion.Idle,0,0,true);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Equip(bool helmet,bool pack,bool sampler,bool measure=false)
        {
            Helmet.enabled=Glass.enabled=helmet;
            Pack.enabled=pack;
            Sampler.enabled=sampler;
            if(measure && !reader)reader=CrewAppearance.Mount(this,"Reader",Sampler.transform,Model.layer);
            if(reader)reader.enabled=measure;
        }

        internal double Duration(CrewMotion motion)=>clips[(int)motion].length;
        internal void Pose(CrewMotion motion,double time,float dt,bool cut=false)
        {
            int target=(int)motion;
            if(active!=target || cut)
            {
                if(previous>=0)mixer.SetInputWeight(previous,0);
                if(cut && active>=0)mixer.SetInputWeight(active,0);
                previous=cut?-1:active;
                previousSeconds=seconds;
                active=target;
                transition=previous<0?1:0;
            }
            if(previous>=0)
            {
                transition=Mathf.Min(1,transition+dt/.152f);
                previousSeconds+=dt;
                Sample(previous,previousSeconds);
                mixer.SetInputWeight(previous,1-Mathf.SmoothStep(0,1,transition));
                if(transition>=1)previous=-1;
            }
            mixer.SetInputWeight(active,Mathf.SmoothStep(0,1,transition));
            Sample(active,seconds=time);
            graph.Evaluate(0);
        }

        void Sample(int index,double time)
        {
            var c=clips[index];
            double t=c.isLooping?time%c.length:Math.Clamp(time,0,c.length);
            tracks[index].SetTime(t<0?t+c.length:t);
        }

        internal void Mirror(ChipRig performer)
        {
            if(active>=0)mixer.SetInputWeight(active,0);
            if(previous>=0)mixer.SetInputWeight(previous,0);
            active=performer.active;
            previous=performer.previous;
            void Copy(int index,double time)
            {
                if(index<0)return;
                Sample(index,time);
                mixer.SetInputWeight(index,performer.mixer.GetInputWeight(index));
            }
            Copy(previous,performer.previousSeconds);
            Copy(active,performer.seconds);
            Cloth.SetVector(LookId,performer.Cloth.GetVector(LookId));
            Cloth.SetVector(MoodId,performer.Cloth.GetVector(MoodId));
            graph.Evaluate(0);
        }

        internal void Expression(float blink,float alert,float cheer,float effort,Vector2 gaze)
        {
            Cloth.SetVector(LookId,new Vector4(gaze.x,gaze.y,0,0));
            Cloth.SetVector(MoodId,new Vector4(blink,alert,cheer,effort));
        }

        internal void Lighting(Vector3 ray,float strength)
        {
            Vector4 sun=new(ray.x,ray.y,ray.z,strength);
            Cloth.SetVector(SunId,sun);
            Hardware.SetVector(SunId,sun);
            Visor.SetVector(SunId,sun);
        }

        public void Dispose()
        {
            if(graph.IsValid())graph.Destroy();
            if(Model)Model.SetActive(false);
            Object.Destroy(Model);
            Object.Destroy(Cloth);
            Object.Destroy(Hardware);
            Object.Destroy(Visor);
        }
    }
}
