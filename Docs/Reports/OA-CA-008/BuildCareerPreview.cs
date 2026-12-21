using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

// Run with Unity CLI "script run" against an idle Windows editor. Never replace a previous test build.
public static class BuildCareerPreview
{
    public static object Run()
    {
        const string output="Build/Playtest-2026-12-21-Career/OrbitalApes.exe";
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating ||
           EditorApplication.isCompiling || EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64)
            throw new InvalidOperationException("Use an idle Windows x64 editor");
        for(int i=0;i<SceneManager.sceneCount;i++)
            if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Unsaved scene");
        if(Directory.Exists(Path.GetDirectoryName(output)))throw new IOException("Choose a new build folder");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=new[]{"Assets/Scenes/Aurelis.unity","Assets/Scenes/Elyria.unity"},
            locationPathName=output, target=BuildTarget.StandaloneWindows64,
            extraScriptingDefines=new[]{"OA_LAPTOP_PREVIEW"},
            options=BuildOptions.CompressWithLz4
        });
        var result=report.summary;
        if(result.result!=BuildResult.Succeeded || result.totalErrors!=0 || !File.Exists(output))
            throw new InvalidOperationException("Windows build: "+result.result+", errors: "+result.totalErrors);
        return new {status=result.result.ToString(),result.totalErrors,result.totalWarnings,
            bytes=result.totalSize,seconds=result.totalTime.TotalSeconds,build=result.guid.ToString()};
    }
}
