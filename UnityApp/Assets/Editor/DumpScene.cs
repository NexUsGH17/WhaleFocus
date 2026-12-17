using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>把生成的场景里所有物体名字+世界坐标+包围盒打出来，便于精确摆位。batchmode: -executeMethod DumpScene.Run</summary>
public static class DumpScene
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("AppBootstrap");
        go.AddComponent<WhaleFocus.AppBootstrap>();

        var sb = new StringBuilder();
        sb.AppendLine("DUMP " + "name | pos | size");
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            if (b.size.x < 0.15f && b.size.y < 0.15f && b.size.z < 0.15f) continue;
            sb.AppendLine($"{t.name} | {b.center.x:F2},{b.center.y:F2},{b.center.z:F2} | {b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2}");
        }
        Debug.Log(sb.ToString());
        Debug.Log("DUMP DONE count=" + Object.FindObjectsOfType<Transform>().Count(x => x.GetComponentInChildren<Renderer>() != null));
    }
}
