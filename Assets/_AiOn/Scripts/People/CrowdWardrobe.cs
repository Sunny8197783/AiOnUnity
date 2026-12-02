using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.People
{
    /// <summary>
    /// The crowd avatars and their variant materials, written by AiOn → Build People (PeopleBuilder.BuildWardrobe) to
    /// Resources/People/CrowdWardrobe.asset: each Tier.Crowd preset's prefab, its body material and the colourway
    /// materials (same textures but the body map: Tools/people-anim/outfits.py), and, for light-brown hair, a head
    /// material with the darkened scalp map and a hair-card material tinted by the same factor. The variants are shared
    /// material assets, never per-instance copies or property blocks, so the SRP batcher keeps every crowd member on the
    /// same shader variant. Also holds the running game's casting <see cref="Board"/> and applies a
    /// <see cref="CrowdLook"/> to an instance (<see cref="Apply"/>).
    /// </summary>
    public sealed class CrowdWardrobe : ScriptableObject
    {
        public const string ResourcePath = "People/CrowdWardrobe";

        [Serializable]
        public sealed class Avatar
        {
            public string preset;
            public GameObject prefab;
            [Tooltip("The avatar's own body material (outfit 0).")]
            public Material body;
            [Tooltip("Colourways 1..n: the body material with an outfits.py body map.")]
            public Material[] outfits = Array.Empty<Material>();
            public Material head, headDark, hair, hairDark;

            public int OutfitCount => 1 + (outfits?.Length ?? 0);
            public bool HasDarkHair => headDark || hairDark;
        }

        public List<Avatar> avatars = new();

        public Avatar Find(string preset)
        {
            foreach (var a in avatars) if (a != null && a.preset == preset) return a;
            return null;
        }

        /// <summary>The casting pool: every avatar with a prefab.</summary>
        public List<CrowdCasting.Avatar> Pool()
        {
            var list = new List<CrowdCasting.Avatar>();
            foreach (var a in avatars)
                if (a != null && a.prefab)
                    list.Add(new CrowdCasting.Avatar(a.preset, a.OutfitCount, a.HasDarkHair, RocketboxCast.ForPreset(a.preset)?.Female ?? false));
            return list;
        }

        static CrowdWardrobe _instance;
        static bool _loaded;
        static CrowdCasting.Board _board;
        static bool _boardFromWardrobe;

        /// <summary>The built wardrobe, or null before Build People made it (the crowd then casts crowd1..6 in their own clothes).</summary>
        public static CrowdWardrobe Instance
        {
            get
            {
                // `!_instance`, not `== null`: a deleted asset is a fake-null object. In the editor a missing wardrobe is
                // looked for again (Build People can make it in the same session); a player build loads once.
                if (!_instance && (!_loaded || Application.isEditor))
                {
                    _loaded = true;
                    _instance = Resources.Load<CrowdWardrobe>(ResourcePath);
                }
                return _instance ? _instance : null;
            }
        }

        /// <summary>Forgets the loaded wardrobe and the board (PeopleBuilder after it rewrote the asset).</summary>
        public static void Reload() => ResetStatics();

        /// <summary>
        /// Everyone cast in the loaded scenes (crowds, cutscene extras, named crowd people). Members leave when their body
        /// is destroyed, so a level change empties it by itself. The guardian's look is reserved on it for the session.
        /// A board made before the wardrobe existed (the fallback six) is replaced once the wardrobe is there.
        /// </summary>
        public static CrowdCasting.Board Board
        {
            get
            {
                var w = Instance;
                if (_board == null || (!_boardFromWardrobe && w))
                {
                    _boardFromWardrobe = w;
                    _board = new CrowdCasting.Board(w ? w.Pool() : FallbackPool());
                    // only with the colourways: reserving one of six own-clothes looks would leave the crowd five faces
                    if (w) _board.Reserve(CrowdCasting.CompanionLook(_board.Pool));
                }
                return _board;
            }
        }

        /// <summary>Without the wardrobe: the six original crowd prefabs (the ones the boot scene's list has), own clothes only.</summary>
        static List<CrowdCasting.Avatar> FallbackPool()
        {
            var list = new List<CrowdCasting.Avatar>();
            foreach (var e in RocketboxCast.Crowd)
                if (Array.IndexOf(RocketboxCast.ExtraCrowd, e.Preset) < 0) list.Add(new CrowdCasting.Avatar(e.Preset, 1, false, e.Female));
            return list;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; _loaded = false; _board = null; _boardFromWardrobe = false; } // enter play mode without a domain reload

        /// <summary>The prefab of a crowd preset (null, a real one, when the wardrobe, the avatar or its prefab is missing).</summary>
        public static GameObject PrefabOf(string preset)
        {
            var w = Instance;
            var p = w ? w.Find(preset)?.prefab : null;
            return p ? p : null; // a deleted prefab is fake-null: callers' `??` must fall through
        }

        /// <summary>
        /// Dresses an instance of the look's prefab: colourway and dark-hair materials swapped in by reference, and the
        /// model scaled by the look's height and build. Its gait correction follows the height (a taller body covers more
        /// ground per step, so its walk plays slower), and a <see cref="CastLook"/> on the root records the look.
        /// </summary>
        public static void Apply(GameObject root, in CrowdLook look)
        {
            if (!root || !look.IsValid) return;
            var tag = root.GetComponent<CastLook>();
            if (!tag) tag = root.AddComponent<CastLook>();
            var pa = root.GetComponentInChildren<PersonAnimator>(true);
            var model = pa ? pa.transform : null;
            if (!tag.hasBase && model)
            {
                tag.baseScale = model.localScale; tag.baseGait = pa.gaitScale; tag.hasBase = true;
            }
            tag.Set(look);

            var a = Instance ? Instance.Find(look.Preset) : null;
            if (a != null)
            {
                Material outfit = look.Outfit > 0 && a.outfits != null && look.Outfit <= a.outfits.Length ? a.outfits[look.Outfit - 1] : null;
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = smr.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (!m) continue;
                        Material want = null;
                        if (m == a.body || (a.outfits != null && Array.IndexOf(a.outfits, m) >= 0)) want = outfit ? outfit : a.body;
                        else if (m == a.head || (a.headDark && m == a.headDark)) want = look.DarkHair && a.headDark ? a.headDark : a.head;
                        else if (m == a.hair || (a.hairDark && m == a.hairDark)) want = look.DarkHair && a.hairDark ? a.hairDark : a.hair;
                        if (want && want != m) { mats[i] = want; changed = true; }
                    }
                    if (changed) smr.sharedMaterials = mats;
                }
            }
            if (model && tag.hasBase)
            {
                var s = tag.baseScale;
                model.localScale = new Vector3(s.x * look.Build, s.y * look.Height, s.z * look.Build);
                pa.SetGaitScale(tag.baseGait / Mathf.Max(0.5f, look.Height));
            }
        }
    }
}
