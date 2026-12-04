// Staging, the pure geometry the QA runner checks a shot with (Scripts/Editor/StageQa.cs; EditMode-tested): is the eye
// inside one of the level layout's solid boxes, and does the line from the eye to the target pass through one. Boxes are
// the layout's own (story frame: x east, y up, z south), so the check also works where a wall has no collider.
using System;

namespace AiOn.Story
{
    public static class StageCheck
    {
        /// <summary>An axis-aligned box of the story frame.</summary>
        public readonly struct Box
        {
            public readonly double X0, X1, Y0, Y1, Z0, Z1;
            public Box(double x0, double x1, double y0, double y1, double z0, double z1)
            {
                X0 = Math.Min(x0, x1); X1 = Math.Max(x0, x1);
                Y0 = Math.Min(y0, y1); Y1 = Math.Max(y0, y1);
                Z0 = Math.Min(z0, z1); Z1 = Math.Max(z0, z1);
            }
            public bool IsEmpty => X1 - X0 <= 0 || Y1 - Y0 <= 0 || Z1 - Z0 <= 0;
        }

        /// <summary>
        /// How many pixel rows of a picture this tall one letterbox bar covers: the overlay's bar is bar units on the
        /// 1080-tall reference canvas. 0 for a picture with no height.
        /// </summary>
        public static int BarRows(int height, double bar = 110) =>
            height <= 0 || bar <= 0 ? 0 : (int)Math.Min(height / 2, Math.Round(height * bar / 1080.0));

        /// <summary>The lens needs this much air around it (m): a camera closer to a wall than its near plane shows through it.</summary>
        public const double LensRoom = 0.12;
        /// <summary>Whatever stands this close to the target (m) is the subject or what it leans on, not something in the way.</summary>
        public const double SubjectRoom = 0.35;

        /// <summary>The point is in the box, or within margin of it.</summary>
        public static bool Inside(double[] p, Box b, double margin = 0) =>
            p[0] >= b.X0 - margin && p[0] <= b.X1 + margin && p[1] >= b.Y0 - margin && p[1] <= b.Y1 + margin && p[2] >= b.Z0 - margin && p[2] <= b.Z1 + margin;

        /// <summary>
        /// Where the segment a -> b enters the box, as a share of its length (0 at a, 1 at b); null when it misses or
        /// starts inside (that is Inside's finding). The slab method.
        /// </summary>
        public static double? Enters(double[] a, double[] b, Box box)
        {
            if (box.IsEmpty || Inside(a, box)) return null;
            double t0 = 0, t1 = 1;
            double[] lo = { box.X0, box.Y0, box.Z0 }, hi = { box.X1, box.Y1, box.Z1 };
            for (int i = 0; i < 3; i++)
            {
                double d = b[i] - a[i];
                if (Math.Abs(d) < 1e-12)
                {
                    if (a[i] < lo[i] || a[i] > hi[i]) return null;
                    continue;
                }
                double u = (lo[i] - a[i]) / d, v = (hi[i] - a[i]) / d;
                if (u > v) { var s = u; u = v; v = s; }
                if (u > t0) t0 = u;
                if (v < t1) t1 = v;
                if (t0 > t1) return null;
            }
            return t0;
        }

        /// <summary>
        /// A box between the eye and the target hides the target, unless the segment enters it within SubjectRoom of the
        /// target (the target stands on it or against it). distance is the eye-to-target length in metres.
        /// </summary>
        public static bool Blocks(double? enters, double distance) =>
            enters.HasValue && (1 - enters.Value) * distance > SubjectRoom;

        /// <summary>The worst of the findings: "FAIL" (eye in geometry, target hidden, nothing to render), "WARN", or "OK".</summary>
        public static string Verdict(bool resolved, bool eyeInside, bool targetHidden, bool cramped, bool oddLens, bool noFloor)
        {
            if (!resolved) return "SKIP";
            if (eyeInside || targetHidden) return "FAIL";
            if (cramped || oddLens || noFloor) return "WARN";
            return "OK";
        }

        /// <summary>A lens outside 15 to 75 degrees, or a subject nearer than 0.6 m or further than 60 m, is probably a typo.</summary>
        public static bool OddLens(double fov, double distance) => fov < 15 || fov > 75 || distance < 0.6 || distance > 60;
    }
}
