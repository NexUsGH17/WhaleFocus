using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>Analytic, post-animation arm placement. Distances are world-space metres.</summary>
    [DefaultExecutionOrder(10001)]
    public sealed class ArmIk : MonoBehaviour
    {
        public static bool Enabled = true;
        /// <summary>Relaxed seated arms over the clip (which crosses them over the chest). Off = raw clip.</summary>
        public static bool RelaxArms = true;
        // Upper arm: straight down, tipped outward/forward. Forearm: forward-down toward the lap.
        public static float RelaxOutward = 18f, RelaxForward = 8f;
        public static float ForeDown = 0.55f, ForeForward = 0.80f, ForeInward = 0.12f, ClavUp = 0.12f;
        public WhaleFocusApp app;
        public bool station;
        public Vector3 stationLeft, stationRight;
        public float writingPhase;
        float contactAge;
        CompanionMotion motion;
        static readonly string[] Sides={"Left","Right"};
        Transform mug,mouse;
        Vector3 homeCup,homeMouse;
        CastModel model;
        CastHands hands;
        DeskWardrobe gear;
        void Start()
        {
            motion=GetComponent<CompanionMotion>();
            model=GetComponent<CastModel>();
            hands=GetComponent<CastHands>();
            if(!model || !app)return;
            var desk=app.transform.Find("OriginalDesk");
            if(!desk)desk=transform.root.Find("OriginalDesk");
            if(!desk)return;
            mug=desk.Find("Tea service");
            mouse=desk.Find("mouse_gaming");
            gear=desk.GetComponent<DeskWardrobe>();
            if(mug)homeCup=mug.position;
            if(mouse)homeMouse=mouse.position;
        }
        void ResetDesk()
        {
            if(mouse)mouse.position=homeMouse;
            if(mug)mug.SetPositionAndRotation(homeCup,Quaternion.identity);
        }
        // One keystroke per beat. The right hand only joins once it clears the mouse.
        static readonly float[] LeftIndex = { .26f, .65f, 1.23f, 2.17f, 4.88f, 5.33f, 6.92f, 7.52f, 8.16f, 8.57f };
        static readonly float[] LeftMiddle = { .46f, 1.03f, 2.75f, 3.21f, 4.65f, 7.98f, 8.39f };
        static readonly float[] LeftRing = { .84f, 2.54f, 7.12f, 7.79f };
        static readonly float[] RightIndex = { 1.48f, 2.92f, 4.48f, 7.31f };
        static readonly float[] RightMiddle = { 2.36f, 5.13f, 6.73f };
        static readonly float[] RightRing = { 3.05f, 5.56f };
        bool requested;
        readonly Dictionary<Transform, Quaternion> originals = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<Transform, Quaternion> stage = new Dictionary<Transform, Quaternion>();
        bool staging;
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();

        // World roll around the finger direction, in the LookRotation frame. 0 matched the knuckle-up crop.
        const float LeftPalmRoll = 0f;
        const float RightPalmRoll = 0f;
        const float FingerPitch = -10f;
        const float ElbowMin = 20f;
        const float ElbowMax = 150f;
        const float InwardYaw = 12f;
        const float OutsideRadius = 0.18f;

        Transform Bone(string name)
        {
            if (bones.Count == 0)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    bones[t.name] = t;
            bones.TryGetValue("mixamorig:" + name, out var bone);
            return bone;
        }

        public void Enable(bool value) { requested = value; if (!value) Restore(); }
        public void Restore()
        {
            foreach (var pair in originals)
                if (pair.Key != null) pair.Key.localRotation = pair.Value;
            originals.Clear();
        }
        // Imported clips need a clean skeleton before Animator evaluation.
        // The procedural cast has no Animator. Keep the last complete pose
        // available to cameras until Apply restores and solves it in LateUpdate.
        void Update() { if(!model)Restore(); }
        void OnDisable() { Restore();ResetDesk();if(hands)hands.input=default; }
        void LateUpdate()
        {
            // Pause the phrase when the hand leaves the keys.
            ResetDesk();
            if(hands)hands.input=default;
            bool planted=Application.isPlaying && app && app.ArmBlend>=.9999f;
            contactAge=Mathf.MoveTowards(contactAge,planted?.18f:0f,Mathf.Min(Time.unscaledDeltaTime,.05f)*(planted?1f:2.5f));
            Apply();
            if (LogPlayer && Time.unscaledTime >= nextLog) { nextLog = Time.unscaledTime + 2f; LogPose(); }
        }

        // WF_ARM_LOG=1: player-side pose dump for verification (bone positions, palm frame, desk clearance).
        static readonly bool LogPlayer = System.Environment.GetEnvironmentVariable("WF_ARM_LOG") == "1";
        float nextLog;

        void LogPose()
        {
            string P(string n) { var t = Bone(n); return t != null ? t.position.ToString("F3") : "?"; }
            var mode = app != null && app.Core != null ? app.Core.PresentationMode.ToString() : "-";
            Debug.Log($"[WF] ARMLOG mode={mode} blend={(app != null ? app.ArmBlend : 0f):F2} root={transform.position:F3} yaw={transform.eulerAngles.y:F1} hips={P("Hips")} spine1={P("Spine1")} spine2={P("Spine2")} head={P("Head")} " +
                      $"lSh={P("LeftArm")} lEl={P("LeftForeArm")} lHand={P("LeftHand")} rSh={P("RightArm")} rEl={P("RightForeArm")} rHand={P("RightHand")} lEye={P("LeftEye")} rEye={P("RightEye")}");
            foreach (var side in new[] { "Left", "Right" })
            {
                var hand = Bone(side + "Hand"); var fore = Bone(side + "ForeArm");
                var middle = Bone(side + "HandMiddle1"); var index = Bone(side + "HandIndex1"); var pinky = Bone(side + "HandPinky1");
                if (hand == null || fore == null || middle == null || index == null || pinky == null) continue;
                var f = (middle.position - hand.position).normalized;
                var back = PalmBack(side, f, index.position - pinky.position);
                float wrist = Vector3.Angle(hand.position - fore.position, f);
                Debug.Log($"[WF] ARMLOG {side} finger={f:F2} back={back:F2} backUp={Vector3.Dot(back, Vector3.up):F2} middle={middle.position:F3} wristBend={wrist:F1}");
            }
            // Desk clearance: the desk occupies x<-1.60 or z>1.80 (inner notch corner at (-1.60,1.80)); slab y 0.70..0.75.
            var sb = new System.Text.StringBuilder("[WF] ARMLOG slab");
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                r.BakeMesh(mesh);   // measured in the player: baked vertices already carry the lossy scale
                var v = mesh.vertices; var M = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                float worst = 1f; var at = Vector3.zero;
                for (int i = 0; i < v.Length; i += 3)
                {
                    var p = M.MultiplyPoint3x4(v[i]);
                    if (p.y < 0.68f || p.y > 0.75f) continue;
                    float d = -Mathf.Max(p.z - 1.80f, -1.60f - p.x);
                    if (d < worst) { worst = d; at = p; }
                }
                Destroy(mesh);
                if (worst < 0.05f && !r.name.EndsWith("_Outline")) sb.Append($" {r.name}={worst:F3}@{at:F2}");
            }
            Debug.Log(sb.Append(" (negative = inside desk slab)").ToString());
            if (app != null && app.chairRoot != null)
            {
                var cb = new System.Text.StringBuilder("[WF] ARMLOG chair");
                foreach (var r in app.chairRoot.GetComponentsInChildren<Renderer>())
                    cb.Append($" {r.name}:{r.bounds.min:F2}..{r.bounds.max:F2}");
                Debug.Log(cb.ToString());
            }
        }

        /// <summary>Back-of-hand normal from finger direction and index-pinky axis; sign fixed per side.</summary>
        static Vector3 PalmBack(string side, Vector3 finger, Vector3 indexMinusPinky)
        {
            var n = Vector3.Cross(finger, indexMinusPinky);
            n = Vector3.ProjectOnPlane(n, finger);
            if (n.sqrMagnitude < 1e-8f) return Vector3.up;
            n.Normalize();
            return side == "Left" ? n : -n;
        }

        public void Apply()
        {
            Restore();
            if (!station) {
                if(TypingPose && app && app.Core!=null) GetComponent<SitPose>()?.Restore();
                Relax();
            }
            // Focus runs even when the idle wrist override is switched off — that path is what tears the hand mesh.
            // Blend the writing pose over the relaxed arms with the turn curve, so the arms never cut through the chest.
            if (!station && app != null && app.Core != null)
            {
                float blend = Application.isPlaying ? app.ArmBlend : (app.Core.PresentationMode == Mode.Focus ? 1f : 0f);
                if (blend > 0.001f)
                {
                    stage.Clear();
                    staging = true;
                    if (TypingPose)
                    {
                        Type(blend);
                        // Ease the IK frame in only near the relaxed pose.
                        blend = FocusMotion.Ease(blend,0f,.45f);
                    }
                    else Write();
                    staging = false;
                    if (blend < 0.999f)
                        foreach (var pair in stage)
                            if (pair.Key != null) pair.Key.localRotation = Quaternion.Slerp(pair.Value, pair.Key.localRotation, blend);
                    return;
                }
            }
            if (!requested) return;
            if (!station && (!Enabled || app == null || app.Core == null)) return;
            if (!station && app.Core.PresentationMode != Mode.Idle) return;
            var leftArm = Bone("LeftArm");
            var rightArm = Bone("RightArm");
            if (leftArm == null || rightArm == null) return;
            var across = Vector3.ProjectOnPlane(leftArm.position - rightArm.position, Vector3.up).normalized;
            Rest("Left", station ? stationLeft : LeftHandTarget, across);
            Rest("Right", station ? stationRight + Vector3.up * (0.004f * Mathf.Sin(Time.time * 5f + writingPhase)) : RightHandTarget, -across);
        }

        /// <summary>Focus pose: left hand on the keyboard, right hand on the mouse. Off = the older notebook pose.</summary>
        public static bool TypingPose = true;
        public static float TypeLean = 7f;
        // Wrist (hand bone) offsets from the contact point, metres along the finger direction / up.
        internal const float KeyTop=.797f,MouseTop=.795f;
        public static float KeyWristBack = 0.096f, KeyWristUp = 0.034f, KeyInward = 0.062f, KeyToward = 0.010f;
        public static float MouseWristBack = 0.103f, MouseWristUp = 0.017f;
        public static float KeyFingerYaw = 9f, KeyFingerPitch = -6f, MouseFingerPitch = -5f;
        public static float MaxForeTwist = 95f;
        // Elbow pole: mostly out to the side so the forearm stays near level with the desk.
        public static float TypePoleDown = 0.15f, TypePoleOut = 0.055f, TypePoleBack = 0.09f;

        /// <summary>
        /// Two-bone IK onto the keyboard (left) and mouse (right) with an explicit hand frame:
        /// fingers toward the keys, back of the hand up. The forearm takes the twist about its own axis
        /// (pronation) so the hand bone only carries the remaining wrist bend; that is what keeps the skin intact.
        /// </summary>
        void Type(float progress)
        {
            float keyOffset=gear?gear.KeyOffset:0;
            var kb = SceneFactory.KeyboardDeskPos;
            var ms = SceneFactory.MouseDeskPos;
            var neck = Bone("Neck");
            var neckRot = neck != null ? neck.rotation : Quaternion.identity;
            LeanToward((kb + ms) * 0.5f, TypeLean * FocusMotion.Ease(progress,.17f,.96f));
            // Cast neck rotation belongs to LookAtCamera. Restoring this layer
            // first used to bake half the spine tilt into the next frame.
            if (!motion && neck != null) Nudge(neck, Quaternion.Slerp(neckRot, neck.rotation, 0.5f));

            var leftArm = Bone("LeftArm");
            var rightArm = Bone("RightArm");
            if (leftArm == null || rightArm == null) return;
            var across = Vector3.ProjectOnPlane(leftArm.position - rightArm.position, Vector3.up);   // her left
            if (across.sqrMagnitude < 1e-6f) return;
            across.Normalize();
            var fwd = Vector3.Cross(Vector3.up, across);

            // Left: home row on the left half, fingers toward the keys, turned slightly inward.
            var keyFinger = Quaternion.AngleAxis(KeyFingerYaw, Vector3.up) * fwd;   // +yaw turns toward her right
            var keyContact = new Vector3(kb.x, KeyTop+keyOffset, kb.z) + across * KeyInward - fwd * KeyToward;
            var leftWrist = keyContact - keyFinger * KeyWristBack * FocusMotion.SeatedScale + Vector3.up * KeyWristUp;
            // Change rows between short runs of keystrokes. The wrist floats
            // slightly during the reach and settles before the next press.
            float weight = Application.isPlaying ? Mathf.SmoothStep(0, 1, (progress - 0.94f) / 0.06f) : 0f;
            var phrase=motion?motion.Phrase:null;
            float t=phrase?.Time??0;
            float active=phrase?.Activity??0;
            float row = Move(t, 1.60f, 2.04f) - Move(t, 3.48f, 4.16f);
            float side = Move(t, 3.59f, 4.18f) - Move(t, 5.83f, 6.44f);
            float lift = 4f * (row * (1f - row) + side * (1f - side));
            leftWrist += weight * (fwd * (0.008f * row) + across * (0.011f * side)
                                  + Vector3.up * (0.003f * lift));
            // Right: palm over the mouse, fingers along her forward.
            var mouseFinger = fwd;
            var mouseContact = new Vector3(ms.x, MouseTop+(gear?gear.MouseOffset:0), ms.z) - across*.012f;
            var rightWrist = mouseContact - mouseFinger * MouseWristBack * FocusMotion.SeatedScale + Vector3.up * MouseWristUp;
            float drag = Move(t, 8.70f, 9.07f) - Move(t, 9.65f, 10.14f);
            float click = Move(t, 9.21f, 9.29f) - Move(t, 9.34f, 9.46f);
            float contact = weight * FocusMotion.Ease(contactAge, .085f, .18f);
            click*=active;
            var travel=contact*drag*(.016f*across+.006f*fwd);
            if(mouse)mouse.position=homeMouse+travel;
            rightWrist+=travel-contact*.0015f*click*Vector3.up;
            // Keep the right wrist on its current side until both hands clear
            // the edge. Losing contact must never route it back via the mouse.
            float keys=(phrase?.Keys??0)*Move(progress,.46f,.88f);
            var rightKey=kb-across*.085f-fwd*.020f;
            rightKey.y=KeyTop+keyOffset+KeyWristUp;
            rightWrist=Vector3.Lerp(rightWrist,rightKey-fwd*.085f,keys)
                +Vector3.up*(.114f*keys*(1-keys));
            mouseFinger=Quaternion.AngleAxis(-8f*keys,Vector3.up)*fwd;
            var clav=Bone("RightShoulder");
            if(clav)Rotate(clav,Quaternion.AngleAxis(2.8f*drag*contact-4f*keys,Vector3.up)*clav.rotation);

            SupportReach("Left",leftWrist,progress);
            SupportReach("Right",rightWrist,progress);

            // Start at each actual relaxed wrist. Lift before reaching past the edge,
            // then settle vertically. No fixed side offset in world space.
            if(progress<1f)
            {
                leftWrist=Approach(Bone("LeftHand"),leftWrist,progress,false);
                rightWrist=Approach(Bone("RightHand"),rightWrist,progress,true);
            }
            var outward = across;
            TypeArm("Left", leftWrist, outward, keyFinger, KeyFingerPitch);
            TypeArm("Right", rightWrist, -outward, mouseFinger, MouseFingerPitch);

            if(hands)hands.input=new CastHands.InputPose{
                desk=Move(progress,.16f,.86f),keyOffset=keyOffset,contact=contact,keys=keys,click=click,
                leftPress=new Vector3(Press(t,LeftIndex),Press(t,LeftMiddle),Press(t,LeftRing))*active,
                rightPress=new Vector3(Press(t,RightIndex),Press(t,RightMiddle),Press(t,RightRing))*keys*active
            };
        }

        static Vector3 Approach(Transform hand,Vector3 contact,float progress,bool mouse)
        {
            if(!hand)return contact;
            FocusMotion.Wrist(progress,mouse,out float reach,out float lift,out float clearance);
            var start=hand.position;
            var target=Vector3.Lerp(start,contact,reach);
            target.y=Mathf.Lerp(start.y,contact.y,lift)+clearance;
            return target;
        }

        static float Move(float t, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));

        static float Press(float t, float[] beats)
        {
            // Fast downstroke, brief contact, then a slower release.
            foreach (float beat in beats)
            {
                float age = t - beat;
                if (age < -0.078f) break;
                if (age < 0.15f) return Move(age, -0.078f, 0) * (1f - Move(age, 0.032f, 0.15f));
            }
            return 0;
        }

        // Solve after the head has turned, using the same elbow pole on the way back.
        internal void BreakArms(Transform head,CastGesture.BreakPose pose)
        {
            if(!pose.HandsBusy || !model || !motion)return;
            var front=-transform.right;
            var left=Vector3.Cross(front,Vector3.up);
            if(pose.fidget>0)return;
            if(pose.stretch>0){
                foreach(var side in new[]{"Left","Right"}){
                    var outDir=side=="Left"?left:-left;
                    var arm=Bone(side+"Arm");
                    if(!arm)continue;
                    // Lead with one arm. The lower hand follows loosely near the temple.
                    int role=CastGesture.StretchArm(model.Id,side=="Left");
                    if(role==0)continue;
                    bool high=role==2;
                    float k=high ? pose.stretch : FocusMotion.Ease(pose.stretch,.14f,1);
                    var goal=arm.position + outDir*(high?.076f:.091f)
                           + Vector3.up*(high?.373f:.207f) + front*(high?.004f:.055f);
                    Raise(side,k,goal,outDir,front,0);
                }
            }else if(pose.brush>0){
                if(hands && hands.LeftPalm){BrushHair(head,pose.brush,pose.sweep,left);return;}
                var target=head.TransformPoint(model.LipOffset)+left*.136f+Vector3.up*(.005f+.025f*pose.sweep)-front*(.028f+.112f*pose.sweep);
                Raise("Left",pose.brush,target,left,front,0);
            }else if(mug && pose.grasp>0){
                float lift=pose.lift;
                var lip=head.TransformPoint(model.LipOffset);
                // Keep the near edge of the actual porcelain profile at the lips.
                // The cup and its handle share a pivot, scaled in FitDesktop.
                var forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
                float sip=FocusMotion.Ease(lift,.69f,1f);
                float angle=12f*sip;
                float turn=model.Id=="xai"?44f:model.Id=="deepseek"?37f:31f;
                var tip=Quaternion.AngleAxis(angle,Vector3.Cross(Vector3.up,-forward));
                var orientation=tip*Quaternion.Euler(0,turn*lift+15f*lift*(1-lift),0);
                var edge=tip*(Vector3.up*.1014f-forward*.042f)*mug.lossyScale.y;
                var target=lip+forward*.002f-edge;
                var at=Vector3.Lerp(homeCup,target,lift)+Vector3.up*(.166f*lift*(1-lift))
                    +front*(.092f*lift*(1-lift));
                mug.SetPositionAndRotation(at,orientation);

                // Roll the grip around the handle as the elbow bends. The palm
                // heel drops below the knuckles while the fingers stay on the loop.
                float curl=44f*FocusMotion.Ease(lift,.07f,.92f);
                var pivot=Quaternion.AngleAxis(-curl,Vector3.forward);
                var handle=new Vector3(.067f,.050f,-.020f);
                var heel=handle+pivot*new Vector3(GripSpan,-.005f,0);
                Raise("Left",pose.grasp,at+orientation*heel,left,front,1,pivot);
            }
        }

        // Sweep from the front of the fringe toward the ear. Define the
        // contact in head space, but keep the elbow down in the torso frame.
        void BrushHair(Transform head,float k,float sweep,Vector3 outward)
        {
            var upper=Bone("LeftArm");var fore=Bone("LeftForeArm");var wrist=Bone("LeftHand");
            var palm=hands?hands.LeftPalm:null;
            if(!upper||!fore||!wrist||!palm)return;
            var startPalm=palm.rotation;
            var offset=Quaternion.Inverse(startPalm)*wrist.rotation;
            var from=wrist.position-fore.position;
            var startFore=fore.rotation;
            float arc=4*k*(1-k);
            var temple=Vector3.Lerp(new Vector3(-.144f,-.015f,.191f),new Vector3(-.186f,-.013f,.153f),sweep);
            if(model.Id!="deepseek"){
                var lip=model.LipOffset;
                float width=model.Id=="glm"||model.Id=="gemini"?.147f:.135f;
                temple=lip+new Vector3(-width-.022f*sweep,.012f+.018f*sweep,.038f-.048f*sweep);
            }
            var contact=head.TransformPoint(temple);
            var reach=Vector3.Lerp(wrist.position,contact,k)+
                (head.forward*.095f-head.right*.073f+Vector3.up*.018f)*arc;
            var guide=upper.position+outward*.067f-Vector3.up*.31f;
            var pole=Vector3.Lerp(fore.position,guide,FocusMotion.Ease(k,.02f,.72f));
            ReachArm("Left",reach,pole,outward,false);

            // Orient the actual palm, not the imported hand's bind axes.
            // The cuff shares the roll so it never winds around the wrist.
            var finger=head.TransformDirection(new Vector3(.32f-.04f*sweep,1,-.60f-.10f*sweep));
            var back=head.TransformDirection(new Vector3(-.44f-.36f*sweep,0,.96f-.28f*sweep));
            var pose=Quaternion.Slerp(startPalm,Quaternion.LookRotation(finger,back),FocusMotion.Ease(k,0,.91f));
            var axis=(wrist.position-fore.position).normalized;
            var desired=pose*Vector3.forward;
            var limit=Mathf.Lerp(32,27,k)*Mathf.Deg2Rad;
            var soft=Vector3.RotateTowards(axis,desired,limit,0);
            pose=Quaternion.FromToRotation(desired,soft)*pose;
            var swing=Quaternion.FromToRotation(from,axis);
            float roll=Vector3.SignedAngle(Vector3.ProjectOnPlane(swing*(startPalm*Vector3.up),axis),
                Vector3.ProjectOnPlane(pose*Vector3.up,axis),axis);
            Rotate(fore,Quaternion.AngleAxis(roll,axis)*swing*startFore);
            Rotate(wrist,pose*offset);
        }

        // Solve to the knuckles first. Rotating a constrained wrist in place
        // would pull the fingers off the handle as the mug nears the face.
        const float GripSpan=.068f;
        static void FitGrip(Vector3 shoulder,float upper,float fore,ref Vector3 wrist,
            ref Vector3 pole,ref Quaternion palm)
        {
            const float flex=21f*Mathf.Deg2Rad;
            var finger=palm*Vector3.forward;
            var anchor=wrist+finger*GripSpan;
            var delta=anchor-shoulder;
            var bend=Vector3.ProjectOnPlane(-finger,delta);
            if(delta.sqrMagnitude<1e-6f||bend.sqrMagnitude<1e-6f)return;

            // The forearm and hand form a triangle at the allowed wrist angle.
            float span=Mathf.Sqrt(fore*fore+GripSpan*GripSpan+2*fore*GripSpan*Mathf.Cos(flex));
            float along=(upper*upper-span*span+delta.sqrMagnitude)/(2*delta.magnitude);
            float height=Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            var elbow=shoulder+delta.normalized*along+bend.normalized*height;
            var line=(anchor-elbow).normalized;
            float cone=Mathf.Asin(fore*Mathf.Sin(flex)/span);
            var fitted=Vector3.RotateTowards(line,finger,cone,0);
            wrist=anchor-fitted*GripSpan;
            pole=wrist-fitted*fore;
            palm=Quaternion.FromToRotation(finger,fitted)*palm;
        }

        void Raise(string side,float k,Vector3 goal,Vector3 outward,Vector3 front,float grip,Quaternion gripPivot=default)
        {
            var arm=Bone(side+"Arm");var elbow=Bone(side+"ForeArm");var hand=Bone(side+"Hand");
            if(!arm||!elbow||!hand)return;
            var arc=4*k*(1-k);
            var initial=hand.rotation;
            var reach=Vector3.Lerp(hand.position,goal,k)+arc*(front*.067f+outward*.054f+Vector3.up*.068f);
            var guide=arm.position+outward*.24f+front*.048f-Vector3.up*.115f;
            if(grip>0){
                // The forearm tracks the handle as it turns up towards the lips.
                // Put the elbow near the extension of the metacarpals.
                var extension=mug.rotation*gripPivot*Vector3.left;
                var straight=goal-extension*Vector3.Distance(elbow.position,hand.position);
                guide=Vector3.Lerp(guide,straight,.92f);
                guide+=Vector3.down*(.019f*motion.Rest.lift);
            }
            var pole=Vector3.Lerp(elbow.position,guide,Mathf.SmoothStep(0,1,k));
            var clav=Bone(side+"Shoulder");
            if(clav){
                var axis=arm.position-clav.position;
                var toward=Vector3.Slerp(axis,reach-clav.position,k*(grip>0?.32f:.14f));
                toward+=Vector3.up*(.024f*motion.Rest.lift*k);
                Aim(clav,axis,toward);
            }
            Quaternion gripFrame=Quaternion.identity;
            if(grip>0){
                gripFrame=mug.rotation*gripPivot*Quaternion.LookRotation(Vector3.left,Vector3.back);
                if(k>.90f){
                    var settled=goal;
                    var guidePoint=pole;
                    var fitted=gripFrame;
                    FitGrip(arm.position,Vector3.Distance(arm.position,elbow.position),
                        Vector3.Distance(elbow.position,hand.position),ref settled,ref guidePoint,ref fitted);
                    float contact=Move(k,.90f,1);
                    reach=Vector3.Lerp(reach,settled,contact);
                    pole=Vector3.Lerp(pole,guidePoint,contact);
                    gripFrame=Quaternion.Slerp(gripFrame,fitted,contact);
                }
            }
            ReachArm(side,reach,pole,outward,false);
            var middle=Bone(side+"HandMiddle1");
            if(!middle)return;
            var along=(middle.position+Bone(side+"HandRing1").position)*.5f-hand.position;
            if(grip>0){
                var normal=PalmBack(side,along.normalized,Bone(side+"HandIndex1").position-Bone(side+"HandPinky1").position);
                var offset=Quaternion.Inverse(Quaternion.LookRotation(along,normal))*hand.rotation;
                var desiredPalm=Quaternion.Slerp(initial,gripFrame*offset,Move(k,.06f,.97f));
                // Share pronation with the sleeve instead of corkscrewing the hand.
                var axis=(hand.position-elbow.position).normalized;
                // The cast wrists have identity bind rotation. Extract the twist
                // relative to the forearm, including the roll from the lap pose.
                var diff=desiredPalm*Quaternion.Inverse(elbow.rotation);
                float axial=Vector3.Dot(axis,new Vector3(diff.x,diff.y,diff.z));
                float roll=Mathf.DeltaAngle(0,2*Mathf.Atan2(axial,diff.w)*Mathf.Rad2Deg);
                float share=Mathf.Clamp(roll,-96f,96f)*Move(k,.03f,.92f);
                Rotate(elbow,Quaternion.AngleAxis(share,axis)*elbow.rotation);
                Rotate(hand,desiredPalm);
                EaseWrist(elbow,hand,middle,Mathf.Lerp(30f,28f,k));
                return;
            }
            var desired=Vector3.up+front*.11f-outward*.27f;
            var rot=Quaternion.FromToRotation(along,desired)*hand.rotation;
            Rotate(hand,Quaternion.RotateTowards(hand.rotation,rot,68*k));
            EaseWrist(elbow,hand,middle,Mathf.Lerp(34,22,k));
        }

        internal void GestureArm(Transform head,Camera cam,string id,CastGesture.Pose pose,CastAccessories extras)
        {
            const string side="Left";
            var shoulder=Bone("LeftArm");var elbow=Bone("LeftForeArm");var wrist=Bone("LeftHand");
            var index=Bone("LeftHandIndex1");var pinky=Bone("LeftHandPinky1");var middle=Bone("LeftHandMiddle1");
            if(!shoulder||!elbow||!wrist||!index||!pinky||!middle)return;
            float k=pose.hand;
            var outward=-head.right;
            var toViewer=Vector3.ProjectOnPlane(cam.transform.position-head.position,Vector3.up).normalized;
            var screenLeft=Vector3.Cross(toViewer,Vector3.up);
            Vector3 goal,finger,back;
            if(id=="deepseek"){
                RestCheek(head,shoulder,elbow,wrist,index,pinky,middle,k);
                return;
            }
            {
                bool tea=id=="qwen";
                goal=shoulder.position+FocusMotion.SeatedScale*(toViewer*(tea?.336f:.208f)+Vector3.up*(tea?-.048f:.103f)
                    +screenLeft*(tea?-.034f:.016f));
                finger=Vector3.up*.8f+toViewer*.42f-screenLeft*.45f;
                back=screenLeft+toViewer*.35f;
            }
            var startArm=shoulder.localRotation;var startElbow=elbow.localRotation;var startHand=wrist.localRotation;
            var pole=shoulder.position+outward*.095f-Vector3.up*.25f+head.forward*.075f;
            ResetChain(shoulder,elbow,wrist);
            ReachArm(side,goal,pole,outward,false);
            Vector3 forward=((middle.position+Bone("LeftHandRing1").position)*.5f-wrist.position).normalized;
            var across=index.position-pinky.position;
            var normal=PalmBack(side,forward,across);
            var offset=Quaternion.Inverse(Quaternion.LookRotation(forward,normal))*wrist.rotation;
            var desired=Quaternion.LookRotation(finger,back)*offset;
            var axis=(wrist.position-elbow.position).normalized;
            var targetAcross=desired*Quaternion.Inverse(wrist.rotation)*across;
            float roll=Vector3.SignedAngle(Vector3.ProjectOnPlane(across,axis),
                Vector3.ProjectOnPlane(targetAcross,axis),axis);
            Rotate(elbow,Quaternion.AngleAxis(Mathf.Clamp(roll,-83,83),axis)*elbow.rotation);
            Rotate(wrist,Quaternion.RotateTowards(wrist.rotation,desired,54f));
            shoulder.localRotation=Quaternion.Slerp(startArm,shoulder.localRotation,k);
            elbow.localRotation=Quaternion.Slerp(startElbow,elbow.localRotation,k);
            wrist.localRotation=Quaternion.Slerp(startHand,wrist.localRotation,k);
            if(extras)extras.Place(id,wrist.position,toViewer,screenLeft,pose);
        }

        // Solve the whole lift from the current lap pose. Head motion only
        // moves the contact point, never the elbow's bend plane.
        void RestCheek(Transform head,Transform shoulder,Transform elbow,Transform wrist,
            Transform index,Transform pinky,Transform middle,float k)
        {
            var l=Bone("LeftUpLeg");var r=Bone("RightUpLeg");
            if(!l||!r||k<=0)return;
            var left=Vector3.ProjectOnPlane(l.position-r.position,Vector3.up).normalized;
            if(left.sqrMagnitude<.5f)return;
            var front=Vector3.Cross(Vector3.up,left);
            var end=head.TransformPoint(new Vector3(-.087f,-.080f,.173f));
            float arc=4*k*(1-k);
            var target=Vector3.Lerp(wrist.position,end,k)+(front*.092f+left*.021f)*arc;
            var guide=shoulder.position+FocusMotion.SeatedScale*(Vector3.down*.30f+left*.065f+front*.151f);
            var pole=Vector3.Lerp(elbow.position,guide,FocusMotion.Ease(k,0,.65f));
            var initial=elbow.rotation;
            var from=wrist.position-elbow.position;
            ReachArm("Left",target,pole,left,false);
            // Transport the resting forearm through forward to avoid a
            // near-180 degree shortest-arc flip as it folds toward the face.
            var to=wrist.position-elbow.position;
            if(from.sqrMagnitude<1e-8f||to.sqrMagnitude<1e-8f)return;
            Rotate(elbow,Quaternion.FromToRotation(front,to)*Quaternion.FromToRotation(from,front)*initial);
            var finger=middle.position-wrist.position;
            var back=PalmBack("Left",finger.normalized,index.position-pinky.position);
            var offset=Quaternion.Inverse(Quaternion.LookRotation(finger,back))*wrist.rotation;
            // Gradually turn the lap's palm-down grip onto its side. Use the
            // torso lateral axis, not the moving face, as the roll reference.
            var axis=to.normalized;
            var roll=Vector3.SignedAngle(Vector3.ProjectOnPlane(back,axis),
                Vector3.ProjectOnPlane(left,axis),axis);
            var turn=Mathf.Clamp(roll,-90f,90f)*FocusMotion.Ease(k,.04f,.92f);
            Rotate(elbow,Quaternion.AngleAxis(turn,axis)*elbow.rotation);
            var desired=Quaternion.LookRotation(head.up-left*.22f-head.forward*.10f,left+head.forward*.68f)*offset;
            Rotate(wrist,Quaternion.RotateTowards(wrist.rotation,desired,42f*FocusMotion.Ease(k,.15f,1)));
            EaseWrist(elbow,wrist,middle,Mathf.Lerp(32f,18f,k));
        }

        // Constrain the actual direction to the knuckles, independent of bind-pose roll.
        void EaseWrist(Transform fore,Transform hand,Transform middle,float degrees)
        {
            var palm=hands && hands.LeftPalm && hand==hands.LeftPalm.parent?hands.LeftPalm:
                hands && hands.RightPalm && hand==hands.RightPalm.parent?hands.RightPalm:null;
            var dir=palm?palm.forward:(middle.position-hand.position).normalized;
            var axis=(hand.position-fore.position).normalized;
            if(dir.sqrMagnitude<.5f||axis.sqrMagnitude<.5f)return;
            var soft=Vector3.RotateTowards(axis,dir,degrees*Mathf.Deg2Rad,0);
            Rotate(hand,Quaternion.FromToRotation(dir,soft)*hand.rotation);
        }

        void SupportReach(string side,Vector3 goal,float progress)
        {
            if(progress<=.30f)return;
            var clav=Bone(side+"Shoulder");var arm=Bone(side+"Arm");
            var elbow=Bone(side+"ForeArm");var wrist=Bone(side+"Hand");
            if(!clav||!arm||!elbow||!wrist)return;
            float span=ReachForAngle(Vector3.Distance(arm.position,elbow.position),
                Vector3.Distance(elbow.position,wrist.position),ElbowMax);
            float amount=FocusMotion.Shoulder(Vector3.Distance(arm.position,goal)-span,progress);
            if(amount<=0)return;
            var axis=(arm.position-clav.position).normalized;
            Aim(clav,axis,Vector3.Lerp(axis,(goal-clav.position).normalized,amount));
        }

        void ResetChain(Transform arm,Transform fore,Transform hand)
        {
            void ResetJoint(Transform joint)
            {
                if(!originals.TryGetValue(joint,out var neutral))return;
                if(staging && !stage.ContainsKey(joint))stage.Add(joint,joint.localRotation);
                joint.localRotation=neutral;
            }
            ResetJoint(arm);ResetJoint(fore);ResetJoint(hand);
        }

        void TypeArm(string side, Vector3 wrist, Vector3 outward, Vector3 finger, float pitch)
        {
            var arm = Bone(side + "Arm");
            var fore = Bone(side + "ForeArm");
            var hand = Bone(side + "Hand");
            if (arm == null || fore == null || hand == null) return;
            var fwd = Vector3.Cross(Vector3.up, side == "Left" ? outward : -outward);
            // Project an elbow behind the wrist onto the two-bone solution circle.
            // A small outward/downward bias keeps the elbow away from the ribs.
            float foreLength = Vector3.Distance(fore.position, hand.position);
            var relaxed = arm.position + Vector3.down * TypePoleDown + outward * TypePoleOut - fwd * TypePoleBack;
            var pole = Vector3.Lerp(wrist - finger * foreLength, relaxed, side=="Right"?.19f:.36f);
            if(Application.isPlaying && app && app.ArmBlend<1f)
                pole=Vector3.Lerp(fore.position,pole,FocusMotion.Ease(app.ArmBlend,.02f,.73f));
            // The lap pose already contains forearm roll. Solve the next
            // pose from neutral bones, keeping the elbow pole and blend source.
            ResetChain(arm,fore,hand);
            ReachArm(side, wrist, pole, outward,false);
            OrientHand(side, fore, hand, finger, pitch);
        }

        /// <summary>Shoulder/elbow only (no hand placement) — <see cref="Reach"/> without PlaceHand.</summary>
        void ReachArm(string side, Vector3 target, Vector3 pole, Vector3 outward, bool alignHinge=true)
        {
            var arm = Bone(side + "Arm");
            var fore = Bone(side + "ForeArm");
            var hand = Bone(side + "Hand");
            var start = arm.position;
            float a = Vector3.Distance(start, fore.position);
            float b = Vector3.Distance(fore.position, hand.position);
            if (a < 0.0001f || b < 0.0001f) return;
            var upper0 = fore.position - start;
            var fore0 = hand.position - fore.position;
            var hinge0 = Vector3.Cross(upper0, fore0);
            var hingeLocal = hinge0.sqrMagnitude > 1e-8f ? Quaternion.Inverse(arm.rotation) * hinge0.normalized : Vector3.right;

            var delta = target - start;
            var direction = delta.sqrMagnitude > 1e-6f ? delta.normalized : Vector3.down;
            float dMin = ReachForAngle(a, b, ElbowMin), dMax = ReachForAngle(a, b, ElbowMax);
            if (dMin > dMax) { float t = dMin; dMin = dMax; dMax = t; }
            float distance = Mathf.Clamp(delta.magnitude, dMin, dMax);
            var bend = Vector3.ProjectOnPlane(pole - start, direction);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.down + outward, direction);
            bend.Normalize();
            var frame = Quaternion.LookRotation(direction, bend);
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            var elbow = start + frame * new Vector3(0f, height, along);
            var reached = start + direction * distance;
            Aim(arm, fore.position - start, elbow - start);
            var planeHinge = Vector3.Cross(elbow - start, reached - elbow);
            if (alignHinge && planeHinge.sqrMagnitude > 1e-8f) Twist(arm, hingeLocal, elbow - start, planeHinge);
            Aim(fore, hand.position - fore.position, reached - fore.position);
            if (LogPlayer && Time.unscaledTime >= nextLog)
                Debug.Log($"[WF] ARMLOG IK {side} target={target:F3} hand={hand.position:F3} err={Vector3.Distance(hand.position, target):F3} elbow={fore.position:F3} elbowDeg={Vector3.Angle(start - fore.position, hand.position - fore.position):F1}");
        }

        /// <summary>
        /// Hand frame: fingers along <paramref name="finger"/> pitched down by <paramref name="pitch"/>, back of the hand up.
        /// Twist about the forearm axis goes to the forearm (pronation, clamped); the hand gets the rest.
        /// </summary>
        void OrientHand(string side, Transform fore, Transform hand, Vector3 finger, float pitch, float limit=-1f, float roll=0f)
        {
            var middle = Bone(side + "HandMiddle1");
            var index = Bone(side + "HandIndex1");
            var pinky = Bone(side + "HandPinky1");
            if (middle == null || index == null || pinky == null) return;
            var ring=Bone(side+"HandRing1");
            var fingerNow = (ring?(middle.position+ring.position)*.5f:middle.position) - hand.position;
            if (fingerNow.sqrMagnitude < 1e-8f) return;
            fingerNow.Normalize();
            var backNow = PalmBack(side, fingerNow, index.position - pinky.position);
            var offset = Quaternion.Inverse(Quaternion.LookRotation(fingerNow, backNow)) * hand.rotation;

            var flat = Vector3.ProjectOnPlane(finger, Vector3.up).normalized;
            float p = Mathf.Abs(pitch) * Mathf.Deg2Rad;   // fingertips down by |pitch|
            var fingerDes = (flat * Mathf.Cos(p) + Vector3.down * Mathf.Sin(p)).normalized;
            var backDes = Vector3.ProjectOnPlane(Vector3.up, fingerDes).normalized;
            var desired = Quaternion.AngleAxis(roll,fingerDes) * Quaternion.LookRotation(fingerDes, backDes) * offset;

            // Swing/twist split of the world delta about the forearm axis.
            var axis = (hand.position - fore.position).normalized;
            var delta = desired * Quaternion.Inverse(hand.rotation);
            var v = new Vector3(delta.x, delta.y, delta.z);
            var proj = Vector3.Project(v, axis);
            var twist = new Quaternion(proj.x, proj.y, proj.z, delta.w);
            float tw = 0f;
            if (twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w > 1e-8f)
            {
                twist = Normalize(twist);
                twist.ToAngleAxis(out tw, out var tAxis);
                if (tw > 180f) tw -= 360f;
                if (Vector3.Dot(tAxis, axis) < 0f) tw = -tw;
                if(limit<0)limit=MaxForeTwist;
                float applied = Mathf.Clamp(tw, -limit, limit);
                Rotate(fore, Quaternion.AngleAxis(applied, axis) * fore.rotation);
            }
            // Only the residual rotation belongs at the wrist.
            desired=Quaternion.RotateTowards(hand.rotation,desired,44f);
            float wristBend = Quaternion.Angle(hand.rotation, desired);
            Rotate(hand, desired);
            if (LogPlayer && Time.unscaledTime >= nextLog)
                Debug.Log($"[WF] ARMLOG HAND {side} foreTwist={tw:F1} wristBend={wristBend:F1} fingerDes={fingerDes:F2}");
        }

        static Quaternion Normalize(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }

        /// <summary>
        /// Focus: SitPose poles the arms behind the torso and leaves the wrist roll to the clip.
        /// Lean toward the notebook, then solve both arms with the elbows down and the palms flat.
        /// </summary>
        void Write()
        {
            GetComponent<SitPose>()?.Restore();
            var neck = Bone("Neck");
            var neckRot = neck != null ? neck.rotation : Quaternion.identity;
            LeanToward(SceneFactory.NotebookPos);
            if (!motion && neck != null) Nudge(neck, neckRot);

            var leftArm = Bone("LeftArm");
            var rightArm = Bone("RightArm");
            if (leftArm == null || rightArm == null) return;
            var nb = SceneFactory.NotebookPos;
            var lPos = leftArm.position;
            var rPos = rightArm.position;
            var across = Vector3.ProjectOnPlane(lPos - rPos, Vector3.up);
            if (across.sqrMagnitude < 1e-6f) return;
            across.Normalize();
            var chest = (lPos + rPos) * 0.5f;
            var toNb = Vector3.ProjectOnPlane(nb - chest, Vector3.up);
            var approach = toNb.sqrMagnitude > 1e-6f ? toNb.normalized : Vector3.Cross(Vector3.up, across);

            // Fixed page insets. Body-relative spreads pushed one wrist off the camera edge.
            float wristY = nb.y + 0.034f;
            // Right wrist sits nearer her, and left of her shoulder, so the forearm crosses the page
            // instead of pointing straight at the camera (that dumped the fingers off the near edge).
            var leftPage = new Vector3(-1.14f, wristY, 1.36f);
            var rightPage = new Vector3(-1.02f, wristY + 0.008f, 1.37f);
            var leftFore = Bone("LeftForeArm");
            var rightFore = Bone("RightForeArm");
            var leftHand = Bone("LeftHand");
            var rightHand = Bone("RightHand");
            if (leftFore == null || rightFore == null || leftHand == null || rightHand == null) return;
            var leftTarget = PlaceOnPage(lPos, leftPage, Vector3.Distance(lPos, leftFore.position), Vector3.Distance(leftFore.position, leftHand.position));
            var rightTarget = PlaceOnPage(rPos, rightPage, Vector3.Distance(rPos, rightFore.position), Vector3.Distance(rightFore.position, rightHand.position));
            rightTarget += Vector3.up * (0.003f * Mathf.Sin(Time.time * 5f + writingPhase));
            leftTarget = KeepOutside(leftTarget);
            rightTarget = KeepOutside(rightTarget);
            if (!Application.isPlaying)
                Debug.Log($"ARM FOCUS chest={chest:F3} approach={approach:F2} L={leftTarget:F3} R={rightTarget:F3}");

            Solve("Left", leftTarget, across);
            Solve("Right", rightTarget, -across);
        }

        void LeanToward(Vector3 target, float degrees = 16f)
        {
            var spine = Bone("Spine");
            var chest = Bone("Spine2") ?? Bone("Neck");
            if (spine == null || chest == null) return;
            var toward = Vector3.ProjectOnPlane(target - chest.position, Vector3.up);
            if (toward.sqrMagnitude < 1e-6f) return;
            var axis = Vector3.Cross(Vector3.up, toward).normalized;
            var offset = chest.position - spine.position;
            float Score(float deg)
            {
                var p = spine.position + Quaternion.AngleAxis(deg, axis) * offset;
                return (p - target).sqrMagnitude;
            }
            float signed = Score(degrees) <= Score(-degrees) ? degrees : -degrees;
            Nudge(spine, Quaternion.AngleAxis(signed, axis) * spine.rotation);
            if (!Application.isPlaying)
                Debug.Log($"ARM LEAN deg={signed:F1} chest={chest.position:F3}");
        }

        void Protract(string side, Vector3 toward)
        {
            var clav = Bone(side + "Shoulder");
            var arm = Bone(side + "Arm");
            if (clav == null || arm == null || toward.sqrMagnitude < 1e-6f) return;
            var from = arm.position - clav.position;
            if (from.sqrMagnitude < 1e-6f) return;
            var desired = Vector3.Slerp(from, toward.normalized * from.magnitude, 0.12f);
            Nudge(clav, Quaternion.FromToRotation(from, desired) * clav.rotation);
        }

        static Vector3 PlaceOnPage(Vector3 shoulder, Vector3 page, float upper, float fore)
        {
            float max = (upper + fore) * 0.90f;
            float dy = page.y - shoulder.y;
            float flatMax = Mathf.Sqrt(Mathf.Max(0.0001f, max * max - dy * dy));
            var flat = new Vector3(page.x - shoulder.x, 0f, page.z - shoulder.z);
            if (flat.magnitude > flatMax) flat = flat.normalized * flatMax;
            float min = Mathf.Abs(upper - fore) + 0.05f;
            float minFlat = Mathf.Sqrt(Mathf.Max(0f, min * min - dy * dy));
            if (flat.sqrMagnitude > 1e-8f && flat.magnitude < minFlat) flat = flat.normalized * minFlat;
            return new Vector3(shoulder.x + flat.x, page.y, shoulder.z + flat.z);
        }

        void Solve(string side, Vector3 target, Vector3 outward)
        {
            var shoulder = Bone(side + "Arm").position;
            // Mostly sideways so the elbow stays above the desktop instead of burying itself in it.
            var pole = shoulder + Vector3.down * 0.10f + outward * 0.34f;
            Reach(side, target, pole, outward);
        }

        void Nudge(Transform bone, Quaternion world) => Rotate(bone, world);

        void Twist(Transform bone, Vector3 localDir, Vector3 axis, Vector3 desiredWorld)
        {
            if (axis.sqrMagnitude < 1e-8f) return;
            axis.Normalize();
            var current = Vector3.ProjectOnPlane(bone.rotation * localDir, axis);
            var desired = Vector3.ProjectOnPlane(desiredWorld, axis);
            if (current.sqrMagnitude < 1e-8f || desired.sqrMagnitude < 1e-8f) return;
            Rotate(bone, Quaternion.AngleAxis(Vector3.SignedAngle(current, desired, axis), axis) * bone.rotation);
        }

        public static readonly Vector3 LeftHandTarget = new Vector3(-0.73f, 0.790f, 1.35f);
        public static readonly Vector3 RightHandTarget = new Vector3(-1.03f, 0.800f, 1.35f);

        void Rest(string side, Vector3 target, Vector3 outward)
        {
            var shoulder = Bone(side + "Arm");
            if (shoulder == null) return;
            target = KeepOutside(target);
            var pole = shoulder.position + Vector3.down * 0.40f + outward * 0.16f;
            Reach(side, target, pole, outward);
        }

        /// <summary>A wrist already on the desk in front of the hips is outside the torso. Only slide a target that sits inside the body radius.</summary>
        Vector3 KeepOutside(Vector3 target)
        {
            var hip = Bone("Hips");
            if (hip == null) return target;
            var fromHip = new Vector3(target.x - hip.position.x, 0f, target.z - hip.position.z);
            if (fromHip.magnitude >= OutsideRadius) return target;
            var push = fromHip.sqrMagnitude > 1e-6f ? fromHip.normalized : Vector3.forward;
            target += push * (OutsideRadius - Vector3.Dot(fromHip, push));
            return target;
        }

        /// <summary>FK only: aim upper arm and forearm in the character frame, keep the clip's wrist.</summary>
        void Relax()
        {
            if (!RelaxArms) return;
            // Pelvis frame from the hip joints: the clip hunches the shoulders and angles the thighs to one side.
            var lHip = Bone("LeftUpLeg");
            var rHip = Bone("RightUpLeg");
            if (lHip == null || rHip == null) return;
            var right = Vector3.ProjectOnPlane(rHip.position - lHip.position, Vector3.up);
            if (right.sqrMagnitude < 1e-6f) return;
            right.Normalize();
            var forward = Vector3.Cross(right, Vector3.up);
            if (motion && app && motion.isActiveAndEnabled)
            {
                // Rotate above the pelvis before solving the hands. The hips
                // stay on the seat and the keyboard targets stay in world space.
                float work = app.ArmBlend;
                float relax = 1f - work;
                float rock = 5f * motion.Gesture.lean -3.5f * relax + 0.65f * motion.Breath
                           + work * (1.2f - 1.75f * motion.Reading);
                rock+=5.4f*app.Gather-4.5f*motion.Lounge-2.05f*Move(work,.48f,1f)*motion.Phrase.Rest;
                var pause=motion.Rest;
                rock+=relax*(16f*pause.grasp-12f*pause.lift-6f*pause.stretch-4.5f*pause.recline+2f*pause.fidget);
                float lean = (1.3f + 1.6f * motion.Shift + .34f * motion.Beat.Roll) * relax + 0.42f * work * motion.Shift;
                lean+=2.9f*motion.Lounge;
                var waist = Bone("Spine1");
                if (waist)
                {
                    var tilt = Quaternion.AngleAxis(rock, right) * Quaternion.AngleAxis(lean, forward);
                    Rotate(waist, tilt * waist.rotation);
                }
            }
            RelaxSide("Left", -right, forward);
            RelaxSide("Right", right, forward);
        }

        void RelaxSide(string side, Vector3 outward, Vector3 forward)
        {
            var arm = Bone(side + "Arm");
            var fore = Bone(side + "ForeArm");
            var hand = Bone(side + "Hand");
            if (arm == null || fore == null || hand == null) return;
            // Clavicle: square the shoulder (outward, a touch up) instead of the clip's forward hunch.
            var clav = Bone(side + "Shoulder");
            if (clav != null && (arm.position - clav.position).sqrMagnitude > 1e-8f)
            {
                float rise = ClavUp;
                if (motion && app && motion.isActiveAndEnabled) rise -= (side == "Left" ? 0.085f : 0.046f) * (1f - app.ArmBlend);
                if(motion && app && TypingPose)
                    rise=motion.Actor=="deepseek"?FocusMotion.WhaleClavicle(app.ArmBlend)
                        :Mathf.Lerp(-.145f,rise,FocusMotion.Ease(app.ArmBlend,.10f,.65f));
                Aim(clav, arm.position - clav.position, (outward + Vector3.up * rise).normalized);
            }
            var upper0 = fore.position - arm.position;
            var fore0 = hand.position - fore.position;
            var hinge0 = Vector3.Cross(upper0, fore0);
            if (upper0.sqrMagnitude < 1e-8f || fore0.sqrMagnitude < 1e-8f) return;

            // Anchor to the seated pelvis, not the swaying spine. Let the
            // existing reversible desk transition lift from these actual wrists.
            var pelvis=Bone("Hips");
            if(motion && app && TypingPose && pelvis && !station)
            {
                var lap=FocusMotion.Lap(motion.Actor,side=="Left");
                var settle=FocusMotion.Settle(side=="Left",motion.Shift,motion.Breath,app.ArmBlend,
                    side=="Left"?motion.Gesture.hand:0);
                var goal=pelvis.position+FocusMotion.SeatedScale*(outward*lap.side+Vector3.up*lap.height+forward*(lap.depth+settle.slide));
                // Open the elbows before aiming the palms. A shoulder-width
                // measurement is too narrow for the dragon's folded sleeves.
                bool whale=motion.Actor=="deepseek";
                float spread=motion.Actor switch{
                    "openai"=>.175f, "claude"=>side=="Left"?.135f:.128f, "kimi"=>.106f, "qwen"=>.094f,
                    "glm"=>.095f, _=>.060f
                };
                var pole=whale
                    ?arm.position+outward*.207f-forward*.076f-Vector3.up*.184f
                    :arm.position+outward*spread-forward*.095f-Vector3.up*.24f;
                ReachArm(side,goal,pole,outward,false);
                var foreAxis=(hand.position-fore.position).normalized;
                // Preserve the relaxed pitch over the thigh. Limit sideways
                // deviation separately, so the palm continues the forearm.
                var bearing=Vector3.ProjectOnPlane(foreAxis,Vector3.up).normalized;
                var aim=(forward-outward*(lap.inward+settle.turn)).normalized;
                // Claude rests her left hand over her right. The palm facing
                // follows the diagonal of each forearm through the fitted cuff.
                bool folded=motion.Actor=="claude",left=side=="Left";
                bool lace=motion.Actor=="kimi" || motion.Actor=="qwen";
                float yaw=folded?(left?4:2):whale?11f:lace?3.5f:7f;
                var line=Vector3.RotateTowards(bearing,aim,yaw*Mathf.Deg2Rad,0);
                float forePitch=Mathf.Asin(Mathf.Clamp(-foreAxis.y,-1,1))*Mathf.Rad2Deg;
                float pitch=folded?lap.pitch:Mathf.Max(lap.pitch,forePitch-(whale?12f:lace?9f:17f));
                float roll=settle.roll+(whale?(side=="Left"?18f:-18f):0);
                if(folded)roll+=left?12f:-6f;
                OrientHand(side,fore,hand,line,pitch,82f,roll);
                var mid=Bone(side+"HandMiddle1");
                if(mid)EaseWrist(fore,hand,mid,whale?17f:19f);
                return;
            }

            var upperDir = (Vector3.down
                + outward * Mathf.Tan(RelaxOutward * Mathf.Deg2Rad)
                + forward * Mathf.Tan(RelaxForward * Mathf.Deg2Rad)).normalized;
            float rest = motion && app && motion.isActiveAndEnabled ? 1f - app.ArmBlend : 0f;
            float inward = ForeInward + rest * (side == "Left" ? 0.11f : 0.045f);
            float reach = rest > 0 && side == "Left" ? rest * motion.Beat.Reach : 0f;
            var foreDir = (Vector3.down * ForeDown + forward * (ForeForward + .105f * reach) - outward * inward).normalized;

            var hingeLocal = hinge0.sqrMagnitude > 1e-8f ? Quaternion.Inverse(arm.rotation) * hinge0.normalized : Vector3.right;
            Aim(arm, upper0, upperDir);
            // Roll the upper arm so the elbow hinge lies in the new bend plane (no twisted elbow).
            Twist(arm, hingeLocal, upperDir, Vector3.Cross(upperDir, foreDir));
            Aim(fore, hand.position - fore.position, foreDir);
            if (!Application.isPlaying)
            {
                float elbowDeg = Vector3.Angle(arm.position - fore.position, hand.position - fore.position);
                Debug.Log($"ARM RELAX {side} clav={Bone(side + "Shoulder")?.position:F3} shoulder={arm.position:F3} spine2={Bone("Spine2")?.position:F3} hips={Bone("Hips")?.position:F3} elbow={fore.position:F3} hand={hand.position:F3} elbowDeg={elbowDeg:F1}");
            }
        }

        void Rotate(Transform bone, Quaternion world)
        {
            if (staging && !stage.ContainsKey(bone)) stage.Add(bone, bone.localRotation);
            if (!originals.ContainsKey(bone)) originals.Add(bone, bone.localRotation);
            bone.localRotation = Quaternion.Inverse(bone.parent.rotation) * world;
        }

        void Aim(Transform bone, Vector3 from, Vector3 to)
        {
            Rotate(bone, Quaternion.FromToRotation(from, to) * bone.rotation);
        }

        static float ReachForAngle(float upper, float fore, float degrees)
        {
            float c = Mathf.Cos(degrees * Mathf.Deg2Rad);
            return Mathf.Sqrt(Mathf.Max(0f, upper * upper + fore * fore - 2f * upper * fore * c));
        }

        void Reach(string side, Vector3 target, Vector3 pole, Vector3 outward)
        {
            var arm = Bone(side + "Arm");
            var fore = Bone(side + "ForeArm");
            var hand = Bone(side + "Hand");
            if (arm == null || fore == null || hand == null) return;
            var start = arm.position;
            float a = Vector3.Distance(start, fore.position);
            float b = Vector3.Distance(fore.position, hand.position);
            if (a < 0.0001f || b < 0.0001f) return;

            Vector3 hingeLocal = Vector3.right;
            var upper0 = fore.position - start;
            var fore0 = hand.position - fore.position;
            var hinge0 = Vector3.Cross(upper0, fore0);
            if (hinge0.sqrMagnitude > 1e-8f)
                hingeLocal = Quaternion.Inverse(arm.rotation) * hinge0.normalized;

            var delta = target - start;
            var direction = delta.sqrMagnitude > 0.000001f ? delta.normalized : Vector3.down;
            float dMin = ReachForAngle(a, b, ElbowMin);
            float dMax = ReachForAngle(a, b, ElbowMax);
            if (dMin > dMax) { float swap = dMin; dMin = dMax; dMax = swap; }
            float distance = Mathf.Clamp(delta.magnitude, dMin, dMax);
            target = start + direction * distance;
            target = KeepOutside(target);
            delta = target - start;
            if (delta.sqrMagnitude > 0.000001f) direction = delta.normalized;
            distance = Mathf.Clamp(delta.magnitude, dMin, dMax);
            target = start + direction * distance;

            var bend = Vector3.ProjectOnPlane(pole - start, direction);
            if (bend.sqrMagnitude < 0.000001f)
                bend = Vector3.ProjectOnPlane(Vector3.down + outward, direction);
            if (bend.sqrMagnitude < 0.000001f)
                bend = Vector3.ProjectOnPlane(Vector3.right, direction);
            bend.Normalize();
            if (Vector3.Dot(bend, Vector3.down) < 0f) bend = -bend;
            var frame = Quaternion.LookRotation(direction, bend);
            float along = (a * a - b * b + distance * distance) / (2f * distance);
            float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            var elbow = start + frame * new Vector3(0f, height, along);
            Aim(arm, fore.position - start, elbow - start);
            var planeHinge = Vector3.Cross(elbow - start, target - elbow);
            if (planeHinge.sqrMagnitude < 1e-8f) planeHinge = Vector3.Cross(elbow - start, bend);
            Twist(arm, hingeLocal, elbow - start, planeHinge);

            Aim(fore, hand.position - fore.position, target - fore.position);
            PlaceHand(side, hand, fore, outward);
            if (!Application.isPlaying)
            {
                float elbowDeg = Vector3.Angle(start - fore.position, hand.position - fore.position);
                var hip = Bone("Hips");
                float dx = hip != null ? hand.position.x - hip.position.x : 0f;
                Debug.Log($"ARM IK {side} target={target:F3} elbow={fore.position:F3} hand={hand.position:F3} error={Vector3.Distance(hand.position, target):F5} elbowDeg={elbowDeg:F1} dx={dx:F3} handUp={hand.up:F2}");
            }
        }

        /// <summary>
        /// Palm down, fingers along the forearm projected on the desk, yawed at most 15° inward.
        /// Offset maps the clip's finger/palm frame into LookRotation(fingerDir, worldUp).
        /// Forearm roll only takes a small share so the lace cuff stays on the wrist.
        /// </summary>
        void PlaceHand(string side, Transform hand, Transform fore, Vector3 outward)
        {
            var flat = Vector3.ProjectOnPlane(hand.position - fore.position, Vector3.up);
            if (flat.sqrMagnitude < 1e-8f)
                flat = Vector3.ProjectOnPlane(outward.sqrMagnitude > 1e-8f ? outward : Vector3.forward, Vector3.up);
            flat.Normalize();
            float yaw = 0f;
            if (outward.sqrMagnitude > 1e-8f)
            {
                float toward = Vector3.SignedAngle(flat, -outward.normalized, Vector3.up);
                yaw = Mathf.Clamp(Mathf.Abs(toward) < 1f ? 0f : Mathf.Sign(toward) * InwardYaw, -15f, 15f);
            }
            var fingerDir = Quaternion.AngleAxis(yaw, Vector3.up) * flat;
            if (fingerDir.sqrMagnitude < 1e-8f) fingerDir = flat;
            if (fingerDir.z < -0.45f)
                fingerDir = Vector3.Slerp(fingerDir, Vector3.left, 0.6f).normalized;

            var middle = Bone(side + "HandMiddle1");
            var index = Bone(side + "HandIndex1");
            var pinky = Bone(side + "HandPinky1");
            if (middle == null) return;
            var fingerNow = middle.position - hand.position;
            if (fingerNow.sqrMagnitude < 1e-8f) fingerNow = hand.up;
            fingerNow.Normalize();
            var backNow = Vector3.up;
            if (index != null && pinky != null)
            {
                var palmOut = Vector3.Cross(fingerNow, index.position - pinky.position);
                palmOut = Vector3.ProjectOnPlane(palmOut, fingerNow);
                if (palmOut.sqrMagnitude > 1e-8f) backNow = -palmOut.normalized;
            }
            var from = Quaternion.LookRotation(fingerNow, backNow);
            var offset = Quaternion.Inverse(from) * hand.rotation;
            var handRot = Quaternion.LookRotation(fingerDir, Vector3.up) * offset;
            float palmRoll = side == "Left" ? LeftPalmRoll : RightPalmRoll;
            if (Mathf.Abs(palmRoll) > 0.1f)
                handRot = Quaternion.AngleAxis(palmRoll, fingerDir) * handRot;
            var pitchAxis = Vector3.Cross(fingerDir, Vector3.up);
            if (pitchAxis.sqrMagnitude > 1e-6f)
                handRot = Quaternion.AngleAxis(FingerPitch, pitchAxis.normalized) * handRot;

            var axis = hand.position - fore.position;
            if (axis.sqrMagnitude > 1e-8f)
            {
                axis.Normalize();
                var oldRef = Vector3.ProjectOnPlane(hand.rotation * Vector3.right, axis);
                var newRef = Vector3.ProjectOnPlane(handRot * Vector3.right, axis);
                if (oldRef.sqrMagnitude > 1e-8f && newRef.sqrMagnitude > 1e-8f)
                {
                    float roll = Mathf.Clamp(Vector3.SignedAngle(oldRef, newRef, axis), -36f, 36f);
                    Rotate(fore, Quaternion.AngleAxis(roll, axis) * fore.rotation);
                    if (!Application.isPlaying)
                        Debug.Log($"ARM ROLL {side} yaw={yaw:F1} roll={roll:F1}");
                }
            }
            // Full wrist reorientation tears this mesh. A few degrees is enough to tip the palm toward the page.
            handRot = Quaternion.RotateTowards(hand.rotation, handRot, 32f);
            Rotate(hand, handRot);
            if (!Application.isPlaying && index != null && pinky != null)
            {
                var f = (middle.position - hand.position).normalized;
                var p = Vector3.Cross(f, index.position - pinky.position);
                if (p.sqrMagnitude > 1e-8f) p.Normalize();
                Debug.Log($"ARM PALM {side} finger={f:F2} palmOut={p:F2} upDot={Vector3.Dot(p, Vector3.up):F2}");
            }
        }
    }
}
