using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// 今日待办验收（临时目录存档）+ 出图。
    /// batchmode: -executeMethod WhaleFocus.TestTodo.Run   （搜 TODO TEST）
    ///            -executeMethod WhaleFocus.TestTodo.Shot  （docs/preview/L_todo.png）
    /// </summary>
    public static class TestTodo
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
            string dir = Path.Combine(Path.GetTempPath(), "wf_todo_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            GameObject canvasGo = null;
            try
            {
                var store = new PomodoroStore(dir);
                store.Load();
                canvasGo = new GameObject("TestCanvas", typeof(RectTransform));
                canvasGo.AddComponent<Canvas>();
                var panel = TodoPanel.Create(canvasGo.transform, store);

                Check("初始 0 条", panel.Count == 0, panel.Count.ToString());

                // 1) 新增 3 条，Reload 仍在，换个 store 读盘也在
                panel.Add("写周报");
                panel.Add("背 20 个单词");
                panel.Add("整理桌面");
                Check("新增 3 条 → Count 3", panel.Count == 3, panel.Count.ToString());
                panel.Reload();
                Check("Reload 后仍 3 条", panel.Count == 3);
                var disk = new PomodoroStore(dir).Load();
                Check("存档里 3 条且顺序对", disk.todos != null && disk.todos.Count == 3 &&
                      disk.todos[0].text == "写周报" && disk.todos[2].text == "整理桌面");
                var panel2 = TodoPanel.Create(canvasGo.transform, new PomodoroStore(dir) { });
                panel2.store.Load(); panel2.Reload();
                Check("重启（新 store + 新面板）仍 3 条", panel2.Count == 3, panel2.Count.ToString());
                UnityEngine.Object.DestroyImmediate(panel2.gameObject);

                // 2) 上限 4
                panel.Add("第四条");
                panel.Add("第五条");
                Check("第 5 条被忽略（上限 4）", panel.Count == 4, panel.Count.ToString());
                Check("存档也是 4 条", new PomodoroStore(dir).Load().todos.Count == 4);

                // 3) 勾选
                int focusBefore = store.Data.completedFocus;
                panel.ToggleDone(0);
                Check("ToggleDone(0) → done", store.Data.todos[0].done);
                Check("存档里 done == true", new PomodoroStore(dir).Load().todos[0].done);
                Check("勾选不联动番茄数", store.Data.completedFocus == focusBefore);
                var row0 = panel.panelRoot.transform.Find("Row0/Text").GetComponent<UnityEngine.UI.Text>();
                Check("完成行：前缀 ✓ + alpha 0.45", row0.text.StartsWith("✓") && Mathf.Abs(row0.color.a - 0.45f) < 0.01f, row0.text);
                var row1 = panel.panelRoot.transform.Find("Row1/Text").GetComponent<UnityEngine.UI.Text>();
                Check("未完成行：前缀 ○", row1.text.StartsWith("○") && row1.color.a > 0.99f, row1.text);

                // 4) 删除
                panel.Remove(1);
                var d = store.Data.todos;
                Check("Remove(1) → 3 条", panel.Count == 3, panel.Count.ToString());
                Check("剩下顺序正确", d[0].text == "写周报" && d[1].text == "整理桌面" && d[2].text == "第四条",
                      string.Join(",", d.ConvertAll(t => t.text)));
                Check("存档删除同步", new PomodoroStore(dir).Load().todos.Count == 3);
                Check("删除后第 4 行隐藏", !panel.panelRoot.transform.Find("Row3").gameObject.activeSelf);

                // 5) 空串
                panel.Add("");
                panel.Add("   ");
                panel.Add(null);
                Check("空串不增加", panel.Count == 3, panel.Count.ToString());

                // 越界索引不抛
                bool threw = false;
                try { panel.ToggleDone(9); panel.Remove(-1); } catch (Exception e) { threw = true; Debug.LogError(e); }
                Check("越界索引不抛", !threw && panel.Count == 3);

                // 6) 开关 + 热键规则
                Check("初始关闭", !TodoPanel.IsOpen);
                panel.Toggle();
                Check("Toggle → IsOpen", TodoPanel.IsOpen && panel.IsShown);
                panel.Toggle();
                Check("再 Toggle → 关闭", !TodoPanel.IsOpen);
                Check("热键：平时响应", TodoPanel.ShouldHandleHotkey(false, false));
                Check("热键：设置面板开着不响应", !TodoPanel.ShouldHandleHotkey(true, false));
                Check("热键：打字时不响应", !TodoPanel.ShouldHandleHotkey(false, true));

                // 旧存档没有 todos 字段也能读
                File.WriteAllText(Path.Combine(dir, "whalefocus.save.json"), "{\"dailyGoal\":6}");
                var old = new PomodoroStore(dir).Load();
                Check("旧存档 todos 非空列表", old.todos != null && old.todos.Count == 0);
            }
            finally
            {
                if (canvasGo != null) UnityEngine.Object.DestroyImmediate(canvasGo);
                try { Directory.Delete(dir, true); } catch { }
            }

            Debug.Log($"TODO TEST pass={pass} fail={fail}");
            if (fail > 0) throw new Exception("Todo 测试失败 fail=" + fail);
        }

        /// <summary>面板打开态出一张图，不动 Layout 的四张图流程。</summary>
        public static void Shot()
        {
            var prefab = Layout.EnsurePrefab();
            if (prefab == null) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            string dir = Path.Combine(Path.GetTempPath(), "wf_todo_shot_" + Guid.NewGuid().ToString("N"));
            var seed = new PomodoroStore(dir);
            seed.Data.todos.Add(new TodoItem { text = "写完第三章读书笔记", done = true });
            seed.Data.todos.Add(new TodoItem { text = "背 20 个单词" });
            seed.Data.todos.Add(new TodoItem { text = "回复导师的邮件" });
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

            var panel = b.canvas.GetComponentInChildren<TodoPanel>(true);
            panel.Open();
            Canvas.ForceUpdateCanvases();
            Layout.ApplySeated(b);
            ShotUtil.Render(b.camera, W, H, Path.Combine(Layout.PreviewDir, "L_todo.png"));
            Debug.Log("TODO SHOT open=" + panel.IsShown + " count=" + panel.Count);
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
