// 손으로 익히기, the extinguisher bench: the powder at studio scale. The first-person PowderFx throws a jet several metres
// down a corridor; on the turntable the practice target stands about a metre from the nozzle, so this is a smaller jet
// that ends on the target and a slow cloud that hangs there. It draws with a copy of the room smoke's own material
// (Resources/Fx/FxSmoke, a built material: no shader is looked up by name), lit by the studio's lights, and runs on
// unscaled time like everything on a screen.
using AiOn.Levels;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public sealed class BenchPowder
    {
        /// <summary>The jet's speed (m/s): its particles live just long enough to reach where the powder lands.</summary>
        public const float Speed = 4.6f;

        ParticleSystem _jet, _cloud;
        float _cloudAcc;

        public static BenchPowder Create(HandsOnStudio s, Transform parent)
        {
            var p = new BenchPowder();
            Material mat = null;
            var src = StoryFx.SmokeSheetMat;
            if (src)
            {
                mat = s.Studio.Own(new Material(src) { name = "BenchPowder" });
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            }
            p._jet = Make("PowderJet", s, parent, mat, 600);
            var m = p._jet.main;
            m.startLifetime = 0.24f;
            m.startSpeed = new ParticleSystem.MinMaxCurve(Speed * 0.92f, Speed * 1.08f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.055f);
            m.startColor = new Color(0.97f, 0.97f, 0.95f, 0.6f);
            m.gravityModifier = 0.12f;
            var sh = p._jet.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 5f; sh.radius = 0.006f;
            var sol = p._jet.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.4f, 2.6f), new Keyframe(1, 5f)));
            var col = p._jet.colorOverLifetime; col.enabled = true; col.color = Fade(0.85f, 0.55f, 0.35f);
            var n = p._jet.noise; n.enabled = true; n.strength = 0.25f; n.frequency = 2f; n.scrollSpeed = 1.2f; n.damping = true;

            p._cloud = Make("PowderCloud", s, parent, mat, 120);
            var cm = p._cloud.main;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.3f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.36f);
            cm.startColor = new Color(0.95f, 0.95f, 0.93f, 0.3f);
            cm.gravityModifier = -0.01f;
            var csh = p._cloud.shape; csh.shapeType = ParticleSystemShapeType.Sphere; csh.radius = 0.1f;
            var csol = p._cloud.sizeOverLifetime; csol.enabled = true; csol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.6f, 1, 1.8f));
            var ccol = p._cloud.colorOverLifetime; ccol.enabled = true; ccol.color = Fade(0f, 0.8f, 0.2f);
            var crot = p._cloud.rotationOverLifetime; crot.enabled = true; crot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            return p;
        }

        static ParticleSystem Make(string name, HandsOnStudio s, Transform parent, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var em = ps.emission; em.rateOverTime = 0;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (mat) r.sharedMaterial = mat; else r.enabled = false; // no drawable material: the powder is left out, nothing throws
            r.sortMode = ParticleSystemSortMode.Distance;
            StoryFx.Flipbook(ps, false);
            s.Studio.Take(go, false);
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Gradient Fade(float a0, float peak, float peakAt)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(0.9f, 0.9f, 0.88f), 1) },
                new[] { new GradientAlphaKey(a0, 0), new GradientAlphaKey(peak, peakAt), new GradientAlphaKey(0, 1) });
            return g;
        }

        /// <summary>The particle lifetime that carries the jet from the nozzle to where it lands (pure; tested).</summary>
        public static float Lifetime(float distance) => Mathf.Clamp(distance / Speed, 0.08f, 0.6f);

        /// <summary>
        /// One frame: a jet from the nozzle along its aim while spraying (thinner as the pressure goes), ending where it
        /// lands, and a cloud that builds there.
        /// </summary>
        public void Tick(float dt, bool spraying, float pressure, Vector3 nozzle, Quaternion aim, Vector3 land)
        {
            if (!_jet) return;
            pressure = Mathf.Clamp01(pressure);
            float sputter = pressure < 0.2f ? Mathf.PerlinNoise(Time.unscaledTime * 9f, 0.3f) : 1f; // the last of it comes in bursts
            _jet.transform.SetPositionAndRotation(nozzle, aim);
            var em = _jet.emission; em.rateOverTime = spraying ? 230f * Mathf.Lerp(0.45f, 1f, pressure) * sputter : 0f;
            var m = _jet.main; m.startLifetime = Lifetime(Vector3.Distance(nozzle, land));
            if (!spraying || !_cloud) return;
            _cloudAcc += dt * 12f * Mathf.Lerp(0.5f, 1f, pressure);
            int k = (int)_cloudAcc;
            if (k <= 0) return;
            _cloudAcc -= k;
            _cloud.transform.position = land;
            _cloud.Emit(k);
        }
    }
}
