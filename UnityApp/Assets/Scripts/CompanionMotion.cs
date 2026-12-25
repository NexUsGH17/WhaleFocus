using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // Additive motion on the seated character. Move the ribcage before the arm
    // solver, so the keyboard and mouse remain fixed through each breath.
    [DefaultExecutionOrder(9999)]
    public sealed class CompanionMotion : MonoBehaviour
    {
        public WhaleFocusApp app;
        public float Blink { get; private set; }
        public float Glance { get; private set; }
        public float Breath { get; private set; }
        public float Sway { get; private set; }
        public float Shift { get; private set; }
        public float Reading { get; private set; }
        public Vector2 Gaze { get; private set; }
        internal readonly DeskPhrase Phrase=new DeskPhrase();
        internal float Lounge {get; private set;}
        float readTime,quiet,returnAge=10f;
        readonly List<Channel> vertical=new List<Channel>();
        bool wasWorking;
        readonly List<Channel> softEyes = new List<Channel>();
        readonly List<Channel> brows = new List<Channel>();
        readonly List<SkinnedMeshRenderer> mouthMeshes = new List<SkinnedMeshRenderer>();
        public CastRhythm Beat { get; private set; }
        readonly List<Channel> lips = new List<Channel>();
        readonly List<Channel> pupils = new List<Channel>();
        int actor;
        internal float CameraSide;
        internal string Actor {get;private set;}
        internal CastGesture.Pose Gesture {get;private set;}
        internal CastGesture.BreakPose Rest=>routine.Rest;
        internal float MotionTime=>time;
        internal float engage;
        internal float WindowLook {get;private set;}
        float windowHold,windowWait=27;
        readonly SpeechPace reportPace=new SpeechPace();
        internal void ProjectLine(string text){
            reportPace.Reset();
            if(!string.IsNullOrEmpty(text)){PrepareSpeech();reportPace.Feed(text);}
        }
        internal void PrepareSpeech(){listening=0;if(cast)cast.Fins?.Perk();}
        readonly CastGesture routine=new CastGesture();
        readonly List<Channel> smirks=new List<Channel>();
        CastAccessories extras;
        CastModel cast;
        WindowSky sky;
        ArmIk arms;
        float strokeTime=-10;
        Vector2 previousStroke;

        internal void AfterLook(Transform head, Camera camera)
        {
            var fins=cast?cast.Fins:null;
            if(Actor=="claude" || fins!=null){
                if(Application.isFocused && Input.GetMouseButton(0) && !Ai.ProjectAgent.Open &&
                   !SettingsPanel.IsOpen && !StatsPanel.IsOpen && !TodoPanel.IsOpen){
                    var center=camera.WorldToScreenPoint(head.TransformPoint(new Vector3(0,.202f,.035f)));
                    float radius=(camera.WorldToScreenPoint(head.position+camera.transform.right*.108f)
                        -camera.WorldToScreenPoint(head.position)).magnitude;
                    Vector2 pointer=Input.mousePosition;
                    var delta=pointer-(Vector2)center;
                    delta.y*=1.48f;
                    int side=fins?.SideAt(camera,pointer,radius)??0;
                    if(center.z>0 && (side!=0 || delta.sqrMagnitude<radius*radius) &&
                        (Input.GetMouseButtonDown(0)||(Time.unscaledTime-strokeTime>.28f &&
                        Vector2.Distance(pointer,previousStroke)>radius*.24f)) && !OverControl(pointer)){
                        strokeTime=Time.unscaledTime;previousStroke=pointer;
                        if(fins!=null)fins.Perk(side,true);else routine.Stroke();
                    }
                }
                if(extras)extras.Blush(Gesture.blush);
            }
            if(arms && arms.isActiveAndEnabled)arms.BreakArms(head,Rest);
            if(Gesture.hand>0 && arms && arms.isActiveAndEnabled)
                arms.GestureArm(head,camera,Actor,Gesture,extras);
            else if(extras)extras.HideProp();
        }

        static bool OverControl(Vector2 pointer)
        {
            var es=UnityEngine.EventSystems.EventSystem.current;
            if(!es)return false;
            var hits=new List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es){position=pointer},hits);
            foreach(var hit in hits)
                if(hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>()||
                   hit.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>())return true;
            return false;
        }
        float listening = 4f;
        Ai.AiService voice;
        void Listen() { if (isActiveAndEnabled && app && app.ArmBlend < .1f) PrepareSpeech(); }
        readonly List<Channel> eyelids = new List<Channel>();
        readonly List<Channel> smile = new List<Channel>();
        readonly List<Renderer> glints = new List<Renderer>();
        readonly List<Channel> hair = new List<Channel>();
        readonly List<Channel> ends = new List<Channel>();
        readonly List<Channel> drape = new List<Channel>();
        readonly Dictionary<Mesh,Mesh> copies = new Dictionary<Mesh,Mesh>();
        Transform chest;
        Vector3 restPosition;
        bool posed;
        float time, nextBlink = 2.1f, prevYaw, velocity, sweep, sweepRate, tail, tailRate;
        readonly System.Random random = new System.Random();

        readonly struct Channel
        {
            public readonly SkinnedMeshRenderer renderer;
            readonly int index;
            readonly float scale;
            public Channel(SkinnedMeshRenderer renderer, int index)
            {
                this.renderer = renderer;
                this.index = index;
                var mesh = renderer.sharedMesh;
                scale = mesh.GetBlendShapeFrameWeight(index, mesh.GetBlendShapeFrameCount(index) - 1);
            }
            public void Set(float weight)
            {
                if (renderer != null) renderer.SetBlendShapeWeight(index, weight * scale);
            }
        }

        void Start()
        {
            cast = GetComponentInChildren<CastModel>();
            sky=FindAnyObjectByType<WindowSky>();
            if (cast) actor = System.Array.IndexOf(CastModel.Ids, cast.Id);
            Actor=cast?cast.Id:"";
            arms=GetComponent<ArmIk>();
            if(Actor=="claude"||Actor=="qwen"||Actor=="xai")
                extras=gameObject.AddComponent<CastAccessories>();
            nextBlink += actor * .17f;
            voice = app ? app.ai : null;
            if (voice) voice.UserSpoke += Listen;
            prevYaw = transform.eulerAngles.y;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "mixamorig:Spine2") { chest = t; break; }
            var renderers = GetComponentsInChildren<Renderer>();
            var contour = System.Array.Find(renderers, r => r.name == "DeepSeek mouth contour") as SkinnedMeshRenderer;
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                if (r.name.EndsWith("_Highlight")) glints.Add(r);
                if (!(r is SkinnedMeshRenderer skin) || !skin.sharedMesh) continue;
                if (contour && contour.sharedMesh && (skin.name == "Body" || skin.name == "Body_Outline" || skin == contour))
                    BindSmile(skin, contour.sharedMesh.bounds);
                else
                    BindShape(skin, "OD_corner_up", smile);
                var mesh = skin.sharedMesh;
                int blink = mesh.GetBlendShapeIndex("EA_blink");

                BindShape(skin, "CastSmirk", smirks);
                BindShape(skin, "CastSpeech", lips);
                BindShape(skin, "CastLook", pupils);
                BindShape(skin, "CastLookDown", vertical);
                BindShape(skin, "CastEnds", ends);
                BindShape(skin, "EA_happy_eye", softEyes);
                BindShape(skin, "EA_brow_happy", brows);

                if (blink >= 0) eyelids.Add(new Channel(skin, blink));

                if (skin.name == "Hair" || skin.name == "Hair_Outline" ||
                    skin.name == "Hair_Front" || skin.name == "Hair_Front_Outline" ||
                    skin.name == "Teacher_Ahoge" || skin.name == "Teacher_Ahoge_Outline")
                    BindHair(skin);
            }
        }

        // This bake has empty smile deltas on Body. Deform the rebuilt lip
        // seam and its separate contour in the same bind-space field.
        void BindSmile(SkinnedMeshRenderer skin, Bounds lip)
        {
            var src = skin.sharedMesh;
            const string shape = "WF_SoftSmile";
            if (src.GetBlendShapeIndex("OD_corner_up") < 0) return;
            if (!src.isReadable || lip.extents.z < 0.0001f)
            {
                BindShape(skin, "OD_corner_up", smile);
                return;
            }
            if (!copies.TryGetValue(src, out var mesh))
            {
                var delta = src.vertices;
                for (int i = 0; i < delta.Length; i++)
                {
                    Vector3 p = delta[i];
                    float z = p.z - lip.center.z;
                    float u = z / lip.extents.z;
                    float mask = (1f - Ease((Mathf.Abs(p.y - lip.center.y) - 0.001f) / 0.010f))
                               * (1f - Ease((Mathf.Abs(z) - 0.005f) / 0.010f))
                               * Ease((lip.center.x + 0.018f - p.x) / 0.014f);
                    float corner = Mathf.Min(u * u, 1f);
                    delta[i] = new Vector3(0f, 0.00172f * corner - 0.00024f, 0.28f * z) * mask;
                }
                mesh = Instantiate(src);
                mesh.AddBlendShapeFrame(shape, 100f, delta, null, null);
                copies[src] = mesh;
            }
            skin.sharedMesh = mesh;
            mouthMeshes.Add(skin);
            BindShape(skin, shape, smile);
        }

        static void BindShape(SkinnedMeshRenderer skin, string name, List<Channel> channels)
        {
            int index = skin.sharedMesh.GetBlendShapeIndex(name);
            if (index >= 0) channels.Add(new Channel(skin, index));
        }

        // The baked model has no spring chain. Build bend and follow-through targets per
        // distinct mesh in bind space. Pin roots and share it with the outline.
        void BindHair(SkinnedMeshRenderer skin)
        {
            var src = skin.sharedMesh;
            if (!src.isReadable) return;
            if (!copies.TryGetValue(src, out var mesh))
            {
                bool tuft = skin.name.StartsWith("Teacher_Ahoge");
                bool fringe = skin.name.StartsWith("Hair_Front");
                mesh = Instantiate(src);
                var v = mesh.vertices;
                var tips = tuft || fringe ? null : new Vector3[v.Length];
                var settle = tips == null ? null : new Vector3[v.Length];
                var bounds = mesh.bounds;
                for (int i = 0; i < v.Length; ++i)
                {
                    float h = Mathf.InverseLerp(bounds.min.y, bounds.max.y, v[i].y);
                    float s = tuft ? h : Mathf.Clamp01(1f - h / (fringe ? 0.88f : 0.73f));
                    // Bind-space +X points back, +Z across the shoulders.
                    // Offset the outside locks along an arc, with the ends
                    // tucked in above the chair arms when she faces the desk.
                    var point = v[i];
                    float radial = Mathf.Clamp(point.x / 0.15f, -1f, 1f);
                    float reach = tuft ? -0.009f : fringe ? -0.004f : 0.021f * radial;
                    v[i] = new Vector3(-0.085f * point.z * s * s, 0f, reach * s * s);
                    if (tips == null) continue;
                    float fall = s * s * s;
                    tips[i] = new Vector3(-0.10f * point.z, 0f, 0.019f * radial) * fall;
                    float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.015f, 0.075f, point.x));
                    settle[i] = new Vector3(-0.014f, 0.034f, -0.35f * point.z) * (back * fall);
                }
                mesh.AddBlendShapeFrame("WF_Bend", 100f, v, null, null);
                if (tips != null) mesh.AddBlendShapeFrame("WF_Tips", 100f, tips, null, null);
                if (settle != null) mesh.AddBlendShapeFrame("WF_Drape", 100f, settle, null, null);
                copies[src] = mesh;
            }
            skin.sharedMesh = mesh;
            hair.Add(new Channel(skin, mesh.GetBlendShapeIndex("WF_Bend")));
            int tip = mesh.GetBlendShapeIndex("WF_Tips");
            if (tip >= 0) ends.Add(new Channel(skin, tip));
            int pose = mesh.GetBlendShapeIndex("WF_Drape");
            if (pose >= 0) drape.Add(new Channel(skin, pose));
        }

        void Update() { if(!cast)Restore(); }
        void Restore()
        {
            if (!posed) return;
            if (chest) chest.localPosition = restPosition;
            posed = false;
        }
        void OnDisable()
        {
            Restore();
            if(extras){extras.HideProp();extras.Blush(0);}
            foreach(var c in smirks)c.Set(0);
            foreach (var c in lips) c.Set(0);
            foreach (var c in pupils) c.Set(0);
            foreach (var c in vertical) c.Set(0);
            foreach (var c in eyelids) c.Set(0);
            foreach (var c in smile) c.Set(0);
            foreach (var c in softEyes) c.Set(0);
            foreach (var c in brows) c.Set(0);

            Gaze = Vector2.zero;
            heldFor=0;fixation=Vector2.zero;stop=0;
            foreach (var c in hair) c.Set(0);
            foreach (var c in ends) c.Set(0);
            foreach (var c in drape) c.Set(0);
            tail = tailRate = sweep = sweepRate = velocity = 0f;
            foreach (var r in glints) if (r) r.enabled = true;
        }
        void OnDestroy()
        {
            if (voice) voice.UserSpoke -= Listen;
            foreach (var c in hair)
                foreach (var pair in copies)
                    if (c.renderer && c.renderer.sharedMesh == pair.Value) c.renderer.sharedMesh = pair.Key;
            foreach (var skin in mouthMeshes)
                foreach (var pair in copies)
                    if (skin && skin.sharedMesh == pair.Value) skin.sharedMesh = pair.Key;
            foreach (var mesh in copies.Values) Destroy(mesh);
        }

        static float Ease(float x) => Mathf.SmoothStep(0, 1, x);
        static float Pulse(float t, float start, float rise, float end, float fall) =>
            Ease((t - start) / rise) * (1f - Ease((t - end) / fall));

        // Ballistic changes of fixation with still intervals. Avoid frame
        // noise, coupling to the blink scheduler, and drift after refocusing.
        Vector2 fixation;
        float heldFor;
        int stop;
        Vector2 FocusPoint(float work,float dt)
        {
            heldFor-=dt;
            if(heldFor<=0){
                float angle=actor*1.711f+(++stop)*2.39996f;
                float strength=(stop%3==0?.24f:1f)*(.92f+.13f*Mathf.Cos(angle*.73f));
                fixation=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)*.54f)*strength;
                heldFor=.79f+.67f*(1+Mathf.Sin(angle*2.25f));
            }
            float attentive=Pulse(listening,.02f,.15f,.69f,.52f);
            return fixation*(1-.92f*attentive)*(1-.69f*work)*(1-Rest.grasp);
        }

        void AnimateFace(float work, float t, float dt)
        {
            bool working = app.TurningToDesk;
            if (wasWorking && !working && work > 0.35f) returnAge = 0f;
            wasWorking = working;
            returnAge += dt;

            // Shift fixation before the head follows. Pitch is positive upwards.
            float aside = Pulse(t, 3.23f, 0.12f, 4.64f, 0.15f);
            float keys=Phrase.LookDown;
            float scan=Phrase.Scan;
            float turn = app.GazeBlend - app.TurnBlend;
            var idle = new Vector2(-6f * aside + 2f * Glance, -2f * aside);
            idle=Vector2.Lerp(idle,new Vector2(4.5f,-2.6f),Lounge);
            var desk = new Vector2(3f * scan, 1.6f - 7f * keys);
            if(Ai.ProjectAgent.Reading || Phrase.Rest>0)
            {
                // Slow scan with a short return saccade, independent of the typing cycle.
                float r=Mathf.Repeat(readTime,2.48f);
                var line=new Vector2(5.2f*(Ease(r/2.24f)-Ease((r-2.24f)/.24f)) - 2.6f,1.3f);
                desk=Vector2.Lerp(desk,line,Phrase.Rest);
            }
            var target = Vector2.Lerp(idle, desk, work) + new Vector2(8f * turn, 0f);
            target.x += Beat.Eyes * (1f - work)*(1-Lounge);
            target.y -= 4f*app.Gather;
            target=Vector2.Lerp(target,new Vector2(3.6f,-6.2f+2.4f*Rest.lift),Rest.grasp);
            target*=1-Gesture.attention;
            target=Vector2.Lerp(target,new Vector2(-5.4f,1.8f),WindowLook);
            if(Actor!="openai")target.x+=Gesture.eyes;
            else target.x=Mathf.Lerp(target.x,CameraSide*5.8f,Gesture.eyes);
            float attend=Pulse(listening,.02f,.16f,.74f,.52f)*(1-work);
            target=Vector2.Lerp(target,new Vector2(0,.65f),attend*.88f);
            target+=FocusPoint(work,dt);
            Gaze = Vector2.Lerp(Gaze, Vector2.ClampMagnitude(target, 8f), 1f - Mathf.Exp(-26f * dt));

            float greet = Pulse(returnAge, 0.40f, 0.48f, 1.65f, 1.25f);
            float ease = Pulse(t, 5.06f, 0.60f, 6.3f, 1.42f);
            float warmth = (1f - work) * (0.34f + 0.66f * Mathf.Max(greet, 0.65f * ease));
            float open = 1f - Blink;
            foreach (var c in pupils) c.Set(Mathf.Clamp(Gaze.x / 6f, -1f, 1f) * open);
            foreach (var c in vertical)c.Set(Mathf.Clamp(-Gaze.y/6f,-1,1)*open*open);
            foreach (var c in eyelids) c.Set(Blink);
            foreach (var r in glints) if (r) r.enabled = Blink < 0.26f;
            float answer=Pulse(listening,.28f,.42f,1.5f,.87f)*(1-work);
            warmth=Mathf.Max(Mathf.Max(warmth,Gesture.smile),answer*.84f);
            foreach (var c in softEyes) c.Set(open*open*warmth*(.47f+.34f*answer));
            foreach (var c in brows) c.Set(Mathf.Clamp01(.18f*warmth+.81f*attend+.53f*greet*(1-work)));
            foreach(var c in smirks)c.Set(Gesture.smirk);
            float speech = Mathf.Max(reportPace.Open,voice ? voice.Mouth.Open : 0f);
            foreach (var c in lips) c.Set(speech);
            foreach (var c in smile) c.Set(warmth * (1f - speech));

        }

        void LateUpdate()
        {
            if(cast)Restore();
            if (!app) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.08f);
            time += dt;
            reportPace.Step(dt);
            listening += dt;
            Beat = CastRhythm.Sample(time, actor, listening);
            if(Actor=="claude"){
                var precise=Beat;
                precise.Yaw*=.22f;precise.Roll*=.24f;precise.Eyes*=.45f;
                Beat=precise;
            }
            float work = app.ArmBlend;
            if(cast && app.moodLight)cast.Relight(app.moodLight.TimeProfile.sunIntensity,
                sky?sky.Wetness:0,work,Time.unscaledDeltaTime);
            bool talking=listening<2 || reportPace.Open>0 || (voice && (voice.Busy || voice.Mouth.Open>0));
            bool free=app.GazeBlend<.02f && work<.02f && app.TurnBlend<.02f && !app.TurningToDesk;
            routine.RestStep(dt,free,talking);
            engage=Mathf.MoveTowards(engage,free&&(talking||Rest.glance>0)?1:0,dt*2.8f);
            Gesture=routine.Tick(Actor,dt,app.GazeBlend<.02f && work<.02f && app.TurnBlend<.02f,
                work>.99f && app.GazeBlend>.98f && app.Core!=null && (Ai.ProjectAgent.Working || (app.Core.phase==Phase.Focus && app.Core.Running)), talking);
            bool observing=free && !talking && !Rest.HandsBusy && Gesture.hand<.01f &&
                           Gesture.attention<.05f && engage<.05f && !Ai.ProjectAgent.Reading;
            if(!observing)windowHold=0;
            else if(windowHold>0)windowHold-=dt;
            else if((windowWait-=dt)<=0){
                bool raining=sky && (sky.Wetness>.1f || sky.Snow>.1f);
                windowHold=(raining?3.4f:2.1f)+(float)random.NextDouble();
                windowWait=(raining?22:39)+random.Next(8,29);
            }
            WindowLook=Mathf.MoveTowards(WindowLook,windowHold>0?1:0,dt*(observing?1.5f:3f));
            // Shift between two resting poses. Keep the typing gaze on a
            // separate clock so a pause does not skip the current movement.
            Shift = Mathf.Sin(0.48f * time + 0.42f * Mathf.Sin(time * 0.25f));
            quiet=free&&!talking?quiet+dt:0;
            float still=Mathf.Repeat(quiet,32f+.73f*actor);
            float rest=observing&&WindowLook<.02f?
                Pulse(still,1.6f+actor*.14f,1.42f,13.5f,1.55f)+Pulse(still,21f,1.32f,29f,1.75f):0f;
            Lounge=Mathf.MoveTowards(Lounge,rest,dt*(observing?1.05f:2.3f));
            bool moving=work<.9999f||!app.TurningToDesk;
            Phrase.Step(dt,Mathf.Max(0,actor),work>.46f,
                !moving&&!app.DeskPause&&!Ai.ProjectAgent.Reading);
            readTime=Phrase.Rest>0?readTime+dt:0;
            Reading=Mathf.Lerp(Reading,Phrase.LookDown,1-Mathf.Exp(-7.2f*dt));
            float phase = time * 1.41f + 0.16f * Mathf.Sin(0.53f * time);
            Breath = Mathf.Sin(phase) + 0.11f * Mathf.Sin(2f * phase);
            if (chest)
            {
                restPosition = chest.localPosition;
                chest.position += Vector3.up * (Mathf.Lerp(0.0037f, 0.0022f, work) * Breath);
            }

            // Fast close, short hold, slower release. Schedule in local time
            // so a suspended window never has to replay missed blinks.
            float age = time - nextBlink;
            Blink = Mathf.Max(Mathf.Max(Gesture.lids,CastRhythm.Blink(age)),Rest.stretch*.95f);
            // Let the upper lids settle as the eyes drop to the desk.
            float relaxed=.095f*Reading+.076f*Lounge+.085f*app.Gather;
            relaxed=Mathf.Lerp(relaxed,.14f+.86f*Rest.sip,Rest.grasp);
            Blink+=relaxed*(1-Blink);
            if (age > 0.25f) nextBlink = time + 2.6f + 3.2f * (float)random.NextDouble();
            float t = Mathf.Repeat(time + 0.6f * Mathf.Sin(time * 0.31f), 9.7f);
            Glance = Ease((t - 3.4f) / 0.28f) * (1f - Ease((t - 4.75f) / 0.48f));
            AnimateFace(work, t, dt);
            posed = true;

            float yaw = transform.eulerAngles.y;
            float speed = Mathf.DeltaAngle(prevYaw, yaw) / Mathf.Max(dt, 0.001f);
            prevYaw = yaw;
            velocity = Mathf.Lerp(velocity, Mathf.Clamp(speed / 130f, -1, 1), 1f - Mathf.Exp(-14f * dt));
            sweep = Mathf.SmoothDamp(sweep, velocity, ref sweepRate, 0.15f, 8f, dt);
            Sway = Mathf.Clamp(0.87f * sweep + 0.10f * Mathf.Sin(phase - 0.65f)
                              + 0.055f * Mathf.Sin(2.3f * time), -1f, 1f);
            // Keep the last section moving briefly after a turn stops.
            // Substeps bound the integrator even on a low-refresh desktop.
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt * 120f));
            float step = dt / steps;
            for (int i = 0; i < steps; ++i)
            {
                tailRate += (110f * (Sway - tail) - 10f * tailRate) * step;
                tail += tailRate * step;
            }
            float tuck = Mathf.Lerp(0.35f, 0.86f, work) + 0.13f * Mathf.Abs(tail);
            foreach (var c in drape) c.Set(tuck);
            foreach (var c in hair) c.Set(Mathf.Clamp(Sway+.32f*Rest.brush*Rest.sweep,-1,1));
            foreach (var c in ends) c.Set(Mathf.Clamp(tail + .21f * Mathf.Sin(time * 1.56f), -1f, 1f));
        }
    }
}
