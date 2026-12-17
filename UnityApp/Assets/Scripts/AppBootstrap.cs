using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WhaleFocus
{
    /// <summary>
    /// 场景里唯一需要手动放的东西：挂上这个，Play 就是完整应用。
    /// 房间、角色、HUD 都由 SceneFactory 在 Awake 里生成，不依赖场景里序列化的材质/贴图引用。
    /// 打包后用 -wfSmoke 启动可做无人自检（日志里搜 [WF]）。
    /// </summary>
    public class AppBootstrap : MonoBehaviour
    {
        [HideInInspector]
        public GameObject characterPrefab;

        SceneFactory.Built built;

        public static bool HasArg(string arg)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], arg, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        void Awake()
        {
            Application.targetFrameRate = Application.isBatchMode || Application.isEditor ? 60 : -1;

            built = SceneFactory.Build(new SceneFactory.Config
            {
                // A smoke run advances a fake clock. Never restore or overwrite a real focus session.
                store = HasArg("-wfSmoke") ? new PomodoroStore(System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(), "WhaleFocus-Smoke")) : null,

                width = 1600,
                height = 900,
            });

            // WO-040：UI 主题跟随存档里的 provider
            if (built != null && built.app != null) UiTheme.ApplySaved(built.app.store);

            // 桌面常驻：置顶 + 记住位置（编辑器/batchmode 自动跳过）
            gameObject.AddComponent<WindowChrome>().sceneCamera = built.camera;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            gameObject.AddComponent<TrayIcon>().app = built != null ? built.app : null;
#endif
        }

        void Start()
        {
            var renderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length;
            var core = built != null && built.app != null ? built.app.Core : null;
            Debug.Log($"[WF] 启动 scene={SceneManager.GetActiveScene().name} renderers={renderers} " +
                      $"core={(core != null ? core.ClockText() : "null")} " +
                      $"hud={(built != null && built.hud != null ? built.hud.timerText.text : "null")} ");

            if (HasArg("-wfSmoke") && core != null)
            {
                double fake = 0;
                core.Clock = () => fake;
                core.StartFocus();
                fake = 6 * 60 + 18;                 // 已跑 6:18 → 显示 18:42
                built.hud.Refresh(true);
                Debug.Log($"[WF] SMOKE phase={core.phase} clock={core.ClockText()} " +
                          $"hud={built.hud.timerText.text} btn={built.hud.primaryLabel.text} " +
                          $"yaw={built.character.transform.eulerAngles.y:F1}");
                Invoke(nameof(SmokeQuit), HasArg("-wfWindowCheck") ? 60f : 2f);
            }

            if (Debug.isDebugBuild && HasArg("-wfChat"))
            {
                var text = ArgValue("-wfChat") ?? "只回答两个字：在线";
                StartCoroutine(ChatProbe(text));
            }
        }

        string ArgValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        System.Collections.IEnumerator ChatProbe(string text)
        {
            Debug.Log("[WF] CHAT probe started");
            built.ai.Send(text);
            float t = 0f;
            while (built.ai.Busy && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
            Debug.Log($"[WF] CHAT busy={built.ai.Busy} received={!string.IsNullOrEmpty(built.chat.LastAssistantText)}");
            Invoke(nameof(SmokeQuit), 0.5f);
        }

        void SmokeQuit()
        {
            Debug.Log("[WF] SMOKE QUIT");
            Application.Quit();
        }
    }
}
