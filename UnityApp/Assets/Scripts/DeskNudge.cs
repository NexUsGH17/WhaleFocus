using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// Runtime Z tuner for the whole desk group (desk + monitors + keyboard + mouse + props).
    /// [ and ] move it along Z; values are logged every 2s and persisted on F8.
    /// Gated by WF_TUNE_DESK=1 so it never runs in a normal build.
    /// </summary>
    public class DeskNudge : MonoBehaviour
    {
        const string KZ = "desk.dz";
        Transform desk;
        float baseZ;
        float logTimer;
        float speed = 0.3f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (System.Environment.GetEnvironmentVariable("WF_TUNE_DESK") != "1") return;
            var go = new GameObject("DeskNudge");
            DontDestroyOnLoad(go);
            go.AddComponent<DeskNudge>();
        }

        void Start()
        {
            foreach (var t in FindObjectsOfType<Transform>())
            {
                if (t.name == "OriginalDesk") { desk = t; break; }
            }
            if (desk == null) { enabled = false; Debug.Log("[WF] DESK NUDGE: OriginalDesk not found"); return; }
            baseZ = desk.position.z;
            Debug.Log($"[WF] DESK NUDGE baseZ={baseZ:F3}");
        }

        void Update()
        {
            if (desk == null) return;
            float s = speed * (Input.GetKey(KeyCode.LeftShift) ? 3f : 1f) * Time.unscaledDeltaTime * 10f;
            if (Input.GetKey(KeyCode.LeftBracket)) desk.position += Vector3.back * s;
            if (Input.GetKey(KeyCode.RightBracket)) desk.position += Vector3.forward * s;

            logTimer += Time.unscaledDeltaTime;
            if (logTimer > 2f)
            {
                logTimer = 0f;
                float dz = desk.position.z - baseZ;
                Debug.Log($"[WF] DESK dz={dz:F3} deskZ={desk.position.z:F3}");
            }
            if (Input.GetKeyDown(KeyCode.F8))
            {
                float dz = desk.position.z - baseZ;
                PlayerPrefs.SetFloat(KZ, dz);
                PlayerPrefs.Save();
                Debug.Log($"[WF] DESK SAVED dz={dz:F3}");
            }
        }

        
    }
}

