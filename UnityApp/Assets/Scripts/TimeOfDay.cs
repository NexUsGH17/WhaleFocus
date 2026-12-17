using System;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>Local-time lighting base. MoodLight composes focus/break changes on top.</summary>
    public static class TimeOfDay
    {
        public const float RefreshSeconds = 30f;
        public const float TransitionSeconds = 60f;

        [Serializable]
        public struct Profile
        {
            public Color sunColor;
            public float sunIntensity;
            public Vector3 sunEuler;
            public float lampIntensity;
            public float screenIntensity;
            public Color ambientSky;
            public Color ambientEquator;
            public Color ambientGround;
            public float fogDensity;
        }

        public static float CurrentHour
        {
            get
            {
                var now = DateTime.Now;
                return now.Hour + now.Minute / 60f + now.Second / 3600f + now.Millisecond / 3600000f;
            }
        }

        static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out var color);
            return color;
        }

        static Profile Day(float intensity, Vector3 euler, float fog)
        {
            return new Profile
            {
                sunColor = Hex("#FFF2DC"), sunIntensity = intensity, sunEuler = euler,
                lampIntensity = 0.2f, screenIntensity = 0.16f,
                ambientSky = Hex("#BCD8F0"), ambientEquator = Hex("#A8B6C0"), ambientGround = Hex("#756F68"),
                fogDensity = fog,
            };
        }

        static readonly Profile Morning = Day(0.9f, new Vector3(38f, 105f, 0f), 0.012f);
        static readonly Profile Noon = Day(1.4f, new Vector3(52f, 170f, 0f), 0.010f);
        static readonly Profile LateDay = Day(0.9f, new Vector3(30f, 235f, 0f), 0.014f);
        static readonly Profile Dusk = new Profile
        {
            sunColor = Hex("#FFB27A"), sunIntensity = 0.4f, sunEuler = new Vector3(14f, 255f, 0f),
            lampIntensity = 0.6f, screenIntensity = 0.55f,
            ambientSky = Hex("#8C7890"), ambientEquator = Hex("#9A7466"), ambientGround = Hex("#453638"),
            fogDensity = 0.020f,
        };
        static readonly Profile Night = new Profile
        {
            // Zero sun: this color and WindowCool's 0.12 intensity represent city glow only.
            sunColor = Hex("#8FB6FF"), sunIntensity = 0f, sunEuler = new Vector3(10f, 255f, 0f),
            lampIntensity = 1f, screenIntensity = 1f,
            ambientSky = Hex("#253552"), ambientEquator = Hex("#2B3040"), ambientGround = Hex("#1C1B24"),
            fogDensity = 0.026f,
        };

        static readonly float[] Hours = { 0f, 5f, 8f, 13f, 17f, 19f, 20f, 24f };
        static readonly Profile[] Profiles = { Night, Night, Morning, Noon, LateDay, Dusk, Night, Night };

        public static float NormalizeHour(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return 0f;
            return Mathf.Repeat(hour, 24f);
        }

        /// <summary>Smoothstep between adjacent keys makes both ends of every segment continuous.</summary>
        public static Profile ForHour(float hour)
        {
            hour = NormalizeHour(hour);
            for (int i = 0; i < Hours.Length - 1; i++)
            {
                if (hour > Hours[i + 1]) continue;
                float span = Hours[i + 1] - Hours[i];
                float t = span > 0f ? Mathf.SmoothStep(0f, 1f, (hour - Hours[i]) / span) : 1f;
                return Lerp(Profiles[i], Profiles[i + 1], t);
            }
            return Night;
        }

        public static Profile Lerp(Profile a, Profile b, float t)
        {
            return new Profile
            {
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                sunEuler = new Vector3(
                    Mathf.LerpAngle(a.sunEuler.x, b.sunEuler.x, t),
                    Mathf.LerpAngle(a.sunEuler.y, b.sunEuler.y, t),
                    Mathf.LerpAngle(a.sunEuler.z, b.sunEuler.z, t)),
                lampIntensity = Mathf.Lerp(a.lampIntensity, b.lampIntensity, t),
                screenIntensity = Mathf.Lerp(a.screenIntensity, b.screenIntensity, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
            };
        }

        /// <summary>Absolute values, never multipliers of the currently displayed mood.</summary>
        public static void Apply(Transform room, Profile p)
        {
            if (room == null) return;
            void Set(string name, Color color, float intensity, Vector3? euler = null)
            {
                var transform = room.Find(name);
                var light = transform != null ? transform.GetComponent<Light>() : null;
                if (light == null) return;
                light.color = color;
                light.intensity = intensity;
                if (euler.HasValue) light.transform.rotation = Quaternion.Euler(euler.Value);
            }

            // Key and KeyEnv have complementary culling masks: together they are one sun.
            // Preserve the profile contract while keeping day/dusk highlights below the soft shoulder.
            const float sunlightScale = 0.75f;
            Set("Key", p.sunColor, p.sunIntensity * 0.22f * sunlightScale, p.sunEuler);
            Set("KeyEnv", p.sunColor, p.sunIntensity * sunlightScale, p.sunEuler);
            float daylight = Mathf.Clamp01(p.sunIntensity / 0.9f);
            Set("WindowCool", p.sunColor, Mathf.Lerp(0.12f, 0.08f, daylight), p.sunEuler);

            Set("LampWarm", Hex("#FFB56B"), 0.9f * p.lampIntensity);
            Set("TaskPool", Hex("#FFBD81"), 1.96f * p.lampIntensity);
            Set("FaceFill", Hex("#FFD2B4"), 2.17f * p.lampIntensity);
            Set("RoomWarm", Hex("#FFBD80"), Mathf.Lerp(0.10f, 0.65f, p.lampIntensity));
            Set("ScreenGlow", Hex("#8CBFFF"), 0.7f * p.screenIntensity);
            Set("ScreenSpill", Hex("#99CCFF"), 1.27f * p.screenIntensity);

            float night = 1f - Mathf.Clamp01(p.sunIntensity / 0.4f);
            Set("NightLightGlow", Hex("#9B8CFF"), 0.5f * night);
            Set("WarmNightGlow", Hex("#FFA260"), Mathf.Lerp(0.22f, 1.72f, night));
            Set("AmberBounce", Hex("#FF9E54"), Mathf.Lerp(.42f,1.48f,night));
            Set("DeskReflection", Hex("#FFC79E"), Mathf.Lerp(.52f, 2.44f, night));
            Set("ReadingPool", Hex("#FFB07E"), Mathf.Lerp(1.12f, 3.44f, night));
            Set("Paper bounce", Hex("#FF9952"), Mathf.Lerp(.20f,1.34f,night));
            Set("Sill bounce", Hex("#7696FF"), Mathf.Lerp(.21f,.79f,night));
            var paper = room.Find("Listening corner/Paper lamp");
            if (paper)
                paper.GetComponent<Renderer>().sharedMaterial.SetColor("_EmissionColor",
                    Color.Lerp(new Color(.47f,.34f,.24f),new Color(1.48f,.81f,.38f),night));
            var pool=room.Find("Paper halo");
            if (pool) pool.GetComponent<Renderer>().sharedMaterial.SetFloat("_Intensity",Mathf.Lerp(.1f,1.1f,night));
            var halo = room.Find("ReadingLightHalo");
            if (halo != null)
            {
                var material = halo.GetComponent<Renderer>().sharedMaterial;
                if (material.HasProperty("_Intensity")) material.SetFloat("_Intensity", Mathf.Lerp(0.35f, 1.18f, night));
            }
            Set("CeilingCool", Hex("#AAC8FF"), Mathf.Lerp(0.22f, 0.56f, night));
            Set("FloorBounce", Hex("#FFD9A0"), 0.20f * night);
            Set("NeonPink", Hex("#FF6FAE"), 0.8f * Mathf.Lerp(0.25f, 1f, night));
            Set("RimCool", Hex("#FFB479"), Mathf.Lerp(.46f, 2.45f, night));
            Set("RimPink", Hex("#8CB6FF"), Mathf.Lerp(.84f, 2.6f, night));

            // The emissive city window is also a light source; crossfade it to a blue daytime sky.
            var windowTransform = room.Find("WindowNight");
            var window = windowTransform != null ? windowTransform.GetComponent<Renderer>() : null;
            if (window != null && window.sharedMaterial != null)
            {
                window.sharedMaterial.color = Color.Lerp(Color.black, p.ambientSky, daylight);
                window.sharedMaterial.SetColor("_EmissionColor", Color.white * Mathf.Lerp(1f, 0.12f, daylight));
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.fogDensity = p.fogDensity;

            var grade = room.GetComponentInChildren<CameraGrade>(true);
            if (grade != null) grade.ApplyTimeOfDay(p);
        }
    }
}
