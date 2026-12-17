using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus.Ai
{
    public static class TestAnthropic
    {
        const string Stop = "event: message_stop\ndata: {\"type\":\"message_stop\"}\n\n";
        const string Error = "data: {\"type\":\"error\",\"error\":{\"message\":\"拒绝\"}}\n\n";
        static string Event(string text) => "event: content_block_delta\ndata: " +
            "{\"type\":\"content_block_delta\",\"delta\":{\"type\":\"text_delta\",\"text\":\"" + text + "\"}}\n\n";

        // 只从内存发送数据，故意重复终止回调以验证幂等性。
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
                baseUrl = "https://api.anthropic.com///", apiKey = "fake",
                model = "claude-test", maxTokens = 123
            };
            var iter = new AnthropicProvider().StreamChat(cfg,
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
            Test("ordered-events", () => Stream(new Fake(Event("一"), Event("二") + Stop)).Success("一", "二"));
            Test("split-event", () =>
            {
                string data = Event("你好");
                int split = data.IndexOf("text_delta", StringComparison.Ordinal) + 4;
                Stream(new Fake(data.Substring(0, split), data.Substring(split), Stop)).Success("你好");
            });
            Test("ignored-events", () => Stream(new Fake(Event("前") +
                "event: ping\ndata: {\"type\":\"ping\"}\n\n" +
                "event: message_start\ndata: {\"type\":\"message_start\"}\n\n" +
                Event("后") + Stop)).Success("前", "后"));
            Test("error-once", () =>
            {
                var fake = new Fake(Error + Error + Event("迟到") + Stop, Event("下一块"));
                var r = Stream(fake);
                Check(r.Errors.Count == 1 && r.Errors[0] == "拒绝" && r.Done == 0 &&
                    r.Deltas.Count == 0 && fake.Reads == 1, "错误之后仍读取或回调");
            });
            Test("empty-delta", () => Stream(new Fake(Event("") +
                "data: {\"type\":\"content_block_delta\",\"delta\":{}}\n\n" +
                "data: {\"type\":\"content_block_delta\"}\n\n" + Stop)).Success());
            Test("request", () =>
            {
                var fake = new Fake(Stop);
                Stream(fake, new[] {
                    new ChatMessage(Role.System, "系统一"),
                    new ChatMessage(Role.User, "中\"\\\n\r\t\0\u001f"),
                    new ChatMessage(Role.System, "系统二"),
                    new ChatMessage(Role.Assistant, "答")
                }).Success();
                Check(new AnthropicProvider().Id == "anthropic", "提供方标识错误");
                Check(fake.Url == "https://api.anthropic.com/v1/messages" && fake.Headers.Count == 3 &&
                    fake.Headers["x-api-key"] == "fake" && fake.Headers["anthropic-version"] == "2023-06-01" &&
                    fake.Headers["Content-Type"] == "application/json", "请求地址或请求头错误");
                Check(fake.Body == "{\"model\":\"claude-test\",\"max_tokens\":123,\"system\":\"系统一\\n系统二\"," +
                    "\"stream\":true,\"messages\":[{\"role\":\"user\",\"content\":\"中\\\"\\\\\\n\\r\\t\\u0000\\u001f\"}," +
                    "{\"role\":\"assistant\",\"content\":\"答\"}]}", "请求体或转义错误");
            });
            Test("no-system", () =>
            {
                var fake = new Fake();
                Stream(fake).Success();
                Check(fake.Body == "{\"model\":\"claude-test\",\"max_tokens\":123,\"stream\":true," +
                    "\"messages\":[{\"role\":\"user\",\"content\":\"你好\"}]}", "无系统消息时字段未省略");
            });
            Test("stop-once", () =>
            {
                var fake = new Fake(Stop + Stop + Event("迟到"), Event("下一块"));
                Stream(fake).Success();
                Check(fake.Reads == 1, "完成后仍读取");
            });
            Test("transport-done", () => Stream(new Fake(Event("尾段").TrimEnd('\n'))).Success("尾段"));
            Test("done-fallback", () =>
                Stream(new Fake(Event("尾段").TrimEnd('\n')) { Silent = true }).Success("尾段"));
            Test("transport-error", () =>
            {
                var r = Stream(new Fake { TransportError = true });
                Check(r.Errors.Count == 1 && r.Errors[0] == "传输失败" && r.Done == 0 &&
                    r.Deltas.Count == 0, "传输错误重复回调");
            });
            Debug.Log($"ANT TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("Anthropic 测试失败");
        }
    }
}
