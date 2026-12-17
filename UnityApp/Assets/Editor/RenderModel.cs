using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 把导出的 FBX 放进一个空场景，自动取景渲染一张图。
/// batchmode: -executeMethod RenderModel.Run
/// </summary>
public static class RenderModel
{
    const string FbxPath = "Assets/Models/deepseek.fbx";
    const int W = 700, H = 1000;

    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (prefab == null)
        {
            Debug.LogError("FBX not found: " + FbxPath);
            return;
        }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

        var renderers = inst.GetComponentsInChildren<Renderer>();
        Debug.Log("RENDERERS: " + renderers.Length);

        if (renderers.Length == 0)
        {
            Debug.LogError("no renderers");
            return;
        }

        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        var center = bounds.center;
        var size = bounds.size;
        Debug.Log($"BOUNDS center={center} size={size}");

        // 灯光
        var lightGo = new GameObject("Key Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(35f, 200f, 0f);

        var fillGo = new GameObject("Fill Light");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.5f;
        fillGo.transform.rotation = Quaternion.Euler(10f, 20f, 0f);

        // 相机
        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);

        float halfFov = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float dist = (size.y / 0.88f) * 0.5f / Mathf.Tan(halfFov);
        var target = center + Vector3.up * (size.y * 0.02f);
        camGo.transform.position = target + new Vector3(0f, 0f, -dist);
        camGo.transform.LookAt(target);

        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        var outPath = "D:/AI/DSHWS/WhaleFocus/docs/preview/model_front.png";
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Debug.Log("MODEL RENDER SAVED: " + outPath);
    }
}
