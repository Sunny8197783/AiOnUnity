// The small printed graphics on the minigame props (competition polish, minigames-a), drawn in code as signed
// distances with soft edges, like the studios' other maps (no image files): the heart-and-lightning mark of an AED's
// lid (the generic sign, no maker's logo), the shock button's bolt, the power symbol, the placement drawing printed on
// a pad (a torso outline, the pad's spot filled in red), and the soft streak a gauge's glass reflects. RGBA, transparent
// around the print; shared and released with StudioShared.
using UnityEngine;

namespace AiOn.UI.Studio.Polish
{
    public static class Pictograms
    {
        static Texture2D _heart, _bolt, _power, _padA, _padB, _guide, _streak;

        public static Texture2D AedMark => _heart ? _heart : _heart = Make("AedMark", 256, 256, AedMarkAt);
        public static Texture2D Bolt => _bolt ? _bolt : _bolt = Make("Bolt", 128, 128, (u, v) => Ink(BoltDist(u, v), 0.012f, new Color(0.08f, 0.06f, 0.05f)));
        public static Texture2D Power => _power ? _power : _power = Make("Power", 128, 128, (u, v) => Ink(PowerDist(u, v), 0.012f, new Color(0.95f, 0.97f, 0.95f)));
        /// <summary>The placement drawing on a pad: the right-chest pad (A) or the left-side pad (B) filled in.</summary>
        public static Texture2D PadPrint(bool a) => a ? (_padA ? _padA : _padA = Make("PadA", 256, 176, (u, v) => PadAt(u, v, true)))
                                                      : (_padB ? _padB : _padB = Make("PadB", 256, 176, (u, v) => PadAt(u, v, false)));
        /// <summary>
        /// The drawing printed inside the AED's lid (where a real unit carries its pictures, facing the rescuer once the
        /// lid is up): the same torso with both pads' places filled, under the heart-and-bolt mark. No words: the studio
        /// prints only the unit's name beside it, so no instruction text is invented here.
        /// </summary>
        public static Texture2D LidGuide => _guide ? _guide : _guide = Make("LidGuide", 256, 176, (u, v) => PadAt(u, v, true, true));
        public static Texture2D GlassStreak => _streak ? _streak : _streak = Make("GlassStreak", 128, 128, StreakAt);

