// The extinguisher's own sounds, synthesized like ProceduralAudio's (no recordings to license): the steel pin's clink
// as it leaves the valve, the tamper seal's plastic snap, the lever's clack, the discharge (a seamless roar of hiss over
// a low rush, looped and shaped by HeldExtinguisher: a hard attack, a tail that dies away when the hand lets go), the
// hiss of a smothered fire, and a dry cough for thick smoke. The sample generators are pure (tested: length, no NaN,
// within ±1, the loop's ends meet).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.Story
{
    public static class ExtinguisherAudio
    {
        public const int Rate = 22050;
        public static readonly string[] Names = { "pin", "seal", "lever", "roar", "steam", "cough" };
        static readonly Dictionary<string, AudioClip> Cache = new();

        public static AudioClip Clip(string name)
        {
            if (Cache.TryGetValue(name, out var c) && c) return c;
            var s = Samples(name);
            if (s == null) return null;
            c = AudioClip.Create("Ext_" + name, s.Length, 1, Rate, false);
            c.SetData(s, 0);
            Cache[name] = c;
            return c;
        }

        public static float[] Samples(string name) => name switch
        {
            "pin" => Pin(),
            "seal" => Seal(),
            "lever" => Lever(),
            "roar" => Roar(),
            "steam" => Steam(),
            "cough" => Cough(),
            _ => null,
        };

        // ---------------------------------------------------------------- filters

        sealed class OnePole
        {
            float _y;
            readonly float _a;
            public OnePole(float hz) { _a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / Rate); }
            public float Low(float x) => _y += (x - _y) * _a;
            public float High(float x) => x - Low(x);
        }

        sealed class Band
        {
            readonly float _b0, _b2, _a1, _a2;
            float _x1, _x2, _y1, _y2;
            public Band(float hz, float q)
            {
                float w = 2 * Mathf.PI * Mathf.Clamp(hz, 20, Rate * 0.45f) / Rate, cs = Mathf.Cos(w), a = Mathf.Sin(w) / (2 * q), a0 = 1 + a;
                _b0 = a / a0; _b2 = -a / a0; _a1 = -2 * cs / a0; _a2 = (1 - a) / a0;
            }
            public float Run(float x)
            {
                float y = _b0 * x + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
                _x2 = _x1; _x1 = x; _y2 = _y1; _y1 = y;
                return y;
            }
        }

        static float[] Buf(float seconds) => new float[Mathf.Max(1, (int)(seconds * Rate))];

        static void Normalize(float[] s, float peak)
        {
            float m = 0;
            foreach (var v in s) m = Mathf.Max(m, Mathf.Abs(v));
            if (m > 1e-6f) { float k = peak / m; for (int i = 0; i < s.Length; i++) s[i] *= k; }
        }

        // ---------------------------------------------------------------- the sounds

        /// <summary>The steel ring and pin scraping out of the valve and ringing once.</summary>
        static float[] Pin()
        {
            var s = Buf(0.45f);
            var rng = new System.Random(11);
            var hp = new OnePole(2500);
            float[] f = { 2930f, 4710f, 6180f, 8020f }, amp = { 1f, 0.6f, 0.35f, 0.2f }, decay = { 9f, 12f, 16f, 22f };
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate, v = 0;
                for (int k = 0; k < f.Length; k++) v += Mathf.Sin(2 * Mathf.PI * f[k] * t) * amp[k] * Mathf.Exp(-decay[k] * t);
                float scrape = t < 0.06f ? hp.High((float)(rng.NextDouble() * 2 - 1)) * (1 - t / 0.06f) * 0.8f : 0;
                s[i] = v * 0.5f + scrape;
            }
            Normalize(s, 0.8f);
            return s;
        }

        /// <summary>The plastic tamper seal snapping.</summary>
        static float[] Seal()
        {
            var s = Buf(0.12f);
            var rng = new System.Random(5);
            var bp = new Band(2100, 2.2f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float n = bp.Run((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-t * 140f);
                s[i] = n + Mathf.Sin(2 * Mathf.PI * 1250 * t) * Mathf.Exp(-t * 90f) * 0.4f;
            }
            Normalize(s, 0.7f);
            return s;
        }

        /// <summary>The lever closing on the carry handle: a low clack with a metal tick.</summary>
        static float[] Lever()
        {
            var s = Buf(0.22f);
            var rng = new System.Random(3);
            var lp = new OnePole(900);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float thump = lp.Low((float)(rng.NextDouble() * 2 - 1)) * Mathf.Exp(-t * 45f) * 2.2f + Mathf.Sin(2 * Mathf.PI * 170 * t) * Mathf.Exp(-t * 30f);
                float tick = Mathf.Sin(2 * Mathf.PI * 3400 * t) * Mathf.Exp(-t * 80f) * 0.35f;
                s[i] = thump + tick;
            }
            Normalize(s, 0.75f);
            return s;
        }

        /// <summary>
        /// The discharge, 2 s looped: a bright hiss (the powder through the nozzle) over a low rush (the gas), slowly
        /// wavering; the last 0.25 s are cross-faded into the start so the loop has no click.
        /// </summary>
        static float[] Roar()
        {
            const float len = 2f, fade = 0.25f;
            int n = (int)(len * Rate), f = (int)(fade * Rate);
            var raw = new float[n + f];
            var rng = new System.Random(17);
            var hiss = new Band(3800, 0.7f);
            var rush = new OnePole(380);
            var body = new Band(900, 0.9f);
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                float wave = 0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * 0.7f * t) * Mathf.Sin(2 * Mathf.PI * 3.1f * t + 1.3f);
                raw[i] = (hiss.Run(w) * 0.9f + rush.Low(w) * 2.4f + body.Run(w) * 0.5f) * wave;
            }
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = raw[i];
            for (int i = 0; i < f; i++)
            {
                float k = i / (float)f; // the tail beyond the loop fades in over the start
                s[i] = raw[i] * k + raw[n + i] * (1 - k);
            }
            Normalize(s, 0.8f);
            return s;
        }

        /// <summary>A smothered fire: a hiss that swells and dies over two seconds, a few last pops in it.</summary>
        static float[] Steam()
        {
            var s = Buf(2.4f);
            var rng = new System.Random(23);
            var hp = new OnePole(1800);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.15f) * Mathf.Exp(-t * 1.5f);
                float v = hp.High((float)(rng.NextDouble() * 2 - 1)) * env;
                if (rng.NextDouble() < 0.0009 * Mathf.Exp(-t * 1.2f)) v += (float)(rng.NextDouble() - 0.5) * 3f; // a last crackle
                s[i] = v;
            }
            Normalize(s, 0.6f);
            return s;
        }

        /// <summary>Two dry coughs: breathy noise through a voice-like band, a sharp start, short.</summary>
        static float[] Cough()
        {
            var s = Buf(0.75f);
            var rng = new System.Random(31);
            var f1 = new Band(520, 2.5f);
            var f2 = new Band(1450, 3f);
            var lp = new OnePole(2600);
            foreach (var (start, len, amp) in new[] { (0.0f, 0.24f, 1f), (0.34f, 0.2f, 0.7f) })
            {
                int a = (int)(start * Rate), b = Mathf.Min(s.Length, a + (int)(len * Rate));
                for (int i = a; i < b; i++)
                {
                    float t = (i - a) / (float)Rate;
                    float env = Mathf.Min(1f, t / 0.012f) * Mathf.Exp(-t * 14f) * amp;
                    float w = (float)(rng.NextDouble() * 2 - 1);
                    s[i] += lp.Low(f1.Run(w) * 1.2f + f2.Run(w) * 0.8f + Mathf.Sin(2 * Mathf.PI * 150 * t) * 0.15f) * env;
                }
            }
            Normalize(s, 0.6f);
            return s;
        }

        /// <summary>The roar's level for a moment: a quick attack while the handle is squeezed, a long tail after (pure; tested).</summary>
        public static float Envelope(float current, bool on, float dt)
        {
            float rate = on ? 22f : 2.2f;
            return Mathf.Clamp01(Mathf.Lerp(current, on ? 1f : 0f, 1f - Mathf.Exp(-rate * Math.Max(0f, dt))));
        }

        /// <summary>How muffled the world sounds (0 clear, 1 thick smoke) for the room's smoke density (pure; tested).</summary>
        public static float Muffle(float smoke) => Mathf.Clamp01((smoke - 0.35f) / 0.4f);

        /// <summary>The low-pass cutoff (Hz) for a muffle share: full band clear, about 1.6 kHz in thick smoke.</summary>
        public static float Cutoff(float muffle) => Mathf.Lerp(22000f, 1600f, Mathf.Clamp01(muffle) * Mathf.Clamp01(muffle) * 0.6f + Mathf.Clamp01(muffle) * 0.4f);
    }
}
