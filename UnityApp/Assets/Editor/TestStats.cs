using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// 专注统计验收（临时目录存档）+ 出图。
    /// batchmode: -executeMethod WhaleFocus.TestStats.Run   （搜 STATS TEST）
    ///            -executeMethod WhaleFocus.TestStats.Shot  （docs/preview/L_stats.png）
    /// </summary>
    public static class TestStats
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
            const string today = "2026-03-01";   // 跨月：昨天是 02-28

            // 1) 空 lastDate → 1
            int s = 7; string d = "";
            StatsMath.OnFocus(ref s, ref d, today);
            Check("空 lastDate → streak 1", s == 1 && d == today, $"{s} {d}");
            s = 3; d = null;
            StatsMath.OnFocus(ref s, ref d, today);
            Check("null lastDate → streak 1", s == 1 && d == today, $"{s} {d}");

            // 2) 同日 → 不变
            s = 4; d = today;
            StatsMath.OnFocus(ref s, ref d, today);
            StatsMath.OnFocus(ref s, ref d, today);
            Check("同日两次 → 不变", s == 4 && d == today, $"{s} {d}");
            Check("SameDay", StatsMath.SameDay(today, today) && !StatsMath.SameDay("2026-02-28", today) && !StatsMath.SameDay("", ""));

            // 3) 昨天 → +1（跨月）
            s = 4; d = "2026-02-28";
            StatsMath.OnFocus(ref s, ref d, today);
            Check("昨天（跨月）→ +1", s == 5 && d == today, $"{s} {d}");
            s = 9; d = "2025-12-31";
            StatsMath.OnFocus(ref s, ref d, "2026-01-01");
            Check("昨天（跨年）→ +1", s == 10, s.ToString());

            // 4) 前天/更早 → 1
            s = 4; d = "2026-02-27";
            StatsMath.OnFocus(ref s, ref d, today);
            Check("前天 → 1", s == 1 && d == today, $"{s} {d}");
            s = 4; d = "2025-01-01";
            StatsMath.OnFocus(ref s, ref d, today);
            Check("更早 → 1", s == 1, s.ToString());
            s = 4; d = "2026-03-05";
            StatsMath.OnFocus(ref s, ref d, today);
            Check("未来日期 → 1", s == 1 && d == today, $"{s} {d}");

            // 5) 非法 → 1 且不抛
            bool threw = false;
            try
            {
                s = 4; d = "昨天吧";
                StatsMath.OnFocus(ref s, ref d, today);
                Check("非法 lastDate → 1", s == 1 && d == today, $"{s} {d}");
                s = 4; d = "2026-02-30";
                StatsMath.OnFocus(ref s, ref d, today);
                Check("不存在的日期 → 1", s == 1, s.ToString());
                s = 4; d = "2026-02-28";
                StatsMath.OnFocus(ref s, ref d, "garbage");
                Check("非法 today → 1", s == 1, s.ToString());
                s = 4; d = "2026-02-28";
                StatsMath.OnFocus(ref s, ref d, null);
                Check("null today → 1", s == 1, s.ToString());
            }
            catch (Exception e) { threw = true; Debug.LogError(e); }
            Check("非法日期不抛", !threw);

            string dir = Path.Combine(Path.GetTempPath(), "wf_stats_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            GameObject appGo = null, canvasGo = null;
            try
            {
                // 6) 存档往返；跨天只清今日字段
                var st = new PomodoroStore(dir);
                st.Load();
                st.Data.lifetimeFocusSeconds = 45000;
                st.Data.streakDays = 4;
                st.Data.lastFocusDate = PomodoroStore.Today;
                st.Save();
                var back = new PomodoroStore(dir).Load();
                Check("存档往返 lifetime/streak/lastDate", back.lifetimeFocusSeconds == 45000 && back.streakDays == 4 && back.lastFocusDate == PomodoroStore.Today);

                File.WriteAllText(st.FilePath,
                    "{\"date\":\"2000-01-01\",\"completedFocus\":5,\"totalFocusSeconds\":7500,\"lifetimeFocusSeconds\":90000,\"streakDays\":6,\"lastFocusDate\":\"1999-12-31\"}");
                var nd = new PomodoroStore(dir).Load();
                Check("跨天：今日清零", nd.completedFocus == 0 && nd.totalFocusSeconds == 0);
                Check("跨天：lifetime/streak 不动", nd.lifetimeFocusSeconds == 90000 && nd.streakDays == 6 && nd.lastFocusDate == "1999-12-31");

                File.WriteAllText(st.FilePath, "{\"dailyGoal\":6}");
                var old = new PomodoroStore(dir).Load();
                Check("旧存档默认 0/0/空", old.lifetimeFocusSeconds == 0 && old.streakDays == 0 && old.lastFocusDate == "");

                // 7) 完成一个番茄 → lifetime += focusMinutes*60，streak 记上
                File.Delete(st.FilePath);
                var store = new PomodoroStore(dir);
                appGo = new GameObject("TestApp");
                var app = appGo.AddComponent<WhaleFocusApp>();
                app.store = store;
                app.Init();
                double now = 0;
                app.Core.Clock = () => now;
                app.Core.focusMinutes = 3;
                int before = store.Data.lifetimeFocusSeconds;
                app.Core.StartFocus();
                now += 3 * 60 + 1;
                app.Core.Tick();
                Check("完成番茄 → lifetime += focusMinutes*60", store.Data.lifetimeFocusSeconds == before + 180, store.Data.lifetimeFocusSeconds.ToString());
                Check("完成番茄 → streak 1 / lastDate 今天", store.Data.streakDays == 1 && store.Data.lastFocusDate == PomodoroStore.Today);
                var disk = new PomodoroStore(dir).Load();
                Check("完成番茄 → 已落盘", disk.lifetimeFocusSeconds == before + 180 && disk.streakDays == 1);

                app.Core.StartFocus();
                now += 3 * 60 + 1;
                app.Core.Tick();
                Check("同日第二个 → lifetime 累加、streak 仍 1", store.Data.lifetimeFocusSeconds == before + 360 && store.Data.streakDays == 1);

                // 面板：数值 + 开关 + 热键规则
                store.Data.lifetimeFocusSeconds = 45000;   // 12.5 小时
                store.Data.streakDays = 4;
                canvasGo = new GameObject("TestCanvas", typeof(RectTransform));
                canvasGo.AddComponent<Canvas>();
                var panel = StatsPanel.Create(canvasGo.transform, store);
                Check("初始关闭", !StatsPanel.IsOpen && !panel.IsShown);
                panel.Toggle();
                Check("Toggle → 打开", StatsPanel.IsOpen);
                Check("今日 2 个番茄", panel.todayCount.text == "今日 2 个番茄", panel.todayCount.text);
                Check("今日 6 分钟", panel.todayMinutes.text == "今日 6 分钟", panel.todayMinutes.text);
                Check("累计 12.5 小时", panel.lifetimeHours.text == "累计 12.5 小时", panel.lifetimeHours.text);
                Check("连续 4 天", panel.streak.text == "连续 4 天", panel.streak.text);
                store.Data.lastFocusDate = "2000-01-01";
                panel.Toggle(); panel.Toggle();
                Check("断档后显示连续 0 天", panel.streak.text == "连续 0 天", panel.streak.text);
                panel.Toggle();
                Check("再 Toggle → 关闭", !StatsPanel.IsOpen);
                Check("热键：平时响应", StatsPanel.ShouldHandleHotkey(false, false, false));
                Check("热键：设置开着不响应", !StatsPanel.ShouldHandleHotkey(true, false, false));
                Check("热键：待办开着不响应", !StatsPanel.ShouldHandleHotkey(false, true, false));
                Check("热键：打字时不响应", !StatsPanel.ShouldHandleHotkey(false, false, true));
            }
            finally
            {
                if (canvasGo != null) UnityEngine.Object.DestroyImmediate(canvasGo);
                if (appGo != null) UnityEngine.Object.DestroyImmediate(appGo);
                try { Directory.Delete(dir, true); } catch { }
            }

            Debug.Log($"STATS TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("Stats 测试失败 fail=" + fail);
        }

        /// <summary>统计面板打开态出一张图（待办也开着，确认不重叠），不动 Layout。</summary>
        public static void Shot()
        {
            var prefab = Layout.EnsurePrefab();
            if (prefab == null) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            string dir = Path.Combine(Path.GetTempPath(), "wf_stats_shot_" + Guid.NewGuid().ToString("N"));
            var seed = new PomodoroStore(dir);
            seed.Data.date = PomodoroStore.Today;
            seed.Data.completedFocus = 3;
            seed.Data.totalFocusSeconds = 42 * 60;
            seed.Data.lifetimeFocusSeconds = 45000;
            seed.Data.streakDays = 4;
            seed.Data.lastFocusDate = PomodoroStore.Today;
            seed.Data.todos.Add(new TodoItem { text = "写完第三章读书笔记", done = true });
            seed.Data.todos.Add(new TodoItem { text = "背 20 个单词" });
            seed.Data.todos.Add(new TodoItem { text = "回复导师的邮件" });
            seed.Data.todos.Add(new TodoItem { text = "整理桌面" });
            seed.Save();

            const int W = 1600, H = 900;
            var cfg = new SceneFactory.Config
            {
                characterPrefab = prefab, width = W, height = H,
                store = new PomodoroStore(dir),
            };
            var b = SceneFactory.Build(cfg);
            double now = 0;
            b.app.Core.Clock = () => now;
            b.app.Core.phase = Phase.Idle;
            Layout.SetYaw(b, cfg.idleYaw);
            b.hud.Refresh(true);

            b.canvas.GetComponentInChildren<TodoPanel>(true).Open();
            var panel = b.canvas.GetComponentInChildren<StatsPanel>(true);
            panel.Open();
            Canvas.ForceUpdateCanvases();
            Layout.ApplySeated(b);
            ShotUtil.Render(b.camera, W, H, Path.Combine(Layout.PreviewDir, "L_stats.png"));
            Debug.Log("STATS SHOT open=" + panel.IsShown + " | " + panel.todayCount.text + " | " + panel.todayMinutes.text
                      + " | " + panel.lifetimeHours.text + " | " + panel.streak.text);
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
