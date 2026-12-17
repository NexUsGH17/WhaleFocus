using System.IO;
using UnityEditor;
using UnityEngine;
using WhaleFocus;

/// <summary>
/// WO-025：窗外夜景贴图一次性生成 → Assets/Generated/window_night.png。
/// 内容来自 SceneFactory.WindowNightTexture（固定种子），打包后运行时会现生成同一张。
/// batchmode: -executeMethod GenerateWindowNight.Run（Layout.Run 会自动 Ensure）
/// </summary>
public static class GenerateWindowNight
{
    [MenuItem("WhaleFocus/Generate Window Night")]
    public static void Run() => Write(true);

    public static void Ensure() => Write(false);

    static void Write(bool force)
    {
        One(SceneFactory.WindowNightAsset, force, () => SceneFactory.WindowNightTexture(512), false, TextureWrapMode.Clamp);
        // WO-027：镜像构图下替换带字贴图的抽象版（iMac 屏保、书脊）
        One(SceneFactory.ScreenAbstractAsset, force, () => SceneFactory.ScreenAbstractTexture(512, 400), false, TextureWrapMode.Clamp);
        One(SceneFactory.BookSpinesAsset, force, () => SceneFactory.BookSpinesTexture(512, 176), true, TextureWrapMode.Repeat);
    }

    static void One(string path, bool force, System.Func<Texture2D> make, bool mips, TextureWrapMode wrap)
    {
        if (!force && File.Exists(path)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var tex = make();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.mipmapEnabled = mips;
        imp.wrapMode = wrap;
        imp.filterMode = FilterMode.Bilinear;
        imp.SaveAndReimport();
        Debug.Log("GENERATED 写入 " + path);
    }
}
