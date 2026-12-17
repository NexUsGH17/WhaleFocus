using System;
using UnityEngine;

namespace WhaleFocus
{
    public static class TestAmbient
    {
        static void Check(string name, bool ok)
        {
            if (!ok) throw new Exception("Ambient: " + name);
            Debug.Log("PASS Ambient " + name);
        }

        public static void Run()
        {
            var go = new GameObject("TestAmbient");
            GameObject canvas = null;
            try
            {
                var ambient = go.AddComponent<AmbientSound>();
                Check("default off", !ambient.IsEnabled);
                ambient.SetEnabled(true);
                Check("enable before ready", ambient.IsEnabled);
                ambient.BeginGeneration();
                Check("background generation finishes", ambient.Generation.Wait(TimeSpan.FromSeconds(30)));
                var result = ambient.Generation.Result;
                ambient.CompleteGeneration();
                var clip = ambient.Clip;
                Check("20s stereo 44.1kHz", clip != null && clip.channels == 2 && clip.frequency == 44100 &&
                    Math.Abs(clip.samples - 20 * clip.frequency) <= clip.frequency * 0.2);
                var samples = new float[clip.samples * clip.channels];
                Check("read clip data", clip.GetData(samples, 0));
                double sum = 0, peak = 0;
                foreach (var x in samples) { sum += (double)x * x; peak = Math.Max(peak, Math.Abs(x)); }
                double rms = Math.Sqrt(sum / samples.Length);
                Check("non-silent RMS", rms >= 0.01 && rms <= 0.3);
                Check("-18 dBFS peak", Math.Abs(peak - Math.Pow(10, -18.0 / 20)) < 0.00001);
                for (int c = 0; c < 2; c++)
                {
                    double head = 0, tail = 0;
                    for (int i = 0; i < 1000; i++)
                    {
                        head += samples[i * 2 + c];
                        tail += samples[(clip.samples - 1000 + i) * 2 + c];
                    }
                    Check("seam mean channel " + c, Math.Abs(head - tail) / 1000 < 0.02);
                }
                ambient.StepFade(0.4f);
                var source = go.GetComponent<AudioSource>();
                Check("half fade", Math.Abs(source.volume - 0.175f) < 0.0001f);
                ambient.StepFade(0.4f);
                Check("full fade", Math.Abs(source.volume - 0.35f) < 0.0001f);
                ambient.SetEnabled(false);
                ambient.StepFade(0.8f);
                Check("disabled and silent", !ambient.IsEnabled && source.volume == 0f);

                // Edit-mode fixture: no app.Init, so user saves are never loaded.
                var app = go.AddComponent<WhaleFocusApp>();
                canvas = new GameObject("AmbientSettings", typeof(RectTransform), typeof(Canvas));
                var panel = SettingsPanel.Create(canvas.transform, null, null, app);
                panel.ambientToggle.isOn = true;
                Check("settings enables audio", ambient.IsEnabled);
                ambient.SetEnabled(false);
                Check("audio synchronizes switch", !panel.ambientToggle.isOn);
                Debug.Log($"AMBIENT TEST RMS={rms:F6} peak={peak:F6} generationMs={result.Milliseconds:F1}");
            }
            finally
            {
                if (canvas != null) UnityEngine.Object.DestroyImmediate(canvas);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
