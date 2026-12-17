using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WhaleFocus
{
    /// <summary>
    /// 专注统计（H 开关）：今日番茄数、今日分钟、累计小时、连续天数。只读 store。
    /// 样式沿用 SettingsPanel；锚左下，不挡左中的待办。
    /// </summary>
    public class StatsPanel : MonoBehaviour
    {
        [System.NonSerialized] public PomodoroStore store;
        public GameObject panelRoot;
        public Text todayCount, todayMinutes, lifetimeHours, streak;

        static StatsPanel s_open;
        public static bool IsOpen => s_open != null && s_open.IsShown;
        public bool IsShown => panelRoot != null && panelRoot.activeSelf;

        static Color Ink => UiTheme.Ink;
        static Color Sub => UiTheme.Sub;
        static Color PanelBg => UiTheme.PanelStrong;   // = SettingsPanel

        const float W = 300f, H = 150f, Pad = 14f;
        const float LineTop = 42f, LinePitch = 24f, LineH = 22f;
        const float RefreshEvery = 30f;
        float refreshTimer;

        public static StatsPanel Create(Transform parent, PomodoroStore store)
        {
            var go = new GameObject("Stats", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var p = go.AddComponent<StatsPanel>();
            p.store = store;
            p.BuildUi(rt);
            p.panelRoot.SetActive(false);
            p.Refresh();
            return p;
        }

        void BuildUi(RectTransform root)
        {
            var font = SettingsPanel.UiFont();

            var panel = MakeRect("Panel", root);
            panel.anchorMin = panel.anchorMax = Vector2.zero;
            panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(28f, 28f);
            panel.sizeDelta = new Vector2(W, H);
            var bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = SettingsPanel.PanelSprite();
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = UiTheme.PanelPpu;
            bg.color = PanelBg;
            bg.raycastTarget = true;
            var o = panel.gameObject.AddComponent<Outline>();
            o.effectColor = UiTheme.Hairline;
            o.effectDistance = new Vector2(1f, -1f);
            o.useGraphicAlpha = false;
            panelRoot = panel.gameObject;

            var title = MakeLabel("Title", panel, font, 16, Ink);
            title.fontStyle = FontStyle.Bold;
            title.text = "专注统计";
            TopRow(title.rectTransform, 12f, 26f);

            todayCount = Line(panel, font, 0);
            todayMinutes = Line(panel, font, 1);
            lifetimeHours = Line(panel, font, 2);
            streak = Line(panel, font, 3);
        }

        Text Line(RectTransform panel, Font font, int i)
        {
            var t = MakeLabel("Line" + i, panel, font, 13, Sub);
            TopRow(t.rectTransform, LineTop + LinePitch * i, LineH);
            return t;
        }

        static void TopRow(RectTransform rt, float top, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(Pad + 4f, -top - h);
            rt.offsetMax = new Vector2(-Pad, -top);
        }

        // ---------------- 行为 ----------------

        /// <summary>H 键是否该响应：设置/待办面板开着、或正在输入框里打字时都不响应。</summary>
        public static bool ShouldHandleHotkey(bool settingsOpen, bool todoOpen, bool typing) =>
            !settingsOpen && !todoOpen && !typing;

        static bool IsTyping()
        {
            var es = EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            var f = sel != null ? sel.GetComponent<InputField>() : null;
            return f != null && f.isFocused;
        }

        void Update()
        {
            if (WhaleFocus.Ai.ProjectAgent.Open) return;
            if (!Application.isPlaying) return;
            if (Input.GetKeyDown(KeyCode.H) && ShouldHandleHotkey(SettingsPanel.IsOpen, TodoPanel.IsOpen, IsTyping()))
                Toggle();
            if (!IsShown) return;
            refreshTimer += Time.unscaledDeltaTime;
            if (refreshTimer >= RefreshEvery) Refresh();
        }

        void OnDestroy() { if (s_open == this) s_open = null; }

        public void Open()
        {
            Refresh();
            s_open = this;
            panelRoot.SetActive(true);
        }

        public void Close()
        {
            panelRoot.SetActive(false);
            if (s_open == this) s_open = null;
        }

        public void Toggle() { if (IsShown) Close(); else Open(); Refresh(); }

        /// <summary>从 store 重算四行。</summary>
        public void Refresh()
        {
            refreshTimer = 0f;
            var d = store != null ? store.Data : new SaveData();
            bool today = d.date == PomodoroStore.Today;
            int count = today ? d.completedFocus : 0;
            int minutes = today ? d.totalFocusSeconds / 60 : 0;
            float hours = d.lifetimeFocusSeconds / 3600f;
            // 昨天之前断掉的连续不再显示
            int days = StatsMath.SameDay(d.lastFocusDate, PomodoroStore.Today) || IsYesterday(d.lastFocusDate) ? d.streakDays : 0;

            if (todayCount != null) todayCount.text = $"今日 {count} 个番茄";
            if (todayMinutes != null) todayMinutes.text = $"今日 {minutes} 分钟";
            if (lifetimeHours != null) lifetimeHours.text = $"累计 {hours:0.#} 小时";
            if (streak != null) streak.text = $"连续 {days} 天";
        }

        static bool IsYesterday(string date) =>
            !string.IsNullOrEmpty(date) && date == System.DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");

        // ---------------- 小工具 ----------------

        static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        static Text MakeLabel(string name, Transform parent, Font font, int size, Color c)
        {
            var rt = MakeRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = c;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }
    }
}
