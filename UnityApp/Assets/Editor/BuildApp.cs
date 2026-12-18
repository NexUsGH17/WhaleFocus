using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WhaleFocus;

/// <summary>
/// 生成可以直接 Play 的应用场景（场景里只有一个 AppBootstrap，其余运行期生成），
/// 顺手写好 Build Settings 与窗口参数。
/// batchmode: -executeMethod BuildApp.Run
/// </summary>
public static class BuildApp
{
    public const string ScenePath = "Assets/Scenes/WhaleFocus.unity";

    public static void Run()
    {
        foreach (var name in new[]{"ds","gpt","claude","glm","kimi","qwen","gemini","grok"})
            if(!System.IO.File.Exists("Assets/StreamingAssets/Cast/"+name+".bytes"))
                throw new System.IO.FileNotFoundException("Missing cast file: "+name);

        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            AssetDatabase.CreateFolder("Assets", "Scenes");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var go = new GameObject("App");
        var boot = go.AddComponent<AppBootstrap>();
        boot.characterPrefab = null;

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            Debug.LogError("APP FAIL: 场景保存失败");
            return;
        }

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.productName = "WhaleFocus";
        PlayerSettings.bundleVersion = SettingsPanel.ReleaseVersion;
        PlayerSettings.companyName = "WhaleFocus";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.defaultIsNativeResolution = false;

        // 应用图标（从出图裁的她的脸）。Windows 要 8 个槽位，用同一张图填满，由 Unity 下采样
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/app_icon.png");
        if (icon != null)
        {
            var icons = new Texture2D[8];
            for (int i = 0; i < icons.Length; i++) icons[i] = icon;
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
        }
        else
            Debug.LogWarning("APP: 没有 Assets/Branding/app_icon.png");

        // 优先 D3D11：远程桌面 / 虚拟显示上 D3D12 建队失败过
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[]
        {
            GraphicsDeviceType.Direct3D11,
            GraphicsDeviceType.Direct3D12,
        });

        AssetDatabase.SaveAssets();
        Debug.Log("APP SCENE SAVED " + ScenePath);
    }
}
