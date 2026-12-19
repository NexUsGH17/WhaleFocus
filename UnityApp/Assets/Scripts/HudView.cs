using System;
using UnityEngine;
using UnityEngine.UI;

namespace WhaleFocus
{
    /// <summary>
    /// HUD（WO-028，结构按 docs/reference/mockup_astra.png 的右列卡片栈）：
    ///   右列  312 宽、右边距 24、卡间距 12，自上而下：
    ///         天气卡（时段 + 本地天气 / 时钟 + 日期）
    ///         番茄钟主卡（标题 + 第 N 轮 / 150 圆环 + 数字 + 阶段 / 开始·重置 / N 分钟专注·N 分钟休息）
    ///         今日完成番茄卡（今日 n / goal + 进度条 + 斜体小字）
    ///         快速设置卡（时长和任务可编辑，城市自动显示）
    ///         图标坞（聊天 / 待办 / 统计 / 设置）
    ///   左上  紧凑计时器和面板开关；左下  对话栏随介绍卡移动
    ///   全屏  海军蓝暗角
    /// 只读 PomodoroCore，不自己算时间；所有数字每帧从状态机取。
    /// </summary>
    public partial class HudView : MonoBehaviour
    {
        public PomodoroCore core;
        public int dailyGoal = 8;

        public Text timerText, phaseText, todayText, roundText, primaryLabel, noticeText;
        public Image ringFill, ringBack;
        public Button primaryBtn, skipBtn, resetBtn;
        public Image[] roundDots = new Image[4];

        // 右列卡片栈几何（参考分辨率 1600×900）
        public const float ColW = 312f, Edge = 24f, Gap = 12f, Pad = 16f;
        public const float WeatherH = 60f, TimerH = 308f, TodayH = 88f, QuickH = 212f, DockH = 48f;
        const float RingSize = 150f, GlowSize = 186f;
        public const float IntroW = 360f, IntroH = 76f;

        static Font s_font, s_icons;
        static Sprite s_panel, s_panelStroke, s_circle, s_ring, s_ringGrad, s_glow, s_stroke, s_vignette;

        float noticeAlpha;
        int lastCompleted = -1;
        int lastSec = int.MinValue;
        bool lastRunning;
        int lastClockMinute = -1;

        Image todayBg, primaryBg, focusChipEdge, breakChipEdge;
        Image vignetteImg, glowImg;

        static UiPalette s_spritePalette;
        RectTransform todayFill;
        Text primaryGlyph, dateText, clockText, ampmText, roundLabel, focusChipText, breakChipText;
        InputField qsFocus, qsBreak, qsTask;
        Text taskHint, introTitle, introTask;
        bool focusEdited, breakEdited, taskEdited;
        WeatherView weather;

        // Segoe Fluent Icons / MDL2 码位
        const string GlyphPlay = "\uE768", GlyphPause = "\uE769", GlyphNext = "\uE893", GlyphReset = "\uE72C";
        const string GlyphSettings = "\uE713", GlyphStats = "\uE9D2", GlyphTodo = "\uE9D5", GlyphChat = "\uE8BD";
        const string GlyphTimer = "\uE916", GlyphStar = "\uE734", GlyphCloud = "\uE753";

        // ---------------- 建 UI ----------------

        public static HudView Create(Canvas canvas)
        {
            var hud = canvas.gameObject.GetComponent<HudView>();
            if (hud == null) hud = canvas.gameObject.AddComponent<HudView>();
            hud.BuildUi(canvas.transform);
            return hud;
        }

        void BuildUi(Transform root)
        {
            // 环渐变 / 柔光 / 暗角的颜色烘在贴图里：色板变了就重烘
            if (s_spritePalette != UiTheme.Current) { s_ringGrad = s_glow = s_vignette = null; }
            s_spritePalette = UiTheme.Current;
            s_panel = PanelSprite();
            s_panelStroke = PanelStrokeSprite();
            s_circle = CircleSprite();
            s_ring = RingSprite(false);
            s_ringGrad = RingSprite(true);
            s_glow = GlowSprite();
            s_stroke = StrokeSprite();
            s_vignette = VignetteSprite();
            var font = UiFont();
            var icons = IconFont();

            // 暗角：最底层，铺满
            var vig = vignetteImg = MakeImage("Vignette", root, s_vignette, Color.white);
            Fill(vig.rectTransform);

            float y = Edge;
            BuildWeather(Card("WeatherCard", root, y, WeatherH), font, icons); y += WeatherH + Gap;
            BuildTimer(Card("TimerPanel", root, y, TimerH), font, icons); y += TimerH + Gap;
            BuildToday(Card("TodayPanel", root, y, TodayH), font, icons); y += TodayH + Gap;
            BuildQuick(Card("QuickSettings", root, y, QuickH), font, icons); y += QuickH + Gap;
            BuildDock(Card("IconDock", root, y, DockH), font, icons);

            BuildIntro(root, font);
            BuildMiniClock(root,font);

            // 顶部提示
            noticeText = MakeLabel("Notice", root, font, 18, UiTheme.Ink, TextAnchor.MiddleCenter);
            Place(noticeText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -89f), new Vector2(520f, 34f));
            AddShadow(noticeText);
            noticeText.text = "";
            var nc = noticeText.color; nc.a = 0f; noticeText.color = nc;

            UiTheme.Changed += OnThemeChanged;
            ApplyThemeExtras();
            Refresh(true);
        }

        void OnDestroy() { DisconnectMusic(); UiTheme.Changed -= OnThemeChanged; }

        /// <summary>WO-040：普通 Graphic 由 UiTheme 统一重着色；这里补烘焙贴图、富文本和动态色。</summary>
        void OnThemeChanged()
        {
            if (this == null) { UiTheme.Changed -= OnThemeChanged; return; }
            if (s_spritePalette != UiTheme.Current)
            {
                s_ringGrad = s_glow = s_vignette = null;
                s_spritePalette = UiTheme.Current;
            }
            if (ringFill != null) ringFill.sprite = RingSprite(true);
            if (glowImg != null) glowImg.sprite = GlowSprite();
            if (vignetteImg != null) vignetteImg.sprite = VignetteSprite();
            ApplyThemeExtras();
            Refresh(true);
        }

        void ApplyThemeExtras()
        {
            miniProgress.sprite = RingSprite(true);
            SyncVignette();
            miniAction.color = UiTheme.OnColor(UiTheme.Ice);
            if (noticeText != null)
            {
                var c = UiTheme.Current.isLight ? UiPalette.Default.text : UiTheme.Ink;
                c.a = noticeText.color.a;
                noticeText.color = c;
            }
        }

