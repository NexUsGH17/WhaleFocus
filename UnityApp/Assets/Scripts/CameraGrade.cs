using UnityEngine;
using UnityEngine.Rendering;

namespace WhaleFocus
{
    /// <summary>
    /// WO-021 全屏调色（内置管线）。CommandBuffer 插在 BeforeForwardAlpha：
    /// 只给不透明场景调色，Screen Space - Camera 的 HUD 走透明队列、在其后绘制，不会被抹灰。
    /// 着色器由 Shader.Find 找；打包时 BuildPlayer 用 KeepUiGrade.mat 把它留进包。
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public class CameraGrade : MonoBehaviour
    {
        public const float NightExposure = 1.31f;
        public const float DayExposure = 0.82f;
        public float exposure = NightExposure;
        public float contrast = 1.32f;
        public float saturation = 1.23f;
        public float bloomThreshold = 0.82f;
        public float bloomStrength = 0.37f;
        public float vignette = 0.24f;
        public float lift = 0.004f;
        Mesh coneMesh;
        Color[] coneRest, coneColors;
        Vector3[] coneVertices, coneNormals;

        void OnPreCull()
        {
            if (transform.parent == null) return;
            if (coneMesh == null)
            {
                var cone = transform.parent.Find("LampAirCone");
                if (cone != null)
                {
                    coneMesh = cone.GetComponent<MeshFilter>().sharedMesh;
                    coneRest = coneMesh.colors;
                    coneColors = (Color[])coneRest.Clone();
                    coneVertices = coneMesh.vertices;
                    coneNormals = coneMesh.normals;
                }
            }
            if (coneMesh != null)
            {
                for (int i = 0; i < coneColors.Length; i++)
                {
                    float facing = Mathf.Abs(Vector3.Dot(coneNormals[i],
                        (transform.position - coneVertices[i]).normalized));
                    coneColors[i] = coneRest[i];
                    coneColors[i].a *= Mathf.SmoothStep(0, 1, facing) * 0.65f;
                }
                coneMesh.colors = coneColors;
            }
        }

        Camera cam;
        CommandBuffer cb;
        Material mat;

        public static CameraGrade Attach(Camera c)
        {
            var g = c.GetComponent<CameraGrade>();
            if (g == null) g = c.gameObject.AddComponent<CameraGrade>();
            g.Install();   // batchmode 下 OnEnable 不一定走，显式装一次
            return g;
        }

        void OnEnable() { Install(); }
        void OnDisable() { Uninstall(); }

        public void Install()
        {
            if (cb != null) { Apply(); return; }
            var sh = Shader.Find("WhaleFocus/UiGrade");
            if (sh == null || !sh.isSupported) { Debug.LogWarning("GRADE: 没找到 WhaleFocus/UiGrade，跳过后期"); return; }
            cam = GetComponent<Camera>();
            mat = new Material(sh) { hideFlags = HideFlags.DontSave };
            Apply();

            cb = new CommandBuffer { name = "WhaleFocus Grade" };
            int tmp = Shader.PropertyToID("_WfGradeTmp");
            int bright = Shader.PropertyToID("_WfBloomTex");
            cb.GetTemporaryRT(tmp, -1, -1, 0, FilterMode.Bilinear, RenderTextureFormat.DefaultHDR);
            cb.GetTemporaryRT(bright, -1, -1, 0, FilterMode.Bilinear, RenderTextureFormat.DefaultHDR);
            cb.Blit(BuiltinRenderTextureType.CameraTarget, tmp);
            // Two processing blits, scheduled before transparent HUD rendering:
            // extract into a real texture, then four-tap blur + composite.
            cb.Blit(tmp, bright, mat, 0);
            cb.SetGlobalTexture("_WfBloomTex", bright);
            cb.Blit(tmp, BuiltinRenderTextureType.CameraTarget, mat, 1);
            cb.ReleaseTemporaryRT(bright);
            cb.ReleaseTemporaryRT(tmp);
            cam.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, cb);
        }

        void Uninstall()
        {
            if (cb != null && cam != null) cam.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, cb);
            if (cb != null) cb.Release();
            cb = null;
            if (mat != null) { if (Application.isPlaying) Destroy(mat); else DestroyImmediate(mat); }
            mat = null;
        }

        /// <summary>Daylight uses less exposure; zero-sun night retains the original grade exactly.</summary>
        public void ApplyTimeOfDay(TimeOfDay.Profile profile)
        {
            float daylight = Mathf.Clamp01(profile.sunIntensity / 0.9f);
            exposure = Mathf.Lerp(NightExposure, DayExposure, daylight);
            Apply();
        }

        /// <summary>改完公开参数后调一次（夜景会改）。</summary>
        public void Apply()
        {
            if (mat == null) return;
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_BloomThreshold", bloomThreshold);
            mat.SetFloat("_BloomStrength", bloomStrength);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Lift", lift);
        }
    }
}
