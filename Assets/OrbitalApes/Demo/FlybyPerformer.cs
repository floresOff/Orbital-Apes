using System;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // All changes to the joints are made after a fresh sample of the same
    // animation as the flight pilot. The next sample restores the authored pose.
    internal sealed class FlybyPerformer : IDisposable
    {
        internal readonly ChipRig Rig;
        readonly Transform far,near;
        readonly Quaternion upright;
        readonly float scale;
        readonly bool companion;

        public FlybyPerformer(int layer,bool companion=false)
        {
            this.companion=companion;
            Rig=new ChipRig(layer,false);
            Rig.Model.name=companion?"Патруль • напарник":"Патруль • Чип";
            var root=Rig.Model.transform;
            scale=companion?.55f:1;
            root.localScale*=scale;
            upright=root.rotation;
            far=Rig.RightHand.position.x<Rig.LeftHand.position.x?Rig.RightHand:Rig.LeftHand;
            near=far==Rig.RightHand?Rig.LeftHand:Rig.RightHand;
            Rig.Lighting(new V(-.57f,.68f,.53f).normalized,companion?.73f:1);
        }

        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static void Aim(Transform start,Transform end,V direction,float amount)
        {
            var turn=Quaternion.FromToRotation(end.position-start.position,direction);
            start.rotation=Quaternion.Slerp(Quaternion.identity,turn,amount)*start.rotation;
        }

        static void Raise(Transform hand,V upper,V forearm,float weight)
        {
            var elbow=hand.parent;
            Aim(elbow.parent,elbow,upper,weight);
            Aim(elbow,hand,forearm,weight);
        }

        static void Kick(Transform boot,Quaternion attitude,float beat,float side)
        {
            var knee=boot.parent;
            Aim(knee.parent,knee,attitude*new V(side*.29f,-1,.37f+.34f*beat),.58f);
            Aim(knee,boot,attitude*new V(side*.21f,-.89f,-.66f+.56f*beat),.68f);
        }

        internal void Perform(FlybyPass act,float t,float dt,V centre,CrewPennant flag,bool cut)
        {
            var root=Rig.Model.transform;
            float seconds=t*act.Duration;
            float phase=(companion?1.27f:1)*seconds+act.SeedAngle;
            float watch=Ease(.11f,.29f,t)*(1-Ease(.69f,.9f,t));
            float bob=Mathf.Sin(phase*1.41f);
            float roll=act.Roll+12*bob+12*act.Spin*(t-.5f);
            float yaw=31*Mathf.Sin(phase*.48f)*(1-.68f*watch);
            if(act.Banner){roll=roll*.38f+3;yaw*=.48f;}
            if(act.Turn)roll+=360*act.Spin*Ease(.08f,.445f,t);
            if(companion){roll=-42-55*t;centre+=new V(.615f,.431f+.057f*bob,-.62f);}
            var attitude=Quaternion.Euler(6*Mathf.Cos(phase),yaw,roll);
            root.SetPositionAndRotation(centre-attitude*(V.up*.504f*scale),attitude*upright);

            var mode=companion?Greeting.Wave:act.Gesture;
            var clip=CrewMotion.Drift;
            double play=phase;
            if(mode==Greeting.Wave && t>.14f && t<.84f)
            {
                float beat=(t-.14f)/.70f;
                bool first=beat<.5f;
                clip=act.Salute && !first?CrewMotion.Salute:CrewMotion.Wave;
                play=Rig.Duration(clip)*Mathf.Repeat(beat*2,1);
            }
            else if(mode==Greeting.Pennant || mode==Greeting.Cheer)clip=CrewMotion.Grab;
            Rig.Pose(clip,play,dt,cut);
            float pump=.5f+.5f*Mathf.Cos(phase*5.2f);
            if(mode==Greeting.Cheer)
            {
                // Both fists come up with a small phase offset, arms remain asymmetric.
                void Lift(Transform glove,float side,float energy)
                {
                    float lift=energy*watch;
                    Raise(glove,attitude*new V(.82f*side,-.38f+lift,.14f),
                        attitude*new V(side*(.61f+.3f*energy),.98f,.38f),.5f+.5f*watch);
                }
                Lift(near,1,pump);
                Lift(far,-1,Mathf.Sin(phase*5.2f+.74f)*.48f+.51f);
            }
            else if(mode==Greeting.Pennant)
            {
                Raise(far,attitude*new V(-1,-.61f,.39f),attitude*new V(-.83f,.32f+bob*.23f,.58f),1);
                Raise(near,attitude*new V(1,-.27f,.32f),attitude*new V(1.09f+.29f*bob,.98f,.34f),watch);
                var hold=far.position+(far.position-far.parent.position).normalized*.045f;
                // Keep lettering in the camera plane while the hand rolls the mast.
                flag.Staff.SetPositionAndRotation(hold,Quaternion.AngleAxis(-3.2f+3*bob,V.forward)*Quaternion.Euler(0,180,0));
                flag.Move(phase,.56f+.19f*bob,true);
            }
            Kick(Rig.LeftFoot,attitude,Mathf.Sin(2.31f*phase),Mathf.Sign(V.Dot(Rig.LeftFoot.position-centre,attitude*V.right)));
            Kick(Rig.RightFoot,attitude,Mathf.Cos(2.31f*phase),Mathf.Sign(V.Dot(Rig.RightFoot.position-centre,attitude*V.right)));
            float blink=1-Ease(0,.096f,Mathf.Abs(Mathf.Repeat(seconds+act.SeedAngle,2.77f)-1.31f));
            Rig.Expression(blink,.12f+watch*.25f,.19f+watch*(mode==Greeting.Cheer?.78f:.56f),0,
                new Vector2(.16f*Mathf.Sin(phase*1.12f),bob*.14f));
        }

        public void Dispose()=>Rig.Dispose();
    }
}
