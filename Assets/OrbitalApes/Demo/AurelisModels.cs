using System;
using Watch=System.Diagnostics.Stopwatch;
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
                if (i==0) hues[i]=Mathf.CorrelatedColorTemperatureToRGB((float)Catalogue.StarTemperature).gamma;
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
                path.positionCount=samples.Length;
                path.widthMultiplier=1.65f;
            }
            night=Paint(9,Color.white);
            quad=new Mesh {name="Aurelis • background"};
            quad.vertices=new[]{new Vector3(-1,-1),new Vector3(1,-1),new Vector3(-1,1),new Vector3(1,1)};
            quad.triangles=new[]{0,2,1,1,2,3};
            quad.RecalculateNormals();
            sky=Model("Survey sky",quad,night);
        }

        public double PathUs { get; private set; }
        public double HighlightUs { get; private set; }
        public double PathBuildUs { get; private set; }
        int highlighted=-1;
        double previousRange;
        double2 previousCentre;
        int previousLayer=-1;
        static readonly int Tint=Shader.PropertyToID("_Tint");
        readonly Vector3[] samples=new Vector3[1440];

        // Build only when changing primary or view. Pan, follow and zoom reuse the polyline.
        void BuildPaths()
        {
            long start=Watch.GetTimestamp();
            for(int i=1;i<tracks.Length;i++)
            {
                if (i==MapParent || !InChart(i)) continue;
                for(int j=0;j<samples.Length;j++)
                {
                    var p=Chart.Project(Catalogue[i].Orbit.Point(j*2*Math.PI/samples.Length))*(500/Chart.Fit);
                    samples[j]=new Vector3((float)p.x,(float)p.y,1250);
                }
                tracks[i].SetPositions(samples);
            }
            previousLayer=highlighted=-1;
            previousRange=0;
            PathBuildUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }

        void UpdatePaths()
        {
            long start=Watch.GetTimestamp();
            Chart.Track(Snapshot);
            var offset=Chart.ToChart(default);
            bool move=previousRange!=Chart.Range || !previousCentre.Equals(Chart.Centre);
            bool layers=(int)Chart.Layers!=previousLayer;
            if (move || layers)
            {
                var scale=new Vector3((float)(Chart.Fit/Chart.Range),(float)(Chart.Fit/Chart.Range),1);
                var pos=new Vector3((float)offset.x,(float)offset.y,0);
                for(int i=1;i<tracks.Length;i++)
                {
                    if (layers) tracks[i].enabled=Chart.Shows(ChartLayers.Orbits) && i!=MapParent && InChart(i);
                    if (move && i!=MapParent && InChart(i))
                    {
                        tracks[i].transform.localScale=scale;
                        tracks[i].transform.localPosition=pos;
                    }
                }
                previousLayer=(int)Chart.Layers;
                previousRange=Chart.Range;
                previousCentre=Chart.Centre;
            }
            long style=Watch.GetTimestamp();
            if (highlighted!=Selected)
            {
                for(int i=1;i<tracks.Length;i++)
                {
                    bool moon=Catalogue[i].Parent>0;
                    tracks[i].widthMultiplier=i==Selected ? 2.6f : moon ? 1.75f : 1.55f;
                    ink[i].SetColor(Tint,i==Selected ? Mint :
                        Color.Lerp(new Color(.115f,.18f,.25f),hues[i],moon ? .71f : .56f));
                }
                highlighted=Selected;
            }
            PathUs=(style-start)*1e6/Watch.Frequency;
            HighlightUs=(Watch.GetTimestamp()-style)*1e6/Watch.Frequency;
        }

        public static double ProjectDistance(double d)
        {
            const double bound=170000000;
            return d<=bound ? d : bound+60000000*(1-bound/d);
        }

        void ProjectVisuals()
        {
            Visible=0;
            PathUs=HighlightUs=0;
            night.SetFloat("_Kind",IsMap ? 10 : 9);
            if (IsMap) UpdatePaths();
            else if (previousLayer>=0)
            {
                for(int j=1;j<tracks.Length;j++) tracks[j].enabled=false;
                previousLayer=-1;
            }
            var sun=Snapshot[0].Position;
            var light=Float(math.normalize(sun-home.Global));
            // Cosine of the zenith angle at limb contact = ±sin(angular radius).
            var key=new Vector4(light.x,light.y,light.z,(float)(Catalogue[0].Radius/math.distance(sun,home.Global)));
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
                bool visible=enabledHere && (!IsMap || Chart.Shows(ChartLayers.Bodies));
                if (model.gameObject.activeSelf!=visible) model.gameObject.SetActive(visible);
                if (!enabledHere) continue;
                if (visible) Visible++;
                if (i==earth)
                {
                    var renderer=model.GetComponent<MeshRenderer>();
                    var material=IsMap ? paints[i] : farAtlas;
                    if (renderer.sharedMaterial!=material) renderer.sharedMaterial=material;
                }
                if (IsMap)
                {
                    var p=Chart.ToChart(Chart.Point(Snapshot,i));
                    model.localRotation=Quaternion.identity;
                    paints[i].SetVector(SunOS,Vector4.zero);
                    float radius=(float)(state.Body.Radius*500/Chart.Range);
                    if (!Chart.Physical)
                    {
                        bool cluster=Mode==ObservatoryMode.System && Chart.Range>InnerLimit*5;
                        bool inner=cluster && i!=MapParent && state.Body.Orbit.A<InnerLimit;
                        radius=Mathf.Max(radius,inner ? 3f : i==MapParent ? (cluster?7:16) : i==Selected ? 11 : 8);
                    }
                    model.localPosition=new Vector3((float)p.x,(float)p.y,i==Selected ? 950 : 1000);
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
