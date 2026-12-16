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
        [SerializeField] SpaceQuality spaceQuality=SpaceQuality.High;
        public AurelisStarRenderer Star { get; private set; }
        public void SetSpaceQuality(SpaceQuality q)
        {
            spaceQuality=q;
            Star?.Configure(q);
        }

        // Surface quality is deliberately independent of weather and astronomy.
        public SpaceQuality GroundQuality {get;private set;}=SpaceQuality.High;
        public void SetGroundQuality(SpaceQuality q)
        {
            if((uint)q>2) throw new ArgumentOutOfRangeException(nameof(q));
            GroundQuality=q;
            if(nearAtlas) nearAtlas.SetFloat("_SurfaceTier",1+(int)q);
            if(farAtlas) farAtlas.SetFloat("_SurfaceTier",1+(int)q);
        }

        CelestialSnapshot litFrame;
        StellarLight[] lightSamples;
        internal StellarLight IncidentLight(int body)
        {
            lightSamples??=new StellarLight[Catalogue.Count];
            if(litFrame!=Snapshot)
            {
                Array.Clear(lightSamples,0,lightSamples.Length);
                litFrame=Snapshot;
            }
            ref var light=ref lightSamples[body];
            if(light.Distance==0) light=new StellarLight(Snapshot,Snapshot[body].Position,body,false);
            return light;
        }

        Transform[] models;
        MeshRenderer[] tracks;
        readonly Mesh[] ribbons=new Mesh[6];
        TrajectorySegment[] paths;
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
            hues=new Color[n]; tracks=new MeshRenderer[n];
            paths=new TrajectorySegment[n];
            long timer=Watch.GetTimestamp();
            var ribbon=Resources.Load<Shader>("OrbitRibbon");
            for (int j=0;j<ribbons.Length;j++) ribbons[j]=Ribbon(64<<j);
            PathBuildUs=(Watch.GetTimestamp()-timer)*1e6/Watch.Frequency;
            globe=new Mesh {name="Aurelis • shared sphere"};
            CubeSphere.Build(globe,1,44);
            sourceGlobe=elyria.GetComponent<MeshRenderer>();
            sourceAtlas=sourceGlobe.sharedMaterial;
            sourceGlobe.sharedMaterial=nearAtlas=new Material(sourceAtlas);
            farAtlas=new Material(sourceAtlas);
            farAtlas.SetFloat("_View",12);
            SetGroundQuality(GroundQuality);
            farAtlas.SetTexture("_Atlas",elyria.Atlas.map);
            for (int i=0;i<n;i++)
            {
                var info=Palette(Catalogue[i].Id);
                ColorUtility.TryParseHtmlString("#"+info.colour,out hues[i]);
                if (i==0) hues[i]=Mathf.CorrelatedColorTemperatureToRGB((float)Catalogue.StarTemperature).gamma;
                paints[i]=i==0 ? new Material(Resources.Load<Shader>("AurelisStar")) : Paint(info.kind,hues[i]);
                if(i!=0 && i!=earth)paints[i].SetFloat("_BodyStyle",SurfaceStyle(Catalogue[i].Id));
                models[i]=Model(Catalogue[i].Name,globe,paints[i]);
                if (i==0) continue;
                var b=Catalogue[i];
                paths[i]=new TrajectorySegment(b.Parent,PathKind.Closed,
                    Color.Lerp(new Color(.29f,.42f,.58f),hues[i],b.Parent>0?.68f:.38f),b.Orbit.Evaluate);
                ink[i]=new Material(ribbon);
                tracks[i]=Model("Orbit • "+b.Id,ribbons[0],ink[i]).GetComponent<MeshRenderer>();
                tracks[i].enabled=false;
            }
            CreateRings();
            night=Paint(10,Color.white);
            quad=new Mesh {name="Aurelis • background"};
            quad.vertices=new[]{new Vector3(-1,-1),new Vector3(1,-1),new Vector3(-1,1),new Vector3(1,1)};
            quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
            quad.triangles=new[]{0,2,1,1,2,3};
            quad.RecalculateNormals();
            sky=Model("Survey sky",quad,night);
            Star=new AurelisStarRenderer(lens,Catalogue,paints[0],
                Model("Corona",quad,new Material(Resources.Load<Shader>("Corona"))),
                Model("Lens",quad,new Material(Resources.Load<Shader>("StellarOptics"))),spaceQuality);
        }

        public double PathUs { get; private set; }
        public double HighlightUs { get; private set; }
        public double PathBuildUs { get; private set; }
        static readonly int Tint=Shader.PropertyToID("_Tint"), Origin=Shader.PropertyToID("_Origin"),
            Major=Shader.PropertyToID("_Major"), Minor=Shader.PropertyToID("_Minor"), Stroke=Shader.PropertyToID("_Stroke");
        public int ActivePaths { get; private set; }
        public MeshRenderer Path(int index) => tracks[index];
        public TrajectorySegment Segment(int index) => paths[index];

        // Reusable template, independent of body, plane or scale. Densest near delta E = 0.
        static Mesh Ribbon(int count)
        {
            var v=new Vector3[(count+1)*2];
            var indices=new int[count*6];
            for(int i=0;i<=count;i++)
            {
                double u=2d*i/count-1;
                double e=Math.PI*u*Math.Abs(u);
                for(int side=0;side<2;side++)
                    v[2*i+side]=new Vector3((float)(Math.Cos(e)-1),(float)Math.Sin(e),side*2-1);
                if (i==count) break;
                int j=6*i,k=2*i;
                indices[j]=k; indices[j+1]=indices[j+4]=k+1;
                indices[j+2]=indices[j+3]=k+2; indices[j+5]=k+3;
            }
            // Vertex shader supplies view positions. Keep the template at the camera.
            var mesh=new Mesh {name="Kepler ribbon "+count,vertices=v,triangles=indices,
                bounds=new Bounds(Vector3.zero,Vector3.one*1e8f)};
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Rebase at the eccentric anomaly nearest in scaled ellipse space. The small
        // camera offset is computed before casting, even when looking down on a moon.
        public static double Basis(KeplerOrbit o,double3 toParent,out double3 start,out double3 p,out double3 q)
        {
            double b=o.A*Math.Sqrt(1-o.E*o.E);
            double a=Math.Atan2(-math.dot(toParent,o.Q)/b,o.E-math.dot(toParent,o.P)/o.A);
            start=toParent+o.Point(a);
            double c=Math.Cos(a),s=Math.Sin(a);
            p=o.A*c*o.P+b*s*o.Q;
            q=b*c*o.Q-o.A*s*o.P;
            return a;
        }

        // Separate level of detail for distant subsystems. Test the distance
        // to the parent rather than the moon, so siblings enter together.
        float GroupFade(int index)
        {
            var body=Catalogue[index];
            if (body.Parent>0)
            {
                if (Mode==ObservatoryMode.Inner) return 0;
                double d=math.distance(Snapshot[body.Parent].Position,Eye.Global);
                return (float)(1-math.smoothstep(8d,16d,d/Fit(body.Parent)));
            }
            if (Mode==ObservatoryMode.Inner && index>0 && body.Orbit.A>=InnerLimit) return 0;
            int host=Chart.Target;
            if (Catalogue[host].Parent>0) host=Catalogue[host].Parent;
            if (host==0 || host==index) return 1;
            return (float)math.smoothstep(.018,.1,Chart.Range/Catalogue[host].Orbit.A);
        }

        void UpdatePaths(Quaternion inverse)
        {
            long start=Watch.GetTimestamp();
            ActivePaths=0;
            long style=0;
            for(int i=1;i<tracks.Length;i++)
            {
                var orbit=Catalogue[i].Orbit;
                var parent=paths[i].Centre;
                double3 origin=Snapshot[parent].Position-Eye.Global;
                double distance=math.length(origin);
                double ratio=orbit.A/math.max(distance,1);
                float fade=IsMap ? GroupFade(i)*(float)math.smoothstep(.00045,.003,ratio) : 0;
                // When looking at a moon, its host's stellar path is a separate scale.
                if (fade>0 && parent==0 && HasMoons(i))
                {
                    double span=Fit(i)/2.85;
                    fade*=(float)math.smoothstep(3.1*span,8*span,math.distance(Snapshot[i].Position,Eye.Global));
                }
                bool show=IsMap && Chart.Shows(ChartLayers.Orbits) && fade>0;
                var renderer=tracks[i];
                if (renderer.enabled!=show) renderer.enabled=show;
                if (!show) continue;
                ActivePaths++;
                Basis(orbit,origin,out var offset,out var p,out var q);
                // Screen sagitta estimate. Quadruple the uniform density budget for
                // the non-uniform parameter and oblique projection. Bucket changes only.
                double pixels=Screen.height*1.123*math.min(10,orbit.A/math.max(1,math.length(offset)));
                int lod=0;
                while(lod<ribbons.Length-1 && 2*Math.PI*Math.PI*pixels/((64<<lod)*(64<<lod))>.28) lod++;
                var filter=renderer.GetComponent<MeshFilter>();
                if (filter.sharedMesh!=ribbons[lod]) filter.sharedMesh=ribbons[lod];
                var mat=ink[i];
                mat.SetVector(Origin,inverse*Float(offset*RenderScale));
                mat.SetVector(Major,inverse*Float(p*RenderScale));
                mat.SetVector(Minor,inverse*Float(q*RenderScale));
                long t=Watch.GetTimestamp();
                bool selected=Selected==i;
                var color=selected ? Color.Lerp(paths[i].Style,Mint,.65f) : paths[i].Style;
                color.a=fade*(selected?.94f:parent>0?.77f:.68f);
                mat.SetColor(Tint,color);
                mat.SetFloat(Stroke,selected?1.55f:1.04f);
                style+=Watch.GetTimestamp()-t;
            }
            PathUs=(Watch.GetTimestamp()-start-style)*1e6/Watch.Frequency;
            HighlightUs=style*1e6/Watch.Frequency;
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
            var sun=Snapshot[0].Position;
            var illumination=IncidentLight(earth);
            var light=Float(illumination.Direction);
            // Cosine of the zenith angle at limb contact = ±sin(angular radius).
            var key=new Vector4(light.x,light.y,light.z,(float)(Catalogue[0].Radius/math.distance(sun,home.Global)));
            nearAtlas.SetVector(SunWS,key);
            farAtlas.SetVector(SunWS,key);
            // The shader draws at far depth. Keep only the culling bounds in front of the lens.
            sky.localPosition=Vector3.forward*(lens.nearClipPlane*2);
            var inverse=Quaternion.Inverse(transform.rotation);
            if (IsMap || ActivePaths>0) UpdatePaths(inverse);
            for(int i=0;i<models.Length;i++)
            {
                var state=Snapshot[i];
                var model=models[i];
                var delta=state.Position-Eye.Global;
                double d=math.max(math.length(delta),1);
                bool relevant=!IsMap || (d<lens.farClipPlane*.92/RenderScale && GroupFade(i)>0);
                bool visible=relevant && (!IsMap || Chart.Shows(ChartLayers.Bodies));
                if (visible) Visible++;
                // Local map culling only hides the star's navigation marker.
                bool proxy=(visible || i==0 && Chart.Shows(ChartLayers.Bodies)) && (i!=earth || !Near);
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
                if(i==0 && EclipseReview.Control=="noStar") proxy=false;
#endif
                if (model.gameObject.activeSelf!=proxy) model.gameObject.SetActive(proxy);
                if (!proxy && i!=0) continue;
                if (i==earth)
                {
                    var renderer=model.GetComponent<MeshRenderer>();
                    if (renderer.sharedMaterial!=farAtlas) renderer.sharedMaterial=farAtlas;
                }
                double scale=IsMap ? RenderScale : ProjectDistance(d)/d;
                if (i==0 && IsMap) scale=math.min(scale,lens.farClipPlane*.72/d);
                model.localPosition=inverse*Float(delta*scale);
                model.localScale=Vector3.one*(float)(state.Body.Radius*scale);
                model.localRotation=inverse*Orient(state.Rotation.Axes);
                if (i==0)
                {
                    Star.Update(Snapshot,Eye.Global,model,FrameRateMultiplier,proxy);
                    var flux=Star.Irradiance(illumination,true);
                    BindShadow(nearAtlas,earth,double3x3.identity);
                    BindShadow(farAtlas,earth,double3x3.identity);
                    nearAtlas.SetVector("_StarFlux",flux);
                    farAtlas.SetVector("_StarFlux",flux);
                }
                else if (i!=earth)
                {
                    var solar=IncidentLight(i);
                    var dir=Float(math.mul(math.transpose(state.Rotation.Axes),solar.Direction));
                    var eye=Float(math.mul(math.transpose(state.Rotation.Axes),-delta/state.Body.Radius));
                    paints[i].SetVector(SunOS,new Vector4(dir.x,dir.y,dir.z,(float)Math.Sin(solar.AngularRadius)));
                    paints[i].SetVector("_EyeOS",eye);
                    var flux=Star.Irradiance(solar,true);
                    paints[i].SetVector("_StarFlux",flux);
                    var basis=math.transpose(state.Rotation.Axes);
                    BindShadow(paints[i],i,basis);
                    if(i==kronos) ProjectRings(new Vector4(dir.x,dir.y,dir.z,(float)Math.Sin(solar.AngularRadius)),eye,flux,basis);
                    paints[i].SetVector("_Finish",Finish(state.Body.Id));
                }
            }
        }

        // Stable material seeds, independent of catalogue order and string hashes.
        // Elyria retains its atlas and stellar illumination has its own shader.
        internal static int SurfaceStyle(string id)=>id switch
        {
            "ignis"=>1,"vespera"=>2,"rubis"=>3,"titanor"=>4,"kronos"=>5,
            "nerea"=>6,"nox"=>7,"phobris"=>8,"selena"=>9,"pyros"=>10,
            "cryona"=>11,"entar"=>12,"mira"=>13,_=>0
        };

        Vector4 Finish(string id)
        {
            float q=(float)spaceQuality;
            return id switch
            {
                "titanor"=>new Vector4(.89f,35,q,0),
                "kronos"=>new Vector4(.94f,63,q,0),
                "nerea"=>new Vector4(.33f,0,q,0),
                "vespera"=>new Vector4(.78f,0,q,0),
                "nox"=>new Vector4(.4f,0,q,.17f),
                "ignis"=>new Vector4(.71f,0,q,.34f),
                "rubis"=>new Vector4(.87f,0,q,.22f),
                _=>new Vector4(.73f,0,q,.28f)
            };
        }

        void ReleaseVisuals()
        {
            Star?.Dispose();
            if (belt) Destroy(belt);
            if (ringIce) Destroy(ringIce);
            ReleaseShadow();
            if (layer) Destroy(layer.gameObject);
            if (paints!=null) foreach(var m in paints) if (m) Destroy(m);
            if (ink!=null) foreach(var m in ink) if (m) Destroy(m);
            if (night) Destroy(night);
            if (symbols) Destroy(symbols);
            if (sourceGlobe && sourceGlobe.sharedMaterial==nearAtlas) sourceGlobe.sharedMaterial=sourceAtlas;
            if (nearAtlas) Destroy(nearAtlas);
            if (farAtlas) Destroy(farAtlas);
            if (quad) Destroy(quad);
            if (globe) Destroy(globe);
            foreach(var mesh in ribbons) if (mesh) Destroy(mesh);
        }
    }
}
