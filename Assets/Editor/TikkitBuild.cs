#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// izbornik Tikkit > Build and install: build ravno u Tikkitov folder s igricama + kopira tikkit-game.json i cover.png
// (igra mora biti zatvorena, inace Windows ne da prepisati exe)
public static class TikkitBuild
{
    const string GameDir = @"C:\Tikkit\games\parkwash";

    [MenuItem("Tikkit/Build and install %&b")]   // ili Ctrl+Alt+B
    static void BuildAndInstall()
    {
        Directory.CreateDirectory(GameDir);
        // prozor koji se moze razvlaciti na bilo koju velicinu (polozeno ili uspravno), Alt+Enter = cijeli ekran.
        // igra sama zapamti zadnju velicinu prozora
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.allowFullscreenSwitch = true;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/SampleScene.unity" };

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(GameDir, PlayerSettings.productName + ".exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("tikkit build: nije uspio (" + report.summary.result + "). Je li igra jos upaljena?");
            return;
        }

        string project = Directory.GetParent(Application.dataPath).FullName;
        foreach (var f in new[] { "tikkit-game.json", "cover.png" })
        {
            var src = Path.Combine(project, f);
            if (File.Exists(src)) File.Copy(src, Path.Combine(GameDir, f), true);
            else Debug.LogWarning("tikkit build: nema " + f + " u " + project);
        }
        Debug.Log("tikkit build: gotovo -> " + GameDir + "  (" + (report.summary.totalSize / (1024 * 1024)) + " MB)");
    }

    [MenuItem("Tikkit/Open game folder")]
    static void OpenFolder()
    {
        Directory.CreateDirectory(GameDir);
        EditorUtility.RevealInFinder(GameDir);
    }
}
#endif
