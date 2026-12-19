using System;
using System.Collections;
using UnityEngine;

namespace WhaleFocus
{
    public enum Mood { Idle, Focus, Break }

    [Serializable]
    public struct MoodLightValue
    {
        public float intensity, range, spotAngle;
        public Color color;
        public Vector3 euler;
    }

    [Serializable]
    public struct MoodProfile
    {
        public Mood mood;
        public MoodLightValue[] lights;
        public Color sky, equator, ground;
        public Color windowColor, windowEmission;
        public float ambient, fogDensity, exposure, vignette, sunShaft;
    }

    public class MoodLight : MonoBehaviour
    {
        public const float TransitionSeconds = 1.5f;
        public MoodProfile[] profiles;
        public Mood TargetMood { get; private set; }
        public MoodProfile Target { get; private set; }
        public TimeOfDay.Profile TimeProfile { get; private set; }
        public float CurrentHour { get; private set; }
        public bool presentationOverride;
        Light[] lights;
        Light lamp,windowLight;
        // Use the same interpolated lights as the room, including dusk and weather.
        void BindPortraitLights()
        {
            if(!lamp || !windowLight)return;
            var p=lamp.transform.position;
            var dir=-windowLight.transform.forward;
            Shader.SetGlobalVector("_WFTaskLight",new Vector4(p.x,p.y,p.z,lamp.intensity));
            Shader.SetGlobalVector("_WFWindow",new Vector4(dir.x,dir.y,dir.z,1));
            Shader.SetGlobalColor("_WFSkyTint",windowLight.color);
        }
        Transform room;
        CameraGrade grade;
        Renderer windowNight;
        Renderer sunShaftRenderer;
        Coroutine transition;
        float timeCheckTimer;
        WindowSky sky;
        float RoomHour=>sky?sky.HourNow():TimeOfDay.CurrentHour;
        void WeatherChanged(){
            if(lights!=null&&!presentationOverride)SetTimeOfDay(RoomHour,false,1.6f);
        }
        void OnDestroy(){
            if(sky&&sky.weather!=null)sky.weather.Changed-=WeatherChanged;
        }
        TimeOfDay.Profile Exterior(float hour){
            var p=TimeOfDay.ForHour(hour);
            if(!sky)return p;
            float cover=sky.Cloud;
            p.sunIntensity*=1-.52f*cover;
            p.sunColor=Color.Lerp(p.sunColor,new Color(.75f,.83f,.96f),cover*.55f);
            p.lampIntensity=Mathf.Lerp(p.lampIntensity,1,cover*.22f);
            p.ambientSky*=1-.16f*cover;
            return p;
        }

        public static Mood FromPhase(Phase phase)
        {
            switch (phase)
            {
                case Phase.Focus: return Mood.Focus;
                case Phase.ShortBreak:
                case Phase.LongBreak: return Mood.Break;
                default: return Mood.Idle;
            }
        }

        // Capture the time-of-day Idle look once; mood changes never compound multipliers.
        public void Initialize(Transform roomRoot, CameraGrade cameraGrade)
        {
            if (lights != null) return;
            room = roomRoot;
            grade = cameraGrade;
            var window = room.Find("WindowNight");
            windowNight = window != null ? window.GetComponent<Renderer>() : null;
            var shaft = room.Find("WindowSunShaft");
            sunShaftRenderer = shaft != null ? shaft.GetComponent<Renderer>() : null;
            var top = new GameObject("MoodWarmTop").AddComponent<Light>();
            top.transform.SetParent(room, false);
            top.transform.localPosition = new Vector3(-0.9f, 2.6f, 1.2f);
            top.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            top.type = LightType.Spot;
            top.color = new Color(1f, 178f / 255f, 122f / 255f);
            top.range = 4f;
            top.spotAngle = 110f;
            top.intensity = 0f;
            top.renderMode = LightRenderMode.ForcePixel;

            sky=room.GetComponentInChildren<WindowSky>(true);
            if(sky&&sky.weather!=null)sky.weather.Changed+=WeatherChanged;
            CurrentHour = RoomHour;
            TimeProfile = Exterior(CurrentHour);
            TimeOfDay.Apply(room, TimeProfile);
            lights = room.GetComponentsInChildren<Light>(true);
            lamp=Array.Find(lights,l=>l.name=="LampWarm");
            windowLight=Array.Find(lights,l=>l.name=="WindowCool");
            BindPortraitLights();
            var idle = Capture();
            idle.mood = Mood.Idle;
            profiles = new[] { idle, MakeProfile(idle, Mood.Focus), MakeProfile(idle, Mood.Break) };
            TargetMood = Mood.Idle;
            Target = idle;
            timeCheckTimer = 0f;
        }

