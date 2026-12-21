using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    // One small feed shared between the HUD and its detachable monitor.
    // Isolated layer for the seat, its instruments and Chip.
    internal sealed class CabinFeed : IDisposable
    {
        const int Layer=30;
        static readonly int GripId=Shader.PropertyToID("_GripTravel");
        const int Mask=1<<Layer;
        readonly Camera main,cam;
        readonly bool restoreLayer;
        readonly ChipRig rig;
        readonly GameObject chair;
        readonly Vector3 seat;
        readonly Quaternion upright;
        readonly Transform rigRoot;
        double age,motionTime,elapsed=-1,nextFrame;
        float joy,startle,effort,pitch,roll;
        bool arrived;
        int previousStep;
        CrewMotion current;
        public readonly RenderTexture Image;
        public string Caption {get;private set;}="Перед стартом";
        public string Hint {get;private set;}="Проверяет приборы";
        internal bool Detailed;

        internal CabinFeed(Camera main,int portrait=0)
        {
            this.main=main;
            rig=new ChipRig(Layer,true,portrait);
            rigRoot=rig.Model.transform;
            // Keep the stage small and near zero for reliable skinning.
            seat=new Vector3(0,-8,0);
            upright=rigRoot.rotation;
            chair=Object.Instantiate(Resources.Load<GameObject>("ChipSeat"));
            chair.name="Кресло • Чип";
            chair.transform.position=seat;
            foreach(var r in chair.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer=Layer;
                r.sharedMaterial=rig.Hardware;
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.receiveShadows=false;
            }
            restoreLayer=(main.cullingMask&Mask)!=0;
            main.cullingMask&=~Mask;
            Image=new RenderTexture(384,344,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
            {
                name="OA • cabin link",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
                useMipMap=false,autoGenerateMips=false
            };
            Image.Create();
            cam=new GameObject("Кабина • Чип",typeof(Camera)).GetComponent<Camera>();
            cam.enabled=false;
            cam.depth=main.depth-10;
            cam.cullingMask=Mask;
            cam.targetTexture=Image;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.095f,.179f,.28f);
            cam.useOcclusionCulling=cam.allowHDR=cam.allowMSAA=false;
            cam.nearClipPlane=.1f;
            cam.farClipPlane=4;
            cam.fieldOfView=25;
            cam.transform.position=seat+new Vector3(.082f,.74f,1.52f);
            cam.transform.LookAt(seat+new Vector3(0,.667f,0));
            var pipeline=cam.GetUniversalAdditionalCameraData();
            pipeline.renderPostProcessing=pipeline.renderShadows=false;
            pipeline.requiresColorOption=pipeline.requiresDepthOption=CameraOverrideOption.Off;
            rig.Lighting(new Vector3(-.6f,.63f,.58f).normalized,1);
        }

        internal void MatchSeat(ChipRig body)=>body.Mirror(rig);

        public void Suspend()
        {
            cam.enabled=false;
            // Leave the graph on its isolated layer to retain the exact pose across the map.
            nextFrame=0;
        }

        public void Refresh(ProbeFlight s,bool paused,bool calm,bool expanded)
        {
            bool wake=nextFrame<=0;
            double now=Time.unscaledTimeAsDouble;
            bool changed=s.Elapsed!=elapsed || previousStep!=s.StageIndex;
            cam.enabled=false;
            if(!wake && nextFrame>0 && Detailed==expanded &&
                (now<nextFrame || paused && !changed))return;
            float dt=paused || wake || nextFrame<=0?0:Mathf.Clamp((float)(now-nextFrame)+1f/24,0,.14f);
            nextFrame=now+1.0/24;
            Detailed=expanded;
            cam.enabled=true;
            var signals=FlightSignals.Read(s,s.State.Attitude);
            bool cut=elapsed<0 || s.Elapsed<elapsed || Math.Abs(s.Elapsed-elapsed)>15;
            float g=s.Motor.Released && !signals.Contact?(float)(math.length(signals.Acceleration)/RocketEngine.Standard):0;
            if(!float.IsFinite(g))g=0;
            float spin=(float)math.length(signals.Spin);
            bool landed=s.Recovery.Success;
            bool eventJump=previousStep!=s.StageIndex || signals.Shock>5 && !arrived && landed;
            if(cut)
            {
                age=0;
                startle=0;
                joy=landed?.65f:0;
                effort=0;
            }
            else
            {
                age+=dt;
                if(eventJump && !calm)startle=.72f;
                if(landed && !arrived)joy=1;
                startle=Mathf.MoveTowards(startle,0,dt*1.5f);
                joy=Mathf.MoveTowards(joy,0,dt*.22f);
            }
            previousStep=s.StageIndex;
            arrived=landed;
            elapsed=s.Elapsed;
            float strain=Mathf.InverseLerp(1.25f,4.6f,g);
            float rollRate=Mathf.InverseLerp(.6f,2.4f,spin);
            bool alarm=g>5.6f || spin>1.55f || s.Motor.Phase==LaunchPhase.Abort && !s.Recovery.Detached;
            bool coast=s.Motor.Released && !signals.Contact && g<.16f && s.Recovery.ImpactImpulse<=0;
            float fear=Mathf.Max(startle,Mathf.Max(rollRate,alarm?.92f:0));
            float blend=cut || paused?1:1-Mathf.Exp(-dt*11);
            effort=Mathf.Lerp(effort,strain,blend);
            var requested=CrewMotion.InSeat;
            if(landed)
            {
                Caption=s.Recovery.Water?"Приводнение":s.Recovery.Skid?"На днище":"На опорах";
                if(joy>.51f)requested=CrewMotion.Touchdown;
            }
            else if(alarm){Caption="Высокая нагрузка";requested=CrewMotion.Alarm;}
            else if(effort>.25f){Caption="Под тягой";requested=CrewMotion.Acceleration;}
            else if(!s.Motor.Released)Caption="Перед стартом";
            else if(coast){Caption="Невесомость";requested=CrewMotion.Weightless;}
            else Caption=s.Recovery.Detached?"Возвращение":"В полёте";
            if((s.Recovery.Detached || s.Motor.Spool<.1) && requested==CrewMotion.Acceleration)Caption="Торможение";
            if(!calm && requested==CrewMotion.InSeat)
            {
                double scan=age%19;
                if(scan>=4 && scan<6.5)requested=CrewMotion.Checklist;
                if(scan>=11 && scan<14.4)requested=CrewMotion.Lookout;
            }
            if(calm)requested=CrewMotion.InSeat;
            if(cut || requested!=current)motionTime=cut && requested==CrewMotion.Touchdown?1.09:0;
            else motionTime+=dt*(calm?.46:1);
            current=requested;
            Hint=current switch
            {
                CrewMotion.Touchdown=>"На месте!",
                CrewMotion.Alarm=>"Держится за кресло",
                CrewMotion.Acceleration=>"Прижат к спинке",
                CrewMotion.Weightless=>"Плывёт в ремнях",
                CrewMotion.Lookout=>"Смотрит в иллюминатор",
                CrewMotion.Checklist=>"Проверяет приборы",
                _=>landed?"Можно выходить":"Следит за приборами"
            };
            rig.Pose(current,motionTime,dt,cut || paused && changed);
            var a=signals.Acceleration/RocketEngine.Standard;
            float scale=calm?0:1;
            pitch=Mathf.Lerp(pitch,scale*Mathf.Clamp((float)a.y*4,-9,9),blend);
            roll=Mathf.Lerp(roll,scale*Mathf.Clamp((float)(a.x*-5+signals.Spin.z*5),-11,11),blend);
            rigRoot.rotation=Quaternion.Euler(pitch,0,roll)*upright;
            rigRoot.position=seat+Vector3.up*(-.009f*effort*scale);
            rig.Hardware.SetFloat(GripId,effort*scale*.030f);
            // Soft saccades and irregular blink intervals. Never advance on pause.
            float t=(float)(age%120);
            float eye=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Abs((t+.24f*Mathf.Sin(t*.83f))%3.8f-2)/.135f));
            var look=new Vector2(.51f*Mathf.Sin(2.6f*t)+.18f*Mathf.Sin(1.1f*t),.27f*Mathf.Sin(3.1f*t));
            if(current==CrewMotion.Checklist)look.y=-.89f;
            if(current==CrewMotion.Lookout)look.x=-.8f;
            rig.Expression(eye,fear,Mathf.Max(joy,coast?.48f:0),effort*(1-fear),look*scale);
        }

        public void Dispose()
        {
            if(cam)
            {
                cam.enabled=false;
                cam.targetTexture=null;
                Object.Destroy(cam.gameObject);
            }
            if(chair){chair.SetActive(false);Object.Destroy(chair);}
            if(main && restoreLayer)main.cullingMask|=Mask;
            if(Image){Image.Release();Object.Destroy(Image);}
            rig.Dispose();
        }
    }
}
