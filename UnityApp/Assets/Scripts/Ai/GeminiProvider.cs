using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace WhaleFocus.Ai
{
    public class GeminiProvider : IChatProvider
    {
        public string Id => "gemini";

        [Serializable] class Response
        {
            public Candidate[] candidates = null;
            public Feedback promptFeedback = null;
        }
        [Serializable] class Candidate { public Content content = null; }
        [Serializable] class Content { public Part[] parts = null; }
        [Serializable] class Part { public string text = null; public bool thought = false; }
        [Serializable] class Feedback { public string blockReason = null; }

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
                    if (!string.IsNullOrEmpty(response?.promptFeedback?.blockReason))
                    {
                        Fail(response.promptFeedback.blockReason);
                        break;
                    }
                    var candidates = response?.candidates;
                    if (candidates == null || candidates.Length == 0) continue;
                    var parts = candidates[0]?.content?.parts;
                    if (parts == null) continue;
                    foreach (var part in parts)
                    {
                        if (!Active()) break;
                        if (part != null && !part.thought && !string.IsNullOrEmpty(part.text)) onDelta?.Invoke(part.text);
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

            // Gemini 没有结束标记，由传输结束或协程耗尽触发一次完成。
            var stack = new Stack<IEnumerator>();
            try
            {
                try
                {
                    var headers = new Dictionary<string, string> { { "Content-Type", "application/json" }, { "x-goog-api-key", cfg.apiKey } };
                    string url = cfg.baseUrl.TrimEnd('/') + "/models/" + cfg.model +
                        ":streamGenerateContent?alt=sse";
                    stack.Push(transport.Post(url, Body(cfg, messages), headers, Receive, Fail, EndOfStream));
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
            var json = new StringBuilder("{\"contents\":[");
            var system = new List<string>();
            string previousRole = null;
            foreach (var message in messages)
            {
                if (message.role == Role.System)
                {
                    system.Add(message.text ?? "");
                    continue;
                }
                string role = message.role == Role.Assistant ? "model" : "user";
                // 相邻同角色消息保留为多个文本部分，合并到同一个内容对象。
                if (role == previousRole) json.Append(',');
                else
                {
                    if (previousRole != null) json.Append("]},");
                    json.Append("{\"role\":");
                    Quote(json, role);
                    json.Append(",\"parts\":[");
                    previousRole = role;
                }
                json.Append("{\"text\":");
                Quote(json, message.text);
                json.Append('}');
            }
            if (previousRole != null) json.Append("]}");
            json.Append(']');
            if (system.Count > 0)
            {
                json.Append(",\"systemInstruction\":{\"parts\":[{\"text\":");
                Quote(json, string.Join("\n", system));
                json.Append("}]}");
            }
            if (float.IsNaN(cfg.temperature) || float.IsInfinity(cfg.temperature))
                throw new ArgumentException("temperature 必须是有限数值");
            json.Append(",\"generationConfig\":{\"maxOutputTokens\":")
                .Append(cfg.OutputLimit.ToString(CultureInfo.InvariantCulture))
                .Append(",\"temperature\":")
                .Append(cfg.temperature.ToString("R", CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(cfg.effort))
            {
                json.Append(",\"thinkingConfig\":{\"thinkingLevel\":");
                Quote(json, cfg.effort.ToUpperInvariant());
                json.Append('}');
            }
            return json.Append("}}").ToString();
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
