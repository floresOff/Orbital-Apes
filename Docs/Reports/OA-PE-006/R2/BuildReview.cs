using UnityEditor;

public static class BuildReview
{
    public static object Run()
    {
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/Elyria.unity"},
            locationPathName="Build/Geo/Elyria.exe", target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.Development, extraScriptingDefines=new[]{"OA_DETAIL_BENCH","OA_GEOM_REVIEW"}
        });
        return new {status=result.summary.result.ToString(),result.summary.totalErrors,result.summary.totalWarnings};
    }
}