        static Texture2D Make(string name, int w, int h, System.Func<float, float, Color> at)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = at((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels(px);
            t.Apply(true, false); // small, and kept readable (the tests look at the print)
            return StudioShared.Keep(t, "Picto_" + name);
        }

        /// <summary>A colour with alpha from a distance (inside negative), edge <paramref name="soft"/> wide.</summary>
        public static Color Ink(float d, float soft, Color c)
        {
            c.a = Mathf.Clamp01(0.5f - d / soft);
            return c;
        }

        static Color Over(Color under, Color over) => over.a <= 0 ? under : new Color(
            Mathf.Lerp(under.r, over.r, over.a), Mathf.Lerp(under.g, over.g, over.a), Mathf.Lerp(under.b, over.b, over.a), Mathf.Max(under.a, over.a));

        // ------------------------------------------------------------------ shapes (u, v in 0..1, y up)

        /// <summary>A heart (the classic implicit curve, scaled into the unit square).</summary>
        public static float HeartDist(float u, float v)
        {
            float x = (u - 0.5f) * 2.6f, y = (v - 0.47f) * 2.6f;
            // (x² + y² - 1)³ - x² y³ <= 0 inside; turned into a rough distance by its gradient
            float a = x * x + y * y - 1f;
            float f = a * a * a - x * x * y * y * y;
            float gx = 6f * x * a * a - 2f * x * y * y * y, gy = 6f * y * a * a - 3f * x * x * y * y;
            float g = Mathf.Sqrt(gx * gx + gy * gy) + 1e-4f;
            return f / g / 2.6f;
        }

        /// <summary>A lightning bolt: a zig-zag polygon.</summary>
        public static float BoltDist(float u, float v) => Poly(u, v, Bolt8);
        static readonly Vector2[] Bolt8 =
        {
            new(0.58f, 0.95f), new(0.3f, 0.48f), new(0.48f, 0.48f), new(0.36f, 0.05f), new(0.72f, 0.58f), new(0.53f, 0.58f), new(0.68f, 0.95f),
        };

        /// <summary>The power symbol: a broken ring and a bar through the gap.</summary>
        public static float PowerDist(float u, float v)
        {
            float x = u - 0.5f, y = v - 0.47f;
            float r = Mathf.Sqrt(x * x + y * y);
            float ring = Mathf.Abs(r - 0.3f) - 0.055f;
            float ang = Mathf.Atan2(x, y) * Mathf.Rad2Deg; // 0 straight up
            if (Mathf.Abs(ang) < 38f) ring = Mathf.Max(ring, 0.06f); // the gap at the top
            float bar = Box(x, y - 0.16f, 0.05f, 0.2f);
            return Mathf.Min(ring, bar);
        }

        static Color AedMarkAt(float u, float v)
        {
            var white = new Color(1, 1, 1, 0);
            var heart = Ink(HeartDist(u, v), 0.008f, new Color(0.86f, 0.12f, 0.1f));
            var c = Over(white, heart);
            // the bolt across it, white, inside the heart
            float b = Poly((u - 0.5f) * 1.35f + 0.5f, (v - 0.43f) * 1.35f + 0.5f, Bolt8) / 1.35f;
            var bolt = Ink(b, 0.008f, new Color(1, 1, 1));
            bolt.a *= heart.a;
            return Over(c, bolt);
        }

        /// <summary>The pad's print: a grey torso outline (shoulders, chest, the arm stumps), the pad's place filled red.</summary>
        static Color PadAt(float u, float v, bool a) => PadAt(u, v, a, false);

        /// <summary>The torso drawing with one pad's place filled (the other outlined), or both filled (<paramref name="both"/>).</summary>
        public static Color PadAt(float u, float v, bool a, bool both)
        {
            float x = u - 0.5f, y = v - 0.5f;
            // the torso: a rounded box with the neck and the arms as rounded boxes; an outline of it
            float torso = Mathf.Min(Box(x, y + 0.08f, 0.2f, 0.34f) - 0.06f, Box(x, y + 0.36f, 0.06f, 0.08f) - 0.02f);
            float arms = Mathf.Min(Box(x - 0.29f, y + 0.02f, 0.06f, 0.3f) - 0.03f, Box(x + 0.29f, y + 0.02f, 0.06f, 0.3f) - 0.03f);
            float body = Mathf.Min(torso, arms);
            var line = Ink(Mathf.Abs(body) - 0.008f, 0.01f, new Color(0.38f, 0.4f, 0.42f));
            // the pads' places (as seen facing the person): right chest below the collarbone, left side under the armpit
            float padA = Box(x + 0.1f, y + 0.06f, 0.07f, 0.045f) - 0.01f;
            float padB = Box(x - 0.15f, y - 0.12f, 0.045f, 0.07f) - 0.01f;
            var fillMine = Ink(a ? padA : padB, 0.01f, new Color(0.82f, 0.16f, 0.14f));
            var fillOther = Ink(both ? (a ? padB : padA) : Mathf.Abs(a ? padB : padA) - 0.006f, 0.01f, new Color(0.82f, 0.16f, 0.14f));
            var c = new Color(1, 1, 1, 0);
            c = Over(c, line);
            c = Over(c, fillOther);
            c = Over(c, fillMine);
            return c;
        }

        /// <summary>A soft diagonal streak (the window's reflection on a curved glass), brightest in its middle.</summary>
        static Color StreakAt(float u, float v)
        {
            float x = u - 0.5f, y = v - 0.5f;
            float across = (x + y) * 0.7071f, along = (x - y) * 0.7071f;
            float band = Mathf.Exp(-across * across / (2 * 0.06f * 0.06f));
            float thin = 0.6f * Mathf.Exp(-(across - 0.15f) * (across - 0.15f) / (2 * 0.02f * 0.02f));
            float fade = Mathf.Clamp01(1f - Mathf.Abs(along) / 0.42f);
            float r = Mathf.Sqrt(x * x + y * y);
            float a = (band + thin) * fade * fade * Mathf.Clamp01((0.5f - r) / 0.04f);
            return new Color(1, 1, 1, Mathf.Clamp01(a) * 0.55f);
        }

        // ------------------------------------------------------------------ distance helpers

        /// <summary>A box of half-size (hx, hy) centred at the origin.</summary>
        public static float Box(float x, float y, float hx, float hy)
        {
            float dx = Mathf.Abs(x) - hx, dy = Mathf.Abs(y) - hy;
            float ox = Mathf.Max(dx, 0), oy = Mathf.Max(dy, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0);
        }

        /// <summary>A closed polygon's signed distance (inside negative; even-odd rule for the sign).</summary>
        public static float Poly(float x, float y, Vector2[] p)
        {
            var q = new Vector2(x, y);
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                var e = p[j] - p[i];
                var w = q - p[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, b.sqrMagnitude);
                if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            }
            return (inside ? -1f : 1f) * Mathf.Sqrt(d);
        }
    }
}
