using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Same URP settings as the game. OA_R1_CONTROL reuses the four-second quit timer.
public static class EmptyPlayer
{
    public static object Run()=>Build(false);
    public static object WithAtlas()=>Build(true);
    static object Build(bool atlas)
    {
        var active=SceneManager.GetActiveScene();
        string path=AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/EmptyAudit.unity");
        var control=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(control);
            new GameObject("Camera",typeof(Camera));
            // Reference the existing texture without instantiating any planetary systems.
            if(atlas)
            {
                var asset=AssetDatabase.LoadAssetAtPath<OrbitalApes.Planets.PlanetAtlas>(
                    "Assets/OrbitalApes/Demo/Elyria.planetatlas");
                var projector=new GameObject("Atlas reference").AddComponent<Light>();
                projector.type=LightType.Directional;
                projector.cookie=asset.map;
            }
            if(!EditorSceneManager.SaveScene(control,path)) throw new InvalidOperationException();
            SceneManager.SetActiveScene(active);
            EditorSceneManager.CloseScene(control,true);
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes=new[]{path}, locationPathName=atlas?"Build/Atlas7/Atlas7.exe":"Build/Empty7/Empty7.exe",
                target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development,
                extraScriptingDefines=new[]{"OA_R1_CONTROL"}
            });
            return new {status=result.summary.result.ToString(),result.summary.totalErrors,result.summary.totalWarnings};
        }
        finally
        {
            if(control.IsValid() && control.isLoaded)
            {
                SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(control,true);
            }
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) AssetDatabase.DeleteAsset(path);
        }
    }
}
