using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 搭一间 3D 房间，把鲸鱼娘放到书桌后面，打灯，出图。
/// 桌子高 0.75 m，正好挡住腰部以下——所以不需要坐姿动画，观感就是"坐在桌后"。
/// batchmode: -executeMethod BuildScene.Run
/// </summary>
public static class BuildScene
{
    const string FbxPath = "Assets/Models/deepseek.fbx";
    const string TexDir = "Assets/Models/Textures";
    const string MapPath = "Assets/Models/material_map.txt";
    const int W = 1400, H = 800;

    static Dictionary<string, string> _map = new Dictionary<string, string>();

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
            if (p.Length == 2) _map[p[0]] = p[1];
        }
    }

    static Texture2D FindTex(string n, Texture2D[] texes)
    {
        if (_map.TryGetValue(n, out var v))
        {
            var nv = Norm(v);
            var t = texes.FirstOrDefault(x => Norm(Path.GetFileNameWithoutExtension(x.name)) == nv)
                 ?? texes.FirstOrDefault(x => Norm(x.name).Contains(nv));
            if (t != null) return t;
        }
        var nm = Norm(n);
        Texture2D best = null; int bs = 0;
        foreach (var t in texes)
        {
            var nt = Norm(Path.GetFileNameWithoutExtension(t.name));
            int run = 0;
            for (int i = 0; i < nm.Length; i++)
                while (i + run < nm.Length && nt.Contains(nm.Substring(i, run + 1))) run++;
            if (run > bs) { bs = run; best = t; }
        }
        return bs >= 4 ? best : null;
    }

    static bool IsSkin(string n)
    {
        n = n.ToLowerInvariant();
        return n.Contains("skin") || n.Contains("hand") || n.Contains("face");
    }

    static bool IsEye(string n)
    {
        n = n.ToLowerInvariant();
        return n.Contains("iris") || n.Contains("eyewhite") || n.Contains("eye_white")
            || n.Contains("lash") || n.Contains("pupil") || n.Contains("mouth");
    }

    static GameObject Box(string name, Vector3 center, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = center;
        go.transform.localScale = size;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Material Mat(Color c, float emission = 0f)
    {
        var sh = Shader.Find("Standard");
        var m = new Material(sh) { color = c };
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
        }
        return m;
    }

    public static void Run()
    {
        LoadMap();

        // 关掉骨骼优化，否则骨骼不会暴露成 Transform，没法摆姿势
        var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (importer != null)
        {
            bool dirty = false;
            if (importer.optimizeGameObjects) { importer.optimizeGameObjects = false; dirty = true; }
            if (importer.animationType != ModelImporterAnimationType.Human) { importer.animationType = ModelImporterAnimationType.Human; dirty = true; }
            if (!importer.importAnimation && importer.animationType == ModelImporterAnimationType.Human) { dirty = true; }
            Debug.Log($"IMPORTER animType={importer.animationType} optGeo={importer.optimizeGameObjects} importAnim={importer.importAnimation}");
            if (dirty) { importer.SaveAndReimport(); AssetDatabase.Refresh(); Debug.Log("IMPORTER reimported"); }
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        var toonShader = Shader.Find("VRM/MToon");
        if (prefab == null || toonShader == null) { Debug.LogError("missing fbx or MToon"); return; }

        var texes = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).ToArray();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------------- 房间 ----------------
        var wallMat = Mat(new Color(0.22f, 0.24f, 0.30f));
        var floorMat = Mat(new Color(0.16f, 0.15f, 0.14f));
        var deskMat = Mat(new Color(0.30f, 0.22f, 0.18f));
        var darkMat = Mat(new Color(0.10f, 0.10f, 0.12f));
        var winMat = Mat(new Color(0.45f, 0.62f, 0.95f), 3.0f);
        var warmMat = Mat(new Color(1.0f, 0.85f, 0.55f), 4.0f);

        // 地面 4 x 3.6
        Box("Floor", new Vector3(0, -0.02f, 1.4f), new Vector3(4.0f, 0.04f, 3.6f), floorMat);
        Box("WallBack", new Vector3(0, 1.35f, 3.25f), new Vector3(4.0f, 2.7f, 0.06f), wallMat);
        Box("WallLeft", new Vector3(-2.0f, 1.35f, 1.4f), new Vector3(0.06f, 2.7f, 3.6f), wallMat);

        // 窗：在背墙上开一个发光的洞（用一块发光板代替，先不做真洞）
        Box("Window", new Vector3(0.75f, 1.72f, 3.19f), new Vector3(1.45f, 1.05f, 0.02f), winMat);
        Box("WindowFrameV", new Vector3(0.75f, 1.72f, 3.17f), new Vector3(0.03f, 1.05f, 0.02f), darkMat);
        Box("WindowFrameH", new Vector3(0.75f, 1.72f, 3.17f), new Vector3(1.45f, 0.03f, 0.02f), darkMat);

        // 书桌：台面 0.75 m
        Box("DeskTop", new Vector3(0, 0.735f, 1.55f), new Vector3(2.6f, 0.05f, 0.75f), deskMat);
        Box("DeskLegL", new Vector3(-1.2f, 0.36f, 1.55f), new Vector3(0.06f, 0.72f, 0.65f), deskMat);
        Box("DeskLegR", new Vector3(1.2f, 0.36f, 1.55f), new Vector3(0.06f, 0.72f, 0.65f), deskMat);

        // 显示器（左前方，稍微转向她）
        var mon = Box("Monitor", new Vector3(-0.85f, 1.11f, 1.85f), new Vector3(0.62f, 0.38f, 0.03f), darkMat);
        mon.transform.rotation = Quaternion.Euler(0, -22f, 0);
        var screen = Box("Screen", new Vector3(-0.85f, 1.11f, 1.83f), new Vector3(0.58f, 0.34f, 0.01f), winMat);
        screen.transform.rotation = Quaternion.Euler(0, -22f, 0);

        // 台灯（桌左端）
        Box("LampPole", new Vector3(-1.05f, 1.05f, 1.75f), new Vector3(0.03f, 0.6f, 0.03f), darkMat);
        Box("LampHead", new Vector3(-1.05f, 1.38f, 1.70f), new Vector3(0.2f, 0.08f, 0.2f), warmMat);

        // ---------------- 角色 ----------------
        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.position = new Vector3(0.05f, 0f, 2.35f);
        inst.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        var renderers = inst.GetComponentsInChildren<Renderer>();
        int withTex = 0;
        foreach (var r in renderers)
        {
            if (r.gameObject.name.ToLowerInvariant().Contains("outline")) { r.enabled = false; continue; }
            var src = r.sharedMaterials;
            for (int i = 0; i < src.Length; i++)
            {
                var old = src[i];
                if (old == null) continue;
                var mat = new Material(toonShader) { name = old.name + "_toon" };
                var t = FindTex(old.name, texes);
                if (t != null) { mat.SetTexture("_MainTex", t); withTex++; }

                Color tint = Color.white;
                if (IsSkin(old.name)) tint = new Color(1.0f, 0.92f, 0.90f);
                mat.SetColor("_Color", tint);
                mat.SetColor("_ShadeColor", new Color(0.58f, 0.60f, 0.75f));
                mat.SetFloat("_ShadeShift", 0f);
                mat.SetFloat("_ShadeToony", 0.85f);
                if (IsEye(old.name)) { mat.SetFloat("_BlendMode", 2f); mat.renderQueue = 3100; }
                src[i] = mat;
            }
            r.sharedMaterials = src;
        }
        Debug.Log("CHAR MATERIALS withTex=" + withTex);

        // 缩放并放到桌面后
        var b0 = renderers[0].bounds;
        foreach (var r in renderers) b0.Encapsulate(r.bounds);
        float s = 1.62f / Mathf.Max(0.01f, b0.size.y);
        inst.transform.localScale = new Vector3(s, s, s);
        inst.transform.position = new Vector3(0.05f, 0f, 2.35f);

        // 手臂放下（T-pose -> 自然下垂）
        int armHits = 0;
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            var n = t.name;
            if (n.IndexOf("Arm", System.StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Shoulder", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Debug.Log("ARM BONE: " + n + "  localEuler=" + t.localEulerAngles);
                armHits++;
            }
        }
        Debug.Log("ARM BONES FOUND: " + armHits);
        var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
        var mrs = inst.GetComponentsInChildren<MeshRenderer>();
        Debug.Log("SKINNED=" + smrs.Length + " MESH=" + mrs.Length);
        var all = inst.GetComponentsInChildren<Transform>();
        Debug.Log("TOTAL TRANSFORMS=" + all.Length);
        for (int i = 0; i < Mathf.Min(all.Length, 25); i++) Debug.Log("T: " + all[i].name);

        // ---------------- 灯光 ----------------
        var winLight = new GameObject("WindowLight").AddComponent<Light>();
        winLight.type = LightType.Directional;
        winLight.color = new Color(0.55f, 0.72f, 1.0f);
        winLight.intensity = 0.9f;
        winLight.transform.rotation = Quaternion.Euler(18f, 196f, 0f);

        var lampLight = new GameObject("LampLight").AddComponent<Light>();
        lampLight.type = LightType.Point;
        lampLight.color = new Color(1.0f, 0.78f, 0.48f);
        lampLight.intensity = 2.2f;
        lampLight.range = 3.2f;
        lampLight.transform.position = new Vector3(-1.0f, 1.30f, 1.68f);

        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.7f, 0.75f, 1.0f);
        fill.intensity = 0.25f;
        fill.transform.rotation = Quaternion.Euler(5f, 20f, 0f);

        // ---------------- 相机 ----------------
        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 34f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
        camGo.transform.position = new Vector3(0.05f, 1.30f, -0.55f);
        camGo.transform.LookAt(new Vector3(0.10f, 1.05f, 2.5f));

        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes("D:/AI/DSHWS/WhaleFocus/docs/preview/room_scene.png", tex.EncodeToPNG());
        Debug.Log("SAVED room_scene.png");
    }
}
