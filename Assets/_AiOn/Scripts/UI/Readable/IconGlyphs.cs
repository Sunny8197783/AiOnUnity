// The line icons of the readable story surfaces (card headers, choice rows, toasts), as data: each icon is a few strokes
// and fills on a 24 x 24 grid (y down), written in a tiny path language and parsed once. Drawn by IconView as one mesh,
// in one colour, so they sit with Pretendard and the HUD palette on any background. No image files, no emoji font.
//   M x y x y ...   an open stroke through the points
//   Z x y x y ...   a closed stroke
//   R x y w h       a rectangle stroke
//   C cx cy r       a circle stroke
//   A cx cy r a0 a1 an arc stroke, degrees, 0 = right, 90 = down
//   D cx cy r       a filled disc
//   F x y x y ...   a filled convex polygon
using System;
using System.Collections.Generic;
using System.Globalization;

namespace AiOn.UI.Readable
{
    public static class IconGlyphs
    {
        /// <summary>The design grid's side.</summary>
        public const float Grid = 24f;

        /// <summary>One stroke or fill: points as x0, y0, x1, y1, ... on the grid.</summary>
        public readonly struct Shape
        {
            public readonly bool Fill, Closed;
            public readonly float[] Points;
            public Shape(bool fill, bool closed, float[] points) { Fill = fill; Closed = closed; Points = points; }
        }

        static readonly Dictionary<string, string> Source = new()
        {
            // choices
            ["phone"] = "R 7 2.5 10 19; M 10.5 18 13.5 18; M 10.5 5.5 13.5 5.5",
            ["message"] = "Z 3 4.5 21 4.5 21 16.5 11 16.5 7 20.5 7 16.5 3 16.5; M 7 9 17 9; M 7 12.5 14 12.5",
            ["radio"] = "R 3 9 18 11; C 8.5 14.5 2.6; M 14 12.5 18 12.5; M 14 16 18 16; M 7 9 16 3.5",
            ["bag"] = "Z 6 8 18 8 19.5 20.5 4.5 20.5; A 12 8 3.5 180 360; R 9 12.5 6 4",
            ["stairs"] = "M 3 20 8 20 8 15 13 15 13 10 18 10 18 5 21 5",
            ["lift"] = "R 5 3 14 18; M 12 3 12 21; M 8.5 10.5 8.5 13.5; M 15.5 10.5 15.5 13.5",
            ["fire"] = "Z 12 2.5 16.5 9 18 14 16 19 12 21 8 19 6 14 8 9.5 10 12",
            ["light"] = "C 12 9.5 5.5; M 9.5 17 14.5 17; M 10 20 14 20; M 12 15 12 17",
            ["water"] = "M 6.55 12.5 12 3 17.45 12.5; A 12 14.5 5.8 -20 200",
            ["aid"] = "C 12 12 9; M 12 7.5 12 16.5; M 7.5 12 16.5 12",
            ["power"] = "Z 13 2.5 6 13.5 11 13.5 10 21.5 18 10 13 10",
            ["valve"] = "C 12 12 7.5; M 12 4.5 12 19.5; M 4.5 12 19.5 12; D 12 12 2",
            ["door"] = "R 6 3 12 18; D 15 12.5 1.2; M 3 21 21 21",
            ["car"] = "Z 3 16 3 11 6 6 18 6 21 11 21 16; C 7.5 17 2; C 16.5 17 2; M 3 11 21 11",
            ["map"] = "C 12 9.5 2.5; Z 12 21 6 11.5 6 8 8.5 4 12 3 15.5 4 18 8 18 11.5",
            ["people"] = "C 8 7.5 2.7; C 16 7.5 2.7; A 8 19.5 5.5 190 350; A 16 19.5 5.5 190 350",
            ["wait"] = "C 12 12 8.5; M 12 7 12 12 15.5 14",
            ["talk"] = "Z 3 5 21 5 21 16 13 16 9 20 9 16 3 16; D 8 10.5 1.1; D 12 10.5 1.1; D 16 10.5 1.1",
            ["look"] = "A 12 19.5 11 222 318; A 12 4.5 11 42 138; D 12 12 2.6",
            ["go"] = "M 4 12 19 12; M 13.5 6.5 19 12 13.5 17.5",
            // card kinds
            ["info"] = "C 12 12 9; D 12 7.7 1.2; M 12 11 12 17",
            ["alert"] = "Z 12 3 22 20 2 20; M 12 9 12 14.5; D 12 17.2 1.1",
            ["news"] = "Z 4 10 4 14 8 14 16.5 19 16.5 5 8 10; A 16.5 12 3.6 -62 62",
            ["pin"] = "C 12 7.5 4; M 12 11.5 12 21",
            ["file"] = "Z 3 6 9.5 6 11.5 8.5 21 8.5 21 19 3 19",
            ["search"] = "C 10.5 10.5 6.5; M 15.3 15.3 21 21",
            ["decision"] = "M 12 21 12 13; M 12 13 5 5; M 12 13 19 5; M 5 9.5 5 5 9.5 5; M 14.5 5 19 5 19 9.5",
            ["story"] = "Z 4 5 12 7 20 5 20 18 12 20 4 18; M 12 7 12 20",
            // toasts and small marks
            ["question"] = "A 12 9 4 190 450; M 12 13 12 15.5; D 12 19 1.2",
            ["memo"] = "Z 5 4 15 4 19 8 19 20 5 20; M 8 10 16 10; M 8 13.5 16 13.5; M 8 17 13 17",
            ["check"] = "M 5 12.5 10 17.5 19 7",
            ["lock"] = "R 6 11 12 9; A 12 11 4 180 360",
            ["more"] = "M 6 9 12 15 18 9",
        };

