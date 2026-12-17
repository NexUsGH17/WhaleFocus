using System.Text;
using UnityEditor;
using UnityEngine;
using WhaleFocus;

/// <summary>
/// 用假时钟把番茄钟跑一遍，验证阶段流转与计数。
/// batchmode: -executeMethod TestPomodoro.Run
/// </summary>
public static class TestPomodoro
{
    public static void Run()
    {
        double now = 0;
        var core = new PomodoroCore
        {
            focusMinutes = 25,
            shortBreakMinutes = 5,
            longBreakMinutes = 15,
            roundsBeforeLongBreak = 4,
            Clock = () => now
        };

        var log = new StringBuilder();
        core.PhaseChanged += p => log.AppendLine($"  -> {p}  (t={now:F0}s)");

        core.StartFocus();
        log.AppendLine($"START {core.phase} clock={core.ClockText()}");

        // 跑 8 个阶段：专注/休息交替，验证第 4 个番茄后是长休息
        for (int stage = 0; stage < 8; stage++)
        {
            double span = core.TotalSecondsFor(core.phase);
            now += span;          // 直接跨过终点
            core.Tick();
            log.AppendLine($"after stage {stage + 1}: phase={core.phase} done={core.completedFocus} clock={core.ClockText()}");
        }

        // 暂停/恢复
        now = 5000;
        core.StartFocus();
        now += 60; core.Tick();
        core.Pause();
        double atPause = core.RemainingSeconds;
        now += 600;   // 暂停期间时间流逝不该消耗
        core.Tick();
        double afterIdle = core.RemainingSeconds;
        core.Resume();
        now += 30; core.Tick();
        log.AppendLine($"pad: atPause={atPause:F1} afterIdle={afterIdle:F1} afterResume={core.RemainingSeconds:F1}");

        Debug.Log("=== POMODORO TEST ===\n" + log);
    }
}