        void Update()
        {
            if (lights == null || presentationOverride) return;
            timeCheckTimer += Time.unscaledDeltaTime;
            if (timeCheckTimer < TimeOfDay.RefreshSeconds) return;
            timeCheckTimer %= TimeOfDay.RefreshSeconds;
            SetTimeOfDay(RoomHour);
        }

        MoodProfile MakeProfile(MoodProfile idle, Mood mood)
        {
            var p = idle;
            p.mood = mood;
            p.lights = (MoodLightValue[])idle.lights.Clone();
            bool focus = mood == Mood.Focus;
            float ambient = focus ? 0.55f : 1f;
            p.sky *= ambient;
            p.equator *= ambient;
            p.ground *= ambient;
            p.ambient *= ambient;
            p.fogDensity *= focus ? 1.2f : 1f;
            p.vignette *= focus ? 1f : 0.85f;
            for (int i = 0; i < lights.Length; i++)
            {
                var v = p.lights[i];
                switch (lights[i].name)
                {
                    case "LampWarm":
                    case "TaskPool":
                        v.intensity *= focus ? 1.15f : 1.25f;
                        if (focus) v.spotAngle = 45f;
                        break;
                    case "ScreenGlow":
                    case "ScreenSpill": v.intensity *= focus ? 1.16f : 0.54f; break;
                    case "RimCool": if (focus) v.intensity *= .46f; break;
                    case "WindowCool":
                    case "RoomWarm":
                    case "CeilingCool":
                    case "FloorBounce": v.intensity *= ambient; break;
                    case "MoodWarmTop": v.intensity = focus ? 0f : 0.45f; break;
                }
                p.lights[i] = v;
            }
            return p;
        }

        public MoodProfile TargetOf(Mood mood)
        {
            if (profiles != null)
                foreach (var p in profiles) if (p.mood == mood) return p;
            throw new ArgumentOutOfRangeException(nameof(mood), "Mood profile is not initialized.");
        }

        public void Apply(Mood mood, bool instant = false)
        {
            Target = TargetOf(mood);
            TargetMood = mood;
            if (transition != null) StopCoroutine(transition);
            transition = null;
            if (presentationOverride) return;
            var from = Capture();
            if (instant || !Application.isPlaying || !isActiveAndEnabled)
                Blend(from, Target, 1f);
            else
                transition = StartCoroutine(Transition(from, Target, TransitionSeconds));
        }

        /// <summary>Rebuild the Idle base, then ease the currently selected mood to it over 60 seconds.</summary>
        public void SetTimeOfDay(float hour, bool instant = false, float seconds=TimeOfDay.TransitionSeconds)
        {
            if (lights == null) throw new InvalidOperationException("MoodLight is not initialized.");
            if (presentationOverride) return;
            var from = Capture();
            if (transition != null) StopCoroutine(transition);
            transition = null;

            // Reset the old mood before capturing the new base, including ambient intensity and grade.
            Blend(from, TargetOf(Mood.Idle), 1f);
            CurrentHour = TimeOfDay.NormalizeHour(hour);
            TimeProfile = Exterior(CurrentHour);
            TimeOfDay.Apply(room, TimeProfile);
            var idle = Capture();
            idle.mood = Mood.Idle;
            profiles = new[] { idle, MakeProfile(idle, Mood.Focus), MakeProfile(idle, Mood.Break) };
            Target = TargetOf(TargetMood);

            if (instant || !Application.isPlaying || !isActiveAndEnabled)
                Blend(from, Target, 1f);
            else
            {
                Blend(from, Target, 0f);
                transition = StartCoroutine(Transition(from, Target, seconds));
            }
        }

