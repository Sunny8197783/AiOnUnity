// The "out" moment: the flames collapse (FireFx at level 0 lets the last tongues burn out), a rush of grey-white steam
// and smoke lifts off the smothered boxes and thins, the warm glow under it fades like cooling embers instead of
// switching off, and the powder hangs in the air. Then a breath of quiet before the recap card (ExtinguisherScene waits
// OutroSeconds on an "out" through IExtinguisherOutro).
using AiOn.Levels;
using UnityEngine;

namespace AiOn.Story
{
    /// <summary>A view with an ending that wants the story to wait for it (the story waits max(EndHold, OutroSeconds) on an "out").</summary>
    public interface IExtinguisherOutro
    {
        double OutroSeconds { get; }
    }

    public sealed class ExtinguisherOutro
    {
        /// <summary>From the fire going out to the recap: the steam, the glow fading, a moment of quiet.</summary>
        public const float Seconds = 3.4f;

        ParticleSystem _steam, _wisps;
        Light _glow;
        Material _mat;
        float _t = -1, _glowStart;

        public bool Running => _t >= 0 && _t < Seconds;
        public float Elapsed => Mathf.Max(0, _t);

        /// <summary>Starts it at the fire's base (scale: the fire's size).</summary>
        public void Begin(Transform parent, Vector3 at, float scale, float glowFrom)
        {
            if (_t >= 0) return;
            _t = 0;
            var src = StoryFx.SmokeSheetMat;
            if (src) _mat = new Material(src) { name = "OutSteam" };

            _steam = Make("OutSteam", parent, at + Vector3.up * 0.35f * scale, 160);
            var m = _steam.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * scale, 1.3f * scale);
            m.startSize = new ParticleSystem.MinMaxCurve(0.35f * scale, 0.7f * scale);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.86f, 0.84f, 0.5f), new Color(0.55f, 0.54f, 0.52f, 0.55f));
            m.gravityModifier = -0.05f;
            var sh = _steam.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.28f * scale; sh.rotation = new Vector3(-90, 0, 0);
            var sz = _steam.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.5f, 1, 2.6f));
            var col = _steam.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(0.8f, 0.8f, 0.8f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.85f, 0.12f), new GradientAlphaKey(0.4f, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var n = _steam.noise; n.enabled = true; n.strength = 0.35f; n.frequency = 0.7f;
            var rot = _steam.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var b = _steam.emission;
            b.rateOverTime = 0;
            b.SetBursts(new[] { new ParticleSystem.Burst(0f, 26), new ParticleSystem.Burst(0.25f, 14), new ParticleSystem.Burst(0.6f, 8) });

            // thin dark wisps that keep curling up from the base for a while
            _wisps = Make("OutWisps", parent, at + Vector3.up * 0.3f * scale, 80);
            var w = _wisps.main;
            w.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            w.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            w.startSize = new ParticleSystem.MinMaxCurve(0.18f * scale, 0.35f * scale);
            w.startColor = new Color(0.16f, 0.15f, 0.14f, 0.45f);
            var ws = _wisps.shape; ws.shapeType = ParticleSystemShapeType.Circle; ws.radius = 0.25f * scale; ws.rotation = new Vector3(-90, 0, 0);
            var wz = _wisps.sizeOverLifetime; wz.enabled = true; wz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.6f, 1, 2.2f));
            var wc = _wisps.colorOverLifetime; wc.enabled = true; wc.color = g;
            var wn = _wisps.noise; wn.enabled = true; wn.strength = 0.25f; wn.frequency = 0.9f;
            var we = _wisps.emission; we.rateOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 9f, 1, 0f));
            var wm = _wisps.main; wm.duration = Seconds; wm.loop = false;
            _wisps.Play();
            _steam.Play();

            // the embers' glow: from where the fire light was, fading out over a couple of seconds
            _glow = new GameObject("OutGlow").AddComponent<Light>();
            _glow.transform.SetParent(parent, false);
            _glow.transform.position = at + Vector3.up * 0.25f * scale;
            _glow.type = LightType.Point; _glow.color = new Color(1f, 0.45f, 0.16f); _glow.range = 3.5f * scale; _glow.shadows = LightShadows.None;
            _glowStart = Mathf.Max(0.6f, glowFrom);
            _glow.intensity = _glowStart;
        }

        ParticleSystem Make(string name, Transform parent, Vector3 at, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.duration = 1f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.playOnAwake = false;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (_mat) r.sharedMaterial = _mat; else r.enabled = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            StoryFx.Flipbook(ps, false);
            return ps;
        }

        public void Tick(float dt)
        {
            if (_t < 0) return;
            _t += dt;
            if (_glow)
            {
                // the glow breathes down like embers: a slow fade with a little flicker, gone by two and a half seconds
                float k = Mathf.Clamp01(1f - _t / 2.5f);
                _glow.intensity = _glowStart * k * k * (0.85f + 0.15f * Mathf.PerlinNoise(_t * 6f, 0.7f));
                _glow.enabled = _glow.intensity > 0.01f;
            }
        }

        public void Dispose()
        {
            // the view goes right after the hold, while steam and wisps are still rising: they finish in the room instead of
            // vanishing in one frame before the recap card, then clean themselves up
            float left = 0f;
            foreach (var ps in new[] { _steam, _wisps })
            {
                if (!ps) continue;
                ps.transform.SetParent(null, true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                left = Mathf.Max(left, ps.main.startLifetime.constantMax);
                Object.Destroy(ps.gameObject, ps.main.startLifetime.constantMax + 0.2f);
            }
            _steam = _wisps = null;
            if (_mat) Object.Destroy(_mat, left + 0.3f);
            _mat = null;
        }
    }
}
