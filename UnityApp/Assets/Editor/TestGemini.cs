using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus.Ai
{
    public static class TestGemini
    {
        const string Block = "data: {\"promptFeedback\":{\"blockReason\":\"SAFETY\"}," +
            "\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"禁止输出\"}]}}]}\n\n";
        static string Event(string text) =>
            "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"" + text + "\"}]}}]}\n\n";

        // 不联网，也不发送不存在的结束标记；重复回调检查终止保护。
        sealed class Fake : IChatTransport
        {
            readonly string[] chunks;
            public bool Silent, TransportError;
            public int Reads;
            public string Url, Body;
            public Dictionary<string, string> Headers;
            public Fake(params string[] chunks) { this.chunks = chunks; }
            public IEnumerator Post(string url, string jsonBody, Dictionary<string, string> headers,
                Action<string> onChunk, Action<string> onError, Action onDone)
            {
                Url = url;
                Body = jsonBody;
                Headers = headers;
                foreach (string chunk in chunks)
                {
                    Reads++;
                    onChunk(chunk);
                    yield return null;
                }
                if (Silent) yield break;
                if (TransportError)
                {
                    onError("传输失败");
                    onError("重复错误");
                    onChunk(Event("迟到"));
                }
                onDone();
                onDone();
                onChunk(Event("迟到"));
                onError("迟到错误");
            }
        }
        sealed class Result
        {
            public readonly List<string> Deltas = new List<string>();
            public readonly List<string> Errors = new List<string>();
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
        static Result Stream(Fake fake, IList<ChatMessage> messages = null)
        {
            var result = new Result();
            var cfg = new ChatConfig {
                baseUrl = "https://generativelanguage.googleapis.com/v1beta", apiKey = "fake",
                model = "gemini-test", maxTokens = 123, temperature = 0.25f
            };
            var iter = new GeminiProvider().StreamChat(cfg,
                messages ?? new[] { new ChatMessage(Role.User, "你好") }, fake,
                result.Deltas.Add, result.Errors.Add, () => result.Done++);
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
            Test("ordered-events", () => Stream(new Fake(Event("一"), Event("二"))).Success("一", "二"));
            Test("split-event", () =>
            {
                string data = Event("你好");
                int split = data.IndexOf("parts", StringComparison.Ordinal) + 3;
                Stream(new Fake(data.Substring(0, split), data.Substring(split))).Success("你好");
            });
            Test("ignored-events", () => Stream(new Fake(Event("前") +
                "data: {\"usageMetadata\":{\"totalTokenCount\":5}}\n\n" + Event("后"))).Success("前", "后"));
            Test("blocked-once", () =>
            {
                var fake = new Fake(Block + Block + Event("迟到"), Event("下一块"));
                var r = Stream(fake);
                Check(r.Errors.Count == 1 && r.Errors[0] == "SAFETY" && r.Done == 0 &&
                    r.Deltas.Count == 0 && fake.Reads == 1, "拦截之后仍读取或回调");
            });
            Test("empty-parts", () => Stream(new Fake(
                "data: {}\n\ndata: {\"candidates\":[]}\n\n" +
                "data: {\"candidates\":[{}]}\n\n" +
                "data: {\"candidates\":[{\"content\":{}}]}\n\n" +
                "data: {\"candidates\":[{\"content\":{\"parts\":[]}}]}\n\n" +
                "data: {\"candidates\":[{\"content\":{\"parts\":[{},null]}}]}\n\n" + Event(""))).Success());
            Test("request", () =>
            {
                var fake = new Fake();
                Stream(fake, new[] {
                    new ChatMessage(Role.System, "系统一"),
                    new ChatMessage(Role.User, "中\"\\\n\r\t\0\u001f"),
                    new ChatMessage(Role.System, "系统二"),
                    new ChatMessage(Role.User, "续"),
                    new ChatMessage(Role.Assistant, "答"),
                    new ChatMessage(Role.Assistant, "续答"),
                    new ChatMessage(Role.User, "末")
                }).Success();
                Check(new GeminiProvider().Id == "gemini", "提供方标识错误");
                Check(fake.Url == "https://generativelanguage.googleapis.com/v1beta/models/" +
                    "gemini-test:streamGenerateContent?alt=sse" && fake.Headers.Count == 2 &&
                    fake.Headers["x-goog-api-key"] == "fake" &&
                    fake.Headers["Content-Type"] == "application/json", "请求地址或请求头错误");
                Check(fake.Body == "{\"contents\":[{\"role\":\"user\",\"parts\":[{\"text\":" +
                    "\"中\\\"\\\\\\n\\r\\t\\u0000\\u001f\"},{\"text\":\"续\"}]}," +
                    "{\"role\":\"model\",\"parts\":[{\"text\":\"答\"},{\"text\":\"续答\"}]}," +
                    "{\"role\":\"user\",\"parts\":[{\"text\":\"末\"}]}]," +
                    "\"systemInstruction\":{\"parts\":[{\"text\":\"系统一\\n系统二\"}]}," +
                    "\"generationConfig\":{\"maxOutputTokens\":123,\"temperature\":0.25}}", "请求体或角色合并错误");
            });
            Test("no-system", () =>
            {
                var fake = new Fake();
                Stream(fake).Success();
                Check(fake.Body == "{\"contents\":[{\"role\":\"user\",\"parts\":[{\"text\":\"你好\"}]}]," +
                    "\"generationConfig\":{\"maxOutputTokens\":123,\"temperature\":0.25}}", "无系统消息时字段未省略");
            });
            Test("skip-private-thought", () => Stream(new Fake(
                "data: {\"candidates\":[{\"content\":{\"parts\":[{\"thought\":true,\"text\":\"推理\"},{\"text\":\"回答\"}]}}]}\n\n")).Success("回答"));
            Test("multiple-parts-first-candidate", () => Stream(new Fake(
                "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"一\"},{\"text\":\"二\"}]}}," +
                "{\"content\":{\"parts\":[{\"text\":\"不取\"}]}}]}\n\n")).Success("一", "二"));
            Test("transport-done", () => Stream(new Fake(Event("尾段").TrimEnd('\n'))).Success("尾段"));
            Test("done-fallback", () =>
                Stream(new Fake(Event("尾段").TrimEnd('\n')) { Silent = true }).Success("尾段"));
            Test("transport-error", () =>
            {
                var r = Stream(new Fake { TransportError = true });
                Check(r.Errors.Count == 1 && r.Errors[0] == "传输失败" && r.Done == 0 &&
                    r.Deltas.Count == 0, "传输错误重复回调");
            });
            Debug.Log($"GEM TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("Gemini 测试失败");
        }
    }
}
