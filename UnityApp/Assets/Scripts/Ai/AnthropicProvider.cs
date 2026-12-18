using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace WhaleFocus.Ai
{
    public class AnthropicProvider : IChatProvider
    {
        public string Id => "anthropic";

        [Serializable] class Response
        {
            public string type = null;
            public Delta delta = null;
            public Error error = null;
        }
        [Serializable] class Delta { public string text = null; }
        [Serializable] class Error { public string message = null; }

        public IEnumerator StreamChat(ChatConfig cfg, IList<ChatMessage> messages,
            IChatTransport transport, Action<string> onDelta, Action<string> onError, Action onDone)
        {
            var parser = new SseParser();
            var unity = transport as UnityChatTransport;
            int generation = unity?.Generation ?? 0;
            var cancellation = transport as IChatCancellationState;
            bool ended = false;
            bool Active()
            {
                if (!ended && ((unity != null && generation != unity.Generation) ||
                               cancellation?.IsCancelled == true))
                    ended = true;
                return !ended;
            }
            void Fail(string reason)
            {
                if (!Active()) return;
                ended = true;
                onError?.Invoke(reason);
            }
            void Done()
            {
                if (!Active()) return;
                ended = true;
                onDone?.Invoke();
            }
            void Dispatch(List<string> events)
            {
                foreach (string raw in events)
                {
                    if (!Active()) break;
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    Response response;
                    try { response = JsonUtility.FromJson<Response>(raw); }
                    catch (ArgumentException ex) { Fail(ex.Message); break; }
                    if (response == null) continue;
                    switch (response.type)
                    {
                        case "content_block_delta":
                            string text = response.delta?.text;
                            if (!string.IsNullOrEmpty(text) && Active()) onDelta?.Invoke(text);
                            break;
                        case "message_stop": Done(); break;
                        case "error": Fail(response.error?.message ?? "Anthropic 错误"); break;
                    }
                }
            }
            void Receive(string chunk)
            {
                if (Active()) Dispatch(parser.Feed(chunk));
            }
            void EndOfStream()
            {
                if (!Active()) return;
                Dispatch(parser.Flush());
                Done();
            }

            // 与现有提供方一致，推进嵌套协程并统一异常、取消和终止路径。
            var stack = new Stack<IEnumerator>();
            try
            {
                try
                {
                    var headers = new Dictionary<string, string> {
                        { "x-api-key", cfg.apiKey }, { "anthropic-version", "2023-06-01" },
                        { "Content-Type", "application/json" }
                    };
                    stack.Push(transport.Post(cfg.baseUrl.TrimEnd('/') + "/v1/messages",
                        Body(cfg, messages), headers, Receive, Fail, EndOfStream));
                }
                catch (Exception ex) { Fail(ex.Message); }
                while (Active() && stack.Count > 0)
                {
                    object next = null;
                    try
                    {
                        IEnumerator iter = stack.Peek();
                        if (!iter.MoveNext())
                        {
                            (stack.Pop() as IDisposable)?.Dispose();
                            continue;
                        }
                        if (Active()) next = iter.Current;
                    }
                    catch (Exception ex) { Fail(ex.Message); }
                    if (!Active()) break;
                    if (next is IEnumerator child) stack.Push(child);
                    else yield return next;
                }
                if (Active()) EndOfStream();
            }
            finally
            {
                while (stack.Count > 0)
                {
                    try { (stack.Pop() as IDisposable)?.Dispose(); }
                    catch (Exception ex) { Fail(ex.Message); }
                }
                ended = true;
            }
        }

        static string Body(ChatConfig cfg, IList<ChatMessage> messages)
        {
            var json = new StringBuilder("{\"model\":");
            Quote(json, cfg.model);
            json.Append(",\"max_tokens\":").Append(cfg.OutputLimit.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(cfg.effort))
            {
                json.Append(",\"thinking\":{\"type\":\"adaptive\"},\"output_config\":{\"effort\":");
                Quote(json, cfg.effort);
                json.Append('}');
            }
            var system = new List<string>();
            foreach (var message in messages)
                if (message.role == Role.System) system.Add(message.text ?? "");
            // 系统消息按原顺序以换行连接，不进入对话消息数组。
            if (system.Count > 0)
            {
                json.Append(",\"system\":");
                Quote(json, string.Join("\n", system));
            }
            json.Append(",\"stream\":true,\"messages\":[");
            bool first = true;
            foreach (var message in messages)
            {
                if (message.role == Role.System) continue;
                if (!first) json.Append(',');
                first = false;
                json.Append("{\"role\":");
                Quote(json, message.role == Role.Assistant ? "assistant" : "user");
                json.Append(",\"content\":");
                Quote(json, message.text);
                json.Append('}');
            }
            return json.Append("]}").ToString();
        }

        static void Quote(StringBuilder json, string value)
        {
            json.Append('"');
            foreach (char c in value ?? "")
            {
                switch (c)
                {
                    case '\\': json.Append("\\\\"); break;
                    case '"': json.Append("\\\""); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (c < ' ') json.Append("\\u").Append(((int)c).ToString("x4"));
                        else json.Append(c);
                        break;
                }
            }
            json.Append('"');
        }
    }
}
