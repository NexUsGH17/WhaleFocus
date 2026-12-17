using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using WhaleFocus.Ai;

public static class TestAiProvider
{
    const string End = "data: [DONE]\n\n";
    const string Denied = "HTTP 401: denied";
    static string Event(string text) =>
        "data: {\"choices\":[{\"delta\":{\"content\":\"" + text + "\"}}]}\n\n";

    sealed class Fake : IChatTransport, IChatCancellationState
    {
        readonly string[] chunks;
        bool cancelled;
        public bool IsCancelled => cancelled;
        public int Reads;
        public string Url, Body;
        public Dictionary<string, string> Headers;
        public Fake(params string[] chunks) { this.chunks = chunks; }
        public void Cancel() { cancelled = true; }

        public IEnumerator Post(string url, string jsonBody, Dictionary<string, string> headers,
            Action<string> onChunk, Action<string> onError, Action onDone)
        {
            Url = url;
            Body = jsonBody;
            Headers = headers;
            foreach (string chunk in chunks)
            {
                if (cancelled) yield break;
                Reads++;
                if (chunk == Denied)
                {
                    // 刻意模拟同一帧内迟到的回调。
                    onError(Denied);
                    onChunk(Event("迟到"));
                    onError("重复错误");
                    onDone();
                }
                else onChunk(chunk);
                yield return null;
            }
            if (!cancelled) onDone();
        }
    }

