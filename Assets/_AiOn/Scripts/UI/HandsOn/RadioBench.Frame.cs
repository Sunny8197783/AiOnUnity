// 손으로 익히기, the radio bench: what happens every frame (the other half of RadioBench.cs). The rules are ticked, what
// changed is shown and heard once (React), the camera goes to where the new step happens, the model is moved to what the
// rules say (Show), the hiss follows the signal, and the callouts follow the step (Parts). Then the scripted solve (the
// smoke test and a reviewer's demo) and the hand-over to the listening screen.
using System.Collections;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using UnityEngine.InputSystem;
using L = AiOn.Game.HandsOn.RadioBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class RadioBench
    {
        int _seen, _seated, _slips, _sections, _detent = int.MinValue;
        bool _wasDoor, _wasSwitch, _wasSpent, _wasFull, _wasTuned, _camCrank, _camFull;
        string _band;
        float _detentAt, _ratchet;

        // ------------------------------------------------------------------ frame

        public override void Tick(float dt)
        {
            var l = _l;
            // A/D let go: the dial is let go too (and coasts on a little)
            if (_axisHeld && !_axisSeen) { _axisHeld = false; l.ReleaseDial(); }
            _axisSeen = false;
            // a carried cell is turned end for end by the right button too (R is the key, and a button for the no-drag path)
            if (_grab != null && CellOf(_grab) >= 0)
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.rightButton.wasPressedThisFrame) l.FlipCell();
            }
            if ((_crankKey || _crankAuto) && l.HandleOut && l.CrankWanted && !l.ChargeFull) l.TurnCrank(CrankKeyRate * 360f * dt);
            if (_crankAuto && l.ChargeFull) _crankAuto = false;
            if (_antGoal >= 0f)
            {
                float a = Mathf.MoveTowards((float)l.Antenna, _antGoal, dt * 0.9f);
                l.SetAntenna(a);
                if (Mathf.Abs(a - _antGoal) < 0.001f) _antGoal = -1f;
            }
            if (l.Dial.Speed > 0.05 || _axisHeld || _grab == L.PartDial) _lastStill = Time.unscaledTime;
            Look(dt);
            l.Tick(dt);
            if (Gallery && l.Done && !_countedFree) { _countedFree = true; _freeDone++; }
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
                bool facing = p != null && Studio.DistanceTo(p) < 1.2f && InView(p) && (id == L.PartAntenna ? AntennaLooked(p) : Studio.Facing(p) > 0.5f);
                _dwell[i] = facing ? _dwell[i] + dt : 0f;
                if (_dwell[i] >= Dwell) _l.See(id);
            }
        }

        /// <summary>
        /// The antenna is a thin rod in view from the opening framing, so being in view is not enough: it counts once the
        /// view looks down on the radio's top, the pointer rests on it, or the key turned the view to it.
        /// </summary>
        bool AntennaLooked(HandsOnPart p)
        {
            if (_antFocus || Studio.Hover == p) return true;
            var cam = Studio.Studio.Cam.transform.position;
            return Vector3.Dot((cam - p.WorldCentre).normalized, _m.Body.up) > 0.5f;
        }

        int Seated => (_l.CellSeated(0) ? 1 : 0) + (_l.CellSeated(1) ? 1 : 0);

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
            if (l.DoorOpen != _wasDoor) { _wasDoor = l.DoorOpen; Snd(l.DoorOpen ? TactileAudio.Lift : TactileAudio.Settle, 0.55f, 1.2f); }
            int seated = Seated;
            if (seated > _seated)
            {
                Snd(TactileAudio.Press, 0.45f, 1.15f);
                Snd(TactileAudio.Detent, 0.6f, 1.3f);
                for (int i = 0; i < 2; i++) { int s = l.SlotOf(i); if (s >= 0) Studio.Flash(_pSlot[s], HandsOnStudio.GlowTeal); }
            }
            _seated = seated;
            if (l.Slips != _slips)
            {
                _slips = l.Slips;
                // the amber line names the reason; the light falls on the slot the cell would not go into
                int s = l.NextSlot;
                Studio.Flash(s >= 0 ? _pSlot[s] : _pDoor, HandsOnStudio.GlowAmber);
                Snd(TactileAudio.Press, 0.55f, 0.6f);
            }
            if (l.SwitchOn != _wasSwitch) { _wasSwitch = l.SwitchOn; Snd(TactileAudio.Detent, 0.6f, l.SwitchOn ? 1.05f : 0.85f); }
            if (l.CellsSpent && !_wasSpent) { _wasSpent = true; Snd(TactileAudio.Settle, 0.4f, 0.7f); }
            if (l.ChargeFull && !_wasFull) { _wasFull = true; Snd(TactileAudio.Bell, 0.35f); Studio.Flash(_pCharge, HandsOnStudio.GlowTeal); }
            if (l.Band != _band) { if (_band != null) Snd(TactileAudio.Detent, 0.5f, 1.15f); _band = l.Band; }
            int sections = Mathf.FloorToInt((float)l.Extend * 4f + 0.001f) + (l.Raise >= 0.999 ? 1 : 0);
            if (sections != _sections) { if (sections > _sections) Snd(TactileAudio.Detent, 0.35f, 0.95f + 0.08f * sections); _sections = sections; }
            if (l.Tuned && !_wasTuned) { _wasTuned = true; Snd(TactileAudio.Bell, 0.45f); Studio.Flash(_pMeter, HandsOnStudio.GlowTeal); }

            // the dial's detents: one soft click a tenth of a megahertz (a few per frame at most, never a buzz)
            int step = l.Band == L.BandFm ? Mathf.RoundToInt((float)l.Dial.Mhz * 10f) : Mathf.RoundToInt((float)(l.Dial.Kilohertz / 9.0));
            if (step != _detent)
            {
                if (_detent != int.MinValue && Time.unscaledTime - _detentAt > 0.035f) { _detentAt = Time.unscaledTime; Snd(TactileAudio.Detent, 0.22f, 0.9f + (step % 3) * 0.05f); }
                _detent = step;
            }
            // the crank's ratchet
            float crank = (float)l.CrankDegrees;
            if (Mathf.Abs(crank - _ratchet) >= 45f) { _ratchet = crank; Snd(TactileAudio.Detent, 0.18f, 1.3f); }
        }

        /// <summary>The camera goes to where the new step happens: after a beat, never under a hand that is still dragging or turning the view.</summary>
        void StepCamera()
        {
            var l = _l;
            int cur = l.CurrentIndex;
            if (cur != _camStep) { _camStep = cur; _camAt = Time.unscaledTime + 0.5f; }
            // the flat-battery turn: to the crank on the back once the cells die, back to the wheel once it is charged
            if (l.CrankNow && !_camCrank && l.IsCurrent(L.StepPower)) { _camCrank = true; _camAt = Time.unscaledTime + (l.NoCells ? 0.5f : 0.9f); }
            if (l.ChargeFull && !_camFull && l.IsCurrent(L.StepPower)) { _camFull = true; _camAt = Time.unscaledTime + 0.6f; }
            if (_camAt < 0f || Time.unscaledTime < _camAt || _grab != null || Studio.Orbit.Dragging) return;
            _camAt = -1f;
            switch (l.Current?.Id)
            {
                case L.StepBatteries: Studio.GoHome(BayCentre, 0.42f, 196f, 30f); break;
                case L.StepPower:
                    if (l.CrankNow) Studio.GoHome(CrankCentre, 0.4f, 162f, 22f);
                    else Studio.GoHome(WheelCentre, 0.36f, -70f, 14f);
                    break;
                case L.StepBand: Studio.GoHome(FrontCentre, 0.36f, -6f, 12f); break;
                case L.StepAntenna: Studio.GoHome(AntennaCentre, 1.05f, 28f, 10f); break;
                case L.StepTune: Studio.GoHome(TuneCentre, 0.42f, -10f, 8f); break;
                case L.StepListen: Studio.SetHome(TuneCentre, 0.42f, -10f, 8f); break;
            }
        }

        /// <summary>Moves the model to what the rules say.</summary>
        void Show(float dt)
        {
            var l = _l;
            var m = _m;
            bool reduce = Options.ReduceMotion;
            float Ease(float shown, float goal, float rate) => dt <= 0f || reduce ? goal : Mathf.MoveTowards(shown, goal, dt * rate);

            // the door: under the hand it follows; let go, it falls open or swings shut
            float door = l.DoorOpen ? 1f : (float)l.DoorProgress;
            _doorShown = Ease(_doorShown, door, _grab == L.PartDoor ? 14f : 3.2f);
            m.SetDoor(Mathf.SmoothStep(0f, 1f, _doorShown));

            for (int i = 0; i < 2; i++) ShowCell(i, dt, reduce);

            _wheelShown = Ease(_wheelShown, (float)l.Wheel, _grab == L.PartWheel ? 20f : 2.6f);
            m.SetWheel(_wheelShown);
            _bandShown = Ease(_bandShown, l.Band == L.BandFm ? 1f : 0f, 9f);
            m.SetBand(_bandShown);
            _antShown = Ease(_antShown, (float)l.Antenna, _grab == L.PartAntenna ? 12f : 3f);
            m.SetAntenna(Mathf.Min(1f, _antShown / (float)L.AntennaRaise), Mathf.Max(0f, (_antShown - (float)L.AntennaRaise) / (1f - (float)L.AntennaRaise)));
            m.SetDial((float)l.Dial.Degrees);
            m.SetNeedle((float)l.Dial.T);
            _unfoldShown = Ease(_unfoldShown, l.HandleOut ? 1f : 0f, 4f);
            _crankShown = (float)l.CrankDegrees;
            m.SetCrank(_crankShown, _unfoldShown);

            // the lamps are what a deaf player has: on with the click, at the same moment as any sound
            m.PowerLamp((float)l.PowerLamp);
            m.ChargeLamp(l.CrankWanted ? (float)l.Charge : 0f);

            float clarity = (float)l.Clarity;
            m.SetMeter(l.Powered, clarity, 1f - clarity, Time.unscaledTime);
            if (_static)
            {
                bool on = l.PowerLamp > 0.01;
                _static.On = on;
                // the antenna out thins the hiss a little even between stations (the murmur stays off there)
                _static.Clarity = l.Powered ? Mathf.Max(clarity, 0.22f * (float)l.Extend) : 0f;
                _static.Offset = (float)l.Offset;
                _static.Station = l.Powered && l.Raw.Station != null && clarity > 0.25f;
            }
        }

        void ShowCell(int i, float dt, bool reduce)
        {
            var l = _l;
            int slot = l.SlotOf(i);
            float flipGoal = l.Facing(i) > 0 ? 0f : 180f;
            _flip[i] = dt <= 0f || reduce ? flipGoal : Mathf.MoveTowards(_flip[i], flipGoal, dt * 720f);
            if (slot >= 0)
            {
                // brought behind the bay (a key or a click puts it in from wherever it was), pushed home, then exactly on the slot marker
                _carry[i] = dt <= 0f || reduce ? 1f : Mathf.MoveTowards(_carry[i], 1f, dt * 4f);
                if (_carry[i] < 0.98f) { _m.PoseCell(i, slot, _carry[i], _flip[i], 0f, l.SlotSign[slot]); return; }
                _seat[i] = dt <= 0f || reduce ? 1f : Mathf.MoveTowards(Mathf.Max(_seat[i], 0.001f), 1f, dt * 7f);
                if (_seat[i] >= 1f) _m.SeatCell(i, slot);
                else _m.PoseCell(i, slot, 1f, _flip[i], _seat[i], l.SlotSign[slot]);
                return;
            }
            float seat = 0f;
            if (_bounce[i] > 0f)
            {
                // the wrong way round: in a little way, stopped by the spring on the wrong end, back out and down to the table
                _bounce[i] -= dt;
                float k = 1f - Mathf.Clamp01(_bounce[i] / 0.45f);
                seat = 0.4f * Mathf.Sin(Mathf.Clamp01(k * 2f) * Mathf.PI);
                if (_bounce[i] <= 0f) { _bounce[i] = 0f; if (l.Held != i) _carryGoal[i] = 0f; } // still in a dragging hand: it stays there
            }
            bool held = _grab == PartCell(i);
            _carry[i] = dt <= 0f || reduce ? _carryGoal[i] : Mathf.MoveTowards(_carry[i], _carryGoal[i], dt * (held ? 9f : 2.6f));
            int aim = l.Held == i || _carry[i] > 0f ? _aimSlot[i] : Mathf.Max(0, l.NextSlot);
            _m.PoseCell(i, aim, _carry[i], _flip[i], seat, l.SlotSign[aim]);
        }

        static void Mark(HandsOnPart p, bool labelled, bool lit, bool attention)
        {
            if (p == null) return;
            p.Labelled = labelled; p.Lit = lit; p.Attention = attention;
        }

        static void Relabel(HandsOnPart p, string label) { if (p != null && p.Label != label) p.Label = label; }

        /// <summary>"+ 오른쪽" / "+ 왼쪽": where the + end of a cell or a slot lies as the camera sees it (the print is too small to read).</summary>
        string PlusSide(Transform t) => Vector3.Dot(t.right, Studio.Studio.Cam.transform.right) >= 0f ? "+ 오른쪽" : "+ 왼쪽";

        /// <summary>Which names are on screen, which are ticked, which one the step points at.</summary>
        void Parts()
        {
            var l = _l;
            string cur = l.Current?.Id;
            bool look = cur == L.StepLook, cells = cur == L.StepBatteries, power = cur == L.StepPower, band = cur == L.StepBand,
                antenna = cur == L.StepAntenna, tune = cur == L.StepTune, listen = cur == L.StepListen;
            bool crank = l.CrankNow;

            Mark(_pDoor, look || cells, look ? l.HasSeen(L.PartDoor) : l.DoorOpen, cells && !l.DoorOpen);
            for (int i = 0; i < 2; i++)
            {
                bool seated = l.CellSeated(i);
                Mark(_pCell[i], cells && l.DoorOpen && !seated, false, cells && l.DoorOpen && !seated && (l.Held < 0 || l.Held == i));
                if (_pCell[i] != null) _pCell[i].Enabled = !seated && !l.NoCells;
                Relabel(_pCell[i], l.Held == i ? "건전지 " + PlusSide(_m.Cells[i]) : "건전지");
                bool open = l.DoorOpen && l.CellIn(i) < 0;
                Mark(_pSlot[i], cells && open, false, cells && open && l.Held >= 0 && l.NextSlot == i);
                if (_pSlot[i] != null) _pSlot[i].Enabled = open;
                Relabel(_pSlot[i], "칸 " + PlusSide(_m.Slots[i]));
            }
            Mark(_pWheel, power || (l.Ready && !l.SwitchOn && !look && !cells), l.Powered, power && !crank);
            Relabel(_pWheel, l.SwitchOn ? "전원·음량 (켜짐)" : "전원·음량 (꺼짐)");
            Mark(_pLed, power, l.Powered, false);
            Mark(_pCrank, cells || crank, l.ChargeFull, crank);
            if (_pCrank != null) _pCrank.Enabled = true;
            Mark(_pCharge, crank || (l.CrankWanted && l.ChargeFull && power), l.ChargeFull, false);
            if (_pCharge != null) _pCharge.Enabled = l.CrankWanted;
            Mark(_pBand, look || band || (tune && l.Band != L.BandFm), look ? l.HasSeen(L.PartBand) : l.Band == L.BandFm, band || (tune && l.Band != L.BandFm));
            Relabel(_pBand, l.Band == L.BandFm ? "밴드: FM" : "밴드: AM");
            Mark(_pAntenna, look || antenna || (tune && !l.AntennaUp), look ? l.HasSeen(L.PartAntenna) : l.AntennaUp, antenna);
            Mark(_pDial, look || tune, look ? l.HasSeen(L.PartDial) : l.Tuned, tune);
            Mark(_pScale, (tune || listen) && l.Powered, l.Tuned, false);
            Relabel(_pScale, l.Powered ? Reading() : "주파수 눈금");
            Mark(_pMeter, (tune || listen) && l.Powered, l.Tuned, false);
            if (_pMeter != null) _pMeter.Enabled = l.Powered;
        }

        /// <summary>Where the needle points, as the callout and the status read it: "FM 102.1MHz", "AM 1062kHz".</summary>
        string Reading()
        {
            var d = _l.Dial;
            if (_l.Band == L.BandFm) return "FM " + L.MhzText(d.Mhz) + "MHz";
            int k = 531 + Mathf.RoundToInt((float)((d.Kilohertz - 531.0) / 9.0)) * 9;
            return "AM " + Mathf.Clamp(k, 531, 1602) + "kHz";
        }

        public override string Status
        {
            get
            {
                var l = _l;
                if (l == null || !l.Ready || l.Done) return null;
                string cur = l.Current?.Id;
                if (cur == L.StepBatteries)
                {
                    if (l.Held >= 0)
                        return Options.LowVision ? (l.Fits(l.Held) ? "든 건전지: + 방향이 칸 표시와 같다" : "든 건전지: + 방향이 칸 표시와 반대다")
                            : _grab != null && !Toggle ? "R 또는 오른쪽 클릭: 뒤집기" : "R: 뒤집기";
                    int n = Seated;
                    return n == 0 ? null : $"넣은 건전지: {n}개";
                }
                if (l.CrankNow) return "충전 표시등: " + (l.Charge < 0.05 ? "꺼짐" : l.Charge < 0.5 ? "희미함" : "밝아지는 중");
                if (!l.SwitchOn) return cur == L.StepPower ? "전원: 꺼짐" : null;
                if (!l.Powered) return null;
                // the dial at rest: where it points and how it sounds, in words (spoken for low vision; the meter shows it too)
                if (Time.unscaledTime - _lastStill < 0.4f) return "주파수 맞추는 중";
                double c = l.Clarity;
                return Reading() + " · " + (c <= 0 ? "신호 없음" : "신호 " + RadioLogic.Word(c));
            }
        }

        // ------------------------------------------------------------------ sound

        void Snd(string tactile, float volume = 1f, float pitch = 1f)
        {
            var s = Studio != null ? Studio.Sound : null;
            if (s != null && !Options.Deaf) s.Play(tactile, volume, pitch);
        }

        // ------------------------------------------------------------------ the scripted solve, the hand-over

        public override IEnumerator AutoSolve()
        {
            var l = _l;
            if (l.IsCurrent(L.StepLook))
                foreach (var id in L.LookParts)
                {
                    if (l.HasSeen(id)) continue;
                    Studio.FocusOn(PartOf(id), id == L.PartAntenna ? 0.5f : 0.32f, 0.5f);
                    yield return Until(() => l.HasSeen(id), 1.6f);
                    if (!l.HasSeen(id)) OnClick(id);
                    yield return Wait(0.25f);
                }
            if (l.IsCurrent(L.StepBatteries))
            {
                yield return Wait(1.1f); // the camera comes round to the back
                if (!l.DoorOpen)
                {
                    if (Grabs(L.PartDoor)) yield return Handle(L.PartDoor, () => l.DoorOpen, 0.06f);
                    else OnClick(L.PartDoor);
                    yield return Until(() => l.DoorOpen, 1.5f);
                    yield return Wait(0.4f);
                }
                for (int i = 0; i < 2; i++)
                {
                    if (l.CellSeated(i)) continue;
                    int cell = i;
                    if (!l.Fits(cell)) { l.FlipCell(cell); yield return Wait(0.35f); } // turned to the slot's + mark first
                    if (Grabs(PartCell(cell))) yield return Handle(PartCell(cell), () => l.CellSeated(cell), 0.05f);
                    else
                    {
                        OnClick(PartCell(cell));
                        yield return Wait(0.7f);
                        OnAction(ActInsert, true);
                    }
                    yield return Until(() => l.CellSeated(cell), 1.5f);
                    yield return Wait(0.4f);
                }
            }
            if (l.IsCurrent(L.StepPower))
            {
                yield return Wait(0.8f);
                if (!l.SwitchOn) OnAction(ActPower, true);
                if (l.CrankWanted && !l.ChargeFull)
                {
                    yield return Until(() => l.CrankNow || l.Powered, (float)L.FlatGlowSeconds + 1f);
                    yield return Wait(1.2f);
                    OnAction(ActUnfold, true);
                    yield return Wait(0.5f);
                    OnAction(ActCrank, true); // held (the key) or started (the no-drag toggle)
                    yield return Until(() => l.ChargeFull, 9f);
                    if (!Toggle) OnAction(ActCrank, false);
                    _crankAuto = false;
                    yield return Wait(0.5f);
                    if (!l.SwitchOn) OnAction(ActPower, true);
                }
                yield return Until(() => l.Powered, 2f);
                yield return Wait(0.5f);
            }
            if (l.IsCurrent(L.StepBand)) { yield return Wait(0.7f); OnAction(ActBand, true); yield return Wait(0.5f); }
            if (l.IsCurrent(L.StepAntenna))
            {
                yield return Wait(0.8f);
                if (Grabs(L.PartAntenna)) yield return Handle(L.PartAntenna, () => l.AntennaUp, 0.03f);
                else OnAction(ActAntenna, true);
                yield return Until(() => l.AntennaUp, 2.5f);
                yield return Wait(0.5f);
            }
            if (l.IsCurrent(L.StepTune))
            {
                yield return Wait(0.8f);
                if (l.Band != L.BandFm) { l.SetBand(L.BandFm); yield return Wait(0.4f); }
                if (!l.AntennaUp) { _antGoal = 1f; yield return Until(() => l.AntennaUp, 2f); }
                // fast while far, slow on the approach, then still until it locks (as a careful hand does)
                l.GrabDial();
                float t = 0f;
                while (t < 20f && !l.Tuned)
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    double diff = l.Target.Freq - l.Dial.Mhz;
                    double rate = System.Math.Abs(diff) > 0.6 ? 4.0 : System.Math.Abs(diff) > 0.04 ? 0.5 : 0.0;
                    l.TurnDial(System.Math.Sign(diff) * rate * dt / RadioBenchDial.MhzPerTurn * 360.0);
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                l.ReleaseDial();
                yield return Wait(0.4f);
            }
            if (l.IsCurrent(L.StepListen))
            {
                yield return Until(() => l.Done, (float)L.ListenSeconds + 1.5f);
                if (!l.Done) OnAction(ActListen, true);
                yield return Wait(0.3f);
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
                OnDrag(id, new Vector2(0f, 4f * k), perFrame * k);
                t += Time.unscaledDeltaTime;
                // a carried cell is pushed in once it is behind the bay (the pointer lets go there)
                if (CellOf(id) >= 0 && _carryGoal[CellOf(id)] >= 1f) break;
                yield return null;
            }
            OnRelease(id); OnPress(id, false);
            yield return Until(done, 1f);
        }

        /// <summary>Picked up to listen: the view settles on the front, the radio left playing as it was tuned.</summary>
        public override IEnumerator HandOver()
        {
            if (Studio == null) yield break;
            _handover = true;
            _crankKey = _crankAuto = false;
            Snd(TactileAudio.Lift, 0.6f);
            if (Options.ReduceMotion) yield break;
            Studio.Orbit.Go(-12, 12, 0.5, -0.02, 0.06, 0.0, 0.6);
            yield return Wait(0.65f);
        }

        public override void Dispose()
        {
            if (_static) _static.On = false;
        }
    }
}
