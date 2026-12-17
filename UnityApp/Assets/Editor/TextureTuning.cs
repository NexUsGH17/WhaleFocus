using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 模型贴图导入参数批处理（可重复执行）+ 报告。
/// batchmode: -executeMethod TextureTuning.Apply   （改设置并重导）
///            -executeMethod TextureTuning.Report  （只读：每张图的导入参数与 PC 端占用）
/// 规则：max 2048（法线 1024）、Compressed、关 mip、sRGB 不动；
///       PC 格式：法线 BC5，真有透明像素的 BC7，其余 DXT1（BC7 对不透明图体积翻倍，不划算）。
/// </summary>
public static class TextureTuning
{
    const string Folder = "Assets/Models/Textures";
    const int MaxSize = 2048;
    const int NormalMaxSize = 1024;

    public static void Apply()
    {
        int changed = 0, total = 0;
        foreach (string path in TexturePaths())
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            total++;

            bool normal = imp.textureType == TextureImporterType.NormalMap;
            bool alpha = !normal && HasRealAlpha(path);
            int max = normal ? NormalMaxSize : MaxSize;
            var fmt = normal ? TextureImporterFormat.BC5
                    : alpha ? TextureImporterFormat.BC7
                    : TextureImporterFormat.DXT1;

            imp.maxTextureSize = max;
            imp.textureCompression = TextureImporterCompression.Compressed;
            imp.mipmapEnabled = false;
            // sRGB 保持原样：不碰 imp.sRGBTexture

            var pc = imp.GetPlatformTextureSettings("Standalone");
            pc.overridden = true;
            pc.maxTextureSize = max;
            pc.format = fmt;
            pc.textureCompression = TextureImporterCompression.Compressed;
            pc.compressionQuality = 100;
            imp.SetPlatformTextureSettings(pc);

            imp.SaveAndReimport();
            changed++;
            Debug.Log($"TUNE {path} max={max} fmt={fmt} alpha={alpha} mip=off sRGB={imp.sRGBTexture}");
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"TUNE DONE {changed}/{total}");
        Report();
    }

    public static void Report()
    {
        long sum = 0;
        int n = 0;
        foreach (string path in TexturePaths())
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (imp == null || tex == null) continue;
            var pc = imp.GetPlatformTextureSettings("Standalone");
            long bytes = StorageBytes(tex);
            sum += bytes;
            n++;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "TEXREPORT {0:0.00}MB {1}x{2} {3} mips={4} sRGB={5} pcOverride={6} {7}",
                bytes / 1048576d, tex.width, tex.height, tex.format, tex.mipmapCount,
                imp.sRGBTexture, pc.overridden, path));
        }
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "TEXREPORT TOTAL {0:0.00}MB count={1}", sum / 1048576d, n));
    }

    static string[] TexturePaths()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Folder });
        var paths = new string[guids.Length];
        for (int i = 0; i < guids.Length; i++) paths[i] = AssetDatabase.GUIDToAssetPath(guids[i]);
        Array.Sort(paths, StringComparer.OrdinalIgnoreCase);
        return paths;
    }

    /// <summary>读源文件像素：有任何 alpha &lt; 255 才算真透明。</summary>
    static bool HasRealAlpha(string assetPath)
    {
        string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!t.LoadImage(File.ReadAllBytes(full))) return false;
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
                if (px[i].a < 255) return true;
            return false;
        }
        finally { UnityEngine.Object.DestroyImmediate(t); }
    }

    /// <summary>UnityEditor.TextureUtil.GetStorageMemorySizeLong 是 internal，反射取；取不到就退回运行时估算。</summary>
    static long StorageBytes(Texture tex)
    {
        var type = typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil");
        var m = type?.GetMethod("GetStorageMemorySizeLong", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (m != null) return (long)m.Invoke(null, new object[] { tex });
        return UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
    }
}
