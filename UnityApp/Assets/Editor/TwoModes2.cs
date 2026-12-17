using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 按俯视关系搭建：相机在她右边(+X)，桌子在她正前方(+Z)，窗在更远的 +Z。
/// 挂机 = 转身面向相机(180)；专注 = 面向桌子(270)。
/// batchmode: -executeMethod TwoModes2.Run
/// </summary>
public static class TwoModes2
{
    const string ModelPath = "Assets/Models/deepseek_clean.vrm";
    const int W = 1600, H = 900;

    static Material Mat(Color c, float e = 0f)
    {
        var m = new Material(Shader.Find("Standard")) { color = c };
        if (e > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * e); }
        return m;
    }

    static GameObject Box(string n, Vector3 c, Vector3 s, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n; go.transform.position = c; go.transform.localScale = s;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) { Debug.LogError("no model"); return; }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.20f, 0.22f, 0.30f);

        var wallMat = Mat(new Color(0.16f, 0.18f, 0.24f));
        var floorMat = Mat(new Color(0.10f, 0.09f, 0.09f));
        var deskMat = Mat(new Color(0.28f, 0.20f, 0.15f));
        var darkMat = Mat(new Color(0.07f, 0.07f, 0.09f));
        var winMat = Mat(new Color(0.30f, 0.44f, 0.62f), 0.35f);

        // 地面 / 后墙(北) / 右墙(东)
        Box("Floor", new Vector3(0f, -0.02f, 0.6f), new Vector3(10f, 0.04f, 8f), floorMat);
        Box("WallNorth", new Vector3(0f, 1.4f, 3.0f), new Vector3(10f, 2.8f, 0.06f), wallMat);
        Box("WallEast", new Vector3(4.0f, 1.4f, 0.6f), new Vector3(0.06f, 2.8f, 8f), wallMat);

        // 窗（北墙）
        Box("Window", new Vector3(-0.6f, 1.62f, 2.94f), new Vector3(2.6f, 1.7f, 0.02f), winMat);

        // 桌子：在她正前方 (+Z)，沿 X 展开
        Box("DeskTop", new Vector3(0f, 0.74f, 1.02f), new Vector3(2.8f, 0.05f, 0.80f), deskMat);
        Box("DeskL", new Vector3(-1.35f, 0.37f, 1.02f), new Vector3(0.06f, 0.74f, 0.74f), deskMat);
        Box("DeskR", new Vector3(1.35f, 0.37f, 1.02f), new Vector3(0.06f, 0.74f, 0.74f), deskMat);
        Box("DeskPanel", new Vector3(0f, 0.37f, 0.64f), new Vector3(2.8f, 0.72f, 0.03f), deskMat);
        Box("Monitor", new Vector3(0.35f, 1.12f, 1.30f), new Vector3(0.62f, 0.38f, 0.04f), darkMat);
        Box("Screen", new Vector3(0.35f, 1.12f, 1.27f), new Vector3(0.58f, 0.34f, 0.01f), winMat);

        // 角色
        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.position = new Vector3(0f, 0f, 0.30f);

        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            var n = t.name.ToLowerInvariant();
            bool isUpper = (n.Contains("leftarm") || n.Contains("rightarm")) && !n.Contains("fore");
            if (!isUpper) continue;
            var delta = Quaternion.FromToRotation(t.up, (Vector3.down + Vector3.forward * 0.18f).normalized);
            t.rotation = delta * t.rotation;
        }

        // ---- 挂材质（映射表 + 顶点色着色器）----
        var texes = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Models/Textures" })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).ToArray();
        var map = new System.Collections.Generic.Dictionary<string, string>();
        if (File.Exists("Assets/Models/material_map.txt"))
            foreach (var line in File.ReadAllLines("Assets/Models/material_map.txt"))
            {
                var kv = line.Split('\t');
                if (kv.Length == 2) map[kv[0]] = kv[1];
            }
        string N(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var ch in s.ToLowerInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }
        var toon = Shader.Find("VRM/MToon");
        var vc = Shader.Find("Custom/ToonVC");
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            if (r.gameObject.name.ToLowerInvariant().Contains("outline")) { r.enabled = false; continue; }
            var src = r.sharedMaterials;
            for (int i = 0; i < src.Length; i++)
            {
                var oldMat = src[i];
                if (oldMat == null) continue;
                var low = oldMat.name.ToLowerInvariant();
                bool skin = low.Contains("skin") || low.Contains("face");
                var m = new Material(skin && vc != null ? vc : toon) { name = oldMat.name };
                bool uvSafe = low.StartsWith("tripo") || low.Contains("hair") || low.Contains("skirt")
                    || low.Contains("iris") || low.Contains("eyewhite") || low.Contains("pupil") || low.Contains("lash") || skin;
                if (uvSafe && map.TryGetValue(oldMat.name, out var fn))
                {
                    var tkey = N(fn);
                    var t = texes.FirstOrDefault(x => N(x.name) == tkey)
                         ?? texes.FirstOrDefault(x => N(x.name) == (tkey.EndsWith("png") ? tkey.Substring(0, tkey.Length - 3) : tkey));
                    if (t != null) m.SetTexture("_MainTex", t);
                }
                m.SetColor("_Color", Color.white);
                if (skin) m.SetColor("_ShadeColor", new Color(0.78f, 0.70f, 0.74f));
                else { m.SetColor("_ShadeColor", new Color(0.34f, 0.36f, 0.52f)); m.SetFloat("_ShadeToony", 0.95f); }
                if (low.Contains("eyewhite")) m.renderQueue = 3000;
                else if (low.Contains("iris") || low.Contains("pupil")) m.renderQueue = 3010;
                else if (low.Contains("lash")) m.renderQueue = 3020;
                src[i] = m;
            }
            r.sharedMaterials = src;
        }

        var rs = inst.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float s = 1.62f / Mathf.Max(0.01f, b.size.y);
        inst.transform.localScale = new Vector3(s, s, s);

        // 灯光
        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 0.9f;
        key.transform.rotation = Quaternion.Euler(35f, 205f, 0f);

        var warm = new GameObject("Warm").AddComponent<Light>();
        warm.type = LightType.Point;
        warm.color = new Color(1.0f, 0.80f, 0.52f);
        warm.intensity = 2.4f; warm.range = 3.0f;
        warm.transform.position = new Vector3(-1.0f, 1.30f, 1.10f);

        // 相机：她右边 (+X)
        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 38f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
        camGo.transform.position = new Vector3(2.85f, 1.28f, 0.42f);
        camGo.transform.LookAt(new Vector3(-0.05f, 1.00f, 0.62f));

        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;

        void Shot(float yaw, string file)
        {
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Debug.Log("SHOT " + file);
        }

        Shot(180f, "D:/AI/DSHWS/WhaleFocus/docs/preview/m2_idle.png");
        Shot(270f, "D:/AI/DSHWS/WhaleFocus/docs/preview/m2_focus.png");
    }
}
