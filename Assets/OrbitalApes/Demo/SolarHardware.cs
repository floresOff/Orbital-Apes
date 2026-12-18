using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // One stationary root in the ship mesh. The yoke, slide and eight rigid
    // faces only need separate draws during a fold. A tracking wing can turn
    // as one rigid mesh. Both endpoints are shared by all copies on the ship.
    internal static class SolarHardware
    {
        public const int Pieces=WingDrive.Leaves+2;
        public static Mesh Source(string suffix="")=>Resources.Load<Mesh>("HardwareS8"+suffix);
        public static Mesh Component(int index)=>Source(index switch
        {
            0=>"Rotor", 1=>"Guide", _=>index%2==0?"A":"B"
        });

        public static void Offset(int index,double pitch,double angle,double slider,out V position,out Quaternion q)
        {
            position=V.zero;q=Quaternion.identity;
            if(index==0)return;
            if(index==1){position=V.forward*(float)slider;return;}
            int panel=index-2;
            position=V.right*(float)(WingDrive.Foot+(panel+.5)*pitch);
            q=Quaternion.AngleAxis((panel%2==0?-1:1)*(float)angle*Mathf.Rad2Deg,V.up);
        }

        public static Mesh Fixed(bool open,bool mount=false)
        {
            var set=new CombineInstance[Pieces+(mount?1:0)];
            for(int i=0;i<Pieces;i++)
            {
                Offset(i,2*(open?WingDrive.HalfWidth:WingDrive.Offset),open?0:System.Math.PI/2,
                    open?WingDrive.Offset:-WingDrive.HalfWidth,out var p,out var q);
                set[i]=new CombineInstance{mesh=Component(i),transform=Matrix4x4.TRS(p,q,V.one)};
            }
            if(mount)set[Pieces]=new CombineInstance{mesh=Source(),transform=Matrix4x4.identity};
            var mesh=new Mesh{name=open?"S8 • Свет":"S8 • Укладка",indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(set);
            return mesh;
        }
    }

    public sealed partial class AurelisView
    {
        sealed class ArrayModel
        {
            public int Part;
            public Transform Root;
            public MeshFilter Solid;
            public Transform[] Faces;
            public Mesh[] Geometry;
            public bool Spreading;
            public void Pick(PartRay hit)
            {
                if(!Root.gameObject.activeInHierarchy)return;
                if(!Spreading){hit.Try(Part,Solid.sharedMesh,Solid.transform.worldToLocalMatrix);return;}
                for(int i=0;i<Faces.Length;i++)hit.Try(Part,Geometry[i],Faces[i].worldToLocalMatrix);
            }
        }

        readonly List<ArrayModel> sails=new();
        Mesh foldedArray,trackingArray;

        void ReleaseArrays()
        {
            foreach(var item in sails)if(item.Root)Destroy(item.Root.gameObject);
            sails.Clear();
            if(foldedArray)Destroy(foldedArray);
            if(trackingArray)Destroy(trackingArray);
            foldedArray=trackingArray=null;
        }

        void DrawWing(int slot,VehiclePart p,V origin,WingDrive drive)
        {
            if(!foldedArray)foldedArray=SolarHardware.Fixed(false);
            if(slot==sails.Count)
            {
                var t=new GameObject("S8 • Луч").transform;
                t.SetParent(satellite,false);
                var solid=Model("S8 • Секции",foldedArray,flightKit.Paint);
                solid.SetParent(t,false);
                sails.Add(new ArrayModel{Root=t,Solid=solid.GetComponent<MeshFilter>()});
            }
            var m=sails[slot];
            m.Part=p.id;
            if(!m.Root.gameObject.activeSelf)m.Root.gameObject.SetActive(true);
            m.Root.SetLocalPositionAndRotation(p.position-origin,p.rotation*Quaternion.AngleAxis(
                (float)drive.Roll*Mathf.Rad2Deg,V.right));
            double f=drive.Spread;
            bool separate=f>0 && f<1;
            if(!separate)
            {
                if(f==1 && !trackingArray)trackingArray=SolarHardware.Fixed(true);
                var joined=f==1?trackingArray:foldedArray;
                if(m.Solid.sharedMesh!=joined)m.Solid.sharedMesh=joined;
            }
            else
            {
                double step=drive.Pitch,angle=drive.HalfAngle,slide=drive.Slider;
                if(m.Faces==null)
                {
                    m.Geometry=new Mesh[SolarHardware.Pieces];
                    m.Faces=new Transform[m.Geometry.Length];
                    for(int i=0;i<m.Faces.Length;i++)
                    {
                        m.Geometry[i]=SolarHardware.Component(i);
                        var t=Model(i==0?"S8 • Вращатель":i==1?"S8 • Ползун":"S8 • Секция "+(i-1),m.Geometry[i],flightKit.Paint);
                        t.SetParent(m.Root,false);
                        m.Faces[i]=t;
                    }
                }
                for(int i=0;i<m.Faces.Length;i++)
                {
                    SolarHardware.Offset(i,step,angle,slide,out var t,out var q);
                    m.Faces[i].SetLocalPositionAndRotation(t,q);
                }
            }
            if(separate==m.Spreading)return;
            m.Spreading=separate;
            m.Solid.gameObject.SetActive(!separate);
            foreach(var face in m.Faces)face.gameObject.SetActive(separate);
        }

        void ProjectArrays(VehicleStage stage)
        {
            int active=0;
            if(Payload!=null && !Payload.Broken && !ContactFlight.Recovery.Detached)
                for(int i=0;i<Payload.Bus.Parts.Count;i++)
                {
                    var p=Payload.Bus.Parts[i];
                    if(p.kind==ModuleKind.SolarWing && Payload.Bus.Wing(p.id) is { } drive)
                        DrawWing(active++,p,stage.AxisOrigin,drive);
                }
            for(int i=active;i<sails.Count;i++)
                if(sails[i].Root.gameObject.activeSelf)sails[i].Root.gameObject.SetActive(false);
        }
    }
}
