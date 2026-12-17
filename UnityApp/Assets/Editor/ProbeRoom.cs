using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>把导入的房间 FBX 单独摆出来渲一张，判断尺度和材质。batchmode: -executeMethod ProbeRoom.Run</summary>
public static class ProbeRoom
{
    const string Fbx = "Assets/StudyRoom/StudyRoom.fbx";

    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        if (prefab == null) { Debug.LogError("PROBE FAIL: 没有 " + Fbx); return; }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.4f);

        var inst = (GameObject)Object.Instantiate(prefab);
        var rs = inst.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Debug.LogError("PROBE FAIL: 没有 renderer"); return; }
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        Debug.Log($"PROBE size={b.size} center={b.center} renderers={rs.Length}");

        var light = new GameObject("L").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.65f;
        light.transform.rotation = Quaternion.Euler(40f, 150f, 0f);

        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Point;
        fill.range = 12f;
        fill.intensity = 1.6f;
        fill.color = new Color(1f, 0.92f, 0.80f);
        fill.transform.position = new Vector3(b.center.x, b.min.y + 3.2f, b.center.z);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
        cam.fieldOfView = 60f;
        camGo.transform.position = new Vector3(b.min.x + 1.2f, b.min.y + 1.65f, b.min.z + 1.2f);
        camGo.transform.LookAt(new Vector3(b.max.x - 1.5f, b.min.y + 1.1f, b.max.z - 1.5f));

        Directory.CreateDirectory("D:/AI/DSHWS/WhaleFocus/docs/preview");
        ShotUtil.Render(cam, 1000, 750, "D:/AI/DSHWS/WhaleFocus/docs/preview/room_import_test.png");
    }
}
