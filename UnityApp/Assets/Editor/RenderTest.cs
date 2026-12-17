using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 最小渲染验证：确认 MToon 着色器在 Unity 6.6 上能编译、能出图。
/// 用 batchmode 跑：-executeMethod RenderTest.Run
/// </summary>
public static class RenderTest
{
    public static void Run()
    {
        var shader = Shader.Find("VRM/MToon");
        Debug.Log("MToon shader found: " + (shader != null));
        if (shader != null)
        {
            Debug.Log("MToon shader supported: " + shader.isSupported);
        }

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.position = Vector3.zero;
        if (shader != null)
        {
            var mat = new Material(shader);
            mat.color = new Color(0.45f, 0.62f, 0.95f);
            sphere.GetComponent<Renderer>().sharedMaterial = mat;
        }

        var camGo = new GameObject("Camera");
        var cam = camGo.AddComponent<Camera>();
        camGo.transform.position = new Vector3(0f, 0f, -3f);
        camGo.transform.LookAt(Vector3.zero);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f);

        const int W = 640, H = 480;
        var rt = new RenderTexture(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        var outPath = "D:/AI/DSHWS/WhaleFocus/docs/preview/mtoon_test.png";
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Debug.Log("RENDER SAVED: " + outPath);
    }
}
