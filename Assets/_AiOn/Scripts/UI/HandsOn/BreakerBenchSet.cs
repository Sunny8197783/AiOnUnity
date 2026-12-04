// 손으로 익히기, the distribution board bench: what the bench builds round the Breaker model (primitives with the
// studio's own materials, nothing found by name). A piece of hallway wall the board hangs on, a wall lamp that shows
// whether the house has power (lit while the main and the earth-leakage breaker are up: a deaf player sees the trip
// as well as reads it), a towel on a hook for the flood beat, and the water that starts to come in over the floor.
//
// Spaces: table space (metres, the floor at y = 0, the wall face at z = 0, the room toward +z, the viewer's right -x).
using AiOn.UI.Studio;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public sealed class BreakerBenchSet
    {
        /// <summary>The board's root on the wall (its box hangs from here up), the lamp, the towel's hook; the water's full depth.</summary>
        public static readonly Vector3 BoardAt = new(0f, 0.62f, 0f), LampAt = new(0.38f, 1.08f, 0.04f), HookAt = new(-0.3f, 0.88f, 0.012f);
        public const float WaterDepth = 0.05f;

        public Transform Towel { get; private set; }
        public Transform Lamp { get; private set; }

        MiniStudio _st;
        Renderer _bulb;
        Material _bulbOn, _bulbOff;
        Light _lampLight;
        Transform _water, _towelPivot;
        float _level, _lamp = 1f, _swing;

        public static BreakerBenchSet Build(MiniStudio st, Transform table)
        {
            var me = new BreakerBenchSet { _st = st };
            var wall = st.Lit(new Color(0.83f, 0.82f, 0.79f), 0.2f);
            st.Part(PrimitiveType.Cube, "HallWall", table, new Vector3(0f, 0.75f, -0.012f), Vector3.zero, new Vector3(1.4f, 1.5f, 0.024f), wall);
            st.Part(PrimitiveType.Cube, "HallSkirt", table, new Vector3(0f, 0.04f, 0.004f), Vector3.zero, new Vector3(1.4f, 0.08f, 0.008f), st.Lit(new Color(0.36f, 0.33f, 0.3f), 0.35f));

            // the wall lamp: lit while the house has power
            me.Lamp = st.Empty("WallLamp", table, LampAt, Vector3.zero).transform;
            st.SoftBox("LampBase", me.Lamp, new Vector3(0f, 0f, -0.02f), Vector3.zero, new Vector3(0.09f, 0.05f, 0.04f), 0.006f, st.Lit(new Color(0.2f, 0.21f, 0.22f), 0.5f, 0.4f));
            var bulb = st.Part(PrimitiveType.Sphere, "LampGlobe", me.Lamp, new Vector3(0f, 0f, 0.025f), Vector3.zero, Vector3.one * 0.07f, null, false);
            me._bulb = bulb.GetComponent<Renderer>();
            me._bulbOff = st.Lit(new Color(0.7f, 0.69f, 0.66f), 0.7f);
            me._bulbOn = st.Glow(new Color(1f, 0.86f, 0.62f), 2.6f);
            me._bulb.sharedMaterial = me._bulbOn;
            me._lampLight = st.Point("LampLight", st.Set.InverseTransformPoint(me.Lamp.TransformPoint(new Vector3(0f, -0.02f, 0.12f))), new Color(1f, 0.86f, 0.66f), 0.6f, 1.8f);

            // the towel on its hook (for drying the hands in the flood beat)
            st.Part(PrimitiveType.Cylinder, "Hook", table, HookAt, new Vector3(90f, 0f, 0f), new Vector3(0.012f, 0.012f, 0.012f), st.Lit(new Color(0.75f, 0.76f, 0.77f), 0.6f, 0.8f));
            me._towelPivot = st.Empty("TowelPivot", table, HookAt + new Vector3(0f, 0f, 0.012f), Vector3.zero).transform;
            me.Towel = st.SoftBox("Towel", me._towelPivot, new Vector3(0f, -0.16f, 0.004f), Vector3.zero, new Vector3(0.15f, 0.31f, 0.018f), 0.007f, st.Lit(new Color(0.55f, 0.7f, 0.78f), 0.1f)).transform;

            // the water: a sheet over the floor, raised as the beat runs
            me._water = st.Part(PrimitiveType.Cube, "Water", table, new Vector3(0f, 0.001f, 0.5f), Vector3.zero, new Vector3(1.4f, 0.002f, 1f), st.Clear(new Color(0.32f, 0.46f, 0.56f, 0.55f), 0.96f), false).transform;
            me._water.gameObject.SetActive(false);
            return me;
        }

        /// <summary>The lamp follows the power; the water rises once the flood beat starts; the towel swings when used.</summary>
        public void Tick(float dt, bool power, bool flooding, bool reduce)
        {
            float want = power ? 1f : 0f;
            // a lamp goes out at once and comes back with a short warm-up
            _lamp = power ? (reduce ? 1f : Mathf.MoveTowards(_lamp, 1f, dt * 6f)) : 0f;
            if (_bulb) _bulb.sharedMaterial = _lamp > 0.5f ? _bulbOn : _bulbOff;
            if (_lampLight) _lampLight.intensity = 0.6f * _lamp * want;

            if (_water)
            {
                if (flooding && !_water.gameObject.activeSelf) _water.gameObject.SetActive(true);
                _level = flooding ? (reduce ? WaterDepth : Mathf.MoveTowards(_level, WaterDepth, dt * WaterDepth / 2.5f)) : 0f;
                _water.localPosition = new Vector3(0f, Mathf.Max(0.001f, _level * 0.5f), 0.5f);
                _water.localScale = new Vector3(1.4f, Mathf.Max(0.002f, _level), 1f);
            }

            if (_towelPivot)
            {
                _swing = Mathf.Max(0f, _swing - dt * 1.6f);
                float a = reduce ? 0f : Mathf.Sin(_swing * 14f) * 9f * _swing;
                _towelPivot.localRotation = Quaternion.Euler(0f, 0f, a);
            }
        }

        /// <summary>The towel was taken and hung back: it swings for a moment.</summary>
        public void Used() => _swing = 1f;
    }
}
