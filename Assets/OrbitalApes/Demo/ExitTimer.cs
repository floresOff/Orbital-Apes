#if OA_R1_CONTROL
using UnityEngine;

namespace OrbitalApes.Demo
{
    // Same development Player, no stress driver or recorders.
    public static class ControlExit
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Application.runInBackground = true;
            var rig = Object.FindAnyObjectByType<ElyriaCamera>();
            Debug.Log(rig ? $"Fixed {rig.planet.Chunks.Count} Auto {rig.planet.Chunks.Automatic}" : "Empty control");
            var timer = new GameObject("Exit timer").AddComponent<ExitTimer>();
            timer.Invoke(nameof(ExitTimer.Stop), 4);
        }
    }

    public sealed class ExitTimer : MonoBehaviour
    {
        public void Stop() => Application.Quit();
    }
}
#endif
