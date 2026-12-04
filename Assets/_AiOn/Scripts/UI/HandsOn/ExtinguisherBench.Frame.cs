// 손으로 익히기, the extinguisher bench: what happens every frame (the other half of ExtinguisherBench.cs). The rules are
// ticked, what changed is shown and heard once (React), the camera goes to where the new step happens, the model is
// moved to what the rules say (Show) and the callouts follow the step (Parts). Then the scripted solve (the smoke test
// and a reviewer's demo: the same calls the pointer makes) and the hand-over when the bench is finished.
using System.Collections;
using AiOn.Game.HandsOn;
using AiOn.Story;
using AiOn.UI.Polish;
using UnityEngine;
using L = AiOn.Game.HandsOn.ExtinguisherBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class ExtinguisherBench
    {
        // ------------------------------------------------------------------ frame

        public override void Tick(float dt)
        {
            var l = _l;
            if (_pulling) AutoPull(dt);
            if (_aimStepping)
            {
                float a = Mathf.MoveTowards((float)l.Aim, _aimGoal, dt * 1.5f);
                l.SetAim(a);
                if (Mathf.Abs(a - _aimGoal) < 0.001f) _aimStepping = false;
            }
            Look(dt);
            Gauge(dt);
            l.Tick(dt);
            React();
            StepCamera();
            Show(dt);
            Parts();
        }

        bool InView(HandsOnPart p)
        {
            var v = Studio.ViewportOf(p.WorldCentre, out bool front);
            return front && v.x > 0.06f && v.x < 0.94f && v.y > 0.06f && v.y < 0.94f;
        }

        void Look(float dt)
        {
            if (!_l.IsCurrent(L.StepLook)) return;
            for (int i = 0; i < L.LookParts.Length; i++)
            {
                string id = L.LookParts[i];
                if (_l.HasSeen(id)) continue;
                var p = PartOf(id);
                bool facing = p != null && Studio.Facing(p) > 0.5f && Studio.DistanceTo(p) < 2.2f && InView(p);
                _dwell[i] = facing ? _dwell[i] + dt : 0f;
                if (_dwell[i] >= Dwell) _l.See(id);
            }
        }

        void Gauge(float dt)
        {
            if (!_l.IsCurrent(L.StepGauge)) return;
            bool close = Studio.Facing(_pGauge) > 0.8f && Studio.DistanceTo(_pGauge) < 0.56f && InView(_pGauge) && !Studio.Orbit.Going;
            _gaugeDwell = close ? _gaugeDwell + dt : 0f;
            if (_gaugeDwell >= Dwell) _l.ReadGauge();
        }

        /// <summary>What changed in the rules this frame, shown and heard once.</summary>
        void React()
        {
            var l = _l;
            if (l.Seen.Count != _seen)
            {
                _seen = l.Seen.Count;
                foreach (var id in L.LookParts) { var p = PartOf(id); if (p != null && l.HasSeen(id) && !p.Lit) Studio.Flash(p, HandsOnStudio.GlowTeal); }
                Snd(TactileAudio.Detent, 0.6f, 1f + 0.08f * _seen);
            }
            if (l.GaugeRead && !_wasGauge)
            {
                _wasGauge = true;
                if (!Options.ReduceMotion) _needle.Tap(0.5f); // the needle answers the look: it quivers and settles on its reading
                Snd(TactileAudio.Detent, 0.6f);
            }
            if (l.SealOff && !_wasSeal)
            {
                _wasSeal = true;
                _m.PopSeal();
                Clip(ExtinguisherAudio.Clip("seal"), 0.7f);
            }
            if (l.Hand != _hand)
            {
                _hand = l.Hand;
                Snd(TactileAudio.Press, 0.45f, l.Hand == L.HandBody ? 0.85f : 1.1f);
                if (l.Hand == L.HandBody) Studio.Flash(_pBody, HandsOnStudio.GlowTeal);
            }
            if (l.Slips != _slips)
            {
                _slips = l.Slips;
                // the amber line names the reason; the light falls on the part that causes it
                var at = l.LastSlip == L.SlipPinLever ? _pLever : l.LastSlip == L.SlipPinSeal ? _pSeal : _pPin;
                Studio.Flash(at, HandsOnStudio.GlowAmber);
                Snd(TactileAudio.Press, 0.6f, 0.62f);
            }
            if (l.PinOut && !_wasPin)
            {
                _wasPin = true; _pulling = false;
                _m.PopPin();
                Clip(ExtinguisherAudio.Clip("pin"), 0.8f);
                Studio.Kick(Vector3.forward, 0.004f);
            }
            if (l.NozzleOut && !_wasNozzle)
            {
                _wasNozzle = true;
                _m.TakeNozzle();
                Snd(TactileAudio.Lift, 0.7f);
            }
            if (l.Spraying != _wasSpray)
            {
                _wasSpray = l.Spraying;
                if (l.Spraying) { Clip(ExtinguisherAudio.Clip("lever"), 0.6f); Studio.Kick(Vector3.forward, 0.003f); }
            }
            if (l.Swept && !_wasSwept) { _wasSwept = true; Snd(TactileAudio.Detent, 0.7f, 1.2f); }
            if (l.Done && !_wasDone) { _wasDone = true; _l.Squeeze(false); }
        }

        /// <summary>The camera goes to where the new step happens: after a beat, never under a hand that is still dragging a part or turning the view.</summary>
        void StepCamera()
        {
            int cur = _l.CurrentIndex;
            if (cur != _camStep) { _camStep = cur; _camAt = Time.unscaledTime + 0.5f; }
            if (_camAt < 0f || Time.unscaledTime < _camAt || _grab != null || Studio.Orbit.Dragging) return;
            _camAt = -1f;
            switch (_l.Current?.Id)
            {
                case L.StepGauge:
                {
                    // going to the gauge is the step, so the angle stays the player's: only the point the view turns and
                    // zooms about moves onto the gauge (the wheel alone then brings it close), and it comes no nearer
                    Studio.SetHome(GaugeCentre, 0.9f, 0f, 6f);
                    // (a view already on its way, to the gauge after a click on it, is left to arrive)
                    var o = Studio.Orbit;
                    if (!o.Going) o.Go(o.Yaw, o.Pitch, System.Math.Min(o.ZoomTarget, 1.2), GaugeCentre.x, GaugeCentre.y, GaugeCentre.z, 0.5);
                    break;
                }
                case L.StepSeal: Studio.GoHome(PinCentre, PinDistance, 48f, 22f); break;
                case L.StepPin: Studio.SetHome(PinCentre, PinDistance, 48f, 22f); break; // already there from the seal
                case L.StepNozzle: Studio.GoHome(NozzleCentre, 1.4f, 62f, 12f); break;
                case L.StepSqueeze: Studio.GoHome(SprayCentre, 2.3f, 14f, 24f, 0.8f); break;
            }
        }

        /// <summary>Moves the model to what the rules say.</summary>
        void Show(float dt)
        {
            var l = _l;
            bool reduce = Options.ReduceMotion;
            float t = Time.unscaledTime;

            // the pin: under the hand it follows the pull; let go, it springs back to rest
            if (!l.PinOut)
            {
                bool held = _grab == L.PartPin || _pulling;
                if (held)
                {
                    _pinShown = Mathf.MoveTowards(_pinShown, (float)l.PinProgress, dt * 7f);
                    if (l.PinProgress - _pinTick > 0.22) { _pinTick = (float)l.PinProgress; Snd(TactileAudio.Detent, 0.3f, 0.8f + 0.5f * _pinTick); }
                }
                else
                {
                    _pinTick = 0f;
                    _pinSpring.Target = (float)l.PinProgress;
                    if (reduce) _pinSpring.Rest(); else _pinSpring.Advance(dt);
                    _pinShown = _pinSpring.Value;
                }
                bool bound = held && (l.LastPull == PinPull.BoundByLever || l.LastPull == PinPull.BoundBySeal);
                var shake = bound && !reduce ? new Vector3(Mathf.Sin(t * 61f) * 0.0005f, Mathf.Sin(t * 47f) * 0.0004f, 0f) : Vector3.zero;
                _m.SetPin(_pinShown, shake);
            }
            _m.SetSeal((float)l.SealProgress);
            _liftShown = Mathf.MoveTowards(_liftShown, (float)l.NozzleProgress, dt * (_grab == L.PartNozzle ? 14f : 5f));
            _m.Lift(l.NozzleOut ? 1f : _liftShown);

            // the lever: fully down while it discharges; held by the pin it barely moves
            float want = l.Spraying ? 1f : l.Squeezing ? (l.PinOut ? 0.6f : 0.12f) : 0f;
            _squeeze = Mathf.MoveTowards(_squeeze, want, dt * 9f);
            _m.Kit.SetSqueeze(_squeeze);

            // what drives the jet: what is left, times its strength (a pressure-lost one comes out weakly)
            float pressure = Mathf.Clamp01((float)l.Pressure);
            _needle.Target = (float)l.Needle + (l.Spraying && !reduce ? (Mathf.PerlinNoise(t * 13f, 2.1f) - 0.5f) * 0.02f : 0f);
            if (reduce) _needle.Rest(); else _needle.Advance(dt);
            _m.Kit.SetNeedle(_needle.Value);

            // where the hand is: the glove on the lever, or the band on the tank
            bool handsOn = l.Reached(L.StepSeal);
            _m.HandOnLever(_handover || (handsOn && l.Hand == L.HandLever));
            _m.Grip(handsOn && !_handover && (l.Hand == L.HandBody || !l.PinOut), l.Hand == L.HandBody);

            if (l.Reached(L.StepNozzle)) _m.ShowTarget();
            _aimShown = dt <= 0f || reduce ? (float)l.Aim : Mathf.Lerp(_aimShown, (float)l.Aim, 1f - Mathf.Exp(-14f * dt));
            _m.Aim(_aimShown);
            var tremble = l.Spraying && !reduce
                ? new Vector3(Mathf.PerlinNoise(t * 21f, 0.4f) - 0.5f, Mathf.PerlinNoise(0.8f, t * 17f) - 0.5f, 0.4f) * 0.004f
                : Vector3.zero;
            _m.Tick(dt, tremble);
            for (int i = 0; i < 3; i++) _m.Cover(i, (float)l.Cover(i));
            // still in its clip, the powder goes straight down onto the plate (wasted), not onto the boards
            if (_m.Powder != null) _m.Powder.Tick(dt, l.Spraying, pressure, _m.NozzleWorld, _m.NozzleAim, l.FromClip ? _m.ClipLandWorld : _m.LandWorld);

            // the discharge is heard as it is seen: a hard start, a tail when the hand lets go
            _roar = ExtinguisherAudio.Envelope(_roar, l.Spraying, dt);
            var snd = Studio.Sound;
            if (snd != null && !Options.Deaf)
                snd.Loop("roar", ExtinguisherAudio.Clip("roar"), 0.5f * _roar * Mathf.Lerp(0.55f, 1f, pressure), Mathf.Lerp(0.88f, 1f, pressure));
        }

        static void Mark(HandsOnPart p, bool labelled, bool lit, bool attention)
        {
            if (p == null) return;
            p.Labelled = labelled; p.Lit = lit; p.Attention = attention;
        }

        /// <summary>Which names are on screen, which are ticked, which one the step points at.</summary>
        void Parts()
        {
            var l = _l;
            string cur = l.Current?.Id;
            bool look = cur == L.StepLook, seal = cur == L.StepSeal, pin = cur == L.StepPin, nozzle = cur == L.StepNozzle, squeeze = cur == L.StepSqueeze;
            Mark(_pGauge, look || cur == L.StepGauge, look ? l.HasSeen(L.PartGauge) : l.GaugeRead, cur == L.StepGauge);
            Mark(_pPin, look || seal || pin, look ? l.HasSeen(L.PartPin) : l.PinOut, pin && l.Hand == L.HandBody);
            Mark(_pNozzle, look || nozzle || squeeze, look ? l.HasSeen(L.PartNozzle) : l.NozzleOut, nozzle);
            Mark(_pSeal, seal, false, seal);
            Mark(_pLever, seal || pin || squeeze, false, squeeze);
            Mark(_pBody, seal || pin, l.Hand == L.HandBody, pin && l.Hand == L.HandLever);
            // once read, the callout carries the date itself (the sticker's print is too small to read on the plate)
            if (l.LabelRead && _pLabel.Label != L.LabelDate) _pLabel.Label = L.LabelDate;
            Mark(_pLabel, l.LabelRead ? !l.Reached(L.StepSeal) : cur == L.StepGauge || (look && l.Seen.Count > 0), l.LabelRead, false);
            Mark(_pTarget, squeeze, l.Swept, false);
            if (_pSeal != null) _pSeal.Enabled = !l.SealOff;
            if (_pLabel != null) _pLabel.Enabled = l.Mode != BenchLogic.Recall;
            if (_pTarget != null) _pTarget.Enabled = _m.TargetShown;
            // a nozzle in the hand has no "front": its name shows from every side
            if (_pNozzle != null) _pNozzle.Normal = l.NozzleOut ? Vector3.zero : Vector3.up;
        }

        // ------------------------------------------------------------------ sound

        void Snd(string tactile, float volume = 1f, float pitch = 1f)
        {
            var s = Studio != null ? Studio.Sound : null;
            if (s != null && !Options.Deaf) s.Play(tactile, volume, pitch);
        }

        void Clip(AudioClip clip, float volume = 1f)
        {
            var s = Studio != null ? Studio.Sound : null;
            if (s != null && !Options.Deaf) s.Play(clip, volume);
        }

        // ------------------------------------------------------------------ the scripted solve, the hand-over

        public override IEnumerator AutoSolve()
        {
            var l = _l;
            if (l.IsCurrent(L.StepLook))
                foreach (var id in L.LookParts)
                {
                    if (l.HasSeen(id)) continue;
                    Studio.FocusOn(PartOf(id), id == L.PartNozzle ? 0.9f : 0.7f, 0.5f);
                    yield return Until(() => l.HasSeen(id), 1.6f);
                    if (!l.HasSeen(id)) OnClick(id);
                    yield return Wait(0.25f);
                }
            if (l.IsCurrent(L.StepGauge))
            {
                OnClick(L.PartGauge);
                yield return Until(() => l.GaugeRead, 2.5f);
                if (!l.GaugeRead) l.ReadGauge();
                yield return Wait(0.5f);
            }
            if (l.IsCurrent(L.StepSeal))
            {
                yield return Wait(1.1f); // the camera comes round to the valve
                yield return Handle(L.PartSeal, () => l.SealOff, 0.07f);
                yield return Wait(0.4f);
            }
            if (l.IsCurrent(L.StepPin))
            {
                if (l.Hand != L.HandBody) { OnClick(L.PartBody); yield return Wait(0.45f); }
                yield return Handle(L.PartPin, () => l.PinOut, 0.11f);
                yield return Wait(0.6f);
            }
            if (l.IsCurrent(L.StepNozzle))
            {
                yield return Wait(0.8f);
                yield return Handle(L.PartNozzle, () => l.NozzleOut, 0.07f);
                yield return Wait(0.9f);
            }
            if (l.IsCurrent(L.StepSqueeze))
            {
                yield return Wait(0.5f);
                bool toggle = Toggle;
                if (toggle) OnClick(L.PartLever); else { OnGrab(L.PartLever); OnPress(L.PartLever, true); }
                bool recall = l.Mode == BenchLogic.Recall;
                float t = 0f;
                while (t < 9f && !(recall ? l.SprayTime >= L.RecallSpray + 0.15 : l.Swept))
                {
                    // the hand sweeps the lever's aim from side to side, as the pointer would
                    float wantAim = Mathf.Sin(t * 2.2f) * 0.95f;
                    OnDrag(L.PartLever, new Vector2((wantAim - (float)l.Aim) * 260f, 0f), 0f);
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return Wait(0.25f);
                if (toggle) { if (l.Squeezing) OnClick(L.PartLever); }
                else { OnRelease(L.PartLever); OnPress(L.PartLever, false); }
                yield return Wait(0.4f);
            }
        }

        /// <summary>Handles a part the way the pointer would for this player: a steady drag along its travel, or a click.</summary>
        IEnumerator Handle(string id, System.Func<bool> done, float perFrame)
        {
            if (done()) yield break;
            if (!Grabs(id))
            {
                OnClick(id);
                yield return Until(done, 2.5f);
                yield break;
            }
            OnGrab(id); OnPress(id, true);
            float t = 0f;
            while (t < 4f && !done())
            {
                float k = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 60f;
                OnDrag(id, new Vector2(0f, -5f * k), perFrame * k);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            OnRelease(id); OnPress(id, false);
        }

        /// <summary>Picked up: the glove takes the handle, the object leaves the plate and the view settles behind it, on the holder's side.</summary>
        public override IEnumerator HandOver()
        {
            if (Studio == null) yield break;
            _handover = true;
            _l.Squeeze(false);
            Snd(TactileAudio.Lift, 0.7f);
            if (Options.ReduceMotion) { _m.PickUp(1f); yield break; }
            Studio.Orbit.Go(0, 34, 1.05, 0, 0.42, 0, 0.7);
            float t = 0f;
            while (t < 0.85f)
            {
                t += Time.unscaledDeltaTime;
                _m.PickUp(t / 0.6f);
                yield return null;
            }
        }
    }
}
