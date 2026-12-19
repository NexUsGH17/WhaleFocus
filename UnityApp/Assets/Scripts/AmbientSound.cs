using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WhaleFocus
{
    public sealed class AmbientSound : MonoBehaviour
    {
        public const int SampleRate = 44100, Channels = 2, DurationSeconds = 20;
        public const float DefaultVolume = 0.35f, FadeSeconds = 0.8f;
        public bool IsEnabled { get; private set; }
        public AudioClip Clip { get; private set; }
        public Task<GeneratedAudio> Generation { get; private set; }
        public event Action<bool> EnabledChanged;
        AudioSource source;

        public sealed class GeneratedAudio
        {
            public float[] Samples;
            public double Rms, Peak, Milliseconds;
            public Exception Error;
        }

        Transform record;
        float recordSpeed;
        internal bool roomManaged;
        internal bool Audible => IsEnabled && source && source.isPlaying;
        readonly float[] sample=new float[128];
        internal float Peak(){
            if(!Audible)return 0;
            source.GetOutputData(sample,0);
            float v=0;
            foreach(float s in sample)v=Mathf.Max(v,Mathf.Abs(s));
            return Mathf.Clamp01(v*12f);
        }

        void Start()
        {
            // batchmode / 无音频设备时不要建 AudioSource：会在初始化阶段卡死（-wfSmoke 冒烟踩过）
            if (Application.isBatchMode) return;
            if (transform.parent) record=transform.parent.Find("Listening corner/Record");
            BeginGeneration();
        }

        public void BeginGeneration()
        {
            if (Generation != null || Clip != null) return;
            EnsureSource();
            Generation = Task.Run(() =>
            {
                try { return Generate(); }
                catch (Exception e) { return new GeneratedAudio { Error = e }; }
            });
        }

        void EnsureSource()
        {
            if (source != null) return;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
        }

        // Called only on the main thread; never wait for the worker here.
        public void CompleteGeneration()
        {
            if (Generation == null || !Generation.IsCompleted) return;
            var result = Generation.Result;
            Generation = null;
            try
            {
                if (result.Error != null) throw result.Error;
                Clip = AudioClip.Create("Procedural rain + vinyl + pad", SampleRate * DurationSeconds,
                    Channels, SampleRate, false);
                if (!Clip.SetData(result.Samples, 0)) throw new InvalidOperationException("Ambient SetData failed");
                source.clip = Clip;
                Debug.Log($"AMBIENT RMS={result.Rms:F6} peak={result.Peak:F6} generationMs={result.Milliseconds:F1}");
            }
            catch (Exception e) { Debug.LogWarning("[Ambient] Generation failed: " + e); }
        }

        public void SetEnabled(bool value)
        {
            if (IsEnabled == value) return;
            IsEnabled = value;
            EnabledChanged?.Invoke(value);
        }

        void Update()
        {
            CompleteGeneration();
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool typing = selected != null && selected.GetComponentInParent<InputField>() != null;
            if (!WhaleFocus.Ai.ProjectAgent.Open && !typing && Input.GetKeyDown(KeyCode.M)) SetEnabled(!IsEnabled);
            StepFade(Time.unscaledDeltaTime);
            if (record && !roomManaged)
            {
                // 33 1/3 rpm. Spin up and coast to a stop with the audio fade.
                float target = source && source.isPlaying && IsEnabled ? 200f : 0f;
                recordSpeed=Mathf.MoveTowards(recordSpeed,target,200f*Time.unscaledDeltaTime/FadeSeconds);
                if (recordSpeed>0f) record.Rotate(Vector3.up,recordSpeed*Time.unscaledDeltaTime,Space.Self);
            }
        }

        public void StepFade(float deltaTime)
        {
            if (source == null || Clip == null) return;
            if (IsEnabled && !source.isPlaying && Application.isPlaying) source.Play();
            source.volume = Mathf.MoveTowards(source.volume, IsEnabled ? DefaultVolume : 0f,
                DefaultVolume * Mathf.Max(0f, deltaTime) / FadeSeconds);
            if (!IsEnabled && source.volume == 0f && source.isPlaying) source.Stop();
        }

        void OnDestroy()
        {
            if (source != null) source.Stop();
            if (Clip != null)
            {
                if (Application.isPlaying) Destroy(Clip);
                else DestroyImmediate(Clip);
            }
        }

        // Pure managed DSP: no Unity objects or APIs on the worker.
        static GeneratedAudio Generate()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int frames = SampleRate * DurationSeconds, overlap = SampleRate / 2;
            var raw = new float[(frames + overlap) * Channels];
            var random = new System.Random(480);
            double alpha = 1 - Math.Exp(-2 * Math.PI * 2500 / SampleRate);
            double crackDecay = Math.Exp(-1.0 / (SampleRate * 0.003));
            double dropDecay = Math.Exp(-1.0 / (SampleRate * 0.012));
            for (int channel = 0; channel < Channels; channel++)
            {
                double rain = 0, crack = 0, drop = 0, previousCrack = 0;
                for (int i = 0; i < frames + overlap; i++)
                {
                    double time = (double)i / SampleRate;
                    rain += alpha * (random.NextDouble() * 2 - 1 - rain);
                    drop *= dropDecay;
                    if (random.NextDouble() < 0.00015) drop += 0.10 * random.NextDouble();
                    crack *= crackDecay;
                    if (random.NextDouble() < 0.02) crack += (random.NextDouble() * 2 - 1) * 0.018;
                    double vinyl = crack - previousCrack;
                    previousCrack = crack;
                    double pad = 0.018 * (Math.Sin(2 * Math.PI * 55 * time) +
                        Math.Sin(2 * Math.PI * 82.5 * time)) *
                        (0.75 + 0.25 * Math.Sin(2 * Math.PI * time / 10));
                    raw[i * Channels + channel] = (float)(rain * 0.24 + drop + vinyl + pad);
                }
            }

            // Overlap the extra half-second with the beginning. At the wrap the
            // tail continues into raw[frames], then smoothly hands off to the head.
            var samples = new float[frames * Channels];
            Array.Copy(raw, samples, samples.Length);
            for (int i = 0; i < overlap; i++)
            {
                double weight = 0.5 - 0.5 * Math.Cos(Math.PI * i / (overlap - 1));
                for (int c = 0; c < Channels; c++)
                    samples[i * Channels + c] = (float)(raw[(frames + i) * Channels + c] * (1 - weight) +
                        raw[i * Channels + c] * weight);
            }
            double peak = 0, sum = 0;
            foreach (float sample in samples) peak = Math.Max(peak, Math.Abs(sample));
            double gain = Math.Pow(10, -18.0 / 20) / peak;
            peak = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = (float)(samples[i] * gain);
                sum += (double)samples[i] * samples[i];
                peak = Math.Max(peak, Math.Abs(samples[i]));
            }
            clock.Stop();
            return new GeneratedAudio { Samples = samples, Rms = Math.Sqrt(sum / samples.Length),
                Peak = peak, Milliseconds = clock.Elapsed.TotalMilliseconds };
        }
    }
}
