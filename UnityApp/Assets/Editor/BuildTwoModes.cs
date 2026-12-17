using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 照《放松时光》的取景重做：相机在左边斜看，角色坐右侧 3/4 侧，桌面斜向进入画面。
/// batchmode: -executeMethod BuildSceneVrm.Run
/// </summary>
public static class BuildTwoModes
{
    const string ModelPath = "Assets/Models/deepseek_clean.vrm";
    const string TexDir = "Assets/Models/Textures";
    const string MapPath = "Assets/Models/material_map.txt";
    const int W = 1600, H = 900;
    static string OUT_PATH = "D:/AI/DSHWS/WhaleFocus/docs/preview/mode_idle.png";

    static Dictionary<string, string> _map = new Dictionary<string, string>();
    static Dictionary<string, string> _mapNorm = new Dictionary<string, string>();

    static string Norm(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    static void LoadMap()
    {
        foreach (var line in File.ReadAllLines(MapPath))
        {
            var p = line.Split('\t');
            if (p.Length == 2) { _map[p[0]] = p[1]; _mapNorm[Norm(p[0])] = p[1]; }
        }
    }

    static Texture2D FindTex(string n, Texture2D[] texes)
    {
        string v = null;
        if (!_map.TryGetValue(n, out v)) _mapNorm.TryGetValue(Norm(n), out v);
        if (v != null)
        {
            var nv = Norm(v);
            // 映射表里的文件名可能带 .png，Unity 资源名不带，两种都试
            var cands = new[] { nv, nv.EndsWith("png") ? nv.Substring(0, nv.Length - 3) : nv };
            // 先精确匹配两轮，再退到模糊匹配，避免抓错贴图
            foreach (var key in cands)
            {
                var t = texes.FirstOrDefault(x => Norm(x.name) == key);
                if (t != null) return t;
            }
            var loose = texes.FirstOrDefault(x => Norm(x.name).Contains(nv));
            if (loose != null) return loose;
        }
        return null;
    }

    static GameObject Box(string name, Vector3 c, Vector3 s, Material m, float rotY = 0f)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = c;
        go.transform.localScale = s;
        go.transform.rotation = Quaternion.Euler(0, rotY, 0);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static GameObject Cyl(string name, Vector3 c, float r, float h, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.position = c;
        go.transform.localScale = new Vector3(r * 2, h * 0.5f, r * 2);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static Material Mat(Color c, float e = 0f)
    {
        var m = new Material(Shader.Find("Standard")) { color = c };
        if (e > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * e); }
        return m;
    }

    public static void Run()
    {
        LoadMap();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) { Debug.LogError("model missing"); return; }

        var texes = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).ToArray();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.18f, 0.20f, 0.27f);

        var wallMat = Mat(new Color(0.16f, 0.18f, 0.22f));
        var floorMat = Mat(new Color(0.10f, 0.09f, 0.09f));
        var deskMat = Mat(new Color(0.28f, 0.20f, 0.15f));
        var darkMat = Mat(new Color(0.07f, 0.07f, 0.09f));
        var winMat = Mat(new Color(0.30f, 0.44f, 0.62f), 0.35f);
        var warmMat = Mat(new Color(1.0f, 0.78f, 0.45f), 1.6f);
        var tealMat = Mat(new Color(0.35f, 0.85f, 0.85f), 1.4f);
        var chairMat = Mat(new Color(0.10f, 0.11f, 0.14f));

        // ---------- 房间（相机在左，主要看右前） ----------
        Box("Floor", new Vector3(0.3f, -0.02f, 1.6f), new Vector3(11.0f, 0.04f, 9.0f), floorMat);
        Box("WallBack", new Vector3(0.3f, 1.4f, 3.5f), new Vector3(11.0f, 2.8f, 0.06f), wallMat);
        Box("WallRight", new Vector3(3.4f, 1.4f, 1.6f), new Vector3(0.06f, 2.8f, 9.0f), wallMat);
        Box("WallLeft", new Vector3(-3.2f, 1.4f, 1.6f), new Vector3(0.06f, 2.8f, 9.0f), wallMat);

        // 大窗（中偏左）
        Box("Window", new Vector3(-0.55f, 1.62f, 3.44f), new Vector3(2.5f, 1.7f, 0.02f), winMat);
        Box("WinV", new Vector3(-0.55f, 1.62f, 3.42f), new Vector3(0.04f, 1.7f, 0.02f), darkMat);
        Box("WinH", new Vector3(-0.55f, 1.62f, 3.42f), new Vector3(2.5f, 0.04f, 0.02f), darkMat);

        // 窗外城市剪影 + 零星灯火
        var bldgMat = Mat(new Color(0.02f, 0.03f, 0.05f));
        var dotMat = Mat(new Color(1.0f, 0.88f, 0.55f), 2.2f);
        var rnd = new System.Random(20261123);
        for (int b = 0; b < 14; b++)
        {
            float bw = 0.055f + (float)rnd.NextDouble() * 0.075f;
            float bh = 0.18f + (float)rnd.NextDouble() * 0.55f;
            float bx = -1.80f + b * 0.245f;
            Box("Bld" + b, new Vector3(bx, 0.86f + bh * 0.5f, 3.42f), new Vector3(bw, bh, 0.01f), bldgMat);
            int dots = (int)(bh * 9);
            for (int d = 0; d < dots; d++)
            {
                float dx = bx + ((float)rnd.NextDouble() - 0.5f) * bw * 0.7f;
                float dy = 0.88f + (float)rnd.NextDouble() * (bh - 0.05f);
                Box("Dot" + b + "_" + d, new Vector3(dx, dy, 3.410f), new Vector3(0.010f, 0.013f, 0.004f), dotMat);
            }
        }
        // ---------- 桌子：斜向，从画面左下进入 ----------
        var desk = new GameObject("Desk");
        desk.transform.position = new Vector3(0.05f, 0f, 2.98f);
        desk.transform.rotation = Quaternion.Euler(0, 0f, 0);

        GameObject LocalBox(string n, Vector3 local, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            go.transform.SetParent(desk.transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        // L 形：长边 + 右侧回转
        // 转角桌：主边沿窗墙，回转沿左墙
        LocalBox("DeskA", new Vector3(0f, 0.74f, 0f), new Vector3(3.6f, 0.05f, 0.80f), deskMat);
        LocalBox("DeskB", new Vector3(-1.80f, 0.74f, -0.85f), new Vector3(0.80f, 0.05f, 1.70f), deskMat);
        LocalBox("DeskA_L", new Vector3(-1.78f, 0.37f, 0f), new Vector3(0.06f, 0.74f, 0.74f), deskMat);
        LocalBox("DeskA_R", new Vector3(1.78f, 0.37f, 0f), new Vector3(0.06f, 0.74f, 0.74f), deskMat);
        LocalBox("DeskB_L", new Vector3(-2.18f, 0.37f, -0.85f), new Vector3(0.06f, 0.74f, 1.66f), deskMat);
        LocalBox("DeskB_R", new Vector3(-1.42f, 0.37f, -0.85f), new Vector3(0.06f, 0.74f, 1.66f), deskMat);
        LocalBox("DeskPanelA", new Vector3(0f, 0.37f, -0.38f), new Vector3(3.6f, 0.72f, 0.03f), deskMat);

        // 桌面杂物
        var mug = GameObject.CreatePrimitive(PrimitiveType.Cylinder); mug.name = "Mug"; mug.transform.SetParent(desk.transform, false); mug.transform.localPosition = new Vector3(0.30f, 0.80f, 0.18f); mug.transform.localScale = new Vector3(0.085f, 0.055f, 0.085f); Object.DestroyImmediate(mug.GetComponent<Collider>()); mug.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.93f, 0.93f, 0.95f));
        LocalBox("Book1", new Vector3(0.35f, 0.765f, -0.02f), new Vector3(0.26f, 0.028f, 0.18f), Mat(new Color(0.55f, 0.22f, 0.20f)));
        LocalBox("Book2", new Vector3(0.37f, 0.792f, -0.03f), new Vector3(0.24f, 0.026f, 0.17f), Mat(new Color(0.25f, 0.35f, 0.55f)));
        LocalBox("Book3", new Vector3(0.33f, 0.819f, -0.01f), new Vector3(0.22f, 0.024f, 0.16f), Mat(new Color(0.22f, 0.45f, 0.35f)));
        LocalBox("Keyboard", new Vector3(-0.62f, 0.775f, -0.12f), new Vector3(0.46f, 0.025f, 0.17f), Mat(new Color(0.12f, 0.13f, 0.16f)));
        LocalBox("Keys", new Vector3(-0.62f, 0.790f, -0.12f), new Vector3(0.42f, 0.012f, 0.13f), Mat(new Color(0.70f, 0.72f, 0.78f)));
        LocalBox("Notebook", new Vector3(0.05f, 0.775f, -0.10f), new Vector3(0.30f, 0.02f, 0.22f), Mat(new Color(0.94f, 0.93f, 0.90f)));
        LocalBox("Pen", new Vector3(0.16f, 0.790f, -0.16f), new Vector3(0.14f, 0.012f, 0.012f), Mat(new Color(0.20f, 0.22f, 0.35f)));
        LocalBox("Pot", new Vector3(-1.05f, 0.79f, 0.16f), new Vector3(0.09f, 0.10f, 0.09f), Mat(new Color(0.75f, 0.72f, 0.66f)));
        LocalBox("Leaves", new Vector3(-1.05f, 0.90f, 0.16f), new Vector3(0.13f, 0.12f, 0.13f), Mat(new Color(0.20f, 0.42f, 0.24f)));
        LocalBox("Radio", new Vector3(-0.45f, 0.82f, 0.08f), new Vector3(0.22f, 0.15f, 0.10f), Mat(new Color(0.55f, 0.48f, 0.40f)));

        // 台灯（左端），青色灯罩
        LocalBox("LampPole", new Vector3(-1.05f, 1.05f, -0.1f), new Vector3(0.03f, 0.62f, 0.03f), darkMat);
        LocalBox("LampHead", new Vector3(-1.05f, 1.38f, -0.05f), new Vector3(0.22f, 0.07f, 0.22f), tealMat);

        // 显示器（最左，只露一半）
        LocalBox("Monitor", new Vector3(-1.85f, 1.15f, 0.05f), new Vector3(0.5f, 0.34f, 0.03f), darkMat);
        LocalBox("Screen", new Vector3(-1.85f, 1.15f, 0.03f), new Vector3(0.47f, 0.31f, 0.01f), winMat);


        // ---------- 角色 ----------
        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.position = new Vector3(0.10f, 0f, 2.32f);
        inst.transform.rotation = Quaternion.Euler(0f, -55f, 0f);

        // 用世界空间方向对齐：把上臂骨骼的 +Y 转到"朝下略向前"，左右自动一致
        var armDown = (Vector3.down + Vector3.forward * 0.18f).normalized;
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            var n = t.name.ToLowerInvariant();
            bool isUpper = (n.Contains("leftarm") || n.Contains("rightarm")) && !n.Contains("fore");
            if (!isUpper) continue;
            var delta = Quaternion.FromToRotation(t.up, armDown);
            t.rotation = delta * t.rotation;
            Debug.Log("ARM ALIGNED: " + t.name);
        }
        var idleRot = Quaternion.Euler(0f, -55f, 0f);
        var focusRot = Quaternion.Euler(0f, 35f, 0f);
        inst.transform.rotation = idleRot;
        var renderers = inst.GetComponentsInChildren<Renderer>();
        var b0 = renderers[0].bounds;
        foreach (var r in renderers) b0.Encapsulate(r.bounds);
        float s = 1.72f / Mathf.Max(0.01f, b0.size.y);
        inst.transform.localScale = new Vector3(s, s, s);

        var toon = Shader.Find("VRM/MToon");
        int withTex = 0;
        foreach (var r in renderers)
        {
            if (r.gameObject.name.ToLowerInvariant().Contains("outline")) { r.enabled = false; continue; }
            var src = r.sharedMaterials;
            for (int i = 0; i < src.Length; i++)
            {
                var old = src[i];
                if (old == null) continue;
                var low = old.name.ToLowerInvariant();
                var vcShader = Shader.Find("Custom/ToonVC");
                bool skinMat = low.Contains("skin") || low.Contains("face");
                var m = new Material(skinMat && vcShader != null ? vcShader : toon) { name = old.name };
                var t = FindTex(old.name, texes);
                // 只给 UV 对得上的材质挂贴图；其余回退纯色，宁白勿错
                bool uvSafe = low.StartsWith("tripo") || low.Contains("hair") || low.Contains("skirt")
                    || low.Contains("iris") || low.Contains("eyewhite") || low.Contains("pupil") || low.Contains("lash")
                    || skinMat;
                if (!uvSafe) t = null;
                if (t != null) { m.SetTexture("_MainTex", t); withTex++; }
                m.SetColor("_Color", Color.white);
                if (skinMat) m.SetColor("_ShadeColor", new Color(0.78f, 0.70f, 0.74f)); else m.SetColor("_ShadeColor", new Color(0.34f, 0.36f, 0.52f));
                m.SetFloat("_ShadeShift", 0.1f);
                m.SetFloat("_ShadeToony", 0.95f);

                // 眼睛分层：眼白 -> 虹膜 -> 睫毛，全部不透明，只靠队列排序
                if (low.Contains("eyewhite")) m.renderQueue = 3000;
                else if (low.Contains("iris") || low.Contains("pupil")) m.renderQueue = 3010;
                else if (low.Contains("lash") || low.Contains("brow")) m.renderQueue = 3020;
                else if (low.Contains("mouth")) { m.SetFloat("_BlendMode", 2f); m.renderQueue = 3030; }

                src[i] = m;
            }
            r.sharedMaterials = src;
        }
        Debug.Log("MATERIALS withTex=" + withTex);

        // ---------- 灯光 ----------
        var lampLight = new GameObject("LampLight").AddComponent<Light>();
        lampLight.type = LightType.Point;
        lampLight.color = new Color(1.0f, 0.80f, 0.52f);
        lampLight.intensity = 4.2f;
        lampLight.range = 3.4f;
        lampLight.transform.position = new Vector3(-1.28f, 1.28f, 1.95f);

        var winLight = new GameObject("WinLight").AddComponent<Light>();
        winLight.type = LightType.Directional;
        winLight.color = new Color(0.44f, 0.58f, 0.92f);
        winLight.intensity = 0.30f;
        winLight.transform.rotation = Quaternion.Euler(14f, 168f, 0f);

        var rim = new GameObject("Rim").AddComponent<Light>();
        rim.type = LightType.Point;
        rim.color = new Color(0.55f, 0.65f, 1.0f);
        rim.intensity = 1.1f;
        rim.range = 2.6f;
        rim.transform.position = new Vector3(1.9f, 1.55f, 2.4f);

        var front = new GameObject("Front").AddComponent<Light>();
        front.type = LightType.Point;
        front.color = new Color(1.0f, 0.95f, 0.92f);
        front.intensity = 1.20f;
        front.range = 4.0f;
        front.transform.position = new Vector3(-0.85f, 1.55f, -0.35f);

        // ---------- 相机：左后方斜看 ----------
        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 45f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.06f);
        camGo.transform.position = new Vector3(-1.12f, 1.40f, 1.28f);
        camGo.transform.LookAt(new Vector3(0.25f, 1.06f, 2.42f));

        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(OUT_PATH, tex.EncodeToPNG());
        Debug.Log("SAVED idle");

        inst.transform.rotation = focusRot;
        cam.Render();
        RenderTexture.active = rt;
        var tex2 = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex2.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex2.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(OUT_PATH.Replace(".png", "_focus.png"), tex2.EncodeToPNG());
        Debug.Log("SAVED focus");
    }
}