        /// <summary>右列一张卡：右上锚定，圆角 14 底 + 1px 描边。</summary>
        static RectTransform Card(string name, Transform root, float top, float height)
        {
            var rt = MakeRect(name, root);
            Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Edge, -top), new Vector2(ColW, height));
            Skin(rt, UiTheme.CardBg, UiTheme.CardRadius);
            return rt;
        }

        /// <summary>圆角底 + 描边（描边是子物体，返回底图）。</summary>
        static Image Skin(RectTransform rt, Color bg, float radius, Color? edge = null)
        {
            var img = Paint(rt, bg);
            img.pixelsPerUnitMultiplier = 20f / radius;
            var e = MakeImage("Edge", rt, s_panelStroke, edge ?? UiTheme.CardEdge);
            e.type = Image.Type.Sliced;
            e.pixelsPerUnitMultiplier = 20f / radius;
            Fill(e.rectTransform);
            return img;
        }

        /// <summary>卡内坐标：从卡片左上角量 x/y（向下为正）。</summary>
        static T At<T>(T c, float x, float y, float w, float h) where T : Component
        {
            Place((RectTransform)c.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
            return c;
        }

        Text CardTitle(RectTransform card, Font font, Font icons, string glyph, string title)
        {
            var ic = At(MakeLabel("TitleIcon", card, icons, 14, UiTheme.Ice, TextAnchor.MiddleLeft), Pad, Pad, 20f, 22f);
            ic.text = glyph;
            var t = At(MakeLabel("Title", card, font, 15, UiTheme.Body, TextAnchor.MiddleLeft), Pad + 22f, Pad, 180f, 22f);
            t.fontStyle = FontStyle.Bold;
            t.text = title;
            return t;
        }

        void BuildWeather(RectTransform card, Font font, Font icons)
        {
            var ic = At(MakeLabel("DayNight", card, font, 18, UiTheme.Ice, TextAnchor.MiddleLeft), Pad, 10f, 24f, 40f);
            ampmText = At(MakeLabel("Period", card, font, 15, UiTheme.Body, TextAnchor.MiddleLeft), Pad + 28f, 10f, 140f, 20f);
            ampmText.fontStyle = FontStyle.Bold;
            var sub = At(MakeLabel("Weather", card, font, 12, UiTheme.Secondary, TextAnchor.MiddleLeft), Pad + 28f, 31f, 128f, 18f);
            clockText = At(MakeLabel("Clock", card, font, 18, UiTheme.Body, TextAnchor.MiddleRight), ColW - Pad - 120f, 8f, 120f, 24f);
            clockText.fontStyle = FontStyle.Bold;
            dateText = At(MakeLabel("Date", card, font, 12, UiTheme.Secondary, TextAnchor.MiddleRight), ColW - Pad - 120f, 31f, 120f, 18f);
            weather = card.gameObject.AddComponent<WeatherView>();
            weather.Initialize(sub, ic);
            FitPanelText(sub); WeatherLink(card);
        }

        /// <summary>番茄钟主卡。</summary>
        void BuildTimer(RectTransform card, Font font, Font icons)
        {
            CardTitle(card, font, icons, GlyphTimer, "番茄钟");
            roundLabel = At(MakeLabel("Round", card, font, 12, UiTheme.Secondary, TextAnchor.MiddleRight), ColW - Pad - 100f, Pad, 100f, 22f);

            // 环心（卡内坐标）
            float ringTop = Pad + 22f + 12f;
            var center = new Vector2(ColW * 0.5f, -(ringTop + RingSize * 0.5f));
            T AtCenter<T>(T c, Vector2 offset, Vector2 size) where T : Component
            {
                Place((RectTransform)c.transform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), center + offset, size);
                return c;
            }

            glowImg = AtCenter(MakeImage("RingGlow", card, s_glow, new Color(1f, 1f, 1f, 0.9f)), Vector2.zero, new Vector2(GlowSize, GlowSize));
            AtCenter(MakeImage("Disc", card, s_circle, new Color(6 / 255f, 12 / 255f, 28 / 255f, 0.45f)), Vector2.zero, new Vector2(RingSize - 8f, RingSize - 8f));
            ringBack = AtCenter(MakeImage("RingBack", card, s_ring, new Color(UiTheme.Blue.r, UiTheme.Blue.g, UiTheme.Blue.b, 0.16f)), Vector2.zero, new Vector2(RingSize, RingSize));

            ringFill = AtCenter(MakeImage("RingFill", card, s_ringGrad, Color.white), Vector2.zero, new Vector2(RingSize, RingSize));
            ringFill.type = Image.Type.Filled;
            ringFill.fillMethod = Image.FillMethod.Radial360;
            ringFill.fillOrigin = (int)Image.Origin360.Top;
            ringFill.fillClockwise = true;
            ringFill.fillAmount = 1f;

            timerText = AtCenter(MakeLabel("TimerText", card, font, 36, UiTheme.Body, TextAnchor.MiddleCenter), new Vector2(0f, 12f), new Vector2(140f, 44f));
            timerText.fontStyle = FontStyle.Bold;
            AddShadow(timerText);
            phaseText = AtCenter(MakeLabel("PhaseText", card, font, 13, UiTheme.Secondary, TextAnchor.MiddleCenter), new Vector2(0f, -22f), new Vector2(120f, 18f));

            for (int i = 0; i < roundDots.Length; i++)
                roundDots[i] = AtCenter(MakeImage("Dot" + i, card, s_circle, UiTheme.Track), new Vector2((i - 1.5f) * 10f, -42f), new Vector2(5f, 5f));

            // 两排按钮：开始 / 重置；N 分钟专注 / N 分钟休息（后者 = 跳过）
            float row1 = ringTop + RingSize + 16f, row2 = row1 + 38f + 8f;
            float colW = (ColW - Pad * 2f - 8f) * 0.5f, col2 = Pad + colW + 8f;

            var p = MakeButton(card, "Primary", font, Pad, row1, colW, 38f, UiTheme.Ice, null, out primaryLabel, 14);
            primaryBtn = p; primaryBg = p.GetComponent<Image>();
            primaryLabel.fontStyle = FontStyle.Bold;
            primaryGlyph = MakeLabel("Glyph", p.transform, icons, 12, UiTheme.OnColor(UiTheme.Ice), TextAnchor.MiddleCenter);
            primaryBtn.onClick.AddListener(PressPrimary);

            resetBtn = MakeButton(card, "Reset", font, col2, row1, colW, 38f, UiTheme.ButtonBg, UiTheme.CardEdge, out var resetText, 14);
            resetText.text = "重置";
            resetText.rectTransform.offsetMin = new Vector2(14f, 0f);
            var rg = At(MakeLabel("Glyph", resetBtn.transform, icons, 12, UiTheme.Body, TextAnchor.MiddleCenter), colW * 0.5f - 30f, 0f, 20f, 38f);
            rg.text = GlyphReset;
            resetBtn.onClick.AddListener(PressReset);

            var fc = MakeChip(card, "FocusChip", font, Pad, row2, colW, out focusChipText, out focusChipEdge);
            fc.raycastTarget = false;
            skipBtn = MakeButton(card, "Skip", font, col2, row2, colW, 30f, new Color(1f, 1f, 1f, 0f), null, out breakChipText, 13);
            var se = MakeChip(skipBtn.GetComponent<RectTransform>(), "Chip", font, 0f, 0f, colW, out _, out breakChipEdge);
            se.raycastTarget = false;
            se.transform.SetAsFirstSibling();
            skipBtn.onClick.AddListener(PressSkip);
        }

        /// <summary>胶囊按钮：圆角 = 高/2，文字居中。edge 为 null 时不描边。</summary>
        static Button MakeButton(RectTransform parent, string name, Font font, float x, float y, float w, float h, Color bg, Color? edge, out Text label, int size)
        {
            var rt = MakeRect(name, parent);
            At(rt, x, y, w, h);
            var img = edge.HasValue ? Skin(rt, bg, h * 0.5f, edge.Value) : Paint(rt, bg);
            img.pixelsPerUnitMultiplier = 20f / (h * 0.5f);
            img.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            SetButtonTint(btn);
            label = MakeLabel("Label", rt, font, size, UiTheme.Body, TextAnchor.MiddleCenter);
            Fill(label.rectTransform);
            return btn;
        }

        /// <summary>小胶囊（30 高）：淡底 + 描边，返回底图；描边图另给出去做高亮。</summary>
        static Image MakeChip(RectTransform parent, string name, Font font, float x, float y, float w, out Text label, out Image edge)
        {
            var rt = MakeRect(name, parent);
            At(rt, x, y, w, 30f);
            var img = Skin(rt, new Color(127 / 255f, 178 / 255f, 1f, 0.07f), 15f);
            edge = rt.Find("Edge").GetComponent<Image>();
            label = MakeLabel("Label", rt, font, 13, UiTheme.Body, TextAnchor.MiddleCenter);
            Fill(label.rectTransform);
            return img;
        }

        void BuildToday(RectTransform card, Font font, Font icons)
        {
            todayBg = card.GetComponent<Image>();
            CardTitle(card, font, icons, GlyphStar, "完成番茄");
            todayText = At(MakeLabel("TodayText", card, font, 17, UiTheme.Body, TextAnchor.MiddleRight), ColW - Pad - 140f, Pad, 140f, 22f);
            todayText.fontStyle = FontStyle.Bold;

            var track = At(Paint(MakeRect("Track", card), new Color(127 / 255f, 178 / 255f, 1f, 0.14f)), Pad, 46f, ColW - Pad * 2f, 4f);
            track.pixelsPerUnitMultiplier = 10f;
            var fill = Paint(MakeRect("Fill", track.transform), UiTheme.Ice);
            fill.pixelsPerUnitMultiplier = 10f;
            todayFill = fill.rectTransform;
            todayFill.anchorMin = Vector2.zero; todayFill.anchorMax = new Vector2(0f, 1f);
            todayFill.offsetMin = todayFill.offsetMax = Vector2.zero;

            roundText = At(MakeLabel("RoundText", card, font, 12, UiTheme.Secondary, TextAnchor.MiddleLeft), Pad, 58f, ColW - Pad * 2f, 18f);
            roundText.fontStyle = FontStyle.Italic;
        }

        void BuildQuick(RectTransform card, Font font, Font icons)
        {
            CardTitle(card, font, icons, GlyphSettings, "快速设置");
            float colW = (ColW - Pad * 2f - 8f) * 0.5f, col2 = Pad + colW + 8f;
            Text Field(string name, string caption, float x, float y)
            {
                var cap = At(MakeLabel(name + "Cap", card, font, 11, UiTheme.Secondary, TextAnchor.MiddleLeft), x, y, colW, 14f);
                cap.text = caption;
                var rt = MakeRect(name, card);
                At(rt, x, y + 16f, colW, 30f);
                Skin(rt, UiTheme.FieldBg, 8f);
                var t = MakeLabel("Value", rt, font, 13, UiTheme.Body, TextAnchor.MiddleLeft);
                Fill(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(10f, 0f);
                t.rectTransform.offsetMax = new Vector2(-8f, 0f);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                return t;
            }
            InputField Edit(string name,string caption,float x,float y,bool numeric)
            {
                var label=Field(name,caption,x,y);
                var go=label.transform.parent.gameObject;
                var bg=go.GetComponent<Image>();
                bg.raycastTarget=true;
                label.supportRichText=label.raycastTarget=false;
                label.horizontalOverflow=HorizontalWrapMode.Overflow;
                var input=go.AddComponent<InputField>();
                input.targetGraphic=bg;
                input.textComponent=label;
                input.lineType=InputField.LineType.SingleLine;
                if(numeric)input.contentType=InputField.ContentType.IntegerNumber;
                input.characterLimit=numeric?3:40;
                return input;
            }
            qsFocus=Edit("FocusField","专注时长（分钟）",Pad,46f,true);
            qsBreak=Edit("BreakField","短休息（分钟）",col2,46f,true);
            qsTask=Edit("TaskField","当前任务",Pad,102f,false);
            taskHint=MakeLabel("Hint",qsTask.transform,font,12,UiTheme.Secondary,TextAnchor.MiddleLeft);
            Fill(taskHint.rectTransform);
            taskHint.rectTransform.offsetMin=new Vector2(10,0);
            taskHint.rectTransform.offsetMax=new Vector2(-8,0);
            taskHint.supportRichText=taskHint.raycastTarget=false;
            taskHint.horizontalOverflow=HorizontalWrapMode.Wrap;
            taskHint.verticalOverflow=VerticalWrapMode.Truncate;
            qsTask.placeholder=taskHint;
            qsFocus.onValueChanged.AddListener(_=>focusEdited=true);
            qsBreak.onValueChanged.AddListener(_=>breakEdited=true);
            qsTask.onValueChanged.AddListener(_=>taskEdited=true);
            var city=Field("CityField","地点与天气 · 点击修改",col2,102f);
            FitPanelText(city); WeatherLink((RectTransform)city.transform.parent);
            weather.BindCity(city);

            var save=MakeButton(card,"SaveQuick",font,Pad,160f,colW,36f,UiTheme.ButtonBg,UiTheme.CardEdge,out var st,13);
            st.text="保存设置";
            save.onClick.AddListener(SaveQuick);
            var more=MakeButton(card,"OpenSettings",font,col2,160f,colW,36f,UiTheme.ButtonBg,UiTheme.CardEdge,out var mt,13);
            mt.text="更多设置";
            more.onClick.AddListener(()=>FindAnyObjectByType<SettingsPanel>()?.Open());
        }

        /// <summary>图标坞：一行四格，图标 + 小字（原右缘圆钮栏收进卡片栈底部）。</summary>
        void BuildDock(RectTransform card, Font font, Font icons)
        {
            var defs = new (string name, string glyph, string label, Action click)[]
            {
                ("Chat", GlyphChat, "聊天", FocusChat),
                ("Todo", GlyphTodo, "待办", () => FindAnyObjectByType<TodoPanel>()?.Toggle()),
                ("Stats", GlyphStats, "统计", () => FindAnyObjectByType<StatsPanel>()?.Toggle()),
                ("Settings", GlyphSettings, "设置", () => FindAnyObjectByType<SettingsPanel>()?.Toggle()),
            };
            float cell = (ColW - 12f) / defs.Length;
            for (int i = 0; i < defs.Length; i++)
            {
                var btn = MakeButton(card, "Icon" + defs[i].name, font, 6f + cell * i + 3f, 6f, cell - 6f, 36f, new Color(1f, 1f, 1f, 0f), null, out var lbl, 12);
                lbl.text = defs[i].label;
                lbl.color = UiTheme.Secondary;
                lbl.rectTransform.offsetMin = new Vector2(20f, 0f);
                var g = At(MakeLabel("Glyph", btn.transform, icons, 15, UiTheme.Body, TextAnchor.MiddleCenter), (cell - 6f) * 0.5f - 26f, 0f, 20f, 36f);
                g.text = defs[i].glyph;
                var click = defs[i].click;
                btn.onClick.AddListener(() => click());
            }
        }

        // Keep WeatherView running and exclude hidden buttons from navigation.
        const string FadePreference="room.immersive";
        bool immersive;
        float stillFor, visibility=1;
        Vector3 lastPointer;
        CanvasGroup stripFade;
        CanvasGroup chatFade;
        bool cleanRoom;
        bool MenuOpen => Dressing || (musicMenu && musicMenu.gameObject.activeSelf) ||
            (weatherMenu && weatherMenu.gameObject.activeSelf) ||
            (appearanceMenu && appearanceMenu.gameObject.activeSelf) ||
            (timerMenu && timerMenu.gameObject.activeSelf) ||
            (companionMenu && companionMenu.gameObject.activeSelf);

        // Esc dismisses the player first, then leaves the clean room. A single
        // owner in SettingsPanel prevents opening settings on that same key.
        internal bool DismissRoomLayer()
        {
            if (MenuOpen) { ClosePopups(); return true; }
            if (!cleanRoom) return false;
            ToggleCleanRoom();
            return true;
        }

        void ToggleCleanRoom()
        {
            bool hide=!cleanRoom && !atHeadphones;
            ClosePopups();
            cleanRoom=hide;
            stillFor=0;
            SetRoomVisibility(hide?0:1);
        }

        void SetRoomVisibility(float value)
        {
            visibility=value;
            void Show(CanvasGroup group,float alpha) {
                if (!group) return;
                group.alpha=alpha;
                group.interactable=group.blocksRaycasts=alpha>.05f;
            }
            Show(stripFade,value);
            Show(chatFade,value);
            foreach(var group in details) Show(group,expanded?value:0);
        }

        void UpdateImmersion()
        {
            if(Dressing){if(!Mathf.Approximately(previewAspect,dressingCamera.aspect))FrameEquipment();return;}
            if(!stripFade)return;
            bool busy=SettingsPanel.IsOpen || StatsPanel.IsOpen || TodoPanel.IsOpen || Ai.ProjectAgent.Open || IsTyping();
            if (busy) {
                cleanRoom=false;
                if (atHeadphones) CloseMusic();
            }
            var pointer=Input.mousePosition;
            bool awake=!immersive || pointer!=lastPointer || Input.anyKey || Input.mouseScrollDelta.sqrMagnitude>0
                || MenuOpen || busy;
            lastPointer=pointer;
            stillFor=awake?0:stillFor+Time.unscaledDeltaTime;
            float next=cleanRoom || atHeadphones ? 0 : stillFor<5 ? 1 :
                Mathf.MoveTowards(visibility,0,Time.unscaledDeltaTime*1.4f);
            if(visibility!=next)SetRoomVisibility(next);
        }

        const string PanelPreference = "room.expanded";
        CanvasGroup[] details;
        Text timerInfo, timerChain, timerEnd;
        RectTransform timerMenu, companionMenu;
        float confirmEnd=-10f;
        Text miniClock, miniAction, miniPhase, panelLabel;
        Image miniProgress;
        bool expanded;
        RectTransform chatRoot;

        internal void PositionChat(RectTransform chat)
        {
            chatRoot=chat;
            if (!chat.TryGetComponent(out chatFade)) chatFade=chat.gameObject.AddComponent<CanvasGroup>();
            chat.anchoredPosition=new Vector2(Edge,Edge+(expanded ? IntroH+Gap : 0));
        }

        internal Action<Ai.AiService,PomodoroCore> bindCompanion;

        void BuildMiniClock(Transform root, Font font)
        {
            string[] names={"WeatherCard","TimerPanel","TodayPanel","QuickSettings","IconDock","IntroCard"};
            details=new CanvasGroup[names.Length];
            for(int i=0;i<names.Length;i++)
                details[i]=root.Find(names[i]).gameObject.AddComponent<CanvasGroup>();

            var strip=MakeRect("RoomControls",root);
            stripFade=strip.gameObject.AddComponent<CanvasGroup>();
            immersive=PlayerPrefs.GetInt(FadePreference,1)!=0;
            Place(strip, Vector2.up, Vector2.up, new Vector2(Edge,-Edge), new Vector2(334,54));
            Skin(strip,UiTheme.CardBg,23);
            var ring=At(MakeImage("ProgressTrack",strip,s_ring,UiTheme.Track),12,10,34,34);
            miniProgress=MakeImage("Progress",ring.transform,s_ringGrad,Color.white);
            Fill(miniProgress.rectTransform);
            miniProgress.type=Image.Type.Filled;
            miniProgress.fillMethod=Image.FillMethod.Radial360;
            miniProgress.fillOrigin=(int)Image.Origin360.Top;
            miniClock=At(MakeLabel("Time",strip,font,22,UiTheme.Body,TextAnchor.MiddleCenter),50,4,78,26);
            miniClock.fontStyle=FontStyle.Bold;
            miniPhase=At(MakeLabel("Phase",strip,font,12,UiTheme.Secondary,TextAnchor.MiddleCenter),50,30,78,17);
            var primary=MakeButton(strip,"PlayPause",font,132,8,64,38,UiTheme.Ice,null,out miniAction,14);
            primary.onClick.AddListener(PressPrimary);
            var toggle=MakeButton(strip,"TogglePanel",font,198,8,63,38,Color.clear,null,out panelLabel,14);
            toggle.onClick.AddListener(ToggleDetails);
            var companion=MakeButton(strip,"Companion",font,261,8,65,38,Color.clear,null,out var title,14);
            title.text="陪伴";
            var menu=companionMenu=MakeRect("CompanionOptions",strip);
            At(menu,0,62,334,413);
            Skin(menu,UiTheme.CardBg,18).raycastTarget=true;
            var info=At(MakeLabel("Cost",menu,font,14,UiTheme.Body,TextAnchor.MiddleCenter),8,6,318,26);
            var active=MakeButton(menu,"Live",font,10,38,154,38,UiTheme.Track,null,out var live,14);
            var read=MakeButton(menu,"Voice",font,170,38,154,38,UiTheme.Track,null,out var voice,14);
            var listen=MakeButton(menu,"Dictate",font,10,83,154,38,UiTheme.Track,null,out var mic,14);
            var hint=At(MakeLabel("Review",menu,font,12,UiTheme.Secondary,TextAnchor.MiddleCenter),166,80,162,45);
            hint.text="麦克风最长 10 秒\n先确认文字再发送";
            var rhythm=MakeButton(menu,"Rhythm",font,10,129,154,36,UiTheme.Track,null,out var rhythmText,14);
            var snooze=MakeButton(menu,"Snooze",font,170,129,154,36,UiTheme.Track,null,out var quietText,14);
            var source=MakeButton(menu,"Source",font,10,172,154,36,UiTheme.Track,null,out var sourceText,14);
            var silent=MakeButton(menu,"Silent",font,170,172,154,36,UiTheme.Track,null,out var stopText,14);
            stopText.text="停止语音";
            var state=At(MakeLabel("State",menu,font,13,UiTheme.Secondary,TextAnchor.MiddleCenter),6,215,322,32);
            menu.gameObject.SetActive(false);
            var memory=MakeButton(menu,"Retention",font,10,254,154,36,UiTheme.Track,null,out var retention,14);
            var clearPlan=MakeButton(menu,"Forget",font,170,254,154,36,UiTheme.Track,null,out var forgetText,14);
            forgetText.text="忘掉计划";
            var preview=At(MakeLabel("Plan",menu,font,12,UiTheme.Secondary,TextAnchor.MiddleCenter),10,294,314,68);
            preview.resizeTextForBestFit=true;preview.resizeTextMinSize=10;preview.resizeTextMaxSize=12;
            var background=MakeButton(menu,"Background",font,10,366,314,36,UiTheme.Track,null,out var backgroundText,13);
            BuildTimerMenu(strip,font);
            companion.onClick.AddListener(()=>{CloseMusic();if(weatherMenu)weatherMenu.gameObject.SetActive(false);if(appearanceMenu)appearanceMenu.gameObject.SetActive(false);timerMenu.gameObject.SetActive(false);menu.gameObject.SetActive(!menu.gameObject.activeSelf);});
            bindCompanion=(service,timer)=>{
                var mode=gameObject.AddComponent<Ai.CompanionMode>();
                mode.Bind(service,this,timer,live,voice,mic,info);
                mode.BindControls(rhythmText,quietText,sourceText,state,backgroundText);
                background.onClick.AddListener(mode.ToggleBackground);
                mode.BindMemory(retention,preview);
                memory.onClick.AddListener(mode.ToggleRetention);
                clearPlan.onClick.AddListener(mode.ForgetPlan);
                rhythm.onClick.AddListener(mode.CycleRhythm);
                snooze.onClick.AddListener(mode.Snooze);
                source.onClick.AddListener(mode.ToggleChatter);
                silent.onClick.AddListener(mode.Silence);
                companion.onClick.AddListener(()=>{if(!menu.gameObject.activeSelf)mode.CloseOptions();});
                active.onClick.AddListener(mode.ToggleActive);
                read.onClick.AddListener(mode.ToggleRead);
                listen.onClick.AddListener(mode.Listen);
            };
            expanded=PlayerPrefs.GetInt(PanelPreference,0)!=0;
            SetDetails();
        }

        void BuildTimerMenu(RectTransform strip,Font font)
        {
            var hit=MakeButton(strip,"TimerMenu",font,5,5,123,44,Color.clear,null,out var label,12);
            label.text="";
            var menu=timerMenu=MakeRect("TimerOptions",strip);
            At(menu,0,62,334,231);
            Skin(menu,UiTheme.CardBg,18).raycastTarget=true;
            timerInfo=At(MakeLabel("Summary",menu,font,14,UiTheme.Body,TextAnchor.MiddleCenter),5,7,324,32);
            void Preset(int x,int work,int rest,int longer)
            {
                var b=MakeButton(menu,"Preset"+work,font,x,46,100,36,UiTheme.Track,null,out var l,14);
                l.text=work+" / "+rest+" 分";
                b.onClick.AddListener(()=>{
                    if(core==null)return;
                    bool active=core.phase!=Phase.Idle&&!core.Waiting;
                    focusEdited=breakEdited=false;
                    core.SetPreset(work,rest,longer);
                    ShowNotice(active?"本段时长不变，下段起生效":"已选择 "+work+" 分钟专注");
                    Refresh(true);
                });
            }
            Preset(10,15,3,10);Preset(117,25,5,15);Preset(224,50,10,20);
            var chain=MakeButton(menu,"NextRound",font,10,90,314,35,UiTheme.Track,null,out timerChain,14);
            chain.onClick.AddListener(()=>{if(core!=null){core.SetWait(!core.waitAfterBreak);Refresh(true);}});
            var skip=MakeButton(menu,"Next",font,10,134,153,37,UiTheme.Track,null,out var sk,14);
            sk.text="跳过本段";
            skip.onClick.AddListener(()=>{if(core!=null&&core.phase!=Phase.Idle&&!core.Waiting)PressSkip();});
            var end=MakeButton(menu,"End",font,171,134,153,37,UiTheme.Track,null,out timerEnd,14);
            end.onClick.AddListener(()=>{
                if(core==null||core.phase==Phase.Idle)return;
                if(Time.unscaledTime-confirmEnd>3f){confirmEnd=Time.unscaledTime;timerEnd.text="再点一次结束";return;}
                core.StopSession();menu.gameObject.SetActive(false);Refresh(true);
            });
            var detail=At(MakeLabel("Hint",menu,font,12,UiTheme.Secondary,TextAnchor.MiddleCenter),4,178,326,42);
            detail.text="切换预设保留本段进度 · 跳过不计入完成量\n空格 开始或暂停    S 跳过    R 重置";
            hit.onClick.AddListener(()=>{
                ClosePopups(true);confirmEnd=-10;timerEnd.text="结束计时";
                menu.gameObject.SetActive(!menu.gameObject.activeSelf);Refresh(true);
            });
            menu.gameObject.SetActive(false);
        }

        internal void ClosePopups(bool keepTimer=false)
        {
            CloseMusic();
            EndWardrobe(false);
            if(weatherMenu){weather.CancelSearch();weatherMenu.gameObject.SetActive(false);}
            if(appearanceMenu)appearanceMenu.gameObject.SetActive(false);
            if(!keepTimer && timerMenu)timerMenu.gameObject.SetActive(false);
            if(companionMenu && companionMenu.gameObject.activeSelf){
                companionMenu.gameObject.SetActive(false);
                var comp=GetComponent<Ai.CompanionMode>();if(comp)comp.CloseOptions();
            }
        }

        void ToggleDetails()
        {
            expanded=!expanded;
            PlayerPrefs.SetInt(PanelPreference,expanded ? 1 : 0);
            SetDetails();
        }

        void SyncVignette() => vignetteImg.color=new Color(1,1,1,expanded ? .88f : .36f);

        void SetDetails()
        {
            SetRoomVisibility(visibility);
            // The 3D camera already grades the room. Only deepen the second
            // vignette when text panels need the additional contrast.
            SyncVignette();
            if(chatRoot) PositionChat(chatRoot);
            panelLabel.text=expanded ? "收起" : "面板";
        }

        void BuildIntro(Transform root, Font font)
        {
            var card = MakeRect("IntroCard", root);
            Place(card, Vector2.zero, Vector2.zero, new Vector2(Edge, Edge), new Vector2(IntroW, IntroH));
            Skin(card, UiTheme.CardBg, UiTheme.CardRadius);
            introTitle = At(MakeLabel("Title", card, font, 14, UiTheme.Body, TextAnchor.MiddleLeft), Pad, 10f, 300f, 20f);
            introTitle.fontStyle = FontStyle.Bold;
            introTitle.text = CastModel.Labels[0];
            var l1 = At(MakeLabel("Line1", card, font, 12, UiTheme.Secondary, TextAnchor.MiddleLeft), Pad, 32f, 320f, 16f);
            l1.text = "专注的时候，我会安静陪着你。";
            introTask = At(MakeLabel("Line2", card, font, 12, UiTheme.Secondary, TextAnchor.MiddleLeft), Pad, 50f, 320f, 16f);
        }

        static void FocusChat()
        {
            var chat = FindAnyObjectByType<WhaleFocus.Ai.ChatPanel>();
            var field = chat != null ? chat.GetComponentInChildren<InputField>() : null;
            if (field != null) { field.Select(); field.ActivateInputField(); }
        }

        static void AddShadow(Text t)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = UiTheme.TextShadow;
            s.effectDistance = new Vector2(0f, -1.5f);
        }

        static void SetButtonTint(Button btn)
        {
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
        }

        // ---------------- 数据绑定 ----------------

        public void Bind(PomodoroCore c)
        {
            core = c;
            Refresh(true);
        }

        internal PomodoroStore storage;
        bool checkedSave, storageWarning;
        void Update()
        {
            if(storage!=null){
                var db=storage;
                if(!checkedSave){
                    checkedSave=true;
                    if(db.Recovered)ShowNotice("上次存档异常，已从副本恢复");
                    else if(db.NoValidSave)ShowNotice("未能读取存档，已使用默认设置");
                }
                if(db.WriteFailed!=storageWarning){
                    storageWarning=db.WriteFailed;
                    ShowNotice(storageWarning?"进度未保存，请检查磁盘空间":"进度已重新保存");
                }
            }
            UpdateMusic();
            UpdateImmersion();
            UpdateClock(false);
            if (core == null) return;
            Refresh(false);

            if (core.completedFocus != lastCompleted)
            {
                if (lastCompleted >= 0 && core.completedFocus > lastCompleted)
                    ShowNotice($"第 {core.completedFocus} 个番茄完成 —— 起身喝口水");
                lastCompleted = core.completedFocus;
            }

            if (Application.isPlaying)
            {
                if ((Ai.ProjectAgent.Open && !Ai.ProjectAgent.AtDesk) || SettingsPanel.IsOpen || StatsPanel.IsOpen || TodoPanel.IsOpen || IsTyping()) return;
                if (Ai.ProjectAgent.AtDesk && Input.GetKeyDown(KeyCode.Escape)) ClosePopups();
                if(Dressing){if(Input.GetKeyDown(KeyCode.Escape))EndWardrobe(false);return;}
                if(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)||Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt))return;
                if (Input.GetKeyDown(KeyCode.Space)) PressPrimary();
                if (Input.GetKeyDown(KeyCode.F3) && !Ai.ProjectAgent.Open) ToggleCleanRoom();
                if (Input.GetKeyDown(KeyCode.F2)) {
                    if (cleanRoom || atHeadphones) ToggleCleanRoom();
                    ToggleDetails();
                }
                if (Input.GetKeyDown(KeyCode.S) && skipBtn.interactable) PressSkip();
                if (Input.GetKeyDown(KeyCode.R)) PressReset();
            }
        }

        static readonly string[] Weekdays = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };

        static string PeriodOf(int h) =>
            h < 5 ? "深夜" : h < 9 ? "清晨" : h < 12 ? "上午" : h < 14 ? "午间" : h < 18 ? "午后" : h < 20 ? "傍晚" : "夜晚";

        void UpdateClock(bool force)
        {
            if (clockText == null) return;
            var current=weather?weather.Service.Recent:null;
            var now=current!=null?current.Local(weather.Service.Clock()):DateTime.Now;
            int minute = now.DayOfYear*1440+now.Hour*60+now.Minute;
            if (!force && minute == lastClockMinute) return;
            lastClockMinute = minute;

            clockText.text = $"{now.Hour:00}:{now.Minute:00}";
            dateText.text = $"{now:MM/dd} {Weekdays[(int)now.DayOfWeek]}";
            ampmText.text = (current!=null?"当地 · ":"")+PeriodOf(now.Hour);
        }

        public void Refresh(bool force)
        {
            if (force) UpdateClock(true);
            if (core == null) return;

            var accent = AccentFor(core.phase);
            bool idle = core.phase == Phase.Idle;
            bool focus = core.phase == Phase.Focus;
            bool rest = !idle && !focus;

            // 环：显示剩余时间（满→空）；渐变烘在贴图里，这里只调明暗
            float remain = idle ? 1f : Mathf.Clamp01((float)(core.RemainingSeconds / core.Duration));
            ringFill.fillAmount = miniProgress.fillAmount = remain;
            ringFill.color = idle ? new Color(1f, 1f, 1f, 0.9f) : Color.white;

            int sec = Mathf.CeilToInt((float)core.RemainingSeconds);
            bool changed = force || core.completedFocus != lastCompleted || sec != lastSec || core.Running != lastRunning;
            lastSec = sec;
            lastRunning = core.Running;
            if(timerEnd && confirmEnd>=0 && Time.unscaledTime-confirmEnd>3f){
                confirmEnd=-10;
                timerEnd.text="结束计时";
            }
            if (!changed) { RefreshQuick(); UpdateNotice(); return; }

            timerText.text = miniClock.text = core.ClockText();
            phaseText.text = core.Running ? core.PhaseLabel() : (idle ? "准备开始" : core.Waiting ? "等待开始" : "已暂停");
            miniPhase.text = (idle ? "计时" : core.Waiting ? "待开始" : !core.Running ? "已暂停" : core.PhaseLabel())+" ▾";
            if(timerInfo){
                timerInfo.text=$"专注 {core.focusMinutes} 分   短休 {core.shortBreakMinutes} 分   长休 {core.longBreakMinutes} 分";
                timerChain.text=core.waitAfterBreak?"休息结束后 · 等我开始":"休息结束后 · 自动专注";
            }
            phaseText.color = idle ? UiTheme.Secondary : (core.Running ? accent : UiTheme.Warm);

            int n = Mathf.Max(1, core.roundsBeforeLongBreak);
            int done = core.roundIndex % n;
            if (done == 0 && core.roundIndex > 0 && rest) done = n;
            int left = n - done;
            if (left <= 0) left = n;
            roundLabel.text = $"第 {core.CurrentRound} 轮";

            todayText.text = $"今日 {core.completedFocus} / {dailyGoal}";
            todayFill.anchorMax = new Vector2(Mathf.Clamp01(core.completedFocus / (float)Mathf.Max(1, dailyGoal)), 1f);
            roundText.text = core.phase==Phase.LongBreak ? "本组已完成 · 放松一下再继续" : $"专注眼前这一件事 · 再 {left} 个 → 长休息 {core.longBreakMinutes} 分钟";

            focusChipText.text = $"{core.focusMinutes} 分钟专注";
            skipBtn.interactable = !idle && !core.Waiting;
            breakChipText.text = idle || core.Waiting ? $"{core.shortBreakMinutes} 分钟短休" : rest ? "跳过休息" : "跳过专注";
            focusChipEdge.color = focus ? new Color(UiTheme.Ice.r, UiTheme.Ice.g, UiTheme.Ice.b, 0.7f) : UiTheme.CardEdge;
            breakChipEdge.color = rest ? new Color(UiTheme.Ice.r, UiTheme.Ice.g, UiTheme.Ice.b, 0.7f) : UiTheme.CardEdge;

            StylePrimary(idle);

            // 专注时今日卡退后
            var bg = UiTheme.CardBg;
            bg.a = focus ? 0.45f : UiTheme.CardBg.a;
            todayBg.color = bg;

            for (int i = 0; i < roundDots.Length; i++)
            {
                Color c = i < done ? UiTheme.Ice
                        : (i == done && !idle ? new Color(UiTheme.Ice.r, UiTheme.Ice.g, UiTheme.Ice.b, 0.45f)
                        : UiTheme.Veil(0.18f));
                roundDots[i].color = c;
            }

            RefreshQuick();
            UpdateNotice();
        }

        void SaveQuick()
        {
            if(storage==null){ShowNotice("存档尚未就绪");return;}
            bool active=core.phase!=Phase.Idle&&!core.Waiting;
            var error=storage.SaveQuick(core,qsFocus.text,qsBreak.text,qsTask.text);
            if(error!=null){ShowNotice(error);return;}
            focusEdited=breakEdited=taskEdited=false;
            Refresh(true);
            ShowNotice(active?"已保存，本段时长不变，下段起生效":"快速设置已保存");
        }

        void RefreshQuick()
        {
            void Sync(InputField input,bool edited,string value)
            {
                if(!edited&&!input.isFocused&&input.text!=value)input.SetTextWithoutNotify(value);
            }
            Sync(qsFocus,focusEdited,core.focusMinutes.ToString());
            Sync(qsBreak,breakEdited,core.shortBreakMinutes.ToString());
            var data=storage?.Data;
            var custom=data?.quickTask??"";
            Sync(qsTask,taskEdited,custom);
            string fallback="学习 / 工作";
            if(data?.todos!=null)
                foreach(var t in data.todos)
                    if(t!=null&&!t.done&&!string.IsNullOrWhiteSpace(t.text)){fallback=t.text;break;}
            taskHint.text=fallback;
            introTask.supportRichText=false;
            introTask.text="当前任务："+(string.IsNullOrEmpty(custom)?fallback:custom);
        }

        void StylePrimary(bool idle)
        {
            primaryLabel.text = PrimaryText();
            miniAction.text = idle && !core.Running ? "开始" : primaryLabel.text;
            if (core.Running)
            {
                // 运行中：淡底 + 暂停图标
                primaryBg.color = new Color(UiTheme.Blue.r, UiTheme.Blue.g, UiTheme.Blue.b, 0.24f);
                primaryGlyph.text = GlyphPause;
                primaryGlyph.color = primaryLabel.color = UiTheme.Body;
            }
            else
            {
                // 未开始 / 暂停：青底深字 + 播放三角
                primaryBg.color = UiTheme.Ice;
                primaryGlyph.text = GlyphPlay;
                primaryGlyph.color = primaryLabel.color = UiTheme.OnColor(UiTheme.Ice);
            }
            // 图标 + 文案整体居中
            float lw = primaryLabel.preferredWidth;
            primaryLabel.rectTransform.offsetMin = new Vector2(22f, 0f);
            var gr = primaryGlyph.rectTransform;
            Place(gr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(11f - lw * 0.5f - 11f, 0f), new Vector2(14f, 20f));
        }

        void UpdateNotice()
        {
            if (noticeAlpha <= 0f) return;
            noticeAlpha = Mathf.Max(0f, noticeAlpha - Time.unscaledDeltaTime / 3.5f);
            var c = noticeText.color;
            c.a = Mathf.Min(1f, noticeAlpha * 2f);
            noticeText.color = c;
        }

        string PrimaryText()
        {
            if (core == null) return "开始专注";
            if (core.Running) return "暂停";
            return core.phase == Phase.Idle || core.Waiting ? "开始专注" : "继续";
        }

        static Color AccentFor(Phase p)
        {
            switch (p)
            {
                case Phase.Focus: return UiTheme.Ice;
                case Phase.ShortBreak:
                case Phase.LongBreak: return UiTheme.Blue;
                default: return UiTheme.Secondary;
            }
        }

        /// <summary>任何输入框获得焦点时，快捷键让位。</summary>
        internal static bool IsTyping()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            var go = es != null ? es.currentSelectedGameObject : null;
            return go != null && go.GetComponent<UnityEngine.UI.InputField>() != null;
        }

        public void ShowNotice(string s)
        {
            if (noticeText == null) return;
            noticeText.text = s;
            noticeAlpha = 1f;
            var c = noticeText.color; c.a = 1f; noticeText.color = c;
        }

        public void PressPrimary()
        {
            if (core == null) return;
            if (core.Running) core.Pause();
            else core.BeginOrResume();
            Refresh(true);
        }

        public void PressSkip()
        {
            if (core == null) return;
            if(core.Waiting) core.BeginOrResume(); else core.Skip();
            Refresh(true);
        }

        public void PressReset()
        {
            if (core == null) return;
            core.Reset();
            Refresh(true);
        }

        // ---------------- 建 UI 的小工具 ----------------

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        static Image Paint(RectTransform rt, Color c)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s_panel;
            img.type = Image.Type.Sliced;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static Image MakeImage(string name, Transform parent, Sprite s, Color c)
        {
            var rt = MakeRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            img.color = c;
            img.raycastTarget = false;
            return img;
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

        // ---------------- 字体 / 贴图 ----------------

        internal static Font UiFont()
        {
            if (s_font != null) return s_font;
            s_font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 48);
            if (s_font == null)
                s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return s_font;
        }

        static Font IconFont()
        {
            if (s_icons != null) return s_icons;
            s_icons = Font.CreateDynamicFontFromOSFont(new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets", "Segoe UI Symbol" }, 32);
            return s_icons != null ? s_icons : UiFont();
        }

        static Texture2D NewTex(int s) =>
            new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        /// <summary>圆角矩形 SDF（80px，R=20）：stroke&lt;=0 为实心，否则为该宽度（贴图像素）的描边。</summary>
        static Sprite RoundRect(float stroke)
        {
            const int S = 80, R = 20;
            var tex = NewTex(S);
            var px = new Color32[S * S];
            float half = S * 0.5f - R;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - S * 0.5f) - half;
                    float qy = Mathf.Abs(y + 0.5f - S * 0.5f) - half;
                    float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - R;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (stroke > 0f) a *= Mathf.Clamp01(d + stroke + 0.5f);
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                 new Vector4(24, 24, 24, 24));
        }

        static Sprite PanelSprite() => s_panel != null ? s_panel : (s_panel = RoundRect(0f));
        // 卡片 ppu 倍率 20/14 → 1.45 贴图像素 ≈ 1 屏幕像素
        static Sprite PanelStrokeSprite() => s_panelStroke != null ? s_panelStroke : (s_panelStroke = RoundRect(1.45f));

        static Sprite CircleSprite()
        {
            if (s_circle != null) return s_circle;
            const int S = 128;
            var tex = NewTex(S);
            var px = new Color32[S * S];
            float c = S * 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = new Vector2(x + 0.5f - c, y + 0.5f - c).magnitude - (c - 1f);
                    byte a = (byte)(Mathf.Clamp01(0.5f - d) * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            s_circle = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return s_circle;
        }

        /// <summary>上冰青 #8FE3FF → 下天蓝 #7FB2FF。</summary>
        static Color RingGradient(float dy) => Color.Lerp(UiTheme.Blue, UiTheme.Ice, dy * 0.5f + 0.5f);

        // 256 贴图显示成 150 → 半宽 6 ≈ 屏上 7px 粗
        const int RingTex = 256;
        const float RingRadius = RingTex * 0.5f - 12f, RingHalfThick = 6f;

        static Sprite RingSprite(bool gradient)
        {
            if (!gradient && s_ring != null) return s_ring;
            if (gradient && s_ringGrad != null) return s_ringGrad;
            const int S = RingTex;
            float c = S * 0.5f;
            var tex = NewTex(S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    var v = new Vector2(x + 0.5f - c, y + 0.5f - c);
                    float d = Mathf.Abs(v.magnitude - RingRadius);
                    float a = Mathf.Clamp01((RingHalfThick - d) / 1.4f + 0.5f);
                    var col = gradient ? RingGradient(v.y / c) : Color.white;
                    col.a = a;
                    px[y * S + x] = col;
                }
            tex.SetPixels32(px); tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            if (gradient) s_ringGrad = sp; else s_ring = sp;
            return sp;
        }

        /// <summary>环外柔光：同半径的高斯带，冰青色。贴图比环大 GlowSize/RingSize。</summary>
        static Sprite GlowSprite()
        {
            if (s_glow != null) return s_glow;
            const int S = 256;
            float c = S * 0.5f;
            float radius = RingRadius / (GlowSize / RingSize);
            float sigma = 7f;
            var tex = NewTex(S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    var v = new Vector2(x + 0.5f - c, y + 0.5f - c);
                    float d = v.magnitude - radius;
                    var col = UiTheme.Ice;
                    col.a = Mathf.Exp(-(d * d) / (2f * sigma * sigma)) * 0.45f;
                    px[y * S + x] = col;
                }
            tex.SetPixels32(px); tex.Apply();
            s_glow = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return s_glow;
        }

        /// <summary>细描边圆，线宽约 1.2px@56。</summary>
        static Sprite StrokeSprite()
        {
            if (s_stroke != null) return s_stroke;
            const int S = 128;
            float c = S * 0.5f, radius = c - 2f, half = 1.3f;
            var tex = NewTex(S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Mathf.Abs(new Vector2(x + 0.5f - c, y + 0.5f - c).magnitude - radius);
                    byte a = (byte)(Mathf.Clamp01(half - d + 0.5f) * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply();
            s_stroke = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return s_stroke;
        }

        /// <summary>暗角：海军蓝，中心几乎透明、四角 ~0.6，上下沿稍重。</summary>
        static Sprite VignetteSprite()
        {
            if (s_vignette != null) return s_vignette;
            const int S = 128;
            var tex = NewTex(S);
            var px = new Color32[S * S];
            // 暗角压的是 3D 场景：浅色主题也用深色（默认海军蓝），否则四角发灰
            var navy = UiTheme.Current.isLight ? UiPalette.Default.panel : UiTheme.Navy;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                    float r = Mathf.Sqrt(u * u * 0.85f + v * v);
                    float a = 0.16f + 0.56f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.30f, r));
                    a += 0.12f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, Mathf.Abs(v)));
                    var col = navy; col.a = Mathf.Clamp01(a);
                    px[y * S + x] = col;
                }
            tex.SetPixels32(px); tex.Apply();
            s_vignette = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            return s_vignette;
        }
    }
}
