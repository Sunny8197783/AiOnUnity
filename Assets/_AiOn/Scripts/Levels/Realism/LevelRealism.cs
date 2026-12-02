using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AiOn.Levels.Realism
{
    /// <summary>
    /// The realism pass at run time ("소품 사실화"): swaps the level model's primitive street props (outdoor AC condensers on
    /// the ground and on the villa walls, hydrants, park benches and bins) for photo-scanned CC0 models, and adds rooftop
    /// clutter, from the level's placement table (<see cref="RealismTable"/>). A kind's primitive mesh is hidden only when
    /// its replacement prefab exists (AiOn → Props → Build Realism Pass makes them) and the mesh is exactly the exported
    /// one, so a missing asset leaves the level as it was rather than with holes. Nothing gets a collider: every swapped
    /// prop stands inside the layout's own solid box (the invisible collision the level already has), and the rooftop
    /// clutter is out of reach.
    /// <para>Cost: about 800 props replace 7 merged meshes, so the pass follows the quality tier (the lowest tier keeps
    /// the primitives, the rooftop clutter starts at medium; <see cref="RealismKinds"/>) and, once every prop stands, the
    /// props are static-batched (levels load in single mode and never move; the props share the glTF materials). The
    /// condensers' near LOD stays out of the batch (its vertex copies would cost ~55 MB for a LOD drawn only up close),
    /// and so do props that belong to a level node a story state can hide.</para>
    /// Added to every level by <see cref="AiOn.Rendering.LevelDecals"/>.
    /// </summary>
    public sealed class LevelRealism : MonoBehaviour
    {
        /// <summary>Set false to keep the original primitives (A/B checks).</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>Props placed, primitive meshes hidden and renderers static-batched in this level (for checks).</summary>
        public int Placed { get; private set; }
        public int HiddenMeshes { get; private set; }
        public int Batched { get; private set; }
        public string LevelId { get; private set; }
        /// <summary>The quality tier the pass was built for (it is not rebuilt when the governor steps down mid-level; the
        /// next level load follows the new tier).</summary>
        public string Tier { get; private set; }
        readonly List<Renderer> _hidden = new();
        readonly List<GameObject> _parented = new();
        Transform _root;

        public static LevelRealism Attach(GameObject host)
        {
            if (!host) return null;
            var r = host.GetComponent<LevelRealism>();
            return r ? r : host.AddComponent<LevelRealism>();
        }

        static string CurrentTier()
        {
            var host = AiOn.Story.UnityStoryHost.Instance;
            return host && host.TryGetComponent(out AiOn.Settings.HostSettings s) ? s.Tier : null;
        }

        void Start()
        {
            if (!Enabled) return;
            Tier = CurrentTier();
            if (!RealismKinds.PassAllowed(Tier)) return;
            LevelId = gameObject.scene.name.ToLowerInvariant();
            var ta = Resources.Load<TextAsset>(RealismTable.TablePath(LevelId));
            if (!ta) return;
            var table = RealismTable.Parse(ta.text);
            var prefabs = new Dictionary<string, GameObject>();
            foreach (var kind in table.Props.Keys)
            {
                // a kind this tier does not get keeps what the level had (its hide rules are skipped with it)
                if (!RealismKinds.AllowedAt(RealismKinds.Find(kind), Tier)) continue;
                var p = Resources.Load<GameObject>(RealismTable.PrefabPath(kind));
                if (p) prefabs[kind] = p;
                else Debug.LogWarning($"[AiOn] Realism: no prefab Resources/{RealismTable.PrefabPath(kind)} (run AiOn/Props/Build Realism Pass); {LevelId} keeps its {kind} primitives");
            }
            if (prefabs.Count == 0) return;
            var nodes = Nodes(table);
            Hide(table, prefabs);
            Place(table, prefabs, nodes);
            Batch();
        }

        /// <summary>The level nodes the table names as parents (found by name, inactive ones included: the story state
        /// may have hidden the strike villa before this level's pass ran).</summary>
        Dictionary<string, Transform> Nodes(RealismTable table)
        {
            var wanted = new HashSet<string>();
            foreach (var h in table.Hide) if (h.Parent.Length > 0) wanted.Add(h.Parent);
            foreach (var kv in table.Props)
                foreach (var p in kv.Value) if (p.Parent.Length > 0) wanted.Add(p.Parent);
            var found = new Dictionary<string, Transform>();
            if (wanted.Count == 0) return found;
            foreach (var go in gameObject.scene.GetRootGameObjects())
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (wanted.Contains(t.name) && !found.ContainsKey(t.name)) found[t.name] = t;
            foreach (var n in wanted)
                if (!found.ContainsKey(n)) Debug.LogWarning($"[AiOn] Realism: {LevelId} has no node '{n}'; its props are left out");
            return found;
        }

        /// <summary>Hides the primitive meshes whose replacements are here (forceRenderingOff: state code that toggles
        /// renderer.enabled or the GameObject cannot bring them back by accident). Active renderers are matched first so
        /// an inactive look-alike can never take a rule from the mesh the player sees.</summary>
        void Hide(RealismTable table, Dictionary<string, GameObject> prefabs)
        {
            var rules = table.Hide.FindAll(h => prefabs.ContainsKey(h.Kind));
            if (rules.Count == 0) return;
            var done = new bool[rules.Count];
            var candidates = new List<MeshRenderer>();
            var inactive = new List<MeshRenderer>();
            foreach (var go in gameObject.scene.GetRootGameObjects())
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    (r.gameObject.activeInHierarchy ? candidates : inactive).Add(r);
            candidates.AddRange(inactive);
            foreach (var r in candidates)
            {
                if (!r.TryGetComponent(out MeshFilter mf) || !mf.sharedMesh) continue;
                var mat = r.sharedMaterial;
                if (!mat) continue;
                int tris = Triangles(mf.sharedMesh);
                var bounds = RealismTable.WorldBounds(mf.sharedMesh.bounds, r.transform.localToWorldMatrix);
                for (int i = 0; i < rules.Count; i++)
                {
                    if (done[i] || !rules[i].Matches(mat.name, tris, bounds)) continue;
                    r.forceRenderingOff = true;
                    _hidden.Add(r);
                    done[i] = true;
                    break;
                }
            }
            HiddenMeshes = _hidden.Count;
            for (int i = 0; i < rules.Count; i++)
                if (!done[i]) Debug.LogWarning($"[AiOn] Realism: {LevelId} has no mesh {rules[i].Material} with {rules[i].Triangles} triangles; its {rules[i].Kind} primitives stay");
        }

        /// <summary>Triangles of a mesh without reading its data (imported level meshes are not readable).</summary>
        public static int Triangles(Mesh m)
        {
            long n = 0;
            for (int s = 0; s < m.subMeshCount; s++)
                if (m.GetTopology(s) == MeshTopology.Triangles) n += m.GetIndexCount(s);
            return (int)(n / 3);
        }

        void Place(RealismTable table, Dictionary<string, GameObject> prefabs, Dictionary<string, Transform> nodes)
        {
            var rootGo = new GameObject("Realism");
            SceneManager.MoveGameObjectToScene(rootGo, gameObject.scene);
            _root = rootGo.transform;
            foreach (var kv in table.Props)
            {
                if (!prefabs.TryGetValue(kv.Key, out var prefab)) continue;
                var group = new GameObject(kv.Key).transform;
                group.SetParent(_root, false);
                int i = 0;
                foreach (var p in kv.Value)
                {
                    Transform node = null;
                    if (p.Parent.Length > 0 && !nodes.TryGetValue(p.Parent, out node)) { i++; continue; }
                    var go = Instantiate(prefab, p.Position, p.Rotation, group);
                    go.name = $"{kv.Key}_{i++}";
                    go.transform.localScale = Vector3.one * p.Scale;
                    if (node)
                    {
                        // shows and hides with its level node (LevelStateVariants toggles that node's GameObject)
                        go.transform.SetParent(node, true);
                        _parented.Add(go);
                    }
                    Placed++;
                }
            }
        }

        /// <summary>
        /// Static-batches the placed props under the pass's root: they never move (levels load in single mode, the root
        /// stays at the origin) and share their materials, so the hundreds of condensers, vents and tanks collapse into a
        /// few combined meshes whose visible runs draw together. LODGroups keep working on batched renderers. Meshes that
        /// are not readable are skipped (StaticBatchingUtility needs their vertices), as is each kind's LOD below
        /// <see cref="RealismKinds.Kind.BatchFromLod"/>.
        /// </summary>
        void Batch()
        {
            if (!_root) return;
            var gos = new List<GameObject>();
            foreach (Transform group in _root)
            {
                var kind = RealismKinds.Find(group.name);
                int from = kind?.BatchFromLod ?? 0;
                foreach (var lg in group.GetComponentsInChildren<LODGroup>())
                {
                    var lods = lg.GetLODs();
                    for (int l = from; l < lods.Length; l++)
                        foreach (var r in lods[l].renderers)
                            if (r && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh && mf.sharedMesh.isReadable)
                                gos.Add(r.gameObject);
                }
            }
            if (gos.Count == 0) return;
            StaticBatchingUtility.Combine(gos.ToArray(), _root.gameObject);
            Batched = gos.Count;
        }

        void OnDestroy()
        {
            // the hidden meshes belong to the level and go with it; only bring them back if this pass is removed alone
            foreach (var r in _hidden)
                if (r) r.forceRenderingOff = false;
            foreach (var go in _parented)
                if (go) Destroy(go);
            if (_root) Destroy(_root.gameObject);
        }
    }
}
