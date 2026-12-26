using System.Linq;
using AltTester.AltTesterSDK.Driver;
using UnityEditor;
using UnityEditor.Build.Reporting;
using AltTester.AltTesterUnitySDK.Editor;

public static class CIBuild
{
    public static void BuildInstrumentedWindows()
    {
        var scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled).Select(s => s.path).ToArray();

        var group = BuildTargetGroup.Standalone;

        AltBuilder.AddAltTesterInScriptingDefineSymbolsGroup(group);
        AltBuilder.CreateJsonFileForInputMappingOfAxis();

        var settings = new AltInstrumentationSettings
        {
            AltServerHost = "127.0.0.1",
            AltServerPort = 13000
        };
        AltBuilder.InsertAltInScene(scenes[0], settings);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = "Builds/Win/Game.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development   // AltTester doesn't work release
        };

        var report = BuildPipeline.BuildPlayer(options);

        AltBuilder.RemoveAltTesterFromScriptingDefineSymbols(group);

        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}