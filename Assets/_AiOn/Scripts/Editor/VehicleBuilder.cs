using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiOn.Levels.Vehicles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiOn.EditorTools
{
    /// <summary>
    /// Realistic vehicles (AiOn/Vehicles/Build Vehicle Prefabs): the Blender-made models in Art/Vehicles (Tools/vehicles,
    /// no brand anywhere) become prefabs under Resources/Vehicles with URP materials - a per-model car paint for every
    /// colour of the traffic palette, glass, lamp states (off / day / night, tail off / night / brake), 8 fictional plates -
    /// a LODGroup over the _LOD0.._LOD2 meshes, and a VehicleRig that knows the wheel pivots (spin and steer), the material
    /// slots to swap and the bus doors. Safe to run again; the runtime falls back to the original meshes while a prefab is
    /// missing.
    /// </summary>
    public static class VehicleBuilder
    {
        public const string ArtDir = "Assets/_AiOn/Art/Vehicles";
        public const string TexDir = ArtDir + "/Textures";
        public const string OutDir = "Assets/_AiOn/Resources/Vehicles";
        const string MatDir = OutDir + "/Materials";
        const string PaintDir = OutDir + "/Paint";

        /// <summary>
        /// Model, expected length / height (m), and the distance (m, at the PC quality level's lodBias 2 and the player's 70°
        /// FOV) where each LOD ends - the last one is the cull distance. About 117 parked and 26 moving cars share the town,
        /// so the 25k-triangle LOD0 (body, interior, four spinning wheels) is only for the cars right beside the player;
        /// LOD1 (one renderer, wheels merged, 7 materials) carries the street to the 50 m shadow distance, LOD2 beyond it.
        /// </summary>
        static readonly (string name, float length, float height, float[] metres)[] Models =
        {
            ("Sedan", 4.75f, 1.45f, new[] { 15f, 45f, 220f }),
            ("Hatch", 4.05f, 1.45f, new[] { 15f, 45f, 220f }),
            ("Suv", 4.62f, 1.67f, new[] { 15f, 45f, 220f }),
            ("Truck", 5.10f, 1.97f, new[] { 15f, 45f, 220f }),
            ("Bus", 11.0f, 3.12f, new[] { 30f, 90f, 600f }),   // the evacuation's hero vehicle: detailed for longer, never culled in town
            ("Bicycle", 1.75f, 1.05f, new[] { 18f, 70f }),
            ("BicycleBasket", 1.80f, 1.10f, new[] { 18f, 70f }),
            ("Scooter", 1.95f, 1.40f, new[] { 20f, 80f }),
        };

        static readonly string[] Cars = { "Sedan", "Hatch", "Suv", "Truck" };

        [MenuItem("AiOn/Vehicles/Build Vehicle Prefabs")]
        public static void Build()
        {
            EnsureImportSettings();
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PaintDir);
            BuildMaterials();
            Quaternion? axis = null;
            int built = 0;
            foreach (var m in Models)
            {
                try { if (BuildPrefab(m.name, m.length, m.height, m.metres, ref axis)) built++; }
                catch (Exception e) { Debug.LogException(e); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AiOn] vehicles: {built}/{Models.Length} prefabs -> {OutDir}");
        }

        // ------------------------------------------------------------------------------------------ import settings

        /// <summary>Re-imports any model or texture whose importer is not set up yet (the postprocessor sets them).</summary>
        static void EnsureImportSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ArtDir }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(p) is ModelImporter mi && (!mi.bakeAxisConversion || mi.importAnimation || mi.importCameras))
                {
                    VehicleAssetImport.Setup(mi);
                    mi.SaveAndReimport();
                }
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(p) is TextureImporter ti && (ti.anisoLevel < 4 || ti.wrapMode != TextureWrapMode.Clamp))
                {
                    VehicleAssetImport.Setup(ti, p);
                    ti.SaveAndReimport();
                }
            }
        }

        // ------------------------------------------------------------------------------------------ materials

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        static Material Mat(string path, Action<Material> setup)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = Lit;
            Opaque(m);
            m.SetTexture("_BaseMap", null);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetTextureScale("_BaseMap", Vector2.one);
            Emission(m, null, Color.black);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.5f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.enableInstancing = true;
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Simple(string name, Color c, float metallic, float smooth, Texture2D tex = null) =>
            Mat($"{MatDir}/{name}.mat", m => { m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth); if (tex) m.SetTexture("_BaseMap", tex); });

        static void Opaque(Material m)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_CastShadows", 1f);
            m.SetShaderPassEnabled("ShadowCaster", true);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = (int)RenderQueue.Geometry;
        }

        /// <summary>Premultiplied transparency: the glass keeps its sky reflection while you see the cabin through it.</summary>
        static void Glass(Material m, Color tint, float smooth)
        {
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_CastShadows", 0f); // glass lets the light into the cabin
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void Emission(Material m, Texture2D map, Color hdr)
        {
            bool on = hdr.maxColorComponent > 0.001f;
            m.SetColor("_EmissionColor", hdr);
            m.SetTexture("_EmissionMap", map);
            if (on) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = on ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex.TrimStart('#'), out var c) ? c : Color.white;

        /// <summary>Car paint by colour: solid whites are less metallic, silvers and greys strongly, blacks deep and glossy.</summary>
        public static (float metallic, float smooth) PaintFinish(string hex)
        {
            var c = Hex(hex);
            Color.RGBToHSV(c, out _, out var s, out var v);
            if (v > 0.9f && s < 0.08f) return (0.12f, 0.86f);   // solid white
            if (s < 0.08f && v > 0.45f) return (0.70f, 0.80f);  // silver / light grey metallic
            if (v < 0.2f) return (0.40f, 0.90f);               // black
            if (s < 0.08f) return (0.60f, 0.82f);              // dark grey metallic
            return (0.50f, 0.84f);                             // colours (navy, red, green, beige)
        }

        static void BuildMaterials()
        {
            // paints: one per model and colour of the traffic palette, carrying the model's panel seams
            foreach (var model in Cars)
            {
                var panel = Tex($"T_{model}_Panel");
                foreach (var hex in VehicleLook.PaintHexes())
                {
                    var (met, sm) = PaintFinish(hex);
                    Mat($"{PaintDir}/{model}_{hex}.mat", m =>
                    {
                        m.SetColor("_BaseColor", Hex(hex));
                        m.SetTexture("_BaseMap", panel);
                        m.SetFloat("_Metallic", met);
                        m.SetFloat("_Smoothness", sm);
                    });
                }
            }
            Mat($"{MatDir}/Glass.mat", m => Glass(m, new Color(0.04f, 0.05f, 0.055f, 0.32f), 0.97f));
            Mat($"{MatDir}/GlassTint.mat", m => Glass(m, new Color(0.012f, 0.014f, 0.016f, 0.80f), 0.97f));
            Simple("GlassFar", new Color(0.035f, 0.04f, 0.045f), 0.3f, 0.95f);
            Simple("Trim", new Color(0.05f, 0.05f, 0.052f), 0f, 0.35f);
            Simple("TrimGloss", new Color(0.015f, 0.015f, 0.017f), 0f, 0.92f);
            Simple("Chrome", new Color(0.86f, 0.87f, 0.89f), 1f, 0.92f);
            Simple("Grille", Color.white, 0.2f, 0.55f, Tex("T_Grille"));
            Simple("Underbody", new Color(0.03f, 0.03f, 0.03f), 0f, 0.1f);
            Simple("Interior", new Color(0.07f, 0.07f, 0.075f), 0f, 0.2f);
            Simple("Rubber", new Color(0.035f, 0.035f, 0.035f), 0f, 0.22f);
            Simple("Rim", new Color(0.66f, 0.67f, 0.69f), 0.9f, 0.68f);
            Simple("Brake", new Color(0.36f, 0.36f, 0.37f), 0.9f, 0.45f);
            Simple("Caliper", new Color(0.22f, 0.22f, 0.23f), 0.5f, 0.5f);
            Simple("Aluminium", new Color(0.74f, 0.75f, 0.76f), 0.9f, 0.62f);
            Simple("Steel", new Color(0.58f, 0.59f, 0.61f), 1f, 0.72f);
            Simple("Saddle", new Color(0.035f, 0.035f, 0.035f), 0f, 0.45f);
            Simple("Reflector", new Color(0.95f, 0.35f, 0.03f), 0f, 0.8f);
            Simple("ScooterBody", new Color(0.88f, 0.89f, 0.89f), 0.15f, 0.82f);
            Simple("DeliveryBox", new Color(0.66f, 0.09f, 0.07f), 0f, 0.6f);
            Simple("BusBody", Color.white, 0.1f, 0.78f, Tex("T_Bus_Livery"));
            Simple("BusRoof", new Color(0.86f, 0.87f, 0.87f), 0f, 0.45f);
            Simple("BusFloor", new Color(0.22f, 0.23f, 0.24f), 0f, 0.25f);
            Simple("BusSeat", new Color(0.10f, 0.24f, 0.48f), 0f, 0.3f);
            Simple("BusPole", new Color(0.96f, 0.76f, 0.10f), 0.3f, 0.6f);
            Mat($"{MatDir}/BusSign.mat", m =>
            {
                var t = Tex("T_Bus_Sign");
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BaseMap", t);
                m.SetFloat("_Smoothness", 0.35f);
                Emission(m, t, new Color(1.6f, 1.2f, 0.75f));
            });
            var head = Tex("T_HeadLamp"); var headE = Tex("T_HeadLamp_E");
            var tail = Tex("T_TailLamp"); var tailE = Tex("T_TailLamp_E");
            foreach (HeadLamp s in Enum.GetValues(typeof(HeadLamp)))
                Mat($"{MatDir}/HeadLamp_{s}.mat", m =>
                {
                    m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_BaseMap", head);
                    m.SetFloat("_Metallic", 0.55f);
                    m.SetFloat("_Smoothness", 0.93f);
                    float k = s == HeadLamp.Night ? 5f : s == HeadLamp.Day ? 1.4f : 0f;
                    Emission(m, headE, new Color(1f, 0.97f, 0.92f) * k);
                });
            foreach (TailLamp s in Enum.GetValues(typeof(TailLamp)))
                Mat($"{MatDir}/TailLamp_{s}.mat", m =>
                {
                    m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_BaseMap", tail);
                    m.SetFloat("_Smoothness", 0.9f);
                    float k = s == TailLamp.Brake ? 4.5f : s == TailLamp.Night ? 1.3f : 0f;
                    Emission(m, tailE, new Color(1f, 0.08f, 0.06f) * k);
                });
            var plates = Tex("T_Plates");
            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                Mat($"{MatDir}/Plate_{i}.mat", m =>
                {
                    m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_BaseMap", plates);
                    m.SetTextureOffset("_BaseMap", new Vector2(col * 0.5f, -row * 0.25f)); // the meshes map cell 0
                    m.SetFloat("_Smoothness", 0.45f);
                });
            }
            for (int i = 0; i < VehicleLook.BikeColours.Length; i++)
            {
                var hex = VehicleLook.BikeColours[i];
                Simple("BikeFrame_" + i, Hex(hex), 0.35f, 0.8f);
            }
        }

        /// <summary>The material a slot of an imported model gets (by the Blender material name), per LOD.</summary>
        static Material For(string blenderName, string model, int lod)
        {
            string n = blenderName;
            int dot = n.IndexOf('.');
            if (dot > 0) n = n.Substring(0, dot);
            Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
            switch (n)
            {
                case "M_Paint": return AssetDatabase.LoadAssetAtPath<Material>($"{PaintDir}/{(Array.IndexOf(Cars, model) >= 0 ? model : "Sedan")}_F2F2EF.mat");
                // past LOD0 there is no interior to see: opaque dark glass (no transparent pass, no empty cabins)
                case "M_Glass": return M(lod == 0 ? "Glass" : "GlassFar");
                case "M_GlassTint": return M(lod == 0 ? "GlassTint" : "GlassFar");
                case "M_HeadLamp": return M("HeadLamp_Off");
                case "M_TailLamp": return M("TailLamp_Off");
                case "M_Plate": return M("Plate_0");
                case "M_BikeFrame": return M("BikeFrame_0");
                case "M_Basket": return M("Steel");
                case "M_DoorRecess": return M("Underbody");
                case "M_Floor": return M("BusFloor");
                case "M_Seat": return M("BusSeat");
                case "M_Pole": return M("BusPole");
                default:
                    var m = M(n.StartsWith("M_") ? n.Substring(2) : n);
                    if (!m) Debug.LogWarning($"[AiOn] vehicles: no material for '{blenderName}' on {model}; using Trim");
                    return m ? m : M("Trim");
            }
        }

        static int SlotKind(string blenderName, string model)
        {
            int dot = blenderName.IndexOf('.');
            var n = dot > 0 ? blenderName.Substring(0, dot) : blenderName;
            return n switch
            {
                "M_Paint" => VehicleRig.SlotPaint,
                "M_BikeFrame" => VehicleRig.SlotPaint,
                "M_HeadLamp" => VehicleRig.SlotHead,
                "M_TailLamp" => VehicleRig.SlotTail,
                "M_Plate" => VehicleRig.SlotPlate,
                _ => -1,
            };
        }

        // ------------------------------------------------------------------------------------------ prefabs

        static readonly Quaternion[] Candidates =
        {
            Quaternion.identity, Quaternion.Euler(-90, 0, 0), Quaternion.Euler(90, 0, 0), Quaternion.Euler(0, 180, 0),
            Quaternion.Euler(-90, 180, 0), Quaternion.Euler(90, 180, 0), Quaternion.Euler(0, 90, 0), Quaternion.Euler(0, -90, 0),
        };

        static int LodOf(string name)
        {
            int i = name.LastIndexOf("_LOD", StringComparison.Ordinal);
            return i >= 0 && int.TryParse(name.Substring(i + 4), out var l) ? l : -1;
        }

        static Bounds BoundsOf(IEnumerable<Renderer> rs)
        {
            bool any = false; var b = new Bounds();
            foreach (var r in rs) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return b;
        }

        /// <summary>
        /// Puts the imported model upright, nose to +Z, left wheels at -X, whatever axis conversion the FBX went through:
        /// the candidate rotation whose body is the expected length and height and whose front wheels lead wins. Models
        /// without wheel pivots take the rotation the cars needed (same exporter).
        /// </summary>
        static void Orient(Transform inst, float length, float height, ref Quaternion? known)
        {
            var body = inst.GetComponentsInChildren<Renderer>(true).Where(r => LodOf(r.name) == 0 || LodOf(r.name) < 0).ToList();
            var wheels = inst.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Wheel_") && LodOf(t.name) < 0).ToList();
            if (wheels.Count == 0 && known.HasValue) { inst.localRotation = known.Value; Ground(inst, body); return; }
            float best = float.MaxValue; Quaternion pick = Quaternion.identity;
            foreach (var q in Candidates)
            {
                inst.localRotation = q;
                var b = BoundsOf(body);
                float score = Mathf.Abs(b.size.z - length) + Mathf.Abs(b.size.y - height) * 2;
                if (wheels.Count > 0)
                {
                    float fz = wheels.Where(w => w.name.StartsWith("Wheel_F")).Select(w => w.position.z).DefaultIfEmpty(0).Average();
                    float rz = wheels.Where(w => w.name.StartsWith("Wheel_R")).Select(w => w.position.z).DefaultIfEmpty(0).Average();
                    if (fz <= rz) score += 10;
                    var fl = wheels.FirstOrDefault(w => w.name == "Wheel_FL");
                    if (fl && fl.position.x > 0) score += 10;
                    if (wheels.Average(w => w.position.y) < 0) score += 10;
                }
                if (score < best) { best = score; pick = q; }
            }
            inst.localRotation = pick;
            if (wheels.Count > 0) known = pick;
            var bb = BoundsOf(body);
            if (bb.size.z > length * 50) { inst.localScale = Vector3.one * 0.01f; } // a centimetre file
            Ground(inst, body);
        }

        static void Ground(Transform inst, List<Renderer> body)
        {
            var b = BoundsOf(body);
            // centred on the pivot (the street places a car by the centre of its box), wheels on the ground
            inst.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        }

        static bool BuildPrefab(string name, float length, float height, float[] lodMetres, ref Quaternion? axis)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/{name}.fbx");
            if (!model) { Debug.LogWarning($"[AiOn] vehicles: {ArtDir}/{name}.fbx is missing (run Tools/vehicles/build_vehicles.py)"); return false; }
            var root = new GameObject(name);
            try
            {
                var inst = UnityEngine.Object.Instantiate(model, root.transform);
                inst.name = "Model";
                // the FBX importer makes its own LODGroup from the _LOD0.._LOD2 names; the root's group (below) replaces it, or
                // every renderer is registered twice and the import's untuned thresholds fight the real ones
                foreach (var own in inst.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(own);
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var a in inst.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
                Orient(inst.transform, length, height, ref axis);

                var rig = root.AddComponent<VehicleRig>();
                rig.model = name;
                var sr = new List<Renderer>(); var si = new List<int>(); var sk = new List<int>();
                var lodRenderers = new List<Renderer>[lodMetres.Length];
                for (int i = 0; i < lodRenderers.Length; i++) lodRenderers[i] = new List<Renderer>();
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    int lod = LodOf(r.name);
                    var src = r.sharedMaterials;
                    var mats = new Material[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        var bn = src[i] ? src[i].name : "M_Trim";
                        mats[i] = For(bn, name, Mathf.Max(0, lod));
                        int kind = SlotKind(bn, name);
                        if (kind >= 0) { sr.Add(r); si.Add(i); sk.Add(kind); }
                    }
                    r.sharedMaterials = mats;
                    // shadows: the body's LOD0/LOD1 (LOD2 lives beyond the 50 m shadow distance); never the interior (behind
                    // glass that casts none) or the wheels (under the body's own shadow, four extra shadow draws per car)
                    bool interior = r.name.StartsWith("Interior");
                    bool wheel = r.transform.parent && r.transform.parent.name.StartsWith("Wheel_");
                    r.shadowCastingMode = interior || wheel || lod >= 2 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                    r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                    if (lod >= 0 && lod < lodRenderers.Length) lodRenderers[lod].Add(r);
                    else if (lod >= lodRenderers.Length) lodRenderers[lodRenderers.Length - 1].Add(r);
                }
                rig.slotRenderer = sr.ToArray(); rig.slotIndex = si.ToArray(); rig.slotKind = sk.ToArray();

                // wheels: pivots named Wheel_FL/FR/RL/RR (the meshes under them are _LOD0.._LOD2)
                var wheels = inst.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Wheel_") && LodOf(t.name) < 0).OrderBy(t => t.name).ToArray();
                rig.wheels = wheels;
                rig.wheelAxes = wheels.Select(w => (Quaternion.Inverse(w.rotation) * root.transform.right).normalized).ToArray();
                rig.wheelRest = wheels.Select(w => w.localRotation).ToArray();
                rig.wheelFront = wheels.Select(w => w.name.StartsWith("Wheel_F")).ToArray();
                rig.wheelSteerAxis = wheels.Select(w => (w.parent ? w.parent.InverseTransformDirection(root.transform.up) : Vector3.up).normalized).ToArray();
                rig.wheelRadius = wheels.Select(w =>
                {
                    var rs = w.GetComponentsInChildren<Renderer>(true).Where(r => LodOf(r.name) == 0).ToList();
                    return rs.Count > 0 ? BoundsOf(rs).extents.y : 0.33f;
                }).ToArray();

                // bus doors: pivots Door_<F|M><0|1>; plug doors swing out 6 cm, then each leaf slides toward its own side
                var doors = inst.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Door_") && !t.name.EndsWith("_Leaf")).OrderBy(t => t.name).ToArray();
                rig.doors = doors;
                rig.doorClosed = doors.Select(d => d.localPosition).ToArray();
                rig.doorOut = doors.Select(d => d.parent.InverseTransformVector(new Vector3(Mathf.Sign(d.position.x) * 0.07f, 0, 0))).ToArray();
                rig.doorSlide = doors.Select(d =>
                {
                    var leaf = d.GetComponentsInChildren<Renderer>(true).FirstOrDefault();
                    float w = leaf ? leaf.bounds.size.z : 0.5f;
                    float dir = d.name.EndsWith("0") ? 1f : -1f; // leaf 0 is the forward one
                    return d.parent.InverseTransformVector(new Vector3(0, 0, dir * w * 0.85f));
                }).ToArray();

                var body = BoundsOf(lodRenderers[0]);
                rig.size = body.size;

                var group = root.AddComponent<LODGroup>();
                var lods = new LOD[lodMetres.Length];
                for (int i = 0; i < lods.Length; i++) lods[i] = new LOD(0.5f / (i + 1), lodRenderers[i].ToArray());
                group.SetLODs(lods);
                group.fadeMode = LODFadeMode.None;
                group.RecalculateBounds();
                // the thresholds from the distances, for the group's real size (its largest bounds axis)
                for (int i = 0; i < lods.Length; i++) lods[i].screenRelativeTransitionHeight = VehicleLook.LodHeight(group.size, lodMetres[i]);
                group.SetLODs(lods);

                var path = $"{OutDir}/{name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path);
                int tris = lodRenderers[0].Sum(r => r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh ? TriCount(mf.sharedMesh) : 0);
                int renderers1 = lodRenderers.Length > 1 ? lodRenderers[1].Count : 0;
                Debug.Log($"[AiOn] vehicles: {name} -> {path} (LOD0 {tris} tris, LOD1 {renderers1} renderer(s), {wheels.Length} wheels, {doors.Length} doors, size {body.size}, LODs at {string.Join("/", lodMetres)} m = {string.Join("/", lods.Select(l => l.screenRelativeTransitionHeight.ToString("0.###")))})");
                return true;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static int TriCount(Mesh m)
        {
            int n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3;
            return n;
        }
    }

    /// <summary>Import settings for the vehicle models and textures (Art/Vehicles).</summary>
    public sealed class VehicleAssetImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(VehicleBuilder.ArtDir + "/")) return;
            Setup((ModelImporter)assetImporter);
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(VehicleBuilder.TexDir + "/")) return;
            Setup((TextureImporter)assetImporter, assetPath);
        }

        public static void Setup(ModelImporter mi)
        {
            // Blender's FBX keeps its axis conversion in the file (Apply Transform broke the wheel pivots): bake it here
            mi.bakeAxisConversion = true;
            mi.useFileScale = true;
            mi.globalScale = 1f;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.addCollider = false;
            mi.preserveHierarchy = true; // the wheel and door pivots are empties
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; // keeps the M_* names
        }

        public static void Setup(TextureImporter ti, string path)
        {
            var file = Path.GetFileNameWithoutExtension(path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.wrapMode = TextureWrapMode.Clamp; // lamps and grilles are per-model atlases (one material for every car)
            ti.maxTextureSize = file.EndsWith("_Panel") || file == "T_Bus_Livery" ? 2048 : 1024;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.alphaSource = TextureImporterAlphaSource.None;
        }
    }
}
