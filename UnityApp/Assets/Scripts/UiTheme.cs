using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WhaleFocus
{
    /// <summary>
    /// 统一配色 / 字号 / 圆角。WO-040 起是运行时主题服务：颜色全部从 <see cref="Current"/> 派生，
    /// <see cref="SetProvider"/> 换色板后把场景里已建好的 UI 重新着色，再发 <see cref="Changed"/> 给有动态配色的面板。
    /// </summary>
    public static class UiTheme
    {
        public static UiPalette Current { get; private set; } = UiPalette.Default;
        public static event Action Changed;

        /// <summary>切换 provider：色板没变就什么都不做（不发事件）。</summary>
        public static void SetProvider(string providerId)
        {
            var next = UiPalette.For(providerId);
            if (next == Current) return;
            var prev = Current;
            Current = next;
            Recolor(prev, next);
            Changed?.Invoke();
        }

        /// <summary>以画面里的角色为准。没有角色的预览场景才使用已保存的服务配色。</summary>
        public static void ApplySaved(PomodoroStore store, Transform actor = null)
        {
            var cast = actor ? actor.GetComponent<CastModel>() : null;
            SetProvider(cast ? cast.Id : store?.Data?.providerId);
        }

        static UiPalette P => Current;
        static Color A(Color c, float a) { c.a = a; return c; }

        /// <summary>半透明"薄层"：深色主题是白、浅色主题是墨色（分隔线、输入框底、轨道）。</summary>
        public static Color Veil(float a) => P.isLight ? A(UiPalette.OpenAi.text, a) : new Color(1f, 1f, 1f, a);

        public static Color Navy => A(P.panel, 1f);
        public static Color Panel => A(P.panel, P.isLight ? 0.90f : 0.72f);
        public static Color PanelStrong => A(P.panel, P.isLight ? 0.97f : 0.92f);
        public static Color Cyan => P.buttonBg;
        public static readonly Color Magenta = new Color(1f, 0x6F / 255f, 0xAE / 255f);
        public static Color Purple => P.secondary;
        public static Color Warm => P.warm;
        public static Color Ink => P.text;
        public static Color Sub => P.subText;
        public static Color Dim => A(P.subText, 0.82f);
        public static Color Hairline => Veil(0.08f);
        public static Color Field => Veil(0.06f);
        public static Color Track => Veil(0.08f);
        /// <summary>亮底按钮上的字。</summary>
        public static Color OnAccent => P.buttonText;
        /// <summary>任意实色按钮底上的可读字色（按对比度派生）。</summary>
        public static Color OnColor(Color bg) => UiPalette.ReadableOn(bg, P.buttonText);
        /// <summary>主按钮底色。</summary>
        public static Color Accent => A(P.buttonBg, 0.92f);
        public static Color UserBubble => A(P.accentSoft, 0.88f);
        public static Color TextShadow => new Color(0f, 0f, 0f, P.isLight ? 0.06f : 0.35f);
        public static Color Error => P.error;

        // WO-028：卡片栈配色
        public static Color CardBg => A(P.card, P.isLight ? 0.92f : 0.72f);
        public static Color CardEdge => P.panelBorder;
        /// <summary>环渐变起点 / 次强调。</summary>
        public static Color Blue => P.ringFrom;
        /// <summary>环渐变终点 / 主按钮 / 图标。</summary>
        public static Color Ice => P.ringTo;
        public static Color Body => P.text;
        public static Color Secondary => P.subText;
        public static Color FieldBg => P.isLight ? A(Hex(0xEEF2F7), 0.9f) : A(Color.Lerp(P.panel, Color.black, 0.35f), 0.55f);
        public static Color ButtonBg => A(P.accent, P.isLight ? 0.10f : 0.12f);
        public const float CardRadius = 14f;

        public const float Radius = 16f;
        public const float PanelPpu = 20f / Radius;

        public const int SizeHero = 62;
        public const int SizeTimer = 54;
        public const int SizeTitle = 16;
        public const int SizeBody = 15;
        public const int SizeCaption = 13;

        static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        // ---------------- 已建 UI 的重新着色 ----------------
        // 每个 Graphic / 阴影第一次遇到时，按"当时色板"里最接近的角色打标签（只看 RGB），
        // 之后每次换色都按标签取新色板的同一角色，透明度沿用（面板类在浅色主题下加不透明度）。

        enum Role { None, Panel, Card, Text, Sub, Accent, AccentSoft, RingFrom, RingTo, ButtonBg, ButtonText, Secondary, Warm, Error, Border, Veil, Shadow }

        struct Tag { public Role role; public float alpha; public bool taggedLight; }

        static readonly Dictionary<Graphic, Tag> s_graphics = new Dictionary<Graphic, Tag>();
        static readonly Dictionary<Shadow, Tag> s_shadows = new Dictionary<Shadow, Tag>();

        static Color RoleRgb(UiPalette p, Role r)
        {
            switch (r)
            {
                case Role.Panel: return p.panel;
                case Role.Card: return p.card;
                case Role.Text: return p.text;
                case Role.Sub: return p.subText;
                case Role.Accent: return p.accent;
                case Role.AccentSoft: return p.accentSoft;
                case Role.RingFrom: return p.ringFrom;
                case Role.RingTo: return p.ringTo;
                case Role.ButtonBg: return p.buttonBg;
                case Role.ButtonText: return p.buttonText;
                case Role.Secondary: return p.secondary;
                case Role.Warm: return p.warm;
                case Role.Error: return p.error;
                case Role.Border: return p.panelBorder;
                case Role.Veil: return p.isLight ? UiPalette.OpenAi.text : Color.white;
                case Role.Shadow: return Color.black;
                default: return Color.white;
            }
        }

        static readonly Role[] s_order =
        {
            Role.Panel, Role.Card, Role.Text, Role.Sub, Role.Accent, Role.AccentSoft, Role.RingFrom, Role.RingTo,
            Role.ButtonBg, Role.ButtonText, Role.Secondary, Role.Warm, Role.Error, Role.Border, Role.Veil, Role.Shadow,
        };
        // 文字优先认成"按钮字"/正文（很多色板里 按钮字 == 面板底）
        static readonly Role[] s_textOrder =
        {
            Role.ButtonText, Role.Text, Role.Sub, Role.Panel, Role.Card, Role.Accent, Role.AccentSoft, Role.RingFrom, Role.RingTo,
            Role.ButtonBg, Role.Secondary, Role.Warm, Role.Error, Role.Border, Role.Veil, Role.Shadow,
        };

        static Role Classify(UiPalette p, Color c, bool isText)
        {
            if (c.a <= 0.001f) return Role.None;
            // 低透明度的白/墨 = 薄层；不透明的纯白是贴图乘色（暗角、环），不动
            bool veilish = c.a < 0.4f;
            Role best = Role.None;
            float bestD = 0.12f;
            foreach (var r in isText ? s_textOrder : s_order)
            {
                if (r == Role.Veil && !veilish) continue;
                var k = RoleRgb(p, r);
                float d = Mathf.Max(Mathf.Abs(k.r - c.r), Mathf.Max(Mathf.Abs(k.g - c.g), Mathf.Abs(k.b - c.b)));
                if (d < bestD - 1e-4f) { bestD = d; best = r; }
            }
            if (best == Role.None && veilish && c.r > 0.95f && c.g > 0.95f && c.b > 0.95f) best = Role.Veil;
            return best;
        }

        static Color Remap(Tag t, UiPalette next)
        {
            var c = RoleRgb(next, t.role);
            float a = t.alpha;
            bool surface = t.role == Role.Panel || t.role == Role.Card;
            if (surface && next.isLight && !t.taggedLight) a = Mathf.Lerp(a, 1f, 0.65f);
            if (t.role == Role.Shadow && next.isLight) a = Mathf.Min(a, 0.06f);
            if (t.role == Role.Border) a = next.panelBorder.a;
            c.a = a;
            return c;
        }

        static bool TagFor(UiPalette prev, Color c, bool isText, out Tag tag)
        {
            tag = new Tag { role = Classify(prev, c, isText), alpha = c.a, taggedLight = prev.isLight };
            return tag.role != Role.None;
        }

        static void Recolor(UiPalette prev, UiPalette next)
        {
            Prune(s_graphics);
            Prune(s_shadows);

            foreach (var g in UnityEngine.Object.FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g is Text && g.GetComponentInParent<DeskWardrobe>(true)) continue;
                if (!s_graphics.TryGetValue(g, out var tag))
                {
                    TagFor(prev, g.color, g is Text, out tag);
                    s_graphics[g] = tag;
                }
                if (tag.role != Role.None) g.color = Remap(tag, next);
            }

            foreach (var s in UnityEngine.Object.FindObjectsByType<Shadow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!s_shadows.TryGetValue(s, out var tag))
                {
                    TagFor(prev, s.effectColor, false, out tag);
                    s_shadows[s] = tag;
                }
                if (tag.role != Role.None) s.effectColor = Remap(tag, next);
            }

            foreach (var f in UnityEngine.Object.FindObjectsByType<InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                { f.selectionColor = A(next.buttonBg, 0.35f); f.caretColor = next.text; }
        }

        static void Prune<T>(Dictionary<T, Tag> d) where T : UnityEngine.Object
        {
            List<T> dead = null;
            foreach (var k in d.Keys) if (k == null) (dead ??= new List<T>()).Add(k);
            if (dead != null) foreach (var k in dead) d.Remove(k);
        }
    }
}
