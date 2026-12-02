// A tiny tween runner for the code-built screens (competition polish, minigames-b): steps a function of 0..1 over a
// duration on unscaled time (screens run while the world is held), then calls done. It lives on the object it moves,
// so a screen torn down mid-animation takes its tweens with it and nothing touches a destroyed object.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiOn.UI.Polish
{
    public sealed class Tween : MonoBehaviour
    {
        sealed class Job { public string Key; public float Start, Dur; public Action<float> Step; public Action Done; }

        readonly List<Job> _jobs = new();

        /// <summary>
        /// Runs <paramref name="step"/>(0..1) on <paramref name="host"/> for <paramref name="dur"/> seconds. A job with the
        /// same key on the same object is replaced (finished at its end state first). dur 0 steps once at 1.
        /// </summary>
        public static void Run(GameObject host, float dur, Action<float> step, Action done = null, string key = null)
        {
            if (!host) return;
            if (dur <= 0 || !Application.isPlaying)
            {
                step?.Invoke(1f);
                done?.Invoke();
                return;
            }
            if (!host.TryGetComponent(out Tween t)) t = host.AddComponent<Tween>(); // not ??: Unity's fake null
            if (key != null)
                for (int i = t._jobs.Count - 1; i >= 0; i--)
                    if (t._jobs[i].Key == key) { var old = t._jobs[i]; t._jobs.RemoveAt(i); Safe(old.Step, 1f); Safe(old.Done); }
            t._jobs.Add(new Job { Key = key, Start = Time.unscaledTime, Dur = dur, Step = step, Done = done });
            Safe(step, 0f);
        }

        /// <summary>Drops the jobs with this key (no end state).</summary>
        public static void Stop(GameObject host, string key)
        {
            if (!host || !host.TryGetComponent(out Tween t)) return;
            t._jobs.RemoveAll(j => j.Key == key);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _jobs.Count; i++)
            {
                var j = _jobs[i];
                float k = Mathf.Clamp01((now - j.Start) / j.Dur);
                Safe(j.Step, k);
                if (k >= 1f)
                {
                    _jobs.RemoveAt(i--);
                    Safe(j.Done);
                }
            }
        }

        static void Safe(Action<float> a, float v)
        {
            if (a == null) return;
            try { a(v); } catch (Exception e) { Debug.LogException(e); }
        }

        static void Safe(Action a)
        {
            if (a == null) return;
            try { a(); } catch (Exception e) { Debug.LogException(e); }
        }
    }
}
