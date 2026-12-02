// The minigame screens' small physical sounds (competition polish, minigames-b), synthesized like UiSound's blips so
// nothing is recorded or licensed: a soft press, a thing set down in a bag (a low thump under a cloth rustle, heavier
// for heavier things), lifting it out again, a zipper run shut (its teeth clicking faster as the pull speeds up), a
// phone's vibration motor, and a tuning dial's detent. The sample makers are pure (EditMode tests read them); the
// clips are made once and played on the effects bus ('효과음' setting; the master and 청각 장애 mode are the listener's).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.UI.Polish
{
    public static class TactileAudio
    {
        public const int Rate = 44100;

        public const string Press = "press", Drop = "drop", DropHeavy = "dropHeavy", Lift = "lift", Zip = "zip", Buzz = "buzz", Detent = "detent", Settle = "settle", Bell = "bell";

        static readonly Dictionary<string, AudioClip> _clips = new();
        // A few voices, round-robin: an AudioSource's pitch applies to every one-shot still playing on it, so one shared
        // source let a later sound re-pitch an earlier one (the lid's low thump dragged the zipper down mid-run).
        const int Voices = 6;
        static readonly AudioSource[] _voices = new AudioSource[Voices];
        static int _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { _clips.Clear(); Array.Clear(_voices, 0, Voices); _next = 0; }

        /// <summary>Plays a named sound at <paramref name="volume"/> (times the effects bus). Play mode only.</summary>
        public static void Play(string name, float volume = 1f, float pitch = 1f) => Play(Clip(name), volume, pitch);

        /// <summary>Plays a clip on its own voice at <paramref name="volume"/> (times the effects bus). Play mode only.</summary>
        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (!Application.isPlaying || !clip) return;
            var src = Voice();
            src.pitch = pitch;
            src.PlayOneShot(clip, volume * AiOn.Settings.AudioBus.Effects);
        }

        /// <summary>The next voice: an idle one if there is one, else the oldest in the round.</summary>
        static AudioSource Voice()
        {
            for (int n = 0; n < Voices; n++)
            {
                int i = (_next + n) % Voices;
                if (_voices[i] && !_voices[i].isPlaying) { _next = (i + 1) % Voices; return _voices[i]; }
                if (!_voices[i]) { _next = (i + 1) % Voices; return _voices[i] = MakeVoice(i); }
            }
            int k = _next;
            _next = (_next + 1) % Voices;
            _voices[k].Stop(); // all busy: the oldest gives way (its pitch would otherwise bend the new sound's)
            return _voices[k];
        }

        static AudioSource MakeVoice(int i)
        {
            var go = new GameObject("TactileAudio_" + i);
            UnityEngine.Object.DontDestroyOnLoad(go);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 0; src.ignoreListenerPause = true;
            return src;
        }

        /// <summary>
        /// The vibration motor's sound in a given on/off pattern (seconds: on, off, on...), made once per pattern, so the
        /// sound buzzes as many times as the handset shakes (위급 3, 긴급 2, 안전안내 1).
        /// </summary>
        public static AudioClip BuzzClip(float[] pattern)
        {
            if (pattern == null || pattern.Length == 0) return Clip(Buzz);
            string key = Buzz + ":" + string.Join(",", pattern);
            if (_clips.TryGetValue(key, out var c) && c) return c;
            var data = BuzzSamples(pattern);
            c = AudioClip.Create("tactile_" + key, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            _clips[key] = c;
            return c;
        }

        public static AudioClip Clip(string name)
        {
            if (_clips.TryGetValue(name, out var c) && c) return c;
            float[] data = Samples(name);
            if (data == null) return null;
            c = AudioClip.Create("tactile_" + name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            _clips[name] = c;
            return c;
        }

        /// <summary>The samples of a named sound (mono, <see cref="Rate"/> Hz, peak under 1), or null for an unknown name.</summary>
        public static float[] Samples(string name) => name switch
        {
            Press => PressSamples(),
            Drop => DropSamples(0.5f, 11),
            DropHeavy => DropSamples(1f, 23),
            Lift => LiftSamples(),
            Zip => ZipSamples(0.62f),
            Buzz => BuzzSamples(new[] { 0.42f, 0.14f, 0.42f }),
            Detent => DetentSamples(),
            Settle => SettleSamples(),
            Bell => BellSamples(),
            _ => null,
        };

        // ---------------------------------------------------------------- makers

        static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        /// <summary>A fingertip on a key: a 10 ms band of noise with a 2.4 kHz tick.</summary>
        public static float[] PressSamples()
        {
            var d = Buffer(0.05f);
            var r = new System.Random(3);
            float lp = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 180f);
                float n = (float)(r.NextDouble() * 2 - 1);
                lp += (n - lp) * 0.35f;
                d[i] = (lp * 0.5f + Mathf.Sin(t * 2400 * 2 * Mathf.PI) * 0.35f) * env * 0.5f;
            }
            return Normalise(d, 0.45f);
        }

        /// <summary>
        /// Something set down in a bag: a falling low thump (110 -> 55 Hz) under the rustle of nylon, both longer and
        /// lower for a heavier <paramref name="weight"/> (0..1).
        /// </summary>
        public static float[] DropSamples(float weight, int seed)
        {
            weight = Mathf.Clamp01(weight);
            var d = Buffer(0.32f);
            var r = new System.Random(seed);
            double ph = 0;
            float bp1 = 0, bp2 = 0;
            float f0 = Mathf.Lerp(140f, 95f, weight), f1 = Mathf.Lerp(70f, 48f, weight);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(f1, f0, Mathf.Exp(-t * 30f));
                ph += 2 * Math.PI * f / Rate;
                float thump = (float)Math.Sin(ph) * Mathf.Exp(-t * Mathf.Lerp(26f, 15f, weight)) * (t < 0.004f ? t / 0.004f : 1f);
                // cloth: noise through a soft band-pass, a quick crumple
                float n = (float)(r.NextDouble() * 2 - 1);
                bp1 += (n - bp1) * 0.28f; bp2 += (bp1 - bp2) * 0.28f;
                float cloth = (bp1 - bp2) * Mathf.Exp(-t * 34f) * (0.6f + 0.4f * Mathf.Sin(t * 210f));
                d[i] = thump * Mathf.Lerp(0.55f, 0.9f, weight) + cloth * 1.6f;
            }
            return Normalise(d, Mathf.Lerp(0.5f, 0.7f, weight));
        }

        /// <summary>Lifting a thing out: a short rising rustle.</summary>
        public static float[] LiftSamples()
        {
            var d = Buffer(0.16f);
            var r = new System.Random(5);
            float bp1 = 0, bp2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = t / 0.16f;
                float n = (float)(r.NextDouble() * 2 - 1);
                bp1 += (n - bp1) * 0.4f; bp2 += (bp1 - bp2) * 0.4f;
                d[i] = (bp1 - bp2) * Mathf.Sin(k * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(t * 380f));
            }
            return Normalise(d, 0.35f);
        }

        /// <summary>
        /// A zipper pulled shut in <paramref name="seconds"/>: one click per tooth, the teeth coming faster as the pull
        /// speeds up (about 55 -> 140 a second), each click a ringing burst, over a soft fabric hiss.
        /// </summary>
        public static float[] ZipSamples(float seconds)
        {
            var d = Buffer(seconds + 0.06f);
            var r = new System.Random(7);
            float next = 0;
            int click = -1;
            float hp = 0, prev = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, k = Mathf.Clamp01(t / seconds);
                if (t <= seconds && t >= next)
                {
                    click = i;
                    float rate = Mathf.Lerp(55f, 140f, Mathf.Sin(k * Mathf.PI * 0.5f));
                    next = t + 1f / rate * (0.85f + 0.3f * (float)r.NextDouble());
                }
                float s = 0;
                if (click >= 0)
                {
                    float ct = (i - click) / (float)Rate;
                    if (ct < 0.012f) s += Mathf.Sin(ct * 3100f * 2 * Mathf.PI) * Mathf.Exp(-ct * 520f) * 0.9f + (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-ct * 900f) * 0.6f;
                }
                float n = (float)(r.NextDouble() * 2 - 1);
                hp = 0.92f * (hp + n - prev); prev = n; // a high-pass hiss
                float body = t <= seconds ? Mathf.Sin(k * Mathf.PI) : Mathf.Exp(-(t - seconds) * 60f) * 0.2f;
                d[i] = s * (0.5f + 0.5f * k) + hp * 0.12f * body;
            }
            return Normalise(d, 0.6f);
        }

        /// <summary>A phone's vibration motor: ~165 Hz, rounded, in the given on/off pattern (seconds: on, off, on...).</summary>
        public static float[] BuzzSamples(float[] pattern)
        {
            float total = 0;
            foreach (var p in pattern) total += p;
            var d = Buffer(total + 0.05f);
            float at = 0;
            for (int s = 0; s < pattern.Length; s++)
            {
                if (s % 2 == 0)
                {
                    int i0 = Mathf.RoundToInt(at * Rate), n = Mathf.RoundToInt(pattern[s] * Rate);
                    for (int i = 0; i < n && i0 + i < d.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float env = Mathf.Min(1f, t / 0.03f) * Mathf.Min(1f, (pattern[s] - t) / 0.04f);
                        float wob = 1f + 0.06f * Mathf.Sin(t * 2 * Mathf.PI * 9f);
                        float x = Mathf.Sin(t * 165f * wob * 2 * Mathf.PI);
                        // a rounded square (the buzz of a motor against a table) plus its rattle an octave up
                        d[i0 + i] = (float)Math.Tanh(x * 2.4f) * 0.5f * env + Mathf.Sin(t * 330f * 2 * Mathf.PI) * 0.12f * env;
                    }
                }
                at += pattern[s];
            }
            return Normalise(d, 0.5f);
        }

        /// <summary>A tuning dial's detent: a dull 1.2 kHz tock.</summary>
        public static float[] DetentSamples()
        {
            var d = Buffer(0.03f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = Mathf.Sin(t * 1200f * 2 * Mathf.PI) * Mathf.Exp(-t * 260f);
            }
            return Normalise(d, 0.3f);
        }

        /// <summary>A bag set down full: a low soft settle (its contents shift once).</summary>
        public static float[] SettleSamples()
        {
            var a = DropSamples(1f, 31);
            var b = DropSamples(0.6f, 37);
            var d = new float[a.Length + Rate / 12];
            for (int i = 0; i < a.Length; i++) d[i] += a[i];
            for (int i = 0; i < b.Length && i + Rate / 12 < d.Length; i++) d[i + Rate / 12] += b[i] * 0.5f;
            return Normalise(d, 0.6f);
        }

        /// <summary>A soft singing-bowl tone (C5 with its partials, a slow decay): a breath completed, a calm success.</summary>
        public static float[] BellSamples()
        {
            var d = Buffer(1.6f);
            float[] f = { 523.25f, 1046.5f * 1.003f, 1568f * 0.998f, 2637f };
            float[] a = { 1f, 0.35f, 0.18f, 0.06f };
            float[] k = { 2.2f, 3.4f, 4.8f, 7f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, s = 0;
                for (int p = 0; p < f.Length; p++) s += Mathf.Sin(t * f[p] * 2 * Mathf.PI) * a[p] * Mathf.Exp(-t * k[p]);
                d[i] = s * Mathf.Min(1f, t / 0.006f) * (1f + 0.03f * Mathf.Sin(t * 2 * Mathf.PI * 4.5f));
            }
            return Normalise(d, 0.35f);
        }

        /// <summary>Scales to <paramref name="peak"/> (a silent buffer stays silent).</summary>
        public static float[] Normalise(float[] d, float peak)
        {
            float m = 0;
            foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            if (m < 1e-6f) return d;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
            return d;
        }
    }
}
