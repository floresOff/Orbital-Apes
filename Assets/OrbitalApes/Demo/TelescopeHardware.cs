using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    // One closed mesh for catalogue, editor and ghosts.
    // The flight representation keeps exactly six moving meshes per bay,
    // reusing the imported data and the craft's existing material.
    static class TelescopeHardware
    {
        public static readonly string[] Names={"Lid","LidB","Slide","Shoe","Fork","Tube"};
        public static Mesh Source(string suffix="")=>Resources.Load<Mesh>("OpticO4"+suffix);

        // Shared by active hardware and a disconnected, unpowered bay.
        public static void Offset(int index,OpticalBay mechanism,Quaternion aim,out Vector3 position,out Quaternion q)
        {
            position=Vector3.zero;
            q=Quaternion.identity;
            if(index<2)
            {
                float slide=(float)(mechanism.Shutter*OpticalBay.ShutterDegrees);
                q=Quaternion.AngleAxis(index==0?-slide:slide,Vector3.up);
                return;
            }
            position=Vector3.right*(float)mechanism.Rail*(index==2?.654f:(float)OpticalBay.Stroke);
            if(index==4)
            {
                var direction=aim*Vector3.up;
                float yaw=Mathf.Atan2(-direction.z,direction.x)*Mathf.Rad2Deg;
                q=Quaternion.AngleAxis(yaw,Vector3.up);
            }
            if(index==5)q=aim;
        }

        public static Quaternion Park(OpticalBay b)=>Quaternion.AngleAxis((float)(b.Tilt*OpticalBay.ParkTilt),Vector3.back);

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
                for(int j=0;j<Pieces.Length;j++)
                {
                    TelescopeHardware.Offset(j,mechanism,aim,out var position,out var q);
                    Pieces[j].SetLocalPositionAndRotation(position,q);
                }
            }
        }

        readonly List<BayModel> bayModels=new();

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
                    var parked=TelescopeHardware.Park(b);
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
        }
    }
}
