using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace WhaleFocus
{
    /// <summary>Full-detail, reversible eight-provider workroom.</summary>
    public sealed class BeastScene : MonoBehaviour
    {
        public BeastSession Session { get; private set; }
        public BeastWorker Supervisor { get; private set; }
        public GameObject Stage { get; private set; }
        public readonly List<GameObject> Characters = new List<GameObject>();
        public LineRenderer Lash { get; private set; }
        readonly List<Material> materials = new List<Material>();
        readonly List<Object> characterResources = new List<Object>();
        readonly Dictionary<GameObject, bool> visibility = new Dictionary<GameObject, bool>();
        readonly Dictionary<Light, float> lights = new Dictionary<Light, float>();
        readonly Dictionary<Transform, Vector3> roomScales = new Dictionary<Transform, Vector3>();
        readonly List<Text> labels = new List<Text>();
        SceneFactory.Built built;
        SceneFactory.Config config;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        float fov, whipTime = -1;
        int target, nextTarget;
        Vector3 targetBase;
        Transform grip;
        Font font;
        static readonly string[] Providers = { "openai", "claude", "gemini", "kimi", "glm", "qwen", "xai", "deepseek" };
        static readonly string[] Names = { "GPT", "Claude", "Gemini", "Kimi", "GLM", "Qwen", "Grok", "DeepSeek" };
        static readonly Color[] Colors = {
            Color.white, new Color(1,.46f,.17f), new Color(.73f,.39f,1),
            new Color(1,.84f,.12f), new Color(.55f,.62f,.68f),
            new Color(.40f,.43f,1), new Color(1,.20f,.27f), new Color(.14f,.52f,1) };

        public void Initialize(SceneFactory.Built scene, SceneFactory.Config cfg) { built = scene; config = cfg; }
        void Update()
        {
            if (WhaleFocus.Ai.ProjectAgent.Open) return;
            if (Input.GetKeyDown(KeyCode.B) &&
                !(EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                  EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() != null))
                Toggle();
        }
        public void Toggle() { if (Stage == null) Enter(); else Exit(); }
        void Hide(GameObject go)
        {
            if (go == null || visibility.ContainsKey(go)) return;
            visibility.Add(go, go.activeSelf); go.SetActive(false);
        }
        public void Enter()
        {
            if (Stage != null || built.character == null) return;
            cameraPosition = built.camera.transform.position; cameraRotation = built.camera.transform.rotation;
            fov = built.camera.fieldOfView;
            Hide(built.character); Hide(built.chair != null ? built.chair.gameObject : null);
            Hide(built.root.transform.Find("OriginalDesk")?.gameObject);
            Hide(built.root.transform.Find("Room details")?.gameObject);
            Hide(built.root.transform.Find("Rug")?.gameObject);
            Hide(built.root.transform.Find("LampAirCone")?.gameObject);
            foreach (string name in new[] { "WindowAirBand", "DeskDust", "NeonDesk", "ScreenStrip" })
                Hide(built.root.transform.Find(name)?.gameObject);
            Hide(built.canvas != null ? built.canvas.gameObject : null);
            built.app.moodLight.StopAllCoroutines();
            built.app.moodLight.presentationOverride = true;
            foreach (var light in built.root.GetComponentsInChildren<Light>())
            { lights[light] = light.intensity; light.intensity *= .32f; }
            Stage = new GameObject("BeastScene"); Stage.transform.SetParent(transform, false);
            // Extend the existing room shell to cover the wider PC panorama.
            foreach (string name in new[] { "Floor", "WallNorth", "WallWest" })
            {
                var shell = built.root.transform.Find(name);
                if (shell == null) continue;
                roomScales[shell] = shell.localScale;
                shell.localScale = name == "Floor" ? new Vector3(12,.04f,12) :
                    name == "WallNorth" ? new Vector3(12,4.5f,.06f) : new Vector3(.06f,4.5f,12);
            }
            Session = new BeastSession("deepseek", Providers.Take(7), "Beast mode preview");
            Session.Start();
            Supervisor = new BeastWorker { id = "supervisor", providerId = "deepseek", state = WorkerState.Working };
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Segoe UI" }, 32);
            built.camera.transform.position = new Vector3(.25f, 2.5f, -5.0f);
            built.camera.transform.LookAt(new Vector3(.25f, .95f, 1.0f));
            built.camera.fieldOfView = 42;
            var table = SceneFactory.Prop("Table 2", Stage.transform, new Vector3(0,0,.65f), 0, new Vector3(1.8f,1,.85f));
            if (table != null)
            {
                var original = built.root.transform.Find("OriginalDesk");
                var source = original.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.sharedMaterial != null);
                if (source != null)
                    foreach (var r in table.GetComponentsInChildren<Renderer>())
                    {
                        r.sharedMaterial = source.sharedMaterial;
                        var block = new MaterialPropertyBlock(); source.GetPropertyBlock(block); r.SetPropertyBlock(block);
                    }
            }
            for (int i = 0; i < 8; i++) BuildPerson(i);
            var lamp = new GameObject("Supervisor spotlight"); lamp.transform.SetParent(Stage.transform);
            lamp.transform.position = new Vector3(2.2f, 2.65f, -.1f);
            lamp.transform.LookAt(new Vector3(2.0f,.7f,.65f));
            var spot = lamp.AddComponent<Light>(); spot.type = LightType.Spot;
            spot.color = new Color(1,.86f,.65f); spot.intensity = 5;
            spot.range = 7; spot.spotAngle = 80; spot.innerSpotAngle = 38;
            spot.shadows = LightShadows.Soft; spot.shadowResolution = LightShadowResolution.VeryHigh;
            var housing = Box("Spotlight housing", lamp.transform, new Vector3(0,0,-.10f),
                new Vector3(.25f,.16f,.25f), Make(new Color(.035f,.045f,.06f)), PrimitiveType.Cylinder);
            housing.transform.localRotation = Quaternion.Euler(90,0,0);
            var lensMat = Make(new Color(1,.88f,.65f));
            lensMat.EnableKeyword("_EMISSION"); lensMat.SetColor("_EmissionColor", new Color(1,.8f,.45f)*2);
            var lens = Box("Spotlight lens", lamp.transform, new Vector3(0,0,.065f),
                new Vector3(.21f,.008f,.21f), lensMat, PrimitiveType.Cylinder);
            lens.transform.localRotation = Quaternion.Euler(90,0,0);
            var fill = new GameObject("Station softbox"); fill.transform.SetParent(Stage.transform);
            fill.transform.rotation = Quaternion.Euler(35, -20, 0);
            var lightFill = fill.AddComponent<Light>(); lightFill.type = LightType.Directional;
            lightFill.color = new Color(.66f,.78f,1); lightFill.intensity = .55f;
            lightFill.cullingMask = (1 << SceneFactory.CharacterLayer) | (1 << SceneFactory.EyeLayer);
            lightFill.shadows = LightShadows.Soft;
            Pose(0);
        }
        void BuildPerson(int i)
        {
            float x = (i - 3) * .66f;
            bool boss = i == 7;
            var person = CastModel.Spawn(Providers[i],Stage.transform,!boss,animate:false);
            person.name = Names[i] + (boss ? " Supervisor" : " Station");
            Characters.Add(person);
            person.transform.rotation = Quaternion.Euler(0, 270, 0);
            person.transform.position = boss ? new Vector3(2.85f,0,.65f) : new Vector3(x,0,1.47f);
            foreach (var r in person.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int j = 0; j < mats.Length; j++)
                {
                    if (mats[j] == null) continue;
                    var copy = new Material(mats[j]); materials.Add(copy); mats[j] = copy;
                    string name = copy.name.ToLowerInvariant();
                    if (!r.name.EndsWith("_Outline") && !CharacterLook.IsMmdEdge(copy) &&
                        (name.Contains("torso") || name.Contains("bow") || name.Contains("headdress")))
                    {
                        var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block, j);
                        if (copy.HasProperty("_Color")) copy.SetColor("_Color", Colors[i]);
                        block.SetColor("_Color", Colors[i]);
                        block.SetColor("_ShadeColor", Colors[i] * .65f);
                        r.SetPropertyBlock(block, j);
                    }
                }
                r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
                if (r is SkinnedMeshRenderer skin) { skin.updateWhenOffscreen = true; skin.forceMatrixRecalculationPerRender = true; }
            }
            if (boss)
            {
                foreach (string side in new[] { "Left", "Right" })
                {
                    Aim(Bone(person, side + "UpLeg"), Bone(person, side + "Leg"), Vector3.down);
                    Aim(Bone(person, side + "Leg"), Bone(person, side + "Foot"), Vector3.down);
                    Aim(Bone(person, side + "Arm"), Bone(person, side + "ForeArm"), new Vector3(side == "Right" ? -.3f : .2f,-1,0));
                    Aim(Bone(person, side + "ForeArm"), Bone(person, side + "Hand"), new Vector3(-.3f,-.6f,-.5f));
                }
                float footY = Mathf.Min(Bone(person,"LeftFoot").position.y, Bone(person,"RightFoot").position.y);
                person.transform.position += Vector3.up * (.09f - footY);
                grip = new GameObject("Whip grip").transform; grip.SetParent(Bone(person,"RightHand"), false);
                var scale = grip.lossyScale;
                grip.localScale = new Vector3(1/scale.x,1/scale.y,1/scale.z);
                grip.rotation = Quaternion.identity;
                Box("Leather handle", grip, Vector3.zero, new Vector3(.04f,.06f,.04f), Make(new Color(.15f,.07f,.035f)), PrimitiveType.Cylinder);
                var lashGo = new GameObject("Whip 8-point tapered leather"); lashGo.transform.SetParent(Stage.transform);
                Lash = lashGo.AddComponent<LineRenderer>(); Lash.positionCount = 8;
                Lash.sharedMaterial = Make(new Color(.32f,.12f,.035f));
                Lash.startWidth = .018f; Lash.endWidth = .002f; Lash.numCornerVertices = 6; Lash.numCapVertices = 6;
                Lash.shadowCastingMode = ShadowCastingMode.On;
            }
            else
            {
                SceneFactory.Prop("Chair", Stage.transform, new Vector3(x,0,1.52f), 0, Vector3.one * .80f);
                var ik = person.AddComponent<ArmIk>(); ik.station = true; ik.writingPhase = i;
                ik.stationLeft = new Vector3(x+.13f,.795f,1.16f);
                ik.stationRight = new Vector3(x-.13f,.80f,1.16f); ik.Enable(true); ik.Apply();
                var paper = Make(new Color(.89f,.87f,.78f));
                Box("Notebook " + Names[i], Stage.transform, new Vector3(x,.782f,1.04f), new Vector3(.36f,.018f,.25f), paper);
                for (int line = 0; line < 6; line++)
                    Box("Notebook ruled line", Stage.transform, new Vector3(x,.793f,.96f+line*.027f), new Vector3(.28f,.001f,.002f), Make(new Color(.28f,.36f,.43f)));
                Box("Provider desk stripe", Stage.transform, new Vector3(x,.79f,.43f), new Vector3(.5f,.008f,.035f), Make(Colors[i]));
            }
            var bubble = new GameObject("Status " + Names[i], typeof(RectTransform), typeof(Canvas));
            bubble.transform.SetParent(Stage.transform);
            bubble.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            bubble.transform.position = new Vector3(person.transform.position.x, Bone(person,"Head").position.y+.32f, person.transform.position.z);
            bubble.transform.rotation = built.camera.transform.rotation;
            bubble.transform.localScale = Vector3.one * .002f;
            var rect = (RectTransform)bubble.transform; rect.sizeDelta = new Vector2(290,100);
            bubble.AddComponent<Image>().color = new Color(.035f,.055f,.09f,.94f);
            var textGo = new GameObject("Label", typeof(RectTransform)); textGo.transform.SetParent(bubble.transform,false);
            var textRect = (RectTransform)textGo.transform; textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one; textRect.sizeDelta = Vector2.zero;
            var text = textGo.AddComponent<Text>(); text.font = font; text.fontSize = 30; text.alignment = TextAnchor.MiddleCenter; text.color = Colors[i];
            labels.Add(text);
        }
        static Transform Bone(GameObject person, string suffix) => person.GetComponentsInChildren<Transform>(true).First(t => t.name == "mixamorig:" + suffix);
        static void Aim(Transform bone, Transform end, Vector3 direction) { bone.rotation = Quaternion.FromToRotation(end.position-bone.position,direction)*bone.rotation; }
        Material Make(Color color) { var m = new Material(Shader.Find("Standard")); m.color = color; m.SetFloat("_Glossiness",.18f); materials.Add(m); return m; }
        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, PrimitiveType type = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent,false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
        static string State(WorkerState state)
        {
            switch (state) { case WorkerState.Thinking: return "思考中…"; case WorkerState.Working: return "输出中…"; case WorkerState.Done: return "完成"; case WorkerState.Rejected: return "被打回"; default: return "等待"; }
        }
        void LateUpdate() { if (Stage != null) Pose(Time.deltaTime); }
        public void Pose(float delta)
        {
            if (Stage == null) return;
            for (int i=0;i<8;i++) labels[i].text = Names[i] + "\n" + State(i==7 ? Supervisor.state : Session.workers[i].state);
            if (whipTime >= 0)
            {
                whipTime += delta;
                Characters[target].transform.position = targetBase + Vector3.up * (whipTime < .15f ? .055f*Mathf.Sin(Mathf.PI*whipTime/.15f) : 0);
                if (whipTime >= .25f) whipTime = -1;
            }
            var start = grip.position + Vector3.up*.06f;
            for (int i=0;i<8;i++)
            {
                float t=i/7f;
                var rest = start + new Vector3(-.9f*t, .38f*Mathf.Sin(t*Mathf.PI)-.45f*t, -.18f*t);
                if (whipTime >= 0)
                {
                    var end = Characters[target].transform.position + Vector3.up*1.15f;
                    var strike = Vector3.Lerp(start,end,t) + Vector3.up*(.65f*Mathf.Sin(t*Mathf.PI));
                    rest = Vector3.Lerp(rest,strike,Mathf.Sin(Mathf.PI*whipTime/.25f));
                }
                Lash.SetPosition(i,rest);
            }
        }
        public void Whip() { Whip(nextTarget++ % 7); }
        public void Whip(int station)
        {
            if (Stage == null || station < 0 || station >= 7) return;
            if (whipTime >= 0) Characters[target].transform.position = targetBase;
            target = station; targetBase = Characters[target].transform.position; whipTime = 0;
            Session.Whip(Session.workers[target].id);
        }
        public void Exit()
        {
            if (Stage == null) return;
            Stage.SetActive(false); Release(Stage); Stage = null;
            foreach (var pair in visibility) if (pair.Key != null) pair.Key.SetActive(pair.Value);
            foreach (var pair in lights) if (pair.Key != null) pair.Key.intensity = pair.Value;
            foreach (var pair in roomScales) if (pair.Key != null) pair.Key.localScale = pair.Value;
            if (built.app != null && built.app.moodLight != null) built.app.moodLight.presentationOverride = false;
            if (built.camera != null)
            { built.camera.transform.SetPositionAndRotation(cameraPosition,cameraRotation); built.camera.fieldOfView=fov; }
            foreach (var mat in materials) Release(mat);
            foreach (var resource in characterResources) Release(resource);
            if (font != null) Release(font);
            materials.Clear(); characterResources.Clear(); visibility.Clear(); lights.Clear(); roomScales.Clear();
            Characters.Clear(); labels.Clear(); whipTime=-1;
        }
        static void Release(Object obj) { if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj); }
        void OnDestroy() { Exit(); }
    }
}
