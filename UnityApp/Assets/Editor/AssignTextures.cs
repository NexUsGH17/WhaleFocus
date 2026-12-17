using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 不依赖 FBX 自动材质映射：按名字相似度把 Textures 目录里的图挂回每个 renderer。
/// batchmode: -executeMethod AssignTextures.Run
/// </summary>
public static class AssignTextures
{
    const string FbxPath = "Assets/Models/deepseek.fbx";
    const string TexDir = "Assets/Models/Textures";
    const int W = 700, H = 1000;

    static string Norm(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in s.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    static int Score(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 10000;
        if (b.Contains(a) || a.Contains(b)) return 5000 + Mathf.Min(a.Length, b.Length);
        int best = 0, run = 0;
        for (int i = 0; i < a.Length; i++)
        {
            run = 0;
            for (int j = 0; j < b.Length && i + run < a.Length; j++)
            {
                if (a[i + run] == b[j]) { run++; best = Mathf.Max(best, run); }
                else break;
            }
        }
        return best * 10;
    }

    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (prefab == null) { Debug.LogError("no fbx"); return; }

        var texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir });
        var texes = texGuids
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).ToArray();
        Debug.Log("TEXTURES FOUND: " + texes.Length);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        var renderers = inst.GetComponentsInChildren<Renderer>();
        int assigned = 0, missed = 0;

        foreach (var r in renderers)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                var matName = Norm(mats[i].name);
                Texture2D best = null;
                int bestScore = 0;
                foreach (var t in texes)
                {
                    int sc = Score(matName, Norm(Path.GetFileNameWithoutExtension(t.name)));
                    if (sc > bestScore) { bestScore = sc; best = t; }
                }
                // 眼睛类材质走显式规则，模糊匹配不可靠
                var low = mats[i].name.ToLowerInvariant();
                if (low.Contains("iris") || low.Contains("white") || low.Contains("eye"))
                {
                    bool right = low.Contains("_r") || low.Contains("right");
                    string want = low.Contains("iris")
                        ? (right ? "texr_iris_base" : "texl_iris_base")
                        : (right ? "texr_white" : "texl_white");
                    var hit = texes.FirstOrDefault(t => Norm(t.name).Contains(want));
                    if (hit != null && mats[i].HasProperty("_MainTex"))
                    {
                        mats[i].SetTexture("_MainTex", hit);
                        mats[i].SetColor("_Color", Color.white);
                        assigned++;
                        continue;
                    }
                }
                if (best != null && bestScore > 25)
                {
                    if (mats[i].HasProperty("_MainTex"))
                    {
                        mats[i].SetTexture("_MainTex", best);
                        mats[i].SetColor("_Color", Color.white);
                        assigned++;
                    }
                }
                else
                {
                    missed++;
                }
            }
            r.sharedMaterials = mats;
        }
        Debug.Log($"TEXTURE ASSIGN assigned={assigned} missed={missed}");

        // 相机 / 灯光
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        var center = bounds.center;
        var size = bounds.size;

        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.15f;
        key.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.55f;
        fill.transform.rotation = Quaternion.Euler(10f, 20f, 0f);

        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);
        float dist = (size.y / 0.88f) * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        var target = center + Vector3.up * (size.y * 0.02f);
        camGo.transform.position = target + new Vector3(0f, 0f, -dist);
        camGo.transform.LookAt(target);

        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes("D:/AI/DSHWS/WhaleFocus/docs/preview/model_textured.png", tex.EncodeToPNG());
        Debug.Log("SAVED model_textured.png");
    }
}
