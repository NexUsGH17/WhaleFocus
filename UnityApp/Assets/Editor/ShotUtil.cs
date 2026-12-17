using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 出图工具：把相机渲到 RenderTexture 再写 PNG。
/// </summary>
public static class ShotUtil
{
    public static void Render(Camera cam, int w, int h, string file)
    {
        var rt = cam.targetTexture;
        bool own = rt == null;
        if (own) { rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; }

        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        if (own) { cam.targetTexture = null; Object.DestroyImmediate(rt); }
        Debug.Log("SHOT " + file);
    }
}
