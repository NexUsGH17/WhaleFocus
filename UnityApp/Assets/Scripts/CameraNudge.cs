using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// Runtime camera tuner. Arrows pan, Q/E down/up, Z/X pitch, C/V yaw, -/= fov.
    /// Roll is always 0 (yaw/pitch only). Logs the current values every 2s; F8 persists to PlayerPrefs.
    /// </summary>
    public class CameraNudge : MonoBehaviour
    {
        const string KPos = "cam.pos", KEul = "cam.eul", KFov = "cam.fov";

        Camera cam;
        float speed = 0.6f;
        float logTimer;
        float pitch, yaw;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // 默认关闭；要现场调机位时设 WF_TUNE_CAM=1 再启动
            if (System.Environment.GetEnvironmentVariable("WF_TUNE_CAM") != "1") return;
            var go = new GameObject("CameraNudge");
            DontDestroyOnLoad(go);
            go.AddComponent<CameraNudge>();
        }

        void Start()
        {
            cam = Camera.main;
            if (cam == null)
            {
                foreach (var c in FindObjectsOfType<Camera>()) { cam = c; break; }
            }
            if (cam == null) { enabled = false; return; }

            if (PlayerPrefs.HasKey(KPos))
            {
                var p = PlayerPrefs.GetString(KPos).Split(',');
                if (p.Length == 3) cam.transform.position = new Vector3(float.Parse(p[0]), float.Parse(p[1]), float.Parse(p[2]));
                var e = PlayerPrefs.GetString(KEul).Split(',');
                if (e.Length == 3) cam.transform.rotation = Quaternion.Euler(float.Parse(e[0]), float.Parse(e[1]), float.Parse(e[2]));
                cam.fieldOfView = PlayerPrefs.GetFloat(KFov, cam.fieldOfView);
            }

            var cur = cam.transform.eulerAngles;
            pitch = cur.x > 180f ? cur.x - 360f : cur.x;
            yaw = cur.y;
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        void Update()
        {
            if (cam == null) return;

            float s = speed * (Input.GetKey(KeyCode.LeftShift) ? 2.5f : 1f) * Time.unscaledDeltaTime * 10f;
            var t = cam.transform;

            if (Input.GetKey(KeyCode.LeftArrow)) t.position += t.right * -s;
            if (Input.GetKey(KeyCode.RightArrow)) t.position += t.right * s;
            if (Input.GetKey(KeyCode.UpArrow)) t.position += t.forward * s;
            if (Input.GetKey(KeyCode.DownArrow)) t.position += t.forward * -s;
            if (Input.GetKey(KeyCode.Q)) t.position += Vector3.up * -s;
            if (Input.GetKey(KeyCode.E)) t.position += Vector3.up * s;

            if (Input.GetKey(KeyCode.Z)) pitch = Mathf.Clamp(pitch - s * 60f, -80f, 80f);
            if (Input.GetKey(KeyCode.X)) pitch = Mathf.Clamp(pitch + s * 60f, -80f, 80f);
            if (Input.GetKey(KeyCode.C)) yaw -= s * 60f;
            if (Input.GetKey(KeyCode.V)) yaw += s * 60f;

            if (Input.GetKey(KeyCode.Minus)) cam.fieldOfView = Mathf.Clamp(cam.fieldOfView - s * 40f, 15f, 80f);
            if (Input.GetKey(KeyCode.Equals)) cam.fieldOfView = Mathf.Clamp(cam.fieldOfView + s * 40f, 15f, 80f);

            t.rotation = Quaternion.Euler(pitch, yaw, 0f);

            logTimer += Time.unscaledDeltaTime;
            if (logTimer > 2f)
            {
                logTimer = 0f;
                var pp = t.position;
                Debug.Log($"[WF] CAM pos=({pp.x:F3},{pp.y:F3},{pp.z:F3}) euler=({pitch:F1},{yaw:F1},0.0) fov={cam.fieldOfView:F1}");
            }

            if (Input.GetKeyDown(KeyCode.F8))
            {
                var pp = t.position;
                PlayerPrefs.SetString(KPos, $"{pp.x:F3},{pp.y:F3},{pp.z:F3}");
                PlayerPrefs.SetString(KEul, $"{pitch:F1},{yaw:F1},0.0");
                PlayerPrefs.SetFloat(KFov, cam.fieldOfView);
                PlayerPrefs.Save();
                Debug.Log($"[WF] CAM SAVED pos=({pp.x:F3},{pp.y:F3},{pp.z:F3}) euler=({pitch:F1},{yaw:F1},0.0) fov={cam.fieldOfView:F1}");
            }
        }
    }
}
