#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    // Invoke once in Play Mode at the menu. The agency uses one imported
    // sheet, never a graph and a camera per applicant. No player dependency.
    public static class CrewPortraitStudio
    {
        public static async Task Bake()
        {
            if(!Application.isPlaying || !Object.FindAnyObjectByType<AurelisView>().AtMenu)
                throw new InvalidOperationException("Run the portrait sitting at the title screen.");
            const int layer=30,size=192;
            var target=new RenderTexture(size,size,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var sheet=new Texture2D(8*size,8*size,TextureFormat.RGB24,false,false);
            var cam=new GameObject("Crew • studio",typeof(Camera)).GetComponent<Camera>();
            try
            {
                cam.cullingMask=1<<layer;
                cam.depth=-100;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.093f,.158f,.248f);
                cam.useOcclusionCulling=cam.allowHDR=cam.allowMSAA=false;
                cam.targetTexture=target;
                cam.nearClipPlane=.1f;
                cam.farClipPlane=3;
                cam.fieldOfView=21.4f;
                var studio=new Vector3(0,-37,0);
                cam.transform.position=studio+new Vector3(.012f,.787f,1.565f);
                cam.transform.LookAt(studio+new Vector3(0,.7755f,0));
                var pipe=cam.GetUniversalAdditionalCameraData();
                pipe.renderPostProcessing=pipe.renderShadows=false;
                pipe.requiresColorOption=pipe.requiresDepthOption=CameraOverrideOption.Off;
                for(int i=0;i<64;i++)
                {
                    using var rig=new ChipRig(layer,true,i);
                    var root=rig.Model.transform;
                    float side=(i*17%7-3)*3.9f;
                    root.position=studio;
                    root.rotation=Quaternion.Euler(0,side,0)*root.rotation;
                    rig.Pose(CrewMotion.Idle,.29*(i%9),0,true);
                    rig.Expression(0,0,i%5==1?.68f:i%3==0?.23f:0,0,new Vector2(-side*.037f,0));
                    rig.Lighting(new Vector3(-.57f,.585f,.69f).normalized,1.03f);
                    await Awaitable.NextFrameAsync();
                    var prev=RenderTexture.active;
                    try
                    {
                        RenderTexture.active=target;
                        sheet.ReadPixels(new Rect(0,0,size,size),(i%8)*size,(7-i/8)*size,false);
                    }
                    finally {RenderTexture.active=prev;}
                }
                Directory.CreateDirectory("Build/SCUI");
                File.WriteAllBytes("Build/SCUI/Cadets.jpg",sheet.EncodeToJPG(92));
            }
            finally
            {
                cam.enabled=false;
                cam.targetTexture=null;
                Object.Destroy(cam.gameObject);
                target.Release();
                Object.Destroy(target);
                Object.Destroy(sheet);
            }
        }
    }
}
#endif
