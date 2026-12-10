using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace ParryKnight
{
    // Placeholder sounds synthesized at startup: no audio files, nothing to download.
    [AutoStaticsCleanup]
    public static partial class SynthSfx
    {
        const int Rate = 44100;

        public static AudioClip Build(string name, float seconds, Func<float, float, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                data[i] = sample(t, t / seconds) * Envelope(i, n);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 5 ms fade at both ends so no clip clicks.
        static float Envelope(int i, int n)
        {
            int fade = Rate / 200;
            if (i < fade) return (float)i / fade;
            if (i > n - fade) return (float)(n - i) / fade;
            return 1f;
        }

        static float Sine(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Square(float hz, float t) => Mathf.Sign(Sine(hz, t)) * 0.5f;
        static float Decay(float k, float u) => Mathf.Exp(-k * u);

        static uint noiseState = 22222;
        static float Noise()
        {
            noiseState ^= noiseState << 13; noiseState ^= noiseState >> 17; noiseState ^= noiseState << 5;
            return (noiseState / (float)uint.MaxValue) * 2f - 1f;
        }

        // Pitch sweeps integrate phase so the sweep is smooth.
        static AudioClip Sweep(string name, float seconds, float fromHz, float toHz, float decay, float gain, bool square = false)
        {
            float phase = 0f;
            return Build(name, seconds, (t, u) =>
            {
                float hz = Mathf.Lerp(fromHz, toHz, u);
                phase += 2f * Mathf.PI * hz / Rate;
                float s = square ? Mathf.Sign(Mathf.Sin(phase)) * 0.5f : Mathf.Sin(phase);
                return s * Decay(decay, u) * gain;
            });
        }

        public static AudioClip Swing()
        {
            float lp = 0f;
            return Build("swing", 0.12f, (t, u) =>
            {
                float cutoff = Mathf.Lerp(0.35f, 0.05f, u);
                lp += (Noise() - lp) * cutoff;
                return lp * Decay(4f, u) * 0.9f;
            });
        }

        public static AudioClip Hit()
        {
            float phase = 0f;
            return Build("hit", 0.16f, (t, u) =>
            {
                phase += 2f * Mathf.PI * Mathf.Lerp(170f, 55f, u) / Rate;
                return (Mathf.Sin(phase) * 0.8f + Noise() * 0.25f * Decay(18f, u)) * Decay(5f, u);
            });
        }

        // Inharmonic partials read as metal.
        public static AudioClip Clang(bool perfect)
        {
            float[] partials = perfect
                ? new[] { 1180f, 1653f, 2471f, 3120f, 4210f }
                : new[] { 980f, 1372f, 2051f, 2790f };
            return Build(perfect ? "clang_perfect" : "clang", perfect ? 0.7f : 0.45f, (t, u) =>
            {
                float s = 0f;
                for (int i = 0; i < partials.Length; i++)
                    s += Sine(partials[i], t) * Decay(4f + i * 2.5f, u) / (i + 1.3f);
                return (s + Noise() * 0.3f * Decay(60f, u)) * 0.6f;
            });
        }

        public static AudioClip Hurt() => Sweep("hurt", 0.2f, 240f, 100f, 3f, 0.55f, square: true);
        public static AudioClip Jump() => Sweep("jump", 0.08f, 420f, 680f, 3f, 0.3f);
        public static AudioClip Land()
        {
            float lp = 0f;
            return Build("land", 0.07f, (t, u) => { lp += (Noise() - lp) * 0.08f; return lp * Decay(6f, u) * 0.8f; });
        }

        public static AudioClip Glint() => Build("glint", 0.22f, (t, u) => (Sine(1568f, t) + Sine(2349f, t) * 0.4f) * Decay(7f, u) * 0.35f);

        public static AudioClip Growl()
        {
            return Build("growl", 0.45f, (t, u) =>
            {
                float saw = 2f * ((t * 82f) % 1f) - 1f;
                float trem = 0.6f + 0.4f * Sine(14f, t);
                return saw * trem * Mathf.Sin(Mathf.PI * u) * 0.35f;
            });
        }

        public static AudioClip Boom()
        {
            float lp = 0f, phase = 0f;
            return Build("boom", 0.5f, (t, u) =>
            {
                lp += (Noise() - lp) * 0.03f;
                phase += 2f * Mathf.PI * Mathf.Lerp(90f, 35f, u) / Rate;
                return (lp * 2.5f + Mathf.Sin(phase) * 0.7f) * Decay(4f, u) * 0.7f;
            });
        }

        public static AudioClip Arpeggio(string name, float[] notes, float noteLen, float gain)
        {
            float total = noteLen * notes.Length + 0.35f;
            return Build(name, total, (t, u) =>
            {
                float s = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * noteLen * 0.85f;
                    if (t < start) continue;
                    float lt = t - start;
                    s += (Sine(notes[i], t) * 0.7f + Square(notes[i] * 0.5f, t) * 0.2f) * Mathf.Exp(-lt * 5f);
                }
                return s * gain;
            });
        }

        public static AudioClip Click() { return Build("click", 0.025f, (t, u) => Noise() * Decay(8f, u) * 0.5f); }

        // Looping bed: brown noise "wind on the rampart" + a slow low drone swell.
        public static AudioClip AmbientBed()
        {
            float brown = 0f, lp = 0f;
            const float len = 8f;
            return Build("ambient", len, (t, u) =>
            {
                brown = Mathf.Clamp(brown + Noise() * 0.02f, -1f, 1f);
                lp += (brown - lp) * 0.05f;
                float swell = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * u); // one full cycle per loop: seamless
                float drone = (Sine(55f, t) + Sine(82.5f, t) * 0.5f + Sine(110.25f, t) * 0.2f) * 0.18f * swell;
                return lp * 0.6f + drone;
            });
        }
    }
}
