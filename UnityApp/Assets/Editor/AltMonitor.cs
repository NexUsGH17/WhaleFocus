using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Finds the monitor meshes in Models/StreamerAlt/streamer_room_alt.fbx.
/// batchmode: -executeMethod AltMonitor.Probe / AltMonitor.Shoot
/// </summary>
public static class AltMonitor
{
    public const string Fbx = "Assets/Models/StreamerAlt/streamer_room_alt.fbx";
    const string ShotDir = "D:/AI/DSHWS/WhaleFocus/docs/alt_monitor/";

    static GameObject Spawn()
    {
        AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        if (prefab == null) { Debug.LogError("ALT missing fbx"); return null; }
        return (GameObject)Object.Instantiate(prefab);
    }

    public static void Probe()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = Spawn(); if (go == null) return;
        var all = SceneFactoryBounds(go);
        Debug.Log($"ALT root bounds min={all.min:F3} max={all.max:F3}");
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds; var s = b.size;
            var sorted = new[] { s.x, s.y, s.z }.OrderBy(v => v).ToArray();
            var mf = r.GetComponent<MeshFilter>();
            int vc = mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : 0;
            string mats = string.Join(",", r.sharedMaterials.Select(m => m == null ? "null" : m.name + "#" + ColorUtility.ToHtmlStringRGB(m.HasProperty("_Color") ? m.color : Color.black)));
            bool flat = sorted[0] < 0.12f && sorted[2] > 0.4f;
            Debug.Log($"ALT {(flat ? "FLAT " : "")}{Path(r.transform)} c={b.center:F2} size={s:F2} v={vc} mats={mats}");
        }
    }

    /// <summary>Render each listed mesh alone: -executeMethod AltMonitor.Shoot (names from ALT_NAMES env, comma-separated)</summary>
    public static void Shoot()
    {
        var names = (System.Environment.GetEnvironmentVariable("ALT_NAMES") ?? "").Split(',').Where(n => n.Length > 0).ToArray();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = Spawn(); if (go == null) return;
        var lightGo = new GameObject("L"); var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.2f;
        lightGo.transform.rotation = Quaternion.Euler(40, 30, 0);
        RenderSettings.ambientLight = Color.gray;
        var cam = new GameObject("C").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.2f, 0.25f);
        var rs = go.GetComponentsInChildren<Renderer>(true);
        // whole room overview
        Frame(cam, SceneFactoryBounds(go), new Vector3(1, 0.8f, -1));
        ShotUtil.Render(cam, 1024, 768, ShotDir + "_room.png");
        foreach (var n in names)
        {
            var target = rs.Where(r => r.name == n || r.transform.parent != null && r.transform.parent.name == n).ToArray();
            if (target.Length == 0) { Debug.LogWarning("ALT no " + n); continue; }
            foreach (var r in rs) r.enabled = target.Contains(r);
            var b = target[0].bounds; foreach (var r in target) b.Encapsulate(r.bounds);
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                Frame(cam, b, dir + Vector3.up * 0.3f);
                ShotUtil.Render(cam, 512, 384, ShotDir + n + "_" + DirName(dir) + ".png");
            }
        }
        foreach (var r in rs) r.enabled = true;
    }

    public static readonly string[] Parts =
        { "монітор", "монітор.001", "монітор.002", "монітор.003", "монітор.005", "ніжка", "ніжка.001", "підставка", "Cube.007" };

    /// <summary>Whole monitor set from the user's side (-x) and behind, then each part from -x with mesh-normal stats.</summary>
    public static void Group()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = Spawn(); if (go == null) return;
        RenderSettings.ambientLight = Color.white;
        var cam = new GameObject("C").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.5f, 0.2f, 0.2f);
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var set = rs.Where(r => Parts.Contains(r.name)).ToArray();
        var b = set[0].bounds; foreach (var r in set) b.Encapsulate(r.bounds);
        Debug.Log($"ALT set bounds min={b.min:F3} max={b.max:F3}");
        foreach (var r in rs) r.enabled = set.Contains(r);
        Frame(cam, b, new Vector3(-1, 0.15f, 0)); ShotUtil.Render(cam, 800, 500, ShotDir + "set_front.png");
        Frame(cam, b, new Vector3(1, 0.15f, 0)); ShotUtil.Render(cam, 800, 500, ShotDir + "set_back.png");
        foreach (var p in set)
        {
            foreach (var r in rs) r.enabled = r == p;
            Frame(cam, b, new Vector3(-1, 0.15f, 0)); ShotUtil.Render(cam, 400, 250, ShotDir + "part_" + p.name + ".png");
            var mf = p.GetComponent<MeshFilter>(); var n = Vector3.zero;
            foreach (var v in mf.sharedMesh.normals) n += p.transform.TransformDirection(v);
            var m = p.sharedMaterial;
            Debug.Log($"ALT PART {p.name} avgN={(n / Mathf.Max(1, mf.sharedMesh.vertexCount)):F2} min={p.bounds.min:F3} max={p.bounds.max:F3} mat={m.name} shader={m.shader.name} col={m.color} tex={(m.mainTexture ? m.mainTexture.name : "-")} emis={(m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")}");
        }
    }

    public const string OutDir = "Assets/Models/StreamerAlt/Resources";
    public const string PrefabPath = OutDir + "/alt_monitor_dual.prefab";
    static readonly string[] ScreenParts = { "монітор", "монітор.001" };

    /// <summary>
    /// Bake the dual curved monitor set into Resources/alt_monitor_dual.prefab:
    /// pivot = bottom centre of the stand legs, local +z = screen side (FBX -x), metres, unscaled.
    /// Screens get "screen_alt" (screen_abstract albedo + emission) so SceneFactory's screen glow finds them.
    /// batchmode: -executeMethod AltMonitor.MakePrefab
    /// </summary>
    public static void MakePrefab()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = Spawn(); if (go == null) return;
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Models/StreamerAlt", "Resources");

        var shader = Shader.Find("Standard");
        var screen = SaveMat(new Material(shader) { name = "screen_alt" }, "screen_alt");
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(WhaleFocus.SceneFactory.ScreenAbstractAsset);
        screen.mainTexture = tex; screen.color = Color.white;
        screen.EnableKeyword("_EMISSION");
        screen.SetTexture("_EmissionMap", tex);
        screen.SetColor("_EmissionColor", new Color(0.55f, 0.75f, 1f) * 1.2f);
        screen.SetFloat("_Glossiness", 0.75f); screen.SetFloat("_Metallic", 0f);
        screen.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        var body = SaveMat(new Material(shader) { name = "alt_monitor_body" }, "alt_monitor_body");
        body.color = new Color(0.07f, 0.075f, 0.09f); body.SetFloat("_Glossiness", 0.45f); body.SetFloat("_Metallic", 0.2f);
        EditorUtility.SetDirty(screen); EditorUtility.SetDirty(body);

        var rs = go.GetComponentsInChildren<Renderer>(true).Where(r => Parts.Contains(r.name)).ToArray();
        var legs = rs.Where(r => r.name.StartsWith("ніжка")).ToArray();
        var lb = legs[0].bounds; foreach (var r in legs) lb.Encapsulate(r.bounds);
        var pivot = new Vector3(lb.center.x, lb.min.y, lb.center.z);
        var R = Quaternion.Euler(0f, 90f, 0f);   // FBX -x (screen side) -> local +z

        var root = new GameObject("alt_monitor_dual");
        foreach (var r in rs)
        {
            var mf = r.GetComponent<MeshFilter>();
            var c = new GameObject(r.name);
            c.transform.SetParent(root.transform, false);
            c.transform.localPosition = R * (r.transform.position - pivot);
            c.transform.localRotation = R * r.transform.rotation;
            c.transform.localScale = r.transform.lossyScale;
            c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var mr = c.AddComponent<MeshRenderer>();
            bool isScreen = ScreenParts.Contains(r.name);
            mr.sharedMaterials = Enumerable.Repeat(isScreen ? screen : body, r.sharedMaterials.Length).ToArray();
            var uv = mf.sharedMesh.uv;
            Debug.Log($"ALT BAKE {r.name} screen={isScreen} uv={(uv != null ? uv.Length : 0)} subs={mf.sharedMesh.subMeshCount}");
        }
        var b = WhaleFocus.SceneFactory.RendererBounds(root);
        Debug.Log($"ALT PREFAB bounds min={b.min:F3} max={b.max:F3} size={b.size:F3}");
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        AssetDatabase.SaveAssets();
        Debug.Log("ALT PREFAB saved " + PrefabPath);
    }

    static Material SaveMat(Material m, string n)
    {
        var path = OutDir + "/" + n + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) { existing.shader = m.shader; return existing; }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static string DirName(Vector3 d) => d == Vector3.forward ? "pz" : d == Vector3.back ? "nz" : d == Vector3.right ? "px" : "nx";

    static void Frame(Camera cam, Bounds b, Vector3 dir)
    {
        float d = b.extents.magnitude * 2.6f + 0.1f;
        cam.transform.position = b.center + dir.normalized * d;
        cam.transform.LookAt(b.center);
        cam.nearClipPlane = 0.01f; cam.farClipPlane = d * 4;
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

    static Bounds SceneFactoryBounds(GameObject go) => WhaleFocus.SceneFactory.RendererBounds(go);
}
