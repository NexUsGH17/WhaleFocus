using System;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// 把番茄钟状态接到表现层：专注时她转向桌子，其余时间转回来；顺带负责存档。
    /// 整个应用只有这一个"大脑"，UI 只读它、点它。
    /// </summary>
    public class WhaleFocusApp : MonoBehaviour
    {
        internal bool AppearancePinned { get; set; }

        [Header("挂载")]
        public Transform characterRoot;
        public Transform chairRoot;     // 转椅：按她大腿朝向自动对齐，椅背始终在背后

        [Header("朝向（度）")]
        public float idleYaw = 160f;    // 面向相机
        public float focusYaw = 90f;    // 面向桌子

        [Header("专注时连人带椅滑向键盘（世界坐标偏移，随转身缓动）")]
        public Vector3 focusSlide;
        Vector3 characterHome;
        bool homeSet;

        [Header("转身")]
        public float turnDuration = 1.70f;
        public AnimationCurve turnEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        public PomodoroStore store;
        public MoodLight moodLight;
        public AmbientSound Ambient => GetComponent<AmbientSound>();
        public PomodoroCore Core { get; private set; }
        public Ai.AiService ai;
        public Ai.ChatConfig config => ai != null ? ai.config : null;

        /// <summary>设置面板保存后调用：立即切换陪伴模型，不用重启。</summary>
        public void ApplyProvider(Ai.ProviderConfig pc, string apiKey)
        {
            if (ai != null && pc != null) ai.ApplyProvider(pc, apiKey, store?.Data?.preferredName,
                Ai.ModelChoice.Read(store?.Data?.models, pc));
        }

        readonly FocusMotion transition = new FocusMotion();
        Mode lastMode = Mode.Idle;

        /// <summary>
        /// 手臂写字姿态的混合系数：0 = 动画自带的自然下垂手臂，1 = 桌面写字解。
        /// 与转身同一条缓动曲线升降，转身途中手臂贴着身体扫过，不会横穿胸口。
        /// </summary>
        internal bool TurningToDesk=>lastMode==Mode.Focus;
        internal bool DeskPause {get;private set;}
        internal float Gather => transition.Gather;
        public float ArmBlend => transition.Arms;
        public float GazeBlend => transition.Gaze;
        public float TurnBlend => transition.Turn;
        DateTime localDay=DateTime.Today;
        float saveTimer;


        public void Init()
        {
            if (Core != null) return;
            if (Ambient == null) gameObject.AddComponent<AmbientSound>();

            if (store == null) store = new PomodoroStore();
            var d = store.Load();

            Core = new PomodoroCore
            {
                focusMinutes = Mathf.Max(1, d.focusMinutes),
                shortBreakMinutes = Mathf.Max(1, d.shortBreakMinutes),
                longBreakMinutes = Mathf.Max(1, d.longBreakMinutes),
                roundsBeforeLongBreak = Mathf.Max(1, d.roundsBeforeLongBreak),
                completedFocus = d.completedFocus,
                roundIndex = d.completedFocus,
                waitAfterBreak = d.waitAfterBreak,
                Clock = () => Time.unscaledTimeAsDouble,
            };

            if (d.phase > (int)Phase.Idle && d.remaining > 0f)
                Core.Restore((Phase)d.phase, d.remaining, d.duration, d.waiting);
            Core.StateChanged += SaveNow;

            Core.PhaseChanged += OnPhaseChanged;
            Core.FocusCompleted += OnFocusCompleted;
            if (moodLight != null) moodLight.Apply(MoodLight.FromPhase(Core.phase), true);

            lastMode = Core.PresentationMode;
            transition.Snap(lastMode==Mode.Focus);
            float fromYaw = lastMode == Mode.Focus ? focusYaw : idleYaw;
            if (characterRoot != null)
                characterRoot.rotation = Quaternion.Euler(0f, fromYaw, 0f);

            Debug.Log($"[WhaleFocus] 启动：今日 {Core.completedFocus} 个番茄，阶段 {Core.phase}，显示 {Core.ClockText()}");
        }

        void Awake() { Init(); }

        /// <summary>WF_FORCE_FOCUS=1: start a focus session at launch (player screenshot verification only).</summary>
        void Start()
        {
            if (Environment.GetEnvironmentVariable("WF_FORCE_FOCUS") != "1" || Core == null || Core.Running) return;
            if (Core.phase == Phase.Focus) Core.Resume(); else Core.StartFocus();
            Debug.Log("[WF] FORCE FOCUS");
        }

        void OnDestroy()
        {
            if (Core == null) return;
            Core.StateChanged -= SaveNow;
            Core.PhaseChanged -= OnPhaseChanged;
            Core.FocusCompleted -= OnFocusCompleted;
        }

        void OnApplicationQuit() { SaveNow(); }
        void OnApplicationPause(bool paused) { if (paused) SaveNow(); }

        void OnFocusCompleted(int count)
        {
            if (store == null) return;
            store.Data.completedFocus = count;
            store.Data.totalFocusSeconds += (int)Core.Duration;
            store.Data.lifetimeFocusSeconds += (int)Core.Duration;
            int s = store.Data.streakDays; string d = store.Data.lastFocusDate;
            StatsMath.OnFocus(ref s, ref d, PomodoroStore.Today);
            store.Data.streakDays = s; store.Data.lastFocusDate = d;
        }

        /// <summary>把当前阶段与剩余时间也存下来，重开时显示"已暂停"，不偷时间。</summary>
        public void SaveNow()
        {
            if (Core == null || store == null) return;
            store.Data.phase = (int)Core.phase;
            store.Data.waitAfterBreak=Core.waitAfterBreak;
            store.Data.waiting=Core.Waiting;
            store.Data.duration=(float)Core.Duration;
            store.Data.focusMinutes=Core.focusMinutes;
            store.Data.shortBreakMinutes=Core.shortBreakMinutes;
            store.Data.longBreakMinutes=Core.longBreakMinutes;
            store.Data.remaining = Core.phase == Phase.Idle ? 0f : (float)Core.RemainingSeconds;
            store.Save();
        }

        void OnPhaseChanged(Phase p)
        {
            if (moodLight != null) moodLight.Apply(MoodLight.FromPhase(p));
            SetMode(p == Phase.Focus && Core != null && Core.Running ? Mode.Focus : Mode.Idle);
        }

        /// <summary>切换朝向；同一模式重复调用不重启插值。</summary>
        /// <summary>字段被外部（SceneFactory）赋值后，立刻按当前阶段把朝向摆正。Awake 早于赋值，必须补这一下。</summary>
        public void ApplyYawNow()
        {
            var mode = (Core != null && Core.phase == Phase.Focus && Core.Running) ? Mode.Focus : Mode.Idle;
            lastMode = mode;
            DeskPause=false;
            float toYaw = mode == Mode.Focus ? focusYaw : idleYaw;
            transition.Snap(mode==Mode.Focus);
            if (characterRoot != null) characterRoot.rotation = Quaternion.Euler(0f, toYaw, 0f);
            Slide();
            Debug.Log($"[WF] YAW applied mode={mode} yaw={toYaw:F1}");
        }

        void SetMode(Mode mode)
        {
            if (mode == lastMode) return;
            lastMode = mode;
        }

        void Update()
        {
            CheckNewDay();
            Core?.Tick();

            // 短暂停留在桌边，休息和停止则收手转身。
            if (Core != null)
            {
                bool focus=Core.phase==Phase.Focus;
                bool running=focus && Core.Running;
                bool hold=transition.HoldDesk(Time.unscaledDeltaTime,running,focus&&!Core.Waiting);
                bool working=Ai.ProjectAgent.Pose(running);
                DeskPause=hold&&!working&&Ai.ProjectAgent.Pose(true);
                var wanted=working||DeskPause?Mode.Focus:Mode.Idle;
                SetMode(wanted);
            }
            StepVisual(Time.unscaledDeltaTime);

            // 阶段一变就落盘；跑着时每 30 秒补存一次，崩溃/断电最多丢 30 秒
            saveTimer += Time.unscaledDeltaTime;
            if (saveTimer >= 30f) { saveTimer = 0f; if (Core != null && Core.Running) SaveNow(); }


        }

        void LateUpdate() { }

        public void AlignChair() => Slide();

        /// <summary>跨过零点就把今日计数清零，不用重启。</summary>
        void CheckNewDay()
        {
            if (store == null || Core == null) return;
            if (localDay==DateTime.Today) return;
            localDay=DateTime.Today;
            store.Data.date=PomodoroStore.Today;
            store.Data.completedFocus=store.Data.totalFocusSeconds=0;
            Core.completedFocus = 0;
            Core.roundIndex = 0;
            store.Save();
        }

        // 给 batchmode / 编辑器截图用：手动推进时间
        public void StepVisual(float dt)
        {
            if(TurningToDesk && characterRoot && transition.Turn<=0 &&
                characterRoot.TryGetComponent<CompanionMotion>(out var actor) && actor.isActiveAndEnabled &&
                actor.Rest.HandsBusy)return;
            transition.Advance(dt,turnDuration,TurningToDesk);
            if(characterRoot!=null)
            {
                var e=characterRoot.eulerAngles;
                e.y=Mathf.LerpAngle(idleYaw,focusYaw,transition.Turn);
                characterRoot.eulerAngles=e;
            }
            Slide();
        }

        /// <summary>连人带椅按独立滑动曲线 在原位与"贴桌"位之间滑动（挂机时回原位）。</summary>
        Transform fittedActor;
        float depth,settle;
        void Slide()
        {
            if(!characterRoot)return;
            if(!homeSet){
                characterHome=characterRoot.position;
                homeSet=true;
            }
            characterRoot.position=characterHome+focusSlide*transition.Roll;
            if(!chairRoot)return;
            // The imported chair's pivot is forward of the centre of the cushion.
            // Follow the pelvis, including the first frame and changes of outfit.
            chairRoot.rotation=Quaternion.Euler(0,characterRoot.eulerAngles.y,0);
            if(fittedActor!=characterRoot){
                fittedActor=characterRoot;
                var id=characterRoot.GetComponent<CastModel>()?.Id;
                depth=id switch {
                    "openai"=>.110f, "deepseek" or "qwen"=>.100f,
                    "xai"=>.084f, _=>.075f
                };
                settle=id switch {
                    "deepseek" or "openai" or "qwen" => .032f,
                    "gemini" => .045f, _=>.052f
                };
            }
            var contact=characterRoot.position;
            contact.y=SceneFactory.ChairSpot.y;
            var rear=chairRoot.right;
            chairRoot.position=contact-rear*(depth+settle*transition.Roll);
            Shader.SetGlobalVector("_WFChair", new Vector4(chairRoot.position.x,chairRoot.position.z,rear.x,rear.z));
        }
    }
}
