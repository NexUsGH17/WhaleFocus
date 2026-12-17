using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WhaleFocus
{
    /// <summary>
    /// 今日待办（N 开关）：最多 4 条，勾选 / 删除 / 新增，任何改动立刻写存档。
    /// 样式沿用 SettingsPanel：圆角 Sliced、1px 描边、YaHei、1600×900 参考分辨率。
    /// 锚左侧中间，不挡右下计时环和底部输入栏。
    /// </summary>
    public class TodoPanel : MonoBehaviour
    {
        public const int MaxItems = 4;

        [System.NonSerialized] public PomodoroStore store;
        public GameObject panelRoot;
        public InputField input;
        public Button addBtn;
        public Text emptyHint;

        readonly List<Row> rows = new List<Row>();

        class Row
        {
            public GameObject root;
            public Button check, remove;
            public Text checkLabel, text;
        }

        static TodoPanel s_open;

        /// <summary>任一待办面板开着。</summary>
        public static bool IsOpen => s_open != null && s_open.IsShown;
        public bool IsShown => panelRoot != null && panelRoot.activeSelf;

        public int Count => Items.Count;

        List<TodoItem> Items
        {
            get
            {
                if (store == null) return s_scratch;
                if (store.Data.todos == null) store.Data.todos = new List<TodoItem>();
                return store.Data.todos;
            }
        }
        static readonly List<TodoItem> s_scratch = new List<TodoItem>();

        static Color Ink => UiTheme.Ink;
        static Color Sub => UiTheme.Sub;
        static Color Dim => UiTheme.Dim;
        static Color PanelBg => UiTheme.PanelStrong;
        static Color FieldBg => UiTheme.Field;
        static Color Accent => UiTheme.Accent;
        static Color ButtonInk => UiTheme.OnAccent;

        // 布局（面板 360×240）
        const float W = 360f, H = 240f, Pad = 14f;
        const float RowTop = 46f, RowPitch = 34f, RowH = 28f;

        // ---------------- 建 UI ----------------

        public static TodoPanel Create(Transform parent, PomodoroStore store)
        {
            var go = new GameObject("Todo", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var p = go.AddComponent<TodoPanel>();
            p.store = store;
            p.BuildUi(rt);
            p.panelRoot.SetActive(false);
            p.Reload();
            return p;
        }

        void BuildUi(RectTransform root)
        {
            var sprite = SettingsPanel.PanelSprite();
            var font = SettingsPanel.UiFont();

            var panel = MakeRect("Panel", root);
            Place(panel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(W, H));
            var bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = sprite;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = UiTheme.PanelPpu;
            bg.color = PanelBg;
            bg.raycastTarget = true;
            var o = panel.gameObject.AddComponent<Outline>();
            o.effectColor = UiTheme.Hairline;
            o.effectDistance = new Vector2(1f, -1f);
            o.useGraphicAlpha = false;
            panelRoot = panel.gameObject;

            var title = MakeLabel("Title", panel, font, 16, Ink, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            title.text = "今日待办";
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Pad + 4f, -12f), new Vector2(200f, 26f));

            for (int i = 0; i < MaxItems; i++) rows.Add(MakeRow(panel, font, sprite, i));

            emptyHint = MakeLabel("Empty", panel, font, 14, Dim, TextAnchor.MiddleCenter);
            Place(emptyHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(RowTop + RowPitch)), new Vector2(W - 2 * Pad, RowH));
            emptyHint.text = "还没有待办，在下面写一条";

            // 底部：输入 + 添加（面板 360 宽，扣掉边距后输入框 240，按钮 80）
            const float addW = 80f, gap = 12f, fieldH = 32f;
            float inputW = W - 2 * Pad - gap - addW;
            input = MakeInput(panel, font, sprite, new Vector2(Pad, Pad), new Vector2(inputW, fieldH));
            input.characterLimit = 40;
            input.onEndEdit.AddListener(_ =>
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) SubmitInput();
            });

            addBtn = MakeButton(panel, "Add", font, sprite, new Vector2(1f, 0f), new Vector2(-Pad, Pad), new Vector2(addW, fieldH), Accent, out var addLabel);
            addLabel.text = "添加";
            addLabel.fontSize = 15;
            addLabel.fontStyle = FontStyle.Bold;
            addLabel.color = ButtonInk;
            addBtn.onClick.AddListener(SubmitInput);
        }

        Row MakeRow(RectTransform panel, Font font, Sprite sprite, int index)
        {
            var r = new Row();
            var rt = MakeRect("Row" + index, panel);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(Pad, -(RowTop + RowPitch * index) - RowH);
            rt.offsetMax = new Vector2(-Pad, -(RowTop + RowPitch * index));
            r.root = rt.gameObject;

            r.check = MakeButton(rt, "Check", font, sprite, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(RowH, RowH), FieldBg, out r.checkLabel);
            ((RectTransform)r.check.transform).pivot = new Vector2(0f, 0.5f);
            r.checkLabel.fontSize = 16;
            r.checkLabel.color = Accent;
            r.check.onClick.AddListener(() => ToggleDone(index));

            r.remove = MakeButton(rt, "Remove", font, sprite, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(RowH, RowH), new Color(1f, 1f, 1f, 0f), out var xLabel);
            ((RectTransform)r.remove.transform).pivot = new Vector2(1f, 0.5f);
            xLabel.text = "×";
            xLabel.fontSize = 18;
            xLabel.color = Dim;
            r.remove.onClick.AddListener(() => Remove(index));

            r.text = MakeLabel("Text", rt, font, 15, Ink, TextAnchor.MiddleLeft);
            r.text.horizontalOverflow = HorizontalWrapMode.Wrap;
            r.text.verticalOverflow = VerticalWrapMode.Truncate;
            r.text.supportRichText = false;
            var tr = r.text.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(RowH + 10f, 0f);
            tr.offsetMax = new Vector2(-(RowH + 6f), 0f);
            return r;
        }

        // ---------------- 行为 ----------------

        /// <summary>N 键是否该响应：设置面板开着、或正在输入框里打字时都不响应。</summary>
        public static bool ShouldHandleHotkey(bool settingsOpen, bool typing) => !settingsOpen && !typing;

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
            if (Application.isPlaying && Input.GetKeyDown(KeyCode.N) && ShouldHandleHotkey(SettingsPanel.IsOpen || StatsPanel.IsOpen, IsTyping()))
                Toggle();
        }

        void OnDestroy() { if (s_open == this) s_open = null; }

        public void Open()
        {
            Reload();
            s_open = this;
            panelRoot.SetActive(true);
        }

        public void Close()
        {
            panelRoot.SetActive(false);
            if (s_open == this) s_open = null;
        }

        public void Toggle() { if (IsShown) Close(); else Open(); }

        void SubmitInput()
        {
            if (input == null) return;
            Add(input.text);
            input.text = "";
        }

        public void Add(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || Items.Count >= MaxItems) return;
            Items.Add(new TodoItem { text = text });
            Commit();
        }

        public void ToggleDone(int index)
        {
            if (index < 0 || index >= Items.Count) return;
            Items[index].done = !Items[index].done;
            Commit();
        }

        public void Remove(int index)
        {
            if (index < 0 || index >= Items.Count) return;
            Items.RemoveAt(index);
            Commit();
        }

        /// <summary>从 store 重读并刷新各行。</summary>
        public void Reload()
        {
            var items = Items;
            if (items.Count > MaxItems) items.RemoveRange(MaxItems, items.Count - MaxItems);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                bool has = i < items.Count;
                r.root.SetActive(has);
                if (!has) continue;
                var it = items[i];
                r.checkLabel.text = it.done ? "✓" : "";
                r.text.text = (it.done ? "✓ " : "○ ") + it.text;
                var c = Ink; c.a = it.done ? 0.45f : 1f;
                r.text.color = c;
            }
            if (emptyHint != null) emptyHint.gameObject.SetActive(items.Count == 0);
            if (addBtn != null) addBtn.interactable = items.Count < MaxItems;
        }

        void Commit()
        {
            if (store != null) store.Save();
            Reload();
        }

        // ---------------- 小工具 ----------------

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        static Text MakeLabel(string name, Transform parent, Font font, int size, Color c, TextAnchor align)
        {
            var rt = MakeRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static InputField MakeInput(RectTransform parent, Font font, Sprite sprite, Vector2 pos, Vector2 size)
        {
            var rt = MakeRect("Input", parent);
            Place(rt, Vector2.zero, Vector2.zero, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = FieldBg;

            var text = MakeLabel("Text", rt, font, 15, Ink, TextAnchor.MiddleLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.supportRichText = false;
            Fill(text.rectTransform, 12f, 8f);

            var ph = MakeLabel("Placeholder", rt, font, 14, Dim, TextAnchor.MiddleLeft);
            ph.fontStyle = FontStyle.Italic;
            ph.text = "新的待办…";
            Fill(ph.rectTransform, 12f, 8f);

            var f = rt.gameObject.AddComponent<InputField>();
            f.targetGraphic = img;
            f.textComponent = text;
            f.placeholder = ph;
            f.lineType = InputField.LineType.SingleLine;
            f.caretColor = Ink;
            f.selectionColor = new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.35f);
            var c = f.colors;
            c.normalColor = Color.white;
            c.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            c.selectedColor = new Color(1.8f, 1.8f, 1.8f, 1f);
            f.colors = c;
            return f;
        }

        static void Fill(RectTransform rt, float left, float right)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, 0f);
            rt.offsetMax = new Vector2(-right, 0f);
        }

        static Button MakeButton(RectTransform parent, string name, Font font, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, out Text label)
        {
            var rt = MakeRect(name, parent);
            Place(rt, anchor, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = bg;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            label = MakeLabel("Label", rt, font, 17, new Color(1f, 1f, 1f, 0.96f), TextAnchor.MiddleCenter);
            Fill(label.rectTransform, 0f, 0f);
            return btn;
        }
    }
}
