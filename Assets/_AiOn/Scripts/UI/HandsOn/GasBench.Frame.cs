// 손으로 익히기, the gas bench: what happens every frame (the other half of GasBench.cs). The rules are ticked, what
// changed is shown and heard once (React), the camera goes to where the new step happens, the model is moved to what
// the rules say (Show) and the callouts follow the step (Parts). Then the scripted solve (the smoke test and a
// reviewer's demo: the same calls the pointer makes).
using System.Collections;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using L = AiOn.Game.HandsOn.GasBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class GasBench
    {
        float _windowShown, _rockerT, _hoodT, _camAt = -1f, _built = -1f;
        int _slips, _order, _shutCount, _camStep = -1;
        bool _wasOpen;

        // ------------------------------------------------------------------ frame

        public override void Tick(float dt)
        {
            var l = _l;
            if (_built < 0f) _built = Time.unscaledTime;
            if (_auto != null)
            {
                var r = l.Turn(_auto, dt * AutoRate);
                if (r == GasTurn.Closed || r == GasTurn.None) _auto = null;
                else if (r == GasTurn.Blocked) { l.Release(_auto); _auto = null; }
            }
            if (_autoWindow && (!l.IsCurrent(L.StepAir) || l.SlideWindow(dt * 1.2))) _autoWindow = false;
            l.Tick(dt);
            React();
            StepCamera();
            Show(dt);
            Parts();
        }

        /// <summary>What changed in the rules this frame, shown and heard once.</summary>
        void React()
        {
            var l = _l;
            int shut = 0;
            foreach (var h in L.Handles) if (l.IsShut(h)) shut++;
            if (shut != _shutCount)
            {
                _shutCount = shut;
                // the handle that just shut: a firm stop, a teal flash on it, a small jolt of the view
                foreach (var h in L.Handles)
                    if (l.IsShut(h) && _tick[h] >= 0f) { _tick[h] = -1f; Studio.Flash(PartOf(h), HandsOnStudio.GlowTeal); }
                UtilityHandles.Play(this, TactileAudio.Settle, 0.8f, 0.95f);
                if (!Options.ReduceMotion) Studio.Kick(Vector3.back, 0.003f);
            }
            if (l.OutOfOrder != _order)
            {
                _order = l.OutOfOrder;
                // not a slip: the light shows the handle that comes first
                var cur = l.Current != null ? PartOf(l.Current.Id) : null;
                if (cur != null) Studio.Flash(cur, HandsOnStudio.GlowTeal);
                UtilityHandles.Play(this, TactileAudio.Press, 0.45f, 0.7f);
            }
            if (l.Slips != _slips)
            {
                _slips = l.Slips;
                // the documented slip: the switch clicks, a spark shows at it, amber light falls on it
                var p = PartOf(l.LastSwitch);
                Studio.Flash(p, HandsOnStudio.GlowAmber);
                if (p != null) _set.Spark(p.WorldCentre + (p.Anchor ? p.Anchor.forward * 0.012f : Vector3.zero));
                UtilityHandles.Play(this, TactileAudio.Press, 0.75f, 1.25f);
            }
            bool open = l.Window >= 1;
            if (open && !_wasOpen)
            {
                _wasOpen = true;
                Studio.Flash(_pWindow, HandsOnStudio.GlowTeal);
                UtilityHandles.Play(this, TactileAudio.Lift, 0.7f);
            }
        }

        /// <summary>The camera goes to where the new step happens: after a beat, never under a hand that is still turning something.</summary>
        void StepCamera()
        {
            int cur = _l.CurrentIndex;
            if (cur != _camStep)
            {
                // the first step waits a moment longer: the whole kitchen is seen before the view goes to the range
                _camAt = Time.unscaledTime + (_camStep < 0 ? 1.3f : 0.6f);
                _camStep = cur;
            }
            if (_camAt < 0f || Time.unscaledTime < _camAt || _grab != null || _auto != null || Studio.Orbit.Dragging) return;
            _camAt = -1f;
            // each framing sits a little under its handle: the "지금" plate and the keys cover the bottom of the picture
            switch (_l.Current?.Id)
            {
                case L.StepKnob: Studio.GoHome(Studio.Table.InverseTransformPoint(_knob.position) + new Vector3(0f, 0.02f, 0f), 0.85f, 10f, 22f); break;
                case L.StepMid: Studio.GoHome(Studio.Table.InverseTransformPoint(_mid.position) + new Vector3(0f, -0.05f, 0f), 0.62f, -10f, 6f); break;
                case L.StepMain: Studio.GoHome(Studio.Table.InverseTransformPoint(_main.position) + new Vector3(0f, -0.08f, 0f), 0.8f, 14f, 4f); break;
                case L.StepAir: Studio.GoHome(TableOf(new Vector3(-0.6f, 0.5f, 0.15f)), 1.75f, -10f, 8f, 0.8f); break;
            }
        }

        /// <summary>Moves the model to what the rules say.</summary>
        void Show(float dt)
        {
            var l = _l;
            bool reduce = Options.ReduceMotion;
            float t = Time.unscaledTime;
            foreach (var h in L.Handles)
            {
                float want = (float)l.Shut(h);
                bool hand = _grab == h || _auto == h;
                float before = _shown[h];
                _shown[h] = reduce && !hand ? want : UtilityHandles.Approach(_shown[h], want, hand ? 22f : 12f, dt);
                // a soft detent every quarter of the way while it turns
                if (_tick[h] >= 0f && _shown[h] - _tick[h] > 0.25f) { _tick[h] = _shown[h]; UtilityHandles.Play(this, TactileAudio.Detent, 0.3f, 0.85f + 0.4f * _shown[h]); }
                else if (_tick[h] >= 0f && _shown[h] < before && _shown[h] < _tick[h] - 0.25f) _tick[h] = _shown[h];
                var tr = HandleOf(h);
                float angle = h == L.PartKnob ? KnobLit * (1f - _shown[h]) : LeverShut * _shown[h];
                tr.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            float flame = l.IsShut(L.PartKnob) ? 0f : Mathf.Max(0f, 1f - _shown[L.PartKnob] * 1.1f);
            _set.SetFlame(flame, t, reduce);

            _windowShown = reduce ? (float)l.Window : UtilityHandles.Approach(_windowShown, (float)l.Window, _grab == L.PartWindow ? 20f : 8f, dt);
            _set.SetWindow(_windowShown, t, dt, reduce);

            _rockerT = Mathf.Max(0f, _rockerT - dt * 1.4f);
            _hoodT = Mathf.Max(0f, _hoodT - dt * 1.4f);
            if (_set.Rocker) _set.Rocker.localRotation = Quaternion.Euler(-12f * Mathf.Clamp01(_rockerT * 2.5f), 0f, 0f);
            if (_set.HoodButton) _set.HoodButton.localPosition = GasBenchSet.HoodButtonAt + new Vector3(0f, 0f, -0.003f * Mathf.Clamp01(_hoodT * 2.5f));
            _set.Tick(dt);
        }

        /// <summary>Which names are on screen, which are ticked, which one the step points at.</summary>
        void Parts()
        {
            var l = _l;
            string cur = l.Current?.Id;
            bool valves = ValveStep, air = cur == L.StepAir;
            UtilityHandles.Mark(_pKnob, valves, l.IsShut(L.PartKnob), cur == L.StepKnob);
            UtilityHandles.Mark(_pMid, valves, l.IsShut(L.PartMid), cur == L.StepMid);
            UtilityHandles.Mark(_pMain, valves, l.IsShut(L.PartMain), cur == L.StepMain);
            UtilityHandles.Mark(_pMeter, cur == L.StepMain, false, false);
            // the beat names the three things in reach and points at none of them: the choice is the player's
            UtilityHandles.Mark(_pWindow, air, l.Window >= 1, false);
            UtilityHandles.Mark(_pLight, air, false, false);
            UtilityHandles.Mark(_pHood, air, false, false);
            bool beat = air || l.Done;
            if (_pWindow != null) _pWindow.Enabled = beat;
            if (_pLight != null) _pLight.Enabled = beat;
            if (_pHood != null) _pHood.Enabled = beat;
        }

        // ------------------------------------------------------------------ the scripted solve

        public override IEnumerator AutoSolve()
        {
            var l = _l;
            foreach (var h in L.Handles)
            {
                if (!l.IsCurrent(h)) continue;
                yield return Wait(1.0f); // the camera comes to the handle
                if (!Grabs(h))
                {
                    OnClick(h);
                    yield return Until(() => l.IsShut(h), 3f);
                }
                else
                {
                    OnGrab(h); OnPress(h, true);
                    float t = 0f;
                    while (t < 4f && !l.IsShut(h))
                    {
                        float k = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 60f;
                        if (HandleFrame(h, out var pivot, out var axis, out var tip))
                            OnDrag(h, UtilityHandles.SteadyDrag(Studio, pivot, axis, tip, ShutSign(h), 6f * k), 0f);
                        t += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    OnRelease(h); OnPress(h, false);
                    if (!l.IsShut(h)) { StartAuto(h); yield return Until(() => l.IsShut(h), 3f); }
                }
                yield return Wait(0.5f);
            }
            if (l.IsCurrent(L.StepAir))
            {
                yield return Wait(1.2f);
                if (Grabs(L.PartWindow))
                {
                    OnGrab(L.PartWindow); OnPress(L.PartWindow, true);
                    float t = 0f;
                    while (t < 4f && !l.Done)
                    {
                        float k = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 60f;
                        OnDrag(L.PartWindow, new Vector2(-4f * k, 0f), 0.02f * k);
                        t += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    OnRelease(L.PartWindow); OnPress(L.PartWindow, false);
                }
                if (!l.Done) { OnAction(ActWindow, true); yield return Until(() => l.Done, 3f); }
                yield return Wait(0.5f);
            }
        }
    }
}
