using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 试四种手臂旋转组合，各出一张图，用来挑最自然的那组。
/// batchmode: -executeMethod ArmTest.Run
/// </summary>
public static class ArmTest
{
    const string ModelPath = "Assets/Models/deepseek_clean.vrm";
    const int W = 500, H = 700;

    struct Combo { public int axis; public float a, b; public string tag; }

    public static void Run()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null) { Debug.LogError("model missing"); return; }

        var combos = new[]
        {
            new Combo { axis = 2, a = -60f, b =  60f, tag = "Z_L-60_R+60" },
            new Combo { axis = 2, a =  60f, b = -60f, tag = "Z_L+60_R-60" },
            new Combo { axis = 1, a =  60f, b = -60f, tag = "Y_L+60_R-60" },
            new Combo { axis = 0, a =  60f, b = -60f, tag = "X_L+60_R-60" },
        };

        foreach (var c in combos)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var inst = (GameObject)Object.Instantiate(prefab);
            inst.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

            foreach (var t in inst.GetComponentsInChildren<Transform>())
            {
                var n = t.name.ToLowerInvariant();
                if (n.Contains("leftarm") && !n.Contains("fore"))
                {
                    var e = t.localEulerAngles; e[c.axis] += c.a; t.localEulerAngles = e;
                }
                else if (n.Contains("rightarm") && !n.Contains("fore"))
                {
                    var e = t.localEulerAngles; e[c.axis] += c.b; t.localEulerAngles = e;
                }
            }

            var rs = inst.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float s = 1.62f / Mathf.Max(0.01f, b.size.y);
            inst.transform.localScale = new Vector3(s, s, s);

            var light = new GameObject("L").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.9f;
            light.transform.rotation = Quaternion.Euler(30f, 200f, 0f);

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            camGo.transform.position = new Vector3(0f, 1.15f, -3.2f);
            camGo.transform.LookAt(new Vector3(0f, 0.9f, 0f));

            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"D:/AI/DSHWS/WhaleFocus/docs/preview/arm_{c.tag}.png", tex.EncodeToPNG());
            Debug.Log("ARM TEST SAVED: " + c.tag);
        }
    }
}
