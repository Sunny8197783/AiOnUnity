// 손으로 익히기, the distribution board bench: what happens every frame (the other half of BreakerBench.cs). The rules
// are ticked, what changed is shown and heard once (React), the camera goes to where the new step happens, the model is
// moved to what the rules say (Show) and the callouts follow the step (Parts). Then the scripted solve.
using System.Collections;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using L = AiOn.Game.HandsOn.BreakerBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class BreakerBench
    {
        float _coverShown, _mainShown, _rcdShown, _pressT, _camAt = -1f;
        int _slips, _camStep = -1;
        bool _wasTripped, _wasCover, _wasFound, _wasDry, _wasMainOff, _wasPower = true;

        // ------------------------------------------------------------------ frame

        public override void Tick(float dt)
        {
            var l = _l;
            if (_autoCover && (l.CoverOpen || l.SwingCover(dt * CoverRate))) _autoCover = false;
            if (_autoLever != null)
            {
                bool snapped = l.MoveLever(_autoLever, WantSign(_autoLever) * dt * LeverRate);
                bool atEnd = _autoLever == L.PartRcd ? l.RcdAngle <= L.On : l.MainAngle >= L.Off;
                if (snapped || atEnd || (_autoLever == L.PartRcd ? !l.IsCurrent(L.StepReset) : !(l.IsCurrent(L.StepMain)))) _autoLever = null;
            }
            l.Tick(dt);
            React();
            StepCamera();
            Show(dt);
            Parts();
        }

        void React()
        {
            var l = _l;
            if (l.CoverOpen && !_wasCover)
            {
                _wasCover = true;
                UtilityHandles.Play(this, TactileAudio.Lift, 0.6f, 1.05f);
            }
            if (l.IsDone(L.StepFind) && !_wasFound)
            {
                _wasFound = true;
                Studio.Flash(_pBreakers[1], HandsOnStudio.GlowTeal);
                UtilityHandles.Play(this, TactileAudio.Detent, 0.6f, 1.1f);
            }
            bool tripped = l.RcdAngle >= L.Tripped;
            if (tripped && !_wasTripped)
            {
                // "탁": the lever drops at once, the lamp goes out with it, the view gives a little
                _rcdShown = (float)L.Tripped + (Options.ReduceMotion ? 0f : 6f);
                UtilityHandles.Play(this, TactileAudio.Press, 0.9f, 0.7f);
                UtilityHandles.Play(this, TactileAudio.Detent, 0.7f, 0.6f);
                if (!Options.ReduceMotion) Studio.Kick(Vector3.back, 0.004f);
                Studio.Flash(_pBreakers[1], HandsOnStudio.GlowTeal);
            }
            _wasTripped = tripped;
            if (l.Power && !_wasPower) UtilityHandles.Play(this, TactileAudio.Settle, 0.6f, 1.1f);
            _wasPower = l.Power;
            if (l.IsDone(L.StepDry) && !_wasDry)
            {
                _wasDry = true;
                Studio.Flash(_pTowel, HandsOnStudio.GlowTeal);
                UtilityHandles.Play(this, TactileAudio.Lift, 0.5f, 0.9f);
            }
            if (l.Slips != _slips)
            {
                _slips = l.Slips;
                // the slip: wet hands on the board. The light falls on the main breaker, the hand comes away
                Studio.Flash(_pBreakers[0], HandsOnStudio.GlowAmber);
                UtilityHandles.Play(this, TactileAudio.Press, 0.55f, 0.6f);
                _autoLever = null;
            }
            bool off = l.MainAngle >= L.Off;
            if (off && !_wasMainOff)
            {
                _wasMainOff = true;
                UtilityHandles.Play(this, TactileAudio.Press, 0.9f, 0.75f);
                if (!Options.ReduceMotion) Studio.Kick(Vector3.back, 0.004f);
                Studio.Flash(_pBreakers[0], HandsOnStudio.GlowTeal);
            }
        }

        void StepCamera()
        {
            int cur = _l.CurrentIndex;
            if (cur != _camStep) { _camAt = Time.unscaledTime + (_camStep < 0 ? 0.9f : 0.6f); _camStep = cur; }
            if (_camAt < 0f || Time.unscaledTime < _camAt || _grab != null || _autoLever != null || Studio.Orbit.Dragging) return;
            _camAt = -1f;
            var t = Studio.Table;
            switch (_l.Current?.Id)
            {
                case L.StepCover: Studio.GoHome(new Vector3(0f, 0.72f, 0.05f), 0.85f, 18f, 4f); break;
                case L.StepFind: Studio.GoHome(t.InverseTransformPoint(_pBreakers[2].WorldCentre) + new Vector3(0f, -0.03f, 0f), 0.52f, 8f, 4f); break;
                case L.StepTest: Studio.GoHome(t.InverseTransformPoint(_test.position) + new Vector3(0f, -0.025f, 0f), 0.34f, 6f, 6f); break;
                case L.StepReset: Studio.SetHome(t.InverseTransformPoint(_test.position) + new Vector3(0f, -0.025f, 0f), 0.34f, 6f, 6f); break;
                // the flood: the view steps back to show the water, the towel and the board together
                case L.StepDry: Studio.GoHome(new Vector3(-0.08f, 0.5f, 0.2f), 1.65f, 12f, 14f, 0.8f); break;
                case L.StepMain: Studio.GoHome(t.InverseTransformPoint(_mainLever.position) + new Vector3(0f, -0.04f, 0f), 0.48f, 10f, 6f); break;
            }
        }

        void Show(float dt)
        {
            var l = _l;
            bool reduce = Options.ReduceMotion;
            float coverWant = (float)(l.Cover * L.CoverSwing);
            _coverShown = reduce ? coverWant : UtilityHandles.Approach(_coverShown, coverWant, _grab == L.PartCover ? 20f : 7f, dt);
            if (_cover) _cover.localRotation = Quaternion.Euler(0f, _coverShown, 0f);
            if (_pCover != null) _pCover.Solid = !l.CoverOpen; // shut, the door is in front of the breakers

            _rcdShown = reduce ? (float)l.RcdAngle : UtilityHandles.Approach(_rcdShown, (float)l.RcdAngle, 26f, dt);
            _mainShown = reduce ? (float)l.MainAngle : UtilityHandles.Approach(_mainShown, (float)l.MainAngle, 26f, dt);
            if (_rcdLever) _rcdLever.localRotation = Quaternion.Euler(_rcdShown, 0f, 0f);
            if (_mainLever) _mainLever.localRotation = Quaternion.Euler(_mainShown, 0f, 0f);

            _pressT = Mathf.Max(0f, _pressT - dt * 5f);
            if (_test) _test.localPosition = _testRest + new Vector3(0f, 0f, -0.0015f * Mathf.Clamp01(_pressT * 3f));

            _set.Tick(dt, l.Power, l.Flooding, reduce);
        }

        void Parts()
        {
            var l = _l;
            string cur = l.Current?.Id;
            bool find = cur == L.StepFind, inside = l.CoverOpen;
            UtilityHandles.Mark(_pCover, cur == L.StepCover, l.CoverOpen, cur == L.StepCover);
            // the six names are on during the search (the board's own labels, readable at any text size)
            for (int i = 0; i < _pBreakers.Length; i++)
            {
                var p = _pBreakers[i];
                string id = L.Breakers[i];
                bool named = find || (id == L.PartRcd && (cur == L.StepTest || cur == L.StepReset)) || (id == L.PartMain && (cur == L.StepDry || cur == L.StepMain));
                UtilityHandles.Mark(p, inside && named, id == L.PartRcd && l.IsDone(L.StepFind) && !find && cur != L.StepDry && cur != L.StepMain && l.Power,
                    (id == L.PartRcd && cur == L.StepReset) || (id == L.PartMain && cur == L.StepMain));
                if (p != null) p.Enabled = inside;
            }
            UtilityHandles.Mark(_pTest, inside && (cur == L.StepTest), l.Tested, cur == L.StepTest);
            if (_pTest != null) _pTest.Enabled = inside;
            UtilityHandles.Mark(_pTowel, cur == L.StepDry, l.IsDone(L.StepDry), false);
        }

        // ------------------------------------------------------------------ the scripted solve

        public override IEnumerator AutoSolve()
        {
            var l = _l;
            if (l.IsCurrent(L.StepCover))
            {
                yield return Wait(1.0f);
                yield return Turn(L.PartCover, () => l.CoverOpen);
                yield return Wait(0.6f);
            }
            if (l.IsCurrent(L.StepFind))
            {
                yield return Wait(0.9f);
                OnClick(L.PartRcd);
                yield return Wait(0.7f);
            }
            if (l.IsCurrent(L.StepTest))
            {
                yield return Wait(0.8f);
                OnClick(L.PartTest);
                yield return Wait(1.0f);
            }
            if (l.IsCurrent(L.StepReset))
            {
                yield return Turn(L.PartRcd, () => l.IsDone(L.StepReset));
                yield return Wait(0.8f);
            }
            if (l.IsCurrent(L.StepDry))
            {
                yield return Wait(1.6f); // the water comes in
                OnClick(L.PartTowel);
                yield return Wait(0.9f);
            }
            if (l.IsCurrent(L.StepMain))
            {
                yield return Wait(0.8f);
                yield return Turn(L.PartMain, () => l.IsDone(L.StepMain));
                yield return Wait(0.6f);
            }
        }

        /// <summary>Turns the cover or a lever the way this player would: a steady drag by its end, or a click (then the key's motion).</summary>
        IEnumerator Turn(string id, System.Func<bool> done)
        {
            if (done()) yield break;
            if (!Grabs(id))
            {
                OnClick(id);
                yield return Until(done, 3f);
            }
            else
            {
                OnGrab(id); OnPress(id, true);
                float t = 0f;
                while (t < 4f && !done())
                {
                    float k = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 60f;
                    if (TurnFrame(id, out var pivot, out var axis, out var tip, out _))
                        OnDrag(id, UtilityHandles.SteadyDrag(Studio, pivot, axis, tip, WantSign(id), 6f * k), 0f);
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                OnRelease(id); OnPress(id, false);
            }
            if (!done())
            {
                // the key's path as a last resort (a view the drag could not read)
                OnAction(id == L.PartCover ? ActCover : id == L.PartRcd ? ActReset : ActMain, true);
                yield return Until(done, 3f);
            }
        }
    }
}
