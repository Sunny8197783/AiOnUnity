using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiOn.Levels.Town
{
    /// <summary>
    /// Cuts an axis-aligned rectangular hole (in world XZ) out of a flat mesh, such as a ground sheet the export forgot
    /// to cut where a tunnel runs under it. Triangles that miss the rectangle are kept as they are; a triangle that
    /// overlaps it is split along the rectangle's four lines into convex pieces, the pieces outside are kept (with the
    /// original winding) and the piece inside is dropped. Each new corner is a barycentric mix of its source triangle,
    /// so every vertex attribute (uv channels, normal, tangent, colour) is interpolated exactly.
    /// Stateless: no statics to reset.
    /// </summary>
    public static class GroundHole
    {
        const float Eps = 1e-5f;

        /// <summary>A corner of a clipped piece: its world (x, z) and its weights over the source triangle's corners.</summary>
        struct Corner
        {
            public float X, Z;
            public Vector3 W;
            public Corner(float x, float z, Vector3 w) { X = x; Z = z; W = w; }
            public static Corner Lerp(Corner a, Corner b, float t) => new(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t);
        }

        /// <summary>Whether the triangle's XZ bounds overlap the open rectangle (touching an edge does not count).</summary>
        public static bool Overlaps(Vector2 a, Vector2 b, Vector2 c, float x0, float x1, float z0, float z1)
        {
            float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
            float minZ = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxZ = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            return maxX > x0 + Eps && minX < x1 - Eps && maxZ > z0 + Eps && minZ < z1 - Eps;
        }

        /// <summary>
        /// The part of triangle (a, b, c) (world x, z in a Vector2's x, y) outside the rectangle x0..x1 by z0..z1, as
        /// triangles of barycentric weights over (a, b, c), three per triangle, in the source winding. Returns false
        /// (and adds nothing) when the triangle misses the rectangle, so the caller keeps it untouched.
        /// </summary>
        public static bool ClipOutside(Vector2 a, Vector2 b, Vector2 c, float x0, float x1, float z0, float z1, List<Vector3> outWeights)
        {
            if (!Overlaps(a, b, c, x0, x1, z0, z1)) return false;
            var rest = new List<Corner>
            {
                new(a.x, a.y, new Vector3(1, 0, 0)),
                new(b.x, b.y, new Vector3(0, 1, 0)),
                new(c.x, c.y, new Vector3(0, 0, 1)),
            };
            // Peel off the outside of each line in turn; what is left after all four is the inside, which is dropped.
            rest = Peel(rest, p => x0 - p.X, outWeights); // x < x0
            rest = Peel(rest, p => p.X - x1, outWeights); // x > x1
            rest = Peel(rest, p => z0 - p.Z, outWeights); // z < z0
            Peel(rest, p => p.Z - z1, outWeights);        // z > z1
            return true;
        }

        /// <summary>
        /// Splits a convex polygon by the line f = 0: the part with f &gt;= 0 (outside) is fanned into outWeights (empty or
        /// zero-area parts add nothing), the part with f &lt;= 0 is returned for the next line.
        /// </summary>
        static List<Corner> Peel(List<Corner> poly, System.Func<Corner, float> f, List<Vector3> outWeights)
        {
            var keep = new List<Corner>();
            var inside = new List<Corner>();
            if (poly.Count < 3) return inside;
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % poly.Count];
                float fp = f(p), fq = f(q);
                if (fp >= 0) keep.Add(p);   // a corner on the line belongs to both sides
                if (fp <= 0) inside.Add(p);
                if ((fp > 0 && fq < 0) || (fp < 0 && fq > 0))
                {
                    var m = Corner.Lerp(p, q, fp / (fp - fq));
                    keep.Add(m); inside.Add(m);
                }
            }
            Fan(keep, outWeights);
            return inside;
        }

        static void Fan(List<Corner> poly, List<Vector3> outWeights)
        {
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                var a = poly[0]; var b = poly[i]; var c = poly[i + 1];
                // area in barycentric space (a fraction of the source triangle's), so steep triangles are judged fairly
                float area2 = (b.W.y - a.W.y) * (c.W.z - a.W.z) - (c.W.y - a.W.y) * (b.W.z - a.W.z);
                if (Mathf.Abs(area2) < 1e-10f) continue; // a zero-area sliver from a corner on the line
                outWeights.Add(a.W); outWeights.Add(b.W); outWeights.Add(c.W);
            }
        }

        /// <summary>
        /// A copy of src with the rectangle x0..x1 by zMin..zMax (Unity world XZ, through localToWorld) cut out of every
        /// triangle submesh; other topologies are copied as they are. Null when src is missing, not readable, or no
        /// triangle overlaps the rectangle (nothing to do). The caller owns (and destroys) the new mesh.
        /// </summary>
        public static Mesh Cut(Mesh src, Matrix4x4 localToWorld, float x0, float x1, float zMin, float zMax)
        {
            if (!src || !src.isReadable || src.vertexCount == 0) return null;
            if (x1 < x0) (x0, x1) = (x1, x0);
            if (zMax < zMin) (zMin, zMax) = (zMax, zMin);

            var pos = src.vertices;
            var world = new Vector2[pos.Length];
            for (int i = 0; i < pos.Length; i++) { var w = localToWorld.MultiplyPoint3x4(pos[i]); world[i] = new Vector2(w.x, w.z); }

            int subs = src.subMeshCount;
            var tris = new int[subs][];
            bool any = false;
            for (int s = 0; s < subs; s++)
            {
                if (src.GetTopology(s) != MeshTopology.Triangles) continue;
                tris[s] = src.GetTriangles(s);
                var t = tris[s];
                for (int k = 0; k + 2 < t.Length && !any; k += 3)
                    any = Overlaps(world[t[k]], world[t[k + 1]], world[t[k + 2]], x0, x1, zMin, zMax);
            }
            if (!any) return null;

            // Source attributes (empty arrays/lists when absent).
            var nrm = src.normals; var tan = src.tangents; var col = src.colors;
            var uvs = new List<Vector4>[8];
            var uvDim = new int[8];
            for (int ch = 0; ch < 8; ch++)
            {
                var attr = VertexAttribute.TexCoord0 + ch;
                if (!src.HasVertexAttribute(attr)) continue;
                uvDim[ch] = src.GetVertexAttributeDimension(attr);
                uvs[ch] = new List<Vector4>();
                src.GetUVs(ch, uvs[ch]);
            }

            // Output starts with every source vertex (kept triangles reuse them), then appends the clip corners.
            var oPos = new List<Vector3>(pos);
            var oNrm = nrm.Length == pos.Length ? new List<Vector3>(nrm) : null;
            var oTan = tan.Length == pos.Length ? new List<Vector4>(tan) : null;
            var oCol = col.Length == pos.Length ? new List<Color>(col) : null;
            var oUv = new List<Vector4>[8];
            for (int ch = 0; ch < 8; ch++) if (uvs[ch] != null && uvs[ch].Count == pos.Length) oUv[ch] = new List<Vector4>(uvs[ch]);

            var outTris = new List<int>[subs];
            var weights = new List<Vector3>();
            for (int s = 0; s < subs; s++)
            {
                var t = tris[s];
                if (t == null) continue;
                var o = outTris[s] = new List<int>(t.Length);
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int i0 = t[k], i1 = t[k + 1], i2 = t[k + 2];
                    weights.Clear();
                    if (!ClipOutside(world[i0], world[i1], world[i2], x0, x1, zMin, zMax, weights)) { o.Add(i0); o.Add(i1); o.Add(i2); continue; }
                    foreach (var w in weights)
                    {
                        o.Add(oPos.Count);
                        oPos.Add(pos[i0] * w.x + pos[i1] * w.y + pos[i2] * w.z);
                        if (oNrm != null) oNrm.Add((nrm[i0] * w.x + nrm[i1] * w.y + nrm[i2] * w.z).normalized);
                        if (oTan != null)
                        {
                            var tv = tan[i0] * w.x + tan[i1] * w.y + tan[i2] * w.z;
                            var t3 = new Vector3(tv.x, tv.y, tv.z).normalized;
                            oTan.Add(new Vector4(t3.x, t3.y, t3.z, tan[i0].w)); // the handedness sign is not interpolated
                        }
                        if (oCol != null) oCol.Add(col[i0] * w.x + col[i1] * w.y + col[i2] * w.z);
                        for (int ch = 0; ch < 8; ch++)
                            if (oUv[ch] != null) oUv[ch].Add(uvs[ch][i0] * w.x + uvs[ch][i1] * w.y + uvs[ch][i2] * w.z);
                    }
                }
            }

            var m = new Mesh { name = src.name + "_holed" };
            if (oPos.Count > 65535) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(oPos);
            if (oNrm != null) m.SetNormals(oNrm);
            if (oTan != null) m.SetTangents(oTan);
            if (oCol != null) m.SetColors(oCol);
            for (int ch = 0; ch < 8; ch++)
            {
                if (oUv[ch] == null) continue;
                switch (uvDim[ch])
                {
                    case 2: { var l = new List<Vector2>(oUv[ch].Count); foreach (var v in oUv[ch]) l.Add(v); m.SetUVs(ch, l); break; }
                    case 3: { var l = new List<Vector3>(oUv[ch].Count); foreach (var v in oUv[ch]) l.Add(v); m.SetUVs(ch, l); break; }
                    default: m.SetUVs(ch, oUv[ch]); break;
                }
            }
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++)
            {
                if (outTris[s] != null) m.SetTriangles(outTris[s], s, false);
                else m.SetIndices(src.GetIndices(s), src.GetTopology(s), s, false);
            }
            m.RecalculateBounds();
            return m;
        }
    }
}
