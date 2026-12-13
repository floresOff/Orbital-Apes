using UnityEngine;

namespace OrbitalApes.Planets
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PlanetSurface : MonoBehaviour
    {
        [SerializeField, Min(1)] float radiusMetres = 1200000f;
        [SerializeField, Range(1, CubeSphere.MaxCells)] int cellsPerEdge = 64;
        [SerializeField] bool showFaceEdges = true;

        Mesh mesh;
        bool dirty;
        public float RadiusMetres => radiusMetres;
        public int CellsPerEdge => cellsPerEdge;
        public int TriangleCount => mesh ? (int)mesh.GetIndexCount(0) / 3 : 0;

        public float AltitudeMetres(Vector3 localScenePosition) =>
            (localScenePosition - transform.position).magnitude - radiusMetres;

        void OnEnable() => Rebuild();
        void OnValidate() => dirty = true;
        void Update()
        {
            if (dirty) Rebuild();
        }

        void Rebuild()
        {
            dirty = false;
            radiusMetres = float.IsFinite(radiusMetres) ? Mathf.Clamp(radiusMetres, 1, CubeSphere.MaxRadius) : 1;
            cellsPerEdge = Mathf.Clamp(cellsPerEdge, 1, CubeSphere.MaxCells);
            if (!mesh)
                mesh = new Mesh { name = "Cube Sphere", hideFlags = HideFlags.HideAndDontSave };
            CubeSphere.Build(mesh, radiusMetres, cellsPerEdge);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnDisable()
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
