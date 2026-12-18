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
    /// 设置面板验收（临时目录、不联网）+ 出图。
    /// batchmode: -executeMethod WhaleFocus.TestSettings.Run   （搜 SETTINGS TEST）
    ///            -executeMethod WhaleFocus.TestSettings.Shot  （docs/preview/L_settings.png）
    /// </summary>
    public static class TestSettings
    {
        static int pass, fail;

        static void Check(string name, bool ok, string extra = "")
        {
            if (ok) { pass++; Debug.Log("PASS " + name); }
            else { fail++; Debug.LogError("FAIL " + name + (string.IsNullOrEmpty(extra) ? "" : " | " + extra)); }
        }

        public static void Run()
        {
            pass = fail = 0;
            string dir = Path.Combine(Path.GetTempPath(), "wf_settings_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            GameObject canvasGo = null, appGo = null;
            try
            {
                var store = new PomodoroStore(dir);
                var keys = new KeyStore(dir);
                keys.Load();

                appGo = new GameObject("TestApp");
                appGo.SetActive(false);
                var app = appGo.AddComponent<WhaleFocusApp>();
                app.store = store;
                app.Init();
                app.ai = appGo.AddComponent<AiService>();
                app.ApplyProvider(ProviderRegistry.Find("deepseek"), "");

                canvasGo = new GameObject("TestCanvas", typeof(RectTransform));
                canvasGo.AddComponent<Canvas>();
                var panel = SettingsPanel.Create(canvasGo.transform, store, keys, app);

                // 1) 开 / 关
                Check("初始关闭", !panel.IsShown);
                Check("静态 IsOpen 初始 false", !SettingsPanel.IsOpen);
                panel.Open();
                Check("Open → IsOpen", panel.IsShown);
                Check("Open → 静态 IsOpen true（HUD 快捷键屏蔽）", SettingsPanel.IsOpen);
                var about = panel.panelRoot.transform.Find("About").GetComponent<Button>();
                var page = panel.transform.Find("AboutPage");
                panel.focusField.text = "42";
                about.onClick.Invoke();
                Check("关于页单独显示", SettingsPanel.IsOpen && page.gameObject.activeSelf && !panel.panelRoot.activeSelf);
                string Label(string id) => page.Find(id).GetComponent<Text>().text;
                Check("工作室及制作人", Label("Studio") == "Ucore 优可工作室" &&
                    Label("Producer").Replace(" ", "") == "制作人SoARCu9‘U7_N'A");
                Check("AI 协作单独列出", Label("Collaboration") == "AI 协作" &&
                    Label("Astra") == "Astra" && Label("AstraService") == "Codex" &&
                    Label("Fish") == "肥鱼" && Label("FishService") == "DeepSeek" &&
                    Label("Claude") == "小克" && Label("ClaudeService") == "Claude");
                Check("版本号与构建一致", Label("Version").EndsWith("Ver. " + SettingsPanel.ReleaseVersion) &&
                    panel.panelRoot.transform.Find("Title").GetComponent<Text>().text.EndsWith(SettingsPanel.ReleaseVersion) &&
                    PlayerSettings.bundleVersion == SettingsPanel.ReleaseVersion);
                var names = page.Find("Names").GetComponent<Text>().text.Replace(" ", "");
                Check("仅有三位致谢", names == "海宝·牛森·山羊", names);
                page.Find("BackToSettings").GetComponent<Button>().onClick.Invoke();
                Check("返回保留设置草稿", !page.gameObject.activeSelf && panel.panelRoot.activeSelf && panel.focusField.text == "42");
                about.onClick.Invoke();
                panel.Close();
                Check("关闭同时隐藏关于页", !page.gameObject.activeSelf);
                Check("Close(Esc) → 关闭", !panel.IsShown);
                Check("Close → 静态 IsOpen false", !SettingsPanel.IsOpen);

                // provider 下拉 8 项，key 为密码框
                Check("下拉 8 项", panel.providerDropdown.options.Count == 8, panel.providerDropdown.options.Count.ToString());
                Check("下拉第 2 项是 GPT", panel.providerDropdown.options[1].text == "GPT", panel.providerDropdown.options[1].text);
                Check("下拉显示名", panel.providerDropdown.options[0].text == ProviderRegistry.All[0].displayName);
                Check("Key 是 Password", panel.keyField.contentType == InputField.ContentType.Password);

                // 2) 正常保存
                panel.Open();
                panel.focusField.text = "45";
                panel.shortField.text = "10";
                panel.longField.text = "20";
                panel.goalField.text = "6";
                panel.SelectProvider("deepseek");
                panel.keyField.text = "sk-test";
                panel.Save();
                var d = store.Data;
                Check("store 写入 45/10/20/6",
                      d.focusMinutes == 45 && d.shortBreakMinutes == 10 && d.longBreakMinutes == 20 && d.dailyGoal == 6,
                      $"{d.focusMinutes}/{d.shortBreakMinutes}/{d.longBreakMinutes}/{d.dailyGoal}");
                Check("存档文件存在", File.Exists(store.FilePath));
                var reloaded = new PomodoroStore(dir).Load();
                Check("存档回读 45", reloaded.focusMinutes == 45 && reloaded.dailyGoal == 6);
                var keys2 = new KeyStore(dir); keys2.Load();
                Check("KeyStore 取回 sk-test", keys2.Get("deepseek") == "sk-test");

                // 5) 时长立即生效
                Check("app.Core.focusMinutes == 45", app.Core.focusMinutes == 45, app.Core.focusMinutes.ToString());
                Check("app.Core 短/长休同步", app.Core.shortBreakMinutes == 10 && app.Core.longBreakMinutes == 20);

                // 4) 切换 provider 再切回
                panel.providerDropdown.value = 2; // kimi（走 onValueChanged）
                Check("切到 kimi → key 空", panel.keyField.text == "", panel.keyField.text.Length.ToString());
                panel.providerDropdown.value = 0; // 回到 deepseek
                Check("切回 deepseek → 载入 sk-test", panel.keyField.text == "sk-test");
                panel.Close();
                panel.Open();
                Check("重开仍载入 sk-test", panel.keyField.text == "sk-test" && panel.CurrentProviderId == "deepseek");

                // 6) 切换 provider 并保存 → 立即生效 + 记住
                var claude = ProviderRegistry.Find("claude");
                app.ai.session.AddUser("旧对话");
                panel.SelectProvider("claude");
                panel.keyField.text = "sk-ant";
                panel.Save();
                Check("保存后 app.config.model == claude 的 model", app.config != null && app.config.model == claude.model,
                      app.config != null ? app.config.model : "null");
                Check("保存后 baseUrl/key 同步", app.config.baseUrl == claude.baseUrl && app.config.apiKey == "sk-ant");
                Check("保存后 provider 换成 Anthropic", app.ai.provider is AnthropicProvider);
                Check("换 provider 清空对话", app.ai.session.History.Count == 0);
                Check("store.providerId == claude", store.Data.providerId == "claude");
                Check("存档回读 providerId", new PomodoroStore(dir).Load().providerId == "claude");
                panel.Close();
                panel.Open();
                Check("重开选中 claude", panel.CurrentProviderId == "claude");
                panel.SelectProvider("deepseek");
                panel.Save();
                Check("切回 deepseek 生效", app.config.model == ProviderRegistry.Find("deepseek").model && app.ai.provider is OpenAiCompatProvider);

                // 3) 越界回落默认
                bool threw = false;
                try
                {
                    panel.focusField.text = "0";
                    panel.shortField.text = "999";
                    panel.longField.text = "0";
                    panel.goalField.text = "999";
                    panel.Save();
                }
                catch (Exception e) { threw = true; Debug.LogError(e); }
                var def = new SaveData();
                Check("越界不抛异常", !threw);
                Check("越界回落默认 25/5/15/8",
                      d.focusMinutes == def.focusMinutes && d.shortBreakMinutes == def.shortBreakMinutes &&
                      d.longBreakMinutes == def.longBreakMinutes && d.dailyGoal == def.dailyGoal,
                      $"{d.focusMinutes}/{d.shortBreakMinutes}/{d.longBreakMinutes}/{d.dailyGoal}");
                Check("越界后 Core 也回落 25", app.Core.focusMinutes == 25);
                panel.focusField.text = "abc";
                panel.Save();
                Check("非数字回落 25", store.Data.focusMinutes == 25);
            }
            finally
            {
                if (canvasGo != null) UnityEngine.Object.DestroyImmediate(canvasGo);
                if (appGo != null) UnityEngine.Object.DestroyImmediate(appGo);
                try { Directory.Delete(dir, true); } catch { }
            }

            Debug.Log($"SETTINGS TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("Settings 测试失败 fail=" + fail);
        }

        /// <summary>面板打开态出一张图，不动 Layout 的四张图流程。</summary>
        public static void Shot()
        {
            var prefab = Layout.EnsurePrefab();
            if (prefab == null) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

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
            Layout.SetYaw(b, cfg.idleYaw);
            b.hud.Refresh(true);

            var panel = b.canvas.GetComponentInChildren<SettingsPanel>(true);
            panel.Open();
            Canvas.ForceUpdateCanvases();
            Layout.ApplySeated(b);
            ShotUtil.Render(b.camera, W, H, Path.Combine(Layout.PreviewDir, "L_settings.png"));
            Debug.Log("SETTINGS SHOT open=" + panel.IsShown);
        }
    }
}
