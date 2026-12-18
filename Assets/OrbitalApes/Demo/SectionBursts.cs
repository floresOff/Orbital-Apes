using System.Collections.Generic;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        readonly List<MeshRenderer> impactBursts=new();
        Material burstPaint;
        MaterialPropertyBlock burstParams;
        Mesh burstGeometry;
        static readonly int BurstId=Shader.PropertyToID("_Burst");
        static readonly int BurstPaletteId=Shader.PropertyToID("_Source");
        public int VisibleImpacts {get;private set;}

        // Shared quads with a reproducible launch direction per particle.
        // Vertex paths are evaluated on the GPU at the accepted physics time,
        // so a pause, a reload and returning from the map give the same plume.
        static Mesh ImpactCloud()
        {
            const int count=77;
            var corners=new Vector3[4*count];
            var seeds=new Vector4[4*count];
            var indices=new int[6*count];
            var random=new Unity.Mathematics.Random(0x5C01FA83);
            for(int i=0;i<count;i++)
            {
                int k=i*4,t=i*6;
                corners[k]=new Vector3(-1,-1,0);corners[k+1]=new Vector3(1,-1,0);
                corners[k+2]=new Vector3(1,1,0);corners[k+3]=new Vector3(-1,1,0);
                var dir=random.NextFloat2Direction();
                // Draw dust behind the hot gas and the fastest streaks.
                var seed=new Vector4(dir.x,dir.y,random.NextFloat(),i==0?3:i<25?0:i<42?1:2);
                for(int j=0;j<4;j++)seeds[k+j]=seed;
                indices[t]=k;indices[t+1]=k+1;indices[t+2]=k+2;
                indices[t+3]=k;indices[t+4]=k+2;indices[t+5]=k+3;
            }
            var mesh=new Mesh{name="Отделение • продукты удара",vertices=corners,triangles=indices};
            mesh.SetUVs(0,seeds);
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*24);
            mesh.UploadMeshData(true);
            return mesh;
        }

        void PresentBurst(LooseSection bit,Quaternion inverse,ref int used)
        {
            var hit=bit.Breakup.Target==ContactTarget.None?bit.Strike:bit.Breakup;
            if(hit.Target==ContactTarget.None || used>=12 || bit.Fragment && bit.Breakup.Target==ContactTarget.None)return;
            bool fuel=hit.Ignited,water=hit.Target==ContactTarget.Sea;
            if(!hit.Ruptured && (!water || hit.Speed<2))return;
            double seconds=(double)(Snapshot.Instant.Total-hit.Time.Total);
            double duration=fuel?3.9:water?2.45:1.55;
            if(seconds<0 || seconds>=duration)return;
            var world=Snapshot[earth];
            bool landed=water || hit.Target==ContactTarget.Rock;
            double3 centre=bit.State.Position,up=hit.Normal;
            if(landed)
            {
                var old=BodyRotation.At(world.Body,hit.Time);
                var turn=math.mul(world.Rotation.Axes,math.transpose(old.Axes));
                centre=math.mul(turn,hit.Position);
                up=math.mul(turn,up);
            }
            float size=(float)math.clamp(.43+.083*math.pow(hit.Energy/500,.34)+
                (fuel?.32*math.pow(hit.Fuel,.3333):0),.55,7);
            var position=world.Position-Eye.Global+centre;
            if(math.lengthsq(position)>1e8*size*size)return;
            if(!burstGeometry)
            {
                burstGeometry=ImpactCloud();
                burstPaint=new Material(Resources.Load<Shader>("SectionBurst")){name="Отделение • выброс"};
                burstParams=new MaterialPropertyBlock();
            }
            if(used==impactBursts.Count)
                impactBursts.Add(Model("Всплеск и разрыв",burstGeometry,burstPaint).GetComponent<MeshRenderer>());
            var effect=impactBursts[used++];
            if(!effect.gameObject.activeSelf)effect.gameObject.SetActive(true);
            var tr=effect.transform;
            tr.localScale=Vector3.one*size;
            tr.SetLocalPositionAndRotation(inverse*Float(position),
                inverse*Quaternion.FromToRotation(Vector3.up,Float(up)));
            burstParams.SetVector(BurstId,new Vector4((float)seconds,(float)(seconds/duration),size,
                (bit.Parts[0].id*31%97)*.01f));
            burstParams.SetVector(BurstPaletteId,new Vector4(fuel?1:0,water?1:0,landed?1:0,
                options.Dust==EffectDetail.Performance?0:1));
            effect.SetPropertyBlock(burstParams);
        }

        void HideBursts(int used)
        {
            for(int i=used;i<VisibleImpacts;i++)impactBursts[i].gameObject.SetActive(false);
            VisibleImpacts=used;
        }

        void ClearBursts()
        {
            HideBursts(0);
            foreach(var effect in impactBursts)Destroy(effect.gameObject);
            impactBursts.Clear();
            if(burstPaint)Destroy(burstPaint);
            if(burstGeometry)Destroy(burstGeometry);
            burstPaint=null;burstGeometry=null;
        }
    }
}
