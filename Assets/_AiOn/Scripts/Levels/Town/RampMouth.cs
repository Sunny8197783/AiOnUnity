using System.Collections.Generic;
using UnityEngine;

namespace AiOn.Levels.Town
{
    /// <summary>
    /// Shelter entrance B (출입구 B · 지하주차장 진출입로) as a real apartment-complex car-park entrance, on top of the
    /// exported town model:
    /// <list type="bullet">
    /// <item>opens the covered ramp: the export's two street-level ground sheets (ground~1/Mesh~10 grass and
    /// ground~1/Group~2/Mesh~4 paving) run straight through the tunnel under the 생활문화센터, so the mouth read as a
    /// knee-high slot with the ramp filled in. Both get a hole over the tunnel (<see cref="GroundHole"/>), whose cut
    /// edges hide inside the tunnel's side walls and back wall and meet the open ramp's existing hole at z 46;</item>
    /// <item>lights the tunnel (the lamp strip alone left a black box) and the canopy: car-park lights burn day and
    /// night, so they follow the 'indoor' lit group, down to a battery glow on the 'emergency' group after a blackout;</item>
    /// <item>a concrete canopy on four posts over the open ramp, clear of the sign, the facade ledge, the height bar
    /// and the raised boom arm.</item>
    /// </list>
    /// Cosmetic only: no colliders, no story calls. Built by <see cref="TownStreet"/>, which owns the made objects.
    /// </summary>
    public sealed class RampMouth
    {
        // Layout frame (town-level.json walk[22] ramp, town.glb shelterSite~275): the tunnel under the 생활문화센터
        // spans the ramp's walk width between its side walls (x -84.45..-84.15 and -75.85..-75.55) from the back wall
        // (z 37.05..37.35) to the facade (z 46); the open ramp runs on to the street at z 54.
        public const float HoleX0 = -84.3f, HoleX1 = -75.7f, HoleZBack = 37.2f, HoleZMouth = 46f;

        /// <summary>The ground sheets to cut, by their path under the model (leaf last).</summary>
        static readonly string[][] Sheets = { new[] { "ground~1", "Mesh~10" }, new[] { "ground~1", "Group~2", "Mesh~4" } };

        // Canopy (layout frame): a slab over the open ramp from just past the boom arm (z 48.46..48.54, standing up to
        // y 8.4) to the street, above the sign (top 2.85), the facade ledge (2.92..3.08) and the height bar (2.65),
        // on posts standing on the parapet copings (x -84.61..-84.29 and -75.71..-75.39, top y 1.14).
        const float SlabX0 = -84.75f, SlabX1 = -75.25f, SlabZ0 = 48.9f, SlabZ1 = 54.3f, SlabY0 = 3.10f, SlabY1 = 3.22f;
        const float PostY0 = 1.14f, PostHalf = 0.06f;
        static readonly float[] PostX = { -84.45f, -75.55f }, PostZ = { 49.1f, 54.1f };

        const float LightScale = 1f / Mathf.PI; // three.js candela -> Unity intensity, as TownStreet
        /// <summary>The share of the car-park lights left on the battery circuit when the grid is gone.</summary>
        public const float BatteryShare = 0.35f;

        readonly List<(MeshFilter filter, Mesh original)> _cut = new();
        readonly List<(Light light, float baseIntensity)> _lights = new();
        float _level = -1;

        /// <summary>How many ground sheets got their hole (2 on the shipped model).</summary>
        public int SheetsCut => _cut.Count;
        public bool HasCanopy { get; private set; }

        /// <summary>The hole's rectangle in Unity world XZ (min, max).</summary>
        public static (float x0, float x1, float z0, float z1) HoleInUnity()
        {
            var a = LevelLayout.ToUnity(HoleX0, 0, HoleZBack);
            var b = LevelLayout.ToUnity(HoleX1, 0, HoleZMouth);
            return (Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.z, b.z));
        }

        /// <summary>The car-park light level: the indoor group, or the battery share of the emergency group.</summary>
        public static float LightLevel(float indoor, float emergency) =>
            Mathf.Max(LevelMaterials.EffectiveLevel(indoor), BatteryShare * LevelMaterials.EffectiveLevel(emergency));

        /// <summary>Builds everything under parent; made objects go to made (the caller destroys them after <see cref="Restore"/>).</summary>
        public void Build(Transform[] all, Transform parent, List<Object> made)
        {
            CutSheets(all, made);
            var root = new GameObject("RampMouthB").transform;
            root.SetParent(parent, false);
            AddLights(root);
            AddCanopy(all, root, made);
        }

