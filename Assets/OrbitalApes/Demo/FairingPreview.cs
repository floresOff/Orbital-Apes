using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VehicleDisplay
    {
        sealed class CoverPart
        {
            public MeshRenderer View;
            public MeshFilter Filter;
            public VehiclePart Panel;
        }
        readonly List<CoverPart> previewSkins=new();
        readonly HashSet<string> requiredShapes=new();
        int inspectingDeck;
        float spread;
        bool inside;
        public int VisiblePanels
        {
            get
            {
                int count=0;
                foreach(var item in previewSkins)if(item.View.enabled)count++;
                return count;
            }
        }

        void FitShells(VehicleDrawing drawing)
        {
            requiredShapes.Clear();
            int i=0;
            foreach(var part in drawing.parts)
            {
                if(!FairingProfile.IsBase(part))continue;
                var skin=new FairingProfile(part,drawing.parts);
                requiredShapes.Add(skin.Key);
                foreach(var p in skin.Leaves)
                {
                    if(i==previewSkins.Count)
                    {
                        var obj=new GameObject("N2 • створка",typeof(MeshFilter),typeof(MeshRenderer));
                        obj.transform.SetParent(Root,false);
                        var view=obj.GetComponent<MeshRenderer>();
                        view.sharedMaterial=Kit.Paint;
                        previewSkins.Add(new CoverPart{View=view,Filter=obj.GetComponent<MeshFilter>()});
                    }
                    var piece=previewSkins[i++];
                    piece.Panel=p;
                    piece.Filter.sharedMesh=Kit.Skin(p.Leaf);
                }
            }
            for(int j=previewSkins.Count-1;j>=i;j--)
            {
                var old=previewSkins[j].View;
                old.enabled=false;
                Object.Destroy(old.gameObject);
                previewSkins.RemoveAt(j);
            }
            Kit.RetainSkins(requiredShapes);
        }

        // A temporary view in the editor never moves the attachment, alters
        // the plan or changes mass. Selecting a covered device reveals it.
        public void OpenSkin(int id,float amount=0,bool hide=false)
        {
            if(inspectingDeck==id && Mathf.Approximately(spread,amount) && inside==hide)return;
            inspectingDeck=id;spread=amount;inside=hide;
            PlaceShells();
        }

        void PlaceShells(HashSet<int> gone=null,HashSet<int> released=null)
        {
            foreach(var piece in previewSkins)
            {
                var p=piece.Panel;
                var shell=p.Leaf.Skin;
                bool edit=p.parent==inspectingDeck;
                bool off=gone!=null?gone.Contains(p.parent) || gone.Contains(p.id):
                    edit?inside:shell.Covers(selected);
                piece.View.enabled=!off;
                if(off)continue;
                float t=edit?spread:0;
                var turn=Quaternion.AngleAxis(-12*t,V.forward);
                var rotation=p.rotation*turn;
                var shift=p.rotation*(V.right*(shell.Radius*.86f*t)+V.up*(.1f*t));
                piece.View.transform.SetLocalPositionAndRotation(p.position+shift,rotation);
                Kit.Select(piece.View,released!=null && (released.Contains(p.parent) || released.Contains(p.id))?3:
                    shell.Tight?3:!edit && p.parent==selected?1:0);
            }
        }

        internal int PickSkin(Ray ray,float closest,int fallback)
        {
            if(previewSkins.Count==0)return fallback;
            var test=new PartRay(ray);
            foreach(var piece in previewSkins)
            {
                if(!piece.View.enabled)continue;
                var p=piece.Panel;
                test.Try(p.parent,piece.Filter.sharedMesh,Matrix4x4.TRS(p.position,p.rotation,V.one).inverse);
            }
            return test.Range<closest?test.Id:fallback;
        }
    }
}
