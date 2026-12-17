using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 deepseek_clean.vrm 烘焙成可复用的角色预制体：
/// 材质（带贴图、渲染队列）落成 .mat 资产，坐姿（肩部下压）烘进 Prefab。
/// batchmode: -executeMethod BakeCharacter.Run
/// </summary>
public static class BakeCharacter
{
    public const string Source = "Assets/Models/deepseek_clean.vrm";
    public const string Output = "Assets/Prefabs/DSCharacter.prefab";
    const string MatDir = "Assets/Materials/Character";

    public static void Run()
    {
        // 贴图导入设置不可版本化（Assets/Models/Textures 被 gitignore），所以每次烘焙先套一遍
        TextureTuning.Apply();

        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (src == null) { Debug.LogError("BAKE FAIL: 找不到 " + Source); return; }

        EnsureDir("Assets/Prefabs");
        EnsureDir(MatDir);

        var texes = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Models/Textures" })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).ToArray();

        var map = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines("Assets/Models/material_map.txt"))
        {
            var kv = line.Split('\t');
            if (kv.Length == 2) map[kv[0]] = kv[1];
        }

        var inst = (GameObject)Object.Instantiate(src);
        inst.name = "DSCharacter";

        var toon = Shader.Find("VRM/MToon");
        var vc = Shader.Find("Custom/ToonVC");
        if (toon == null) Debug.LogWarning("BAKE WARN: 没找到 VRM/MToon，材质会退回 Standard");
        if (vc == null) Debug.LogWarning("BAKE WARN: 没找到 Custom/ToonVC，皮肤会发白");

        int matIndex = 0;
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            if (r.gameObject.name.ToLowerInvariant().Contains("outline")) { r.enabled = false; continue; }

            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var om = mats[i];
                if (om == null) continue;

                var low = om.name.ToLowerInvariant();
                bool skin = low.Contains("skin") || low.Contains("face");
                var shader = (skin && vc != null) ? vc : (toon != null ? toon : Shader.Find("Standard"));
                var m = MatAsset(om.name, shader, matIndex++);
                m.name = om.name;

                bool wantTex = low.StartsWith("tripo") || low.Contains("hair") || low.Contains("skirt")
                            || low.Contains("iris") || low.Contains("eyewhite") || low.Contains("pupil")
                            || low.Contains("lash") || skin;
                if (wantTex && map.TryGetValue(om.name, out var fn))
                {
                    var tk = Norm(fn);
                    var t = texes.FirstOrDefault(x => Norm(x.name) == tk)
                         ?? texes.FirstOrDefault(x => Norm(x.name) == (tk.EndsWith("png") ? tk.Substring(0, tk.Length - 3) : tk));
                    if (t != null) m.SetTexture("_MainTex", t);
                }

                m.SetColor("_Color", Color.white);
                if (skin) m.SetColor("_ShadeColor", new Color(0.78f, 0.70f, 0.74f));
                else { m.SetColor("_ShadeColor", new Color(0.34f, 0.36f, 0.52f)); m.SetFloat("_ShadeToony", 0.95f); }

                if (low.Contains("eyewhite")) m.renderQueue = 3000;
                else if (low.Contains("iris") || low.Contains("pupil")) m.renderQueue = 3010;

                EditorUtility.SetDirty(m);
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }

        // 坐姿：上臂往下压（世界空间对齐，别猜骨骼本地轴）
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            var n = t.name.ToLowerInvariant();
            if ((n.Contains("leftarm") || n.Contains("rightarm")) && !n.Contains("fore"))
                t.rotation = Quaternion.FromToRotation(t.up, (Vector3.down + Vector3.forward * 0.20f).normalized) * t.rotation;
        }

        // 采样 Mixamo 坐姿：先按站立高度定缩放，再采样、再按坐姿落地
        var standing = Bounds(inst);
        float scale = 1.62f / Mathf.Max(0.01f, standing.size.y);
        inst.transform.localScale = new Vector3(scale, scale, scale);

        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/SeatedIdle.fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip != null) clip.SampleAnimation(inst, 0.4f);
        else Debug.LogWarning("BAKE WARN: 没有坐姿动画，序列化站姿");

        var posed = Bounds(inst);
        inst.transform.position += new Vector3(0f, -posed.min.y + 0.02f, 0f);

        AssetDatabase.SaveAssets();
        var saved = PrefabUtility.SaveAsPrefabAsset(inst, Output);
        Object.DestroyImmediate(inst);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        if (saved == null) { Debug.LogError("BAKE FAIL: 预制体保存失败"); return; }
        Debug.Log("BAKE OK " + Output + " mats=" + matIndex);
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Material MatAsset(string name, Shader shader, int index)
    {
        var safe = new StringBuilder();
        foreach (var ch in name)
            safe.Append(char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_');
        var path = $"{MatDir}/{safe}_{index}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (shader != null) m.shader = shader;
        return m;
    }

    static string Norm(string x)
    {
        var sb = new StringBuilder();
        foreach (var ch in x.ToLowerInvariant())
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }

    static void EnsureDir(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path).Replace('\\', '/');
        var leaf = Path.GetFileName(path);
        EnsureDir(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