        void CutSheets(Transform[] all, List<Object> made)
        {
            var (x0, x1, z0, z1) = HoleInUnity();
            foreach (var path in Sheets)
            {
                var t = Find(all, path);
                if (!t) { Debug.LogWarning($"[town] ramp B: no {string.Join("/", path)} in the model, its ground stays over the tunnel"); continue; }
                if (!t.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var src = mf.sharedMesh;
                if (src.name.EndsWith("_holed")) continue; // already cut (a second street on the same level)
                if (!src.isReadable) { Debug.LogWarning($"[town] ramp B: {src.name} is not readable, its ground stays over the tunnel"); continue; }
                var cut = GroundHole.Cut(src, t.localToWorldMatrix, x0, x1, z0, z1);
                if (!cut) continue;
                made.Add(cut);
                mf.sharedMesh = cut;
                _cut.Add((mf, src));
            }
        }

        /// <summary>Puts the model's own ground meshes back (the street goes before the level does).</summary>
        public void Restore()
        {
            foreach (var (mf, original) in _cut) if (mf && original) mf.sharedMesh = original;
            _cut.Clear();
        }

        /// <summary>The transform at the end of path (each name the parent of the next), or null.</summary>
        public static Transform Find(Transform[] all, string[] path)
        {
            foreach (var t in all)
            {
                if (!t || t.name != path[path.Length - 1]) continue;
                var p = t.parent;
                bool ok = true;
                for (int i = path.Length - 2; i >= 0 && ok; i--, p = p ? p.parent : null) ok = p && p.name == path[i];
                if (ok) return t;
            }
            return null;
        }

        void AddLights(Transform root)
        {
            // under the lamp strip (Mesh~296, x -80.7..-79.3, y 1.93, z 40.9..44.6), at the dark far end above the
            // floor's foot (y -2.9 at z 37), and under the canopy
            AddPoint(root, "TunnelLight", LevelLayout.ToUnity(-80f, 1.75f, 42.75f), new Color(0.86f, 0.92f, 1f), 9f, 8f);
            AddPoint(root, "TunnelFarLight", LevelLayout.ToUnity(-80f, 1.5f, 39.2f), new Color(0.86f, 0.92f, 1f), 6f, 3f);
            AddPoint(root, "CanopyLight", LevelLayout.ToUnity(-80f, 2.95f, 51.6f), new Color(1f, 0.93f, 0.82f), 6.5f, 4f);
        }

        void AddPoint(Transform root, string name, Vector3 at, Color color, float range, float candela)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.range = range;
            l.intensity = candela * LightScale; l.shadows = LightShadows.None;
            _lights.Add((l, candela * LightScale));
        }

        /// <summary>Follows the lit levels (per frame; cheap when nothing changed).</summary>
        public void SetLevel(float indoor, float emergency)
        {
            float level = LightLevel(indoor, emergency);
            if (Mathf.Abs(level - _level) < 1e-4f) return;
            _level = level;
            bool on = level > LevelMaterials.LitEpsilon;
            foreach (var (l, i) in _lights)
            {
                if (!l) continue;
                l.intensity = i * level;
                if (l.enabled != on) l.enabled = on;
            }
        }

        void AddCanopy(Transform[] all, Transform root, List<Object> made)
        {
            // the tunnel's own concrete (Mesh~295) for the slab, the parapet coping (Mesh~294) for the posts
            var slabMat = MaterialAt(all, new[] { "Group~276", "Mesh~295" });
            var postMat = MaterialAt(all, new[] { "Group~276", "Mesh~294" });
            if (!slabMat) { Debug.LogWarning("[town] ramp B: no tunnel material in the model, no canopy"); return; }
            if (!postMat) postMat = slabMat;

            var slab = new List<(Vector3 min, Vector3 max)> { Box(SlabX0, SlabX1, SlabY0, SlabY1, SlabZ0, SlabZ1) };
            var posts = new List<(Vector3 min, Vector3 max)>();
            foreach (var x in PostX)
                foreach (var z in PostZ)
                    posts.Add(Box(x - PostHalf, x + PostHalf, PostY0, SlabY0, z - PostHalf, z + PostHalf));

            Part(root, "CanopySlab", BoxMesh.Build(slab, "RampB_CanopySlab"), slabMat, made);
            Part(root, "CanopyPosts", BoxMesh.Build(posts, "RampB_CanopyPosts"), postMat, made);
            HasCanopy = true;
        }

        static (Vector3 min, Vector3 max) Box(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var a = LevelLayout.ToUnity(x0, y0, z0); var b = LevelLayout.ToUnity(x1, y1, z1);
            return (Vector3.Min(a, b), Vector3.Max(a, b));
        }

        static Material MaterialAt(Transform[] all, string[] path)
        {
            var t = Find(all, path);
            if (!t || !t.TryGetComponent<MeshRenderer>(out var r)) return null;
            return r.sharedMaterial;
        }

        static void Part(Transform root, string name, Mesh mesh, Material mat, List<Object> made)
        {
            made.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // the mesh is in world coordinates
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
        }
    }

    /// <summary>Axis-aligned boxes as one mesh with outward normals and UVs in metres along each face (as the model's).</summary>
    public static class BoxMesh
    {
        public static Mesh Build(IReadOnlyList<(Vector3 min, Vector3 max)> boxes, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (var (min, max) in boxes)
            {
                var c = (min + max) * 0.5f; var h = (max - min) * 0.5f;
                Face(c, h, Vector3.right, Vector3.forward, Vector3.up, v, n, uv, tris);
                Face(c, h, Vector3.left, Vector3.forward, Vector3.up, v, n, uv, tris);
                Face(c, h, Vector3.up, Vector3.right, Vector3.forward, v, n, uv, tris);
                Face(c, h, Vector3.down, Vector3.right, Vector3.forward, v, n, uv, tris);
                Face(c, h, Vector3.forward, Vector3.right, Vector3.up, v, n, uv, tris);
                Face(c, h, Vector3.back, Vector3.right, Vector3.up, v, n, uv, tris);
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>One face: normal axis nrm, in-plane axes u and w; winding chosen so the face looks along nrm.</summary>
        static void Face(Vector3 c, Vector3 h, Vector3 nrm, Vector3 u, Vector3 w, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            var fc = c + Vector3.Scale(nrm, h);
            var du = Vector3.Scale(u, h); var dw = Vector3.Scale(w, h);
            int b = v.Count;
            var p = new[] { fc - du - dw, fc - du + dw, fc + du + dw, fc + du - dw };
            foreach (var q in p)
            {
                v.Add(q); n.Add(nrm);
                uv.Add(new Vector2(Vector3.Dot(q, u), Vector3.Dot(q, w)));
            }
            // Unity's front face winds clockwise seen from the front: its Vector3.Cross normal points to the viewer
            bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), nrm) < 0;
            if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
            else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
        }
    }
}
