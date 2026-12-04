// 손으로 익히기 ("handson"), how the screen is left: skipped (the skip button, "바로 든다", Esc twice), finished (the
// hand-over move, then the result), or solved by the bench's scripted solve (RunAuto, for the player smoke test and a
// reviewer). A bench's HandOver and AutoSolve are run guarded, and the watchdogs in Update close the screen when either
// throws or hangs, so a bench written on this framework can never hold the modal and the cursor for good.
using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public sealed partial class HandsOnScreen
    {
        // ------------------------------------------------------------------ leaving

        /// <summary>Leaves the bench as it is (the skip button, "바로 든다", Esc twice): the result says skipped unless every step was done.</summary>
        public void Skip()
        {
            if (_closing) return;
            _closing = true;
            StopAllCoroutines();
            AutoRunning = false;
            Drop();
            var logic = _bench?.Logic;
            if (logic == null) { End(new JObject { ["id"] = _entry?.Id, ["done"] = false, ["skipped"] = true }); return; }
            logic.Skip();
            End(SafeResult());
        }

        /// <summary>Closes once: the result goes back to the caller.</summary>
        void End(JObject result)
        {
            if (_ended) return;
            _ended = true;
            Finish(result);
        }

        /// <summary>The bench's result, or a plain skipped one when the bench's own Result throws.</summary>
        JObject SafeResult()
        {
            try { var r = _bench?.Logic?.Result(); if (r != null) return r; }
            catch (Exception e) { Debug.LogException(e); }
            return new JObject { ["id"] = _entry?.Id, ["done"] = false, ["skipped"] = true, ["seconds"] = 0, ["mistakes"] = new JArray(), ["steps"] = new JArray() };
        }

        /// <summary>
        /// Runs a bench's coroutine one step at a time so a throw inside it ends it quietly (a nested coroutine that
        /// throws still stops this one: the watchdogs in Update cover that).
        /// </summary>
        static IEnumerator Guarded(IEnumerator body, string what)
        {
            if (body == null) yield break;
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext()) yield break;
                    current = body.Current;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[HandsOn] {what} failed: {e}");
                    yield break;
                }
                yield return current;
            }
        }

        /// <summary>Finishes: the hand-over move plays, then the result goes back to the caller.</summary>
        public void Complete()
        {
            if (_closing || _bench == null) return;
            _closing = true;
            _closeAt = Time.unscaledTime;
            Drop();
            StartCoroutine(Close());
        }

        IEnumerator Close()
        {
            IEnumerator move = null;
            try { move = _bench.HandOver(); } catch (Exception e) { Debug.LogException(e); }
            yield return Guarded(move, "the hand-over");
            if (_studio && _studio.Sound != null) _studio.Sound.StopAll();
            End(SafeResult());
        }

        /// <summary>
        /// Plays the bench's scripted solve (the same calls the pointer makes), then finishes with the hand-over. For
        /// the player smoke test and a reviewer's demo. The player's own input is ignored meanwhile.
        /// </summary>
        public Coroutine RunAuto()
        {
            if (_closing || AutoRunning || _bench == null) return null;
            Drop();
            AutoRunning = true;
            _autoAt = Time.unscaledTime;
            return StartCoroutine(Auto());
        }

        IEnumerator Auto()
        {
            IEnumerator solve = null;
            try { solve = _bench.AutoSolve(); } catch (Exception e) { Debug.LogException(e); }
            yield return Guarded(solve, "the scripted solve");
            AutoRunning = false;
            if (_bench.Logic.Done) Complete(); else Skip();
        }
    }
}
