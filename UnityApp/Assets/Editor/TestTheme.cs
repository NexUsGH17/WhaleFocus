using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WhaleFocus.Ai;

namespace WhaleFocus
{
    /// <summary>
    /// WO-040 按 provider 换 UI 主题：色板、切换事件、重着色、存档启动、设置面板接线。
    /// batchmode: -executeMethod WhaleFocus.TestTheme.Run   （搜 THEME TEST）
    ///            -executeMethod WhaleFocus.TestTheme.Shot  （docs/preview/L_theme_*.png）
    /// </summary>
    public static class TestTheme
    {
        static int pass, fail;

        static void Check(string name, bool ok, string extra = "")
        {
            if (ok) { pass++; Debug.Log("PASS " + name); }
            else { fail++; Debug.LogError("FAIL " + name + (string.IsNullOrEmpty(extra) ? "" : " | " + extra)); }
        }

        static bool Near(Color a, Color b, bool alpha = false) =>
            Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f &&
            (!alpha || Mathf.Abs(a.a - b.a) < 0.01f);

        static readonly string[] Ids = { "openai", "gemini", "anthropic", "moonshot", "zhipu", "alibaba", "xai", "deepseek" };

        public static void Run()
        {
            pass = fail = 0;
            string dir = Path.Combine(Path.GetTempPath(), "wf_theme_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            GameObject canvasGo = null, appGo = null;
            int events = 0;
            Action onChanged = () => events++;
            UiTheme.SetProvider("deepseek");
            UiTheme.Changed += onChanged;
            try
            {
                // 1) 7 个 id 都有色板，互不相同；未知 / 空回落默认
                var seen = new System.Collections.Generic.HashSet<UiPalette>();
                foreach (var id in Ids)
                {
                    var p = UiPalette.For(id);
                    Check("palette " + id, p != null && p.id == id, p != null ? p.id : "null");
                    seen.Add(p);
                }
                Check("8 套色板互不相同", seen.Count == 8, "count=" + seen.Count);
                Check("未知 id 回落默认", UiPalette.For("no-such-ai") == UiPalette.Default);
                Check("null 回落默认", UiPalette.For(null) == UiPalette.Default);
                Check("缺省 = deepseek 蓝", UiPalette.For("deepseek") == UiPalette.Default && Near(UiPalette.Default.accent, new Color(0x7F / 255f, 0xB2 / 255f, 1f)));
                // ProviderRegistry 的 id 也能命中（claude/kimi/glm/qwen）
                Check("registry id claude → anthropic", UiPalette.For("claude") == UiPalette.Anthropic);
                Check("registry id kimi → moonshot", UiPalette.For("kimi") == UiPalette.Moonshot);
                Check("registry id glm → zhipu", UiPalette.For("glm") == UiPalette.Zhipu);
                Check("registry id qwen → alibaba", UiPalette.For("qwen") == UiPalette.Alibaba);
                // xai（Grok）：能解析、红色相、深色，且与 GLM 无色相的黑区分开
                var xai = UiPalette.For("xai");
                Check("xai 解析", xai == UiPalette.Xai && xai.id == "xai", xai.id);
                Check("registry id grok → xai", UiPalette.For("grok") == UiPalette.Xai);
                Check("xai 红色相 (accent.r > accent.b)", xai.accent.r > xai.accent.b, xai.accent.ToString());
                Check("xai 非浅色", !xai.isLight);
                Check("xai 与 GLM 区分（accent 不同）", !Near(xai.accent, UiPalette.Zhipu.accent));
                Check("xai 底色带绯红（r > b）而 GLM 无色相", xai.panel.r > xai.panel.b && xai.card.r > xai.card.b
                    && Mathf.Abs(UiPalette.Zhipu.accent.r - UiPalette.Zhipu.accent.b) < 0.01f);
                foreach (var pc in ProviderRegistry.All)
                    Check("registry " + pc.id + " 有色板", UiPalette.For(pc.id) != null);

                // 2) isLight 仅 openai
                foreach (var p in UiPalette.All)
                    Check("isLight " + p.id, p.isLight == (p.id == "openai"));

                // 2b) 每套色板按钮字 vs 按钮底 ≥ 4.5（含 HUD 主按钮的 ringTo 底、发送按钮）
                foreach (var p in UiPalette.All)
                {
                    float c = Contrast(p.buttonText, p.buttonBg);
                    Check("按钮字对比度 ≥ 4.5 " + p.id, c >= 4.5f, "contrast=" + c.ToString("0.00"));
                    float cr = Contrast(UiPalette.ReadableOn(p.ringTo, p.buttonText), p.ringTo);
                    Check("主按钮字(ringTo 底)对比度 ≥ 4.5 " + p.id, cr >= 4.5f, "contrast=" + cr.ToString("0.00"));
                }

                // 3) 切换：accent 变、Changed 触发；同一个不重复触发
                var before = UiTheme.Current.accent;
                events = 0;
                UiTheme.SetProvider("gemini");
                Check("切 gemini → Current", UiTheme.Current == UiPalette.Gemini);
                Check("切 gemini → accent 改变", !Near(before, UiTheme.Current.accent));
                Check("切 gemini → Changed 触发 1 次", events == 1, "events=" + events);
                UiTheme.SetProvider("gemini");
                Check("同 provider 不重复触发", events == 1, "events=" + events);
                UiTheme.SetProvider("deepseek");
                Check("切回 deepseek", UiTheme.Current == UiPalette.Default && events == 2);

                // 4) 已建 UI 重着色（含 HudView 的烘焙贴图）+ 浅色主题深字
                canvasGo = new GameObject("TestCanvas", typeof(RectTransform));
                var canvas = canvasGo.AddComponent<Canvas>();
                var card = new GameObject("Card", typeof(RectTransform)).AddComponent<Image>();
                card.transform.SetParent(canvasGo.transform, false);
                card.color = UiTheme.CardBg;
                var label = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
                label.transform.SetParent(card.transform, false);
                label.color = UiTheme.Body;
                var onBtn = new GameObject("BtnText", typeof(RectTransform)).AddComponent<Text>();
                onBtn.transform.SetParent(card.transform, false);
                onBtn.color = UiTheme.OnAccent;
                var veil = new GameObject("Veil", typeof(RectTransform)).AddComponent<Image>();
                veil.transform.SetParent(card.transform, false);
                veil.color = UiTheme.Hairline;
                var hud = HudView.Create(canvas);
                var ringSprite = hud.ringFill.sprite;

                UiTheme.SetProvider("openai");
                Check("openai 卡片变白", Near(card.color, UiPalette.OpenAi.card) && card.color.a > 0.85f, card.color.ToString());
                Check("openai 正文变深", Near(label.color, UiPalette.OpenAi.text), label.color.ToString());
                Check("openai 按钮字", Near(onBtn.color, UiPalette.OpenAi.buttonText), onBtn.color.ToString());
                Check("openai 薄层变墨色", Near(veil.color, UiPalette.OpenAi.text) && veil.color.a < 0.2f, veil.color.ToString());
                Check("HUD 计时字跟随", Near(hud.timerText.color, UiPalette.OpenAi.text), hud.timerText.color.ToString());
                Check("HUD 环渐变重烘", hud.ringFill.sprite != ringSprite);
                Check("浅色正文对比度 ≥ 7", Contrast(UiPalette.OpenAi.text, UiPalette.OpenAi.card) >= 7f);
                Check("浅色副字对比度 ≥ 4.5", Contrast(UiPalette.OpenAi.subText, UiPalette.OpenAi.card) >= 4.5f);

                UiTheme.SetProvider("zhipu");
                Check("glm 卡片黑", Near(card.color, UiPalette.Zhipu.card), card.color.ToString());
                Check("glm 层次：底 < 卡 < 描边", Lum(UiPalette.Zhipu.panel) < Lum(UiPalette.Zhipu.card) && Lum(UiPalette.Zhipu.card) < Lum(UiPalette.Zhipu.panelBorder));

                UiTheme.SetProvider("deepseek");
                Check("切回默认：卡片", Near(card.color, UiPalette.Default.card), card.color.ToString());
                Check("切回默认：正文", Near(label.color, UiPalette.Default.text), label.color.ToString());
                Check("切回默认：薄层白", Near(veil.color, Color.white), veil.color.ToString());
                UnityEngine.Object.DestroyImmediate(canvasGo); canvasGo = null;

                // 5) 存档里的 provider 启动时应用
                var store = new PomodoroStore(dir);
                store.Load();
                store.Data.providerId = "claude";
                store.Save();
                var reload = new PomodoroStore(dir);
                reload.Load();
                UiTheme.ApplySaved(reload);
                Check("启动：存档 claude → 橘色", UiTheme.Current == UiPalette.Anthropic, UiTheme.Current.id);
                UiTheme.ApplySaved(null);
                Check("启动：无存档 → 默认", UiTheme.Current == UiPalette.Default);

                // 6) 设置面板：下拉切换即变色；不保存关闭回到存档；保存后保持
                reload.Data.providerId = "deepseek";
                reload.Save();   // app.Init 会从磁盘重载存档
                var keys = new KeyStore(dir); keys.Load();
                appGo = new GameObject("TestApp");
                appGo.SetActive(false);
                var app = appGo.AddComponent<WhaleFocusApp>();
                app.store = reload;
                app.Init();
                app.ai = appGo.AddComponent<AiService>();
                app.ApplyProvider(ProviderRegistry.Find("deepseek"), "");
                canvasGo = new GameObject("TestCanvas2", typeof(RectTransform));
                canvasGo.AddComponent<Canvas>();
                var panel = SettingsPanel.Create(canvasGo.transform, reload, keys, app);
                panel.Open();
                int gi = IndexOf("gemini");
                panel.providerDropdown.value = gi;
                Check("设置：下拉选 gemini → 立即变紫", UiTheme.Current == UiPalette.Gemini, UiTheme.Current.id);
                panel.Close();
                Check("设置：不保存关闭 → 回到存档", UiTheme.Current == UiPalette.Default, UiTheme.Current.id);
                panel.Open();
                int ki = IndexOf("kimi");
                panel.providerDropdown.value = ki;
                panel.Save();
                panel.Close();
                Check("设置：保存 kimi → 月光黄", UiTheme.Current == UiPalette.Moonshot && reload.Data.providerId == "kimi", UiTheme.Current.id);
            }
            catch (Exception e)
            {
                Check("无异常", false, e.ToString());
            }
            finally
            {
                UiTheme.Changed -= onChanged;
                if (canvasGo != null) UnityEngine.Object.DestroyImmediate(canvasGo);
                if (appGo != null) UnityEngine.Object.DestroyImmediate(appGo);
                UiTheme.SetProvider("deepseek");
                try { Directory.Delete(dir, true); } catch { }
            }

            Debug.Log($"THEME TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("Theme 测试失败 fail=" + fail);
        }

        static int IndexOf(string id)
        {
            for (int i = 0; i < ProviderRegistry.All.Count; i++) if (ProviderRegistry.All[i].id == id) return i;
            return -1;
        }

        static float Lum(Color c)
        {
            float f(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * f(c.r) + 0.7152f * f(c.g) + 0.0722f * f(c.b);
        }

        static float Contrast(Color a, Color b)
        {
            float la = Lum(a), lb = Lum(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>六张挂机态主题图：同一个场景，逐个切 provider 出图（走真实的重着色路径）。</summary>
        public static void Shot()
        {
            var prefab = Layout.EnsurePrefab();
            if (prefab == null) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            UiTheme.SetProvider("deepseek");

            const int W = 1600, H = 900;
            var cfg = new SceneFactory.Config
            {
                characterPrefab = prefab, width = W, height = H,
                store = new PomodoroStore(Path.Combine(Layout.PreviewDir, "_state")),
            };
            var b = SceneFactory.Build(cfg);
            double now = 0;
            b.app.Core.Clock = () => now;
            b.app.Core.phase = Phase.Idle;
            b.app.Core.completedFocus = 0;
            b.app.Core.roundIndex = 0;
            Layout.SetYaw(b, cfg.idleYaw);

            var shots = new[] { ("openai", "openai"), ("gemini", "gemini"), ("anthropic", "claude"), ("moonshot", "kimi"), ("zhipu", "glm"), ("alibaba", "qwen"), ("xai", "grok") };
            foreach (var (id, file) in shots)
            {
                UiTheme.SetProvider(id);
                b.hud.Refresh(true);
                Canvas.ForceUpdateCanvases();
                Layout.ApplySeated(b);
                var path = Path.Combine(Layout.PreviewDir, "L_theme_" + file + ".png");
                ShotUtil.Render(b.camera, W, H, path);
                Debug.Log($"THEME SHOT {id} → {path} accent={ColorUtility.ToHtmlStringRGB(UiTheme.Current.accent)}");
            }
            UiTheme.SetProvider("deepseek");
        }
    }
}
