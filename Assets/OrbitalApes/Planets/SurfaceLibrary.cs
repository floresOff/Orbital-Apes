using UnityEngine;
using Unity.Mathematics;

namespace OrbitalApes.Planets
{
    // One imported asset, shared by every draw. Index order matches Ground.hlsl.
    public sealed class SurfaceLibrary : ScriptableObject
    {
        public Texture2DArray pigment, structure;
        public string[] names;
        public const int Count=16;
        public const int SourceSize=2048, Size=512;
        public const double Period=4096;

        // Centre the shading lattice around the same point as the renderer.
        // Each component is an exact binary fraction in [0,4096).
        public static double3 Phase(double3 pivot)=>pivot-math.floor(pivot/Period)*Period;
    }
}
