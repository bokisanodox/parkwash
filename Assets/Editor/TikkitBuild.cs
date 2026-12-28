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
        KeepOldModelsOut();
        PlayerSettings.companyName = "Tikkit";
        PlayerSettings.bundleVersion = JsonVersion();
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
        foreach (var f in new[] { "tikkit-game.json", "cover.png", "icon.png", "licenses/LilitaOne-OFL.txt" })
        {
            var src = Path.Combine(project, f);
            if (File.Exists(src))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(GameDir, f)));
                File.Copy(src, Path.Combine(GameDir, f), true);
            }
            else Debug.LogWarning("tikkit build: nema " + f + " u " + project);
        }
        Debug.Log("tikkit build: gotovo -> " + GameDir + "  (" + (report.summary.totalSize / (1024 * 1024)) + " MB)");
    }

    // stari modeli (i preuzeti helikopter bez poznate licence) se vise ne koriste: igra ima nove iz ParkModels.bytes.
    // Icons su bile slicice za legendu giftova, koje vise nema. sve iz foldera Resources ide u igru, pa ih premjesti u Assets/_OldModels (nista se ne brise)
    static void KeepOldModelsOut()
    {
        if (!File.Exists("Assets/Resources/ParkModels.bytes")) return;
        foreach (var name in new[] { "Models", "Cars", "Icons" })
        {
            string from = "Assets/Resources/" + name, to = "Assets/_OldModels/" + name;
            if (!AssetDatabase.IsValidFolder(from) || AssetDatabase.IsValidFolder(to)) continue;
            if (!AssetDatabase.IsValidFolder("Assets/_OldModels")) AssetDatabase.CreateFolder("Assets", "_OldModels");
            string err = AssetDatabase.MoveAsset(from, to);
            Debug.Log(string.IsNullOrEmpty(err) ? "tikkit build: " + from + " premjesten u " + to : "tikkit build: " + err);
        }
    }

    // verzija igre = "version" iz tikkit-game.json
    static string JsonVersion()
    {
        string f = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tikkit-game.json");
        if (!File.Exists(f)) return PlayerSettings.bundleVersion;
        var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(f), "\"version\"\\s*:\\s*\"([^\"]+)\"");
        return m.Success ? m.Groups[1].Value : PlayerSettings.bundleVersion;
    }

    [MenuItem("Tikkit/Open game folder")]
    static void OpenFolder()
    {
        Directory.CreateDirectory(GameDir);
        EditorUtility.RevealInFinder(GameDir);
    }
}
#endif
