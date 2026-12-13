using UnityEditor;
using UnityEditor.Build.Reporting;
public static class BuildLOD
{
    public static object Run()
    {
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/Elyria.unity" },
            locationPathName = "Build/OA-PE-004/Elyria.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development,
            extraScriptingDefines = new[] { "OA_LOD_BENCH" }
        });
        return new {status = result.summary.result.ToString(),result.summary.totalErrors,result.summary.totalWarnings};
    }
}
