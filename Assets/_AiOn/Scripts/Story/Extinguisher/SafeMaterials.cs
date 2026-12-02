// Materials for the extinguisher in hand that never depend on a shader the build might have stripped.
//
// Root cause of the build-only bug "소화기를 들었을 때 다른 버튼이 아무것도 먹히지 않는다": the hose was given
// new Material(Shader.Find("Universal Render Pipeline/Unlit")). In the editor every shader can be found; in a player only
// the shaders some built material uses are there, and nothing in the game uses URP Unlit (the built data has no such
// shader), so Shader.Find returned null and new Material(null) threw in the middle of HeldExtinguisher.Begin. Here a
// shader is looked up from a list of ones the game's own built materials use (URP Lit: the levels and the props; the
// particle shaders: Resources/Fx), and when even those are missing a built material is copied instead. Null only when
// nothing at all can be found: callers then leave that piece unrendered rather than throwing.
using System.Collections.Generic;
using AiOn.Levels;
using UnityEngine;

namespace AiOn.Story
{
    public static class SafeMaterials
    {
        /// <summary>Lit surfaces: URP Lit first (every level material uses it), then other shaders the build keeps.</summary>
        public static readonly string[] LitShaders =
        {
            "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Particles/Simple Lit",
            "Universal Render Pipeline/Particles/Unlit", "Sprites/Default",
        };

        static readonly Dictionary<string, Shader> Found = new();

        /// <summary>The first of the names that the running player has (cached); null when none is there.</summary>
        public static Shader Find(IReadOnlyList<string> names)
        {
            foreach (var n in names)
            {
                if (Found.TryGetValue(n, out var s) && s) return s;
                s = Shader.Find(n);
                if (s) { Found[n] = s; return s; }
            }
            return null;
        }

        /// <summary>A lit material of colour c (smoothness, metallic) that the player can draw; null only if nothing can be drawn.</summary>
        public static Material Lit(string name, Color c, float smoothness = 0.3f, float metallic = 0f)
        {
            Material m = null;
            var sh = Find(LitShaders);
            if (sh) m = new Material(sh);
            else
            {
                // no shader by name at all: copy a material the build certainly has (the smoke the fires already draw)
                var any = StoryFx.SmokeSheetMat;
                if (any) m = new Material(any);
            }
            if (!m) return null;
            m.name = name;
            Set(m, c, smoothness, metallic);
            return m;
        }

        /// <summary>Sets colour, smoothness and metallic on whatever shader the material ended up with.</summary>
        public static void Set(Material m, Color c, float smoothness, float metallic)
        {
            if (!m) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        }

        /// <summary>
        /// A renderer with material m, or switched off when m is null (a piece without a drawable material is left out,
        /// never a reason to stop).
        /// </summary>
        public static void Apply(Renderer r, Material m)
        {
            if (!r) return;
            if (m) r.sharedMaterial = m;
            else r.enabled = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
