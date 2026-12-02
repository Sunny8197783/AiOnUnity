using System;
using System.Collections.Generic;
using AiOn.Levels.Town;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiOn.Levels.Vehicles
{
    /// <summary>
    /// The parked vehicles of the levels, swapped for the realistic prefabs (Resources/Vehicles):
    /// <list type="bullet">
    /// <item>the town's parked cars (town.glb "car:{type}:{part}:parked:{cell}", several cars merged per mesh): each car's
    /// pose is read from its vertices (VehicleLook.SplitParked), a seeded model and paint stand there, and the baked mesh is
    /// hidden; the layout's 'car' solids keep blocking the player as before;</item>
    /// <item>the bicycles in the five racks (the original's toy bikes are hidden) and a delivery scooter at the
    /// convenience store's curb (with its own collider);</item>
    /// <item>the shelter's underground car park ("shelter:car:{part}"), through a scene-load hook.</item>
    /// </list>
    /// Anything missing (no prefab built, a mesh not readable) leaves the original meshes as they are.
    /// </summary>
    public static class StreetVehicles
    {
        /// <summary>Vertices per car in the original's baked meshes (levels/vehicle-geo.js, one car each): body, glass.</summary>
        public static readonly IReadOnlyDictionary<string, (int body, int glass, float clearance)> Baked =
            new Dictionary<string, (int, int, float)>
            {
                ["sedan"] = (1212, 96, 0.27f),
                ["suv"] = (1176, 96, 0.35f),
                ["truck"] = (1104, 54, 0.37f),
            };

        static readonly string[] Parts = { "body", "glass", "dark", "lamp" };

        /// <summary>
        /// The racks' bicycles (town.glb props, original frame: x, z, nose direction fx, fz). They lean into the rack facing
        /// the building, as the baked toy bikes did.
        /// </summary>
        public static readonly (double x, double z, double fx, double fz)[] Bikes =
        {
            (30.61, 11.35, 0, 1), (31.33, 11.35, 0, 1), (32.11, 11.35, 0, 1),
            (-5.50, 11.15, 0, 1), (-4.72, 11.15, 0, 1),
            (64.65, 27.37, 1, 0), (64.65, 28.15, 1, 0), (64.65, 28.91, 1, 0), (64.65, 29.63, 1, 0),
            (-62.00, 13.55, 0, 1), (-61.27, 13.55, 0, 1),
            (15.80, -9.25, 0, -1), (16.56, -9.25, 0, -1),
        };

        /// <summary>The delivery scooter at the convenience store's curb (original frame), nose east along 연무로.</summary>
        public static readonly (double x, double z, double fx, double fz) ShopScooter = (42.6, 7.0, 1, 0);

        /// <summary>The baked toy bikes: the props meshes whose vertex counts are the bikes' frames and wheels.</summary>
        public static readonly int[] BakedBikeVertexCounts = { 7956, 20592 };

        /// <summary>A node name without the export's "~index" suffix.</summary>
        public static string BaseName(string name)
        {
            int t = name.IndexOf('~');
            return t > 0 ? name.Substring(0, t) : name;
        }

        /// <summary>
        /// "car:sedan:body:parked:0,-1" -> ("sedan", "body", "0,-1"); "shelter:car:body" -> ("sedan", "body", "shelter").
        /// Null for any other name.
        /// </summary>
        public static (string type, string part, string cell)? ParseParked(string name)
        {
            var n = BaseName(name ?? "");
            var p = n.Split(':');
            if (p.Length == 5 && p[0] == "car" && p[3] == "parked" && Baked.ContainsKey(p[1]) && Array.IndexOf(Parts, p[2]) >= 0) return (p[1], p[2], p[4]);
            if (p.Length == 3 && p[0] == "shelter" && p[1] == "car" && Array.IndexOf(Parts, p[2]) >= 0) return ("sedan", p[2], "shelter");
            return null;
        }

        static Vector3[] World(MeshFilter mf)
        {
            var local = mf.sharedMesh.vertices;
            var M = mf.transform.localToWorldMatrix;
            var w = new Vector3[local.Length];
            for (int i = 0; i < local.Length; i++) w[i] = M.MultiplyPoint3x4(local[i]);
            return w;
        }

        /// <summary>
        /// Swaps every parked car under the given transforms for a prefab. perBody / perGlass override the vertex counts per
        /// type (the town measures them on its moving pool). Returns the number of cars placed.
        /// </summary>
        public static int ReplaceParked(IEnumerable<Transform> all, Transform parent, IReadOnlyDictionary<string, (int body, int glass)> measured = null, bool shelterMix = false)
        {
            if (!VehicleLibrary.Has("Sedan")) return 0;
            var groups = new Dictionary<string, Dictionary<string, MeshFilter>>(); // type|cell -> part -> filter
            foreach (var t in all)
            {
                if (!t) continue;
                var pp = ParseParked(t.name);
                if (pp == null || !t.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var key = pp.Value.type + "|" + pp.Value.cell;
                if (!groups.TryGetValue(key, out var g)) groups[key] = g = new Dictionary<string, MeshFilter>();
                g[pp.Value.part] = mf;
            }
            int placed = 0;
            foreach (var kv in groups)
            {
                var type = kv.Key.Split('|')[0];
                var g = kv.Value;
                if (!g.TryGetValue("body", out var body) || !body.sharedMesh.isReadable)
                {
                    if (body) Debug.LogWarning($"[vehicles] {body.name}: mesh not readable; the baked parked cars stay");
                    continue;
                }
                var (pb, pg, clear) = Baked[type];
                if (measured != null && measured.TryGetValue(type, out var m) && m.body > 0) { pb = m.body; pg = m.glass; }
                if (body.sharedMesh.vertexCount % pb != 0) { Debug.LogWarning($"[vehicles] {body.name}: {body.sharedMesh.vertexCount} vertices is not a whole number of cars ({pb}); left as baked"); continue; }
                Vector3[] glass = g.TryGetValue("glass", out var gm) && gm.sharedMesh.isReadable ? World(gm) : null;
                var poses = VehicleLook.SplitParked(World(body), pb, glass, pg, type == "truck", clear);
                if (poses.Count == 0) continue;
                int n = 0;
                var spawned = new List<GameObject>(poses.Count);
                foreach (var pose in poses)
                {
                    int seed = VehicleLook.SeedAt(pose.Centre.x, pose.Centre.z);
                    string model = VehicleLook.ModelFor(type, seed);
                    // the shelter's car park is all sedans in the original: mix in the other cars a garage would hold
                    if (shelterMix) model = new[] { "Sedan", "Suv", "Hatch", "Sedan" }[seed % 4];
                    var rig = VehicleLibrary.Spawn(model, parent, pose.Centre, Quaternion.LookRotation(pose.Forward, Vector3.up), seed);
                    if (rig) { rig.gameObject.name = $"Parked_{type}_{kv.Key.Split('|')[1]}_{n}"; n++; spawned.Add(rig.gameObject); }
                }
                if (n < poses.Count)
                {   // the baked mesh holds the whole cell: hiding it for a partly replaced cell would leave empty bays
                    foreach (var go in spawned) UnityEngine.Object.Destroy(go);
                    continue;
                }
                placed += n;
                foreach (var part in Parts)
                    if (g.TryGetValue(part, out var f) && f.TryGetComponent<MeshRenderer>(out var r)) r.enabled = false;
            }
            return placed;
        }

        /// <summary>Hides the baked toy bikes and stands real ones in the racks; places the store's delivery scooter.</summary>
        /// <param name="height">Walk height (original frame x, z -> y).</param>
        public static int PlaceBikesAndScooter(IEnumerable<Transform> all, Transform parent, Func<double, double, double> height)
        {
            int placed = 0;
            if (VehicleLibrary.Has(VehicleLook.Bicycle))
            {
                foreach (var t in all)
                {
                    if (!t || !t.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh || !t.TryGetComponent<MeshRenderer>(out var r)) continue;
                    if (Array.IndexOf(BakedBikeVertexCounts, mf.sharedMesh.vertexCount) < 0 || !BaseName(t.name).StartsWith("Mesh")) continue;
                    // the toy bikes' meshes lie within the racks' band of the town (x -65..68, z -10..31 original)
                    var c = r.bounds.center;
                    if (c.x < -70 || c.x > 75 || -c.z < -15 || -c.z > 35) continue;
                    r.enabled = false;
                }
                for (int i = 0; i < Bikes.Length; i++)
                {
                    var (x, z, fx, fz) = Bikes[i];
                    int seed = VehicleLook.SeedAt((float)x, (float)z, 5);
                    string model = seed % 5 < 2 ? VehicleLook.BicycleBasket : VehicleLook.Bicycle;
                    // a little disorder: bikes in a rack are never quite parallel
                    float jitter = (seed % 9 - 4) * 1.2f;
                    var fwd = Quaternion.Euler(0, jitter, 0) * new Vector3((float)fx, 0, -(float)fz);
                    double y = height != null ? height(x, z) : 0.12;
                    var rig = VehicleLibrary.Spawn(model, parent, new Vector3((float)x, (float)y, -(float)z), Quaternion.LookRotation(fwd, Vector3.up), seed);
                    if (rig) { rig.name = $"Bike_{i}"; placed++; }
                }
            }
            if (VehicleLibrary.Has(VehicleLook.Scooter))
            {
                var (x, z, fx, fz) = ShopScooter;
                double y = height != null ? height(x, z) : 0.12;
                var rig = VehicleLibrary.Spawn(VehicleLook.Scooter, parent, new Vector3((float)x, (float)y, -(float)z), Quaternion.LookRotation(new Vector3((float)fx, 0, -(float)fz)), 42);
                if (rig)
                {
                    rig.name = "DeliveryScooter";
                    var col = rig.gameObject.AddComponent<BoxCollider>(); // players must not walk through it
                    col.center = new Vector3(0, 0.6f, 0);
                    col.size = new Vector3(0.75f, 1.2f, 1.95f);
                    placed++;
                }
            }
            return placed;
        }

        // ---------------------------------------------------------------- shelter car park

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) OnSceneLoaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Level_shelter" || root.transform.Find("ShelterCars")) continue;
                try
                {
                    var holder = new GameObject("ShelterCars").transform;
                    holder.SetParent(root.transform, false);
                    int n = ReplaceParked(root.GetComponentsInChildren<Transform>(true), holder, null, shelterMix: true);
                    if (n == 0) UnityEngine.Object.Destroy(holder.gameObject);
                }
                catch (Exception e) { Debug.LogException(e); } // cosmetic: the car park keeps its baked cars
            }
        }
    }
}
