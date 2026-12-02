using UnityEngine;

namespace AiOn.People
{
    /// <summary>
    /// Casting for people the story spawns one by one (UnityStoryHost.SpawnPerson, wrapped in a <see cref="UnityPerson"/>):
    /// cutscene extras asked for as "crowd" or by a crowd preset ("crowd3"), the guardian and the looter (bare "crowd"),
    /// and named crowd people outside cutscenes (the 203호 neighbour, a talk's stand-in). The host has no "crowd" prefab,
    /// so it hands over the first crowd prefab it has; the casting director then picks the avatar and this swaps the
    /// body: the chosen prefab's model (the child with the PersonAnimator) moves under the spawned root and the stand-in's
    /// model goes. Cutscene tables need no change.
    /// <list type="bullet">
    /// <item>While a cutscene runs (letterbox on), every crowd person is an extra of the shot: a crowd preset the table
    /// names only asks for a different face, so it is cast freely (keeping that avatar's sex). The tables name
    /// crowd1..6, the original six, which alone would never show the 14 newer avatars or any colourway.</item>
    /// <item>The guardian (spawned on the ring 1.43 m from the player, <see cref="CrowdCasting.IsCompanionSpot"/>) is the
    /// same person in every level: <see cref="CrowdCasting.CompanionLook"/>, reserved on the board.</item>
    /// <item>Outside cutscenes a named crowd person keeps its own look (the story's character); a bare "crowd" (the
    /// looter) is anyone nobody near wears.</item>
    /// </list>
    /// </summary>
    public static class CrowdSpawn
    {
        /// <summary>Casts and dresses a spawned crowd person where it stands. True when its model was replaced.</summary>
        public static bool Cast(GameObject root, string preset)
        {
            if (!root) return false;
            var board = CrowdWardrobe.Board;
            var t = root.transform;
            double x = t.position.x, z = -t.position.z;
            int seed = CrowdCasting.SeedAt(x, z, preset);
            var host = AiOn.Story.UnityStoryHost.Instance;
            bool any = preset == CrowdCasting.AnyCrowd;
            bool cine = AiOn.UI.GameHud.Cinematic;
            bool companion = any && host != null && CrowdCasting.IsCompanionSpot(x - host.PlayerX, z - host.PlayerZ);
            var kind = Classify(any, cine, companion);
            CrowdLook look;
            if (companion)
            {
                look = CrowdCasting.CompanionLook(board.Pool);
                // the wardrobe's board reserved it up front; a fallback board (six avatars, own clothes) does not give one
                // of its six looks up to a companion who may never come
                if (look.IsValid && look.Outfit > 0) board.Reserve(look);
            }
            else if (any) look = board.Cast(seed, x, z, CrowdCasting.Kind.Shot);
            else if (cine) look = board.CastShotNamed(preset, seed, x, z);
            else look = board.CastNamed(preset, seed, x, z);
            if (!look.IsValid) return false;

            var pa = root.GetComponentInChildren<PersonAnimator>(true);
            string current = pa ? pa.preset : null;
            bool swapped = false;
            if (look.Preset != current)
            {
                // explicit Unity truthiness: a deleted prefab is fake-null and `??` would not fall through to the host's
                var prefab = CrowdWardrobe.PrefabOf(look.Preset);
                if (!prefab) prefab = HostPrefab(look.Preset);
                if (prefab && SwapModel(root, prefab)) swapped = true;
                else
                {
                    // the chosen avatar is not available (no wardrobe yet): keep the stand-in, dressed as itself
                    var own = board.Find(current);
                    if (own == null) return false;
                    look = CrowdCasting.Dress(own, 0, seed);
                }
            }
            CrowdWardrobe.Apply(root, look);
            board.Add(look, kind,
                () => t ? (t.position.x, -t.position.z) : (0d, 0d),
                () => t != null,
                () => t != null && t.gameObject.activeInHierarchy);
            return swapped;
        }

        /// <summary>
        /// The board kind of a spawned crowd person: an extra of the cinematic shot (a bare "crowd", or any crowd person
        /// while the letterbox is on), or a named person (the guardian, a character outside cutscenes).
        /// </summary>
        public static CrowdCasting.Kind Classify(bool anyCrowd, bool cinematic, bool companion)
            => companion ? CrowdCasting.Kind.Named : anyCrowd || cinematic ? CrowdCasting.Kind.Shot : CrowdCasting.Kind.Named;

        static GameObject HostPrefab(string preset)
        {
            var host = AiOn.Story.UnityStoryHost.Instance;
            if (host == null || host.peoplePrefabs == null) return null;
            foreach (var p in host.peoplePrefabs) if (p && p.name == preset) return p;
            return null;
        }

        /// <summary>The prefab's model replaces the root's (local placement as in the prefab). False when the prefab has none.</summary>
        public static bool SwapModel(GameObject root, GameObject prefab)
        {
            var src = Object.Instantiate(prefab);
            var pa = src.GetComponentInChildren<PersonAnimator>(true);
            if (!pa) { Object.Destroy(src); return false; }
            var model = pa.transform;
            var old = root.GetComponentInChildren<PersonAnimator>(true);
            int index = old && old.transform.parent == root.transform ? old.transform.GetSiblingIndex() : 0;
            model.SetParent(root.transform, false);
            model.SetSiblingIndex(index);
            if (old)
            {
                // Destroy waits for the frame's end: out of the person and off first, so nothing finds the old body
                var og = old.gameObject;
                og.transform.SetParent(null, false);
                og.SetActive(false);
                Object.Destroy(og);
            }
            src.SetActive(false);
            Object.Destroy(src);
            return true;
        }
    }
}
