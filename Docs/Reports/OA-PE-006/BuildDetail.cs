using UnityEditor;

public static class BuildDetail
{
    public static object Run()
    {
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/Elyria.unity"},
            locationPathName="Build/Detail/Elyria.exe", target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.Development, extraScriptingDefines=new[]{"OA_DETAIL_BENCH"}
        });
        return new {status=result.summary.result.ToString(),result.summary.totalErrors,result.summary.totalWarnings};
    }
}
