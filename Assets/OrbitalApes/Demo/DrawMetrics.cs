using Unity.Profiling;

namespace OrbitalApes.Demo
{
    // Unity 6.5 exposes separate render paths in Players. The Elyria scene uses
    // ordinary draws and the SRP Batcher, without BRG or indirect submissions.
    public sealed class DrawMetrics : System.IDisposable
    {
#if !UNITY_EDITOR
        ProfilerRecorder standard, srp;
#endif
        public void Start()
        {
#if !UNITY_EDITOR
            standard = ProfilerRecorder.StartNew(ProfilerCategory.Render,"Standard Draw Calls Count");
            srp = ProfilerRecorder.StartNew(ProfilerCategory.Render,"SRP Batcher Draw Calls Count");
#endif
        }

        public int Count
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.UnityStats.drawCalls;
#else
                return standard.Valid && srp.Valid ? (int)(standard.LastValue + srp.LastValue) : -1;
#endif
            }
        }

        public void Dispose()
        {
#if !UNITY_EDITOR
            standard.Dispose();
            srp.Dispose();
#endif
        }
    }
}
