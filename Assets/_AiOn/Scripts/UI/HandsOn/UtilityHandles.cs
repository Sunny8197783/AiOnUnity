// 손으로 익히기, the utility benches (gas, breaker, flashlight): what they share in Unity. A handle is turned by dragging
// its end: the pointer's movement is read along the way that end moves on the screen (so it follows the hand from any
// angle the player has orbited to), and the screen's drag guide shows that way. Plus loading a model by name (a
// missing file throws, so the screen closes the bench by itself and the story goes on with its old lines), finding a
// node, a part's pick box no smaller than a fingertip, and sounds that never play for the deaf profile.
using System;
using AiOn.Game.HandsOn;
using AiOn.UI.Studio.Polish;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AiOn.UI.HandsOn
{
    public static class UtilityHandles
    {
        /// <summary>The picture's size on the screen (canvas units): the units of a pointer movement.</summary>
        public const float StageWidth = 1420f, StageHeight = 760f;
        /// <summary>The smallest pick box side (m): about a fingertip at the hand-held devices' framing.</summary>
        public const float Fingertip = 0.016f;

        /// <summary>
        /// How the end of a handle moves on the screen per radian of turn (canvas units), for a turn about axis
        /// through pivot, the end being tip away from it (world). False when it cannot be seen.
        /// </summary>
        public static bool ScreenTangent(HandsOnStudio s, Vector3 pivot, Vector3 axis, Vector3 tip, out Vector2 tangent)
        {
            tangent = default;
            if (s == null || axis.sqrMagnitude < 1e-12f) return false;
            axis = axis.normalized;
            var r = tip - Vector3.Project(tip, axis);
            if (r.sqrMagnitude < 1e-10f) return false;
            var p = pivot + tip;
            var d = Vector3.Cross(axis, r); // the end's movement per radian (Unity's sense of a positive turn)
            const float h = 0.02f;
            var a = s.ViewportOf(p, out bool fa);
            var b = s.ViewportOf(p + d * h, out bool fb);
            if (!fa || !fb) return false;
            tangent = new Vector2((b.x - a.x) * StageWidth, (b.y - a.y) * StageHeight) / h;
            return true;
        }

        /// <summary>The turn in degrees (positive about axis) a pointer movement gives when it drags the handle's end.</summary>
        public static float Degrees(HandsOnStudio s, Vector3 pivot, Vector3 axis, Vector3 tip, Vector2 delta, float gain = 1f)
        {
            if (!ScreenTangent(s, pivot, axis, tip, out var t)) return 0f;
            return (float)GasBenchLogic.DragTurn(delta.x, delta.y, t.x, t.y) * Mathf.Rad2Deg * gain;
        }

        /// <summary>The drag guide for a handle: from its end, the way it moves for a turn of sign (+1 positive, -1 negative).</summary>
        public static void Guide(Vector3 pivot, Vector3 axis, Vector3 tip, float sign, float metres, out Vector3 from, out Vector3 to)
        {
            axis = axis.sqrMagnitude > 1e-12f ? axis.normalized : Vector3.forward;
            var r = tip - Vector3.Project(tip, axis);
            from = pivot + tip;
            var d = Vector3.Cross(axis, r);
            to = from + (d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.up) * (metres * Mathf.Sign(sign == 0f ? 1f : sign));
        }

        /// <summary>A pointer movement as it would come from dragging a handle's end steadily: canvas units along its screen tangent.</summary>
        public static Vector2 SteadyDrag(HandsOnStudio s, Vector3 pivot, Vector3 axis, Vector3 tip, float sign, float units)
        {
            if (!ScreenTangent(s, pivot, axis, tip, out var t) || t.sqrMagnitude < 1e-6f) return new Vector2(0f, -units);
            return t.normalized * (units * Mathf.Sign(sign == 0f ? 1f : sign));
        }

        /// <summary>Frame-rate independent easing toward a target (rate per second).</summary>
        public static float Approach(float current, float target, float rate, float dt) =>
            dt <= 0f ? current : Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * dt));

        /// <summary>A wall slice stands on the studio floor: the turntable under it is put away.</summary>
        public static void HideTurntable(HandsOnStudio s)
        {
            if (s == null || s.Studio == null || !s.Studio.Set) return;
            foreach (var n in new[] { "Turntable", "TurntableRim" })
            {
                var t = s.Studio.Set.Find(n);
                if (t) t.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Loads a hands-on model (Resources/HandsOn/...) onto the table and gives it the studio's layer and lights.
        /// Throws when the file is missing: the screen then closes the bench with an error result and the story goes on
        /// with the lines it had before.
        /// </summary>
        public static GameObject Load(HandsOnStudio s, string resource, Vector3 at, float yaw)
        {
            var prefab = Resources.Load<GameObject>(resource);
            if (!prefab) throw new InvalidOperationException($"[HandsOn] the model '{resource}' is not in this build");
            var go = Object.Instantiate(prefab, s.Table, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            s.Studio.Take(go);
            return go;
        }

        /// <summary>A node of a model by name; throws when it is not there (the bench cannot be played without it).</summary>
        public static Transform Need(Transform root, string name)
        {
            var t = PropKit.Find(root, name);
            if (!t) throw new InvalidOperationException($"[HandsOn] node '{name}' is missing from '{(root ? root.name : "?")}'");
            return t;
        }

        /// <summary>The box of every renderer under root in anchor's space, grown to at least min on each side.</summary>
        public static Bounds Box(Transform anchor, Transform root, float min = Fingertip)
        {
            var b = HandsOnStudio.LocalBounds(anchor, root);
            var size = b.size;
            b.size = new Vector3(Mathf.Max(size.x, min), Mathf.Max(size.y, min), Mathf.Max(size.z, min));
            return b;
        }

        /// <summary>One of TactileAudio's sounds for a bench (never for the deaf profile: everything heard is also seen).</summary>
        public static void Play(Bench b, string tactile, float volume = 1f, float pitch = 1f)
        {
            var s = b?.Studio != null ? b.Studio.Sound : null;
            if (s != null && b.Options != null && !b.Options.Deaf) s.Play(tactile, volume, pitch);
        }

        public static void Mark(HandsOnPart p, bool labelled, bool lit, bool attention)
        {
            if (p == null) return;
            p.Labelled = labelled; p.Lit = lit; p.Attention = attention;
        }
    }
}
