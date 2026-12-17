using System;
using UnityEngine;

namespace WhaleFocus
{
    public static class TestTimeOfDay
    {
        static int passed;

        static void Check(string name, bool ok)
        {
            if (!ok) throw new Exception("TIME OF DAY FAIL " + name);
            passed++;
            Debug.Log("PASS time " + name);
        }

        static bool Near(float a, float b, float epsilon = 0.0001f) => Mathf.Abs(a - b) <= epsilon;
        static bool IsColor(Color actual, string html) => ColorUtility.ToHtmlStringRGB(actual) == html;
        static float ColorStep(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

        public static void Run()
        {
            passed = 0;
            var morning = TimeOfDay.ForHour(8f);
            var noon = TimeOfDay.ForHour(13f);
            var dusk = TimeOfDay.ForHour(19f);
            var night = TimeOfDay.ForHour(23f);

            Check("08:00 warm-white sun", IsColor(morning.sunColor, "FFF2DC"));
            Check("08:00 morning sun 0.9", Near(morning.sunIntensity, 0.9f));
            Check("08:00 eastern direction", morning.sunEuler.y < noon.sunEuler.y);
            Check("08:00 lamp 20%", Near(morning.lampIntensity, 0.2f));
            Check("08:00 screen weak", morning.screenIntensity <= 0.2f);
            Check("08:00 sky blue ambient", IsColor(morning.ambientSky, "BCD8F0"));

            Check("13:00 warm-white sun", IsColor(noon.sunColor, "FFF2DC"));
            Check("13:00 sun 1.4", Near(noon.sunIntensity, 1.4f));
            Check("13:00 sun within day range", noon.sunIntensity >= 0.9f && noon.sunIntensity <= 1.4f);
            Check("13:00 lamp 20%", Near(noon.lampIntensity, 0.2f));
            Check("13:00 turns west", noon.sunEuler.y > morning.sunEuler.y);

            Check("19:00 orange dusk", IsColor(dusk.sunColor, "FFB27A"));
            Check("19:00 sun 0.4", Near(dusk.sunIntensity, 0.4f));
            Check("19:00 lower sun", dusk.sunEuler.x < noon.sunEuler.x);
            Check("19:00 lamp 60%", Near(dusk.lampIntensity, 0.6f));
            Check("19:00 screen rises", dusk.screenIntensity > noon.screenIntensity);

            Check("23:00 sun off", Near(night.sunIntensity, 0f));
            Check("23:00 city glow blue", IsColor(night.sunColor, "8FB6FF"));
            Check("23:00 lamp main", Near(night.lampIntensity, 1f));
            Check("23:00 screen on", Near(night.screenIntensity, 1f));
            Check("23:00 ambient not black", night.ambientSky.maxColorComponent > 0.2f && night.ambientGround.maxColorComponent > 0.1f);

            Check("19 to 20 hourly sun delta bounded", Mathf.Abs(dusk.sunIntensity - night.sunIntensity) < 0.41f);
            Check("19 to 20 hourly lamp delta bounded", Mathf.Abs(dusk.lampIntensity - night.lampIntensity) < 0.41f);
            var previous = TimeOfDay.ForHour(19f);
            for (int step = 1; step <= 20; step++)
            {
                float hour = 19f + step * 0.05f;
                var current = TimeOfDay.ForHour(hour);
                Check($"19→20 sun continuous {hour:F2}", Mathf.Abs(current.sunIntensity - previous.sunIntensity) <= 0.031f);
                Check($"19→20 lamp continuous {hour:F2}", Mathf.Abs(current.lampIntensity - previous.lampIntensity) <= 0.031f);
                Check($"19→20 screen continuous {hour:F2}", Mathf.Abs(current.screenIntensity - previous.screenIntensity) <= 0.035f);
                Check($"19→20 colors continuous {hour:F2}", ColorStep(current.sunColor, previous.sunColor) <= 0.041f &&
                    ColorStep(current.ambientSky, previous.ambientSky) <= 0.031f &&
                    ColorStep(current.ambientEquator, previous.ambientEquator) <= 0.034f &&
                    ColorStep(current.ambientGround, previous.ambientGround) <= 0.031f);
                Check($"19→20 fog continuous {hour:F2}", Mathf.Abs(current.fogDensity - previous.fogDensity) <= 0.0005f);
                previous = current;
            }
            var beforeBoundary = TimeOfDay.ForHour(19.999f);
            Check("no jump at 20:00", Mathf.Abs(beforeBoundary.sunIntensity - night.sunIntensity) < 0.001f &&
                Mathf.Abs(beforeBoundary.lampIntensity - night.lampIntensity) < 0.001f);
            Check("hour wraps at midnight", Near(TimeOfDay.ForHour(24f).sunIntensity, TimeOfDay.ForHour(0f).sunIntensity));
            Check("negative hour wraps", Near(TimeOfDay.NormalizeHour(-1f), 23f));
            Check("local hour valid", TimeOfDay.CurrentHour >= 0f && TimeOfDay.CurrentHour < 24f);
            Check("refresh every 30 seconds", Near(TimeOfDay.RefreshSeconds, 30f));
            Check("time easing lasts 60 seconds", Near(TimeOfDay.TransitionSeconds, 60f));
            Debug.Log($"TIME OF DAY TEST pass={passed} fail=0");
        }
    }
}
