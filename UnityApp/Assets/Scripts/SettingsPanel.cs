using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WhaleFocus.Ai;

namespace WhaleFocus
{
    /// <summary>
    /// 设置面板（Esc 开关）：专注/短休/长休分钟、每日目标、provider、API key、称呼。
    /// 保存即写存档 + KeyStore，并把新时长同步到 PomodoroCore（不重启）。
    /// 样式沿用 HudView：圆角 Sliced、1px 内描边、YaHei、1600×900 参考分辨率。
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        public const string ReleaseVersion = "0.9.7.1";

        [System.NonSerialized] public PomodoroStore store;
        [System.NonSerialized] public KeyStore keyStore;
        public WhaleFocusApp app;

        public InputField focusField, shortField, longField, goalField, keyField, preferredNameField;
        public Dropdown providerDropdown;
        ModelFields chat;
        Text planHint;
        bool editing;
        readonly Dictionary<string, ModelChoice> drafts = new Dictionary<string, ModelChoice>();
        public Button saveBtn, closeBtn;
        public Toggle ambientToggle;
        public GameObject panelRoot;
        Text status, qualityHint;
        readonly Button[] profiles = new Button[3];
        int quality;

        GameObject aboutRoot;
        bool InAbout => aboutRoot && aboutRoot.activeSelf;
        public bool IsShown => (panelRoot && panelRoot.activeSelf) || InAbout;

        /// <summary>任一设置面板开着（HudView 据此屏蔽 Space/S/R，打字不误触）。</summary>
        public static bool IsOpen => s_open != null && s_open.IsShown;
        static SettingsPanel s_open;

        static Color Ink => UiTheme.Ink;
        static Color Sub => UiTheme.Sub;
        static Color Dim => UiTheme.Dim;
        static Color PanelBg => UiTheme.PanelStrong;
        static Color FieldBg => UiTheme.Field;
        static Color ButtonInk => UiTheme.OnAccent;

        // 合法范围与默认值（越界回落到默认）
        static readonly SaveData Defaults = new SaveData();

        static Font s_font;
        static Sprite s_panel;

        int currentProvider;
        readonly Dictionary<string, string> pendingKeys = new Dictionary<string, string>();

        // ---------------- 建 UI ----------------

        public static SettingsPanel Create(Transform canvasRoot, PomodoroStore store, KeyStore keyStore, WhaleFocusApp app)
        {
            var go = new GameObject("Settings", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvasRoot, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var p = go.AddComponent<SettingsPanel>();
            p.store = store;
            p.keyStore = keyStore;
            p.app = app;
            p.BuildUi(rt);
            p.panelRoot.SetActive(false);
            p.ApplyGoalToHud();
            return p;
        }

        void BuildUi(RectTransform root)
        {
            PanelSprite();
            var font = UiFont();

            var panel = MakeRect("Panel", root);
            Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 638f));
            var bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = s_panel;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = UiTheme.PanelPpu;
            bg.color = PanelBg;
            bg.raycastTarget = true; // 挡住背后的 HUD 点击
            var o = panel.gameObject.AddComponent<Outline>();
            o.effectColor = UiTheme.Hairline;
            o.effectDistance = new Vector2(1f, -1f);
            o.useGraphicAlpha = false;
            panelRoot = panel.gameObject;

