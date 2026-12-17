using System;
using System.Collections.Generic;

namespace WhaleFocus.Ai
{
    public class ChatSession
    {
        const string Truncated = "…（已截断）";
        readonly List<ChatMessage> history = new List<ChatMessage>();

        public string SystemPrompt;
        public int MaxMessages = 40;
        public int MaxChars = 12000;
        public IReadOnlyList<ChatMessage> History { get; }

        public ChatSession(string systemPrompt)
        {
            SystemPrompt = systemPrompt;
            History = history.AsReadOnly();
        }

        public void AddUser(string text) => history.Add(new ChatMessage(Role.User, text));
        public void AddAssistant(string text) => history.Add(new ChatMessage(Role.Assistant, text));
        public void Clear() => history.Clear();

        string LimitText(string text)
        {
            text = text ?? "";
            int limit = Math.Max(0, MaxChars / 3);
            if (text.Length <= limit) return text;
            int keep = Math.Max(0, limit - Truncated.Length);
            // 不在代理项对中间截断表情等字符。
            if (keep > 0 && char.IsHighSurrogate(text[keep - 1])) keep--;
            return text.Substring(0, keep) + Truncated;
        }

        public List<ChatMessage> BuildContext()
        {
            var context = new List<ChatMessage> { new ChatMessage(Role.System, LimitText(SystemPrompt)) };
            int lastUser = history.FindLastIndex(m => m.role == Role.User);
            if (lastUser < 0) return context;

            long chars = context[0].text.Length;
            int protectedStart = 0;
            int turnStart = 0;
            for (int i = 0; i < history.Count; i++)
            {
                var message = history[i];
                if (message.role == Role.User) turnStart = context.Count;
                else if (turnStart == 0 || message.role != Role.Assistant) continue;

                string text = i == lastUser ? message.text ?? "" : LimitText(message.text);
                context.Add(new ChatMessage(message.role, text));
                chars += text.Length;
                // 有待答问题时，连同最近一个已回答的回合一起保留。
                if (message.role == Role.Assistant) protectedStart = turnStart;
            }
            if (protectedStart == 0) protectedStart = turnStart;

            int first = 1;
            while (first < protectedStart &&
                   (context.Count - first > MaxMessages || chars > MaxChars))
            {
                do { chars -= context[first++].text.Length; }
                while (first < protectedStart && context[first].role != Role.User);
            }
            context.RemoveRange(1, first - 1);
            return context;
        }
    }
}
