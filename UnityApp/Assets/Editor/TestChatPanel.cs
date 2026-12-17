using System;
using UnityEditor;
using UnityEngine;
using WhaleFocus.Ai;

/// <summary>ChatPanel v2 验收（输入栏 + 气泡）。batchmode: -executeMethod WhaleFocus.Ai.TestChatPanel.Run</summary>
namespace WhaleFocus.Ai
{
    public static class TestChatPanel
    {
        static int pass, fail;

        static void Check(string name, bool ok, string extra = "")
        {
            if (ok) { pass++; Debug.Log("PASS " + name); }
            else { fail++; Debug.LogError("FAIL " + name + (string.IsNullOrEmpty(extra) ? "" : " | " + extra)); }
        }

        public static void Run()
        {
            pass = fail = 0;

            var canvasGo = new GameObject("Canvas", typeof(Canvas));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var p = ChatPanel.Create(canvasGo.transform);

            Check("create-empty", p.MessageCount == 0 && p.Root != null &&
                  Mathf.Approximately(p.Root.sizeDelta.x, 360f) && Mathf.Approximately(p.Root.sizeDelta.y, 254f),
                  p.Root == null ? "root null" : p.Root.sizeDelta.ToString());

            Check("anchored-bottom-right", p.Root.anchorMin == new Vector2(1f, 0f) &&
                  Mathf.Approximately(p.Root.anchoredPosition.x, -28f) &&
                  Mathf.Approximately(p.Root.anchoredPosition.y, 212f),
                  p.Root.anchoredPosition.ToString());

            var actor=new GameObject("CastTest");
            var bone=new GameObject("mixamorig:Head").transform;
            bone.SetParent(actor.transform);
            Check("procedural-head-without-animator",SpeechBubble.HeadOf(actor.transform)==bone);
            p.FollowActor(actor.transform);
            p.AppendUser("在吗");
            Check("append-user", p.MessageCount == 1, p.MessageCount.ToString());

            p.BeginAssistant();
            p.AppendDelta("你");
            var replacement=new GameObject("CastReplacement");
            var next=new GameObject("mixamorig:Head").transform;
            next.SetParent(replacement.transform);
            p.FollowActor(replacement.transform);
            UnityEngine.Object.DestroyImmediate(actor);
            p.AppendDelta("好");
            Check("replacement-head",SpeechBubble.HeadOf(replacement.transform)==next);
            UnityEngine.Object.DestroyImmediate(replacement);
            p.EndAssistant();
            Check("user-and-stream", p.MessageCount == 2 && p.LastAssistantText == "你好",
                  p.MessageCount + "/" + p.LastAssistantText);

            p.Clear();
            p.AppendUser("皇马的比赛");
            p.BeginAssistant();
            var user=(RectTransform)p.Root.Find("Messages/User");
            var reply=(RectTransform)p.Root.Find("Messages/Assistant");
            for(int i=0;i<5;i++){
                p.AppendDelta("我帮你看看，你想知道比分、赛程还是球队状态？");
                Check("stream-spacing-"+i,user.anchoredPosition.y>=reply.sizeDelta.y+9f);
            }
            p.EndAssistant();
            Check("final-spacing",reply.sizeDelta.y>60 && user.anchoredPosition.y>=reply.sizeDelta.y+9f);
            p.Clear();
            p.AppendDelta("直接说");
            Check("implicit-begin", p.MessageCount == 1 && p.LastAssistantText == "直接说");

            p.EndAssistant();
            p.AppendDelta("第二段");
            Check("delta-after-end", p.MessageCount == 2 && p.LastAssistantText == "第二段",
                  p.MessageCount + "/" + p.LastAssistantText);

            bool retried = false;
            p.OnRetry += () => retried = true;
            int before = p.MessageCount;
            p.ShowError("失败");
            Check("error-row", p.MessageCount == before + 1, (p.MessageCount - before).ToString());
            p.TriggerRetryForTest();
            Check("retry", retried);

            p.Clear();
            for (int i = 0; i < 35; i++) p.AppendUser("m" + i);
            Check("message-limit", p.MessageCount == 30, p.MessageCount.ToString());

            p.Clear();
            Check("clear", p.MessageCount == 0, p.MessageCount.ToString());

            p.InputText = "你好呀";
            Check("input-roundtrip", p.InputText == "你好呀", p.InputText);

            string sent = null;
            p.OnSend += t => sent = t;
            p.TriggerSendForTest();
            Check("send-event", sent == "你好呀" && string.IsNullOrEmpty(p.InputText), sent ?? "null");

            Debug.Log($"PANEL TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("ChatPanel 测试失败");

            UnityEngine.Object.DestroyImmediate(canvasGo);
        }
    }
}
