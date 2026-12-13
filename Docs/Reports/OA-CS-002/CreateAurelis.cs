using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using OrbitalApes.Demo;

public static class CreateAurelis
{
    public static object Run()
    {
        const string path="Assets/Scenes/Aurelis.unity";
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new System.InvalidOperationException("Unsaved scene");
        if (!AssetDatabase.CopyAsset("Assets/Scenes/Elyria.unity",path))
            throw new System.InvalidOperationException("Cannot create new scene");
        var scene=EditorSceneManager.OpenScene(path);
        var rig=Object.FindAnyObjectByType<ElyriaCamera>();
        rig.GetComponent<SurfaceDiagnostics>().enabled=false;
        rig.enabled=false;
        var view=rig.gameObject.AddComponent<AurelisView>();
        view.elyria=rig.planet;
        view.elyria.enabled=false;
        view.preview=AssetDatabase.LoadAssetAtPath<Shader>("Assets/OrbitalApes/Demo/AurelisPreview.shader");
        if (!view.preview || ShaderUtil.ShaderHasError(view.preview))
            throw new System.InvalidOperationException("Shader");
        EditorSceneManager.MarkSceneDirty(scene);
        return EditorSceneManager.SaveScene(scene);
    }
}
