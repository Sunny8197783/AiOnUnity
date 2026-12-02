// The extinguisher's hose as a real tube (it was a flat LineRenderer ribbon): a rubber tube rebuilt each frame along a
// cubic Bezier from the valve's fitting to the back of the nozzle in the left hand, leaving each end along its fitting
// and sagging under its own weight. Rings are framed by parallel transport, so the tube never twists or pinches when
// the view turns. One mesh, about 500 triangles, no allocation per frame.
using UnityEngine;

namespace AiOn.Story
{
    [DisallowMultipleComponent]
    public sealed class HoseMesh : MonoBehaviour
    {
        public const int Rings = 22, Sides = 10;
        /// <summary>The hose's outer radius (m): a 3.3 kg extinguisher's hose is about 2 cm across.</summary>
        public const float Radius = 0.0102f;

        Mesh _mesh;
        Vector3[] _v;
        Vector3[] _n;
        readonly Vector3[] _c = new Vector3[Rings + 1];

        public static HoseMesh Create(Transform parent, Material mat)
        {
            var go = new GameObject("Hose");
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HoseMesh>();
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            SafeMaterials.Apply(r, mat);
            r.receiveShadows = true;
            h.Build();
            return h;
        }

        void Build()
        {
            int vc = (Rings + 1) * (Sides + 1);
            _v = new Vector3[vc];
            _n = new Vector3[vc];
            var uv = new Vector2[vc];
            var tris = new int[Rings * Sides * 6];
            int k = 0;
            for (int i = 0; i <= Rings; i++)
                for (int j = 0; j <= Sides; j++)
                    uv[i * (Sides + 1) + j] = new Vector2(j / (float)Sides, i * 0.6f);
            for (int i = 0; i < Rings; i++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = i * (Sides + 1) + j, b = a + 1, c = a + Sides + 1, d = c + 1;
                    tris[k++] = a; tris[k++] = c; tris[k++] = b;
                    tris[k++] = b; tris[k++] = c; tris[k++] = d;
                }
            _mesh = new Mesh { name = "HoseTube" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v;
            _mesh.normals = _n;
            _mesh.uv = uv;
            _mesh.triangles = tris;
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        /// <summary>A point on the cubic Bezier p0..p3 at t (pure; tested).</summary>
        public static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1 - t;
            return u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
        }

        /// <summary>
        /// The two inner control points: out of each fitting along its own direction (d0 from the valve, d3 back out of
        /// the nozzle) by a share of the span, both pulled down by the sag (m) (pure; tested).
        /// </summary>
        public static (Vector3 p1, Vector3 p2) Controls(Vector3 p0, Vector3 d0, Vector3 p3, Vector3 d3, float sag)
        {
            float span = Vector3.Distance(p0, p3);
            float reach = Mathf.Clamp(span * 0.45f, 0.04f, 0.3f);
            var down = Vector3.down * Mathf.Max(0f, sag);
            return (p0 + d0.normalized * reach + down, p3 + d3.normalized * reach + down * 0.6f);
        }

        /// <summary>Lays the tube from p0 (leaving along d0) to p3 (arriving against d3) in world space.</summary>
        public void Lay(Vector3 p0, Vector3 d0, Vector3 p3, Vector3 d3, float sag)
        {
            if (_mesh == null) return;
            var (p1, p2) = Controls(p0, d0, p3, d3, sag);
            var inv = transform.worldToLocalMatrix;
            for (int i = 0; i <= Rings; i++) _c[i] = inv.MultiplyPoint3x4(Bezier(p0, p1, p2, p3, i / (float)Rings));
            // parallel transport: the first frame from the world's up, each next one turned only as far as the tube turns
            var t0 = (_c[1] - _c[0]).normalized;
            var nrm = Vector3.Cross(t0, inv.MultiplyVector(Vector3.up)).normalized;
            if (nrm.sqrMagnitude < 1e-6f) nrm = Vector3.Cross(t0, Vector3.right).normalized;
            var prevT = t0;
            for (int i = 0; i <= Rings; i++)
            {
                var tan = (i < Rings ? _c[i + 1] - _c[i] : _c[i] - _c[i - 1]).normalized;
                if (tan.sqrMagnitude < 1e-8f) tan = prevT;
                nrm = (Quaternion.FromToRotation(prevT, tan) * nrm).normalized;
                prevT = tan;
                var bin = Vector3.Cross(tan, nrm);
                for (int j = 0; j <= Sides; j++)
                {
                    float a = j / (float)Sides * Mathf.PI * 2f;
                    var dir = nrm * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    int idx = i * (Sides + 1) + j;
                    _v[idx] = _c[i] + dir * Radius;
                    _n[idx] = dir;
                }
            }
            _mesh.vertices = _v;
            _mesh.normals = _n;
            _mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }
}
