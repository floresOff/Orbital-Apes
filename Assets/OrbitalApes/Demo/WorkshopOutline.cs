using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Demo
{
    internal sealed partial class VehicleDisplay
    {
        readonly List<MeshRenderer> markedInBay=new();
        Material outline;

        // Only the hot command renders an extra silhouette. Its actual fitted
        // engine shrouds and fairing leaves already have the right transforms.
        void MarkInBay(ICollection<int> ids)
        {
            markedInBay.Clear();
            foreach(var pair in objects)
            {
                bool active=ids!=null && ids.Contains(pair.Key);
                Kit.Select(pair.Value,active?2:pair.Key==selected?1:0);
                if(active)markedInBay.Add(pair.Value);
            }
            PlaceShells();
            if(ids==null)return;
            foreach(var piece in previewSkins)
                if(piece.View.enabled && ids.Contains(piece.Panel.parent))
                {
                    if(!piece.Panel.Leaf.Skin.Tight)Kit.Select(piece.View,2);
                    markedInBay.Add(piece.View);
                }
        }

        public void TraceCommand(Camera lens,int pointed)
        {
            if(rehearsal || !Root.gameObject.activeInHierarchy)return;
            MeshRenderer underCursor=null;
            if(markedInBay.Count==0 && (pointed==0 || !objects.TryGetValue(pointed,out underCursor)))return;
            if(!outline)
            {
                outline=new Material(Resources.Load<Shader>("WorkshopRim")){name="Цех • команда ступени"};
                outline.SetColor("_Tint",OaTheme.Focus);
            }
            var options=new RenderParams(outline){camera=lens,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off};
            void Rim(MeshRenderer r)
            {
                if(!r || !r.enabled || !r.gameObject.activeInHierarchy)return;
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                if(!mesh)return;
                options.layer=r.gameObject.layer;
                options.worldBounds=r.bounds;
                Graphics.RenderMesh(options,mesh,0,r.localToWorldMatrix);
            }
            if(underCursor)
            {
                Rim(underCursor);
                foreach(var piece in previewSkins)
                    if(piece.Panel.parent==pointed)Rim(piece.View);
            }
            else foreach(var r in markedInBay)Rim(r);
        }

        public void EndCommandHover()
        {
            if(markedInBay.Count>0 && !rehearsal)MarkInBay(null);
        }
    }
}
