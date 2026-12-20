using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // One transparent miniature stage. Physical poses are rendered ahead of the
    // main camera. UI scaling, the title and all hit targets stay independent.
    internal sealed class OaMenuParade
    {
        const int Layer=29,Mask=1<<Layer;
        const float FrameWidth=900,FrameHeight=525;
        const float Units=FrameWidth/3;
        static readonly V Centre=new(0,-17,0);
        readonly FlybyDeck deck=new(Guid.NewGuid().GetHashCode());
        FlybyPass pass;
        FlybyPerformer lead,guest;
        CrewPennant pennant;
        OaControls ui;
        Camera lens,stage;
        bool masked;
        RenderTexture image;
        RectTransform root,speech,words;
        Text caption;
        CanvasGroup card;
        RawImage film;
        float age,delay,width,height,nextPose,lastPose;
        bool passing;
        internal string CurrentLine=>passing?pass.Caption:null;
        internal bool OnStage=>stage && stage.enabled;
        internal bool Mounted=>root;
        internal float Fraction=>passing?age/pass.Duration:0;
        internal bool Active=>passing;
        internal Greeting Gesture=>pass.Gesture;

        public void Present(Camera main,OaControls kit,Transform parent)
        {
            if(ui==null || !lens)delay=deck.Delay(true);
            lens=main;ui=kit;
            width=kit.Width;height=kit.Height;
            root=OaControls.Node(parent,"Попутчики",0,0,FrameWidth,FrameHeight);
            var channel=root.gameObject.AddComponent<CanvasGroup>();
            channel.blocksRaycasts=false;channel.interactable=false;
            film=root.gameObject.AddComponent<RawImage>();
            film.raycastTarget=false;
            film.texture=image;
            words=OaControls.Node(root,"Позывной",0,0,0,0);
            card=words.gameObject.AddComponent<CanvasGroup>();
            card.blocksRaycasts=false;
            speech=OaControls.Node(words,"Реплика",-149,-49,298,98);
            var bubble=speech.gameObject.AddComponent<CrewRadio>();
            bubble.raycastTarget=false;
            caption=ui.CaptionAt(words,"",0,0,262,28,OaTheme.Text,700,TextAnchor.MiddleCenter);
            caption.rectTransform.pivot=new Vector2(.5f,.5f);
            caption.rectTransform.anchoredPosition=Vector2.zero;
            caption.lineSpacing=.93f;
            caption.resizeTextForBestFit=true;
            caption.resizeTextMinSize=17;
            caption.verticalOverflow=VerticalWrapMode.Truncate;
            caption.raycastTarget=false;
            root.gameObject.SetActive(passing);
            if(passing){LayoutText();nextPose=0;}
        }

        void Prepare()
        {
            if(stage)return;
            masked=(lens.cullingMask&Mask)!=0;
            lens.cullingMask&=~Mask;
            image=new RenderTexture(864,504,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
            {
                name="OA • пролёт",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
                useMipMap=false,autoGenerateMips=false
            };
            image.Create();
            stage=new GameObject("Камера • попутчики",typeof(Camera)).GetComponent<Camera>();
            stage.enabled=false;
            stage.depth=lens.depth-12;
            stage.cullingMask=Mask;
            stage.targetTexture=image;
            stage.clearFlags=CameraClearFlags.SolidColor;
            stage.backgroundColor=Color.clear;
            stage.useOcclusionCulling=stage.allowHDR=stage.allowMSAA=false;
            stage.nearClipPlane=.1f;
            stage.farClipPlane=6;
            stage.orthographic=true;
            stage.orthographicSize=FrameHeight/(2*Units);
            stage.transform.position=Centre+V.forward*3;
            stage.transform.LookAt(Centre);
            var pipeline=stage.GetUniversalAdditionalCameraData();
            pipeline.renderPostProcessing=pipeline.renderShadows=false;
            pipeline.requiresColorOption=pipeline.requiresDepthOption=CameraOverrideOption.Off;
            lead=new FlybyPerformer(Layer);
        }

        void LayoutText()
        {
            bool banner=pass.Banner;
            caption.text=pass.Caption;
            caption.resizeTextMaxSize=banner?22:30;
            caption.rectTransform.sizeDelta=banner?new Vector2(197,83):new Vector2(260,84);
            speech.gameObject.SetActive(!banner);
        }

        void Begin(FlybyPass next)
        {
            Prepare();
            pass=next;
            if(pass.Banner)pennant??=new CrewPennant(Layer,ui.Kit.Art("Brand/OrbitalApes"));
            if(pass.Companion)guest??=new FlybyPerformer(Layer,true);
            if(guest!=null)guest.Rig.Model.SetActive(pass.Companion);
            if(pennant!=null)pennant.Staff.gameObject.SetActive(pass.Banner);
            lead.Rig.Model.SetActive(true);
            film.texture=image;
            root.gameObject.SetActive(true);
            LayoutText();
            passing=true;
            nextPose=age=lastPose=0;
        }

        public void Tick(float dt)
        {
            if(!root)return;
            if(stage)stage.enabled=false;
            if(!passing)
            {
                delay-=dt;
                if(delay>0)return;
                Begin(deck.Draw());
            }
            age+=dt;
            if(age>=pass.Duration)
            {
                passing=false;
                delay=deck.Delay(false);
                root.gameObject.SetActive(false);
                lead.Rig.Model.SetActive(false);
                if(guest!=null)guest.Rig.Model.SetActive(false);
                if(pennant!=null)pennant.Staff.gameObject.SetActive(false);
                return;
            }
            Draw(age/pass.Duration);
        }

        void Draw(float t)
        {
            var frame=pass.Bounds(width,height,t);
            root.anchoredPosition=new Vector2(frame.x,-frame.y);
            root.localScale=V.one*(frame.width/FrameWidth);
            card.alpha=Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Min(t,1-t)-.119f)*10));
            if(age<nextPose)return;
            bool cut=nextPose==0;
            float dt=Mathf.Max(0,age-lastPose);
            nextPose=age+1f/24;
            lastPose=age;
            V anchor=Centre+V.right*(pass.Banner?.65f:.49f);
            lead.Perform(pass,t,dt,anchor,pennant,cut);
            if(pass.Companion)guest.Perform(pass,t,dt,anchor,null,cut);
            if(pass.Banner)
            {
                var pole=pennant.Staff;
                var point=pole.TransformPoint(CrewPennant.Inscription);
                var screen=stage.WorldToViewportPoint(point);
                words.anchoredPosition=new Vector2(FrameWidth*screen.x,FrameHeight*(screen.y-1));
                var direction=stage.transform.InverseTransformDirection(pole.right);
                words.localRotation=Quaternion.AngleAxis(Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg,V.forward);
            }
            else
            {
                words.anchoredPosition=new Vector2(628,-166+9*Mathf.Sin(age*1.36f+pass.SeedAngle));
                words.localRotation=Quaternion.Euler(0,0,3*Mathf.Sin(1.34f*age));
            }
            stage.enabled=true;
        }

        public void Stop()
        {
            if(root)root.gameObject.SetActive(false);
            if(stage)
            {
                stage.enabled=false;
                stage.targetTexture=null;
                Object.Destroy(stage.gameObject);
            }
            if(lens && masked)lens.cullingMask|=Mask;
            if(film)film.texture=null;
            if(image){image.Release();Object.Destroy(image);}
            lead?.Dispose();guest?.Dispose();pennant?.Dispose();
            lead=guest=null;pennant=null;
            root=speech=words=null;
            card=null;caption=null;film=null;ui=null;
            lens=stage=null;image=null;
            passing=masked=false;
        }
    }
}
