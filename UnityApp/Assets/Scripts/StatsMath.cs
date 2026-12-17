using System;
using System.Globalization;

namespace WhaleFocus
{
    /// <summary>专注统计的纯逻辑：连续天数。日期一律 "yyyy-MM-dd"。</summary>
    public static class StatsMath
    {
        const string Fmt = "yyyy-MM-dd";

        /// 一次番茄完成时调用；today/lastDate 用 "yyyy-MM-dd"
        public static void OnFocus(ref int streak, ref string lastDate, string today)
        {
            if (SameDay(lastDate, today)) return;   // 同日多次专注不重复加

            if (TryParse(lastDate, out var last) && TryParse(today, out var now) && (now - last).Days == 1)
                streak = Math.Max(0, streak) + 1;
            else
                streak = 1;
            lastDate = today ?? "";
        }

        /// 今日是否已算过（lastDate == today）
        public static bool SameDay(string a, string b) =>
            !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.Ordinal);

        static bool TryParse(string s, out DateTime d) =>
            DateTime.TryParseExact(s ?? "", Fmt, CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
    }
}
