using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using OrbitalApes.Planets;

public static class BuildR1
{
    static object Build(string name, string scene, string define)
    {
        var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { scene }, locationPathName = $"Build/R1/{name}/Elyria.exe",
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development,
            extraScriptingDefines = new[] { define }
        });
        return new { name, status = result.summary.result.ToString(),
            result.summary.totalErrors, result.summary.totalWarnings };
    }

    public static object Reuse() => Build("Reuse","Assets/Scenes/Elyria.unity","OA_R1_STRESS");
    public static object Stress() => Build("Stress","Assets/Scenes/Elyria.unity","OA_R1_STRESS");
    public static object Empty() => Control(false);
    public static object Fixed() => Control(true);

    static object Control(bool fixedGrid)
    {
        var source = SceneManager.GetActiveScene();
        if (source.isDirty || source.path != "Assets/Scenes/Elyria.unity")
            throw new InvalidOperationException("Open a saved Elyria first.");
        var temp = AssetDatabase.GenerateUniqueAssetPath("Assets/R1Control.unity");
        Scene scene = default;
        try
        {
            if (fixedGrid)
            {
                if (!AssetDatabase.CopyAsset(source.path,temp)) throw new InvalidOperationException();
                scene = EditorSceneManager.OpenScene(temp,OpenSceneMode.Additive);
                foreach(var root in scene.GetRootGameObjects())
                {
                    var p = root.GetComponentInChildren<PlanetSurface>();
                    if (!p) continue;
                    var obj = new SerializedObject(p);
                    obj.FindProperty("automaticLOD").boolValue = false;
                    obj.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                new GameObject("Camera",typeof(Camera));
            }
            if (!EditorSceneManager.SaveScene(scene,temp)) throw new InvalidOperationException();
            SceneManager.SetActiveScene(source);
            EditorSceneManager.CloseScene(scene,true);
            return Build(fixedGrid ? "Fixed" : "Empty",temp,"OA_R1_CONTROL");
        }
        finally
        {
            if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene,true);
            AssetDatabase.DeleteAsset(temp);
        }
    }
}
