// The dry-chemical powder (분말) as it looks from behind the nozzle: a dense white jet that widens fast, puffs where it
// strikes a wall or the floor, a billowing cloud that rolls out over the base of the fire and hangs there, and fine dust
// that drifts down and settles. Every layer uses a copy of the room smoke's lit material (Resources/Fx/FxSmoke: URP
// Particles Simple Lit, soft particles, near-camera fading), so the fire's own light colours the cloud orange from below
// and the corridor's light greys it from above. Copies of a built material: no shader is looked up by name.
using AiOn.Levels;
using UnityEngine;

namespace AiOn.Story
{
    public sealed class PowderFx
    {
        ParticleSystem _jet, _impact, _cloud, _dust;
        Material _mat;
        float _cloudAcc, _dustAcc;

        public static PowderFx Create(Transform parent)
        {
            var p = new PowderFx();
            var src = StoryFx.SmokeSheetMat;
            if (src)
            {
                p._mat = new Material(src) { name = "Powder" };
                if (p._mat.HasProperty("_BaseColor")) p._mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 1f));
            }
            p.Build(parent);
            return p;
        }

        ParticleSystem Make(string name, Transform parent, int max, bool flipbook, bool play = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.playOnAwake = false;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var em = ps.emission; em.rateOverTime = 0;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (_mat) r.sharedMaterial = _mat; else r.enabled = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // every layer draws one tile of the smoke sheet, the dust too (without the sheet module a speck shows the whole
            // atlas as a tiny grid); 'flipbook' is kept for the callers' intent
            StoryFx.Flipbook(ps, false);
            if (play) ps.Play();
            return ps;
        }

        static Gradient Fade(float a0, float aPeak, float peakAt, Color tint)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(tint, 1) },
                new[] { new GradientAlphaKey(a0, 0), new GradientAlphaKey(aPeak, peakAt), new GradientAlphaKey(0, 1) });
            return g;
        }

        void Build(Transform parent)
        {
            // the jet: fast, narrow, opening into a cone; it stops on walls and the floor and spreads there
            _jet = Make("PowderJet", parent, 1400, true);
            var m = _jet.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(8.5f, 11.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            m.startColor = new Color(0.97f, 0.97f, 0.95f, 0.62f);
            m.gravityModifier = 0.25f;
            var sh = _jet.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 5.5f; sh.radius = 0.008f;
            var sol = _jet.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.35f, 3.5f), new Keyframe(1, 7.5f)));
            var lim = _jet.limitVelocityOverLifetime; lim.enabled = true; lim.limit = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 12f, 1, 1.5f)); lim.dampen = 0.12f; // the air brakes it into a cloud
            var col = _jet.colorOverLifetime; col.enabled = true; col.color = Fade(0.9f, 0.55f, 0.3f, new Color(0.9f, 0.9f, 0.88f));
            var c = _jet.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D;
            c.dampen = 0.75f; c.bounce = 0.08f; c.lifetimeLoss = 0.15f; c.quality = ParticleSystemCollisionQuality.Medium; c.radiusScale = 0.35f;
            c.collidesWith = Physics.DefaultRaycastLayers; c.enableDynamicColliders = false;
            var n = _jet.noise; n.enabled = true; n.strength = 0.6f; n.frequency = 2.2f; n.scrollSpeed = 1.5f; n.damping = true;

            // puffs where the jet strikes (a sub-emitter on collision): short, round, quickly spreading
            // (a child of the jet, not playing on its own: the jet's collisions start it)
            _impact = Make("PowderImpact", _jet.transform, 260, true, play: false);
            var im = _impact.main;
            im.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            im.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            im.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            im.startColor = new Color(0.96f, 0.96f, 0.94f, 0.45f);
            im.gravityModifier = -0.02f;
            var ish = _impact.shape; ish.shapeType = ParticleSystemShapeType.Hemisphere; ish.radius = 0.05f;
            var isol = _impact.sizeOverLifetime; isol.enabled = true; isol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.6f, 1, 2.2f));
            var icol = _impact.colorOverLifetime; icol.enabled = true; icol.color = Fade(0f, 0.7f, 0.15f, new Color(0.92f, 0.92f, 0.9f));
            var iem = _impact.emission; iem.enabled = true; iem.rateOverTime = 0; iem.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) }); // two puffs per strike
            var sub = _jet.subEmitters; sub.enabled = true;
            sub.AddSubEmitter(_impact, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.12f);

            // the cloud over the base: big, slow, billowing, hanging in the air a few seconds after the spray stops
            _cloud = Make("PowderCloud", parent, 260, true);
            var cm = _cloud.main;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.2f);
            cm.startColor = new Color(0.95f, 0.95f, 0.93f, 0.34f);
            cm.gravityModifier = -0.012f;
            var csh = _cloud.shape; csh.shapeType = ParticleSystemShapeType.Sphere; csh.radius = 0.35f;
            var csol = _cloud.sizeOverLifetime; csol.enabled = true; csol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.55f, 1, 2.0f));
            var ccol = _cloud.colorOverLifetime; ccol.enabled = true; ccol.color = Fade(0f, 0.8f, 0.18f, new Color(0.88f, 0.88f, 0.86f));
            var crot = _cloud.rotationOverLifetime; crot.enabled = true; crot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            var cn = _cloud.noise; cn.enabled = true; cn.strength = 0.22f; cn.frequency = 0.45f; cn.scrollSpeed = 0.3f;

            // fine dust: small specks that drift down through the light and settle on the floor
            _dust = Make("PowderDust", parent, 700, false);
            var dm = _dust.main;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            dm.startColor = new Color(1f, 1f, 0.98f, 0.55f);
            dm.gravityModifier = 0.03f;
            var dsh = _dust.shape; dsh.shapeType = ParticleSystemShapeType.Sphere; dsh.radius = 0.6f;
            var dcol = _dust.colorOverLifetime; dcol.enabled = true; dcol.color = Fade(0f, 0.9f, 0.1f, Color.white);
            var dn = _dust.noise; dn.enabled = true; dn.strength = 0.08f; dn.frequency = 0.6f;
            var dc = _dust.collision; dc.enabled = true; dc.type = ParticleSystemCollisionType.World; dc.mode = ParticleSystemCollisionMode.Collision3D;
            dc.dampen = 1f; dc.bounce = 0f; dc.lifetimeLoss = 0f; dc.quality = ParticleSystemCollisionQuality.Low; dc.radiusScale = 0.5f;
        }

        /// <summary>
        /// One frame: the jet from the nozzle while spraying (thinner and weaker on a pressure-lost extinguisher, sputtering
        /// as it empties), the cloud and the dust where it lands while it reaches the base (hit), a thin cloud along the
        /// way while it does not.
        /// </summary>
        public void Tick(float dt, bool spraying, bool hitting, bool low, float pressure, Vector3 nozzle, Quaternion aim, Vector3 hit)
        {
            if (_jet == null) return;
            pressure = Mathf.Clamp01(pressure);
            float sputter = pressure < 0.25f ? Mathf.PerlinNoise(Time.time * 9f, 0.3f) : 1f; // the last of it comes in bursts
            _jet.transform.SetPositionAndRotation(nozzle, aim);
            var em = _jet.emission; em.rateOverTime = spraying ? (low ? 170f : 340f) * Mathf.Lerp(0.45f, 1f, pressure) * sputter : 0f;
            var jm = _jet.main; jm.startSpeedMultiplier = (low ? 0.7f : 1f) * Mathf.Lerp(0.55f, 1f, pressure);

            // the cloud and dust, emitted by hand at the hit point (or along the jet): no sub-emitter chains to tune
            if (spraying)
            {
                var at = hitting ? hit : nozzle + aim * Vector3.forward * 1.6f;
                _cloudAcc += dt * (hitting ? 26f : 8f) * Mathf.Lerp(0.5f, 1f, pressure);
                _dustAcc += dt * (hitting ? 70f : 20f);
                Emit(_cloud, at + Vector3.up * 0.15f, ref _cloudAcc);
                Emit(_dust, at + Vector3.up * 0.5f, ref _dustAcc);
            }
        }

        static void Emit(ParticleSystem ps, Vector3 at, ref float acc)
        {
            int n = (int)acc;
            if (n <= 0) return;
            acc -= n;
            ps.transform.position = at;
            ps.Emit(n);
        }

        /// <summary>A last burst where the fire was (the out moment): powder hanging over the base as the flames go.</summary>
        public void Settle(Vector3 at)
        {
            if (_cloud == null) return;
            _cloud.transform.position = at + Vector3.up * 0.3f;
            _cloud.Emit(14);
            _dust.transform.position = at + Vector3.up * 0.8f;
            _dust.Emit(90);
        }

        public void Dispose()
        {
            if (_mat) Object.Destroy(_mat);
        }
    }
}
