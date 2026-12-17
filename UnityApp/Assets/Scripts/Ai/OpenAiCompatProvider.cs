using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace WhaleFocus.Ai
{
    // 传输层可通过此接口让提供方在下一次读取或分发前观察取消。
    public interface IChatCancellationState
    {
        bool IsCancelled { get; }
    }

    public class OpenAiCompatProvider : IChatProvider
    {
        public string Id => "openai-compat";

        [Serializable] class Response { public Choice[] choices = null; }
        [Serializable] class Choice { public Delta delta = null; public string finish_reason = null; }
        [Serializable] class Delta { public string content = null; }

        public IEnumerator StreamChat(ChatConfig cfg, IList<ChatMessage> messages,
            IChatTransport transport, Action<string> onDelta, Action<string> onError, Action onDone)
        {
            var parser = new SseParser();
            var unity = transport as UnityChatTransport;
            int generation = unity?.Generation ?? 0;
            bool ended = false;
            int parseWarnings = 0;
            var cancellation = transport as IChatCancellationState;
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
                    string payload = raw.Trim();
                    if (payload == "[DONE]") { Done(); break; }
                    if (payload.Length == 0 || (payload[0] != '{' && payload[0] != '['))
                    {
                        if (parseWarnings < 3)
                        {
                            parseWarnings++;
                            Debug.LogWarning("跳过无法解析的 SSE data 事件");
                        }
                        continue;
                    }
                    Choice[] choices;
                    try { choices = JsonUtility.FromJson<Response>(payload)?.choices; }
                    catch (ArgumentException ex)
                    {
                        Fail(ex.Message);
                        break;
                    }
                    if (choices == null || choices.Length == 0) continue;
                    var choice = choices[0];
                    if (!string.IsNullOrEmpty(choice?.finish_reason))
                        Debug.Log("finish_reason=" + choice.finish_reason);
                    string content = choice?.delta?.content;
                    if (!string.IsNullOrEmpty(content) && Active()) onDelta?.Invoke(content);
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

            // 自行推进传输协程，使首次调用和后续迭代的异常共用同一终止路径。
            var stack = new Stack<IEnumerator>();
            try
            {
                try
                {
                    var headers = new Dictionary<string, string> {
                        { "Content-Type", "application/json" }, { "Authorization", "Bearer " + cfg.apiKey }
                    };
                    stack.Push(transport.Post(cfg.baseUrl.TrimEnd('/') + "/chat/completions",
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
            json.Append(",\"messages\":[");
            for (int i = 0; i < messages.Count; i++)
            {
                var message = messages[i];
                if (i > 0) json.Append(',');
                json.Append("{\"role\":");
                Quote(json, message.role.ToString().ToLowerInvariant());
                json.Append(",\"content\":");
                Quote(json, message.text);
                json.Append('}');
            }
            if (float.IsNaN(cfg.temperature) || float.IsInfinity(cfg.temperature))
                throw new ArgumentException("temperature 必须是有限数值");
            return json.Append("],\"stream\":true,\"max_tokens\":")
                .Append(cfg.maxTokens.ToString(CultureInfo.InvariantCulture))
                .Append(",\"temperature\":")
                .Append(cfg.temperature.ToString("R", CultureInfo.InvariantCulture)).Append('}').ToString();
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