        IEnumerator Transition(MoodProfile from, MoodProfile to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                Blend(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            Blend(from, to, 1f);
            transition = null;
        }

        void OnDisable()
        {
            if (transition == null) return;
            StopCoroutine(transition);
            transition = null;
            Blend(Capture(), Target, 1f);
        }

        MoodProfile Capture()
        {
            var p = new MoodProfile
            {
                lights = new MoodLightValue[lights.Length],
                sky = RenderSettings.ambientSkyColor,
                equator = RenderSettings.ambientEquatorColor,
                ground = RenderSettings.ambientGroundColor,
                windowColor = windowNight != null && windowNight.sharedMaterial != null ? windowNight.sharedMaterial.color : Color.black,
                windowEmission = windowNight != null && windowNight.sharedMaterial != null ? windowNight.sharedMaterial.GetColor("_EmissionColor") : Color.black,
                ambient = RenderSettings.ambientIntensity,
                fogDensity = RenderSettings.fogDensity,
                exposure = grade != null ? grade.exposure : 1f,
                vignette = grade != null ? grade.vignette : 0f,
                sunShaft = sunShaftRenderer != null && sunShaftRenderer.sharedMaterial != null &&
                    sunShaftRenderer.sharedMaterial.HasProperty("_Intensity") ?
                    sunShaftRenderer.sharedMaterial.GetFloat("_Intensity") : 0f,
            };
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null)
                    p.lights[i] = new MoodLightValue { intensity = lights[i].intensity,
                        range = lights[i].range, spotAngle = lights[i].spotAngle, color = lights[i].color,
                        euler = lights[i].transform.eulerAngles };
            return p;
        }

        static Vector3 LerpEuler(Vector3 a, Vector3 b, float t)
        {
            return new Vector3(Mathf.LerpAngle(a.x, b.x, t), Mathf.LerpAngle(a.y, b.y, t), Mathf.LerpAngle(a.z, b.z, t));
        }

        void Blend(MoodProfile from, MoodProfile to, float t)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                var a = from.lights[i];
                var b = to.lights[i];
                lights[i].intensity = Mathf.Lerp(a.intensity, b.intensity, t);
                lights[i].range = Mathf.Lerp(a.range, b.range, t);
                lights[i].spotAngle = Mathf.Lerp(a.spotAngle, b.spotAngle, t);
                lights[i].color = Color.Lerp(a.color, b.color, t);
                lights[i].transform.rotation = Quaternion.Euler(LerpEuler(a.euler, b.euler, t));
            }
            BindPortraitLights();
            RenderSettings.ambientSkyColor = Color.Lerp(from.sky, to.sky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(from.equator, to.equator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(from.ground, to.ground, t);
            RenderSettings.ambientIntensity = Mathf.Lerp(from.ambient, to.ambient, t);
            RenderSettings.fogDensity = Mathf.Lerp(from.fogDensity, to.fogDensity, t);
            if (windowNight != null && windowNight.sharedMaterial != null)
            {
                windowNight.sharedMaterial.color = Color.Lerp(from.windowColor, to.windowColor, t);
                windowNight.sharedMaterial.SetColor("_EmissionColor", Color.Lerp(from.windowEmission, to.windowEmission, t));
            }
            if (sunShaftRenderer != null && sunShaftRenderer.sharedMaterial != null &&
                sunShaftRenderer.sharedMaterial.HasProperty("_Intensity"))
                sunShaftRenderer.sharedMaterial.SetFloat("_Intensity", Mathf.Lerp(from.sunShaft, to.sunShaft, t));
            if (grade == null) return;
            grade.exposure = Mathf.Lerp(from.exposure, to.exposure, t);
            grade.vignette = Mathf.Lerp(from.vignette, to.vignette, t);
            grade.Apply();
        }
    }
}
