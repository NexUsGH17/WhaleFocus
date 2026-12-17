using System;
using UnityEngine;

namespace WhaleFocus
{
    public enum Phase { Idle, Focus, ShortBreak, LongBreak }
    public enum Mode { Idle, Focus }   // 表现层：挂机 / 专注

    /// <summary>
    /// 番茄钟状态机。纯逻辑，不碰 Unity 渲染与 UI，方便单独测试。
    /// 时间用绝对时间戳计算（endUtc），所以后台挂起、断点、系统休眠都不会丢时间。
    /// </summary>
    [Serializable]
    public class PomodoroCore
    {
        public int focusMinutes = 25;
        public int shortBreakMinutes = 5;
        public int longBreakMinutes = 15;
        public int roundsBeforeLongBreak = 4;

        public Phase phase = Phase.Idle;
        public int completedFocus = 0;      // 今日完成的番茄数
        public int roundIndex = 0;          // 当前是第几轮（0 起）

        /// 可注入的时钟，默认用 unscaled 时间；测试时替换成可控的假时钟。
        public Func<double> Clock = () => Time.unscaledTimeAsDouble;

        double endRealtime;                 // 用 unscaled 时间，暂停时冻结
        double remainAtPause;
        bool running;
        double duration;
        public bool waitAfterBreak;
        public bool Waiting { get; private set; }
        public event Action StateChanged;
        public double Duration => phase == Phase.Idle ? TotalSecondsFor(Phase.Focus) :
            duration > 0 ? duration : TotalSecondsFor(phase);
        public int UntilLong => Math.Max(1,roundsBeforeLongBreak) - roundIndex % Math.Max(1,roundsBeforeLongBreak);
        public int CurrentRound => (phase == Phase.LongBreak || phase==Phase.ShortBreak) && roundIndex>0
            ? (roundIndex-1)%Math.Max(1,roundsBeforeLongBreak)+1 : roundIndex%Math.Max(1,roundsBeforeLongBreak)+1;
        public void StopSession()
        {
            running=false; Waiting=false; duration=remainAtPause=0; phase=Phase.Idle;
            PhaseChanged?.Invoke(phase);
            StateChanged?.Invoke();
        }
        public void SetWait(bool wait){waitAfterBreak=wait;StateChanged?.Invoke();}
        public void SetPreset(int focus, int rest, int longer)
        {
            focusMinutes= Math.Max(1,Math.Min(180,focus));
            shortBreakMinutes=Math.Max(1,Math.Min(60,rest));
            longBreakMinutes=Math.Max(1,Math.Min(60,longer));
            if(Waiting) duration=remainAtPause=TotalSecondsFor(phase);
            StateChanged?.Invoke();
        }

        public event Action<Phase> PhaseChanged;
        public event Action<int> FocusCompleted;

        public bool Running => running;

        public double RemainingSeconds
        {
            get
            {
                if (!running)
                {
                    // 还没开始（Idle）时显示这一轮专注的整段时间，而不是 00:00
                    if (remainAtPause > 0) return remainAtPause;
                    return TotalSecondsFor(phase == Phase.Idle ? Phase.Focus : phase);
                }
                return Math.Max(0, endRealtime - Clock());
            }
        }

        public float Progress
        {
            get
            {
                double total = Duration;
                if (total <= 0) return 0f;
                return (float)(1.0 - RemainingSeconds / total);
            }
        }

        public double TotalSecondsFor(Phase p)
        {
            switch (p)
            {
                case Phase.Focus: return focusMinutes * 60.0;
                case Phase.ShortBreak: return shortBreakMinutes * 60.0;
                case Phase.LongBreak: return longBreakMinutes * 60.0;
                default: return 0;
            }
        }

        public void StartFocus()
        {
            Enter(Phase.Focus);
        }

        public void Pause()
        {
            if (!running) return;
            if (Clock() >= endRealtime) { Tick(); return; }
            remainAtPause = RemainingSeconds;
            running = false;
            StateChanged?.Invoke();
        }

        public void Resume()
        {
            if (running || phase==Phase.Idle) return;
            if (Waiting) duration=remainAtPause=TotalSecondsFor(phase);
            if (remainAtPause<=0) return;
            Waiting=false;
            endRealtime=Clock()+remainAtPause;
            running=true;
            StateChanged?.Invoke();
        }

        public void BeginOrResume()
        {
            if (running) return;
            if (phase==Phase.Idle) Enter(Phase.Focus);
            else Resume();
        }

        public void Reset()
        {
            running=false;
            duration=remainAtPause=TotalSecondsFor(phase);
            Waiting=phase==Phase.Focus;
            StateChanged?.Invoke();
        }

        public void Restore(Phase p, double remainingSeconds, double savedDuration=0, bool waiting=false)
        {
            if (p<Phase.Focus || p>Phase.LongBreak || !(remainingSeconds>0) || double.IsInfinity(remainingSeconds)) return;
            phase=p;
            running=false;
            Waiting=waiting && p==Phase.Focus;
            duration=savedDuration>0 && savedDuration<=10800 ? savedDuration : Math.Max(TotalSecondsFor(p),Math.Min(10800,remainingSeconds));
            remainAtPause=Math.Min(remainingSeconds,duration);
            PhaseChanged?.Invoke(p);
        }

        public void Skip()
        {
            if (phase==Phase.Idle) {StartFocus();return;}
            if (running && Clock()>=endRealtime) {Tick();return;}
            Enter(phase==Phase.Focus ? Phase.ShortBreak : Phase.Focus);
        }

        public void Tick()
        {
            if (!running || Clock()<endRealtime) return;
            running=false;
            if (phase==Phase.Focus)
            {
                completedFocus++;
                roundIndex++;
                FocusCompleted?.Invoke(completedFocus);
                Enter(roundIndex%Math.Max(1,roundsBeforeLongBreak)==0 ? Phase.LongBreak : Phase.ShortBreak);
            }
            else Enter(Phase.Focus,waitAfterBreak);
        }

        void Enter(Phase p, bool wait=false)
        {
            phase=p;
            duration=remainAtPause=TotalSecondsFor(p);
            endRealtime=Clock()+duration;
            Waiting=wait;
            running=!wait;
            PhaseChanged?.Invoke(p);
            StateChanged?.Invoke();
        }

        public string ClockText()
        {
            int total = Mathf.CeilToInt((float)RemainingSeconds);
            return $"{total / 60:00}:{total % 60:00}";
        }

        public string PhaseLabel()
        {
            switch (phase)
            {
                case Phase.Focus: return "专注中";
                case Phase.ShortBreak: return "短休息";
                case Phase.LongBreak: return "长休息";
                default: return "准备开始";
            }
        }

        /// 表现层要用的状态：专注时她面向桌子，其余时间面向你。
        public Mode PresentationMode => running && phase == Phase.Focus ? Mode.Focus : Mode.Idle;
    }
}
