// 손으로 익히기 (hands-on benches): the step rail's icons. Small white line drawings made in code (distance fields, as
// Pictograms does), one per kind of step, tinted by the rail. A step whose icon key is not here gets its number instead,
// so a new bench works before anyone draws for it.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public static class HandsOnIcons
    {
        /// <summary>The keys that have a drawing (BenchStep.Icon).</summary>
        public static readonly string[] Keys = { "look", "gauge", "seal", "pin", "nozzle", "squeeze", "power", "dial", "valve", "switch", "listen", "pad", "light" };

        static readonly Dictionary<string, Sprite> Cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Cache.Clear();

        /// <summary>The icon for a key, or null when there is none (the rail then shows the step's number).</summary>
        public static Sprite For(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (Cache.TryGetValue(key, out var s) && s) return s;
            var f = Shape(key);
            if (f == null) return null;
            return Cache[key] = Make(key, f);
        }

        /// <summary>The drawing as a distance to its strokes (uv 0..1, y up): at or under 0 is ink. Null for an unknown key (pure; tested).</summary>
        public static Func<float, float, float> Shape(string key) => key switch
        {
            "look" => (x, y) => Mathf.Min(Mathf.Abs(Ellipse(x, y, 0.5f, 0.5f, 0.38f, 0.21f)) - W, Disc(x, y, 0.5f, 0.5f, 0.095f)),
            "gauge" or "dial" => (x, y) => Mathf.Min(Mathf.Abs(Disc(x, y, 0.5f, 0.5f, 0.36f)) - W, Mathf.Min(Seg(x, y, 0.5f, 0.5f, 0.68f, 0.7f) - W, Disc(x, y, 0.5f, 0.5f, 0.06f))),
            "seal" => (x, y) => Mathf.Min(Mathf.Abs(Box(x, y, 0.5f, 0.36f, 0.19f, 0.2f)) - W, Mathf.Abs(Disc(x, y, 0.5f, 0.74f, 0.13f)) - W),
            "pin" => (x, y) => Mathf.Min(Mathf.Abs(Disc(x, y, 0.3f, 0.5f, 0.17f)) - W, Seg(x, y, 0.47f, 0.5f, 0.88f, 0.5f) - W),
            "nozzle" => (x, y) => Mathf.Min(
                Mathf.Min(Seg(x, y, 0.16f, 0.42f, 0.16f, 0.58f) - W, Mathf.Min(Seg(x, y, 0.16f, 0.42f, 0.56f, 0.3f) - W, Mathf.Min(Seg(x, y, 0.16f, 0.58f, 0.56f, 0.7f) - W, Seg(x, y, 0.56f, 0.3f, 0.56f, 0.7f) - W))),
                Mathf.Min(Disc(x, y, 0.72f, 0.5f, 0.04f), Mathf.Min(Disc(x, y, 0.85f, 0.36f, 0.04f), Disc(x, y, 0.85f, 0.64f, 0.04f)))),
            "squeeze" => (x, y) => Mathf.Min(Seg(x, y, 0.2f, 0.56f, 0.84f, 0.76f) - W, Mathf.Min(Seg(x, y, 0.2f, 0.44f, 0.84f, 0.36f) - W, Seg(x, y, 0.2f, 0.3f, 0.2f, 0.7f) - W * 1.4f)),
            "power" => (x, y) => Mathf.Min(Seg(x, y, 0.5f, 0.5f, 0.5f, 0.86f) - W, Mathf.Atan2(x - 0.5f, y - 0.5f) is var a && Mathf.Abs(a) < 0.5f ? 1f : Mathf.Abs(Disc(x, y, 0.5f, 0.5f, 0.3f)) - W),
            "valve" => (x, y) => Mathf.Min(Mathf.Abs(Disc(x, y, 0.5f, 0.5f, 0.14f)) - W, Mathf.Min(Seg(x, y, 0.14f, 0.5f, 0.86f, 0.5f) - W, Seg(x, y, 0.5f, 0.14f, 0.5f, 0.86f) - W)),
            "switch" => (x, y) => Mathf.Min(Mathf.Abs(Box(x, y, 0.5f, 0.5f, 0.2f, 0.34f)) - W, Box(x, y, 0.5f, 0.62f, 0.08f, 0.12f)),
            "listen" => (x, y) => Mathf.Min(Disc(x, y, 0.3f, 0.5f, 0.08f), Mathf.Min(Arc(x, y, 0.3f, 0.5f, 0.24f), Arc(x, y, 0.3f, 0.5f, 0.42f))),
            "pad" => (x, y) => Mathf.Min(Mathf.Abs(Box(x, y, 0.5f, 0.5f, 0.26f, 0.32f)) - W, Mathf.Min(Seg(x, y, 0.5f, 0.38f, 0.5f, 0.62f) - W, Seg(x, y, 0.38f, 0.5f, 0.62f, 0.5f) - W)),
            "light" => (x, y) => Mathf.Min(Mathf.Abs(Box(x, y, 0.36f, 0.5f, 0.2f, 0.12f)) - W, Mathf.Min(Seg(x, y, 0.66f, 0.5f, 0.88f, 0.5f) - W, Mathf.Min(Seg(x, y, 0.64f, 0.62f, 0.84f, 0.74f) - W, Seg(x, y, 0.64f, 0.38f, 0.84f, 0.26f) - W))),
            _ => null,
        };

        /// <summary>Half a stroke's width (uv).</summary>
        const float W = 0.042f;

        static float Disc(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

        static float Ellipse(float x, float y, float cx, float cy, float a, float b)
        {
            float k = Mathf.Sqrt((x - cx) * (x - cx) / (a * a) + (y - cy) * (y - cy) / (b * b));
            return (k - 1f) * Mathf.Min(a, b);
        }

        static float Box(float x, float y, float cx, float cy, float hx, float hy)
        {
            float dx = Mathf.Abs(x - cx) - hx, dy = Mathf.Abs(y - cy) - hy;
            return Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        static float Seg(float x, float y, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay, wx = x - ax, wy = y - ay;
            float t = Mathf.Clamp01((wx * vx + wy * vy) / Mathf.Max(1e-6f, vx * vx + vy * vy));
            float dx = wx - vx * t, dy = wy - vy * t;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>A quarter-circle stroke opening to the right (a sound wave).</summary>
        static float Arc(float x, float y, float cx, float cy, float r)
        {
            float ang = Mathf.Atan2(y - cy, x - cx);
            return Mathf.Abs(ang) > 0.8f ? 1f : Mathf.Abs(Disc(x, y, cx, cy, r)) - W;
        }

        static Sprite Make(string key, Func<float, float, float> dist)
        {
            const int n = 64;
            float pixel = 1f / n;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = dist((x + 0.5f) * pixel, (y + 0.5f) * pixel);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d / pixel) * 255));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "HandsOnIcon_" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            t.SetPixels32(px);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
        }
    }
}
