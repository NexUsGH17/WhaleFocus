using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WhaleFocus.Ai
{
    /// <summary>
    /// 对话面板（v2，2026-12 审美定稿）：
    /// - 右下只放一条 360×44 输入栏（与计时面板同宽同风格）
    /// - 消息不再用整块背景，改成各自带底色的气泡，向上叠，最多 3 条
    /// - 8 秒无操作淡出；专注态隐藏气泡、输入栏降到 0.55
    /// 公共 API 与 v1 保持一致，测试照跑。
    /// </summary>
    public class ChatPanel : MonoBehaviour
    {
        public PomodoroCore core;
        public RectTransform Root;

        public int MessageCount { get { return messages.Count; } }

        public string LastAssistantText
        {
            get
            {
                for (int i = messages.Count - 1; i >= 0; i--)
                    if (!messages[i].user) return messages[i].text;
                return "";
            }
        }

        public string LastUserText
        {
            get
            {
                for (int i = messages.Count - 1; i >= 0; i--)
                    if (messages[i].user) return messages[i].text;
                return "";
            }
        }

        float editStarted;
        bool editingLast;
        public bool Editing => input && input.isFocused;
        // Return auto-focuses the empty chat field. It must not mute the room forever.
        internal bool Composing => !string.IsNullOrWhiteSpace(InputText) ||
            (Editing && (Time.unscaledTime-Mathf.Max(editStarted,lastActivity)<12f || !string.IsNullOrEmpty(Input.compositionString)));
        public string InputText
        {
            get { return input.text; }
            set { input.text = value ?? ""; }
        }

        public event Action<string> OnSend;
        internal Func<string,bool> Intercept;
        public event Action OnRetry;

        const int MaxStored = 30;
        const int MaxVisible = 3;
        const float MaxBubbleWidth = 300f;
        const float BubbleGap = 10f;
        const float FadeAfter = 8f;
        const float FadeTime = 0.4f;

        InputField input;
        Text placeholder;
        CanvasGroup inputGroup;
        CanvasGroup bubbleGroup;
        RectTransform bubbleArea;
        Button sendBtn;
        Image sendImg;
        Text sendLabel;
        bool barHovered;

        readonly List<Bubble> messages = new List<Bubble>();
        float lastActivity;
        SpeechBubble speech;

        class Bubble
        {
            public bool user;
            public bool waiting;
            public string text;
            public RectTransform root;
            public Text label;
            public Image bg;
            public RectTransform leader;
            public Button retry;
        }

        static Color Ink => UiTheme.Ink;
        static Color Sub => UiTheme.Sub;
        static Color PanelBg => new Color(UiTheme.Panel.r, UiTheme.Panel.g, UiTheme.Panel.b, 0.82f);
        static Color UserBg => UiTheme.UserBubble;
        static Color InputBg => new Color(UiTheme.Cyan.r, UiTheme.Cyan.g, UiTheme.Cyan.b, 0.20f);
        static Color IdleBlue => UiTheme.Cyan;
        static Color SendFill(bool has) { var c = UiTheme.Cyan; c.a = has ? 0.92f : 0.55f; return c; }
        static Color SendInk(bool has) { var c = UiTheme.OnColor(UiTheme.Cyan); c.a = has ? 1f : 0.6f; return c; }

        static Font s_font;
        static Sprite s_panel;
        static Sprite s_bubble;

        // ---------------- 建 UI ----------------

        public static ChatPanel Create(Transform parent)
        {
            var root = MakeRect("ChatPanel", parent);
            // 底边距 212：输入栏 44 + 间距 10 + 消息区 200
            Place(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 212f), new Vector2(360f, 254f));

            var panel = root.gameObject.AddComponent<ChatPanel>();
            panel.Root = root;
            panel.BuildUi(root);
            return panel;
        }

        void BuildUi(RectTransform root)
        {
            s_panel = PanelSprite();
            var font = UiFont();

            // 输入栏 360×44（根坐标左下角）
            var bar = MakeRect("InputBar", root);
            Place(bar, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(360f, 44f));
            var barImg = bar.gameObject.AddComponent<Image>();
            barImg.sprite = s_panel;
            barImg.type = Image.Type.Sliced;
            barImg.pixelsPerUnitMultiplier = UiTheme.PanelPpu;
            barImg.color = PanelBg;
            barImg.raycastTarget = true;
            bar.gameObject.AddComponent<HoverRelay>().owner = this;
            AddHairline(bar);
            inputGroup = bar.gameObject.AddComponent<CanvasGroup>();

            var field = MakeRect("Field", bar);
            field.anchorMin = new Vector2(0f, 0f);
            field.anchorMax = new Vector2(1f, 1f);
            field.pivot = new Vector2(0.5f, 0.5f);
            field.offsetMin = new Vector2(16f, 6f);
            field.offsetMax = new Vector2(-76f, -6f);
            var fieldImg = field.gameObject.AddComponent<Image>();
            fieldImg.color = Color.clear;
            // 必须是 true：InputField 靠这张透明图接收点击，否则点上去命中的是父级背景，焦点永远进不来
            fieldImg.raycastTarget = true;

            input = field.gameObject.AddComponent<InputField>();
            var text = MakeLabel("Text", field, font, 15, Ink);
            text.supportRichText = false;
            text.raycastTarget = false;
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero; tr.offsetMax = Vector2.zero;
            input.textComponent = text;
            input.characterLimit = 200;

            placeholder = MakeLabel("Placeholder", field, font, 15, new Color(Sub.r, Sub.g, Sub.b, 0.7f));
            placeholder.raycastTarget = false;
            placeholder.text = "说点什么…";
            placeholder.alignment = TextAnchor.MiddleLeft;
            var pr = placeholder.rectTransform;
            pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one;
            pr.offsetMin = Vector2.zero; pr.offsetMax = Vector2.zero;
            input.placeholder = placeholder;
            input.lineType = InputField.LineType.SingleLine;
            input.onValueChanged.AddListener(_ => lastActivity = Time.unscaledTime);
            // 回车发送走 onEndEdit：单行 InputField 处理回车时会先自己失焦，
            // 所以 Update 里查 isFocused 常常已是 false（取决于 EventSystem 与本脚本的执行顺序）。
            input.onEndEdit.AddListener(OnEndEdit);

            // 发送 64×32，右/上/下各 6
            var send = MakeRect("Send", bar);
            Place(send, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(64f, 32f));
            sendBtn = send.gameObject.AddComponent<Button>();
            sendImg = send.gameObject.AddComponent<Image>();
            sendImg.sprite = s_panel;
            sendImg.type = Image.Type.Sliced;
            sendImg.pixelsPerUnitMultiplier = 3f;   // 圆角 24/3 = 8
            // 实色 buttonBg 底 + 按对比度派生的字色（不再用强调色字压在半透明强调色底上）
            sendImg.color = SendFill(false);
            sendBtn.targetGraphic = sendImg;
            sendLabel = MakeLabel("Label", send, font, 15, SendInk(false));
            sendLabel.text = "发送";
            sendLabel.alignment = TextAnchor.MiddleCenter;
            Fill(sendLabel.rectTransform);
            sendBtn.onClick.AddListener(Send);

            // 消息区 360×200，底边距输入栏 10
            bubbleArea = MakeRect("Messages", root);
            Place(bubbleArea, Vector2.zero, Vector2.zero, new Vector2(0f, 54f), new Vector2(360f, 200f));
            bubbleGroup = bubbleArea.gameObject.AddComponent<CanvasGroup>();

            lastActivity = Time.unscaledTime;
            EnsureSpeech();
        }

        // ---------------- 消息 API ----------------

        public void AppendUser(string text)
        {
            Add(false, text ?? "", false);
        }

        public void BeginAssistant()
        {
            Add(true, "", true);
        }

        public void AppendDelta(string text)
        {
            if (messages.Count == 0 || !messages[messages.Count - 1].waiting)
                BeginAssistant();
            var m = messages[messages.Count - 1];
            m.text += text ?? "";
            lastActivity = Time.unscaledTime;   // 流式回复期间不许淡出
            Refresh(m);
            SyncSpeech();
        }

        public void EndAssistant()
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].waiting)
                {
                    messages[i].waiting = false;
                    Refresh(messages[i]);
                    SyncSpeech();
                    break;
                }
            }
        }

        public void ShowError(string message)
        {
            // 失败时把还在转圈的空"…"气泡换成错误气泡，而不是留一个永远的省略号
            if (messages.Count > 0)
            {
                var last = messages[messages.Count - 1];
                if(last.waiting && !string.IsNullOrEmpty(last.text))EndAssistant();
                if (last.waiting && string.IsNullOrEmpty(last.text))
                {
                    messages.RemoveAt(messages.Count - 1);
                    if (last.root != null) Kill(last.root.gameObject);
                }
            }
            var m = Add(true, string.IsNullOrEmpty(message) ? "发送失败" : message, false);
            var btn = m.root.gameObject.AddComponent<Button>();
            btn.targetGraphic = m.bg;
            btn.onClick.AddListener(() => {
                if(messages.Count>0 && messages[messages.Count-1]==m)OnRetry?.Invoke();
            });
            m.retry = btn;
            m.label.color = UiTheme.Error;
            if (speech != null) speech.Hide();
        }

        public void Clear()
        {
            foreach (var m in messages) if (m.root != null) Kill(m.root.gameObject);
            messages.Clear();
            if (speech != null) speech.Hide();
        }

        public void Send()
        {
            var text = InputText;
            if (string.IsNullOrWhiteSpace(text)) return;
            // Keep a second draft intact while a stream owns the last bubble.
            if(Intercept?.Invoke(text)==true)return;
            AppendUser(text);
            InputText = "";
            lastActivity = Time.unscaledTime;
            OnSend?.Invoke(text);
        }

        public void TriggerSendForTest() { Send(); }

        /// <summary>按回车结束编辑才发送；点别处失焦不发。</summary>
        void OnEndEdit(string _)
        {
            bool enter = enterOverrideForTest ||
                         Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (!enter) return;
            Send();
            refocus = true;   // 下一帧把焦点还给输入框，可连续输入
        }

        bool enterOverrideForTest;
        bool refocus;

        /// <summary>测试：走真实的 InputField.onEndEdit 回车路径（编辑器里拿不到真实按键）。</summary>
        public void SimulateEnterForTest()
        {
            enterOverrideForTest = true;
            try { input.onEndEdit.Invoke(input.text); }
            finally { enterOverrideForTest = false; }
        }

        public bool IsBubbleVisibleForTest { get { return bubbleGroup.alpha > 0.5f; } }
        public RectTransform InputRectForTest { get { return (RectTransform)input.transform; } }
        public Button SendButtonForTest { get { return sendBtn; } }

        public void TriggerRetryForTest()
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].retry != null)
                {
                    messages[i].retry.onClick.Invoke();
                    return;
                }
            }
        }

        // ---------------- 布局 ----------------

        Bubble Add(bool assistant, string text, bool waiting)
        {
            var root = MakeRect(assistant ? "Assistant" : "User", bubbleArea);
            root.anchorMin = root.anchorMax = Vector2.zero;
            root.pivot = Vector2.zero;

            var img = root.gameObject.AddComponent<Image>();
            img.sprite = BubbleSprite();
            img.type = Image.Type.Sliced;
            img.color = assistant ? PanelBg : UserBg;

            // 角色气泡左侧 3px 竖线（"她在说话"）
            RectTransform leader = null;
            if (assistant)
            {
                leader = MakeRect("Leader", root);
                var barImg = leader.gameObject.AddComponent<Image>();
                barImg.color = new Color(UiTheme.Purple.r, UiTheme.Purple.g, UiTheme.Purple.b, 0.85f);
                barImg.raycastTarget = false;
                leader.anchorMin = leader.anchorMax = new Vector2(0f, 1f);
                leader.pivot = new Vector2(0f, 1f);
            }

            var label = MakeLabel("Text", root, UiFont(), 15, Ink);
            label.alignment = assistant ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
            label.supportRichText = false;
            label.lineSpacing = 1.15f;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;

            var m = new Bubble
            {
                user = !assistant,
                text = text,
                root = root,
                label = label,
                bg = img,
                leader = leader,
                waiting = waiting,
            };
            messages.Add(m);
            if (messages.Count > MaxStored)
            {
                var old = messages[0];
                messages.RemoveAt(0);
                if (old.root != null) Kill(old.root.gameObject);
            }
            Refresh(m);
            // 新气泡（含回复、错误）立刻可见：重置淡出计时，并把淡出中的气泡层拉回不透明
            lastActivity = Time.unscaledTime;
            if (bubbleGroup != null) bubbleGroup.alpha = 1f;
            return m;
        }

        void Refresh(Bubble m)
        {
            if (m.root == null) return;

            bool assistant = !m.user;
            float padL = assistant ? 19f : 12f;
            const float padR = 12f;
            float maxTextW = MaxBubbleWidth - padL - padR;

            m.label.alignment = m.user ? TextAnchor.UpperRight : TextAnchor.UpperLeft;

            var lr = m.label.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(0f, 1f);
            lr.pivot = new Vector2(0f, 1f);
            lr.sizeDelta = new Vector2(maxTextW, 20f);

            m.label.text = m.waiting && string.IsNullOrEmpty(m.text) ? "…" : WrapCjk(m.text, maxTextW, m.label.fontSize);

            float pw = Mathf.Min(Mathf.Ceil(m.label.preferredWidth)+1f, maxTextW);
            float w = Mathf.Clamp(pw + padL + padR, 60f, MaxBubbleWidth);
            lr.sizeDelta = new Vector2(w - padL - padR, 20f);

            float h = Mathf.Max(36f, Mathf.Ceil(m.label.preferredHeight) + 16f);
            lr.sizeDelta = new Vector2(w - padL - padR, h - 16f);

            m.root.sizeDelta = new Vector2(w, h);
            lr.anchoredPosition = new Vector2(padL, -7f);

            if (m.leader != null)
            {
                m.leader.sizeDelta = new Vector2(3f, h - 16f);
                m.leader.anchoredPosition = new Vector2(8f, -8f);
            }
            // Both streamed text and the final replacement of the waiting
            // marker can change the height. Reflow older bubbles immediately.
            LayoutBubbles();
        }

        /// <summary>
        /// 中文按字换行会在词中间断开。规则：一行 60% 之后若有全角标点，就在标点后断；
        /// 否则按字数断，但避免最后一行只剩 1 个字。宽度按"一个汉字 ≈ fontSize"估算。
        /// </summary>
        static string WrapCjk(string text, float maxWidth, int fontSize)
        {
            if (string.IsNullOrEmpty(text)) return "";
            float perChar = Mathf.Max(1f, fontSize);
            int maxChars = Mathf.Max(4, Mathf.FloorToInt(maxWidth / perChar));
            var sb = new System.Text.StringBuilder(text.Length + 8);

            foreach (var para in text.Split('\n'))
            {
                int start = 0;
                int remain = para.Length;
                while (remain > maxChars)
                {
                    int from = Mathf.FloorToInt(maxChars * 0.6f);
                    int cut = -1;
                    for (int i = maxChars - 1; i >= from; i--)
                    {
                        char c = para[start + i];
                        if ("，。？！；：、,.?!".IndexOf(c) >= 0) { cut = i + 1; break; }
                    }
                    if (cut < 0) cut = maxChars;
                    if (remain - cut == 1 && cut > 1) cut -= 1;
                    if (cut > 1 && char.IsHighSurrogate(para[start+cut-1]))cut--;   // 别让下一行只剩 1 个字
                    sb.Append(para, start, cut).Append('\n');
                    start += cut;
                    remain -= cut;
                }
                sb.Append(para, start, remain).Append('\n');
            }
            if (sb.Length > 0) sb.Length--;
            return sb.ToString();
        }

        void LayoutBubbles()
        {
            float y = 0f;
            int shown = 0;
            for (int i = messages.Count - 1; i >= 0 && shown < MaxVisible; i--, shown++)
            {
                var m = messages[i];
                m.root.gameObject.SetActive(true);
                m.root.anchoredPosition = new Vector2(m.user ? 360f - m.root.sizeDelta.x : 0f, y);
                y += m.root.sizeDelta.y;

                bool oldest = (messages.Count >= MaxVisible && i == messages.Count - MaxVisible);
                var lc = m.label.color;
                lc.a = oldest ? 0.6f : 1f;
                m.label.color = lc;

                // 同上一个人 6，换人 10
                bool same = i - 1 >= 0 && messages[i - 1].user == m.user;
                y += same ? 6f : 10f;
            }
            for (int i = 0; i < messages.Count - MaxVisible; i++)
                messages[i].root.gameObject.SetActive(false);
        }

        void Update()
        {
            // 回车发送在 onEndEdit 里；这里只负责发完把焦点还给输入框
            if (refocus && input != null)
            {
                refocus = false;
                input.ActivateInputField();
            }
            if(Editing&&!editingLast)editStarted=Time.unscaledTime;
            editingLast=Editing;
            ApplyState();
        }

        /// <summary>刷新输入栏/发送按钮/气泡的可见状态（编辑器出图也会手动调）。</summary>
        public void ApplyState()
        {
            if (input == null) return;

            bool focus = core != null && core.phase == Phase.Focus;
            // 专注态降到 0.55；悬停或正在输入时恢复
            bool awake = !focus || barHovered || input.isFocused;
            inputGroup.alpha = Mathf.MoveTowards(inputGroup.alpha, awake ? 1f : 0.55f, Time.unscaledDeltaTime * 4f);

            // 空输入：底 0.55 / 字 0.6；有内容：0.92 / 1.0（每帧取当前主题，换色即跟随）
            bool has = !string.IsNullOrWhiteSpace(input.text);
            sendImg.color = SendFill(has);
            sendLabel.color = SendInk(has);

            float idle = Time.unscaledTime - lastActivity;
            // 专注态也照常显示正在进行的对话（之前专注态一律 0，用户在专注时发消息永远看不到回复），
            // 只是闲置后淡出；有等待中的回复时不淡出
            bool pending = messages.Count > 0 && messages[messages.Count - 1].waiting;
            float target = (!pending && idle > FadeAfter) ? 0f : 1f;
            float step = Time.unscaledDeltaTime / FadeTime;
            bubbleGroup.alpha = Mathf.MoveTowards(bubbleGroup.alpha, target, step);
        }

        void EnsureSpeech()
        {
            if (speech != null) return;
            var canvas=Root.GetComponentInParent<Canvas>();
            speech = canvas && canvas.worldCamera
                ? SpeechBubble.Create((RectTransform)canvas.transform,canvas.worldCamera)
                : SpeechBubble.Create();
            speech.AttachTo(SpeechBubble.FindHead());
        }

        public void FollowActor(Transform actor)
        {
            EnsureSpeech();
            speech.AttachTo(SpeechBubble.HeadOf(actor));
        }

        // Project reports are ephemeral. They never enter the chat thread.
        internal void ProjectLine(string line)
        {
            if(string.IsNullOrEmpty(line)){if(speech)speech.Hide();return;}
            EnsureSpeech();
            speech.Show(line);
        }

        void SyncSpeech()
        {
            EnsureSpeech();
            if (speech == null) return;
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (messages[i].user) continue;
                var t = messages[i].waiting && string.IsNullOrEmpty(messages[i].text) ? "…" : messages[i].text;
                if (string.IsNullOrEmpty(t)) speech.Hide();
                else speech.Show(t);
                return;
            }
            speech.Hide();
        }

        void OnDestroy()
        {
            if (speech != null)
            {
                Kill(speech.gameObject);
                speech = null;
            }
        }

        class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public ChatPanel owner;
            public void OnPointerEnter(PointerEventData e) { if (owner != null) owner.barHovered = true; }
            public void OnPointerExit(PointerEventData e) { if (owner != null) owner.barHovered = false; }
        }

        // ---------------- 小工具 ----------------

        static void Kill(GameObject go)
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        static void AddHairline(RectTransform rt)
        {
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = UiTheme.Hairline;
            o.effectDistance = new Vector2(1f, -1f);
            o.useGraphicAlpha = false;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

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
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Font UiFont()
        {
            if (s_font != null) return s_font;
            s_font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 48);
            if (s_font == null) s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return s_font;
        }

        /// <summary>气泡专用小圆角（半径 10，36px 高也不会退化）。</summary>
        static Sprite BubbleSprite()
        {
            if (s_bubble != null) return s_bubble;
            const int S = 40, R = 10;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            float half = S * 0.5f - R;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - S * 0.5f) - half;
                    float qy = Mathf.Abs(y + 0.5f - S * 0.5f) - half;
                    float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - R;
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            s_bubble = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                     new Vector4(12, 12, 12, 12));
            return s_bubble;
        }

        static Sprite PanelSprite()
        {
            if (s_panel != null) return s_panel;
            const int S = 80, R = 20;            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            float half = S * 0.5f - R;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - S * 0.5f) - half;
                    float qy = Mathf.Abs(y + 0.5f - S * 0.5f) - half;
                    float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - R;
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            s_panel = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                    new Vector4(24, 24, 24, 24));
            return s_panel;
        }
    }
}