    sealed class Result
    {
        public List<string> Deltas = new List<string>();
        public List<string> Errors = new List<string>();
        public int Done;
        public void Success(params string[] expected)
        {
            Check(Errors.Count == 0, string.Join(", ", Errors));
            Check(Done == 1, "完成次数 " + Done);
            Check(Deltas.Count == expected.Length, "增量数量 " + Deltas.Count);
            for (int i = 0; i < expected.Length; i++)
                Check(Deltas[i] == expected[i], "增量顺序或内容错误");
        }
    }

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new Exception(detail);
    }

    static Result Stream(Fake fake, Action<int> afterDelta = null)
    {
        var result = new Result();
        var cfg = new ChatConfig { baseUrl = "https://example.invalid///", apiKey = "fake" };
        var messages = new[] { new ChatMessage(Role.User, "中\"\\\n\r\t\0\u001f") };
        var iter = new OpenAiCompatProvider().StreamChat(cfg, messages, fake, text =>
        {
            result.Deltas.Add(text);
            afterDelta?.Invoke(result.Deltas.Count);
        }, result.Errors.Add, () => result.Done++);
        try { while (iter.MoveNext()) { } }
        finally { (iter as IDisposable)?.Dispose(); }
        return result;
    }

    public static void Run()
    {
        int pass = 0, fail = 0;
        void Test(string name, Action run)
        {
            try { run(); pass++; Debug.Log("PASS " + name); }
            catch (Exception ex)
            {
                fail++;
                Debug.LogError("FAIL " + name + " " + ex.Message.Replace('\n', ' ').Replace('\r', ' '));
            }
        }

        Test("split-event", () => Stream(new Fake("data: {\"choices\":[{\"delta\":{\"cont",
            "ent\":\"你好\"}}]}\n\n")).Success("你好"));
        Test("ordered-events", () => Stream(new Fake(Event("一") + Event("二"))).Success("一", "二"));
        Test("crlf-keepalive", () => Stream(new Fake(": keep-alive\r", "\n\r",
            "\n" + Event("好").Replace("\n", "\r\n"))).Success("好"));
        Test("empty-delta", () => Stream(new Fake("data: {}\n\ndata: {\"choices\":[]}\n\n" +
            "data: {\"choices\":[{\"finish_reason\":\"stop\",\"delta\":null}]}\n\n" +
            "data: {\"choices\":[{\"delta\":{}}]}\n\n" + Event(""))).Success());
        Test("done-once", () =>
        {
            var fake = new Fake(End + End + Event("迟到"), Event("下一块"));
            Stream(fake).Success();
            Check(fake.Reads == 1, "终止后仍读取下一块");
        });
        Test("transport-error", () =>
        {
            var fake = new Fake(Denied, Event("迟到"));
            var r = Stream(fake);
            Check(r.Errors.Count == 1 && r.Errors[0] == Denied && r.Done == 0 &&
                r.Deltas.Count == 0 && fake.Reads == 1, "错误回调或终止次数错误");
        });
        Test("cancel", () =>
        {
            var fake = new Fake(Event("一"), Event("二"), Event("三"), End);
            var r = Stream(fake, count => { if (count == 2) fake.Cancel(); });
            Check(r.Deltas.Count == 2 && fake.Reads == 2 && r.Done == 0 && r.Errors.Count == 0,
                "取消后仍有读取或回调");
        });
        Test("multiline-pending", () =>
        {
            var parser = new SseParser();
            Check(parser.Feed("da").Count == 0 && parser.Pending == "da", "半行残余错误");
            var events = parser.Feed("ta:\r\n: 注释\r\ndata:  二\r\n\r\n");
            Check(events.Count == 1 && events[0] == "\n 二" && parser.Pending == "", "多行拼接错误");
        });
        Test("invalid-json", () =>
        {
            var fake = new Fake("data: {broken\n\n" + Event("迟到"), End);
            var r = Stream(fake);
            Check(r.Errors.Count == 1 && r.Done == 0 && r.Deltas.Count == 0 && fake.Reads == 1,
                "解析错误后仍在读取");
        });
        Test("request", () =>
        {
            var fake = new Fake(End);
            Stream(fake).Success();
            Check(fake.Url == "https://example.invalid/chat/completions" &&
                fake.Headers["Content-Type"] == "application/json" &&
                fake.Headers["Authorization"] == "Bearer fake", "请求地址或请求头错误");
            Check(fake.Body == "{\"model\":\"deepseek-chat\",\"messages\":[{\"role\":\"user\"," +
                "\"content\":\"中\\\"\\\\\\n\\r\\t\\u0000\\u001f\"}],\"stream\":true," +
                "\"max_tokens\":512,\"temperature\":0.8}", "请求体或转义错误");
        });
        Test("trailing-event-no-blank", () =>
        {
            Stream(new Fake(Event("尾段").TrimEnd('\n') + "\n")).Success("尾段");
            Stream(new Fake(Event("无换行").TrimEnd('\n'))).Success("无换行");
        });
        Test("cr-only-lines", () =>
        {
            var parser = new SseParser();
            var events = parser.Feed("data: 一\r\rdata: 二\r\r");
            Check(events.Count == 2 && events[0] == "一" && events[1] == "二", "CR 分隔错误");
        });
        Test("heartbeat-ignored", () =>
        {
            var fake = new Fake(Event("前") + "data: ping\n\n" + Event("后") +
                "data:   [DONE]  \n\n" + Event("迟到"));
            Stream(fake).Success("前", "后");
        });
        Test("done-fallback", () =>
        {
            var result = new Result();
            var iter = new OpenAiCompatProvider().StreamChat(new ChatConfig(), new List<ChatMessage>(),
                new SilentEnd(), result.Deltas.Add, result.Errors.Add, () => result.Done++);
            try { while (iter.MoveNext()) { } }
            finally { (iter as IDisposable)?.Dispose(); }
            result.Success("尾段");
        });
        Debug.Log($"AI TEST pass={pass} fail={fail}");
        if (fail > 0) throw new Exception("AI 测试失败");
    }

    sealed class SilentEnd : IChatTransport
    {
        public IEnumerator Post(string url, string jsonBody, Dictionary<string, string> headers,
            Action<string> onChunk, Action<string> onError, Action onDone)
        {
            onChunk(Event("尾段").TrimEnd('\n'));
            yield break;
        }
    }
}
