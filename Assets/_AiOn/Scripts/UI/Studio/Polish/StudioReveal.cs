// The studio's picture coming up out of the dark when a minigame screen opens (competition polish, minigames-a): the
// window slides in (UiAppear) on a black stage, then the lit set fades up over about half a second and settles from a
// hair larger, like eyes adjusting to the scene. A "beat" can dim and lift it again for a moment (the AED's shock, the
// partition breaking through). Reduce motion: the fade only, no scale.
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Studio.Polish
{
    public sealed class StudioReveal : MonoBehaviour
    {
        RawImage _img;
        bool _reduce;
        float _start, _dur, _delay;
        float _beatAt = -10f, _beatDepth, _beatLen;

        /// <summary>Fades <paramref name="img"/> up over <paramref name="seconds"/> after <paramref name="delay"/>.</summary>
        public static StudioReveal On(RawImage img, bool reduceMotion, float seconds = 0.55f, float delay = 0.12f)
        {
            if (!img) return null;
            // never `??` on a UnityEngine.Object: in the editor a missing component comes back as a fake null that `??`
            // keeps, AddComponent never runs and the picture stays black. TryGetComponent gives a true answer.
            if (!img.TryGetComponent(out StudioReveal r)) r = img.gameObject.AddComponent<StudioReveal>();
            r._img = img;
            r._reduce = reduceMotion;
            r._dur = Mathf.Max(0.01f, seconds);
            r._delay = delay;
            r._start = Time.unscaledTime;
            r.Apply();
            return r;
        }

        /// <summary>A moment's dip toward black (<paramref name="depth"/> 0..1) that lifts over <paramref name="seconds"/>.</summary>
        public void Beat(float depth, float seconds)
        {
            _beatAt = Time.unscaledTime;
            _beatDepth = Mathf.Clamp01(depth);
            _beatLen = Mathf.Max(0.05f, seconds);
            enabled = true;
        }

        /// <summary>The picture's brightness at <paramref name="t"/> seconds after opening (0 black, 1 full).</summary>
        public static float Level(float t, float delay, float seconds)
        {
            float k = Mathf.Clamp01((t - delay) / seconds);
            return k * k * (3f - 2f * k);
        }

        void Update() => Apply();

        void Apply()
        {
            if (!_img) return;
            float now = Time.unscaledTime;
            float lv = Level(now - _start, _delay, _dur);
            float since = now - _beatAt;
            if (since < _beatLen) lv *= 1f - _beatDepth * (1f - Mathf.Clamp01(since / _beatLen)); // the dip, lifting
            _img.color = new Color(lv, lv, lv, 1f);
            if (!_reduce)
            {
                float s = 1f + 0.035f * (1f - Level(now - _start, _delay, _dur * 1.8f));
                _img.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (lv >= 0.999f && since >= _beatLen && (now - _start) > _delay + _dur * 1.8f) enabled = false; // settled: stop touching the UI
        }

        void OnEnable() { if (_img) Apply(); }

        /// <summary>Wakes the reveal for a beat (it switches itself off once settled).</summary>
        public void Wake() => enabled = true;
    }
}
