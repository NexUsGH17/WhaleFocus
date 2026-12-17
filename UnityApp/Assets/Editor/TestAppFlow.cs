using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WhaleFocus;

/// <summary>
/// 无渲染验收：假时钟跑状态机、存档往返、真点 HUD 按钮。
/// batchmode: -executeMethod TestAppFlow.Run   （日志里搜 PASS / FAIL / FLOW RESULT）
/// </summary>
public static class TestAppFlow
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
        CoreFlow();
        Persistence();
        HudButtons();
        Debug.Log($"FLOW RESULT pass={pass} fail={fail}");
        if (fail > 0) Debug.LogError("FLOW FAILED");
    }

    static void CoreFlow()
    {
        double now = 0;
        var core = new PomodoroCore { Clock = () => now };

        Check("初始 25:00", core.ClockText() == "25:00", core.ClockText());
        Check("初始 Idle 且不走", core.phase == Phase.Idle && !core.Running);
        Check("初始进度 0", core.Progress <= 0.0001f);

        core.StartFocus();
        Check("开始 → Focus", core.phase == Phase.Focus && core.Running);
        Check("表现模式 = Focus", core.PresentationMode == Mode.Focus);

        now = 60;
        Check("1 分钟 → 24:00", core.ClockText() == "24:00", core.ClockText());
        Check("进度 ≈ 4%", Math.Abs(core.Progress - 0.04f) < 0.005f, core.Progress.ToString("F3"));

        core.Pause();
        double paused = core.RemainingSeconds;
        now += 600;
        Check("暂停不消耗", Math.Abs(core.RemainingSeconds - paused) < 0.001);

        core.BeginOrResume();
        now += 120;
        Check("继续 → 22:00", core.ClockText() == "22:00", core.ClockText());

        int completed = 0;
        core.FocusCompleted += n => completed = n;

        now += core.RemainingSeconds;
        core.Tick();
        Check("第 1 个番茄结算", completed == 1 && core.completedFocus == 1);
        Check("进短休息 05:00", core.phase == Phase.ShortBreak && core.ClockText() == "05:00", core.ClockText());

        // 第 2、3 个番茄 + 休息循环
        for (int i = 2; i <= 3; i++)
        {
            now += core.RemainingSeconds; core.Tick();          // 休息结束 → 专注
            Check($"休息 → 第 {i} 轮专注", core.phase == Phase.Focus && core.Running);
            now += core.RemainingSeconds; core.Tick();          // 专注结束
            Check($"第 {i} 个番茄结算", completed == i, "completed=" + completed);
            Check($"第 {i} 轮后短休息", core.phase == Phase.ShortBreak);
        }

        // 第 4 个 → 长休息
        now += core.RemainingSeconds; core.Tick();              // 休息结束
        now += core.RemainingSeconds; core.Tick();              // 专注结束
        Check("第 4 个番茄结算", completed == 4, "completed=" + completed);
        Check("4 轮后进长休息 15:00", core.phase == Phase.LongBreak && core.ClockText() == "15:00", core.ClockText());
        Check("长休息表现 = Idle", core.PresentationMode == Mode.Idle);

        core.Skip();
        Check("跳过 → 下一轮专注", core.phase == Phase.Focus && core.Running);

        core.Pause();
        core.Reset();
        Check("重置 → 停表、满时长", !core.Running && Math.Abs(core.RemainingSeconds - 25 * 60) < 0.5);

        var restored = new PomodoroCore { Clock = () => 0 };
        restored.Restore(Phase.Focus, 300);
        Check("存档恢复 05:00 且暂停", !restored.Running && restored.ClockText() == "05:00", restored.ClockText());

        var skipFromIdle = new PomodoroCore { Clock = () => 0 };
        skipFromIdle.Skip();
        Check("Idle 直接跳过 → 专注", skipFromIdle.phase == Phase.Focus);
    }

    static void Persistence()
    {
        var dir = Path.Combine(Path.GetTempPath(), "wf_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new PomodoroStore(dir);
            var d = store.Load();
            Check("空存档 → 今日 0 个", d.completedFocus == 0 && d.date == PomodoroStore.Today);

            d.completedFocus = 3;
            d.totalFocusSeconds = 4500;
            d.focusMinutes = 30;
            store.Save();

            var d2 = new PomodoroStore(dir).Load();
            Check("存档往返一致", d2.completedFocus == 3 && d2.totalFocusSeconds == 4500 && d2.focusMinutes == 30,
                  $"count={d2.completedFocus} sec={d2.totalFocusSeconds} min={d2.focusMinutes}");

            var json = File.ReadAllText(store.FilePath);
            Check("日期写在存档里", json.Contains(PomodoroStore.Today));

            File.WriteAllText(store.FilePath, json.Replace(PomodoroStore.Today, "2000-01-01"));
            var d3 = new PomodoroStore(dir).Load();
            Check("跨日清零", d3.completedFocus == 0 && d3.totalFocusSeconds == 0 && d3.date == PomodoroStore.Today);
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    static void HudButtons()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var dir = Path.Combine(Path.GetTempPath(), "wf_hud_" + Guid.NewGuid().ToString("N"));
        try
        {
            var b = SceneFactory.Build(new SceneFactory.Config
            {
                characterPrefab = null,
                buildRoom = false,
                store = new PomodoroStore(dir),
            });

            double now = 0;
            var core = b.app.Core;
            core.Clock = () => now;

            var strip = b.hud.transform.Find("RoomControls");
            var mini = strip.Find("Time").GetComponent<UnityEngine.UI.Text>();
            var timer = b.hud.transform.Find("TimerPanel").GetComponent<CanvasGroup>();
            var weather = b.hud.transform.Find("WeatherCard").GetComponent<CanvasGroup>();
            Check("紧凑计时器同步初始时间", mini.text == b.hud.timerText.text);
            Check("面板隐藏时不拦截鼠标", timer.blocksRaycasts == (timer.alpha > 0));
            Check("收起详情不停止天气服务", weather.gameObject.activeInHierarchy);
            Check("聊天栏避开介绍卡", Mathf.Approximately(b.chat.Root.anchoredPosition.y,
                HudView.Edge + (timer.interactable ? HudView.IntroH + HudView.Gap : 0)));
            Check("HUD 初始 25:00", b.hud.timerText.text == "25:00", b.hud.timerText.text);
            Check("HUD 初始 准备开始", b.hud.phaseText.text == "准备开始", b.hud.phaseText.text);
            Check("HUD 初始按钮 开始专注", b.hud.primaryLabel.text == "开始专注", b.hud.primaryLabel.text);
            Check("HUD 初始今日 0", b.hud.todayText.text.Contains("0"), b.hud.todayText.text);
            Check("HUD 初始环满（挂机整圈）", b.hud.ringFill.fillAmount >= 0.99f, b.hud.ringFill.fillAmount.ToString("F3"));

            b.hud.primaryBtn.onClick.Invoke();
            Check("点开始 → Focus", core.phase == Phase.Focus && core.Running);
            Check("按钮变 暂停", b.hud.primaryLabel.text == "暂停", b.hud.primaryLabel.text);

            now = 60;
            b.hud.Refresh(false);
            Check("走 1 分钟 → HUD 24:00", b.hud.timerText.text == "24:00", b.hud.timerText.text);
            Check("紧凑计时器同步倒计时", mini.text == "24:00");
            Check("环随剩余缩短", b.hud.ringFill.fillAmount < 0.99f, b.hud.ringFill.fillAmount.ToString("F3"));

            b.hud.primaryBtn.onClick.Invoke();
            Check("再点 → 暂停", !core.Running && b.hud.primaryLabel.text == "继续" && b.hud.phaseText.text == "已暂停",
                  b.hud.primaryLabel.text + "/" + b.hud.phaseText.text);

            b.hud.skipBtn.onClick.Invoke();
            Check("点跳过 → 短休息", core.phase == Phase.ShortBreak, core.phase.ToString());

            b.hud.resetBtn.onClick.Invoke();
            Check("点重置 → 停表 05:00", !core.Running && core.ClockText() == "05:00", core.ClockText());

            // 完成一个番茄 → 今日计数 + 自动存档
            b.hud.primaryBtn.onClick.Invoke();          // 继续休息
            now += core.RemainingSeconds;
            core.Tick();                                // 休息结束 → 自动进专注
            Check("休息结束自动回专注", core.phase == Phase.Focus && core.Running);

            now += core.RemainingSeconds;
            core.Tick();                                // 专注结束 → 今日 +1
            b.hud.Refresh(true);
            Check("完成后今日计数 +1", b.hud.todayText.text.Contains("1"), b.hud.todayText.text);
            Check("完成后自动存档", File.Exists(new PomodoroStore(dir).FilePath));

            UnityEngine.Object.DestroyImmediate(b.root);
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }
}
