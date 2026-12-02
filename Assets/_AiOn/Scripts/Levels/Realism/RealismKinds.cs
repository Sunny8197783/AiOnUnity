using System.Collections.Generic;

namespace AiOn.Levels.Realism
{
    /// <summary>
    /// The realism models and how their prefabs are built (AiOn → Props → Build Realism Pass): the source .glb under
    /// Art/Props/Realism (nodes &lt;kind&gt;_lod0, _lod1 from Tools/props) and the LODGroup's screen-relative heights.
    /// Pure data; EditMode-tested against the placement tables.
    /// </summary>
    public static class RealismKinds
    {
        public sealed class Kind
        {
            public string Name, Source;
            /// <summary>Screen-relative transition heights, one per LOD; the last one is where the prop is culled.</summary>
            public float[] Lods;
            /// <summary>The near LOD casts a shadow. Off for thin or small rooftop clutter: 200 vent and aerial shadows on
            /// roofs nobody walks on cost a shadow-caster draw each for a few pixels.</summary>
            public bool Shadows = true;
            /// <summary>Far LODs cast a shadow too (only with <see cref="Shadows"/>): a 30 cm unit's shadow 40 m away is a few
            /// pixels of cost for nothing, so the condensers' far LOD casts none.</summary>
            public bool FarShadows;
            /// <summary>The lowest quality tier (QualityTiers) that gets this kind; below it the level keeps what it had
            /// (the primitives for a swapped kind, bare roofs for the rooftop clutter).</summary>
            public string MinTier = "low";
            /// <summary>The first LOD that joins the level's static batch. The condensers' near LOD stays out: 529 copies of
            /// 2.2k vertices would add ~55 MB of combined mesh for a LOD that is drawn only within a few metres.</summary>
            public int BatchFromLod;
            public string Credit;
        }

        public const string ArtDir = "Assets/_AiOn/Art/Props/Realism";
        public const string PrefabDir = "Assets/_AiOn/Resources/Props/Realism";

        public static readonly IReadOnlyList<Kind> All = new[]
        {
            // 450 condensers: the near LOD only within a few metres, the far one until a unit is a few pixels tall
            new Kind { Name = "ac_unit", Source = "exterior_aircon_unit", Lods = new[] { 0.06f, 0.006f }, BatchFromLod = 1, Credit = "Exterior Aircon Unit (Monsta3D), Poly Haven, CC0" },
            new Kind { Name = "hydrant", Source = "fire_hydrant", Lods = new[] { 0.008f }, FarShadows = true, Credit = "Fire Hydrant (Gonçalo Felício), Poly Haven, CC0" },
            new Kind { Name = "bench", Source = "modular_street_seating", Lods = new[] { 0.01f }, FarShadows = true, Credit = "Modular Street Seating (Stuart Attenborrow), Poly Haven, CC0" },
            new Kind { Name = "bin", Source = "metal_trash_can", Lods = new[] { 0.008f }, FarShadows = true, Credit = "Metal Trash Can (GurJas Studios), Poly Haven, CC0" },
            // rooftop clutter (Tools/props/make_rooftop.py, the project's own models): seen from the street and the aerial shots
            // rooftop clutter is extra detail, not a swap: from the medium tier up (the low tiers keep the bare roofs)
            new Kind { Name = "water_tank", Source = "", Lods = new[] { 0.004f }, MinTier = "medium", Credit = "project's own (Blender)" },
            new Kind { Name = "antenna", Source = "", Lods = new[] { 0.004f }, Shadows = false, MinTier = "medium", Credit = "project's own (Blender)" },
            new Kind { Name = "roof_vent", Source = "", Lods = new[] { 0.005f }, Shadows = false, MinTier = "medium", Credit = "project's own (Blender)" },
            // the lived-in Korean roof: a 장독대 of onggi jars against the parapet, a clothes rack with towels
            new Kind { Name = "jar_cluster", Source = "", Lods = new[] { 0.006f }, MinTier = "medium", Credit = "project's own (Blender)" },
            new Kind { Name = "drying_rack", Source = "", Lods = new[] { 0.006f }, Shadows = false, MinTier = "medium", Credit = "project's own (Blender)" },
        };

        public static Kind Find(string name)
        {
            foreach (var k in All)
                if (k.Name == name) return k;
            return null;
        }

        /// <summary>The pass runs from the low tier up; the lowest tier keeps the level model's merged primitives (a handful
        /// of draws instead of hundreds of props).</summary>
        public const string PassMinTier = "low";

        /// <summary>Does this tier get the pass at all, and this kind? A null or unknown tier counts as medium (the level
        /// opened on its own in the Editor, with no story host).</summary>
        public static bool PassAllowed(string tier) => AiOn.Settings.QualityTiers.Rank(tier) >= AiOn.Settings.QualityTiers.Rank(PassMinTier);
        public static bool AllowedAt(Kind k, string tier) =>
            k != null && PassAllowed(tier) && AiOn.Settings.QualityTiers.Rank(tier) >= AiOn.Settings.QualityTiers.Rank(k.MinTier);

        /// <summary>Shadow casting of LOD <paramref name="lod"/> of a kind.</summary>
        public static bool CastsShadow(Kind k, int lod) => k.Shadows && (lod == 0 || k.FarShadows);

        public static string GlbPath(string name) => $"{ArtDir}/{name}.glb";
        public static string PrefabAssetPath(string name) => $"{PrefabDir}/{name}.prefab";
    }
}
