using System;
using UnityEngine;
using UnityEngine.Rendering;
using OrbitalApes.Celestial;

namespace OrbitalApes.Demo
{
    // One skin, a few rigid meshes and two material vectors. The same
    // identity drives the portrait, hatch, in-flight feed and EVA.
    internal static class CrewAppearance
    {
        static readonly string[] Gear={"","Orbit","Tape","Headset","Brow","Ski","Scout","Orbit"};
        static readonly Vector4[] Fur={
            new(1,1,1,0),new(.48f,.78f,1.28f,1),new(2.38f,1.72f,.91f,1),new(.62f,.70f,.68f,1),
            new(2.03f,3.8f,6.1f,1),new(2.49f,3.45f,3.4f,1),new(1.48f,.94f,.65f,1),new(.95f,1.57f,2.38f,1)};
        static readonly Vector4[] Eye={
            new(.29f,.089f,.023f),new(.09f,.36f,.42f),new(.18f,.32f,.11f),new(.52f,.21f,.02f),
            new(.20f,.30f,.50f),new(.065f,.24f,.20f),new(.36f,.20f,.06f),new(.08f,.18f,.41f)};
        static readonly Vector4[] Harness={
            new(.04f,.05f,.54f),new(.012f,.28f,.29f),new(.17f,.042f,.32f),new(.43f,.036f,.042f),
            new(.055f,.14f,.41f),new(.028f,.19f,.12f),new(.012f,.19f,.4f),new(.31f,.066f,.024f)};
        internal static void Fit(ChipRig rig,int index,int layer)
        {
            if(index==0)return;
            if((uint)index>=64)throw new ArgumentOutOfRangeException(nameof(index));
            int tone=index%8,style=index/8;
            var iris=Eye[tone];
            iris.w=1+(index%3);
            var fur=Fur[tone];
            fur.w=1;
            rig.Cloth.SetVector("_Fur",fur);
            rig.Cloth.SetVector("_Iris",iris);
            rig.Cloth.SetVector("_Strap",Harness[tone]);
            if(style==0)return;
            Mount(rig,Gear[style],rig.Helmet.transform,layer);
            if(style==7)Mount(rig,"Headset",rig.Helmet.transform,layer);
        }

        internal static MeshRenderer Mount(ChipRig rig,string name,Transform socket,int layer)
        {
            var kit=Resources.Load<GameObject>("CadetGear");
            var mesh=kit.transform.Find(name).GetComponent<MeshFilter>().sharedMesh;
            var item=new GameObject("Crew • "+name,typeof(MeshFilter),typeof(MeshRenderer)){layer=layer};
            item.transform.SetParent(socket,false);
            item.GetComponent<MeshFilter>().sharedMesh=mesh;
            var face=item.GetComponent<MeshRenderer>();
            face.sharedMaterial=rig.Hardware;
            face.shadowCastingMode=ShadowCastingMode.Off;
            face.receiveShadows=false;
            return face;
        }
    }

    public sealed partial class AurelisView
    {
        Astronaut OnBoard
        {
            get
            {
                if(Career==null || !Career.OwnsFlight(programTicket))return default;
                int id=Career.Current.pilot;
                return Career.Crew.Member(id<0?CrewRoster.Founder:id);
            }
        }
        string CallSign=>OnBoard.First??"Чип";
        string CrewName=>OnBoard.Name??"Чип";
    }
}
