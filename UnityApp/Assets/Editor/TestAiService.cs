using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using WhaleFocus.Ai;

/// <summary>
/// 接线层验收：面板 → AiService → OpenAiCompatProvider → 假 transport。
/// batchmode: -executeMethod WhaleFocus.Ai.TestAiService.Run
/// </summary>
namespace WhaleFocus.Ai
{
    public static class TestAiService
    {
        static int pass, fail;

        static void Check(string name, bool ok, string extra = "")
        {
            if (ok) { pass++; Debug.Log("PASS " + name); }
            else { fail++; Debug.LogError("FAIL " + name + (string.IsNullOrEmpty(extra) ? "" : " | " + extra)); }
        }

        class FakeTransport : IChatTransport
        {
            readonly string[] chunks;
            readonly string error;
            public int reads;

            public FakeTransport(string[] chunks, string error = null) { this.chunks = chunks; this.error = error; }

            public IEnumerator Post(string url, string jsonBody, Dictionary<string, string> headers,
                Action<string> onChunk, Action<string> onError, Action onDone)
            {
                foreach (var c in chunks) { reads++; onChunk(c); yield return null; }
                if (error != null) onError(error); else onDone();
            }
        }

        static string Delta(string s) { return "data: {\"choices\":[{\"delta\":{\"content\":\"" + s + "\"}}]}\n\n"; }

        /// <summary>编辑器里手动泵协程：Unity 会自动展开嵌套 IEnumerator，MoveNext 不会。</summary>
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

            var canvasGo = new GameObject("Canvas", typeof(Canvas));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var panel = ChatPanel.Create(canvas.transform);

            var session = new ChatSession("你是测试用鲸鱼娘");
            var config = new ChatConfig { baseUrl = "https://x.invalid", apiKey = "k", model = "m" };
            var provider = new OpenAiCompatProvider();

            var svcGo = new GameObject("AiService");
            var svc = svcGo.AddComponent<AiService>();
            svc.panel = panel;
            svc.session = session;
            svc.config = config;
            svc.provider = provider;
            svc.transport = new FakeTransport(new[] { Delta("你"), Delta("好"), "data: [DONE]\n\n" });

            int failedCalls = 0;
            svc.Failed += _ => failedCalls++;

            // 1) 成功流
            Pump(svc.RunForTest("在吗", true));
            Check("流式结果进面板", panel.LastAssistantText == "你好", panel.LastAssistantText);
            Check("会话记了两条", session.History.Count == 2, session.History.Count.ToString());
            Check("结束后不忙", !svc.Busy);

            // 2) 错误流
            session.Clear();
            svc.transport = new FakeTransport(new string[0], "HTTP 401: bad key");
            Pump(svc.RunForTest("再试", true));
            Check("错误回调一次", failedCalls == 1, failedCalls.ToString());
            Check("错误后只留用户消息", session.History.Count == 1, session.History.Count.ToString());

            // 3) 面板发送事件
            string sent = null;
            panel.OnSend += t => sent = t;
            panel.InputText = "你好呀";
            panel.TriggerSendForTest();
            Check("发送事件带文本", sent == "你好呀", sent ?? "null");
            Check("发送后清空输入", string.IsNullOrEmpty(panel.InputText), panel.InputText);

            // 4) 重试入口
            bool retried = false;
            panel.OnRetry += () => retried = true;
            panel.ShowError("失败");
            panel.TriggerRetryForTest();
            Check("重试按钮触 OnRetry", retried);

            Debug.Log($"SVC TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("AI 接线测试失败");

            UnityEngine.Object.DestroyImmediate(canvasGo);
            UnityEngine.Object.DestroyImmediate(svcGo);
        }
    }
}
