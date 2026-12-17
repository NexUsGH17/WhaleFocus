using System;
using System.Collections.Generic;
using System.Text;

namespace WhaleFocus.Ai
{
    public class SseParser
    {
        readonly StringBuilder line = new StringBuilder();
        readonly List<string> data = new List<string>();
        bool skipLf;
        public string Pending => line.ToString();

        public List<string> Feed(string chunk)
        {
            var events = new List<string>();
            if (string.IsNullOrEmpty(chunk)) return events;
            foreach (char c in chunk)
            {
                if (skipLf)
                {
                    skipLf = false;
                    if (c == '\n') continue;
                }
                if (c != '\n' && c != '\r')
                {
                    line.Append(c);
                    continue;
                }

                skipLf = c == '\r';
                FinishLine(events);
            }
            return events;
        }

        public List<string> Flush()
        {
            var events = new List<string>();
            if (line.Length > 0) FinishLine(events);
            Emit(events);
            skipLf = false;
            return events;
        }

        void FinishLine(List<string> events)
        {
            string field = line.ToString();
            line.Clear();
            if (field.Length == 0) Emit(events);
            else if (field.StartsWith("data:", StringComparison.Ordinal))
            {
                int offset = field.Length > 5 && field[5] == ' ' ? 6 : 5;
                data.Add(field.Substring(offset));
            }
        }

        void Emit(List<string> events)
        {
            if (data.Count == 0) return;
            events.Add(string.Join("\n", data));
            data.Clear();
        }
    }
}
