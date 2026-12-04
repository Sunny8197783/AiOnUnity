// 손으로 익히기, the flashlight bench ("flashlight"): the Unity half. The rules are FlashlightBenchLogic (pure); the
// torch is the Flashlight model (Resources/HandsOn/Flashlight.glb, parts by node name). This class turns the screen's
// pointer and keys into calls on the rules and shows what they say: the tail cap turning off its thread and set down,
// a cell lifted, turned end for end and slid into the tube (or bumping back when it is the wrong way round), the cap
// screwed home, and then the studio going dark and the switch lighting the lamp and a real beam across the floor.
//
// Every step has three ways in: the pointer (drag round the cap to turn it, click a cell to lift it, click it again to
// turn it, drag it into the tube or click the tube, click the switch), the keys (E, R) and, for the mobility,
// wheelchair and guardian profiles, clicks only (BenchOptions.Toggle). The cell callout says which way its + end
// points, in words, at the player's text size. Each sound doubles something seen; none for the deaf profile.
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using L = AiOn.Game.HandsOn.FlashlightBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class FlashlightBench : Bench
    {
        public const string Title = "손전등", Blurb = "뒷마개를 열고 건전지를 방향에 맞게 넣어 켜 본다.";
        public const string Resource = "HandsOn/Flashlight";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandsOnCatalog.Register(L.BenchId, Title, Blurb, () => new FlashlightBench(), 25);

        /// <summary>The torch's root on the plate (the plate's top), its cap's radius, the turn a drag gives over the cap's own path.</summary>
        static readonly Vector3 RootAt = new(0.01f, 0.008f, -0.01f);
        public const float CapRadius = 0.019f, CapGain = 2.4f;
        /// <summary>How far the cap slides off over the whole thread (m, the model's value), the key or click turn (turns per second).</summary>
        public const float CapSlide = 0.016f, CapRate = 1.1f;
        /// <summary>A held cell is pushed in once dragged this share of the way to the tube.</summary>
        public const float InsertAt = 0.55f;
        /// <summary>The beam: the bulb's glow, the spot's strength, reach and cone (degrees).</summary>
        public static readonly Color BulbColour = new(1f, 0.949f, 0.784f);
        public const float BeamIntensity = 7f, BeamRange = 4.5f, BeamAngle = 36f;

        const string ActCap = "cap", ActCell = "cell", ActFlip = "flip", ActSwitch = "switch";

        L _l;
        Transform _root, _body, _cap, _capOff, _switch, _switchOff, _switchOn, _slotA, _slotB;
        readonly Transform[] _cellT = new Transform[2];
        readonly Vector3[] _cellRestPos = new Vector3[2];
        readonly Quaternion[] _cellRestRot = new Quaternion[2];
        Renderer _bulb;
        Material _bulbOff, _bulbOn;
        Light _beam;
        GameObject _backdrop;
        Vector3 _capRest;
        HandsOnPart _pCap, _pTube, _pSwitch;
        readonly HandsOnPart[] _pCells = new HandsOnPart[2];
        string _grab;
        int _autoCap; // +1 unscrewing, -1 screwing by key or click, 0 not
        float _insertDrag;
        bool _refusedThisDrag; // a reversed cell bumped back in this drag: no more tries until it is let go or turned

        public override BenchLogic Logic => _l;
        public FlashlightBenchLogic Rules => _l;
        bool Toggle => Options.Toggle;

        // no place named here: the story's own toast right after says where the torch is put
        public override string DoneLine => "건전지를 넣고 켜 봤다.";

        public override string Status
        {
            get
            {
                if (_l == null) return null;
                if (_l.IsCurrent(L.StepCells))
                {
                    var held = _l.Held;
                    if (held != null) return _l.PlusToHead(held) ? "든 건전지: + 쪽이 전구 쪽" : "든 건전지: + 쪽이 꼬리 쪽";
                    return $"넣은 건전지: {_l.Seated} / {L.Cells.Length}";
                }
                if (_l.IsCurrent(L.StepSwitch) || _l.Done) return _l.Lit ? "불: 켜짐" : "불: 꺼짐";
                return null;
            }
        }

        // ------------------------------------------------------------------ build

        public override void Build(HandsOnStudio s, BenchOptions o)
        {
            _l = new L(o.Mode);
            var go = UtilityHandles.Load(s, Resource, RootAt, 0f);
            _root = go.transform;
            _body = UtilityHandles.Need(_root, "Body");
            _cap = UtilityHandles.Need(_root, "TailCap");
            _capOff = UtilityHandles.Need(_root, "TailCapOff");
            _switch = UtilityHandles.Need(_root, "Switch");
            _switchOff = UtilityHandles.Need(_root, "SwitchOff");
            _switchOn = UtilityHandles.Need(_root, "SwitchOn");
            _slotA = UtilityHandles.Need(_root, "SlotA");
            _slotB = UtilityHandles.Need(_root, "SlotB");
            _cellT[0] = UtilityHandles.Need(_root, "BatteryA");
            _cellT[1] = UtilityHandles.Need(_root, "BatteryB");
            _capRest = _cap.localPosition;
            for (int i = 0; i < 2; i++) { _cellRestPos[i] = _cellT[i].localPosition; _cellRestRot[i] = _cellT[i].localRotation; }

            var bulb = UtilityHandles.Need(_root, "Bulb");
            _bulb = bulb.GetComponent<Renderer>();
            if (_bulb) _bulbOff = _bulb.sharedMaterial;
            _bulbOn = s.Studio.Glow(BulbColour, 3f);

            // the beam: a real spot light from the head, along the torch, tilted a little up so it lands on the backdrop
            var head = UtilityHandles.Need(_root, "Head");
            _beam = s.Studio.Spot("Beam", Vector3.zero, Vector3.forward, BulbColour, 0f, BeamRange, BeamAngle, true);
            _beam.transform.SetParent(head, false);
            _beam.transform.localPosition = new Vector3(0.052f, 0f, 0f);
            _beam.transform.localRotation = Quaternion.LookRotation(new Vector3(1f, 0.1f, 0f).normalized, Vector3.up);
            // a wall far off on the head's side, where the beam lands once the room is dark (out of sight until then)
            _backdrop = s.Studio.Part(PrimitiveType.Cube, "Backdrop", s.Table, new Vector3(1.35f, 0.75f, 0f), Vector3.zero, new Vector3(0.02f, 1.5f, 2.2f), s.Studio.Lit(new Color(0.36f, 0.36f, 0.37f), 0.15f));
            _backdrop.SetActive(false);
            FindRoomLights(s);

            AddParts(s);
            s.Frame(new Vector3(0f, 0.035f, 0.03f), 0.5f, 0.15f, 1.8f, 18f, 22f);
            Show(0f);
            Parts();
        }

        void AddParts(HandsOnStudio s)
        {
            _pCap = s.AddPart(L.PartCap, "뒷마개", _cap, UtilityHandles.Box(_cap, _cap, 0.03f), default, 2, 0.006f);
            for (int i = 0; i < 2; i++)
                _pCells[i] = s.AddPart(L.Cells[i], "건전지", _cellT[i], UtilityHandles.Box(_cellT[i], _cellT[i], 0.02f), default, 2, 0.006f);
            // the tube's mouth at the tail: where a cell is put in once the cap is off
            var mouth = _body.InverseTransformPoint(_cap.position);
            _pTube = s.AddPart(L.PartTube, "건전지 넣는 곳", _body, new Bounds(mouth + new Vector3(0.004f, 0f, 0f), new Vector3(0.03f, 0.04f, 0.04f)), default, 1, 0.006f);
            _pSwitch = s.AddPart(L.PartSwitch, "스위치", _switch, UtilityHandles.Box(_switch, _switch, 0.018f), Vector3.up, 3, 0.006f);
        }

        HandsOnPart PartOf(string id)
        {
            switch (id)
            {
                case L.PartCap: return _pCap;
                case L.PartTube: return _pTube;
                case L.PartSwitch: return _pSwitch;
                case L.PartCellA: return _pCells[0];
                case L.PartCellB: return _pCells[1];
                default: return null;
            }
        }

        static int CellIndex(string id) => id == L.PartCellA ? 0 : id == L.PartCellB ? 1 : -1;

        // ------------------------------------------------------------------ the cap: how it turns

        /// <summary>
        /// The cap turns about the torch's axis; the point dragged is on its rim facing the camera. A positive turn about
        /// +x unscrews it (anticlockwise seen from the tail end).
        /// </summary>
        bool CapFrame(out Vector3 pivot, out Vector3 axis, out Vector3 tip)
        {
            pivot = axis = tip = default;
            if (!_cap) return false;
            axis = _root.TransformDirection(Vector3.right);
            pivot = _cap.TransformPoint(new Vector3(-0.012f, 0f, 0f));
            var toCam = Studio.Studio.Cam.transform.position - pivot;
            var n = toCam - Vector3.Project(toCam, axis);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
            tip = n.normalized * CapRadius;
            return true;
        }

        bool CapStep => _l.IsCurrent(L.StepCap) || _l.IsCurrent(L.StepClose);
        float CapSign => _l.IsCurrent(L.StepClose) ? -1f : 1f;

        // ------------------------------------------------------------------ what can be handled, and how

        public override bool Operable(string id)
        {
            var l = _l;
            if (_handover) return false;
            switch (id)
            {
                case L.PartCap: return CapStep && _capHome;
                case L.PartTube: return l.IsCurrent(L.StepCells) && l.Held != null;
                case L.PartSwitch: return !l.IsCurrent(L.StepCap) || l.Done;
                case L.PartCellA:
                case L.PartCellB: return l.IsCurrent(L.StepCells) && l.PlaceOf(id) != CellPlace.Seated;
                default: return false;
            }
        }

        public override bool Grabs(string id)
        {
            if (Toggle || !Operable(id)) return false;
            if (id == L.PartCap) return true;
            return CellIndex(id) >= 0 && _l.PlaceOf(id) == CellPlace.Hand;
        }

        public override string HoverHint(string id)
        {
            if (!Operable(id)) return null;
            switch (id)
            {
                case L.PartCap: return Toggle ? (CapSign > 0 ? "눌러서 풀기" : "눌러서 잠그기") : (CapSign > 0 ? "돌려서 풀기" : "돌려서 잠그기");
                case L.PartTube: return "눌러서 넣기";
                case L.PartSwitch: return "눌러서 켜기";
                default:
                    if (_l.PlaceOf(id) == CellPlace.Hand) return Toggle ? "눌러서 뒤집기" : "끌어서 넣기 · 눌러서 뒤집기";
                    return "눌러서 집기";
            }
        }

        public override bool DragAxis(string id, out Vector3 from, out Vector3 to)
        {
            from = to = default;
            if (id == L.PartCap && CapFrame(out var pivot, out var axis, out var tip))
            {
                UtilityHandles.Guide(pivot, axis, tip, CapSign, 0.035f, out from, out to);
                return true;
            }
            int i = CellIndex(id);
            if (i >= 0 && _l.PlaceOf(id) == CellPlace.Hand)
            {
                from = HeldWorld();
                to = _root.TransformPoint(_capRest + new Vector3(0.01f, 0f, 0f));
                return true;
            }
            return false;
        }

        /// <summary>Where a lifted cell is held: on the torch's axis behind the open tail.</summary>
        Vector3 HeldWorld() => _root.TransformPoint(_capRest + new Vector3(-0.05f, 0f, 0f));

        // ------------------------------------------------------------------ pointer

        public override void OnGrab(string id) { _grab = id; _autoCap = 0; _insertDrag = 0f; _refusedThisDrag = false; }

        public override void OnDrag(string id, Vector2 screenDelta, float along)
        {
            if (id == L.PartCap)
            {
                if (!CapFrame(out var pivot, out var axis, out var tip)) return;
                float deg = UtilityHandles.Degrees(Studio, pivot, axis, tip, screenDelta, CapGain);
                _l.TurnCap(deg / 360.0);
                return;
            }
            if (CellIndex(id) >= 0 && _l.PlaceOf(id) == CellPlace.Hand && !_refusedThisDrag)
            {
                _insertDrag = Mathf.Clamp(_insertDrag + along, 0f, 1f);
                if (_insertDrag >= InsertAt) { _insertDrag = 0f; if (Insert() == CellInsert.Refused) _refusedThisDrag = true; }
            }
        }

        public override void OnRelease(string id)
        {
            if (_grab == id) _grab = null;
            _insertDrag = 0f;
            _refusedThisDrag = false;
        }

        public override void OnClick(string id)
        {
            if (!Operable(id)) return;
            var l = _l;
            switch (id)
            {
                case L.PartCap:
                    if (Toggle) _autoCap = (int)CapSign;
                    else UtilityHandles.Play(this, TactileAudio.Press, 0.3f, 0.9f); // a tap: it wants turning
                    break;
                case L.PartTube: Insert(); break;
                case L.PartSwitch: PressSwitch(); break;
                default:
                    if (l.PlaceOf(id) == CellPlace.Hand) Flip();
                    else if (l.TakeCell(id)) UtilityHandles.Play(this, TactileAudio.Lift, 0.5f, 1.15f);
                    break;
            }
        }

        CellInsert Insert()
        {
            var held = _l.Held;
            int i = CellIndex(held);
            var r = _l.InsertCell();
            if (r == CellInsert.Refused && i >= 0) _bump[i] = 1f;
            return r;
        }

        /// <summary>The cell in the hand is turned end for end (a click on it or R); a turned cell may be tried again in the same drag.</summary>
        void Flip()
        {
            if (!_l.FlipCell()) return;
            _refusedThisDrag = false;
            UtilityHandles.Play(this, TactileAudio.Detent, 0.4f, 1.1f);
        }

        void PressSwitch()
        {
            bool lit = _l.Lit;
            _l.PressSwitch();
            if (_l.Lit == lit && !_l.Lit) _switchTap = 1f; // pushed, but nothing came on: it slides back
        }

        // ------------------------------------------------------------------ keys and the no-drag path

        static readonly BenchAction[] None = new BenchAction[0];
        static readonly BenchAction[] CapActs = { new(ActCap, "뒷마개 풀기", BenchAction.KeyE) };
        static readonly BenchAction[] CloseActs = { new(ActCap, "뒷마개 잠그기", BenchAction.KeyE) };
        static readonly BenchAction[] TakeActs = { new(ActCell, "건전지 집기", BenchAction.KeyE) };
        static readonly BenchAction[] HeldActs = { new(ActCell, "건전지 넣기", BenchAction.KeyE), new(ActFlip, Polarity.FlipLabel, BenchAction.KeyR) };
        static readonly BenchAction[] SwitchActs = { new(ActSwitch, "스위치 켜기", BenchAction.KeyE) };
        static readonly BenchAction[] DoneActs = { new(ActSwitch, "스위치 켜기·끄기", BenchAction.KeyE) };

        public override IReadOnlyList<BenchAction> Actions()
        {
            if (_handover) return None;
            switch (_l.Current?.Id)
            {
                case L.StepCap: return CapActs;
                case L.StepCells: return _l.Held != null ? HeldActs : TakeActs;
                case L.StepClose: return CloseActs;
                case L.StepSwitch: return SwitchActs;
                default: return _l.Done ? DoneActs : None;
            }
        }

        public override void OnAction(string id, bool down)
        {
            if (!down) return;
            var l = _l;
            switch (id)
            {
                case ActCap: if (CapStep) _autoCap = (int)CapSign; break;
                case ActCell:
                    if (!l.IsCurrent(L.StepCells)) break;
                    if (l.Held != null) { Insert(); break; }
                    foreach (var c in L.Cells)
                        if (l.PlaceOf(c) == CellPlace.Table) { if (l.TakeCell(c)) UtilityHandles.Play(this, TactileAudio.Lift, 0.5f, 1.15f); break; }
                    break;
                case ActFlip: Flip(); break;
                case ActSwitch: PressSwitch(); break;
            }
        }
    }
}
