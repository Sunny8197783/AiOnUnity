using System.IO;
using UnityEditor;
using UnityEngine;

namespace AiOn.EditorTools
{
    /// <summary>
    /// 3D 소화기 (competition upgrade): the CC0 Poly Haven korean_fire_extinguisher_01 (glTF, imported by glTFast) as a
    /// Resources prefab, so the runtime (Story/HeldExtinguisher) can load it with Resources.Load. Safe to run again.
    /// </summary>
    public static class ExtinguisherPrefab
    {
        const string Source = "Assets/_AiOn/ThirdParty/Props/RobotNativeEngine/korean_fire_extinguisher_01/korean_fire_extinguisher_01_1k.gltf";
        const string Target = "Assets/_AiOn/Resources/Props/KoreanExtinguisher.prefab";

        [MenuItem("AiOn/Props/Build Extinguisher Prefab")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (!model) { Debug.LogError($"[AiOn] extinguisher model not found at {Source}"); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Target));
            var go = (GameObject)Object.Instantiate(model);
            go.name = "KoreanExtinguisher";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(go, Target);
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AiOn] extinguisher prefab -> {Target}");
        }

        /// <summary>
        /// The held kit (Resources/Props/KoreanExtinguisherHeld.glb, built by Tools/extinguisher/build_held.py) as glTFast
        /// imported it: every node the 3D extinguisher looks for, its triangles and materials. Errors name what is missing.
        /// </summary>
        [MenuItem("AiOn/Props/Check Held Extinguisher Kit")]
        public static void CheckHeldKit()
        {
            const string path = "Assets/_AiOn/Resources/Props/KoreanExtinguisherHeld.glb";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!go) { Debug.LogError($"[AiOn] held kit not imported: {path} (is com.unity.cloud.gltfast installed?)"); return; }
            int missing = 0;
            foreach (var name in new[] { "Model", "NozzleKit", "Body", "Lever", "LeverTip", "Pin", "PinOut", "Seal", "HandR", "SleeveR", "HandL", "SleeveL", "Horn", "Ferrule", "HoseOut", "HoseOutDir", "HoseIn", "HoseInDir" })
            {
                bool found = false;
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == name) { found = true; break; }
                if (!found) { missing++; Debug.LogError($"[AiOn] held kit: no node '{name}'"); }
            }
            int tris = 0, mats = 0;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh) tris += f.sharedMesh.triangles.Length / 3;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) mats += r.sharedMaterials.Length;
            Debug.Log($"[AiOn] held kit ok: {(missing == 0 ? "all nodes" : missing + " nodes missing")}, {tris} triangles, {mats} material slots");
        }
    }
}
