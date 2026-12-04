// 손으로 익히기, the gas bench: what the bench adds to the GasValve model to make it a kitchen (built from primitives
// with the studio's own materials: nothing asks for a shader by name). Beside the wall, a piece of wall with a sliding
// window (the right move of the "가스 냄새가 난다면" beat) and a light switch under it; over the range a hood with its fan
// button (the two switches are the tempting wrong moves); on the range a lit burner whose flame goes out as the knob
// turns to 꺼짐; light through the glass, and a curtain that stirs once the window is open.
//
// Spaces: everything here is in the GasValve root's space (metres; the wall face is z = 0, the room toward +z, the
// viewer's right is -x). The wall slice spans x -0.552..0.552; the window wall continues it to x -1.10.
using AiOn.UI.Studio;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public sealed class GasBenchSet
    {
        /// <summary>The window wall beside the slice, the opening in it, the sash's closed centre and its travel (+x opens).</summary>
        public const float WallFar = -1.10f, OpeningNear = -0.80f, OpeningFar = -1.04f, OpeningLow = 0.46f, OpeningHigh = 0.84f;
        public static readonly Vector3 SashClosed = new(-0.92f, 0.65f, 0.03f);
        public const float SashTravel = 0.2f;
        public static readonly Vector3 LightSwitchAt = new(-0.66f, 0.34f, 0.0f);
        public static readonly Vector3 HoodAt = new(-0.24f, 0.755f, 0.165f);
        public static readonly Vector3 HoodButtonAt = new(-0.40f, 0.722f, 0.333f);

        public Transform Sash { get; private set; }
        public Transform LightPlate { get; private set; }
        public Transform Rocker { get; private set; }
        public Transform HoodPanel { get; private set; }
        public Transform HoodButton { get; private set; }
        public Transform Flame { get; private set; }

        MiniStudio _st;
        Transform _curtain;
        Transform[] _tongues;
        Vector3[] _tongueScale;
        Light _flameLight, _day, _sparkLight;
        GameObject _sparkBall;
        float _spark, _curtainPhase;

        static readonly Color WallColour = new(0.855f, 0.847f, 0.816f);

        public static GasBenchSet Build(MiniStudio st, Transform root, Vector3 burnerCentre)
        {
            var me = new GasBenchSet { _st = st };
            me.WindowWall(root);
            me.Switch(root);
            me.Hood(root);
            me.Burner(root, burnerCentre);
            return me;
        }

        GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, bool shadows = true) =>
            _st.Part(PrimitiveType.Cube, name, parent, pos, Vector3.zero, size, m, shadows);

        void WindowWall(Transform root)
        {
            var wall = _st.Lit(WallColour, 0.25f);
            float near = -0.551f, mid = (near + WallFar) / 2f, width = near - WallFar;
            const float z = -0.015f, depth = 0.03f;
            Box("WinWallLow", root, new Vector3(mid, OpeningLow / 2f, z), new Vector3(width, OpeningLow + 0.002f, depth), wall);
            Box("WinWallHigh", root, new Vector3(mid, (OpeningHigh + 0.92f) / 2f, z), new Vector3(width, 0.92f - OpeningHigh + 0.002f, depth), wall);
            float h = OpeningHigh - OpeningLow, cy = (OpeningLow + OpeningHigh) / 2f;
            Box("WinWallNear", root, new Vector3((near + OpeningNear) / 2f, cy, z), new Vector3(near - OpeningNear + 0.002f, h, depth), wall);
            Box("WinWallFar", root, new Vector3((OpeningFar + WallFar) / 2f, cy, z), new Vector3(OpeningFar - WallFar + 0.002f, h, depth), wall);
            // a skirting along the foot of the window wall, as the slice has its counter
            Box("WinSkirt", root, new Vector3(mid, 0.04f, 0.006f), new Vector3(width, 0.08f, 0.012f), _st.Lit(new Color(0.42f, 0.4f, 0.37f), 0.4f));

            // the frame round the opening (white PVC) and the sill
            var pvc = _st.Lit(new Color(0.93f, 0.93f, 0.91f), 0.5f);
            float cx = (OpeningNear + OpeningFar) / 2f, w = OpeningNear - OpeningFar;
            const float bar = 0.025f, fd = 0.05f;
            Box("FrameTop", root, new Vector3(cx, OpeningHigh + bar / 2f, -0.005f), new Vector3(w + bar * 2f, bar, fd), pvc);
            Box("FrameLow", root, new Vector3(cx, OpeningLow - bar / 2f, -0.005f), new Vector3(w + bar * 2f, bar, fd), pvc);
            Box("FrameNear", root, new Vector3(OpeningNear + bar / 2f, cy, -0.005f), new Vector3(bar, h, fd), pvc);
            Box("FrameFar", root, new Vector3(OpeningFar - bar / 2f, cy, -0.005f), new Vector3(bar, h, fd), pvc);
            Box("Sill", root, new Vector3(cx, OpeningLow - bar - 0.004f, 0.03f), new Vector3(w + 0.09f, 0.012f, 0.07f), pvc);

            // outside: a pale sky behind the opening, and daylight through the glass onto the counter
            Box("Sky", root, new Vector3(cx, cy, -0.07f), new Vector3(w + 0.04f, h + 0.04f, 0.002f), _st.Glow(new Color(0.62f, 0.74f, 0.9f), 1.1f), false);
            var dayAt = root.TransformPoint(new Vector3(cx, OpeningHigh + 0.25f, -0.9f));
            var dayTo = root.TransformPoint(new Vector3(-0.45f, 0.0f, 0.55f));
            _day = _st.Spot("Daylight", _st.Set.InverseTransformPoint(dayAt), _st.Set.InverseTransformPoint(dayTo), new Color(0.86f, 0.92f, 1f), 3f, 4f, 34f, true);

            // the sash: a white frame round a pane of glass, with a grip on the side it is pulled from
            Sash = _st.Empty("Sash", root, SashClosed, Vector3.zero).transform;
            float sw = w + 0.012f, sh = h + 0.012f;
            const float sb = 0.02f, sd = 0.022f;
            Box("SashTop", Sash, new Vector3(0f, sh / 2f - sb / 2f, 0f), new Vector3(sw, sb, sd), pvc);
            Box("SashLow", Sash, new Vector3(0f, -sh / 2f + sb / 2f, 0f), new Vector3(sw, sb, sd), pvc);
            Box("SashNear", Sash, new Vector3(sw / 2f - sb / 2f, 0f, 0f), new Vector3(sb, sh, sd), pvc);
            Box("SashFar", Sash, new Vector3(-sw / 2f + sb / 2f, 0f, 0f), new Vector3(sb, sh, sd), pvc);
            Box("Glass", Sash, Vector3.zero, new Vector3(sw - sb, sh - sb, 0.004f), _st.Clear(new Color(0.8f, 0.9f, 0.95f, 0.22f), 0.95f), false);
            Box("Grip", Sash, new Vector3(sw / 2f - sb / 2f, 0f, 0.014f), new Vector3(0.012f, 0.07f, 0.012f), _st.Lit(new Color(0.25f, 0.26f, 0.28f), 0.4f));

            // a short curtain at the far side: it stirs in the air once the window is open
            _curtain = _st.Empty("CurtainPivot", root, new Vector3(OpeningFar - 0.03f, OpeningHigh + 0.04f, 0.05f), Vector3.zero).transform;
            _st.SoftBox("Curtain", _curtain, new Vector3(0f, -0.22f, 0f), Vector3.zero, new Vector3(0.1f, 0.44f, 0.012f), 0.005f, _st.Lit(new Color(0.78f, 0.8f, 0.72f), 0.15f));
            Box("CurtainRail", root, new Vector3(cx, OpeningHigh + 0.045f, 0.05f), new Vector3(w + 0.12f, 0.008f, 0.008f), _st.Lit(new Color(0.6f, 0.6f, 0.6f), 0.5f, 0.6f));
        }

        void Switch(Transform root)
        {
            var white = _st.Lit(new Color(0.94f, 0.94f, 0.92f), 0.45f);
            LightPlate = _st.SoftBox("LightPlate", root, LightSwitchAt + new Vector3(0f, 0f, 0.005f), Vector3.zero, new Vector3(0.072f, 0.115f, 0.01f), 0.004f, white).transform;
            Rocker = _st.Empty("Rocker", LightPlate, new Vector3(0f, 0f, 0.006f), Vector3.zero).transform;
            _st.SoftBox("RockerFace", Rocker, Vector3.zero, Vector3.zero, new Vector3(0.036f, 0.054f, 0.008f), 0.003f, _st.Lit(new Color(0.97f, 0.97f, 0.95f), 0.5f));
            // the spark of a switch: a pin of light for a moment (hidden until a switch is pressed)
            _sparkBall = _st.Part(PrimitiveType.Sphere, "Spark", root, Vector3.zero, Vector3.zero, Vector3.one * 0.008f, _st.Glow(new Color(1f, 0.82f, 0.45f), 6f), false);
            _sparkBall.SetActive(false);
            _sparkLight = _st.Point("SparkLight", Vector3.zero, new Color(1f, 0.75f, 0.4f), 0f, 0.25f);
        }

        void Hood(Transform root)
        {
            var steel = _st.Lit(new Color(0.74f, 0.75f, 0.76f), 0.62f, 0.85f);
            _st.SoftBox("Hood", root, HoodAt, Vector3.zero, new Vector3(0.5f, 0.11f, 0.33f), 0.01f, steel);
            Box("HoodFilter", root, new Vector3(HoodAt.x, HoodAt.y - 0.056f, HoodAt.z - 0.005f), new Vector3(0.46f, 0.004f, 0.29f), _st.Lit(new Color(0.3f, 0.31f, 0.32f), 0.35f, 0.5f), false);
            Box("HoodDuct", root, new Vector3(HoodAt.x, 0.86f, 0.07f), new Vector3(0.14f, 0.13f, 0.12f), steel);
            HoodPanel = Box("HoodPanel", root, HoodButtonAt + new Vector3(0.03f, 0f, -0.001f), new Vector3(0.12f, 0.03f, 0.004f), _st.Lit(new Color(0.12f, 0.13f, 0.14f), 0.55f), false).transform;
            HoodButton = _st.Empty("HoodButton", root, HoodButtonAt, Vector3.zero).transform;
            Box("HoodButtonCap", HoodButton, new Vector3(0f, 0f, 0.003f), new Vector3(0.02f, 0.016f, 0.006f), _st.Lit(new Color(0.82f, 0.83f, 0.84f), 0.4f), false);
        }

        void Burner(Transform root, Vector3 centre)
        {
            Flame = _st.Empty("Flame", root, centre, Vector3.zero).transform;
            const int n = 14;
            _tongues = new Transform[n];
            _tongueScale = new Vector3[n];
            var blue = _st.Glow(new Color(0.22f, 0.45f, 1f), 2.4f);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var pivot = _st.Empty("Tongue" + i, Flame, dir * 0.033f, Vector3.zero).transform;
                // each tongue leans outward from the burner's ports
                pivot.localRotation = Quaternion.AngleAxis(38f, Vector3.Cross(Vector3.up, dir));
                _st.Part(PrimitiveType.Capsule, "Fire", pivot, new Vector3(0f, 0.008f, 0f), Vector3.zero, new Vector3(0.0055f, 0.008f, 0.0055f), blue, false);
                _tongues[i] = pivot;
                _tongueScale[i] = Vector3.one;
            }
            _flameLight = _st.Point("FlameLight", _st.Set.InverseTransformPoint(Flame.TransformPoint(new Vector3(0f, 0.03f, 0.02f))), new Color(0.45f, 0.6f, 1f), 0.12f, 0.45f);
        }

        /// <summary>The flame at k (1 full .. 0 out); it flickers unless motion is reduced.</summary>
        public void SetFlame(float k, float time, bool reduce)
        {
            if (!Flame) return;
            bool on = k > 0.02f;
            if (Flame.gameObject.activeSelf != on) Flame.gameObject.SetActive(on);
            if (_flameLight) _flameLight.intensity = 0.12f * k;
            if (!on) return;
            for (int i = 0; i < _tongues.Length; i++)
            {
                float f = reduce ? 1f : 0.78f + 0.44f * Mathf.PerlinNoise(time * 9f, i * 1.37f);
                _tongues[i].localScale = new Vector3(Mathf.Lerp(0.6f, 1f, k), Mathf.Lerp(0.25f, 1f, k) * f, Mathf.Lerp(0.6f, 1f, k));
            }
        }

        /// <summary>The sash at open (0 shut .. 1 open), and the curtain stirring in the air that comes in.</summary>
        public void SetWindow(float open, float time, float dt, bool reduce)
        {
            if (Sash) Sash.localPosition = SashClosed + Vector3.right * (SashTravel * Mathf.Clamp01(open));
            if (_day) _day.intensity = Mathf.Lerp(3f, 4.2f, open);
            if (!_curtain) return;
            float air = Mathf.Clamp01((open - 0.2f) / 0.6f);
            float sway;
            if (reduce) sway = 7f * air; // still, but blown aside: the air is seen without motion
            else
            {
                _curtainPhase += dt * (1.1f + air);
                sway = air * (8f + 5f * Mathf.Sin(_curtainPhase * 2.3f) + 3f * (Mathf.PerlinNoise(time * 0.9f, 3.1f) - 0.5f));
            }
            _curtain.localRotation = Quaternion.Euler(-sway * 0.6f, 0f, sway);
        }

        /// <summary>A spark at a switch: a pin of light for a moment.</summary>
        public void Spark(Vector3 world)
        {
            _spark = 1f;
            if (_sparkBall)
            {
                _sparkBall.transform.position = world;
                _sparkBall.SetActive(true);
            }
            if (_sparkLight) _sparkLight.transform.position = world + Vector3.forward * 0.02f;
        }

        public void Tick(float dt)
        {
            if (_spark <= 0f) return;
            _spark = Mathf.Max(0f, _spark - dt * 5f);
            if (_sparkBall)
            {
                _sparkBall.transform.localScale = Vector3.one * (0.004f + 0.008f * _spark);
                if (_spark <= 0f) _sparkBall.SetActive(false);
            }
            if (_sparkLight) _sparkLight.intensity = 0.25f * _spark * _spark;
        }
    }
}