            var title = MakeLabel("Title", panel, font, 18, Ink, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            title.text = "设置   ·   WhaleFocus " + ReleaseVersion;
            status=MakeLabel("SaveStatus",panel,font,13,Ink,TextAnchor.MiddleRight);
            Stretch(status.rectTransform,279f,22f,32f,30f);
            Stretch(title.rectTransform, 32f, 22f, 32f, 30f);

            // 行距 46，行高 36
            const float top0 = 70f, pitch = 46f;
            focusField = NumberRow(panel, font, "专注", top0 + pitch * 0, "分钟  1–180");
            shortField = NumberRow(panel, font, "短休息", top0 + pitch * 1, "分钟  1–60");
            longField = NumberRow(panel, font, "长休息", top0 + pitch * 2, "分钟  1–60");
            goalField = NumberRow(panel, font, "每日目标", top0 + pitch * 3, "个番茄  1–32");

            RowLabel(panel, font, "陪伴角色", top0 + pitch * 4);
            providerDropdown = MakeDropdown(panel, font, top0 + pitch * 4, 180, 254, ProviderRegistry.All.Count);
            foreach (var p in ProviderRegistry.All)
            {
                // The service list and the appearance grid have different sort orders.
                int slot = System.Array.IndexOf(CastModel.Ids, p.id);
                string service = p.id == "deepseek" ? "DeepSeek" : p.id == "glm" ? "GLM" : p.displayName;
                string name = slot < 0 ? service : CastModel.Labels[slot];
                providerDropdown.options.Add(new Dropdown.OptionData(name == service ? name : name + " · " + service));
            }
            providerDropdown.SetValueWithoutNotify(0);
            providerDropdown.RefreshShownValue();
            providerDropdown.onValueChanged.AddListener(OnProviderChanged);
            planHint = MakeLabel("ProviderHint", panel, font, 13, Dim, TextAnchor.MiddleLeft);
            Stretch(planHint.rectTransform, 445, top0 + pitch * 4, 20, 36);

            RowLabel(panel, font, "API Key", top0 + pitch * 5);
            keyField = MakeInput(panel, font, "KeyField", new Vector2(180f, -(top0 + pitch * 5)), new Vector2(428f, 36f));
            keyField.contentType = InputField.ContentType.Password;
            keyField.asteriskChar = '•';
            keyField.characterLimit = 4096;
            keyField.placeholder.GetComponent<Text>().text = "未设置";

            float modelTop = top0 + pitch * 6;
            RowLabel(panel, font, "对话模型", modelTop);
            var effortLabel = MakeLabel("EffortLabel", panel, font, 15, Sub, TextAnchor.MiddleCenter);
            Stretch(effortLabel.rectTransform, 410, modelTop, 142, 36);
            effortLabel.text = "思考强度";
            chat = new ModelFields(panel, font, "Chat", modelTop, 180, 226, 502, 106);
            keyField.onValueChanged.AddListener(_ => ShowPlan());

            float nameTop = top0 + pitch * 7;
            RowLabel(panel, font, "怎么称呼你", nameTop);
            preferredNameField = MakeInput(panel, font, "PreferredNameField",
                new Vector2(180f, -nameTop), new Vector2(226f, 36f));
            preferredNameField.characterLimit = UserAddress.Limit;
            preferredNameField.placeholder.GetComponent<Text>().text = "留空使用“" + UserAddress.Default + "”";
            var nameHint = MakeLabel("PreferredNameHint", panel, font, 13, Dim, TextAnchor.MiddleLeft);
            Stretch(nameHint.rectTransform, 420, nameTop, 24, 36);
            nameHint.text = "所有角色共用，随消息发给模型";

            RowLabel(panel, font, "画质与功耗", 446f);
            var names=new[] { "节能", "均衡", "精致" };
            for (int i=0;i<profiles.Length;i++)
            {
                int choice=i;
                var btn=profiles[i]=MakeButton(panel,"Quality"+i,font,new Vector2(0,1),
                    new Vector2(180+146*i,-446),new Vector2(136,36),FieldBg,out var text);
                text.text=names[i]; text.fontSize=15;
                btn.onClick.AddListener(()=>SelectQuality(choice));
            }
            qualityHint=MakeLabel("QualityHint",panel,font,13,Dim,TextAnchor.MiddleLeft);
            Stretch(qualityHint.rectTransform,180,485,24,22);
            SelectQuality(DesktopQuality.Level);
            var ambientNote=MakeLabel("AmbientNote",panel,font,13,Dim,TextAnchor.MiddleLeft);
            Stretch(ambientNote.rectTransform,217,519,228,30);
            ambientNote.text="雨声与底噪  ·  F9 置顶";
            BuildAbout(root, panel, font);
            var credit=MakeButton(panel,"Credits",font,new Vector2(0,1),new Vector2(492,-516),
                new Vector2(116,36),FieldBg,out var creditText);
            creditText.text="制作与署名";
            creditText.fontSize=15;
            credit.onClick.AddListener(() =>
            {
                var path=System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","CREDITS.txt"));
                if (System.IO.File.Exists(path)) Application.OpenURL(new System.Uri(path).AbsoluteUri);
                else status.text="请查看随包的 CREDITS.txt";
            });
            var note=MakeLabel("Privacy",panel,font,13,Sub,TextAnchor.MiddleLeft);
            Stretch(note.rectTransform,32,572,342,42);
            note.text="本地陪伴免费，模型按服务商计费。\n联网天气可在左上角单独开启。";
            RowLabel(panel, font, "环境音", 516f);
            var switchRect = MakeRect("AmbientToggle", panel);
            Place(switchRect, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(180f, -522f), new Vector2(24f, 24f));
            var switchBg = switchRect.gameObject.AddComponent<Image>();
            switchBg.sprite = s_panel;
            switchBg.type = Image.Type.Sliced;
            switchBg.color = FieldBg;
            var mark = MakeRect("Check", switchRect);
            mark.anchorMin = Vector2.zero; mark.anchorMax = Vector2.one;
            mark.offsetMin = new Vector2(5f, 5f); mark.offsetMax = new Vector2(-5f, -5f);
            var check = mark.gameObject.AddComponent<Image>();
            check.color = UiTheme.Accent;
            check.raycastTarget = false;
            ambientToggle = switchRect.gameObject.AddComponent<Toggle>();
            ambientToggle.targetGraphic = switchBg;
            ambientToggle.graphic = check;
            ambientToggle.SetIsOnWithoutNotify(app != null && app.Ambient != null && app.Ambient.IsEnabled);
            ambientToggle.onValueChanged.AddListener(value =>
            {
                if (app != null && app.Ambient != null) app.Ambient.SetEnabled(value);
            });
            if (app != null && app.Ambient != null) app.Ambient.EnabledChanged += SyncAmbient;

            // 按钮：右对齐，关闭 120 在最右，保存 160 在左，间距 12
            closeBtn = MakeButton(panel, "Close", font, new Vector2(1f, 0f), new Vector2(-32f, 22f), new Vector2(120f, 40f),
                                  new Color(1f, 1f, 1f, 0.08f), out var closeLabel);
            closeLabel.text = "关闭";
            closeLabel.fontSize = 15;
            closeLabel.color = Sub;
            closeBtn.onClick.AddListener(Close);

            saveBtn = MakeButton(panel, "Save", font, new Vector2(1f, 0f), new Vector2(-32f - 120f - 12f, 22f), new Vector2(160f, 40f),
                                 UiTheme.Accent, out var saveLabel);
            saveLabel.text = "保存";
            saveLabel.fontSize = 17;
            saveLabel.fontStyle = FontStyle.Bold;
            saveLabel.color = ButtonInk;
            saveBtn.onClick.AddListener(() => { if(TrySave()) Close(); });
        }

