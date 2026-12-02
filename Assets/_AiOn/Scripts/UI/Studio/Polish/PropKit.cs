// The minigame props made in Blender for workstream minigames-a (Tools/minigames-a/build_models.py: the AED, its pad,
// the front door's lever, digital lock and viewer), shipped as .glb under Resources/Minigames/A and imported by glTFast.
// A studio takes a copy into its set: colliders and scripts stripped, its renderers on the studio layers, and every part
// given one of the studio's own URP materials by the part's name (the names are the Blender object names, an interface
// with that script), so the props are lit and graded like the rest of the set and their glTF materials never show.
// Null when the model is missing (EditMode, or before the integrator's import): the studio then keeps its old parts.
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.UI.Studio.Polish
{
    public static class PropKit
    {
        /// <summary>The Resources paths (under Resources/Minigames/A).</summary>
        public const string Aed = "Minigames/A/Aed", Pad = "Minigames/A/AedPad", Door = "Minigames/A/DoorHardware", Backpack = "Minigames/A/Backpack";

        /// <summary>The prefab at <paramref name="path"/>, or null (no model, or not imported yet).</summary>
        public static GameObject Load(string path)
        {
            try { return Resources.Load<GameObject>(path); }
            catch { return null; }
        }

        /// <summary>
        /// A copy of <paramref name="prefab"/> (or of its child <paramref name="part"/>) in the studio under
        /// <paramref name="parent"/>, its parts dressed by <paramref name="dress"/> (part name to material; parts it has no
        /// entry for keep a neutral grey). Null when the prefab or the part is missing.
        /// </summary>
        public static GameObject Place(MiniStudio s, GameObject prefab, string part, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale,
            IReadOnlyDictionary<string, Material> dress, Material fallback)
        {
            if (!prefab || s == null) return null;
            var src = prefab.transform;
            if (!string.IsNullOrEmpty(part))
            {
                src = Find(prefab.transform, part);
                if (!src) return null;
            }
            var go = Object.Instantiate(src.gameObject, parent ? parent : s.Set, false);
            go.name = string.IsNullOrEmpty(part) ? prefab.name : part;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m = MaterialFor(r.gameObject.name, dress);
                if (!m) m = fallback; // Unity null test, not `??` (a destroyed material is a fake null)
                if (!m) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
            s.Take(go);
            return go;
        }

        /// <summary>
        /// The material for a part: its exact name, else the name without glTF's ".001"-style suffix, else the longest
        /// dress key the name starts with (so "PowerRing" can share "Power..." only when asked to).
        /// </summary>
        public static Material MaterialFor(string partName, IReadOnlyDictionary<string, Material> dress)
        {
            if (dress == null || string.IsNullOrEmpty(partName)) return null;
            if (dress.TryGetValue(partName, out var m)) return m;
            var bare = Bare(partName);
            if (dress.TryGetValue(bare, out m)) return m;
            return null;
        }

        /// <summary>A name without a trailing ".NNN" (Blender's and glTF's duplicate suffix).</summary>
        public static string Bare(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            int dot = name.LastIndexOf('.');
            if (dot <= 0 || dot == name.Length - 1) return name;
            for (int i = dot + 1; i < name.Length; i++) if (!char.IsDigit(name[i])) return name;
            return name.Substring(0, dot);
        }

        /// <summary>The first descendant named <paramref name="name"/> (bare names compared), breadth first.</summary>
        public static Transform Find(Transform root, string name)
        {
            if (!root) return null;
            var q = new Queue<Transform>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var t = q.Dequeue();
                if (t.name == name || Bare(t.name) == name) return t;
                for (int i = 0; i < t.childCount; i++) q.Enqueue(t.GetChild(i));
            }
            return null;
        }
    }
}
