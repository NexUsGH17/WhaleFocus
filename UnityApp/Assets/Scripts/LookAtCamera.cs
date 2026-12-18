using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// 挂机/休息/暂停时让她抬头看镜头（眼神接触）；专注时淡出，让她看显示器。
    /// 自举：AfterSceneLoad 建一个宿主，懒查找 WhaleFocusApp / 头骨 / 相机，不需要改 SceneFactory。
    /// 先调整头颈，再叠加双眼视线，在 SitPose(10000)/ArmIk(10001) 之后执行。
    /// </summary>
    [DefaultExecutionOrder(10010)]
    public sealed class LookAtCamera : MonoBehaviour
    {
        public float maxYaw = 35f, maxPitch = 18f;
        public float smoothTime = 0.3f;
        public float neckWeight = 0.3f;

        WhaleFocusApp app;
        Transform head, neck, eyeL, eyeR;
        Camera cam;
        CompanionMotion motion;
        Vector3 localFwd;                 // 脸朝向（头骨局部空间），由双眼推出
        float yaw, pitch, weight, yawVel, pitchVel, weightVel;
        Quaternion headBase, neckBase;
        bool applied, ready, eyesApplied, procedural;
        Quaternion leftBase, rightBase;
        Vector3 leftOrigin, rightOrigin;
        float nextSearch,ackAt=-10;
        bool nod;
        public void Acknowledge(bool nodding){ackAt=Time.unscaledTime;nod=nodding;}

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindAnyObjectByType<LookAtCamera>() != null) return;
            var go = new GameObject("LookAtCamera");
            DontDestroyOnLoad(go);
            go.AddComponent<LookAtCamera>();
        }

        bool Bind()
        {
            if (ready && head != null && app != null && cam != null) return true;
            ready = false;
            if (Time.unscaledTime < nextSearch) return false;
            nextSearch = Time.unscaledTime + 0.5f;
            app = app != null ? app : FindAnyObjectByType<WhaleFocusApp>();
            if (app == null || app.characterRoot == null) return false;
            cam = FindCamera();
            if (cam == null) return false;
            return Setup(app, app.characterRoot, cam);
        }

        static Camera FindCamera()
        {
            if (Camera.main != null) return Camera.main;
            Camera best = null;
            foreach (var c in FindObjectsByType<Camera>())
                if (c.isActiveAndEnabled && c.targetTexture == null && (best == null || c.depth > best.depth)) best = c;
            return best;
        }

        bool Setup(WhaleFocusApp a, Transform root, Camera c)
        {
            app = a; cam = c;
            motion = root.GetComponent<CompanionMotion>();
            procedural = root.GetComponent<CastModel>() != null;
            yaw=pitch=weight=yawVel=pitchVel=weightVel=0f;
            applied=eyesApplied=false;
            head = neck = eyeL = eyeR = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (head == null && t.name.EndsWith("Head") && !t.name.EndsWith("HeadTop_End")) head = t;
                else if (neck == null && t.name.EndsWith("Neck")) neck = t;
                else if (eyeL == null && t.name.EndsWith("LeftEye")) eyeL = t;
                else if (eyeR == null && t.name.EndsWith("RightEye")) eyeR = t;
            }
            if (head == null) return false;
            if (neck != null && head.parent != neck) neck = null;   // 只在 Neck 是 Head 直接父骨时分担
            localFwd = Quaternion.Inverse(head.rotation) * FaceForward();
            ready = true;
            Debug.Log($"[WF] LookAtCamera bound head={head.name} neck={(neck != null ? neck.name : "-")} cam={cam.name}");
            return true;
        }

        Vector3 FaceForward()
        {
            if (eyeL != null && eyeR != null)
            {
                var right = eyeR.position - eyeL.position;
                var up = Vector3.ProjectOnPlane(Vector3.up, right).normalized;
                var fwd = Vector3.Cross(right.normalized, up);
                if (Vector3.Dot((eyeL.position + eyeR.position) * 0.5f - head.position, fwd) < 0f) fwd = -fwd;
                return fwd;
            }
            return app.characterRoot.forward;
        }

        Vector3 EyeCenter() => eyeL != null && eyeR != null ? (eyeL.position + eyeR.position) * 0.5f : head.position;

        bool WantLook() => !Ai.ProjectAgent.Pose(app.Core != null && app.Core.phase == Phase.Focus && app.Core.Running);

        void OnDisable() => Restore();
        void Update() { if(!procedural)Restore(); }
        void Restore()
        {
            // 动画求值前还原，防止 Animator 不写头骨时偏移累加
            if (applied && head != null)
            {
                head.localRotation = headBase;
                if (neck != null) neck.localRotation = neckBase;
            }
            if (eyesApplied)
            {
                if (eyeL) eyeL.SetLocalPositionAndRotation(leftOrigin, leftBase);
                if (eyeR) eyeR.SetLocalPositionAndRotation(rightOrigin, rightBase);
                eyesApplied = false;
            }
            applied = false;
        }

        void LateUpdate()
        {
            if(procedural)Restore();
            if (!Bind()) return;
            Step(Time.unscaledDeltaTime);
        }

        /// <summary>编辑器出图用：瞬时到位（不平滑）。</summary>
        public static void ApplyOnce(WhaleFocusApp a, Transform root, Camera c)
        {
            var go = new GameObject("LookAtCamera_Editor") { hideFlags = HideFlags.HideAndDontSave };
            var l = go.AddComponent<LookAtCamera>();
            l.enabled = false;
            if (l.Setup(a, root, c)) { l.Step(-1f); Debug.Log($"[WF] LookAtCamera once yaw={l.yaw:F1} pitch={l.pitch:F1} w={l.weight:F2}"); }
            Object.DestroyImmediate(go);
        }

        void Step(float dt)
        {
            headBase = head.localRotation;
            if (neck != null) neckBase = neck.localRotation;

            // 当前（动画后）脸朝向 → 目标方向的偏航/俯仰误差，夹紧
            var fwd = head.rotation * localFwd;
            var to = cam.transform.position - EyeCenter();
            var fFlat = Vector3.ProjectOnPlane(fwd, Vector3.up);
            var tFlat = Vector3.ProjectOnPlane(to, Vector3.up);
            float wantYaw = 0f, wantPitch = 0f;
            if (fFlat.sqrMagnitude > 1e-6f && tFlat.sqrMagnitude > 1e-6f)
            {
                wantYaw = Mathf.Clamp(Vector3.SignedAngle(fFlat, tFlat, Vector3.up), -maxYaw, maxYaw);
                float curP = Mathf.Asin(Mathf.Clamp(fwd.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                float tgtP = Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                wantPitch = Mathf.Clamp(tgtP - curP, -maxPitch, maxPitch);
            }
            float wantW = dt<0f ? (WantLook()?1f:0f) : 1f-app.GazeBlend;

            if (dt < 0f) { yaw = wantYaw; pitch = wantPitch; weight = wantW; }
            else
            {
                yaw = Mathf.SmoothDamp(yaw, wantYaw, ref yawVel, smoothTime, Mathf.Infinity, dt);
                pitch = Mathf.SmoothDamp(pitch, wantPitch, ref pitchVel, smoothTime, Mathf.Infinity, dt);
                weight = Mathf.SmoothDamp(weight,wantW,ref weightVel,.105f,Mathf.Infinity,dt);
            }
            bool animated = motion && motion.isActiveAndEnabled;
            float working = animated ? app.ArmBlend * (1f - weight) : 0f;
            if (weight < 0.001f && working < 0.001f) return;

            // 由夹紧后的角度重建目标方向（相对动画朝向），再拆给 Neck / Head
            float y = yaw * weight, p = pitch * weight;
            if (animated)
            {
                y += weight * (motion.Beat.Yaw - 3.0f * motion.Glance + 0.55f * motion.Breath);
                p -= weight * (1.35f * motion.Glance - motion.Beat.Pitch + 0.48f * motion.Blink);
                // Counter the spine lean once, as an absolute pitch offset.
                p += FocusMotion.CounterLean(app.ArmBlend,ArmIk.TypingPose?ArmIk.TypeLean:16f);
                // Read along the display, with short glances down to the keys.
                y += working * (1.15f * motion.Shift - 1.4f * motion.Reading + 1.3f*motion.Phrase.Scan);
                p += working * (2.0f - 6.8f * motion.Reading - 0.36f * motion.Breath + .8f*motion.Phrase.Rest);
                p -= app.Gather*4.3f;
            }
            if(animated){
                motion.CameraSide=Mathf.Clamp(wantYaw/12f,-1,1);
                var g=motion.Gesture;
                y=Mathf.Lerp(y,yaw*weight,g.attention)+g.yaw;
                p=Mathf.Lerp(p,pitch*weight,g.attention)+g.pitch;
                y=Mathf.Lerp(y,yaw,g.look);
                p=Mathf.Lerp(p,pitch,g.look);
                var rest=motion.Rest;
                float away=(1-Mathf.Max(g.attention,motion.engage))*weight;
                y-=away*(8f+4f*motion.Shift);
                y=Mathf.Lerp(y,20f+motion.Shift*1.5f,motion.Lounge*away);
                p-=away*(3f+5f*rest.fidget+motion.Lounge*3.5f);
                y=Mathf.Lerp(y,yaw,motion.engage);
                p=Mathf.Lerp(p,pitch,motion.engage);
                // Track the cup on its way up, then raise the chin for the sip.
                y=Mathf.Lerp(y,Mathf.Lerp(6f,-12f,rest.lift),rest.grasp);
                p=Mathf.Lerp(p,-14f+12f*rest.lift+4.5f*rest.sip,rest.grasp);
                p+=rest.stretch*6+rest.brush*3;
                // Head follows the eyes, without pulling a hand away from the mug or face.
                float window=motion.WindowLook*weight;
                if(window>.001f){
                    var toGlass=Vector3.ProjectOnPlane(new Vector3(.1f,1.4f,SceneFactory.WindowWallZ)-head.position,Vector3.up);
                    y=Mathf.Lerp(y,Mathf.Clamp(Vector3.SignedAngle(fFlat,toGlass,Vector3.up),-31,31),window);
                    p=Mathf.Lerp(p,3.5f,window);
                }
            }
            float elapsed=Time.unscaledTime-ackAt;
            if(dt>=0 && elapsed>=0 && elapsed<1.6f && wantW>0f)
            {
                float pulse=Mathf.Sin(Mathf.PI*elapsed/1.6f);
                float amount=pulse*pulse*weight;
                y=Mathf.Lerp(y,yaw,amount);
                p=Mathf.Lerp(p,pitch,amount)+amount*(nod?-5.2f:2.4f);
            }
            y = Mathf.Clamp(y, -maxYaw - 3f, maxYaw + 3f);
            p = Mathf.Clamp(p, -maxPitch - 3f, maxPitch + 3f);
            var flat = fFlat.sqrMagnitude > 1e-6f ? fFlat.normalized : Vector3.forward;
            float curPitch = Mathf.Asin(Mathf.Clamp(fwd.normalized.y, -1f, 1f));
            float newPitch = curPitch + p * Mathf.Deg2Rad;
            var dirFlat = Quaternion.AngleAxis(y, Vector3.up) * flat;
            var dir = dirFlat * Mathf.Cos(newPitch) + Vector3.up * Mathf.Sin(newPitch);
            var delta = Quaternion.FromToRotation(fwd, dir);

            if (neck != null)
            {
                neck.rotation = Quaternion.Slerp(Quaternion.identity, delta, neckWeight) * neck.rotation;
                fwd = head.rotation * localFwd;
            }
            head.rotation = Quaternion.FromToRotation(fwd, dir) * head.rotation;
            if (animated)
            {
                float tilt=motion.Gesture.roll+(1-motion.Gesture.attention)*weight*
                    (motion.Beat.Roll+1.8f*motion.Glance-motion.Shift+motion.Lounge*3.8f);
                if(motion.Actor=="deepseek")tilt+=motion.Rest.brush*(2.2f+1.2f*motion.Rest.sweep);
                head.rotation=Quaternion.AngleAxis(tilt,dir)*head.rotation;
            }
            if (animated && dt >= 0f && eyeL && eyeR)
            {
                leftOrigin = eyeL.localPosition;
                rightOrigin = eyeR.localPosition;
                leftBase = eyeL.localRotation;
                rightBase = eyeR.localRotation;
                // The iris sits just in front of a shallow eye socket.
                Vector2 gaze = motion.Gaze * (0.32f * (1f - motion.Blink));
                var right = Vector3.Cross(Vector3.up, dir).normalized;
                var aim = Quaternion.AngleAxis(gaze.x, Vector3.up) * Quaternion.AngleAxis(-gaze.y, right);
                eyeL.rotation = aim * eyeL.rotation;
                eyeR.rotation = aim * eyeR.rotation;
                // Keep the inner edge in front of the fixed sclera at oblique angles.
                var lift = dir * (0.00044f * gaze.magnitude);
                eyeL.position += lift;
                eyeR.position += lift;
                eyesApplied = true;
            }
            if(animated && dt>=0)motion.AfterLook(head,cam);
            applied = true;
        }
    }
}
