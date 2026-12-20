using OrbitalApes.Coordinates;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Planets
{
    [DefaultExecutionOrder(550)]
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PlanetSurface : MonoBehaviour
    {
        [SerializeField, Min(1)] float radiusMetres = 1200000f;
        [SerializeField, Range(1, CubeSphere.MaxCells)] int cellsPerEdge = 64;
        [SerializeField] bool showFaceEdges = true;

        [SerializeField] PlanetAtlas atlas;
        PlanetAtlas detail;
        // Hold one managed array across distance cuts. No reference to atlas, meshes or renderer.
        ChunkGenerator.RayCache spareRays;
        PlanetAtlas district;
        void OnDestroy()
        {
            spareRays=null;
            if(district) PlanetChunk.Release(district);
        }
        public void EnableVenets()
        {
            if(district || !atlas) return;
            district=atlas.WithDetail(atlas.Mode,atlas.Intensity,atlas.Ruggedness,style:atlas.Style);
            district.HasVenets=true;
            ReleaseChunks();
            atlas=district;
            if(isActiveAndEnabled) Rebuild();
        }
        bool districtView;
        // Set before enabling the near renderer. A map that kept the same
        // renderer may have traded the district leaves for orbital coverage.
        public void SetVenetsView(bool requested)
        {
            bool local=requested && Atlas && Atlas.HasVenets;
            if(districtView==local)return;
            districtView=local;
            if(Scheduler==null)return;
            Scheduler.RetainVenets=local;
            if(local && !VenetsFootprint.Ready(Scheduler.Tree,Scheduler.Settings.maxLevel))Rebuild();
        }
        public PlanetAtlas Atlas => detail ? detail : atlas;
        public DetailMode Mode { get; private set; } = DetailMode.Full;
        public double Intensity { get; private set; } = 1;

        public double Ruggedness { get; private set; } = 1;

        public TerrainStyle Style { get; private set; } = TerrainStyle.R2Balanced;

        public void SetDetail(DetailMode mode,double intensity,double ruggedness=1,TerrainStyle? style=null)
        {
            if (!(ruggedness>=0 && ruggedness<=1) || (uint)mode>2 || !(intensity>=0 && intensity<=1)) throw new System.ArgumentOutOfRangeException();
            var next=style??Style;
            if ((uint)next>4) throw new System.ArgumentOutOfRangeException(nameof(style));
            if (mode==Mode && Intensity==intensity && Ruggedness==ruggedness && next==Style) return;
            Style=next;
            Ruggedness=ruggedness;
            Mode=mode;
            Intensity=intensity;
            ReleaseChunks();
            Rebuild();
        }

        public void SetAtlas(PlanetAtlas value)
        {
            if (value == atlas || value == Atlas) return;
            ReleaseChunks();
            atlas = value;
            Rebuild();
        }

        [SerializeField] bool independentChunks;
        [SerializeField, Range(0, 3)] int chunkLevel = 2;
        [SerializeField, Range(1, 64)] int chunkCells = 16;
        [SerializeField] bool automaticLOD;
        [SerializeField] LODSettings lodSettings = LODSettings.Preset(LODPreset.Balanced);
        [SerializeField] Camera observer;
        UniversePosition eye;
        public ChunkScheduler Scheduler { get; private set; }
        public LODSettings Settings => lodSettings;
        public ChunkManager Chunks { get; private set; }
        UniversePosition body;
        FloatingOrigin origin;
        Mesh mesh;
        bool dirty;
        public float RadiusMetres => radiusMetres;
        public int CellsPerEdge => cellsPerEdge;
        public int TriangleCount => Chunks != null ? Chunks.Triangles : mesh ? (int)mesh.GetIndexCount(0) / 3 : 0;

        public float AltitudeMetres(Vector3 localScenePosition) =>
            (localScenePosition - transform.position).magnitude - radiusMetres;

        void OnEnable() => Rebuild();
        void OnValidate() => dirty = true;
        void Update()
        {
            if (dirty) Rebuild();
        }

        public void SetChunks(int level, int cells)
        {
            if (!Application.isPlaying || (uint)level > 3 || cells < 1 || cells > 64)
                throw new System.ArgumentOutOfRangeException();
            automaticLOD = false;
            independentChunks = true;
            chunkLevel = level;
            chunkCells = cells;
            Rebuild();
        }

        public void SetAutomatic(LODSettings settings)
        {
            if (!Application.isPlaying || !observer) throw new System.InvalidOperationException();
            settings.Validate();
            independentChunks = automaticLOD = true;
            lodSettings = settings;
            Rebuild();
        }

        public void SetSingleMesh()
        {
            automaticLOD = independentChunks = false;
            Rebuild();
        }

        public int TerrainReach {get;set;}
        public double3 Prediction {get;private set;}
        double3 previousEye;
        public static double3 Predict(double3 delta,double seconds,int reach)
        {
            double length=math.length(delta);
            if(reach<=0 || length<.001 || seconds<=0 || length>2000 || length/seconds>8000)return default;
            return delta*math.min((.22+.16*reach)/seconds,reach*480/length);
        }
        void LateUpdate()
        {
            if (Chunks == null) return;
            Project();
            if (Scheduler == null || !eye || !observer) return;
            var inverse = math.transpose(Chunks.Axes);
            double3 Local(Vector3 v) => math.mul(inverse,(double3)(float3)v);
            var cameraTransform = observer.transform;
            var localEye=math.mul(inverse,eye.Global-body.Global);
            Prediction=Predict(localEye-previousEye,Time.unscaledDeltaTime,TerrainReach);
            previousEye=localEye;
            Scheduler.Tick(new LODView(localEye,
                Local(cameraTransform.forward),Local(cameraTransform.up),observer.fieldOfView,
                observer.pixelHeight,observer.aspect,TerrainReach,Prediction));
        }

        void OnShift(OriginShift _) => Project();

        // Optional ephemeris basis keeps the pivot and LOD in double at planetary radii.
        public double3x3? BodyAxes { get; set; }

        void Project()
        {
            double3 offset = body && origin ? body.Global - origin.Origin : (double3)(float3)transform.position;
            Chunks.Project(offset, transform.rotation, BodyAxes);
        }

        void Rebuild()
        {
            dirty = false;
            radiusMetres = float.IsFinite(radiusMetres) ? Mathf.Clamp(radiusMetres, 1, CubeSphere.MaxRadius) : 1;
            cellsPerEdge = Mathf.Clamp(cellsPerEdge, 1, CubeSphere.MaxCells);
            if (independentChunks && Application.isPlaying)
            {
                if (Chunks == null)
                {
                    ReleaseMesh();
                    body = GetComponent<UniversePosition>();
                    origin = body ? body.Origin : null;
                    if (origin) origin.Shifted += OnShift;
                    var source = GetComponent<MeshRenderer>();
                    if (atlas && Mode!=DetailMode.Canonical) detail=atlas.WithDetail(Mode,Intensity,Ruggedness,style:Style);
                    Chunks = new ChunkManager(source.sharedMaterial, gameObject.layer, Atlas);
                    Project();
                }
                Scheduler?.Dispose();
                Scheduler = null;
                if (automaticLOD && observer && body && (eye = observer.GetComponent<UniversePosition>()))
                {
                    var effective=lodSettings;
                    if (Atlas && Atlas.Extra>0)
                    {
                        if (effective.Equals(LODSettings.Preset(LODPreset.Low)))
                        {
                            effective.maxLevel=14;
                            effective.memoryMiB=20;
                            effective.maxActive=228;
                        }
                        else if (effective.Equals(LODSettings.Preset(LODPreset.Balanced)) ||
                                 effective.Equals(LODSettings.Preset(LODPreset.High)))
                        {
                            effective.memoryMiB=effective.maxActive==288 ? 36 : 54;
                            effective.maxActive=effective.maxActive==288 ? 402 : 612;
                            effective.maxLevel=16;
                        }
                    }
                    if(Atlas && Atlas.HasVenets)
                    {
                        effective.maxActive=math.max(effective.maxActive,740);
                        effective.memoryMiB=math.max(effective.memoryMiB,64);
                    }
                    Scheduler = new ChunkScheduler(Chunks,radiusMetres,effective,spareRays,districtView);
                    spareRays=null;
                }
                else Chunks.Configure(Mathf.Clamp(chunkLevel, 0, 3), Mathf.Clamp(chunkCells, 1, 64), radiusMetres);
                return;
            }
            ReleaseChunks();
            if (!mesh)
                mesh = new Mesh { name = "Cube Sphere", hideFlags = HideFlags.HideAndDontSave };
            CubeSphere.Build(mesh, radiusMetres, cellsPerEdge);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnDisable()
        {
            ReleaseChunks();
            ReleaseMesh();
        }

        void ReleaseChunks()
        {
            if (origin) origin.Shifted -= OnShift;
            origin = null;
            spareRays=Scheduler?.DetachCache();
            Scheduler?.Dispose();
            Scheduler = null;
            Chunks?.Dispose();
            Chunks = null;
            if (detail) PlanetChunk.Release(detail);
            detail=null;
        }

        void ReleaseMesh()
        {
            if (!mesh) return;
            var filter = GetComponent<MeshFilter>();
            if (filter && filter.sharedMesh == mesh) filter.sharedMesh = null;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
            mesh = null;
        }

        void OnDrawGizmosSelected()
        {
            if (!showFaceEdges) return;
            var previous = Gizmos.color;
            var matrix = Gizmos.matrix;
            Gizmos.color = new Color(1f, 0.72f, 0.24f);
            Gizmos.matrix = transform.localToWorldMatrix;
            for (int i = 0; i < CubeSphere.FaceCount; i++)
            {
                var patch = FacePatch.Full((CubeFace)i);
                for (int k = 0; k < cellsPerEdge; k++)
                {
                    Edge(patch, k, 0, k + 1, 0);
                    Edge(patch, k, cellsPerEdge, k + 1, cellsPerEdge);
                    Edge(patch, 0, k, 0, k + 1);
                    Edge(patch, cellsPerEdge, k, cellsPerEdge, k + 1);
                }
            }
            Gizmos.matrix = matrix;
            Gizmos.color = previous;
        }

        void Edge(FacePatch patch, int x, int y, int xx, int yy) =>
            Gizmos.DrawLine(patch.Direction(x, y, cellsPerEdge) * radiusMetres,
                            patch.Direction(xx, yy, cellsPerEdge) * radiusMetres);
    }
}
