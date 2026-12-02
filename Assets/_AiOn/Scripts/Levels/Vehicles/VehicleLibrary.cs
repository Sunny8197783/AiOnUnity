using System.Collections.Generic;
using UnityEngine;

namespace AiOn.Levels.Vehicles
{
    /// <summary>
    /// The realistic vehicle prefabs and their shared materials (Resources/Vehicles, made by
    /// AiOn/Vehicles/Build Vehicle Prefabs from Art/Vehicles/*.fbx): loading, and spawning a vehicle with its paint, plate
    /// and lamps. When a prefab is missing (the builder has not run) Spawn returns null and the callers keep the original
    /// baked meshes, so the game never loses its cars.
    /// </summary>
    public static class VehicleLibrary
    {
        public const string Folder = "Vehicles/";
        static readonly Dictionary<string, Object> _cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _cache.Clear();

        static T Load<T>(string path) where T : Object
        {
            if (_cache.TryGetValue(path, out var o)) return o as T;
            var a = Resources.Load<T>(path);
            _cache[path] = a;
            return a;
        }

        public static GameObject Prefab(string model) => string.IsNullOrEmpty(model) ? null : Load<GameObject>(Folder + model);

        /// <summary>True when the prefab of a model is there (the builder has run).</summary>
        public static bool Has(string model) => Prefab(model);

        public static Material Material(string name) => Load<Material>(Folder + "Materials/" + name);

        /// <summary>The paint of a model (Paint/&lt;Model&gt;_&lt;HEX&gt;), white when that colour has no material.</summary>
        public static Material Paint(string model, string hex)
        {
            var m = Load<Material>(Folder + "Paint/" + model + "_" + VehicleLook.Hex(hex));
            return m ? m : Load<Material>(Folder + "Paint/" + model + "_F2F2EF");
        }

        public static Material Plate(int cell) => Material("Plate_" + Mathf.Clamp(cell, 0, 7));

        public static Material HeadLampMaterial(HeadLamp s) => Material("HeadLamp_" + s);

        public static Material TailLampMaterial(TailLamp s) => Material("TailLamp_" + s);

        public static Material BikeFrame(int i) => Material("BikeFrame_" + ((i % VehicleLook.BikeColours.Length) + VehicleLook.BikeColours.Length) % VehicleLook.BikeColours.Length);

        /// <summary>
        /// A vehicle of a model under parent at a world pose, with a seeded look: paint (hex, or the palette by seed),
        /// plate, lamps off. A missing prefab is replaced by its fallback (VehicleLook.Fallback: cars by the sedan, the basket
        /// bicycle by the plain one), so a partial builder run never leaves a hole where a car stood. Null only when neither
        /// prefab is there.
        /// </summary>
        public static VehicleRig Spawn(string model, Transform parent, Vector3 position, Quaternion rotation, int seed, string hex = null)
        {
            var prefab = Prefab(model);
            if (!prefab)
            {
                model = VehicleLook.Fallback(model);
                prefab = Prefab(model);
            }
            if (!prefab) return null;
            var go = Object.Instantiate(prefab, position, rotation, parent);
            go.name = model;
            var rig = go.GetComponent<VehicleRig>();
            if (!rig) rig = go.AddComponent<VehicleRig>();
            Dress(rig, model, seed, hex);
            return rig;
        }

        /// <summary>Paint, plate and lamps of a spawned vehicle.</summary>
        public static void Dress(VehicleRig rig, string model, int seed, string hex = null)
        {
            if (!rig) return;
            bool car = System.Array.IndexOf(VehicleLook.CarModels, model) >= 0;
            if (car)
            {
                rig.SetPaint(Paint(model, VehicleLook.PaintFor(model, hex ?? VehicleLook.PaletteHex(seed))));
                rig.SetPlate(Plate(VehicleLook.PlateFor(seed, false)));
            }
            else if (model == VehicleLook.Bus) rig.SetPlate(Plate(VehicleLook.PlateFor(seed, true)));
            else if (model == VehicleLook.Bicycle || model == VehicleLook.BicycleBasket) rig.SetPaint(BikeFrame(seed));
            else if (model == VehicleLook.Scooter) rig.SetPlate(Plate(VehicleLook.PlateFor(seed, false)));
            rig.SetLamps(HeadLamp.Off, TailLamp.Off);
        }
    }
}
