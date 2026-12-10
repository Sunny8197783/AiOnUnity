using System.Collections.Generic;
using AiOn.Levels;
using AiOn.Levels.Town;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>Shelter entrance B's ground hole (GroundHole) and its car-park mouth numbers (RampMouth).</summary>
    public class GroundHoleTests
    {
        readonly List<Object> _made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made) if (o) Object.DestroyImmediate(o);
            _made.Clear();
        }

        T Own<T>(T o) where T : Object { if (o) _made.Add(o); return o; }

        /// <summary>A flat quad x0..x1 by z0..z1 at height y, facing up, with uv = (x, z) and a vertex colour per corner.</summary>
        Mesh Quad(float x0, float x1, float z0, float z1, float y = 0)
        {
            var m = Own(new Mesh { name = "quad" });
            m.vertices = new[] { new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z1), new Vector2(x1, z0) };
            m.colors = new[] { Color.red, Color.green, Color.blue, Color.white };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; // clockwise seen from above: faces +y
            return m;
        }

        static float Area(Mesh m, out bool allUp, out Vector3[] v, out int[] t)
        {
            v = m.vertices; t = m.triangles;
            float a = 0; allUp = true;
            for (int k = 0; k < t.Length; k += 3)
            {
                var c = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]);
                a += c.magnitude * 0.5f;
                if (c.y <= 0) allUp = false;
            }
            return a;
        }

        [Test]
        public void HoleInTheMiddle_KeepsTheRestWithWindingAndUvs()
        {
            var src = Quad(0, 10, 0, 10, 0.12f);
            var cut = Own(GroundHole.Cut(src, Matrix4x4.identity, 4, 6, 3, 6));
            Assert.IsNotNull(cut);
            Assert.AreEqual("quad_holed", cut.name);
            Assert.AreEqual(94f, Area(cut, out bool up, out var v, out var t), 1e-3f);
            Assert.IsTrue(up, "every kept triangle still faces up");
            var uv = cut.uv; var n = cut.normals; var col = cut.colors;
            for (int k = 0; k < t.Length; k += 3)
            {
                var c = (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f;
                Assert.IsFalse(c.x > 4 && c.x < 6 && c.z > 3 && c.z < 6, $"triangle at {c} lies in the hole");
            }
            for (int i = 0; i < v.Length; i++)
            {
                Assert.AreEqual(0.12f, v[i].y, 1e-5f);
                Assert.AreEqual(v[i].x, uv[i].x, 1e-4f, "uv.x follows x");
                Assert.AreEqual(v[i].z, uv[i].y, 1e-4f, "uv.y follows z");
                Assert.AreEqual(1f, Vector3.Dot(n[i], Vector3.up), 1e-5f);
            }
            Assert.AreEqual(v.Length, col.Length);
        }

        [Test]
        public void CutColours_AreTheBarycentricMix()
        {
            // one triangle (0,0) (0,10) (10,10): the corner made where z = 5 crosses its edge from (0,0) to (10,10)
            var m = Own(new Mesh());
            m.vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 10), new Vector3(10, 0, 10) };
            m.colors = new[] { Color.black, Color.black, Color.white };
            m.triangles = new[] { 0, 1, 2 };
            var cut = Own(GroundHole.Cut(m, Matrix4x4.identity, -1, 11, 5, 20)); // keeps z < 5 only
            Assert.IsNotNull(cut);
            var v = cut.vertices; var c = cut.colors; var t = cut.triangles;
            Assert.AreEqual(12.5f, Area(cut, out _, out _, out _), 1e-3f);
            foreach (var i in t)
                if (Mathf.Abs(v[i].z - 5) < 1e-4f && v[i].x > 1) Assert.AreEqual(0.5f, c[i].r, 1e-4f); // (5, 5): half way
        }

        [Test]
        public void TrianglesMissingTheRectangle_AreKeptAsTheyAre()
        {
            var src = Quad(0, 10, 0, 10);
            Assert.IsNull(GroundHole.Cut(src, Matrix4x4.identity, 20, 30, 0, 10), "nothing to cut: no new mesh");
            // a hole along one edge: the far triangle of a two-triangle strip is untouched
            var strip = Own(new Mesh());
            strip.vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(5, 0, 0), new Vector3(5, 0, 1), new Vector3(6, 0, 1) };
            strip.triangles = new[] { 0, 1, 2, 3, 4, 5 };
            var cut = Own(GroundHole.Cut(strip, Matrix4x4.identity, -1, 2, -1, 2));
            Assert.IsNotNull(cut);
            CollectionAssert.AreEqual(new[] { 3, 4, 5 }, cut.triangles);
        }

        [Test]
        public void HoleOverEverything_LeavesNoTriangles_AndRectangleIsNormalised()
        {
            var src = Quad(0, 10, 0, 10);
            var cut = Own(GroundHole.Cut(src, Matrix4x4.identity, 12, -2, 11, -1)); // min/max swapped
            Assert.IsNotNull(cut);
            Assert.AreEqual(0, cut.triangles.Length);
        }

        [Test]
        public void TheHoleIsInWorldSpace()
        {
            // the model turned half about y (as the level's Visual) and moved: the hole still lands at the world spot
            var src = Quad(-10, 10, -10, 10);
            var M = Matrix4x4.TRS(new Vector3(100, 0, 0), Quaternion.Euler(0, 180, 0), Vector3.one);
            var cut = Own(GroundHole.Cut(src, M, 101, 103, 2, 5));
            Assert.AreEqual(400f - 6f, Area(cut, out bool up, out var v, out var t), 1e-3f);
            Assert.IsTrue(up);
            for (int k = 0; k < t.Length; k += 3)
            {
                var c = M.MultiplyPoint3x4((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f);
                Assert.IsFalse(c.x > 101 && c.x < 103 && c.z > 2 && c.z < 5, $"triangle at {c} lies in the hole");
            }
        }

        [Test]
        public void SubmeshesKeepTheirOwnTriangles()
        {
            var m = Own(new Mesh());
            m.vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 4), new Vector3(4, 0, 4), new Vector3(4, 0, 0), new Vector3(10, 0, 0), new Vector3(10, 0, 1), new Vector3(11, 0, 1) };
            m.subMeshCount = 2;
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.SetTriangles(new[] { 4, 5, 6 }, 1);
            var cut = Own(GroundHole.Cut(m, Matrix4x4.identity, 1, 3, 1, 3));
            Assert.AreEqual(2, cut.subMeshCount);
            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, cut.GetTriangles(1));
            var t0 = cut.GetTriangles(0); var v = cut.vertices; float a = 0;
            for (int k = 0; k < t0.Length; k += 3) a += Vector3.Cross(v[t0[k + 1]] - v[t0[k]], v[t0[k + 2]] - v[t0[k]]).magnitude * 0.5f;
            Assert.AreEqual(12f, a, 1e-3f);
        }

        [Test]
        public void MissingEmptyOrUnreadable_ReturnsNull()
        {
            Assert.IsNull(GroundHole.Cut(null, Matrix4x4.identity, 0, 1, 0, 1));
            Assert.IsNull(GroundHole.Cut(Own(new Mesh()), Matrix4x4.identity, 0, 1, 0, 1));
            var locked = Quad(0, 10, 0, 10);
            locked.UploadMeshData(true); // no longer readable
            Assert.IsNull(GroundHole.Cut(locked, Matrix4x4.identity, 4, 6, 4, 6));
        }

        [Test]
        public void ClipOutside_CornerOnTheLine_LosesNoArea()
        {
            // a triangle whose corner (5, 5) lies exactly on the hole's edge x = 5
            var w = new List<Vector3>();
            Assert.IsTrue(GroundHole.ClipOutside(new Vector2(0, 0), new Vector2(5, 5), new Vector2(10, 0), 5, 20, -5, 20, w));
            Assert.AreEqual(0, w.Count % 3);
            // kept: the left half (area 12.5 of 25) as barycentric triangles
            float a = 0;
            for (int k = 0; k < w.Count; k += 3)
            {
                var p0 = Mix(w[k]); var p1 = Mix(w[k + 1]); var p2 = Mix(w[k + 2]);
                a += Mathf.Abs((p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y)) * 0.5f;
            }
            Assert.AreEqual(12.5f, a, 1e-3f);

            static Vector2 Mix(Vector3 b) => new Vector2(0, 0) * b.x + new Vector2(5, 5) * b.y + new Vector2(10, 0) * b.z;
        }

        // ---------- entrance B's numbers ----------

        [Test]
        public void RampB_HoleSitsInsideTheTunnelWalls()
        {
            var (x0, x1, z0, z1) = RampMouth.HoleInUnity();
            // town.glb: tunnel side walls x -84.45..-84.15 and -75.85..-75.55, back wall z 37.05..37.35, facade at z 46
            Assert.That(x0, Is.InRange(-84.45f, -84.15f));
            Assert.That(x1, Is.InRange(-75.85f, -75.55f));
            Assert.That(-z1, Is.InRange(37.05f, 37.35f), "the back edge hides in the back wall");
            Assert.AreEqual(-46f, z0, 1e-4f, "the mouth edge meets the open ramp's hole at z 46");
            Assert.AreEqual(LevelLayout.ToUnity(RampMouth.HoleX0, 0, 0).x, x0, 1e-4f);
        }

        [Test]
        public void RampB_LightsFollowIndoorThenBattery()
        {
            Assert.AreEqual(1f, RampMouth.LightLevel(1, 1), 1e-5f);
            Assert.AreEqual(RampMouth.BatteryShare, RampMouth.LightLevel(0, 1), 1e-5f, "blackout: the battery circuit");
            Assert.AreEqual(0f, RampMouth.LightLevel(0, 0), 1e-5f);
            Assert.AreEqual(0.8f, RampMouth.LightLevel(0.8f, 0.2f), 1e-5f);
        }

        [Test]
        public void BoxMesh_FacesOutwardWithMetreUvs()
        {
            var m = Own(BoxMesh.Build(new List<(Vector3, Vector3)> { (new Vector3(0, 0, 0), new Vector3(2, 1, 3)) }, "box"));
            var v = m.vertices; var n = m.normals; var t = m.triangles; var uv = m.uv;
            Assert.AreEqual(24, v.Length);
            Assert.AreEqual(36, t.Length);
            var c = new Vector3(1, 0.5f, 1.5f);
            for (int k = 0; k < t.Length; k += 3)
            {
                var cross = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]);
                var mid = (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f;
                Assert.Greater(Vector3.Dot(cross, mid - c), 0, "front faces look out");
                Assert.Greater(Vector3.Dot(cross, n[t[k]]), 0, "winding agrees with the normal");
            }
            // the top face spans 2 m by 3 m of texture
            float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
            for (int i = 0; i < v.Length; i++)
                if (n[i] == Vector3.up) { uMin = Mathf.Min(uMin, uv[i].x); uMax = Mathf.Max(uMax, uv[i].x); vMin = Mathf.Min(vMin, uv[i].y); vMax = Mathf.Max(vMax, uv[i].y); }
            Assert.AreEqual(2f, uMax - uMin, 1e-4f);
            Assert.AreEqual(3f, vMax - vMin, 1e-4f);
        }

        [Test]
        public void Find_MatchesTheWholePath()
        {
            var a = Own(new GameObject("ground~1")); var b = Own(new GameObject("Group~2")); var leaf = Own(new GameObject("Mesh~4"));
            var other = Own(new GameObject("Mesh~4")); // same leaf name elsewhere
            b.transform.SetParent(a.transform); leaf.transform.SetParent(b.transform);
            var all = new[] { other.transform, a.transform, b.transform, leaf.transform };
            Assert.AreSame(leaf.transform, RampMouth.Find(all, new[] { "ground~1", "Group~2", "Mesh~4" }));
            Assert.IsNull(RampMouth.Find(all, new[] { "ground~1", "Mesh~4" }), "Mesh~4 is not a direct child of ground~1");
        }
    }
}
