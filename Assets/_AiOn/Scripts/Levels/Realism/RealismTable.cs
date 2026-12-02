using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AiOn.Levels.Realism
{
    /// <summary>
    /// The realism pass's placement table for one level (Resources/Props/Realism/realism_&lt;level&gt;.json, written by
    /// Tools/props/extract_realism.py from the level model and layout). Pure; EditMode-tested.
    /// <list type="bullet">
    /// <item>hide: the level model's primitive prop meshes that a realistic model replaces, each named by its glTF material,
    /// triangle count and Unity-space bounds so a rebaked model can never lose an unrelated mesh;</item>
    /// <item>props: per model kind, one row [x, y, z, yaw, scale] in Unity coordinates (the model's front is +z, its origin
    /// the bottom centre), with an optional sixth element: the name of the level node the prop belongs to, so a story
    /// state that hides that node (the strike villa) hides the prop with it.</item>
    /// </list>
    /// </summary>
    public sealed class RealismTable
    {
        public sealed class HideRule
        {
            public string Kind, Material;
            /// <summary>The level node the mesh sits under, when a story state may hide it ("" otherwise); such a mesh is
            /// looked for among inactive renderers too.</summary>
            public string Parent = "";
            public int Triangles;
            public Vector3 Center, Size;

            /// <summary>
            /// True when a scene mesh is this rule's mesh: the same glTF material (runtime copies' suffixes ignored), the same
            /// triangle count and world bounds within a few centimetres of the exported ones.
            /// </summary>
            public bool Matches(string materialName, int triangles, Bounds worldBounds)
            {
                if (triangles != Triangles || KeyOf(materialName) != Material) return false;
                float tol = 0.25f + 0.01f * Size.magnitude;
                return (worldBounds.center - Center).magnitude < tol && (worldBounds.size - Size).magnitude < tol;
            }
        }

        public readonly struct Placement
        {
            public readonly Vector3 Position;
            public readonly float Yaw, Scale;
            /// <summary>The level node to parent the prop under ("" = the pass's own root).</summary>
            public readonly string Parent;
            public Placement(Vector3 position, float yaw, float scale, string parent = "")
            {
                Position = position; Yaw = yaw; Scale = scale; Parent = parent ?? "";
            }
            public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
            /// <summary>The model's front (+z) in the world.</summary>
            public Vector3 Front => Rotation * Vector3.forward;
        }

        public string Level = "";
        public int Version;
        public readonly List<HideRule> Hide = new();
        public readonly Dictionary<string, List<Placement>> Props = new();

        public int Count
        {
            get
            {
                int n = 0;
                foreach (var kv in Props) n += kv.Value.Count;
                return n;
            }
        }

        /// <summary>The glTF name of a material as the scene shows it (" (Instance)", " (state)" and the like dropped).</summary>
        public static string KeyOf(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return materialName ?? "";
            int cut = materialName.IndexOf(" (", StringComparison.Ordinal);
            return cut > 0 ? materialName.Substring(0, cut) : materialName;
        }

        public static RealismTable Parse(string json)
        {
            var t = new RealismTable();
            if (string.IsNullOrEmpty(json)) return t;
            var o = JObject.Parse(json);
            t.Level = (string)o["level"] ?? "";
            t.Version = (int?)o["version"] ?? 0;
            if (o["hide"] is JArray hide)
                foreach (var h in hide)
                    t.Hide.Add(new HideRule
                    {
                        Kind = (string)h["kind"] ?? "", Material = (string)h["material"] ?? "", Parent = (string)h["parent"] ?? "",
                        Triangles = (int?)h["triangles"] ?? -1,
                        Center = V3(h["center"]), Size = V3(h["size"]),
                    });
            if (o["props"] is JObject props)
                foreach (var p in props.Properties())
                {
                    var rows = new List<Placement>();
                    if (p.Value is JArray arr)
                        foreach (var r in arr)
                        {
                            if (r is not JArray a || a.Count < 5) continue;
                            var parent = a.Count > 5 && a[5].Type == JTokenType.String ? (string)a[5] : "";
                            rows.Add(new Placement(new Vector3((float)a[0], (float)a[1], (float)a[2]), (float)a[3], (float)a[4], parent));
                        }
                    t.Props[p.Name] = rows;
                }
            return t;
        }

        /// <summary>
        /// World bounds of a mesh's local bounds under a transform, computed the way Unity computes Renderer.bounds (the
        /// transformed box's axis-aligned hull). Unlike Renderer.bounds it works for a renderer whose GameObject is
        /// inactive (a story state hid it before the pass ran).
        /// </summary>
        public static Bounds WorldBounds(Bounds local, Matrix4x4 localToWorld)
        {
            var c = localToWorld.MultiplyPoint3x4(local.center);
            var e = local.extents;
            var ax = localToWorld.MultiplyVector(new Vector3(e.x, 0f, 0f));
            var ay = localToWorld.MultiplyVector(new Vector3(0f, e.y, 0f));
            var az = localToWorld.MultiplyVector(new Vector3(0f, 0f, e.z));
            var ext = new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, ext * 2f);
        }

        static Vector3 V3(JToken a) => a is JArray v && v.Count >= 3 ? new Vector3((float)v[0], (float)v[1], (float)v[2]) : Vector3.zero;

        /// <summary>The kinds whose hide rules this table has (a kind is hidden only when its model is there to replace it).</summary>
        public IEnumerable<string> HiddenKinds()
        {
            var seen = new HashSet<string>();
            foreach (var h in Hide)
                if (seen.Add(h.Kind)) yield return h.Kind;
        }

        /// <summary>The Resources path of a level's table and of a kind's prefab.</summary>
        public static string TablePath(string levelId) => "Props/Realism/realism_" + levelId;
        public static string PrefabPath(string kind) => "Props/Realism/" + kind;
    }
}