        void SelectQuality(int id)
        {
            quality=id;
            for(int i=0;i<profiles.Length;i++){
                var b=profiles[i];
                b.image.color=i==quality?UiTheme.Accent:FieldBg;
                b.GetComponentInChildren<Text>(true).color=i==quality?ButtonInk:Ink;
            }
            qualityHint.text=$"前台 {DesktopQuality.FrameLimit(id,true,true)} 帧   ·   切窗 {DesktopQuality.FrameLimit(id,true,false)} 帧   ·   最小化暂停房间渲染";
        }

        InputField NumberRow(RectTransform panel, Font font, string label, float top, string unit)
        {
            RowLabel(panel, font, label, top);
            var f = MakeInput(panel, font, label + "Field", new Vector2(180f, -top), new Vector2(120f, 36f));
            f.contentType = InputField.ContentType.IntegerNumber;
            f.characterLimit = 4;
            var u = MakeLabel(label + "Unit", panel, font, 14, Dim, TextAnchor.MiddleLeft);
            Place(u.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(314f, -top), new Vector2(200f, 36f));
            u.text = unit;
            return f;
        }

        static void RowLabel(RectTransform panel, Font font, string text, float top)
        {
            var t = MakeLabel(text + "Label", panel, font, 15, Sub, TextAnchor.MiddleLeft);
            Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -top), new Vector2(140f, 36f));
            t.text = text;
        }

        static InputField MakeInput(RectTransform parent, Font font, string name, Vector2 pos, Vector2 size)
        {
            var rt = MakeRect(name, parent);
            Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s_panel;
            img.type = Image.Type.Sliced;
            img.color = FieldBg;

            var text = MakeLabel("Text", rt, font, 16, Ink, TextAnchor.MiddleLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.supportRichText = false;
            Fill(text.rectTransform, 12f, 0f);

            var ph = MakeLabel("Placeholder", rt, font, 15, Dim, TextAnchor.MiddleLeft);
            ph.fontStyle = FontStyle.Italic;
            Fill(ph.rectTransform, 12f, 0f);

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

        internal static Dropdown MakeDropdown(RectTransform panel, Font font, float top, float left, float width, int visibleRows = 7)
        {
            PanelSprite();
            var res = new DefaultControls.Resources { standard = s_panel, background = s_panel, inputField = s_panel, checkmark = null };
            var go = DefaultControls.CreateDropdown(res);
            var rt = (RectTransform)go.transform;
            rt.SetParent(panel, false);
            Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, -top), new Vector2(width, 36f));

            var dd = go.GetComponent<Dropdown>();
            var bg = go.GetComponent<Image>();
            bg.type = Image.Type.Sliced;
            bg.color = FieldBg;

            foreach (var t in go.GetComponentsInChildren<Text>(true))
            {
                t.font = font;
                t.color = Ink;
                t.fontSize = 16;
            }
            dd.captionText.alignment = TextAnchor.MiddleLeft;
            Fill(dd.captionText.rectTransform, 12f, 32f);

            // 箭头：用文字 ▾ 代替默认贴图
            var arrow = go.transform.Find("Arrow");
            if (arrow != null)
            {
                Object.DestroyImmediate(arrow.GetComponent<Image>());
                var at = arrow.gameObject.AddComponent<Text>();
                at.font = font; at.fontSize = 18; at.color = Sub; at.alignment = TextAnchor.MiddleCenter;
                at.text = "▾"; at.raycastTarget = false;
            }

            // 下拉模板：深色实底
            var template = dd.template;
            var tImg = template.GetComponent<Image>();
            if (tImg != null) { tImg.sprite = s_panel; tImg.type = Image.Type.Sliced; tImg.color = UiTheme.PanelStrong; }
            template.sizeDelta = new Vector2(template.sizeDelta.x, visibleRows * 32f + 8f);
            var sb = template.GetComponentInChildren<Scrollbar>(true);
            if (sb != null) { template.GetComponent<ScrollRect>().verticalScrollbar = null; Object.DestroyImmediate(sb.gameObject); }
            var vp = template.Find("Viewport") as RectTransform;
            if (vp != null) { vp.offsetMax = Vector2.zero; }
            var item = template.GetComponentInChildren<Toggle>(true);
            if (item != null)
            {
                var irt = (RectTransform)item.transform;
                irt.sizeDelta = new Vector2(irt.sizeDelta.x, 32f);
                var ib = item.targetGraphic as Image;
                if (ib != null) ib.color = new Color(1f, 1f, 1f, 0f);
                var ic = item.colors;
                ic.highlightedColor = new Color(1f, 1f, 1f, 0.08f);
                ic.normalColor = new Color(1f, 1f, 1f, 0f);
                item.colors = ic;
                var mark = item.graphic;
                if (mark != null) { mark.color = UiTheme.Cyan; ((Image)mark).sprite = null; ((RectTransform)mark.transform).sizeDelta = new Vector2(4f, 16f); }
            }
            var content = template.Find("Viewport/Content") as RectTransform;
            if (content != null) content.sizeDelta = new Vector2(content.sizeDelta.x, 32f);

            dd.options.Clear();
            return dd;
        }

        // ---------------- 行为 ----------------

        void Update()
        {
            if (WhaleFocus.Ai.ProjectAgent.Open) return;
            if (Application.isPlaying && Input.GetKeyDown(KeyCode.Escape))
            {
                if (InAbout) BackToSettings();
                else if (IsShown) Close();
                else if (!HudView.IsTyping() && !StatsPanel.IsOpen && !TodoPanel.IsOpen) {
                    var hud=GetComponentInParent<HudView>();
                    if (!hud || !hud.DismissRoomLayer()) Open();
                }
            }
        }

        void BuildAbout(RectTransform root, RectTransform panel, Font font)
        {
            var open = MakeButton(panel, "About", font, Vector2.up, new Vector2(416, -516),
                new Vector2(68, 36), FieldBg, out var label);
            label.text = "关于";
            label.fontSize = 15;

            // A sibling page keeps the settings form intact, including unsaved input.
            var card = MakeRect("AboutPage", root);
            aboutRoot = card.gameObject;
            Place(card, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(496, 474));
            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = s_panel;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = UiTheme.PanelPpu;
            bg.color = PanelBg;
            var border = card.gameObject.AddComponent<Outline>();
            border.effectColor = UiTheme.Hairline;
            border.effectDistance = new Vector2(1, -1);

            void Line(string id, string value, int size, Color color, float top, bool bold = false)
            {
                var text = MakeLabel(id, card, font, size, color, TextAnchor.MiddleCenter);
                text.text = value;
                if (bold) text.fontStyle = FontStyle.Bold;
                Stretch(text.rectTransform, 16, top, 16, size + 14);
            }
            void Heading(string id, string value, float top, float gap)
            {
                Line(id, value, 16, UiTheme.Ice, top, true);
                foreach (int side in new[] { -1, 1 })
                {
                    var rule = MakeRect(id + (side < 0 ? "Left" : "Right"), card);
                    float width = 186 - gap;
                    Place(rule, new Vector2(.5f, 1), Vector2.one * .5f,
                        new Vector2(side * (gap + width * .5f), -top - 15), new Vector2(width, 1));
                    rule.gameObject.AddComponent<Image>().color = UiTheme.Hairline;
                }
            }

            void Assistant(string id, string name, string service, int column)
            {
                var anchor = new Vector2(.5f, 1);
                var nickname = MakeLabel(id, card, font, 21, Ink, TextAnchor.MiddleCenter);
                nickname.text = name;
                nickname.fontStyle = FontStyle.Bold;
                Place(nickname.rectTransform, anchor, anchor, new Vector2(column * 138, -224), new Vector2(134, 34));
                var detail = MakeLabel(id + "Service", card, font, 15, Sub, TextAnchor.MiddleCenter);
                detail.text = service;
                Place(detail.rectTransform, anchor, anchor, new Vector2(column * 138, -258), new Vector2(134, 25));
            }

            Line("Title", "WhaleFocus", 30, Ink, 18, true);
            Line("Version", "桌面番茄钟    ·    Ver. " + ReleaseVersion, 15, Sub, 60);
            Heading("Studio", "Ucore 优可工作室", 105, 90);
            Line("Producer", "制作人    SoARCu9‘U7_N'A", 21, Ink, 141, true);
            Heading("Collaboration", "AI 协作", 188, 48);
            Assistant("Astra", "Astra", "Codex", -1);
            Assistant("Fish", "肥鱼", "DeepSeek", 0);
            Assistant("Claude", "小克", "Claude", 1);
            Heading("Thanks", "特别感谢", 304, 54);
            Line("Names", "海宝     ·     牛森     ·     山羊", 22, Ink, 342, true);
            var back = MakeButton(card, "BackToSettings", font, new Vector2(.5f, 0),
                new Vector2(0, 30), new Vector2(160, 40), UiTheme.Accent, out var backLabel);
            backLabel.text = "返回设置";
            backLabel.color = ButtonInk;
            backLabel.fontSize = 16;
            open.onClick.AddListener(() =>
            {
                if (providerDropdown != null) providerDropdown.Hide();
                chat.Hide();
                panelRoot.SetActive(false);
                aboutRoot.SetActive(true);
                aboutRoot.transform.SetAsLastSibling();
            });
            back.onClick.AddListener(BackToSettings);
            aboutRoot.SetActive(false);
        }

        void BackToSettings()
        {
            aboutRoot.SetActive(false);
            panelRoot.SetActive(true);
        }

        void SyncAmbient(bool value) { ambientToggle.SetIsOnWithoutNotify(value); }

        void OnDestroy()
        {
            if (app != null && app.Ambient != null) app.Ambient.EnabledChanged -= SyncAmbient;
            if (s_open == this) s_open = null;
        }

        public void Open()
        {
            if (InAbout) { BackToSettings(); return; }
            status.text=keyStore!=null && keyStore.ReadFailed?"密钥不可读，原文件已保留。请检查 Windows 账户":
                keyStore!=null && keyStore.Legacy?"保存后，旧密钥将升级为当前 Windows 账户加密":"密钥由当前 Windows 账户保护";
            SelectQuality(DesktopQuality.Level);
            LoadFromStores();
            s_open = this;
            panelRoot.SetActive(true);
            panelRoot.transform.SetAsLastSibling();
            transform.SetAsLastSibling();
        }

        public void Close()
        {
            if (providerDropdown != null) providerDropdown.Hide();
            chat.Hide();
            editing = false;
            drafts.Clear();
            aboutRoot.SetActive(false);
            pendingKeys.Clear();
            keyField.text="";
            panelRoot.SetActive(false);
            UiTheme.ApplySaved(store, app ? app.characterRoot : null);
            if (s_open == this) s_open = null;
        }

        public void Toggle() { if (IsShown) Close(); else Open(); }

        void LoadFromStores()
        {
            var d = store != null ? store.Data : Defaults;
            focusField.text = d.focusMinutes.ToString();
            shortField.text = d.shortBreakMinutes.ToString();
            longField.text = d.longBreakMinutes.ToString();
            goalField.text = d.dailyGoal.ToString();
            preferredNameField.text = UserAddress.Normalize(d.preferredName);
            pendingKeys.Clear();
            drafts.Clear();
            editing = false;
            if (store != null && ProviderRegistry.Find(d.providerId) != null) SelectProvider(d.providerId);
            else SelectProvider(currentProvider);
            editing = true;
        }

        /// <summary>按注册顺序选中某个 provider，并载入它的 key。</summary>
        public void SelectProvider(int index)
        {
            index = Mathf.Clamp(index, 0, ProviderRegistry.All.Count - 1);
            if (editing) CaptureDraft();
            providerDropdown.SetValueWithoutNotify(index);
            providerDropdown.RefreshShownValue();
            currentProvider = index;
            keyField.text = KeyFor(CurrentProviderId);
            if (!drafts.TryGetValue(CurrentProviderId, out var choice))
                choice = ModelChoice.Read(store?.Data?.models, ProviderRegistry.All[index]);
            chat.Bind(CurrentProviderId, choice.chatModel, choice.chatEffort);
            ShowPlan();
        }

        void ShowPlan()
        {
            bool plan = CurrentProviderId == "qwen" && keyField.text.Trim().StartsWith("sk-sp-", System.StringComparison.Ordinal);
            planHint.text = plan ? "Token Plan · 仅限 Agent" : "聊天与 Agent 共用密钥";
            chat.Enable(!plan);
        }

        void CaptureDraft()
        {
            pendingKeys[CurrentProviderId] = (keyField.text ?? "").Trim();
            var choice = ModelChoice.Read(store?.Data?.models, ProviderRegistry.All[currentProvider]);
            choice.chatModel = chat.Model;
            choice.chatEffort = chat.Effort;
            drafts[CurrentProviderId] = choice;
        }

        public void SelectProvider(string id)
        {
            for (int i = 0; i < ProviderRegistry.All.Count; i++)
                if (ProviderRegistry.All[i].id == id) { SelectProvider(i); return; }
        }

        public string CurrentProviderId => ProviderRegistry.All[currentProvider].id;

        void OnProviderChanged(int index)
        {
            // 切走前把正在编辑的 key 暂存，切回来还在；保存时一并写入
            SelectProvider(index);
            // 跟随服务时才预览。固定角色时，编辑其他服务的设置不换色。
            if (!app || !app.AppearancePinned) UiTheme.SetProvider(CurrentProviderId);
        }

        string KeyFor(string id)
        {
            if (pendingKeys.TryGetValue(id, out var k)) return k;
            return keyStore != null ? keyStore.Get(id) : "";
        }

        static int Parse(InputField f, int min, int max, int fallback)
        {
            if (f == null || !int.TryParse(f.text, out var v)) return fallback;
            return v < min || v > max ? fallback : v;
        }

        public void Save()=>TrySave();
        bool TrySave()
        {
            int focus = Parse(focusField, 1, 180, Defaults.focusMinutes);
            int sb = Parse(shortField, 1, 60, Defaults.shortBreakMinutes);
            int lb = Parse(longField, 1, 60, Defaults.longBreakMinutes);
            int goal = Parse(goalField, 1, 32, Defaults.dailyGoal);

            string preferredName = UserAddress.Normalize(preferredNameField.text);
            string currentKey = (keyField.text ?? "").Trim();
            CaptureDraft();
            foreach (var pair in pendingKeys)
            {
                if (ModelCatalog.Matches(pair.Key, pair.Value)) continue;
                status.text = ProviderRegistry.Find(pair.Key).displayName + " 的密钥与服务不匹配，请检查";
                return false;
            }
            var priorKeys = new Dictionary<string, string>();
            if(keyStore!=null){
                foreach (var id in pendingKeys.Keys) priorKeys[id] = keyStore.Get(id);
                try{keyStore.Apply(pendingKeys);}
                catch(System.Exception){
                    status.text=keyStore.ReadFailed?"密钥文件不可读，未覆盖。请检查 Windows 账户":"密钥保存失败，请检查账户和磁盘空间";
                    return false;
                }
            }
            if(store!=null){
                var d=store.Data;
                var old=(d.focusMinutes,d.shortBreakMinutes,d.longBreakMinutes,d.dailyGoal,d.providerId,d.preferredName);
                d.focusMinutes=focus;d.shortBreakMinutes=sb;d.longBreakMinutes=lb;
                d.dailyGoal=goal;d.providerId=CurrentProviderId;
                d.preferredName=preferredName;
                var previousModels = d.models;
                d.models = new List<ModelChoice>(previousModels ?? new List<ModelChoice>());
                foreach (var choice in drafts.Values)
                {
                    var saved = ModelChoice.Read(previousModels, ProviderRegistry.Find(choice.providerId));
                    saved.chatModel = choice.chatModel;
                    saved.chatEffort = choice.chatEffort;
                    saved.Put(d.models);
                }
                if(!store.TrySave()){
                    d.models = previousModels;
                    (d.focusMinutes,d.shortBreakMinutes,d.longBreakMinutes,d.dailyGoal,d.providerId,d.preferredName)=old;
                    try { keyStore?.Apply(priorKeys); }
                    catch (System.Exception) { status.text="设置写入失败，请重新核对已保存的密钥"; return false; }
                    status.text="设置未保存，请检查磁盘空间和写入权限";
                    return false;
                }
            }

            pendingKeys.Clear();
            drafts.Clear();
            // The name was saved independently of quality and provider changes.
            if (app != null && app.ai != null) app.ai.SetPreferredName(preferredName);
            preferredNameField.text = preferredName;

            try { DesktopQuality.Set(quality); }
            catch(PlayerPrefsException){status.text="画质偏好保存失败，请检查系统权限";return false;}
            // provider 立即生效（换人 = 清空当前对话）；没换且 key 没变就不打断对话
            if (app != null)
            {
                var pc = ProviderRegistry.All[currentProvider];
                var cfg = app.config;
                bool changed = cfg == null || cfg.providerId != pc.id || cfg.baseUrl != pc.baseUrl || cfg.apiKey != currentKey;
                if (changed) app.ApplyProvider(pc, currentKey);
                else ModelChoice.Read(store?.Data?.models, pc).Apply(cfg);
            }
            UiTheme.ApplySaved(store, app ? app.characterRoot : null);

            // 时长立即生效：正在跑的那一段保留剩余时间，下一段起按新时长
            var core = app != null ? app.Core : null;
            if (core != null)
            {
                core.SetPreset(focus,sb,lb);
            }
            ApplyGoalToHud();

            // 回显规整后的数值
            focusField.text = focus.ToString();
            shortField.text = sb.ToString();
            longField.text = lb.ToString();
            goalField.text = goal.ToString();
            return true;
        }

        void ApplyGoalToHud()
        {
            var hud = GetComponentInParent<HudView>();
            if (hud == null || store == null) return;
            hud.dailyGoal = store.Data.dailyGoal;
            if (hud.core != null) hud.Refresh(true);
        }

        // ---------------- 小工具（与 HudView 同款） ----------------

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt, float left, float top, float right, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static void Fill(RectTransform rt, float left, float right)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, 0f);
            rt.offsetMax = new Vector2(-right, 0f);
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

        static Button MakeButton(RectTransform parent, string name, Font font, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, out Text label)
        {
            var rt = MakeRect(name, parent);
            Place(rt, anchor, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s_panel;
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
            var lr = label.rectTransform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
            lr.offsetMin = Vector2.zero; lr.offsetMax = Vector2.zero;
            return btn;
        }

        internal static Font UiFont()
        {
            if (s_font != null) return s_font;
            s_font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 48);
            if (s_font == null)
                s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return s_font;
        }

        internal static Sprite PanelSprite()
        {
            if (s_panel != null) return s_panel;
            const int S = 80, R = 20;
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
            s_panel = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                    new Vector4(24, 24, 24, 24));
            return s_panel;
        }
    }
}
