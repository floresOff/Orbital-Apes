using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // Only a shutter release asks for this pass. Use the actual lens depth,
        // including the airframe, landscape and intervening moons. We never
        // infer visibility from the target selected in the viewfinder.
        sealed class ExposedBodies : ScriptableRenderPass, IDisposable
        {
            readonly AurelisView view;
            readonly Material id;
            readonly MaterialPropertyBlock[] tags;
            RTHandle mask;
            public RenderTexture Pixels=>mask?.rt;
            public bool Rendered { get; private set; }

            public ExposedBodies(AurelisView view)
            {
                this.view=view;
                renderPassEvent=RenderPassEvent.AfterRenderingOpaques;
                requiresIntermediateTexture=true;
                id=new Material(Resources.Load<Shader>("BodyId"));
                tags=new MaterialPropertyBlock[view.models.Length];
                for(int i=0;i<tags.Length;i++)
                {
                    tags[i]=new MaterialPropertyBlock();
                    tags[i].SetFloat("_Subject",(i+1)/255f);
                }
            }

            public void Begin()=>Rendered=false;

            sealed class Data
            {
                public ExposedBodies pass;
                public int terrain;
            }

            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var depth=frame.Get<UniversalResourceData>().activeDepthTexture;
                if(!depth.IsValid())return;
                var desc=graph.GetTextureDesc(depth);
                if(desc.msaaSamples!=MSAASamples.None)return;
                if(mask==null || mask.rt.width!=desc.width || mask.rt.height!=desc.height)
                {
                    mask?.Release();
                    mask=RTHandles.Alloc(desc.width,desc.height,colorFormat:GraphicsFormat.R8G8B8A8_UNorm,
                        filterMode:FilterMode.Point,wrapMode:TextureWrapMode.Clamp,name:"Optical silhouette");
                }
                var target=graph.ImportTexture(mask);
                using var pass=graph.AddRasterRenderPass<Data>("Optical silhouette",out var args);
                args.pass=this;
                args.terrain=view.nearAtlas.FindPass("OpticalSurface");
                pass.SetRenderAttachment(target,0,AccessFlags.WriteAll);
                pass.SetRenderAttachmentDepth(depth,AccessFlags.Read);
                pass.SetRenderFunc(static (Data p,RasterGraphContext ctx)=>
                {
                    var meter=p.pass;
                    var system=meter.view;
                    var cmd=ctx.cmd;
                    cmd.ClearRenderTarget(RTClearFlags.Color,Color.clear,1,0);
                    for(int i=0;i<system.models.Length;i++)
                    {
                        var body=system.models[i];
                        if(!body.gameObject.activeInHierarchy)continue;
                        cmd.DrawMesh(system.globe,body.localToWorldMatrix,meter.id,0,0,meter.tags[i]);
                    }
                    if(system.Near && system.elyria.Chunks!=null)
                    {
                        if(p.terrain<0)return;
                        foreach(var chunk in system.elyria.Chunks.Active)
                        {
                            var r=chunk.Renderer;
                            if(r && r.enabled && r.gameObject.activeInHierarchy)
                                cmd.DrawRenderer(r,system.nearAtlas,0,p.terrain);
                        }
                    }
                    meter.Rendered=true;
                });
            }

            public void Dispose()
            {
                mask?.Release();
                mask=null;
                UnityEngine.Object.Destroy(id);
            }
        }
    }
}
