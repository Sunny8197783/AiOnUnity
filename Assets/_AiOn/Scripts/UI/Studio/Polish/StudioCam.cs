// A studio camera with a little life (competition polish, minigames-a): it eases between framings (a push-in on the
// chest when the presses start, a crane up when the paramedics take over, a lean to the door handle when it is
// touched), breathes with a slow handheld sway, dips with each chest press and takes a jolt from a kick. With reduce
// motion it cuts between framings and never sways, dips or shakes. MiniStudio.Aim stays the one way the camera is
// placed; a still studio is asked for a new picture only while something here moves.
using UnityEngine;

namespace AiOn.UI.Studio.Polish
{
    public sealed class StudioCam : MonoBehaviour
    {
        MiniStudio _s;
        bool _reduce;

        Vector3 _fromEye, _fromAt, _toEye, _toAt;
        float _fromFov, _toFov, _t, _dur;
        bool _has;

        /// <summary>The handheld sway: metres of drift and degrees of turn at full strength (0 = a locked-off tripod).</summary>
        public float SwayMetres = 0.004f, SwayDegrees = 0.18f;
        /// <summary>How fast the sway wanders (Hz-ish; a slow breath).</summary>
        public float SwayRate = 0.35f;

        float _dip;           // 0..1 how far the press has the camera down
        float _dipMetres = 0.006f;
        Vector3 _kick, _kickVel; // a jolt, sprung back to rest
        float _seed;

        public bool Reduce => _reduce;
        /// <summary>True while easing between framings.</summary>
        public bool Moving => _has && _t < _dur;

        public static StudioCam On(MiniStudio s, bool reduceMotion)
        {
            if (s == null) return null;
            // TryGetComponent, not `??`: the editor's fake-null for a missing component would skip AddComponent (no moves, no sway)
            if (!s.TryGetComponent(out StudioCam c)) c = s.gameObject.AddComponent<StudioCam>();
            c._s = s;
            c._reduce = reduceMotion;
            c._seed = Random.value * 100f;
            return c;
        }

        /// <summary>Jumps to a framing now (the build, reduce motion, or a cut).</summary>
        public void Cut(Vector3 eye, Vector3 at, float fov)
        {
            _fromEye = _toEye = eye; _fromAt = _toAt = at; _fromFov = _toFov = fov;
            _t = _dur = 0; _has = true;
            Apply();
        }

        /// <summary>Eases to a framing over <paramref name="seconds"/> (a cut with reduce motion).</summary>
        public void Go(Vector3 eye, Vector3 at, float fov, float seconds)
        {
            if (!_has || _reduce || seconds <= 0) { Cut(eye, at, fov); return; }
            Base(out _fromEye, out _fromAt, out _fromFov);
            _toEye = eye; _toAt = at; _toFov = fov;
            _t = 0; _dur = seconds;
        }

        /// <summary>The press as 0..1: the view sinks a few millimetres with the rescuer's body (none with reduce motion).</summary>
        public void Press(float press01, float metres = 0.006f) { _dip = _reduce ? 0f : Mathf.Clamp01(press01); _dipMetres = metres; }

        /// <summary>A jolt (a kick against the partition): <paramref name="metres"/> of push along <paramref name="dir"/> (set space), sprung back.</summary>
        public void Kick(Vector3 dir, float metres)
        {
            if (_reduce) return;
            _kickVel += dir.normalized * metres * 28f;
        }

        void Base(out Vector3 eye, out Vector3 at, out float fov)
        {
            float k = _dur <= 0 ? 1f : Ease(Mathf.Clamp01(_t / _dur));
            eye = Vector3.LerpUnclamped(_fromEye, _toEye, k);
            at = Vector3.LerpUnclamped(_fromAt, _toAt, k);
            fov = Mathf.LerpUnclamped(_fromFov, _toFov, k);
        }

        /// <summary>Smootherstep: no jerk at either end of a move.</summary>
        public static float Ease(float x) => x * x * x * (x * (x * 6f - 15f) + 10f);

        void LateUpdate()
        {
            if (!_s || !_has) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool moving = Moving;
            if (moving) _t += dt;
            // the jolt: a stiff spring back to rest
            if (_kick.sqrMagnitude > 1e-10f || _kickVel.sqrMagnitude > 1e-8f)
            {
                // stepped at 1/240 s: a single explicit step of a long frame made the spring diverge (the camera flew off)
                for (float left = dt; left > 0f; left -= 1f / 240f)
                {
                    float h = Mathf.Min(left, 1f / 240f);
                    var a = -_kick * 260f - _kickVel * 18f;
                    _kickVel += a * h;
                    _kick += _kickVel * h;
                }
                if (float.IsNaN(_kick.x + _kick.y + _kick.z) || _kick.sqrMagnitude > 1f) { _kick = Vector3.zero; _kickVel = Vector3.zero; }
                moving = true;
            }
            Apply();
            bool sway = !_reduce && (SwayMetres > 0 || SwayDegrees > 0);
            if ((moving || sway || _dip > 0) && !_s.Live) _s.Invalidate(); // a still set: draw while the camera moves
        }

        void Apply()
        {
            Base(out var eye, out var at, out var fov);
            var fwd = (at - eye).sqrMagnitude > 1e-10f ? (at - eye).normalized : Vector3.forward;
            if (!_reduce)
            {
                float t = Time.unscaledTime * SwayRate + _seed;
                var right = Vector3.Cross(Vector3.up, fwd).normalized;
                var up = Vector3.Cross(fwd, right);
                // two octaves of smooth noise each way, centred: a held camera, never a vibrating one
                float nx = Wander(t, 0.0f), ny = Wander(t, 3.7f), nz = Wander(t, 7.1f);
                eye += (right * nx + up * ny * 0.7f + fwd * nz * 0.4f) * SwayMetres;
                at += (right * Wander(t, 11.3f) + up * Wander(t, 15.9f)) * Mathf.Tan(SwayDegrees * Mathf.Deg2Rad) * Vector3.Distance(eye, at);
                eye += Vector3.down * (_dip * _dipMetres) + fwd * (_dip * _dipMetres * 0.5f);
                at += Vector3.down * (_dip * _dipMetres * 0.6f);
                eye += _kick; at += _kick * 0.6f;
            }
            _s.Aim(eye, at, fov);
        }

        /// <summary>Smooth noise in -1..1 (two octaves of Perlin), so the sway has no period a viewer can lock on to.</summary>
        public static float Wander(float t, float lane)
        {
            float a = Mathf.PerlinNoise(t, lane) - 0.5f;
            float b = Mathf.PerlinNoise(t * 2.3f + 5.1f, lane + 1.3f) - 0.5f;
            return Mathf.Clamp((a * 2f) * 0.75f + (b * 2f) * 0.25f, -1f, 1f);
        }
    }
}
