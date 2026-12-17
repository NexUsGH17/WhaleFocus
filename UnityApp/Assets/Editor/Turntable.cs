using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 转台：同一机位下把角色转一圈，每 45° 出一张。
/// 用来一次性确定"面向相机"和"面向桌子"分别对应哪个 rotation。
/// batchmode: -executeMethod Turntable.Run
/// </summary>
public static class Turntable
{
    const string ModelPath = "Assets/Models/deepseek_clean.vrm";
    const int W = 400, H = 500;

    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) { Debug.LogError("no model"); return; }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.position = new Vector3(0f, 0f, 0f);

        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            var n = t.name.ToLowerInvariant();
            bool isUpper = (n.Contains("leftarm") || n.Contains("rightarm")) && !n.Contains("fore");
            if (!isUpper) continue;
            var delta = Quaternion.FromToRotation(t.up, (Vector3.down + Vector3.forward * 0.18f).normalized);
            t.rotation = delta * t.rotation;
        }

        var rs = inst.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float s = 1.7f / Mathf.Max(0.01f, b.size.y);
        inst.transform.localScale = new Vector3(s, s, s);

        var light = new GameObject("L").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.0f;
        light.transform.rotation = Quaternion.Euler(30f, 210f, 0f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 32f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.15f);

        // 相机放在 +X 一侧（她右边），朝 -X 看
        camGo.transform.position = new Vector3(3.2f, 1.05f, 0f);
        camGo.transform.LookAt(new Vector3(0f, 0.92f, 0f));

        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;

        for (int i = 0; i < 8; i++)
        {
            float yaw = i * 45f;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"D:/AI/DSHWS/WhaleFocus/docs/preview/turn_{yaw:000}.png", tex.EncodeToPNG());
            Debug.Log("TURN SAVED " + yaw);
        }
    }
}
