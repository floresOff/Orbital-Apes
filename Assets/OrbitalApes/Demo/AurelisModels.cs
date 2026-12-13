using System;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        Transform[] models;
        LineRenderer[] tracks;
        Material[] paints, ink;
        Mesh globe, quad;
        Material farAtlas, nearAtlas, sourceAtlas, night;
        MeshRenderer sourceGlobe;
        static readonly int SunWS=Shader.PropertyToID("_SunWS"), SunOS=Shader.PropertyToID("_SunOS");

        static Vector3 Float(double3 v) => (Vector3)(float3)v;
        static Quaternion Orient(double3x3 r) => Quaternion.LookRotation(Float(r.c2),Float(r.c1));
        Transform sky;
        Transform layer;
        Color[] hues;

        static (int kind,string colour) Palette(string id) => id switch
        {
            "aurelis" => (3,"ffca73"), "ignis" => (0,"ed8655"), "vespera" => (2,"ffdc99"),
            "elyria" => (0,"4ee6cc"), "rubis" => (0,"e37962"), "titanor" => (1,"f7bd83"),
            "kronos" => (1,"f4daac"), "nerea" => (2,"629ff4"), "nox" => (0,"b4a1ef"),
            "pyros" => (0,"ed9442"), "phobris" => (0,"bd8364"), "mira" => (2,"e89d56"),
            "selena" => (0,"ddd5c1"), _ => (0,"a1d6ea")
        };

        Material Paint(int kind,Color color)
        {
            var m=new Material(preview);
            m.SetFloat("_Kind",kind);
            m.SetColor("_Tint",color);
            return m;
        }

        Transform Model(string label,Mesh mesh,Material mat)
        {
            var go=new GameObject(label);
            go.transform.SetParent(layer,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.sharedMaterial=mat;
            return go.transform;
        }

        void CreateVisuals()
        {
            layer=new GameObject("Aurelis • projected space").transform;
            layer.SetParent(transform,false);
            int n=Catalogue.Count;
            models=new Transform[n]; paints=new Material[n]; ink=new Material[n];
            hues=new Color[n]; tracks=new LineRenderer[n];
            globe=new Mesh {name="Aurelis • shared sphere"};
            CubeSphere.Build(globe,1,44);
            sourceGlobe=elyria.GetComponent<MeshRenderer>();
            sourceAtlas=sourceGlobe.sharedMaterial;
            sourceGlobe.sharedMaterial=nearAtlas=new Material(sourceAtlas);
            farAtlas=new Material(sourceAtlas);
            farAtlas.SetFloat("_View",12);
            farAtlas.SetTexture("_Atlas",elyria.Atlas.map);
            for (int i=0;i<n;i++)
            {
                var info=Palette(Catalogue[i].Id);
                ColorUtility.TryParseHtmlString("#"+info.colour,out hues[i]);
                paints[i]=Paint(info.kind,hues[i]);
                models[i]=Model(Catalogue[i].Name,globe,paints[i]);
                if (i==0) continue;
                var go=new GameObject("Orbit • "+Catalogue[i].Id);
                go.transform.SetParent(layer,false);
                var path=tracks[i]=go.AddComponent<LineRenderer>();
                path.shadowCastingMode=ShadowCastingMode.Off;
                path.receiveShadows=false;
                path.sharedMaterial=ink[i]=Paint(8,Color.Lerp(new Color(.05f,.095f,.145f),hues[i],.44f));
                path.useWorldSpace=false;
                path.loop=true;
                path.positionCount=360;
                path.widthMultiplier=1.65f;
            }
            night=Paint(9,Color.white);
            quad=new Mesh {name="Aurelis • background"};
            quad.vertices=new[]{new Vector3(-1,-1),new Vector3(1,-1),new Vector3(-1,1),new Vector3(1,1)};
            quad.triangles=new[]{0,2,1,1,2,3};
            quad.RecalculateNormals();
            sky=Model("Survey sky",quad,night);
        }

        double3x3 Plane => MapParent==0 ? KeplerOrbit.Plane : Catalogue[MapParent].Equator;

        Vector3 Chart(double3 v,float z)
        {
            var plane=Plane;
            return new Vector3((float)(math.dot(v,plane.c0)*500/mapRange),
                (float)(math.dot(v,plane.c1)*500/mapRange),z);
        }

        void BuildPaths()
        {
            for(int i=1;i<tracks.Length;i++)
                if (i!=MapParent && InChart(i))
                    for(int j=0;j<360;j++)
                        tracks[i].SetPosition(j,Chart(Catalogue[i].Orbit.Point(j*Math.PI/180),1250));
        }

        public static double ProjectDistance(double d)
        {
            const double bound=170000000;
            return d<=bound ? d : bound+60000000*(1-bound/d);
        }

        void ProjectVisuals()
        {
            Visible=0;
            var sun=Snapshot[0].Position;
            var light=Float(math.normalize(sun-home.Global));
            var key=new Vector4(light.x,light.y,light.z,1);
            nearAtlas.SetVector(SunWS,key);
            farAtlas.SetVector(SunWS,key);
            float skyDepth=lens.farClipPlane*.94f;
            float height=IsMap ? 500 : skyDepth*Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
            sky.localPosition=Vector3.forward*skyDepth;
            sky.localScale=new Vector3(height*lens.aspect,height,1);
            var inverse=Quaternion.Inverse(transform.rotation);
            for(int i=0;i<models.Length;i++)
            {
                var state=Snapshot[i];
                var model=models[i];
                bool enabledHere=IsMap ? InChart(i) : i!=earth || !Near;
                if (i>0) tracks[i].enabled=IsMap && i!=MapParent && enabledHere;
                if (model.gameObject.activeSelf!=enabledHere) model.gameObject.SetActive(enabledHere);
                if (!enabledHere) continue;
                Visible++;
                if (i==earth)
                {
                    var renderer=model.GetComponent<MeshRenderer>();
                    var material=IsMap ? paints[i] : farAtlas;
                    if (renderer.sharedMaterial!=material) renderer.sharedMaterial=material;
                }
                if (IsMap)
                {
                    model.localPosition=Chart(state.Relative.Position,1000);
                    if (i==MapParent) model.localPosition=Vector3.forward*1000;
                    model.localRotation=Quaternion.identity;
                    paints[i].SetVector(SunOS,Vector4.zero);
                    float radius=i==MapParent ? 18 : (i==Selected ? 12 : 8);
                    if (Mode==ObservatoryMode.System && i!=0 && state.Body.Orbit.A<2*Au)
                    {
                        radius=2.5f;
                        model.localPosition+=Vector3.back*35;
                    }
                    model.localScale=Vector3.one*radius;
                }
                else
                {
                    var delta=state.Position-Eye.Global;
                    double d=math.max(math.length(delta),1);
                    double scale=ProjectDistance(d)/d;
                    model.localPosition=inverse*(Vector3)(float3)(delta*scale);
                    model.localScale=Vector3.one*(float)(state.Body.Radius*scale);
                    model.localRotation=inverse*Orient(state.Rotation.Axes);
                    if (i!=0 && i!=earth)
                    {
                        var dir=Float(math.mul(math.transpose(state.Rotation.Axes),math.normalize(sun-state.Position)));
                        paints[i].SetVector(SunOS,new Vector4(dir.x,dir.y,dir.z,1));
                    }
                }
            }
        }

        void ReleaseVisuals()
        {
            if (layer) Destroy(layer.gameObject);
            if (paints!=null) foreach(var m in paints) if (m) Destroy(m);
            if (ink!=null) foreach(var m in ink) if (m) Destroy(m);
            if (night) Destroy(night);
            if (sourceGlobe && sourceGlobe.sharedMaterial==nearAtlas) sourceGlobe.sharedMaterial=sourceAtlas;
            if (nearAtlas) Destroy(nearAtlas);
            if (farAtlas) Destroy(farAtlas);
            if (quad) Destroy(quad);
            if (globe) Destroy(globe);
        }
    }
}
