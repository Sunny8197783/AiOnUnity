using System;
using System.Collections.Generic;
using AiOn.Levels.Town;
using UnityEngine;

namespace AiOn.Levels.Vehicles
{
    /// <summary>A parked car found in a baked mesh: where it stands (Unity frame, on the ground) and which way its nose points.</summary>
    public readonly struct ParkedPose
    {
        public readonly Vector3 Centre;
        public readonly Vector3 Forward;
        public readonly float Length, Width;
        public ParkedPose(Vector3 c, Vector3 f, float length, float width) { Centre = c; Forward = f; Length = length; Width = width; }
    }

    /// <summary>
    /// Pure choices for the realistic vehicles (Tools/vehicles, Resources/Vehicles): which model stands in for the original's
    /// three procedural types, their paint and plates (seeded, so a street looks the same every visit), where the parked cars
    /// of a baked mesh stand, and wheel and brake-lamp arithmetic. No Unity objects: EditMode tests cover all of it.
    /// </summary>
    public static class VehicleLook
    {
        /// <summary>The car prefabs (Resources/Vehicles/&lt;name&gt;).</summary>
        public static readonly string[] CarModels = { "Sedan", "Hatch", "Suv", "Truck" };
        public const string Bus = "Bus", Bicycle = "Bicycle", BicycleBasket = "BicycleBasket", Scooter = "Scooter";

        /// <summary>Paints every car prefab has a material for (TownTraffic.Palette, uppercase hex without '#').</summary>
        public static IEnumerable<string> PaintHexes()
        {
            foreach (var (hex, _) in TownTraffic.Palette) yield return Hex(hex);
        }

        public static string Hex(string hex) => (hex ?? "").TrimStart('#').ToUpperInvariant();

        /// <summary>Frame colours of the bicycles (BikeFrame_&lt;i&gt; materials): navy, white, black, mint, red.</summary>
        public static readonly string[] BikeColours = { "1E3550", "E8E8E4", "1A1A1C", "7FB8A4", "8E2024" };

        /// <summary>
        /// The model for a car of the original's types: a third of the 'sedan' slots are compact hatchbacks (a Korean street
        /// has plenty), 'suv' is the compact SUV, 'truck' the 1-ton cab-over. Unknown types fall back to the sedan.
        /// </summary>
        public static string ModelFor(string type, int seed)
        {
            switch (type)
            {
                case "suv": return "Suv";
                case "truck": return "Truck";
                default: return Mod(Mix(seed, 7), 3) == 0 ? "Hatch" : "Sedan";
            }
        }

        /// <summary>The PC quality level's LOD bias (ProjectSettings/QualitySettings.asset) and the player camera's FOV (PlayerSetup).</summary>
        public const float PcLodBias = 2f, PlayerFov = 70f;

        /// <summary>
        /// The LODGroup transition height (screen fraction) at which an object of `size` metres switches at `metres` away:
        /// Unity compares size * lodBias / (2 d tan(fov / 2)) with the threshold, so a threshold written as a plain number
        /// silently means a distance lodBias times longer than it reads. VehicleBuilder states its LODs in metres through this.
        /// </summary>
        public static float LodHeight(float size, float metres, float lodBias = PcLodBias, float fovDeg = PlayerFov) =>
            size * lodBias / (2f * Mathf.Max(0.01f, metres) * Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad));

