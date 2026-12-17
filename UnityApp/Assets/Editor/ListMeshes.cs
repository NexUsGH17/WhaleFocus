using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>列出某个模型文件里所有网格的尺寸（找键盘用）。-executeMethod ListMeshes.Run</summary>
public static class ListMeshes
{
    const string Path = "Assets/Models/StreamerAlt2/room2.fbx";

    public static void Run()
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<GameObject>();
        var sb = new StringBuilder();
        int n = 0;
        foreach (var o in objs)
        {
            var r = o.GetComponent<Renderer>();
            if (r == null) continue;
            var b = r.bounds;
            // 键盘特征：宽 0.3-0.7，厚 < 0.08，深 0.1-0.35
            bool like = b.size.x > 0.25f && b.size.x < 0.8f && b.size.y < 0.1f && b.size.z > 0.08f && b.size.z < 0.4f;
            if (!like) continue;
            sb.AppendLine($"KB? {o.name} size={b.size.x:F3}x{b.size.y:F3}x{b.size.z:F3} center={b.center.x:F2},{b.center.y:F2},{b.center.z:F2}");
            n++;
        }
        Debug.Log($"MESHSCAN keyboard-like={n}\n{sb}");
        Debug.Log($"MESHSCAN total renderers={objs.Count(o => o.GetComponent<Renderer>() != null)}");
    }
}
