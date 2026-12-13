using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// The editor reloads the domain during PlayMode. Only opt in from these menu items.
[InitializeOnLoad]
public sealed class AtlasTestRun : ICallbacks
{
    const string Key="OrbitalApes.AtlasTestOutput";
    static AtlasTestRun() => TestRunnerApi.RegisterTestCallback(new AtlasTestRun());

    [MenuItem("Orbital Apes/Tests/Edit Mode")]
    public static void Edit() => Start(TestMode.EditMode);

    [MenuItem("Orbital Apes/Tests/Play Mode")]
    public static void Play() => Start(TestMode.PlayMode);

    static void Start(TestMode mode)
    {
        SessionState.SetString(Key,"Temp/Atlas"+mode+".xml");
        var api=ScriptableObject.CreateInstance<TestRunnerApi>();
        try { api.Execute(new ExecutionSettings(new Filter { testMode=mode })); }
        finally { Object.DestroyImmediate(api); }
    }

    public void RunFinished(ITestResultAdaptor result)
    {
        string file=SessionState.GetString(Key,"");
        if (file=="") return;
        SessionState.EraseString(Key);
        TestRunnerApi.SaveResultToFile(result,System.IO.Path.GetFullPath(file));
    }
    public void RunStarted(ITestAdaptor t) { }
    public void TestStarted(ITestAdaptor t) { }
    public void TestFinished(ITestResultAdaptor t) { }
}