        // parsed once from the constants above (never changes: nothing to reset between play sessions)
        static readonly Dictionary<string, Shape[]> All = ParseAll();

        static Dictionary<string, Shape[]> ParseAll()
        {
            var all = new Dictionary<string, Shape[]>(Source.Count);
            foreach (var kv in Source) all[kv.Key] = Parse(kv.Value);
            return all;
        }

        public static IEnumerable<string> Names => All.Keys;
        public static bool Has(string name) => name != null && All.ContainsKey(name);

        /// <summary>The icon's shapes, or null when there is no icon of that name.</summary>
        public static IReadOnlyList<Shape> Get(string name) => name != null && All.TryGetValue(name, out var s) ? s : null;

        /// <summary>Parses the path language above. Throws on a command it does not know or a wrong number of arguments.</summary>
        public static Shape[] Parse(string source)
        {
            var shapes = new List<Shape>();
            foreach (var part in source.Split(';'))
            {
                var tok = part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (tok.Length == 0) continue;
                var n = new float[tok.Length - 1];
                for (int i = 1; i < tok.Length; i++) n[i - 1] = float.Parse(tok[i], CultureInfo.InvariantCulture);
                switch (tok[0])
                {
                    case "M": Need(n.Length >= 4 && n.Length % 2 == 0, part); shapes.Add(new Shape(false, false, n)); break;
                    case "Z": Need(n.Length >= 6 && n.Length % 2 == 0, part); shapes.Add(new Shape(false, true, n)); break;
                    case "F": Need(n.Length >= 6 && n.Length % 2 == 0, part); shapes.Add(new Shape(true, true, n)); break;
                    case "R": Need(n.Length == 4, part); shapes.Add(new Shape(false, true, new[] { n[0], n[1], n[0] + n[2], n[1], n[0] + n[2], n[1] + n[3], n[0], n[1] + n[3] })); break;
                    case "C": Need(n.Length == 3, part); shapes.Add(new Shape(false, true, Arc(n[0], n[1], n[2], 0, 360, false))); break;
                    case "D": Need(n.Length == 3, part); shapes.Add(new Shape(true, true, Arc(n[0], n[1], n[2], 0, 360, false))); break;
                    case "A": Need(n.Length == 5, part); shapes.Add(new Shape(false, false, Arc(n[0], n[1], n[2], n[3], n[4], true))); break;
                    default: throw new FormatException("icon path: unknown command in '" + part.Trim() + "'");
                }
            }
            return shapes.ToArray();
        }

        static void Need(bool ok, string part) { if (!ok) throw new FormatException("icon path: wrong arguments in '" + part.Trim() + "'"); }

        static float[] Arc(float cx, float cy, float r, float a0, float a1, bool withEnd)
        {
            int seg = Math.Max(4, (int)Math.Ceiling(Math.Abs(a1 - a0) / 18f));
            int count = withEnd ? seg + 1 : seg;
            var pts = new float[count * 2];
            for (int i = 0; i < count; i++)
            {
                double a = (a0 + (a1 - a0) * i / seg) * Math.PI / 180.0;
                pts[i * 2] = cx + r * (float)Math.Cos(a);
                pts[i * 2 + 1] = cy + r * (float)Math.Sin(a);
            }
            return pts;
        }
    }
}
