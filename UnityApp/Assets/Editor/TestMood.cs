using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WhaleFocus
{
    public static class TestMood
    {
        static int passed;
        static void Check(string name, bool ok)
        {
            if (!ok) throw new Exception("MOOD FAIL " + name);
            passed++;
            Debug.Log("PASS mood " + name);
        }

        static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.0001f;

        public static void Run()
        {
            passed = 0;
            string dir = Path.Combine(Path.GetTempPath(), "wf_mood_" + Guid.NewGuid().ToString("N"));
            SceneFactory.Built b = null;
            var sky = RenderSettings.ambientSkyColor;
            var equator = RenderSettings.ambientEquatorColor;
            var ground = RenderSettings.ambientGroundColor;
            var ambient = RenderSettings.ambientIntensity;
            var fog = RenderSettings.fogDensity;
            var fogEnabled = RenderSettings.fog;
            var fogMode = RenderSettings.fogMode;
            var fogColor = RenderSettings.fogColor;
            var ambientMode = RenderSettings.ambientMode;
            try
            {
                var store = new PomodoroStore(dir);
                store.Load();
                store.Data.phase = (int)Phase.LongBreak;
                store.Data.remaining = 120;
                store.Save();
                b = SceneFactory.Build(new SceneFactory.Config
                    { buildRoom = false, buildHud = false, store = store });
                // The invisible shadow aperture exists even in the light-only fixture.
                var frame = b.root.transform;
                var top = frame.Find("SunWallTop").GetComponent<Renderer>().bounds;
                var bottom = frame.Find("SunWallBottom").GetComponent<Renderer>().bounds;
                var left = frame.Find("SunWallLeft").GetComponent<Renderer>().bounds;
                var right = frame.Find("SunWallRight").GetComponent<Renderer>().bounds;
                Check("window shadow casters aligned", Near(top.center.z, SceneFactory.WindowWallZ) &&
                    Near(bottom.center.z, top.center.z) && Near(left.center.z, top.center.z) && Near(right.center.z, top.center.z));
                Check("window shadow opening matches glass", Near(right.min.x - left.max.x, SceneFactory.WinW) &&
                    Near(top.min.y - bottom.max.y, SceneFactory.WinH));
                var eye = SceneFactory.IdleCamPos;
                float z = top.center.z - 0.07f; // nearest trim
                float scale = (top.center.z + SceneFactory.SkyDepth - eye.z) / (z - eye.z);
                var center = new Vector2(SceneFactory.WinX, SceneFactory.WinY);
                foreach (float x in new[] { left.max.x, right.min.x })
                    foreach (float y in new[] { bottom.max.y, top.min.y })
                    {
                        var ray = new Vector2(x - eye.x, y - eye.y);
                        var hit = new Vector2(eye.x, eye.y) + ray * scale - center;
                        Check($"window sky covers corner {x:F2},{y:F2}", Mathf.Abs(hit.x) < SceneFactory.SkySize.x / 2f &&
                            Mathf.Abs(hit.y) < SceneFactory.SkySize.y / 2f);
                    }

                var framing = b.camera.GetComponent<RoomFraming>();
                if (framing != null)
                {
                    // Probe the rightmost hair sweep in room space, independently
                    // of the current Game View aspect and the character prefab.
                    var hair = new Vector3(-0.80f, 0.84f, 1.125f);
                    float original = b.camera.aspect;
                    foreach (float ratio in new[] { 16f / 9f, 16f / 10f, 4f / 3f, 16f / 9f })
                    {
                        b.camera.aspect = ratio;
                        framing.Fit(b.camera);
                        float panel = 1f - (HudView.Edge + HudView.ColW) / (900f * ratio);
                        var lightPoint = b.camera.WorldToViewportPoint(SceneFactory.LampHeadPos);
                        var page = b.camera.WorldToViewportPoint(SceneFactory.NotebookPos);
                        var glass = b.camera.WorldToViewportPoint(new Vector3(center.x, center.y, z));
                        Check($"reading corner remains in frame at {ratio:F2}",
                            lightPoint.x > 0f && lightPoint.y < 1f && page.y > 0f && lightPoint.x < page.x &&
                            page.x < glass.x && glass.x < panel);
                        var sample = b.camera.WorldToViewportPoint(hair);
                        Check($"camera keeps hair clear at {ratio:F2}", sample.z > 0f && sample.x < panel - 0.018f);
                    }
                    Check("resizing returns to original FOV", Near(b.camera.fieldOfView, SceneFactory.IdleFov));
                    b.camera.aspect = original;
                    framing.Fit(b.camera);
                }

                var mood = b.app.moodLight;
                Check("restored phase initializes Break", mood.TargetMood == Mood.Break);
                foreach (Mood m in Enum.GetValues(typeof(Mood)))
                {
                    var p = mood.TargetOf(m);
                    Check(m + " profile exists", p.mood == m && p.lights != null && p.lights.Length > 0);
                    mood.Apply(m, true);
                    Check(m + " target recorded", mood.TargetMood == m && mood.Target.mood == m &&
                        Near(mood.Target.fogDensity, p.fogDensity));
                    Check(m + " fog applied", Near(RenderSettings.fogDensity, p.fogDensity));
                }
                Check("Focus mapping", MoodLight.FromPhase(Phase.Focus) == Mood.Focus);
                Check("ShortBreak mapping", MoodLight.FromPhase(Phase.ShortBreak) == Mood.Break);
                Check("LongBreak mapping", MoodLight.FromPhase(Phase.LongBreak) == Mood.Break);
                Check("Idle mapping", MoodLight.FromPhase(Phase.Idle) == Mood.Idle);
                Check("unknown mapping", MoodLight.FromPhase((Phase)99) == Mood.Idle);
                var idle = mood.TargetOf(Mood.Idle);
                var focus = mood.TargetOf(Mood.Focus);
                Check("Focus ambient 55%", Near(focus.sky.r, idle.sky.r * 0.55f));
                mood.Apply(Mood.Idle, true);
                var lamp = b.root.transform.Find("LampWarm").GetComponent<Light>();
                float baseline = lamp.intensity;
                mood.Apply(Mood.Focus, true);
                Check("Focus lamp +15%, 45 degrees", Near(lamp.intensity, baseline * 1.15f) && Near(lamp.spotAngle, 45f));
                Check("Focus keeps lamp rim", b.root.transform.Find("RimCool").GetComponent<Light>().intensity > 0f);
                Check("Focus fog +20%", Near(RenderSettings.fogDensity, idle.fogDensity * 1.2f));
                mood.Apply(Mood.Break, true);
                Check("Break lamp +25%", Near(lamp.intensity, baseline * 1.25f));
                Check("Break vignette -15%", Near(b.camera.GetComponent<CameraGrade>().vignette, idle.vignette * 0.85f));
                mood.Apply(Mood.Idle, true);
                Check("Idle restored without drift", Near(lamp.intensity, baseline) && Near(lamp.spotAngle, 80f));
                b.app.Core.StartFocus();
                Check("phase event Focus", mood.TargetMood == Mood.Focus);
                b.app.Core.Skip();
                Check("phase event ShortBreak", mood.TargetMood == Mood.Break);
                // Both phases share presentation Mode.Idle: lighting must still receive the event.
                mood.Apply(Mood.Idle, true);
                b.app.Core.Restore(Phase.LongBreak, 90);
                Check("same presentation mode still updates mood", mood.TargetMood == Mood.Break);
                Check("transition duration", Near(MoodLight.TransitionSeconds, 1.5f));
                Debug.Log($"MOOD TEST pass={passed} fail=0");
            }
            finally
            {
                if (b != null) UnityEngine.Object.DestroyImmediate(b.root);
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.ambientIntensity = ambient;
                RenderSettings.fogDensity = fog;
                RenderSettings.fog = fogEnabled;
                RenderSettings.fogMode = fogMode;
                RenderSettings.fogColor = fogColor;
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        // Keep framing, pose and HUD identical so the images compare lighting alone.
        public static void Shot()
        {
            var prefab = Layout.EnsurePrefab();
            if (prefab == null) throw new Exception("Mood render requires character prefab");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string dir = Path.Combine(Path.GetTempPath(), "wf_mood_shot_" + Guid.NewGuid().ToString("N"));
            try
            {
                var cfg = new SceneFactory.Config { characterPrefab = prefab, width = 1600, height = 900,
                    store = new PomodoroStore(dir) };
                var b = SceneFactory.Build(cfg);
                Layout.SetYaw(b, cfg.idleYaw);
                Layout.ApplySeated(b);
                b.hud.Refresh(true);
                Canvas.ForceUpdateCanvases();
                foreach (Mood m in Enum.GetValues(typeof(Mood)))
                {
                    b.app.moodLight.Apply(m, true);
                    ShotUtil.Render(b.camera, 1600, 900,
                        Path.Combine(Layout.PreviewDir, "L_" + m.ToString().ToLowerInvariant() + ".png"));
                }
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
