using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 排排坐布局：相机在她左侧(-X)，桌子在她正前方(-Z)，她坐在办公椅上。
/// 挂机 = 转身面向相机；专注 = 面向桌子。
/// batchmode: -executeMethod Seat.Run
/// </summary>
public static class Seat
{
    const string ModelPath = "Assets/Models/deepseek_clean.vrm";
    const int W = 1600, H = 900;

    static Material Mat(Color c, float e = 0f)
    {
        var m = new Material(Shader.Find("Standard")) { color = c };
        if (e > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * e); }
        return m;
    }

    static GameObject Box(string n, Vector3 c, Vector3 s, Material m, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n; go.transform.localScale = s;
        if (parent != null) { go.transform.SetParent(parent, false); go.transform.localPosition = c; }
        else go.transform.position = c;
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
        var darkMat = Mat(new Color(0.08f, 0.08f, 0.10f));
        var chairMat = Mat(new Color(0.11f, 0.12f, 0.16f));
        var winMat = Mat(new Color(0.30f, 0.44f, 0.62f), 0.35f);

        // 房间：桌子在前方 -Z，窗再远一点
        Box("Floor", new Vector3(0f, -0.02f, 0f), new Vector3(10f, 0.04f, 10f), floorMat);
        Box("WallSouth", new Vector3(0f, 1.4f, -3.2f), new Vector3(10f, 2.8f, 0.06f), wallMat);
        Box("Window", new Vector3(-0.5f, 1.62f, -3.14f), new Vector3(2.6f, 1.7f, 0.02f), winMat);

        Box("DeskTop", new Vector3(0f, 0.74f, -1.05f), new Vector3(2.8f, 0.05f, 0.80f), deskMat);
        Box("DeskL", new Vector3(-1.35f, 0.37f, -1.05f), new Vector3(0.06f, 0.74f, 0.74f), deskMat);
        Box("DeskR", new Vector3(1.35f, 0.37f, -1.05f), new Vector3(0.06f, 0.74f, 0.74f), deskMat);
        Box("Monitor", new Vector3(-0.20f, 1.12f, -1.30f), new Vector3(0.62f, 0.38f, 0.04f), darkMat);
        Box("Screen", new Vector3(-0.20f, 1.12f, -1.27f), new Vector3(0.58f, 0.34f, 0.01f), winMat);

        // 办公椅（五星脚）
        var chair = new GameObject("Chair").transform;
        chair.position = new Vector3(0f, 0f, -0.25f);
        Box("Seat", new Vector3(0f, 0.46f, 0f), new Vector3(0.62f, 0.10f, 0.60f), chairMat, chair);
        Box("Back", new Vector3(0f, 0.95f, 0.30f), new Vector3(0.66f, 1.00f, 0.12f), chairMat, chair);
        Box("Post", new Vector3(0f, 0.22f, 0f), new Vector3(0.09f, 0.44f, 0.09f), chairMat, chair);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad;
            var leg = Box("Caster" + i, new Vector3(Mathf.Sin(a) * 0.26f, 0.06f, Mathf.Cos(a) * 0.26f),
                          new Vector3(0.07f, 0.05f, 0.46f), chairMat, chair);
            leg.transform.localRotation = Quaternion.Euler(0f, i * 72f, 0f);
        }

        // 角色
        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.position = new Vector3(0f, 0f, -0.25f);
        inst.transform.rotation = Quaternion.Euler(0f, 0f, 0f);   // 0 = 面向 -X (相机方向)

        // 缩放
        var rs0 = inst.GetComponentsInChildren<Renderer>();
        var b0 = rs0[0].bounds;
        foreach (var r in rs0) b0.Encapsulate(r.bounds);
        float s = 1.62f / Mathf.Max(0.01f, b0.size.y);
        inst.transform.localScale = new Vector3(s, s, s);

        // ---- 材质 ----
        var texes = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Models/Textures" })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).ToArray();
        var map = new System.Collections.Generic.Dictionary<string, string>();
        if (File.Exists("Assets/Models/material_map.txt"))
            foreach (var line in File.ReadAllLines("Assets/Models/material_map.txt"))
            { var kv = line.Split('\t'); if (kv.Length == 2) map[kv[0]] = kv[1]; }
        string NM(string x) { var sb = new System.Text.StringBuilder(); foreach (var ch in x.ToLowerInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch); return sb.ToString(); }
        var toon = Shader.Find("VRM/MToon");
        var vc = Shader.Find("Custom/ToonVC");
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            if (r.gameObject.name.ToLowerInvariant().Contains("outline")) { r.enabled = false; continue; }
            var src = r.sharedMaterials;
            for (int i = 0; i < src.Length; i++)
            {
                var om = src[i]; if (om == null) continue;
                var low = om.name.ToLowerInvariant();
                bool skin = low.Contains("skin") || low.Contains("face");
                var m = new Material(skin && vc != null ? vc : toon) { name = om.name };
                bool ok = low.StartsWith("tripo") || low.Contains("hair") || low.Contains("skirt")
                       || low.Contains("iris") || low.Contains("eyewhite") || low.Contains("pupil") || low.Contains("lash") || skin;
                if (ok && map.TryGetValue(om.name, out var fn))
                {
                    var tk = NM(fn);
                    var t = texes.FirstOrDefault(x => NM(x.name) == tk)
                         ?? texes.FirstOrDefault(x => NM(x.name) == (tk.EndsWith("png") ? tk.Substring(0, tk.Length - 3) : tk));
                    if (t != null) m.SetTexture("_MainTex", t);
                }
                m.SetColor("_Color", Color.white);
                if (skin) m.SetColor("_ShadeColor", new Color(0.78f, 0.70f, 0.74f));
                else { m.SetColor("_ShadeColor", new Color(0.34f, 0.36f, 0.52f)); m.SetFloat("_ShadeToony", 0.95f); }
                if (low.Contains("eyewhite")) m.renderQueue = 3000;
                else if (low.Contains("iris") || low.Contains("pupil")) m.renderQueue = 3010;
                src[i] = m;
            }
            r.sharedMaterials = src;
        }

        // 坐姿：大腿朝前(画面右 = -Z)，小腿朝下
        var thighDir = new Vector3(0f, 0.05f, -1f).normalized;
        var shinDir = new Vector3(0f, -1f, 0.06f).normalized;
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            var n = t.name.ToLowerInvariant();
            if (n.Contains("upleg"))
            {
                t.rotation = Quaternion.FromToRotation(t.up, thighDir) * t.rotation;
            }
            else if (n.Contains("leg") && !n.Contains("upleg") && !n.Contains("fore"))
            {
                t.rotation = Quaternion.FromToRotation(t.up, shinDir) * t.rotation;
            }
            else if (n.Contains("leftarm") && !n.Contains("fore") || n.Contains("rightarm") && !n.Contains("fore"))
            {
                t.rotation = Quaternion.FromToRotation(t.up, (Vector3.down + Vector3.forward * 0.15f).normalized) * t.rotation;
            }
        }

        // 让脚落地：整体下沉
        var rs = inst.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        inst.transform.position += new Vector3(0f, -b.min.y + 0.02f, 0f);
        Debug.Log("SEATED bounds minY=" + b.min.y);

        // 灯光
        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 0.85f;
        key.transform.rotation = Quaternion.Euler(32f, 190f, 0f);
        var warm = new GameObject("Warm").AddComponent<Light>();
        warm.type = LightType.Point;
        warm.color = new Color(1f, 0.80f, 0.52f);
        warm.intensity = 2.6f; warm.range = 3.2f;
        warm.transform.position = new Vector3(-1.1f, 1.32f, -0.90f);

        // 相机在她左侧
        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
        camGo.transform.position = new Vector3(-2.95f, 1.24f, -0.30f);
        camGo.transform.LookAt(new Vector3(0.05f, 0.98f, -0.55f));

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

        Shot(90f, "D:/AI/DSHWS/WhaleFocus/docs/preview/seat_focus.png");     // 面向桌子
        Shot(0f, "D:/AI/DSHWS/WhaleFocus/docs/preview/seat_idle.png");      // 转向相机
    }
}
