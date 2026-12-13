using UnityEditor;
public static class BuildAurelis
{
    public static object Run()
    {
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/Aurelis.unity","Assets/Scenes/Elyria.unity"},
            locationPathName="Build/Aurelis/OrbitalApes.exe", target=BuildTarget.StandaloneWindows64,
            options=BuildOptions.Development
        });
        return new {status=result.summary.result.ToString(),result.summary.totalErrors,result.summary.totalWarnings};
    }
}
