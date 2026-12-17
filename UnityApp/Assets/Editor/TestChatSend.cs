using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WhaleFocus.Ai
{
    /// <summary>
    /// WO-055：GUI 发送链路端到端（用 SceneFactory 搭出的真实场景，不是孤立面板）。
    /// 输入 → 回车(onEndEdit) → 用户气泡 + OnSend → AiService → provider → 回复气泡；
    /// 失败路径必须出错误气泡；输入框/发送按钮在真实 HUD 里不被遮挡。
    /// batchmode: -executeMethod WhaleFocus.Ai.TestChatSend.Run
    /// </summary>
    public static class TestChatSend
    {
        static int pass, fail;

        static void Check(string name, bool ok, string extra = "")
        {
            if (ok) { pass++; Debug.Log("PASS " + name); }
            else { fail++; Debug.LogError("FAIL " + name + (string.IsNullOrEmpty(extra) ? "" : " | " + extra)); }
        }

        class FakeTransport : IChatTransport
        {
            readonly string[] chunks; readonly string error;
            public int posts;
            public FakeTransport(string[] chunks, string error = null) { this.chunks = chunks; this.error = error; }
            public IEnumerator Post(string url, string jsonBody, Dictionary<string, string> headers,
                Action<string> onChunk, Action<string> onError, Action onDone)
            {
                posts++;
                foreach (var c in chunks) { onChunk(c); yield return null; }
                if (error != null) onError(error); else onDone();
            }
        }

        static string Delta(string s) { return "data: {\"choices\":[{\"delta\":{\"content\":\"" + s + "\"}}]}\n\n"; }

        static void Pump(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var cur = stack.Peek();
                if (!cur.MoveNext()) { stack.Pop(); continue; }
                if (cur.Current is IEnumerator child) stack.Push(child);
            }
        }

        public static void Run()
        {
            pass = fail = 0;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var dir = Path.Combine(Path.GetTempPath(), "wf_test_chatsend");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var b = SceneFactory.Build(new SceneFactory.Config
            {
                characterPrefab = null, buildRoom = false, width = 1600, height = 900,
                store = new PomodoroStore(dir),
            });
            var panel = b.chat;
            var svc = b.ai;

            // ---- 接线 ----
            Check("wiring-panel", svc != null && svc.panel == panel && panel != null);
            Check("wiring-provider-loaded", svc.provider != null && svc.config != null && !string.IsNullOrEmpty(svc.config.baseUrl),
                  svc.provider == null ? "provider null" : svc.config.baseUrl);
            Check("wiring-transport", svc.transport is UnityChatTransport);

            svc.ApplyProvider(ProviderRegistry.Find("deepseek"), "k");
            var fake = new FakeTransport(new[] { Delta("你"), Delta("好"), "data: [DONE]\n\n" });
            svc.transport = fake;
            svc.runner = Pump;
            int onSend = 0; panel.OnSend += _ => onSend++;
            int failed = 0; svc.Failed += _ => failed++;

            // ---- 回车路径（专注态，验证气泡不被藏掉）----
            b.app.Core.StartFocus();
            panel.InputText = "在吗";
            panel.SimulateEnterForTest();
            Check("enter-user-bubble", panel.LastUserText == "在吗", panel.LastUserText);
            Check("enter-onsend", onSend == 1, onSend.ToString());
            Check("enter-clears-input", panel.InputText == "", panel.InputText);
            Check("enter-reaches-transport", fake.posts == 1, fake.posts.ToString());
            Check("reply-rendered", panel.LastAssistantText == "你好", panel.LastAssistantText);
            Check("reply-session", svc.session.History.Count == 2, svc.session.History.Count.ToString());
            panel.ApplyState();
            Check("reply-visible-in-focus", panel.IsBubbleVisibleForTest);
            b.app.Core.Reset();

            // ---- 点别处失焦（onEndEdit 无回车）不发送 ----
            panel.InputText = "还没打完";
            var field = panel.InputRectForTest.GetComponent<InputField>();
            field.onEndEdit.Invoke(field.text);
            Check("blur-no-send", onSend == 1 && panel.InputText == "还没打完", onSend + "/" + panel.InputText);

            // ---- 发送按钮 onClick ----
            panel.SendButtonForTest.onClick.Invoke();
            Check("button-sends", onSend == 2 && panel.LastUserText == "还没打完" && panel.LastAssistantText == "你好",
                  onSend + "/" + panel.LastAssistantText);

            // ---- 失败路径：都必须有可见错误气泡 ----
            int count = panel.MessageCount;
            svc.transport = new FakeTransport(new string[0], "HTTP 401: bad key");
            panel.InputText = "再试"; panel.SimulateEnterForTest();
            Check("error-bubble", panel.LastAssistantText.Contains("401") && failed == 1, panel.LastAssistantText);
            Check("error-no-dangling-dots", panel.MessageCount == count + 2, (panel.MessageCount - count).ToString());

            svc.transport = new FakeTransport(new[] { "data: [DONE]\n\n" });
            panel.InputText = "空回复"; panel.SimulateEnterForTest();
            Check("empty-reply-error", panel.LastAssistantText.Contains("没有回复") && failed == 2, panel.LastAssistantText);

            svc.ApplyProvider(ProviderRegistry.Find("deepseek"), "");
            svc.transport = fake; svc.runner = Pump;
            panel.InputText = "没 key"; panel.SimulateEnterForTest();
            Check("no-key-error", panel.LastAssistantText.Contains("API Key") && failed == 3, panel.LastAssistantText);

            // ---- 真实 HUD 里输入框/发送按钮是最上层的射线目标 ----
            Canvas.ForceUpdateCanvases();
            var raycaster = b.canvas.GetComponent<GraphicRaycaster>();
            var es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            Check("eventsystem", es != null && es.GetComponent<StandaloneInputModule>() != null);
            Check("raycast-field", TopHit(raycaster, es, b.canvas, panel.InputRectForTest) == panel.InputRectForTest.gameObject,
                  Name(TopHit(raycaster, es, b.canvas, panel.InputRectForTest)));
            var sendRt = (RectTransform)panel.SendButtonForTest.transform;
            var sendHit = TopHit(raycaster, es, b.canvas, sendRt);
            Check("raycast-send", sendHit != null && ExecuteEvents.GetEventHandler<IPointerClickHandler>(sendHit) == sendRt.gameObject,
                  Name(sendHit));

            Debug.Log($"CHATSEND TEST pass={pass} fail={fail}");
            UnityEngine.Object.DestroyImmediate(b.root);
            if (fail > 0) throw new Exception("ChatSend 测试失败 " + fail);
        }

        static string Name(GameObject g) { return g == null ? "null" : g.name + "<" + (g.transform.parent ? g.transform.parent.name : "") ; }

        /// <summary>
        /// 与 GraphicRaycaster 同规则找最上层命中：batchmode 不渲染，Graphic.depth 恒为 -1，
        /// 内置射线器会全部跳过，所以按绘制顺序（层级深度优先，后画在上）+ Graphic.Raycast（含 CanvasGroup 过滤）自己判。
        /// </summary>
        static GameObject TopHit(GraphicRaycaster rc, EventSystem es, Canvas canvas, RectTransform rt)
        {
            var cam = canvas.worldCamera;
            var screen = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
            GameObject top = null; int n = 0;
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.raycastTarget || !g.isActiveAndEnabled) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, screen, cam)) continue;
                if (!g.Raycast(screen, cam)) continue;
                n++; top = g.gameObject;
            }
            Debug.Log($"CHATSEND raycast {rt.name} screen={screen} hits={n} top={Name(top)}");
            return top;
        }
    }
}
