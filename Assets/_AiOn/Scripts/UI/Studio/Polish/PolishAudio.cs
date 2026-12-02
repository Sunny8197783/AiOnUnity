// The minigames' own sounds (competition polish, minigames-a), made from numbers like Story/ProceduralAudio (no
// recordings, nothing to license): the chest giving under a press, a counting voice's syllable on the beat, the AED's
// prompt chime / analysis hum / charging whine / ready alarm / shock, the knock of a fingernail on a gauge's glass, a
// kick against gypsum board and its break, and a quiet resolve when the paramedics take over. Each sample function is
// public and pure (tests hold peaks and lengths); the clips are built once and cached.
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.UI.Studio.Polish
{
    public static class PolishAudio
    {
        public const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> Cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var c in Cache.Values) if (c) Object.Destroy(c);
            Cache.Clear();
        }

        static AudioClip Clip(string key, System.Func<float[]> make, bool loop = false)
        {
            if (Cache.TryGetValue(key, out var c) && c) return c;
            var s = make();
            c = AudioClip.Create("AiOnPolish_" + key, s.Length, 1, Rate, false);
            c.SetData(s, 0);
            c.hideFlags = HideFlags.DontSave;
            Cache[key] = c;
            return c;
        }

        // ------------------------------------------------------------------ clips

        /// <summary>The chest giving under the heel of the hand: a dull low thump with a brush of cloth.</summary>
        public static AudioClip Press() => Clip("press", PressSamples);
        /// <summary>A counting voice's syllable on the beat (accent: the first of ten, a little higher and fuller).</summary>
        public static AudioClip Count(bool accent) => Clip(accent ? "count1" : "count0", () => CountSamples(accent));
        /// <summary>The AED: "prompt" (the chime before it speaks), "power", "analyze" (a hum, loops), "charge", "ready" (alarm, loops), "shock".</summary>
        public static AudioClip Aed(string kind) => Clip("aed_" + kind, () => AedSamples(kind));
        /// <summary>A fingernail knock on a gauge's glass.</summary>
        public static AudioClip GlassTap() => Clip("glass", GlassTapSamples);
        /// <summary>A kick against the gypsum partition (break: the board giving way).</summary>
        public static AudioClip Kick(bool breaks) => Clip(breaks ? "break" : "kick", () => KickSamples(breaks));
        /// <summary>A quiet two-note resolve (the paramedics have him now).</summary>
        public static AudioClip Resolve() => Clip("resolve", ResolveSamples);

        // ------------------------------------------------------------------ samples

        public static float[] PressSamples()
        {
            var s = new float[(int)(0.16f * Rate)];
            var rng = new System.Random(11);
            var lp = new Biquad(Biquad.Kind.LowPass, 900f, 0.7f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float body = Mathf.Sin(2 * Mathf.PI * (78f - 30f * t / 0.16f) * t) * Mathf.Exp(-t * 34f);
                float cloth = lp.Run((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-t * 55f) * 0.5f;
                s[i] = (body * 0.8f + cloth) * Attack(t, 0.004f);
            }
            return Normalize(s, 0.75f);
        }

        /// <summary>
        /// A short sung "하" (an open "a" vowel through three formant filters over a glottal pulse train, falling a little
        /// in pitch, with a breathy onset): not words, a coach's count on the beat.
        /// </summary>
        public static float[] CountSamples(bool accent)
        {
            float len = accent ? 0.2f : 0.15f;
            var s = new float[(int)(len * Rate)];
            var f1 = new Biquad(Biquad.Kind.BandPass, 760f, 6f);
            var f2 = new Biquad(Biquad.Kind.BandPass, 1250f, 8f);
            var f3 = new Biquad(Biquad.Kind.BandPass, 2600f, 10f);
            var rng = new System.Random(5);
            float phase = 0;
            float f0a = accent ? 170f : 145f, f0b = accent ? 135f : 122f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, k = t / len;
                float f0 = Mathf.Lerp(f0a, f0b, k);
                phase += f0 / Rate;
                if (phase >= 1f) phase -= 1f;
                // a glottal pulse: a fast rise and a softer fall (Rosenberg-like), its spectrum rich enough for the formants
                float g = phase < 0.4f ? 0.5f * (1 - Mathf.Cos(Mathf.PI * phase / 0.4f)) : phase < 0.56f ? Mathf.Cos(Mathf.PI * (phase - 0.4f) / 0.32f) : 0f;
                float breath = (float)(rng.NextDouble() * 2 - 1) * (t < 0.03f ? 0.6f : 0.08f); // the "h" at the start
                float src = g * (t < 0.025f ? t / 0.025f : 1f) + breath;
                float v = f1.Run(src) * 1.0f + f2.Run(src) * 0.55f + f3.Run(src) * 0.22f;
                float env = Attack(t, 0.012f) * (k < 0.55f ? 1f : Mathf.Clamp01(1f - (k - 0.55f) / 0.45f));
                s[i] = v * env;
            }
            return Normalize(s, accent ? 0.7f : 0.55f);
        }

        public static float[] AedSamples(string kind)
        {
            switch (kind)
            {
                case "prompt": // the two-note chime a unit gives before each spoken step
                {
                    var s = new float[(int)(0.42f * Rate)];
                    Tone(s, 988f, 0f, 0.16f, 0.35f, true);
                    Tone(s, 1319f, 0.17f, 0.22f, 0.35f, true);
                    return Normalize(s, 0.6f);
                }
                case "power": // rising three-note start-up
                {
                    var s = new float[(int)(0.7f * Rate)];
                    Tone(s, 659f, 0f, 0.14f, 0.3f, true);
                    Tone(s, 831f, 0.15f, 0.14f, 0.3f, true);
                    Tone(s, 988f, 0.3f, 0.32f, 0.32f, true);
                    return Normalize(s, 0.6f);
                }
                case "analyze": // a low steady hum with a slow pulse (loops while it analyses: hands off)
                {
                    var s = new float[Rate]; // one second, whole cycles of 110 Hz and of the 2 Hz pulse: seamless
                    for (int i = 0; i < s.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float pulse = 0.6f + 0.4f * Mathf.Cos(2 * Mathf.PI * 2f * t);
                        s[i] = (Mathf.Sin(2 * Mathf.PI * 110f * t) * 0.7f + Mathf.Sin(2 * Mathf.PI * 220f * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 330f * t) * 0.08f) * pulse * 0.3f;
                    }
                    return s;
                }
                case "charge": // the capacitor's rising whine, about three seconds
                {
                    float len = 2.6f;
                    var s = new float[(int)(len * Rate)];
                    float ph = 0;
                    for (int i = 0; i < s.Length; i++)
                    {
                        float t = i / (float)Rate, k = t / len;
                        float f = 380f + 2600f * k * k;
                        ph += f / Rate;
                        float w = Mathf.Sin(2 * Mathf.PI * ph) + 0.18f * Mathf.Sin(4 * Mathf.PI * ph);
                        s[i] = w * 0.22f * Attack(t, 0.05f) * (0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * 9f * t)) * (k > 0.97f ? (1 - k) / 0.03f : 1f);
                    }
                    return s;
                }
                case "ready": // the "press the shock button" alarm: two tones alternating, four times a second (loops)
                {
                    var s = new float[Rate / 2];
                    Tone(s, 1046f, 0f, 0.11f, 0.32f, false);
                    Tone(s, 1397f, 0.125f, 0.11f, 0.32f, false);
                    Tone(s, 1046f, 0.25f, 0.11f, 0.32f, false);
                    Tone(s, 1397f, 0.375f, 0.11f, 0.32f, false);
                    return s;
                }
                case "shock": // the discharge: a deep clunk and a click, then quiet
                {
                    var s = new float[(int)(0.6f * Rate)];
                    var rng = new System.Random(3);
                    var lp = new Biquad(Biquad.Kind.LowPass, 2400f, 0.8f);
                    for (int i = 0; i < s.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float thump = Mathf.Sin(2 * Mathf.PI * (62f - 20f * t) * t) * Mathf.Exp(-t * 9f);
                        float click = lp.Run((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-t * 140f);
                        s[i] = (thump * 0.9f + click * 0.8f) * Attack(t, 0.002f);
                    }
                    return Normalize(s, 0.85f);
                }
                default: return new float[1];
            }
        }

        public static float[] GlassTapSamples()
        {
            var s = new float[(int)(0.28f * Rate)];
            var rng = new System.Random(7);
            var hp = new Biquad(Biquad.Kind.HighPass, 2500f, 0.7f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float tick = hp.Run((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-t * 600f);
                float ring = (Mathf.Sin(2 * Mathf.PI * 3150f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 4870f * t) * 0.3f) * Mathf.Exp(-t * 26f);
                float case_ = Mathf.Sin(2 * Mathf.PI * 820f * t) * Mathf.Exp(-t * 60f) * 0.5f; // the metal case under it
                s[i] = (tick * 0.9f + ring * 0.35f + case_) * Attack(t, 0.0008f);
            }
            return Normalize(s, 0.7f);
        }

        public static float[] KickSamples(bool breaks)
        {
            float len = breaks ? 0.9f : 0.32f;
            var s = new float[(int)(len * Rate)];
            var rng = new System.Random(breaks ? 19 : 17);
            var bp = new Biquad(Biquad.Kind.BandPass, 700f, 0.9f);
            var lp = new Biquad(Biquad.Kind.LowPass, 3500f, 0.7f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float thud = Mathf.Sin(2 * Mathf.PI * (95f - 40f * t) * t) * Mathf.Exp(-t * 22f);
                float board = bp.Run((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-t * (breaks ? 7f : 30f));
                float crackle = 0;
                if (breaks && rng.NextDouble() < 0.012 * Mathf.Exp(-t * 3f)) crackle = (float)(rng.NextDouble() * 2 - 1); // bits falling
                s[i] = (thud * 0.9f + board * (breaks ? 1.4f : 0.7f) + lp.Run(crackle) * 0.8f) * Attack(t, 0.003f);
            }
            return Normalize(s, breaks ? 0.85f : 0.7f);
        }

        public static float[] ResolveSamples()
        {
            var s = new float[(int)(1.8f * Rate)];
            Tone(s, 440f, 0f, 1.5f, 0.16f, true);
            Tone(s, 554.4f, 0.0f, 1.5f, 0.1f, true);
            Tone(s, 659.3f, 0.35f, 1.4f, 0.14f, true);
            return Normalize(s, 0.45f);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A soft tone (sine plus a little second harmonic) at <paramref name="at"/> s for <paramref name="len"/> s; bell = a struck decay, else a held beep.</summary>
        static void Tone(float[] s, float f, float at, float len, float amp, bool bell)
        {
            int a = (int)(at * Rate), n = (int)(len * Rate);
            for (int i = 0; i < n && a + i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env = bell ? Attack(t, 0.006f) * Mathf.Exp(-t * 3.2f / len) : Attack(t, 0.006f) * Mathf.Clamp01((len - t) / 0.015f);
                s[a + i] += (Mathf.Sin(2 * Mathf.PI * f * t) + 0.2f * Mathf.Sin(4 * Mathf.PI * f * t)) * amp * env;
            }
        }

        static float Attack(float t, float a) => t >= a ? 1f : t / a;

        static float[] Normalize(float[] s, float peak)
        {
            float m = 0;
            foreach (var v in s) m = Mathf.Max(m, Mathf.Abs(v));
            if (m > 1e-6f) { float k = peak / m; for (int i = 0; i < s.Length; i++) s[i] *= k; }
            return s;
        }

        /// <summary>The RBJ cookbook biquad (low, high and band pass).</summary>
        public sealed class Biquad
        {
            public enum Kind { LowPass, HighPass, BandPass }
            readonly float _b0, _b1, _b2, _a1, _a2;
            float _x1, _x2, _y1, _y2;

            public Biquad(Kind kind, float f, float q)
            {
                float w = 2 * Mathf.PI * Mathf.Clamp(f, 10, Rate * 0.45f) / Rate, cs = Mathf.Cos(w), al = Mathf.Sin(w) / (2 * Mathf.Max(0.05f, q));
                float b0, b1, b2;
                switch (kind)
                {
                    case Kind.LowPass: b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = b0; break;
                    case Kind.HighPass: b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = b0; break;
                    default: b0 = al; b1 = 0; b2 = -al; break;
                }
                float a0 = 1 + al;
                _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0; _a1 = -2 * cs / a0; _a2 = (1 - al) / a0;
            }

            public float Run(float x)
            {
                float y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
                _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y;
                return y;
            }
        }
    }
}
