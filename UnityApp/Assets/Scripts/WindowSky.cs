using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>Fade skies independently of the fixed shore, glass and local weather.</summary>
    public sealed class WindowSky : MonoBehaviour
    {
        public const float CheckSeconds = 60f;
        public const float FadeSeconds = 0.8f;
        public const float DriftPerMinute = 0.005f;
        // Frame the horizon below the monitors and leave room above the clouds.
        // Keep the vertical range within the panorama to avoid ground wrapping at the top.
        static readonly Vector2 SkyScale = new Vector2(0.86f, 0.61f);
        static readonly Vector2 BaseOffset = new Vector2(0.214f, 0.382f);
        // Match the original panorama's moon to the one on the clear layer.
        static readonly Vector2 CloudyNightScale=new Vector2(1.17f,.973f);
        static readonly Vector2 CloudyNightOffset=new Vector2(.082f,.124f);


        /// <summary>编辑器出图专用：覆盖本地小时；null 时按 DateTime.Now。</summary>
        public static float? PreviewHour;

        /// <summary>天气源（SceneFactory 建完 HUD 后接 WeatherView.Service）；为 null 只按小时。</summary>
        WeatherService source;
        public WeatherService weather
        {
            get => source;
            set
            {
                if (source == value) return;
                if (source != null) source.Changed -= WeatherChanged;
                source = value;
                if (source != null) source.Changed += WeatherChanged;
                WeatherChanged();
            }
        }

        void WeatherChanged() => Refresh(false);

        /// <summary>当前显示的贴图名（Layout 日志用）。</summary>
        public string CurrentName => currentName;

        // WMO 阴雨码（WO-064 表格）
        static readonly int[] OtherOvercastCodes = { 3, 45, 48, 71, 73, 75, 77, 85, 86 };
        static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();

        HarborView harbor;
        WindowRain rain;
        internal bool ShowDrops {get;set;}=true;
        WindowWeather air;
        internal float Cloud {get;private set;}
        internal float Snow {get;private set;}
        internal bool Foggy {get;private set;}
        float brightness=1,goal=1;
        float wind=1;
        internal float Breeze => Mathf.InverseLerp(1,4,wind);
        Material garland;
        Mesh garlandMesh;
        Material matA, matB;          // A = 当前图；B = 交叉淡化时升起的新图
        string currentName, fadingName;
        float fade = 1f;
        bool fading;
        float checkTimer, driftMinutes;

        static Shader SkyShader()
        {
            var sh = Shader.Find("WhaleFocus/Air");
            if (sh == null || !sh.isSupported) sh = Shader.Find("Legacy Shaders/Particles/Additive");
            return sh;
        }

        /// <summary>窗外大 quad（玻璃后方 2 m，12×4.96，比窗洞大 → 有视差）。建好立即按当前时间选图。</summary>
        internal float Wetness {get;private set;}

        public static WindowSky Attach(Transform parent, Vector3 localPos, Vector2 size, Material frame = null)
        {
            var go = new GameObject("WindowSky");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sky = go.AddComponent<WindowSky>();
            sky.skyMesh=QuadMesh(size, Color.white);
            sky.fadeMesh=QuadMesh(size, Color.white);
            sky.matA = sky.MakeQuad("SkyA", go.transform, sky.skyMesh, 0f);
            sky.matB = sky.MakeQuad("SkyB", go.transform, sky.fadeMesh, 0.005f);
            sky.harbor=new HarborView(go.transform);
            if (frame) sky.AddWindowLights(frame);
            sky.Refresh(true);
            sky.ApplyOffset();
            return sky;
        }

        // Two loops of warm lights just inside the glass. One vertex-coloured
        // mesh for all the bulbs and their halos, without additional point lights.
        static Vector3 Cord(float t)
        {
            float u = Mathf.Abs(t);
            return new Vector3((SceneFactory.WinW * 0.5f - 0.035f) * t,
                               0.40f + 0.30f * t - 1.30f * u * (1f - u), 0f);
        }

        void AddWindowLights(Material frame)
        {
            var go = new GameObject("WindowLights");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -SceneFactory.SkyDepth - 0.125f);
            var wire = new GameObject("LightCord").AddComponent<LineRenderer>();
            wire.transform.SetParent(go.transform, false);
            wire.useWorldSpace = false;
            wire.generateLightingData = true;
            wire.sharedMaterial = frame;
            wire.widthMultiplier = 0.004f;
            wire.positionCount = 65;
            for (int i = 0; i < wire.positionCount; ++i)
                wire.SetPosition(i, Cord(i / 32f - 1f) + Vector3.forward * 0.01f);
            DisableFx(wire);

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            const int sides = 16;
            for (int i = -11; i <= 11; ++i)
            {
                var center = Cord(i / 11f);
                float size = 1f + 0.12f * Mathf.Cos(i * 3f);
                Ring(0f, new Color(1f, 0.94f, 0.73f, 1f));
                Ring(0.009f, new Color(1f, 0.75f, 0.36f, 1f));
                Ring(0.014f, new Color(1f, 0.50f, 0.16f, 0.46f));
                Ring(0.032f, new Color(1f, 0.37f, 0.10f, 0.16f));
                Ring(0.084f, new Color(1f, 0.26f, 0.03f, 0f));

                void Ring(float radius, Color color)
                {
                    int start = verts.Count;
                    for (int j = 0; j < sides; ++j)
                    {
                        float a = j * Mathf.PI * 2f / sides;
                        verts.Add(center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius * size));
                        colors.Add(color);
                        if (radius == 0f) continue;
                        int k = start + j, n = start + (j + 1) % sides;
                        indices.Add(k - sides); indices.Add(n); indices.Add(k);
                        indices.Add(k - sides); indices.Add(n - sides); indices.Add(n);
                    }
                }
            }
            garlandMesh = new Mesh { name = "Window lights" };
            garlandMesh.SetVertices(verts);
            garlandMesh.SetColors(colors);
            garlandMesh.SetTriangles(indices, 0);
            go.AddComponent<MeshFilter>().sharedMesh = garlandMesh;
            var r = go.AddComponent<MeshRenderer>();
            garland = new Material(SkyShader()) { name = "Warm glass lights", renderQueue=3024 };
            r.sharedMaterial = garland;
            DisableFx(r);
        }

        void OnDestroy()
        {
            if (source != null) source.Changed -= WeatherChanged;
            rain?.Dispose();
            air?.Dispose();
            harbor?.Dispose();
            Release(matA);Release(matB);Release(skyMesh);Release(fadeMesh);
            Release(garlandMesh);Release(garland);
        }

        internal static void Release(UnityEngine.Object obj)
        {
            if(!obj)return;
#if UNITY_EDITOR
            if(!Application.isPlaying){DestroyImmediate(obj);return;}
#endif
            Destroy(obj);
        }

        Mesh skyMesh,fadeMesh;
        static void SetSky(Material material,Mesh mesh,string name,Texture texture)
        {
            material.mainTexture=texture;
            material.mainTextureScale=name=="night_full_moon"?CloudyNightScale:SkyScale;
            Color c=name=="overcast_night"?new Color(.235f,.31f,.50f):Color.white;
            mesh.colors=new[]{c,c,c,c};
        }
        void ApplyOffset()
        {
            Vector2 Offset(string name)
            {
                if(name=="night_full_moon")return CloudyNightOffset;
                float speed=name=="clear_night"||name=="blue_sky"?0:DriftPerMinute;
                return new Vector2(Mathf.Repeat(BaseOffset.x + driftMinutes*speed,1),BaseOffset.y);
            }
            matA.mainTextureOffset = Offset(currentName);
            if(fading)matB.mainTextureOffset = Offset(fadingName);
        }

        Material MakeQuad(string name, Transform parent, Mesh mesh, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var m = new Material(SkyShader()) { name = "WindowSky_" + name };
            m.mainTextureScale = SkyScale;
            SetLevel(m, 0f);
            r.sharedMaterial = m;
            DisableFx(r);
            return m;
        }

        /// <summary>
        /// WO-064：窗玻璃反光膜——加色、不写深度，不挡窗外天空（替代原先的不透明玻璃 Box）。
        /// tint 走顶点色（Air shader：贴图 × 顶点色 × _Intensity）。
        /// </summary>
        public static void GlassSheen(Transform parent, string name, Vector3 localPos, Vector2 size, Color tint, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh(size, tint);
            var r = go.AddComponent<MeshRenderer>();
            var m = new Material(SkyShader()) { name = "WindowGlass", renderQueue=3019 };
            SetLevel(m, intensity);
            r.sharedMaterial = m;
            DisableFx(r);
        }

        static void DisableFx(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        /// <summary>带顶点色的 quad 网格（Air shader 吃顶点色；法线朝 -z，对着室内镜头）。</summary>
        public static Mesh QuadMesh(Vector2 size, Color color)
        {
            float hx = size.x * 0.5f, hy = size.y * 0.5f;
            var m = new Mesh { name = "wf_quad" };
            m.vertices = new[]
            {
                new Vector3(-hx, -hy, 0f), new Vector3(hx, -hy, 0f),
                new Vector3(-hx, hy, 0f), new Vector3(hx, hy, 0f),
            };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.colors = new[] { color, color, color, color };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void SetLevel(Material m, float v)
        {
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", v);
            else if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(v, v, v, v));
        }

        public static string PickName(float hour,int? weatherCode,float cloud=0)
        {
            hour=Mathf.Repeat(hour,24);
            bool night=hour>=18.5f||hour<5f;
            bool covered=cloud>=.78f||StudyLight.Rain(weatherCode)>0||
                (weatherCode.HasValue&&Array.IndexOf(OtherOvercastCodes,weatherCode.Value)>=0);
            if(covered)return night?"overcast_night":"overcast_grey";
            bool clear=(weatherCode==0||weatherCode==1)&&cloud<.25f;
            if(night)return clear?"clear_night":"night_full_moon";
            if(hour<8||hour>=16)return "sunset_orange";
            return clear?"blue_sky":"day_fair";
        }

        public float HourNow()
        {
            if (PreviewHour.HasValue) return Mathf.Repeat(PreviewHour.Value, 24f);
            var data=source?.Recent;
            if(data!=null)return data.SolarHour(source.Clock());
            var now = DateTime.Now;
            return now.Hour + now.Minute / 60f;
        }

        static Texture2D Load(string name)
        {
            Texture2D tex;
            if (TexCache.TryGetValue(name, out tex) && tex != null) return tex;
            tex = name=="blue_sky"||name=="clear_night"?ClearSky.Create(name=="clear_night"):
                Resources.Load<Texture2D>("Sky/" + (name=="overcast_night"?"overcast_grey":name));
            if (tex != null) TexCache[name] = tex;
            return tex;
        }

        /// <summary>立即换到当前小时/天气对应的图（batchmode 出图用，不走淡化）。</summary>
        public void ApplyNow() => Refresh(true);

        public void Refresh(bool instant)
        {
            if (matA == null || matB == null) return;
            float hour = HourNow();
            if (garland)
            {
                float evening = Mathf.InverseLerp(16f, 19f, hour) + Mathf.InverseLerp(8f, 5f, hour);
                SetLevel(garland, Mathf.Lerp(0.24f, 1.24f, evening));
            }
            var snap=source?.Recent;
            int? code=snap?.WeatherCode;
            // Rain can change without changing the sky texture, especially at night.
            float amount = StudyLight.Rain(code);
            Snow=code switch{71 or 77 or 85=>.45f,73=>.72f,75 or 86=>1f,_=>0};
            Foggy=code==45||code==48;
            if(amount>0)amount=Mathf.Clamp01(amount+.25f*Mathf.Min(snap.Precipitation,1));
            if(Snow>0)Snow=Mathf.Clamp01(Snow+.25f*Mathf.Min(snap.Precipitation,1));
            Wetness=amount;
            Cloud=Mathf.Max(snap?.Cloud??0,code==3||Foggy?1:amount>0||Snow>0?.82f:code==2?.44f:0);
            bool night=hour>=18.5f||hour<5f;
            float crosswind=snap!=null?-Mathf.Sin(snap.Direction*Mathf.Deg2Rad)*Mathf.Clamp01(snap.Wind/32):0;
            wind=snap==null?1:1+Mathf.Min(3,snap.Wind*.045f);
            harbor?.Set(hour,Cloud,Snow,wind,amount,instant||!Application.isPlaying);
            goal=1-Cloud*(night?.34f:.16f)-(Foggy?.13f:0);
            if(instant)brightness=goal;
            if(Application.isPlaying&&snap!=null&&air==null)air=new WindowWeather(transform);
            air?.Set(amount,Snow,Cloud,Foggy,night,crosswind,code>=95,instant);
            if (amount>0 && rain==null)
            {
                var shader=Shader.Find("WhaleFocus/Air");
                if (shader && shader.isSupported) rain=new WindowRain(transform,shader);
            }
            rain?.Set(amount,instant);
            string name = PickName(hour,code,Cloud);
            if (!instant && name == (fading ? fadingName : currentName)) return;
            var tex = Load(name);
            if (tex == null) { Debug.LogWarning("SKY missing Resources/Sky/" + name + ".png"); return; }
            Debug.Log($"SKY -> {name} hour={hour:F2} weather={(code.HasValue ? code.Value.ToString() : "-")} instant={instant}");
            if (instant || !Application.isPlaying)
            {
                SetSky(matA,skyMesh,name,tex);
                SetLevel(matA, brightness); SetLevel(matB, 0f);
                currentName = name;
                fading = false; fade = 1f;
            }
            else
            {
                SetSky(matB,fadeMesh,name,tex);
                fadingName = name;
                fade = 0f; fading = true;
            }
            ApplyOffset();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            harbor?.Tick(dt);
            rain?.Update(dt,ShowDrops);
            air?.Tick(dt);
            if(goal!=brightness){
                brightness=Mathf.MoveTowards(brightness,goal,dt*.55f);
                if(!fading)SetLevel(matA,brightness);
            }

            // Advance only the cloud panoramas that have no embedded moon.
            driftMinutes += dt / 60f*wind;
            ApplyOffset();

            if (fading)
            {
                fade = Mathf.Clamp01(fade + dt / FadeSeconds);
                SetLevel(matA, brightness * (1f - fade));   // 加色混合：两块的强度和近似守恒 = 溶解感
                SetLevel(matB, brightness * fade);
                if (fade >= 1f)
                {
                    fading = false;
                    currentName = fadingName;
                    SetSky(matA,skyMesh,currentName,matB.mainTexture);
                    ApplyOffset();
                    SetLevel(matA, brightness); SetLevel(matB, 0f);
                }
            }

            checkTimer += dt;
            if (checkTimer >= CheckSeconds) { checkTimer -= CheckSeconds; Refresh(false); }
        }
    }
}
