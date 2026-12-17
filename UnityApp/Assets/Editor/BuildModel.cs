using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 用 MToon 重建卡通材质。
/// 贴图来源：Blender 导出的 material_map.txt（材质名 → 贴图名），不再靠猜测。
/// batchmode: -executeMethod BuildModel.Run
/// </summary>
public static class BuildModel
{
    const string FbxPath = "Assets/Models/deepseek.fbx";
    const string TexDir = "Assets/Models/Textures";
    const string MapPath = "Assets/Models/material_map.txt";
    const int W = 700, H = 1000;
    const float TargetHeight = 1.62f;

    static Dictionary<string, string> _map = new Dictionary<string, string>();

    static string Norm(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in s.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    static string Strip(string s)
    {
        int i = s.LastIndexOf('.');
        if (i > 0 && s.Length - i <= 5) return s.Substring(0, i);
        return s;
    }

    static void LoadMap()
    {
        if (!File.Exists(MapPath)) { Debug.LogError("no map: " + MapPath); return; }
        foreach (var line in File.ReadAllLines(MapPath))
        {
            var parts = line.Split('\t');
            if (parts.Length == 2 && !_map.ContainsKey(parts[0])) _map[parts[0]] = parts[1];
        }
        Debug.Log("MAP ENTRIES: " + _map.Count);
    }

    static bool IsEyeOrMouth(string n)
    {
        n = n.ToLowerInvariant();
        return n.Contains("iris") || n.Contains("eyewhite") || n.Contains("eye_white")
            || n.Contains("lash") || n.Contains("pupil") || n.Contains("mouth")
            || n.Contains("口") || n.Contains("嘴");
    }

    static Texture2D FindTex(string matName, Texture2D[] texes)
    {
        string want = null;
        if (_map.TryGetValue(matName, out var v)) want = v;
        else if (_map.TryGetValue(Strip(matName), out var v2)) want = v2;

        if (want != null)
        {
            var nw = Norm(want);
            var exact = texes.FirstOrDefault(t => Norm(Path.GetFileNameWithoutExtension(t.name)) == nw);
            if (exact != null) return exact;
            var contains = texes.FirstOrDefault(t => Norm(t.name).Contains(nw));
            if (contains != null) return contains;
        }

        // 兜底：按名字最长公共片段
        var nm = Norm(matName);
        Texture2D best = null;
        int bestScore = 0;
        foreach (var t in texes)
        {
            var nt = Norm(Path.GetFileNameWithoutExtension(t.name));
            if (nt.Length == 0) continue;
            int run = 0;
            for (int i = 0; i < nm.Length; i++)
                while (i + run < nm.Length && nt.Contains(nm.Substring(i, run + 1))) run++;
            if (run > bestScore) { bestScore = run; best = t; }
        }
        return bestScore >= 4 ? best : null;
    }

    public static void Run()
    {
        LoadMap();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (prefab == null) { Debug.LogError("no fbx"); return; }

        var toonShader = Shader.Find("VRM/MToon");
        if (toonShader == null) { Debug.LogError("MToon missing"); return; }

        var texes = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).ToArray();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        var renderers = inst.GetComponentsInChildren<Renderer>();
        int withTex = 0, noTex = 0, eye = 0;

        foreach (var r in renderers)
        {
            // 描边反壳网格会盖住本体，先关掉，描边稍后单独做
            if (r.gameObject.name.ToLowerInvariant().Contains("outline"))
            {
                r.enabled = false;
                continue;
            }
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var old = src[i];
                if (old == null) { dst[i] = null; continue; }

                var mat = new Material(toonShader) { name = old.name + "_toon" };
                var tex = FindTex(old.name, texes);
                if (tex != null) { mat.SetTexture("_MainTex", tex); withTex++; }
                else { noTex++; Debug.Log("NO TEX: " + old.name); }

                mat.SetColor("_Color", Color.white);
                mat.SetColor("_ShadeColor", new Color(0.60f, 0.64f, 0.80f));
                mat.SetFloat("_ShadeShift", 0f);
                mat.SetFloat("_ShadeToony", 0.85f);

                if (IsEyeOrMouth(old.name))
                {
                    mat.SetFloat("_BlendMode", 2f);
                    mat.renderQueue = 3100;
                    r.sortingOrder = 10;
                    eye++;
                }
                dst[i] = mat;
            }
            r.sharedMaterials = dst;
        }
        Debug.Log($"MATERIALS withTex={withTex} noTex={noTex} eye={eye}");

        var b0 = renderers[0].bounds;
        foreach (var r in renderers) b0.Encapsulate(r.bounds);
        float s = TargetHeight / Mathf.Max(0.01f, b0.size.y);
        inst.transform.localScale = new Vector3(s, s, s);

        var rs = inst.GetComponentsInChildren<Renderer>();
        var bounds = rs[0].bounds;
        foreach (var r in rs) bounds.Encapsulate(r.bounds);
        var center = bounds.center;
        var size = bounds.size;

        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 0.55f;
        key.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = 0.28f;
        fill.transform.rotation = Quaternion.Euler(10f, 20f, 0f);

        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);
        float dist = (size.y / 0.9f) * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        var target = center + Vector3.up * (size.y * 0.06f);
        camGo.transform.position = target + new Vector3(0f, 0f, -dist);
        camGo.transform.LookAt(target);

        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex2 = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex2.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex2.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes("D:/AI/DSHWS/WhaleFocus/docs/preview/model_toon.png", tex2.EncodeToPNG());
        Debug.Log("SAVED model_toon.png");
    }
}
