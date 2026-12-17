using UnityEditor;
using UnityEngine;

/// <summary>
/// WO-016 探针：打印 Modern Office prefab 的包围盒（实例化于原点、无旋转）。
/// batchmode: -executeMethod RoomProbe.Run
/// </summary>
public static class RoomProbe
{
    static readonly string[] Names =
    {
        "Chair", "Chair 2 (1)", "Table 1", "Table 2", "file cabinet", "Closet 11", "Lamp1", "Computer",
        "Plant 1", "Plant 4", "Plant 5", "Plant 10", "Books2", "window wall 1", "windows 1", "Cup", "Bottle",
        "Mouse", "Clock", "World map", "trash can", "File", "pencil", "paper2", "glasses", "boxes", "Cactus",
        "Basket", "portable", "bench", "door wall 1",
    };

    public static void Run()
    {
        foreach (var n in Names)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Modern Office/Prefabs/{n}.prefab");
            if (p == null) { Debug.Log($"PROBE {n}: MISSING"); continue; }
            var go = (GameObject)Object.Instantiate(p);
            go.transform.position = Vector3.zero;
            // 保留 prefab 根自带旋转（Blender 导出常带 270°X）
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { Debug.Log($"PROBE {n}: no renderers"); Object.DestroyImmediate(go); continue; }
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var root = p.transform;
            Debug.Log($"PROBE {n}: size={b.size.ToString("F3")} min={b.min.ToString("F3")} max={b.max.ToString("F3")} " +
                      $"rootRot={root.localEulerAngles.ToString("F0")} rootScale={root.localScale.ToString("F3")} renderers={rs.Length}");
            if (n == "Chair" || n == "Chair 2 (1)" || n == "Table 1" || n == "Table 2")
                Surfaces(n, go, b);
            Object.DestroyImmediate(go);
        }
        Debug.Log("PROBE DONE");
    }

    /// <summary>搭整个房间，在椅子座面附近自上而下射线，打印实际座面顶高。</summary>
    public static void SeatCheck()
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
        var b = WhaleFocus.SceneFactory.Build(new WhaleFocus.SceneFactory.Config
        {
            buildHud = false,
            store = new WhaleFocus.PomodoroStore(System.IO.Path.Combine(Layout.PreviewDir, "_state")),
        });
        foreach (var mf in b.chair.GetComponentsInChildren<MeshFilter>())
            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        Physics.SyncTransforms();
        var c = WhaleFocus.SceneFactory.ChairSpot;
        foreach (var d in new[] { Vector3.zero, new Vector3(0.08f, 0, 0), new Vector3(-0.08f, 0, 0), new Vector3(0, 0, 0.08f), new Vector3(0, 0, -0.08f) })
        {
            var o = c + d + Vector3.up * 0.75f;   // 低于扶手顶，避免打到扶手
            Debug.Log(Physics.Raycast(o, Vector3.down, out var h, 2f)
                ? $"PROBE SEAT at {(c + d).ToString("F2")} top={h.point.y:F3}" : $"PROBE SEAT at {(c + d).ToString("F2")} miss");
        }
        var closet = GameObject.Find("Closet 11");
        if (closet != null)
        {
            foreach (var mf in closet.GetComponentsInChildren<MeshFilter>())
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            var cp = closet.transform.position;
            var sb = new System.Text.StringBuilder("PROBE SHELVES");
            float last = -1f;
            for (float y = 0.02f; y < 2.6f; y += 0.01f)
                if (Physics.Raycast(new Vector3(cp.x + 0.05f, y, cp.z + 0.1f), Vector3.down, out var h, 0.012f) && h.point.y - last > 0.05f)
                { last = h.point.y; sb.Append($" {h.point.y:F2}"); }
            Debug.Log(sb.ToString());
            var cr = closet.GetComponentsInChildren<Renderer>()[0].bounds;
            Debug.Log($"PROBE CLOSET bounds min={cr.min.ToString("F2")} max={cr.max.ToString("F2")}");
        }
        var rs = b.chair.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); Debug.Log($"PROBE CHAIR bounds min={bb.min.ToString("F2")} max={bb.max.ToString("F2")}"); }
        Debug.Log("PROBE DONE");
    }

    /// <summary>俯视高度图：9x9 网格自上而下射线，打印每格命中高度（相对包围盒底）。行=+z→-z，列=-x→+x。</summary>
    public static void HeightMap()
    {
        foreach (var n in new[] { "Chair", "Chair 2 (1)", "Table 2", "Computer", "Lamp1", "Closet 11", "file cabinet" })
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Modern Office/Prefabs/{n}.prefab");
            var go = (GameObject)Object.Instantiate(p);
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            var sb = new System.Text.StringBuilder($"HMAP {n} size={b.size.ToString("F2")}\n");
            for (int iz = 8; iz >= 0; iz--)
            {
                for (int ix = 0; ix <= 8; ix++)
                {
                    var o = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (ix + 0.5f) / 9.5f), b.max.y + 1f, Mathf.Lerp(b.min.z, b.max.z, (iz + 0.5f) / 9.5f));
                    sb.Append(Physics.Raycast(o, Vector3.down, out var h, 10f) ? $"{h.point.y - b.min.y,5:F2} " : "  --  ");
                }
                sb.Append('\n');
            }
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go);
        }
        Debug.Log("PROBE DONE");
    }

    /// <summary>朝上三角面按高度直方图（相对包围盒底，2cm 一档），找座面/桌面高度。</summary>
    static void Surfaces(string n, GameObject go, Bounds b)
    {
        var hist = new System.Collections.Generic.SortedDictionary<int, float>();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var m = mf.sharedMesh; if (m == null || !m.isReadable) { Debug.Log($"PROBE   {n}: mesh unreadable"); continue; }
            var v = m.vertices; var t = m.triangles; var M = mf.transform.localToWorldMatrix;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = M.MultiplyPoint3x4(v[t[i]]), c = M.MultiplyPoint3x4(v[t[i + 1]]), d = M.MultiplyPoint3x4(v[t[i + 2]]);
                var cr = Vector3.Cross(c - a, d - a);
                float area = cr.magnitude * 0.5f; if (area < 1e-7f) continue;
                if (Mathf.Abs(cr.normalized.y) < 0.9f) continue;   // 网格有时翻面，取 |ny|
                int k = Mathf.RoundToInt(((a.y + c.y + d.y) / 3f - b.min.y) / 0.02f);
                hist[k] = (hist.TryGetValue(k, out var s) ? s : 0f) + area;
            }
        }
        foreach (var kv in hist)
            if (kv.Value > 0.004f) Debug.Log($"PROBE   {n} flat@{kv.Key * 0.02f:F2}m area={kv.Value:F3}");
    }
}
