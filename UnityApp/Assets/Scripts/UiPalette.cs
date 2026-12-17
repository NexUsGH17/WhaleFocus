using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// WO-040：按 AI 供应商换的一套 UI 底色。UiTheme 的所有颜色都从当前 palette 派生。
    /// 同时认 WO 的厂商 id（openai/anthropic/moonshot/zhipu/alibaba）和 ProviderRegistry 的 id（claude/kimi/glm/qwen）。
    /// </summary>
    public sealed class UiPalette
    {
        public string id, name;
        public Color panel, panelBorder, card, text, subText, accent, accentSoft, ringFrom, ringTo, buttonBg, buttonText;
        /// <summary>辅助色：角色气泡竖线等。</summary>
        public Color secondary;
        /// <summary>"已暂停"一类的暖色提示字。</summary>
        public Color warm;
        public Color error;
        public bool isLight;

        static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);

        public static readonly UiPalette Default = new UiPalette
        {
            id = "deepseek", name = "WhaleFocus",
            panel = Hex(0x0B1220), panelBorder = Hex(0x7FB2FF, 0.18f), card = Hex(0x0E1A33),
            text = Hex(0xE9F0FF), subText = Hex(0x8FA3C8),
            accent = Hex(0x7FB2FF), accentSoft = Hex(0x3D3875),
            ringFrom = Hex(0x7FB2FF), ringTo = Hex(0x8FE3FF),
            buttonBg = Hex(0x6BE6FF), buttonText = Hex(0x0B1220),
            secondary = Hex(0x9B8CFF), warm = Hex(0xFFD9A0), error = Hex(0xFF9E94),
        };

        public static readonly UiPalette OpenAi = new UiPalette
        {
            id = "openai", name = "GPT", isLight = true,
            panel = Hex(0xF7F9FC), panelBorder = Hex(0x111827, 0.14f), card = Hex(0xFFFFFF),
            text = Hex(0x111827), subText = Hex(0x4B5563),
            accent = Hex(0x10A37F), accentSoft = Hex(0xD3F2E8),
            ringFrom = Hex(0x0B8A6B), ringTo = Hex(0x10A37F),
            buttonBg = Hex(0x10A37F), buttonText = Hex(0xFFFFFF),
            secondary = Hex(0x10A37F), warm = Hex(0xB45309), error = Hex(0xB91C1C),
        };

        public static readonly UiPalette Gemini = new UiPalette
        {
            id = "gemini", name = "Gemini",
            panel = Hex(0x1A1030), panelBorder = Hex(0xA78BFA, 0.22f), card = Hex(0x231640),
            text = Hex(0xF1EBFF), subText = Hex(0xA99BC9),
            accent = Hex(0xA78BFA), accentSoft = Hex(0x4A2F7A),
            ringFrom = Hex(0xA78BFA), ringTo = Hex(0xE879F9),
            buttonBg = Hex(0xA78BFA), buttonText = Hex(0x1A1030),
            secondary = Hex(0xE879F9), warm = Hex(0xFFD9A0), error = Hex(0xFF9E94),
        };

        public static readonly UiPalette Anthropic = new UiPalette
        {
            id = "anthropic", name = "Claude",
            panel = Hex(0x2A1A12), panelBorder = Hex(0xE07A3F, 0.24f), card = Hex(0x34211A),
            text = Hex(0xFFF1E8), subText = Hex(0xC9A48E),
            accent = Hex(0xE07A3F), accentSoft = Hex(0x5A3020),
            ringFrom = Hex(0xE07A3F), ringTo = Hex(0xFFB27A),
            buttonBg = Hex(0xFFB27A), buttonText = Hex(0x2A1A12),
            secondary = Hex(0xFFB27A), warm = Hex(0xFFD9A0), error = Hex(0xFF9E94),
        };

        public static readonly UiPalette Moonshot = new UiPalette
        {
            id = "moonshot", name = "Kimi",
            panel = Hex(0x2A2416), panelBorder = Hex(0xFFD36E, 0.22f), card = Hex(0x332B1A),
            text = Hex(0xFFF6DE), subText = Hex(0xC8B88C),
            accent = Hex(0xFFD36E), accentSoft = Hex(0x4F4225),
            ringFrom = Hex(0xE8A93E), ringTo = Hex(0xFFD36E),
            buttonBg = Hex(0xFFD36E), buttonText = Hex(0x2A2416),
            secondary = Hex(0xFFE7A8), warm = Hex(0xFFB27A), error = Hex(0xFF9E94),
        };

        public static readonly UiPalette Zhipu = new UiPalette
        {
            id = "zhipu", name = "GLM",
            // 单色：靠 底 0A0A0C < 卡 141417 < 描边 333 < 副字 8A8A8E < 正文 E6E6E6 拉层次
            panel = Hex(0x0A0A0C), panelBorder = Hex(0x333333), card = Hex(0x141417),
            text = Hex(0xE6E6E6), subText = Hex(0x8A8A8E),
            accent = Hex(0xE6E6E6), accentSoft = Hex(0x2A2A2E),
            ringFrom = Hex(0x7A7A80), ringTo = Hex(0xFFFFFF),
            buttonBg = Hex(0xE6E6E6), buttonText = Hex(0x0A0A0C),
            secondary = Hex(0xB0B0B4), warm = Hex(0xCFCFCF), error = Hex(0xFF9E94),
        };

        public static readonly UiPalette Alibaba = new UiPalette
        {
            id = "alibaba", name = "Qwen",
            panel = Hex(0x12142E), panelBorder = Hex(0x6C7BFF, 0.24f), card = Hex(0x191C3D),
            text = Hex(0xE8EAFF), subText = Hex(0x9BA0CC),
            accent = Hex(0x6C7BFF), accentSoft = Hex(0x33307A),
            ringFrom = Hex(0x6C7BFF), ringTo = Hex(0x9B8CFF),
            buttonBg = Hex(0x9B8CFF), buttonText = Hex(0x12142E),
            secondary = Hex(0x9B8CFF), warm = Hex(0xFFD9A0), error = Hex(0xFF9E94),
        };

        public static readonly UiPalette Xai = new UiPalette
        {
            id = "xai", name = "Grok",
            // 近黑但带一丝绯红（区别于 GLM 的纯灰阶）：底 0B0809 < 卡 1A0D0F
            panel = Hex(0x0B0809), panelBorder = Hex(0xE0443F, 0.22f), card = Hex(0x1A0D0F),
            text = Hex(0xF2E9E9), subText = Hex(0xC9A0A0),
            accent = Hex(0xE0443F), accentSoft = Hex(0xFF6B5E),
            ringFrom = Hex(0xE0443F), ringTo = Hex(0xFF6B5E),
            buttonBg = Hex(0xE0443F), buttonText = Hex(0x0B0809),
            secondary = Hex(0xFF6B5E), warm = Hex(0xFFD9A0), error = Hex(0xFF9E94),
        };

        public static readonly UiPalette[] All = { OpenAi, Gemini, Anthropic, Moonshot, Zhipu, Alibaba, Xai, Default };

        /// <summary>按钮字最低对比度（WCAG AA 正文）。</summary>
        public const float MinButtonContrast = 4.5f;
        static readonly Color NearWhite = Hex(0xF8F8FA), NearBlack = Hex(0x000000);

        // 按钮字一律由 buttonBg 的对比度派生：声明值够 4.5 就用，否则在近白 / 近黑里取对比度高的
        static UiPalette()
        {
            foreach (var p in All) p.buttonText = ReadableOn(p.buttonBg, p.buttonText);
        }

        /// <summary>在 <paramref name="bg"/> 上可读的字色：preferred 对比度 ≥ 4.5 则保留，否则取近白/近黑中更高者。</summary>
        public static Color ReadableOn(Color bg, Color preferred)
        {
            if (Contrast(preferred, bg) >= MinButtonContrast) return preferred;
            return Contrast(NearWhite, bg) >= Contrast(NearBlack, bg) ? NearWhite : NearBlack;
        }

        public static float Luminance(Color c)
        {
            float f(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * f(c.r) + 0.7152f * f(c.g) + 0.0722f * f(c.b);
        }

        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>按 provider id 取色板；未知 / 空 id 回落 WhaleFocus 默认蓝。</summary>
        public static UiPalette For(string providerId)
        {
            switch ((providerId ?? "").Trim().ToLowerInvariant())
            {
                case "openai": case "gpt": return OpenAi;
                case "gemini": case "google": return Gemini;
                case "anthropic": case "claude": return Anthropic;
                case "moonshot": case "kimi": return Moonshot;
                case "zhipu": case "glm": return Zhipu;
                case "alibaba": case "qwen": return Alibaba;
                case "xai": case "grok": return Xai;
                default: return Default;
            }
        }
    }
}
