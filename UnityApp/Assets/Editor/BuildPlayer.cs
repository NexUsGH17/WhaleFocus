using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 打包 Windows 版：Build/WhaleFocus.exe
/// batchmode: -executeMethod BuildPlayer.Run
/// </summary>
public static class BuildPlayer
{
    static string OutExe => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Build/WhaleFocus.exe"));

    public static void Run()
    {
        BuildApp.Run();
        KeepShader("Unlit/Texture", "Assets/Resources/KeepScreen.mat");
        KeepShader("Standard", "Assets/Resources/KeepStandard.mat");
        KeepShader("WhaleFocus/UiGrade", "Assets/Resources/KeepUiGrade.mat");   // WO-021 后期
        KeepShader("WhaleFocus/ToonOutline", "Assets/Resources/KeepToonOutline.mat"); // WO-024 描边
        KeepShader("WhaleFocus/Air", "Assets/Resources/KeepAir.mat");                 // WO-048 体积光/窗帘

        Directory.CreateDirectory(Path.GetDirectoryName(OutExe));
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { BuildApp.ScenePath },
            locationPathName = OutExe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };

        var report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;
        Debug.Log($"BUILD RESULT {s.result} size={s.totalSize} errors={s.totalErrors} time={s.totalTime}");
        if (s.result != BuildResult.Succeeded || s.totalErrors != 0)
            throw new System.InvalidOperationException("Windows player build failed");
        // Staged releases inherit the build directory's permissions.
    }

    /// <summary>房间材质是运行期 Shader.Find("Standard") 造的，得让这个 shader 进包。</summary>
    static void KeepShader(string shaderName, string path)
    {
        var sh = Shader.Find(shaderName);
        if (sh == null) { Debug.LogWarning("KEEP SHADER: 没找到 " + shaderName); return; }
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
        {
            var m = new Material(sh) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(m, path);
            AssetDatabase.SaveAssets();
            Debug.Log("KEEP SHADER 写入 " + path);
        }
    }
}
