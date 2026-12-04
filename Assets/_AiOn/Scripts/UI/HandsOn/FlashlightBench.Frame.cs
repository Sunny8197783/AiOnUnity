// 손으로 익히기, the flashlight bench: what happens every frame (the other half of FlashlightBench.cs). The rules are
// ticked, what changed is shown and heard once (React), the camera goes to where the new step happens, the torch, the
// cap and the cells are moved to what the rules say (Show), the room darkens for the last step and the callouts follow
// the step (Parts). Then the scripted solve and the hand-over.
using System.Collections;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using L = AiOn.Game.HandsOn.FlashlightBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class FlashlightBench
    {
        /// <summary>The studio's lights (by their names in HandsOnStudio) and how far they fall when the room goes dark.</summary>
        static readonly string[] RoomLights = { "Key", "Fill", "Rim", "BackFill", "Headlight" };
        public const float DarkLevel = 0.1f;
        /// <summary>The cap's trip between the tube and the plate (seconds).</summary>
        const float CapTrip = 0.6f;

        Light[] _room;
        float[] _roomLevel;
        bool _handover, _capHome = true, _wasCapOff, _wasClosed, _wasLit, _cellsInit;
        int _capPhase; // 0 on the tube, 1 going to the plate, 2 on the plate, 3 coming back to the tube
        float _capTrip, _capTurnShown, _dark, _beamLevel, _switchTap, _camAt = -1f;
        int _seated, _reversed, _camStep = -1;
        readonly float[] _bump = new float[2];
        readonly Vector3[] _cellPos = new Vector3[2];
        readonly Quaternion[] _cellRot = new Quaternion[2];

        void FindRoomLights(HandsOnStudio s)
        {
            _room = new Light[RoomLights.Length];
            _roomLevel = new float[RoomLights.Length];
            var set = s.Studio.Set;
            for (int i = 0; i < RoomLights.Length; i++)
            {
                var t = set ? set.Find(RoomLights[i]) : null;
                if (t && t.TryGetComponent<Light>(out var light)) { _room[i] = light; _roomLevel[i] = light.intensity; }
            }
        }

        // ------------------------------------------------------------------ frame

        public override void Tick(float dt)
        {
            var l = _l;
            if (_autoCap != 0)
            {
                if (!CapStep || !_capHome) _autoCap = 0;
                else if (l.TurnCap(_autoCap * dt * CapRate)) _autoCap = 0;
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
            if (l.CapOff && !_wasCapOff)
            {
                _wasCapOff = true;
                UtilityHandles.Play(this, TactileAudio.Lift, 0.6f, 1.2f);
                Studio.Flash(_pCap, HandsOnStudio.GlowTeal);
            }
            if (l.Seated != _seated)
            {
                _seated = l.Seated;
                // a cell slides home: a soft knock as it seats
                UtilityHandles.Play(this, TactileAudio.Drop, 0.45f, 1.3f);
                Studio.Flash(_pTube, HandsOnStudio.GlowTeal);
            }
            if (l.Reversed != _reversed)
            {
                _reversed = l.Reversed;
                // not a slip: the cell bumps back, the line under says why
                UtilityHandles.Play(this, TactileAudio.Press, 0.5f, 0.75f);
            }
            if (l.IsDone(L.StepClose) && !_wasClosed)
            {
                _wasClosed = true;
                UtilityHandles.Play(this, TactileAudio.Settle, 0.7f, 1f);
                Studio.Flash(_pCap, HandsOnStudio.GlowTeal);
            }
            if (l.Lit != _wasLit)
            {
                _wasLit = l.Lit;
                UtilityHandles.Play(this, TactileAudio.Press, 0.7f, l.Lit ? 1.2f : 0.95f);
            }
        }

        void StepCamera()
        {
            int cur = _l.CurrentIndex;
            if (cur != _camStep) { _camAt = Time.unscaledTime + (_camStep < 0 ? 1.0f : 0.6f); _camStep = cur; }
            if (_camAt < 0f || Time.unscaledTime < _camAt || _grab != null || _autoCap != 0 || Studio.Orbit.Dragging) return;
            _camAt = -1f;
            var tail = Studio.Table.InverseTransformPoint(_root.TransformPoint(_capRest));
            switch (_l.Current?.Id)
            {
                // the tail end, from the front and a little behind: the cap and the way it turns are both in sight
                case L.StepCap: Studio.GoHome(tail + new Vector3(0f, -0.012f, 0f), 0.3f, -58f, 16f); break;
                case L.StepCells: Studio.GoHome(tail + new Vector3(0.02f, -0.015f, 0.03f), 0.36f, -32f, 32f); break;
                case L.StepClose: Studio.GoHome(tail + new Vector3(0f, -0.012f, 0f), 0.3f, -58f, 16f); break;
                // the room goes dark: from behind the torch, along the beam to the far wall
                case L.StepSwitch: Studio.GoHome(new Vector3(0.45f, 0.12f, 0f), 1.25f, -112f, 12f, 0.9f); break;
            }
        }

        void Show(float dt)
        {
            var l = _l;
            bool reduce = Options.ReduceMotion;
            if (!_cellsInit)
            {
                _cellsInit = true;
                for (int i = 0; i < 2; i++) { _cellPos[i] = CellTargetPos(i); _cellRot[i] = CellTargetRot(i); }
            }
            ShowCap(dt, reduce);
            for (int i = 0; i < 2; i++)
            {
                _bump[i] = Mathf.Max(0f, _bump[i] - dt / 0.45f);
                var pos = CellTargetPos(i);
                var rot = CellTargetRot(i);
                if (reduce || dt <= 0f) { _cellPos[i] = pos; _cellRot[i] = rot; }
                else
                {
                    float k = 1f - Mathf.Exp(-12f * dt);
                    _cellPos[i] = Vector3.Lerp(_cellPos[i], pos, k);
                    _cellRot[i] = Quaternion.Slerp(_cellRot[i], rot, k);
                }
                // a cell turned the wrong way bumps into the tube and comes back out
                var off = _bump[i] > 0f ? _root.TransformDirection(Vector3.right) * (0.03f * Mathf.Sin(Mathf.PI * (1f - _bump[i]))) : Vector3.zero;
                _cellT[i].SetPositionAndRotation(_cellPos[i] + off, _cellRot[i]);
            }

            // the switch: on when lit; a push that lit nothing slides back
            _switchTap = Mathf.Max(0f, _switchTap - dt * 3f);
            float sw = l.Lit ? 1f : Mathf.Sin(Mathf.Clamp01(_switchTap) * Mathf.PI);
            _switch.localPosition = Vector3.Lerp(_switchOff.localPosition, _switchOn.localPosition, sw);
            if (_bulb) _bulb.sharedMaterial = l.Lit ? _bulbOn : _bulbOff;
            _beamLevel = l.Lit ? (reduce ? 1f : Mathf.MoveTowards(_beamLevel, 1f, dt * 12f)) : 0f;
            if (_beam) _beam.intensity = BeamIntensity * _beamLevel;

            // the room goes dark for the last step (it stays dark: the beam is the point)
            float dark = l.Reached(L.StepSwitch) ? 1f : 0f;
            _dark = reduce ? dark : Mathf.MoveTowards(_dark, dark, dt / 1.2f);
            if (_backdrop && _backdrop.activeSelf != _dark > 0.01f) _backdrop.SetActive(_dark > 0.01f);
            for (int i = 0; i < _room.Length; i++)
                if (_room[i]) _room[i].intensity = _roomLevel[i] * Mathf.Lerp(1f, DarkLevel, _dark);
        }

        void ShowCap(float dt, bool reduce)
        {
            var l = _l;
            var thread = _capRest + new Vector3(-CapSlide, 0f, 0f);
            var off = _capOff.localPosition;
            var park = new Vector3(off.x - 0.01f, _capRest.y, 0.07f);
            // the cap leaves the tube once it is off, and is brought back for the closing step
            if (_capPhase == 0 && l.CapOff && !l.IsCurrent(L.StepClose)) { _capPhase = 1; _capTrip = 0f; }
            if (_capPhase == 2 && l.IsCurrent(L.StepClose)) { _capPhase = 3; _capTrip = 0f; }
            if (_capPhase == 1 || _capPhase == 3)
            {
                _capTrip = reduce ? 1f : Mathf.Min(1f, _capTrip + dt / CapTrip);
                if (_capTrip >= 1f) _capPhase = _capPhase == 1 ? 2 : 0;
            }
            _capHome = _capPhase == 0;
            if (_capPhase == 0)
            {
                float want = (float)l.CapTurns;
                bool hand = _grab == L.PartCap || _autoCap != 0;
                _capTurnShown = reduce ? want : UtilityHandles.Approach(_capTurnShown, want, hand ? 24f : 12f, dt);
                float k = _capTurnShown / (float)L.TurnsToFree;
                _cap.localPosition = Vector3.Lerp(_capRest, thread, k);
                _cap.localRotation = Quaternion.Euler(_capTurnShown * 360f, 0f, 0f);
                return;
            }
            // off the thread: thread -> held clear (TailCapOff) -> set down on the plate, and back
            float t = _capPhase == 1 ? _capTrip : _capPhase == 3 ? 1f - _capTrip : 1f;
            float e = Mathf.SmoothStep(0f, 1f, t);
            _cap.localPosition = e < 0.4f ? Vector3.Lerp(thread, off, e / 0.4f) : Vector3.Lerp(off, park, (e - 0.4f) / 0.6f) + Vector3.up * (0.02f * Mathf.Sin(Mathf.PI * (e - 0.4f) / 0.6f));
            _cap.localRotation = Quaternion.Euler((float)L.TurnsToFree * 360f, 0f, 0f);
        }

        Vector3 CellTargetPos(int i)
        {
            string id = L.Cells[i];
            switch (_l.PlaceOf(id))
            {
                case CellPlace.Hand: return HeldWorld() + _root.TransformDirection(Vector3.right) * (0.04f * _insertDrag);
                case CellPlace.Seated: return (_l.SlotOf(id) == 0 ? _slotA : _slotB).position;
                default: return _root.TransformPoint(_cellRestPos[i]);
            }
        }

        Quaternion CellTargetRot(int i)
        {
            string id = L.Cells[i];
            bool plus = _l.PlusToHead(id);
            var flip = Quaternion.Euler(0f, 180f, 0f);
            switch (_l.PlaceOf(id))
            {
                case CellPlace.Hand: return plus ? _slotA.rotation : _slotA.rotation * flip;
                case CellPlace.Seated: return (_l.SlotOf(id) == 0 ? _slotA : _slotB).rotation;
                default:
                    var rest = _root.rotation * _cellRestRot[i];
                    return plus ? rest : rest * flip;
            }
        }

        void Parts()
        {
            var l = _l;
            string cur = l.Current?.Id;
            bool cells = cur == L.StepCells;
            UtilityHandles.Mark(_pCap, CapStep, l.IsDone(L.StepClose), CapStep && _capHome);
            for (int i = 0; i < 2; i++)
            {
                var p = _pCells[i];
                string id = L.Cells[i];
                var place = l.PlaceOf(id);
                // the callout says which way the + end points, in words (the print on the cell is 2 mm tall)
                if (p != null) p.Label = place == CellPlace.Hand ? (l.PlusToHead(id) ? "+ 쪽: 전구 쪽" : "+ 쪽: 꼬리 쪽") : "건전지";
                UtilityHandles.Mark(p, cells && place != CellPlace.Seated, false, false);
                if (p != null) p.Enabled = place != CellPlace.Seated;
            }
            UtilityHandles.Mark(_pTube, cells && l.Held != null, false, cells && l.Held != null);
            if (_pTube != null) _pTube.Enabled = cells;
            UtilityHandles.Mark(_pSwitch, cur == L.StepSwitch || l.Done, l.Lit, cur == L.StepSwitch);
        }

        // ------------------------------------------------------------------ the scripted solve, the hand-over

        public override IEnumerator AutoSolve()
        {
            var l = _l;
            if (l.IsCurrent(L.StepCap))
            {
                yield return Wait(1.1f);
                yield return TurnCap(() => l.IsDone(L.StepCap));
                yield return Wait(0.9f);
            }
            if (l.IsCurrent(L.StepCells))
            {
                foreach (var c in L.Cells)
                {
                    if (l.PlaceOf(c) == CellPlace.Seated) continue;
                    OnClick(c);
                    yield return Wait(0.45f);
                    if (!l.PlusToHead(c)) { OnClick(c); yield return Wait(0.45f); }
                    if (Grabs(c))
                    {
                        OnGrab(c); OnPress(c, true);
                        float t = 0f;
                        while (t < 3f && l.PlaceOf(c) == CellPlace.Hand)
                        {
                            float k = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 60f;
                            OnDrag(c, new Vector2(-4f * k, 0f), 0.03f * k);
                            t += Time.unscaledDeltaTime;
                            yield return null;
                        }
                        OnRelease(c); OnPress(c, false);
                    }
                    if (l.PlaceOf(c) == CellPlace.Hand) OnClick(L.PartTube);
                    yield return Wait(0.5f);
                }
            }
            if (l.IsCurrent(L.StepClose))
            {
                yield return Until(() => _capHome, 2f);
                yield return Wait(0.3f);
                yield return TurnCap(() => l.IsDone(L.StepClose));
                yield return Wait(0.6f);
            }
            if (l.IsCurrent(L.StepSwitch))
            {
                yield return Wait(1.6f); // the room goes dark
                OnClick(L.PartSwitch);
                yield return Wait(0.8f);
            }
        }

        IEnumerator TurnCap(System.Func<bool> done)
        {
            if (done()) yield break;
            if (Grabs(L.PartCap))
            {
                OnGrab(L.PartCap); OnPress(L.PartCap, true);
                float t = 0f;
                while (t < 6f && !done())
                {
                    float k = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 60f;
                    if (CapFrame(out var pivot, out var axis, out var tip))
                        OnDrag(L.PartCap, UtilityHandles.SteadyDrag(Studio, pivot, axis, tip, CapSign, 8f * k), 0f);
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                OnRelease(L.PartCap); OnPress(L.PartCap, false);
            }
            if (!done())
            {
                OnAction(ActCap, true);
                yield return Until(done, 4f);
            }
        }

        /// <summary>The bench is finished: the lit torch stays where it is, in the dark, for a moment.</summary>
        public override IEnumerator HandOver()
        {
            _handover = true;
            yield return Wait(Options.ReduceMotion ? 0.2f : 0.7f);
        }
    }
}
