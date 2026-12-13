using UnityEditor;

public static class BuildAtlas
{
    public static object Run()
    {
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/Elyria.unity"},
            locationPathName="Build/Atlas/Elyria.exe", target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.Development, extraScriptingDefines=new[]{"OA_ATLAS_BENCH"}
        });
        return new {status=result.summary.result.ToString(),result.summary.totalErrors,result.summary.totalWarnings};
    }
}
