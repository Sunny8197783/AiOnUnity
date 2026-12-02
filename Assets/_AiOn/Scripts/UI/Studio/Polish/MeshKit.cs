// Small code-made meshes for the minigame studios: a smooth tube along a curve (the AED's pad leads, which were a chain
// of cylinders with visible joints) and a solid of revolution (the pressure gauge's chrome bezel, its domed glass, the
// needle's hub). Pure geometry, so EditMode tests can hold them to their shape.
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.UI.Studio.Polish
{
    public static class MeshKit
    {
        /// <summary>Catmull-Rom through <paramref name="points"/>, <paramref name="per"/> samples per span, ending on the last point.</summary>
        public static List<Vector3> Spline(IReadOnlyList<Vector3> points, int per)
        {
            var o = new List<Vector3>();
            if (points == null || points.Count == 0) return o;
            if (points.Count == 1) { o.Add(points[0]); return o; }
            per = Mathf.Max(1, per);
            for (int i = 0; i < points.Count - 1; i++)
            {
                var p0 = points[Mathf.Max(0, i - 1)]; var p1 = points[i]; var p2 = points[i + 1]; var p3 = points[Mathf.Min(points.Count - 1, i + 2)];
                for (int k = 0; k < per; k++)
                {
                    float t = k / (float)per;
                    o.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) + (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t)));
                }
            }
            o.Add(points[points.Count - 1]);
            return o;
        }

        /// <summary>
        /// A round tube of <paramref name="radius"/> along <paramref name="path"/> (rotation-minimising frames, so it never
        /// twists into a ribbon), capped at both ends; UVs run around (u) and along in metres (v).
        /// </summary>
        public static Mesh Tube(IReadOnlyList<Vector3> path, float radius, int sides = 10)
        {
            var mesh = new Mesh { name = "Tube" };
            if (path == null || path.Count < 2) return mesh;
            sides = Mathf.Max(3, sides);
            int n = path.Count;
            var verts = new List<Vector3>(n * (sides + 1) + 2 * (sides + 1));
            var norms = new List<Vector3>(verts.Capacity);
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>((n - 1) * sides * 6 + sides * 6);
            Vector3 Tangent(int i) => (path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
            var t0 = Tangent(0);
            var normal = Vector3.Cross(t0, Mathf.Abs(Vector3.Dot(t0, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up).normalized;
            float along = 0;
            var prevT = t0;
            for (int i = 0; i < n; i++)
            {
                var t = Tangent(i);
                if (t.sqrMagnitude < 1e-12f) t = prevT;
                normal = (Quaternion.FromToRotation(prevT, t) * normal).normalized; // carried along: no twist
                prevT = t;
                var bin = Vector3.Cross(t, normal).normalized;
                if (i > 0) along += Vector3.Distance(path[i], path[i - 1]);
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f;
                    var d = normal * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    verts.Add(path[i] + d * radius);
                    norms.Add(d);
                    uvs.Add(new Vector2(k / (float)sides, along));
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * (sides + 1) + k, b = a + sides + 1;
                    // Unity's front face: Cross(v1 - v0, v2 - v0) points out (round, then along: outward)
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            Cap(verts, norms, uvs, tris, 0, sides, -Tangent(0), true);
            Cap(verts, norms, uvs, tris, (n - 1) * (sides + 1), sides, Tangent(n - 1), false);
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Cap(List<Vector3> v, List<Vector3> nrm, List<Vector2> uv, List<int> tri, int ring, int sides, Vector3 facing, bool start)
        {
            var centre = Vector3.zero;
            for (int k = 0; k < sides; k++) centre += v[ring + k];
            centre /= sides;
            int c = v.Count;
            v.Add(centre); nrm.Add(facing); uv.Add(new Vector2(0.5f, 0.5f));
            int first = v.Count;
            for (int k = 0; k <= sides; k++) { v.Add(v[ring + k]); nrm.Add(facing); uv.Add(Vector2.zero); }
            for (int k = 0; k < sides; k++)
            {
                if (start) { tri.Add(c); tri.Add(first + k + 1); tri.Add(first + k); } // faces back along the start
                else { tri.Add(c); tri.Add(first + k); tri.Add(first + k + 1); }
            }
        }

        /// <summary>
        /// A solid of revolution about +Y: <paramref name="profile"/> is (radius, height) from one end to the other, swept
        /// <paramref name="segments"/> times round. Smooth normals from the profile's own slope (a hard corner needs the
        /// point given twice). UVs: u round, v along the profile.
        /// </summary>
        public static Mesh Lathe(IReadOnlyList<Vector2> profile, int segments = 48)
        {
            var mesh = new Mesh { name = "Lathe" };
            if (profile == null || profile.Count < 2) return mesh;
            segments = Mathf.Max(3, segments);
            int m = profile.Count;
            var verts = new List<Vector3>(m * (segments + 1));
            var norms = new List<Vector3>(verts.Capacity);
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>();
            for (int i = 0; i < m; i++)
            {
                // the profile's normal (in r, y): perpendicular to its direction here, turned outward; a repeated point
                // takes the direction of its own span, so a doubled point is a crease
                Vector2 dir;
                if (i + 1 < m && profile[i + 1] != profile[i] && (i == 0 || profile[i - 1] == profile[i])) dir = profile[i + 1] - profile[i];
                else if (i > 0 && profile[i - 1] != profile[i] && (i == m - 1 || profile[i + 1] == profile[i])) dir = profile[i] - profile[i - 1];
                else dir = profile[Mathf.Min(m - 1, i + 1)] - profile[Mathf.Max(0, i - 1)];
                var pn = new Vector2(dir.y, -dir.x).normalized; // the right-hand normal of an outward-then-up profile points out
                for (int k = 0; k <= segments; k++)
                {
                    float a = k / (float)segments * Mathf.PI * 2f;
                    float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                    verts.Add(new Vector3(profile[i].x * cs, profile[i].y, profile[i].x * sn));
                    norms.Add(new Vector3(pn.x * cs, pn.y, pn.x * sn).normalized);
                    uvs.Add(new Vector2(k / (float)segments, i / (float)(m - 1)));
                }
            }
            for (int i = 0; i < m - 1; i++)
            {
                if (profile[i] == profile[i + 1]) continue; // a crease's doubled point: no zero-height band
                for (int k = 0; k < segments; k++)
                {
                    int a = i * (segments + 1) + k, b = a + segments + 1;
                    // along the profile, then round: Cross points along the profile's outward normal
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
