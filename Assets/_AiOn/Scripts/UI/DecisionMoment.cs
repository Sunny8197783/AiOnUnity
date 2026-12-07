using System;
using UnityEngine;

namespace AiOn.UI
{
    /// <summary>
    /// A moment of judgement (a "판단" choice, a decision card): the world slows to a fifth and falls out of focus behind
    /// the choices, then comes back when one is taken. The UI runs on unscaled time, so the cards move at full speed.
    /// Counted, so nested moments end together; a run torn down mid-moment gets its time back (ResetStatics, End).
    /// </summary>
    public sealed class DecisionMoment : MonoBehaviour
    {
        public const float SlowScale = 0.2f, EaseSeconds = 0.35f;

        static DecisionMoment s_inst;
        static int s_count;
        float _k;          // 0 normal .. 1 slowed
        float _normal = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_inst = null; s_count = 0; Began = null; Ended = null; }

        /// <summary>A moment started (the first of nested ones): its topic ("fire", "report"... from a screen's own
        /// judgement; null from the overlay's talk and cards, which show 도우미 모드's card themselves). CompanionPanel listens.</summary>
        public static event Action<string> Began;
        /// <summary>The last moment ended.</summary>
        public static event Action Ended;

        /// <summary>Time scale at progress k (0 = the scale before, 1 = slowed), eased (pure; tested).</summary>
        public static float ScaleAt(float normal, float k) => Mathf.Lerp(normal, Mathf.Min(normal, SlowScale), HudMotion.OutCubic(k));

        /// <summary>True while a moment is on.</summary>
        public static bool Active => s_count > 0;

        /// <summary>Starts a moment; dispose the result to end it. Does nothing outside play mode.</summary>
        public static IDisposable Begin(string topic = null)
        {
            if (!Application.isPlaying) return null;
            if (!s_inst)
            {
                var go = new GameObject("DecisionMoment");
                DontDestroyOnLoad(go);
                s_inst = go.AddComponent<DecisionMoment>();
            }
            if (s_count++ == 0)
            {
                // a moment begun while the last one is still easing back keeps that one's base: the scale now is mid-ease
                // (between the slowed and the normal), and taking it as normal would leave the game slowed afterwards
                if (s_inst._k <= 0f) s_inst._normal = Time.timeScale > 0.01f ? Time.timeScale : 1f;
                AiOn.Rendering.AtmosphereDirector.Focus(true);
                UiSound.Play("radio");
                try { Began?.Invoke(topic); } catch (Exception e) { Debug.LogException(e); }
            }
            return new Handle();
        }

        static void End()
        {
            if (s_count <= 0) return;
            if (--s_count == 0)
            {
                AiOn.Rendering.AtmosphereDirector.Focus(false);
                try { Ended?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>Ends every moment at once (the overlay torn down mid-choice: its awaits never resume).</summary>
        public static void Reset() { while (s_count > 0) End(); }

        void Update()
        {
            float want = s_count > 0 ? 1f : 0f;
            // back to normal and written: nothing to do (while a moment is on, keep writing: a pause someone took and gave
            // back meanwhile, e.g. 도우미 모드's card, restores the scale from before the slow-down)
            if (want <= 0f && _k <= 0f) return;
            _k = Mathf.MoveTowards(_k, want, Time.unscaledDeltaTime / EaseSeconds);
            float target = _k <= 0f ? _normal : ScaleAt(_normal, _k);
            // a pause (scale 0) set by someone else in the meantime is theirs: leave it
            if (Time.timeScale > 0.001f && !Mathf.Approximately(Time.timeScale, target)) Time.timeScale = target;
        }

        void OnDestroy()
        {
            if (s_inst != this) return;
            if (_k > 0f && Time.timeScale > 0.001f) Time.timeScale = _normal;
            s_inst = null; s_count = 0;
        }

        sealed class Handle : IDisposable
        {
            bool _done;
            public void Dispose() { if (_done) return; _done = true; End(); }
        }
    }
}
