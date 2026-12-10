using UnityEngine;

namespace AiOn.People
{
    /// <summary>
    /// Fits a hand-held phone to the animated hand every frame, after the animator posed the fingers. The "phone" clips
    /// (PersonClips: m_cell_phone_talk_01, f_cell_phone_textmessage) were authored for a different phone and curl the
    /// fingers toward the palm, so a slab placed at a fixed bind-pose offset had the fingertips coming out of the screen.
    /// Here the slab keeps its orientation in the palm (screen facing out of the hand, long side along the fingers) and
    /// <see cref="Fit"/> moves it so no finger is inside it: the fingers stay behind its back and the thumb either rests
    /// on the screen or wraps its side. Added by <see cref="PersonProps"/> to a phone built on a Rocketbox palm grip;
    /// bone lookups are cached on the first frame, nothing is allocated per frame. Holds no statics.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class PhoneGrip : MonoBehaviour
    {
        /// <summary>The phone slab: width (across the knuckles), height (along the fingers), thickness (m).</summary>
        public static readonly Vector3 Size = new(0.07f, 0.145f, 0.009f);
        /// <summary>Skin around a finger bone's line (m): the pad of a finger is this far from its bone.</summary>
        public const float FingerSkin = 0.009f;
        /// <summary>Skin around the thumb tip's bone line (m).</summary>
        public const float ThumbSkin = 0.009f;
        /// <summary>The back face never comes closer to the palm surface than this (m): the old placement's back.</summary>
        public const float MinBack = 0.004f;
        /// <summary>The phone's lower edge stops this far short of the farthest fingertip, so the tips wrap the edge (m).</summary>
        public const float EdgeShort = 0.005f;
        /// <summary>A thumb on the screen sits at least this far inside the screen's side (m).</summary>
        public const float ThumbInset = 0.008f;
        /// <summary>A thumb wrapping the side clears the phone's edge by this much beyond its skin (m).</summary>
        public const float ThumbClear = 0.002f;
        /// <summary>Limits on the phone centre in the palm (m): along the fingers (from the palm centre) and across.</summary>
        public const float AlongMin = -0.055f, AlongMax = 0.0f, AcrossMax = 0.03f;
        /// <summary>Where the phone sits when there are no fingers to fit (m, palm frame): along, across.</summary>
        public const float DefaultAlong = -0.035f, DefaultAcross = 0.005f;

        /// <summary>Joints sampled per finger (proximal, intermediate, distal, tip) and the midpoints between them.</summary>
        const int PerFinger = 7, Fingers = 4;

        public Animator anim;
        public bool right = true;
        /// <summary>The palm grip the phone is parented to (PersonRig.GripR).</summary>
        public Transform grip;

        Transform[] _bones; // per finger: proximal, intermediate, distal; then thumb intermediate, thumb distal
        Transform[] _tips;  // per finger then thumb: the end bone's child (a "Nub"), when the rig has one
        readonly Vector3[] _pts = new Vector3[PerFinger * Fingers];
        bool _looked, _ok;

        void LateUpdate() => Apply();

        /// <summary>Re-fits the phone to the hand as it is posed now; keeps the current pose when the rig lacks finger bones.</summary>
        public void Apply()
        {
            if (!grip) return;
            if (!_looked) Look();
            if (!_ok) return;
            for (int i = 0; i < _bones.Length; i++) if (!_bones[i]) { _ok = false; return; }
            for (int f = 0; f < Fingers; f++)
            {
                var j0 = _bones[f * 3].position;
                var j1 = _bones[f * 3 + 1].position;
                var j2 = _bones[f * 3 + 2].position;
                var j3 = Tip(_tips[f], j1, j2, 0.85f);
                int o = f * PerFinger;
                _pts[o] = j0; _pts[o + 1] = (j0 + j1) * 0.5f; _pts[o + 2] = j1; _pts[o + 3] = (j1 + j2) * 0.5f;
                _pts[o + 4] = j2; _pts[o + 5] = (j2 + j3) * 0.5f; _pts[o + 6] = j3;
            }
            var t1 = _bones[Fingers * 3].position;
            var t2 = _bones[Fingers * 3 + 1].position;
            var thumbTip = Tip(_tips[Fingers], t1, t2, 0.9f);
            var rot = grip.rotation;
            var (pos, prot) = Fit(grip.position, rot * PersonRig.PalmNormal(right), rot * Vector3.up, rot * Vector3.forward,
                _pts, _pts.Length, thumbTip, true, Size);
            transform.SetPositionAndRotation(pos, prot);
        }

        static Vector3 Tip(Transform nub, Vector3 a, Vector3 b, float k) => nub ? nub.position : b + (b - a) * k;

        void Look()
        {
            _looked = true;
            if (!anim || !anim.isHuman) return;
            var fingers = right
                ? new[]
                {
                    HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
                    HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
                    HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
                    HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
                    HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
                }
                : new[]
                {
                    HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
                    HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
                    HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
                    HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
                    HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
                };
            _bones = new Transform[fingers.Length];
            for (int i = 0; i < fingers.Length; i++)
            {
                _bones[i] = anim.GetBoneTransform(fingers[i]);
                if (!_bones[i]) return;
            }
            _tips = new Transform[Fingers + 1];
            for (int f = 0; f < Fingers; f++) _tips[f] = FirstChild(_bones[f * 3 + 2]);
            _tips[Fingers] = FirstChild(_bones[Fingers * 3 + 1]);
            _ok = true;
        }

        /// <summary>The end bone's child (Rocketbox "…Nub"), skipping anything a prop hung there.</summary>
        static Transform FirstChild(Transform t)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (!c.name.StartsWith("Prop_") && !c.name.StartsWith("Grip_")) return c;
            }
            return null;
        }

        /// <inheritdoc cref="Fit(Vector3, Vector3, Vector3, Vector3, Vector3[], int, Vector3, bool, Vector3)"/>
        public static (Vector3 pos, Quaternion rot) Fit(Vector3 palm, Vector3 normal, Vector3 up, Vector3 across,
            Vector3[] fingers, Vector3 thumbTip, Vector3 size) =>
            Fit(palm, normal, up, across, fingers, fingers?.Length ?? 0, thumbTip, true, size);

        /// <summary>
        /// Where the phone goes in a posed hand (pure maths; tested). The palm frame: <paramref name="palm"/> the palm
        /// surface's centre, <paramref name="normal"/> out of the palm (the screen faces this way), <paramref name="up"/>
        /// toward the wrist (the phone's long side runs along it), <paramref name="across"/> from the little finger to
        /// the index (the thumb's side). <paramref name="fingers"/> are points on the finger bones' lines (joints and
        /// between), <paramref name="thumbTip"/> the thumb's tip on its bone line. Returns the slab's centre and a
        /// rotation with local z the screen normal and local y toward the wrist (box of <paramref name="size"/>).
        /// <list type="number">
        /// <item>Along the fingers: the lower edge stops <see cref="EdgeShort"/> short of the farthest fingertip.</item>
        /// <item>Across: centred, moved toward the thumb until its tip is <see cref="ThumbInset"/> inside the screen.</item>
        /// <item>Depth: the back face clears every finger point under the phone by <see cref="FingerSkin"/>.</item>
        /// <item>A thumb that would then be inside the slab moves the phone away from it until the thumb wraps the side
        /// (or, when the limits stop that, the phone comes out in front of it).</item>
        /// </list>
        /// </summary>
        public static (Vector3 pos, Quaternion rot) Fit(Vector3 palm, Vector3 normal, Vector3 up, Vector3 across,
            Vector3[] fingers, int count, Vector3 thumbTip, bool hasThumb, Vector3 size)
        {
            var n = normal.sqrMagnitude > 1e-10f ? normal.normalized : Vector3.left;
            var u = Vector3.ProjectOnPlane(up, n);
            u = u.sqrMagnitude > 1e-10f ? u.normalized : Vector3.ProjectOnPlane(Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.forward, n).normalized;
            var a = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(across, n), u);
            if (a.sqrMagnitude < 1e-10f) a = Vector3.Cross(n, u);
            a.Normalize();
            float hw = size.x * 0.5f, hh = size.y * 0.5f, d = size.z;
            if (fingers == null) count = 0;
            count = Mathf.Min(count, fingers?.Length ?? 0);

            // 1. along the fingers
            float along = DefaultAlong;
            if (count > 0)
            {
                float tipMost = float.MaxValue;
                for (int i = 0; i < count; i++) tipMost = Mathf.Min(tipMost, Vector3.Dot(fingers[i] - palm, u));
                along = Mathf.Clamp(tipMost + EdgeShort + hh, AlongMin, AlongMax);
            }

            // 2. across: the thumb's tip over the screen
            float ta = 0, tu = 0, tn = 0;
            if (hasThumb)
            {
                var tp = thumbTip - palm;
                ta = Vector3.Dot(tp, a); tu = Vector3.Dot(tp, u); tn = Vector3.Dot(tp, n);
            }
            float acr = DefaultAcross;
            if (hasThumb && tn > 0f && ta > acr + hw - ThumbInset) acr = ta - hw + ThumbInset;
            acr = Mathf.Clamp(acr, -AcrossMax, AcrossMax);

            // 3. depth: behind the fingers under the phone
            float back = Back(palm, n, u, a, fingers, count, along, acr, hw, hh);

            // 4. a thumb inside the slab wraps the side instead
            if (hasThumb && ThumbInside(ta, tu, tn, along, acr, back, hw, hh, d))
            {
                acr = Mathf.Clamp(ta - hw - ThumbSkin - ThumbClear, -AcrossMax, AcrossMax);
                back = Back(palm, n, u, a, fingers, count, along, acr, hw, hh);
                if (ThumbInside(ta, tu, tn, along, acr, back, hw, hh, d)) back = Mathf.Max(back, tn + ThumbSkin);
            }

            var pos = palm + a * acr + u * along + n * (back + d * 0.5f);
            return (pos, Quaternion.LookRotation(n, u));
        }

        /// <summary>The back face's depth along the palm normal clearing every finger point over the footprint.</summary>
        static float Back(Vector3 palm, Vector3 n, Vector3 u, Vector3 a, Vector3[] fingers, int count, float along, float acr, float hw, float hh)
        {
            float back = MinBack;
            for (int i = 0; i < count; i++)
            {
                var p = fingers[i] - palm;
                if (Mathf.Abs(Vector3.Dot(p, a) - acr) > hw + FingerSkin) continue;
                if (Mathf.Abs(Vector3.Dot(p, u) - along) > hh + FingerSkin) continue;
                back = Mathf.Max(back, Vector3.Dot(p, n) + FingerSkin);
            }
            return back;
        }

        static bool ThumbInside(float ta, float tu, float tn, float along, float acr, float back, float hw, float hh, float d) =>
            Mathf.Abs(ta - acr) < hw + ThumbSkin && Mathf.Abs(tu - along) < hh + ThumbSkin
            && tn > back - ThumbSkin && tn < back + d + ThumbSkin;
    }
}
