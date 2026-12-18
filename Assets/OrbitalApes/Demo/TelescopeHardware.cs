using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    // One closed mesh for catalogue, editor, ghosts and detached hardware.
    // The flight representation keeps exactly six moving meshes per bay,
    // reusing the imported data and the craft's existing material.
    static class TelescopeHardware
    {
        public static readonly string[] Names={"Lid","LidB","Slide","Shoe","Fork","Tube"};
        public static Mesh Source(string suffix="")=>Resources.Load<Mesh>("OpticO4"+suffix);

        public static Mesh Stowed()
        {
            var set=new CombineInstance[1+Names.Length];
            for(int i=0;i<set.Length;i++)
                set[i]=new CombineInstance{mesh=Source(i==0?"":Names[i-1]),transform=Matrix4x4.identity};
            var mesh=new Mesh{name="O4 • Створки закрыты"};
            mesh.CombineMeshes(set);
            return mesh;
        }
    }

    public sealed partial class AurelisView
    {
        sealed class BayModel
        {
            public int Part;
            public Transform Root;
            public readonly Transform[] Pieces=new Transform[TelescopeHardware.Names.Length];
            public Transform Tube=>Pieces[5];

            public void Pose(VehiclePart p,Vector3 origin,OpticalBay mechanism,Quaternion aim)
            {
                Part=p.id;
                Root.SetLocalPositionAndRotation(p.position-origin,p.rotation);
                Root.gameObject.SetActive(true);
                float slide=(float)(mechanism.Shutter*OpticalBay.ShutterDegrees);
                Pieces[0].localRotation=Quaternion.AngleAxis(-slide,Vector3.up);
                Pieces[1].localRotation=Quaternion.AngleAxis(slide,Vector3.up);
                var axis=Vector3.right*(float)mechanism.Rail;
                var pivot=axis*(float)OpticalBay.Stroke;
                Pieces[2].localPosition=axis*.654f;
                Pieces[3].localPosition=pivot;
                var direction=aim*Vector3.up;
                float yaw=Mathf.Atan2(-direction.z,direction.x)*Mathf.Rad2Deg;
                Pieces[4].SetLocalPositionAndRotation(pivot,Quaternion.AngleAxis(yaw,Vector3.up));
                Tube.SetLocalPositionAndRotation(pivot,aim);
            }
        }

        readonly List<BayModel> bayModels=new();
        readonly List<int> wingOwners=new();

        void ProjectBays(VehicleStage stage)
        {
            int active=0;
            if(Payload!=null && !Payload.Broken && !ContactFlight.Recovery.Detached)
                for(int i=0;i<Payload.Bus.Parts.Count;i++)
                {
                    var p=Payload.Bus.Parts[i];
                    if(p.kind!=K.Reflector || Payload.Bus.Bay(p.id) is not { } b)continue;
                    if(active==bayModels.Count)
                    {
                        var bay=new BayModel{Root=new GameObject("O4 • Каретка").transform};
                        bay.Root.SetParent(satellite,false);
                        for(int j=0;j<bay.Pieces.Length;j++)
                        {
                            string suffix=TelescopeHardware.Names[j];
                            var t=Model("O4 • "+suffix,TelescopeHardware.Source(suffix),flightKit.Paint);
                            t.SetParent(bay.Root,false);
                            bay.Pieces[j]=t;
                        }
                        bayModels.Add(bay);
                    }
                    var parked=Quaternion.AngleAxis((float)(b.Tilt*OpticalBay.ParkTilt),Vector3.back);
                    if(FinderActive && opticId==p.id && b.Working && !b.Moving)
                        SightLine(p,out parked,out _,out _);
                    bayModels[active++].Pose(p,stage.AxisOrigin,b,parked);
                }
            for(int i=active;i<bayModels.Count;i++)bayModels[i].Root.gameObject.SetActive(false);
        }

        void ReleaseMechanisms()
        {
            foreach(var bay in bayModels)if(bay.Root)Destroy(bay.Root.gameObject);
            bayModels.Clear();
            wingOwners.Clear();
        }
    }
}
