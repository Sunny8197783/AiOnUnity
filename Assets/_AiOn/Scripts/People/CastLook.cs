using UnityEngine;

namespace AiOn.People
{
    /// <summary>
    /// The <see cref="CrowdLook"/> a crowd instance was dressed in (CrowdWardrobe.Apply), kept on its root: readable in the
    /// inspector when checking a crowd for clones, and the seed props use to vary themselves (PersonProps: the backpack's
    /// colour). Also remembers the model's undressed scale and gait correction, so dressing again starts from them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CastLook : MonoBehaviour
    {
        public string preset;
        public int outfit;
        public bool darkHair;
        public float height = 1f, build = 1f;
        public int seed;

        [HideInInspector] public Vector3 baseScale = Vector3.one;
        [HideInInspector] public float baseGait = 1f;
        [HideInInspector] public bool hasBase;

        public void Set(in CrowdLook look)
        {
            preset = look.Preset; outfit = look.Outfit; darkHair = look.DarkHair;
            height = look.Height; build = look.Build; seed = look.Seed;
        }

        public CrowdLook Look => new(preset, outfit, darkHair, height, build, seed);
    }
}