        /// <summary>The distance (metres) at which a LOD threshold height takes effect (the inverse of LodHeight).</summary>
        public static float LodDistance(float size, float height, float lodBias = PcLodBias, float fovDeg = PlayerFov) =>
            size * lodBias / (2f * Mathf.Max(1e-5f, height) * Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad));

        /// <summary>
        /// The model to try when a prefab is missing (a partial builder run, a model that failed to import): any car falls
        /// back to the sedan, the basket bicycle to the plain one. Null when there is nothing to fall back to.
        /// </summary>
        public static string Fallback(string model)
        {
            if (model == BicycleBasket) return Bicycle;
            if (model != "Sedan" && Array.IndexOf(CarModels, model) >= 0) return "Sedan";
            return null;
        }

        /// <summary>
        /// The paint a model gets for a palette colour: 1-ton trucks are nearly all white, silver or blue in Korea, so the
        /// darker and coloured paints of the palette become white on a truck.
        /// </summary>
        public static string PaintFor(string model, string hex)
        {
            var h = Hex(hex);
            if (model == "Truck" && h != "F2F2EF" && h != "C4C7CA" && h != "1F2F4F" && h != "8D9196") return "F2F2EF";
            foreach (var p in PaintHexes()) if (p == h) return h;
            return "F2F2EF";
        }

        /// <summary>A palette colour drawn by weight (white, silver, black and grey dominate, as on Korean streets).</summary>
        public static string PaletteHex(int seed)
        {
            double sum = 0;
            foreach (var p in TownTraffic.Palette) sum += p.w;
            double r = Mod(Mix(seed, 13), 100000) / 100000.0 * sum;
            foreach (var p in TownTraffic.Palette) if ((r -= p.w) <= 0) return Hex(p.hex);
            return Hex(TownTraffic.Palette[0].hex);
        }

        /// <summary>The plate cell (0..7 of T_Plates): the yellow commercial plate (7) for the bus, a white one otherwise.</summary>
        public static int PlateFor(int seed, bool commercial) => commercial ? 7 : Mod(Mix(seed, 29), 7);

        /// <summary>A seed from a position, so the same parked car keeps its look between visits.</summary>
        public static int SeedAt(float x, float z, int salt = 0) => Mix(Mathf.RoundToInt(x * 10) * 73856093 ^ Mathf.RoundToInt(z * 10) * 19349663, salt);

        /// <summary>Degrees a wheel of radius r turns over a distance (positive = rolling forward).</summary>
        public static float SpinDegrees(float metres, float radius) => radius > 1e-4f ? metres / radius * Mathf.Rad2Deg : 0f;

        /// <summary>
        /// Brake lamps: on while slowing harder than coasting (0.6 m/s²) or standing (under 0.3 m/s, as at a red light),
        /// off while cruising or pulling away.
        /// </summary>
        public static bool Braking(double vBefore, double vNow, double dt)
        {
            if (vNow < 0.3) return true;
            return dt > 1e-6 && (vBefore - vNow) / dt > 0.6;
        }

        /// <summary>
        /// The parked cars of one baked mesh (cars merged one after another, perCar vertices each): each block's centre on
        /// the ground, its long axis, and which end is the nose - the cabin glass sits behind the middle of a sedan or SUV
        /// (cabFront false) and over the front of a cab-over truck (cabFront true). clearance: how high the body's lowest
        /// vertex sits above the ground (the pose's y is the ground under the car).
        /// </summary>
        public static List<ParkedPose> SplitParked(IReadOnlyList<Vector3> body, int perCar, IReadOnlyList<Vector3> glass, int perGlass, bool cabFront, float clearance = 0f)
        {
            var list = new List<ParkedPose>();
            if (body == null || perCar <= 0 || body.Count < perCar) return list;
            int k = body.Count / perCar;
            bool hasGlass = glass != null && perGlass > 0 && glass.Count >= perGlass * k;
            for (int b = 0; b < k; b++)
            {
                Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
                for (int i = b * perCar; i < (b + 1) * perCar; i++) { lo = Vector3.Min(lo, body[i]); hi = Vector3.Max(hi, body[i]); }
                var c = (lo + hi) * 0.5f;
                // principal axis of the block in x/z
                double sxx = 0, szz = 0, sxz = 0;
                for (int i = b * perCar; i < (b + 1) * perCar; i++)
                {
                    double dx = body[i].x - c.x, dz = body[i].z - c.z;
                    sxx += dx * dx; szz += dz * dz; sxz += dx * dz;
                }
                double ang = 0.5 * Math.Atan2(2 * sxz, sxx - szz);
                var axis = new Vector3((float)Math.Cos(ang), 0, (float)Math.Sin(ang));
                var side = new Vector3(-axis.z, 0, axis.x);
                float a0 = float.MaxValue, a1 = float.MinValue, s0 = float.MaxValue, s1 = float.MinValue;
                for (int i = b * perCar; i < (b + 1) * perCar; i++)
                {
                    var d = body[i] - c; d.y = 0;
                    float a = Vector3.Dot(d, axis), s = Vector3.Dot(d, side);
                    a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); s0 = Mathf.Min(s0, s); s1 = Mathf.Max(s1, s);
                }
                var mid = c + axis * ((a0 + a1) * 0.5f) + side * ((s0 + s1) * 0.5f);
                var fwd = axis;
                if (hasGlass)
                {
                    var g = Vector3.zero;
                    for (int i = b * perGlass; i < (b + 1) * perGlass; i++) g += glass[i];
                    g /= perGlass;
                    float off = Vector3.Dot(new Vector3(g.x - mid.x, 0, g.z - mid.z), axis);
                    // the glass leans to the rear of a car, to the front of a cab-over
                    if ((off > 0) != cabFront) fwd = -axis;
                }
                list.Add(new ParkedPose(new Vector3(mid.x, lo.y - clearance, mid.z), fwd, a1 - a0, s1 - s0));
            }
            return list;
        }

        /// <summary>
        /// The number of vertices one car of a type has in the baked meshes: the moving pool's mesh holds k cars, found the
        /// way TownStreet splits it (TownStreet.InstanceCount).
        /// </summary>
        public static int PerCar(int vertexCount, int k) => k > 0 && vertexCount % k == 0 ? vertexCount / k : 0;

        static int Mix(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (int)(h & 0x7FFFFFFF);
            }
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;
    }
}
