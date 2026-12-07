// 손으로 익히기, the radio bench ("radio"): the Unity half. The rules are RadioBenchLogic (pure); the object is
// RadioBenchModel; this class turns the screen's pointer and keys into calls on the rules: the battery door dragged down,
// a cell carried from the table to the bay (right-click or R turns it end for end on the way), the thumb wheel rolled
// past its click, the band switch clicked across, the antenna drawn up by its tip, the dial and the crank turned round
// their hubs (the pointer's turn about the hub on the picture is the knob's turn).
//
// Every step has three ways in: the pointer, the keys (E, R, F, Space, A/D) and, for the mobility, wheelchair and
// guardian profiles, plain clicks with nothing held or dragged (BenchOptions.Toggle): a click picks a cell up and holds
// it behind the bay, the crank turns by itself once started, the dial steps by the R and F buttons. Every sound doubles
// something seen (a lamp, the needle, the signal meter, a line): none for the deaf profile, and the meter carries the
// hiss's news. Low vision hears the status (the frequency once the dial rests, the signal in words). Reduce motion:
// the camera cuts and nothing shakes.
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using L = AiOn.Game.HandsOn.RadioBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class RadioBench : Bench
    {
        public const string Title = "휴대용 라디오", Blurb = "건전지, 전원, 밴드, 안테나, 주파수를 직접 다뤄 본다.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandsOnCatalog.Register(L.BenchId, Title, Blurb, () => new RadioBench(), 20);

        /// <summary>Gallery runs finished this session: every second one is with cells that are nearly flat, so free practice meets the crank too.</summary>
        static int _freeDone;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _freeDone = 0;

        /// <summary>The gallery's battery for a run (pure; tested): fresh first, nearly flat after each finished fresh run. An explicit option wins.</summary>
        public static string FreeBattery(int finishedRuns) => finishedRuns % 2 == 1 ? L.BatteryLow : L.BatteryOk;

        /// <summary>The picture's size in canvas units (HandsOnScreen's stage): the pointer is tracked in these during a drag.</summary>
        public static readonly Vector2 StageUnits = new(1420f, 760f);
        /// <summary>A part counts as found after facing the camera this long (seconds).</summary>
        public const float Dwell = 0.3f;
        /// <summary>A carried cell let go past this share of the way is pushed into the bay.</summary>
        public const float InsertAt = 0.75f;
        /// <summary>The crank's pace when the key or the toggle turns it (turns per second: inside the steady band).</summary>
        public const float CrankKeyRate = 1.5f;
        /// <summary>A/D on the dial: the slow start and the top speed it builds to (MHz per second), and how long it takes.</summary>
        public const float AxisSlow = 0.6f, AxisFast = 4f, AxisRamp = 1.6f;
        /// <summary>The dial's no-drag steps (MHz): one detent, and the big step that comes near a station quickly.</summary>
        public const double NudgeStep = 0.1, BigStep = 1.0;

        public const string PartBody = "body", PartLed = "led", PartCharge = "charge", PartMeter = "meter";
        public static string PartCell(int i) => "cell" + i;
        public static string PartSlot(int i) => "slot" + i;

        // framings (table space; yaw, pitch in degrees; distance in metres): each centre a little under its part, so the
        // part sits above the middle, clear of the "지금" plate and the key row
        static readonly Vector3 LookCentre = new(0f, 0.05f, 0f), BayCentre = new(-0.075f, 0.022f, -0.02f), WheelCentre = new(-0.08f, 0.036f, 0f),
            CrankCentre = new(0.03f, 0.05f, -0.03f), FrontCentre = new(-0.03f, 0.044f, 0.025f), AntennaCentre = new(0.04f, 0.22f, 0f), TuneCentre = new(-0.08f, 0.048f, 0.03f);

        const string ActNext = "next", ActDoor = "door", ActTake = "take", ActInsert = "insert", ActFlip = "flip", ActPutDown = "putdown", ActPower = "power",
            ActUnfold = "unfold", ActCrank = "crank", ActBand = "band", ActAntenna = "antenna", ActLeft = "left", ActRight = "right", ActBigLeft = "bigleft", ActBigRight = "bigright", ActListen = "listen";

        L _l;
        RadioBenchModel _m;
        RadioStatic _static;
        HandsOnPart _pBody, _pDoor, _pWheel, _pBand, _pDial, _pAntenna, _pCrank, _pScale, _pLed, _pCharge, _pMeter;
        readonly HandsOnPart[] _pCell = new HandsOnPart[2], _pSlot = new HandsOnPart[2];
        readonly float[] _dwell = new float[4];
        readonly float[] _carry = new float[2], _carryGoal = new float[2], _flip = new float[2], _seat = new float[2], _bounce = new float[2];
        readonly int[] _aimSlot = { 0, 0 };
        Vector2 _vp, _ptr;
        string _grab;
        bool _handover, _axisHeld, _axisSeen, _crankKey, _crankAuto, _antFocus, _countedFree;
        RectTransform _view;
        float _axisT, _antGoal = -1f, _doorShown, _wheelShown, _bandShown, _antShown, _unfoldShown, _crankShown, _lastStill, _camAt = -1f;
        int _camStep = -1;

        public override BenchLogic Logic => _l;
        public RadioBenchLogic Rules => _l;
        public RadioBenchModel Model => _m;
        bool Toggle => Options.Toggle;
        bool Gallery => Options != null && Options.Mode == BenchLogic.FreeMode;

        public override string FinishLabel => Gallery ? "마치기" : "라디오 듣기";
        public override string DoneLine => Gallery ? "순서를 모두 해 봤다." : "방송이 잡혔다. 이제 라디오를 듣는다.";
        public override string QuickLabel => "바로 듣는다";

        // ------------------------------------------------------------------ build

        public override void Build(HandsOnStudio s, BenchOptions o)
        {
            var raw = o.Raw ?? new Newtonsoft.Json.Linq.JObject();
            if (o.Mode == BenchLogic.FreeMode && raw["battery"] == null)
            {
                raw = (Newtonsoft.Json.Linq.JObject)raw.DeepClone();
                raw["battery"] = FreeBattery(_freeDone);
            }
            _l = L.From(o.Mode, raw);
            _m = RadioBenchModel.Build(s);
            _l.SlotSign = new[] { _m.SlotSign(0), _m.SlotSign(1) };
            AddParts(s);
            if (_l.Has(L.StepLook)) s.Frame(LookCentre, 0.55f, 0.16f, 1.6f, 62f, 20f);
            else s.Frame(WheelCentre, 0.36f, 0.16f, 1.6f, -70f, 14f);
            _camStep = _l.CurrentIndex;
            _bandShown = _l.Band == L.BandFm ? 1f : 0f;
            if (!Options.Deaf) _static = RadioStatic.Create(s.transform);
            // a radio the story has the cells in (recall) shows them seated from the start
            for (int i = 0; i < 2; i++) if (_l.CellSeated(i)) { _carry[i] = _carryGoal[i] = 1f; _seat[i] = 1f; }
            // no cells at all (the story found none to put in): none lie on the table either
            if (_l.NoCells) for (int i = 0; i < 2; i++) { if (_m.Cells[i]) _m.Cells[i].gameObject.SetActive(false); if (_pCell[i] != null) _pCell[i].Enabled = false; }
            Show(0f);
            Parts();
        }

        static Bounds Grow(Bounds b, float min)
        {
            var size = b.size;
            size.x = Mathf.Max(size.x, min); size.y = Mathf.Max(size.y, min); size.z = Mathf.Max(size.z, min);
            return new Bounds(b.center, size);
        }

        void AddParts(HandsOnStudio s)
        {
            var m = _m;
            var body = m.Body;
            _pBody = s.AddPart(PartBody, null, body, new Bounds(new Vector3(0f, 0.0512f, 0f), new Vector3(0.17f, 0.1f, 0.05f)), default, -1, 0f);
            _pBody.Solid = true; // a click on the front never finds the battery door on the back
            _pDoor = s.AddPart(L.PartDoor, "건전지 덮개", m.Door, Grow(HandsOnStudio.LocalBounds(m.Door, m.Door), 0.012f), Vector3.back, 2, 0.006f);
            for (int i = 0; i < 2; i++)
            {
                _pCell[i] = s.AddPart(PartCell(i), "건전지", m.Cells[i], new Bounds(Vector3.zero, new Vector3(0.05f, 0.0145f, 0.0145f)), default, 4, 0.008f);
                _pSlot[i] = s.AddPart(PartSlot(i), "칸", m.Slots[i], new Bounds(Vector3.zero, new Vector3(0.05f, 0.015f, 0.015f)), default, 3, 0.003f);
            }
            var wheelAt = body.InverseTransformPoint(m.Wheel.position);
            _pWheel = s.AddPart(L.PartWheel, "전원·음량 바퀴", body, new Bounds(wheelAt + new Vector3(-0.005f, 0f, 0f), new Vector3(0.016f, 0.03f, 0.018f)), Vector3.left, 3, 0.006f);
            _pBand = s.AddPart(L.PartBand, "밴드: AM", m.Band.parent, new Bounds(new Vector3(0f, 0f, 0.002f), new Vector3(0.026f, 0.015f, 0.012f)), Vector3.forward, 3, 0.004f);
            var dialAt = body.InverseTransformPoint(m.Dial.position);
            _pDial = s.AddPart(L.PartDial, "주파수 다이얼", body, new Bounds(dialAt + new Vector3(0f, 0f, 0.005f), new Vector3(0.036f, 0.036f, 0.014f)), Vector3.forward, 2, 0.004f);
            _pAntenna = s.AddPart(L.PartAntenna, "안테나", m.Ant4, new Bounds(new Vector3(0f, 0.06f, 0f), new Vector3(0.016f, 0.125f, 0.016f)), default, 3, 0.006f);
            _pAntenna.LabelPoint = m.Ant4.InverseTransformPoint(m.Tip.position);
            _pCrank = s.AddPart(L.PartCrank, "충전 손잡이", m.Crank, Grow(HandsOnStudio.LocalBounds(m.Crank, m.Crank), 0.016f), Vector3.back, 2, 0.006f);
            _pScale = s.AddPart(L.PartScale, "주파수 눈금", m.Scale, HandsOnStudio.LocalBounds(m.Scale, m.Scale), Vector3.forward, 0, 0f);
            _pLed = s.AddPart(PartLed, "전원 표시등", m.PowerLed, new Bounds(Vector3.zero, Vector3.one * 0.012f), Vector3.forward, 0, 0f);
            _pCharge = s.AddPart(PartCharge, "충전 표시등", m.ChargeLed, new Bounds(Vector3.zero, Vector3.one * 0.012f), Vector3.forward, 0, 0f);
            _pMeter = s.AddPart(PartMeter, "신호 세기", m.Meter, new Bounds(new Vector3(0f, 0.034f, 0f), new Vector3(0.05f, 0.066f, 0.012f)), Vector3.forward, 0, 0f);
            _pMeter.LabelPoint = new Vector3(0f, 0.067f, 0f);
        }

        HandsOnPart PartOf(string id) => Studio != null ? Studio.Part(id) : null;

        static int CellOf(string id) => id == "cell0" ? 0 : id == "cell1" ? 1 : -1;
        static int SlotOfPart(string id) => id == "slot0" ? 0 : id == "slot1" ? 1 : -1;

        // ------------------------------------------------------------------ what can be handled, and how

        public override bool Operable(string id)
        {
            var l = _l;
            if (l.Done || _handover) return false;
            if (l.IsCurrent(L.StepLook)) return System.Array.IndexOf(L.LookParts, id) >= 0 && !l.HasSeen(id);
            if (!l.Ready) return false;
            int cell = CellOf(id), slot = SlotOfPart(id);
            if (cell >= 0) return l.Has(L.StepBatteries) && l.DoorOpen && !l.CellSeated(cell) && _bounce[cell] <= 0f;
            if (slot >= 0) return l.DoorOpen && l.Held >= 0 && l.CellIn(slot) < 0;
            switch (id)
            {
                case L.PartDoor: return l.Has(L.StepBatteries) && (!l.CellsIn || l.DoorOpen);
                case L.PartWheel: case L.PartBand: case L.PartAntenna: case L.PartDial: return true;
                case L.PartCrank: return l.CrankWanted;
                default: return false;
            }
        }

        public override bool Grabs(string id)
        {
            if (Toggle || !Operable(id) || _l.IsCurrent(L.StepLook)) return false;
            if (CellOf(id) >= 0) return true;
            switch (id)
            {
                case L.PartDoor: return !_l.DoorOpen;
                case L.PartWheel: case L.PartAntenna: case L.PartDial: return true;
                case L.PartCrank: return _l.HandleOut;
                default: return false;
            }
        }

        public override string HoverHint(string id)
        {
            if (!Operable(id)) return null;
            if (_l.IsCurrent(L.StepLook)) return "눌러서 확인";
            int cell = CellOf(id);
            if (cell >= 0) return _l.Held == cell && _carryGoal[cell] >= InsertAt ? "눌러서 칸에 넣기" : Toggle ? "눌러서 집기" : "끌어서 칸에 넣기";
            if (SlotOfPart(id) >= 0) return "눌러서 넣기";
            switch (id)
            {
                case L.PartDoor: return _l.DoorOpen ? "눌러서 닫기" : Toggle ? "눌러서 열기" : "아래로 끌어 열기";
                case L.PartWheel: return Toggle ? (_l.SwitchOn ? "눌러서 끄기" : "눌러서 켜기") : "위로 굴려 켜기";
                case L.PartBand: return _l.Band == L.BandFm ? "눌러서 AM으로" : "눌러서 FM으로";
                case L.PartAntenna: return Toggle ? (_l.AntennaUp ? "눌러서 접기" : "눌러서 뽑기") : "끝을 위로 끌어 뽑기";
                case L.PartDial: return Toggle ? "아래 R·F 버튼으로 돌리기" : "돌리듯 끌기 · 가까우면 천천히";
                case L.PartCrank: return !_l.HandleOut ? "눌러서 손잡이 펴기" : Toggle ? (_crankAuto ? "눌러서 멈추기" : "눌러서 돌리기") : "돌리듯 끌기 · 일정하게";
                default: return null;
            }
        }

        public override bool DragAxis(string id, out Vector3 from, out Vector3 to)
        {
            from = to = default;
            var m = _m;
            int cell = CellOf(id);
            if (cell >= 0)
            {
                int slot = _l.NextSlot;
                if (slot < 0) return false;
                from = m.CellRestWorld(cell); to = m.HoverWorld(slot);
                return true;
            }
            switch (id)
            {
                case L.PartDoor:
                {
                    float top = HandsOnStudio.LocalBounds(m.Door, m.Door).max.y;
                    var p = m.Door.parent;
                    from = p.TransformPoint(m.Door.localPosition + new Vector3(0f, top, 0f));
                    to = p.TransformPoint(m.Door.localPosition + Quaternion.Euler(-100f, 0f, 0f) * new Vector3(0f, top, 0f));
                    return true;
                }
                case L.PartWheel:
                    from = m.Wheel.position - m.Root.up * 0.02f; to = m.Wheel.position + m.Root.up * 0.02f;
                    return true;
                case L.PartAntenna:
                    from = Studio.Table.TransformPoint(m.TipFolded); to = Studio.Table.TransformPoint(m.TipOut);
                    return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ pointer

        public override void OnPointer(Vector2 viewport, bool inside) { if (inside) _vp = viewport; }

        public override void OnGrab(string id)
        {
            _grab = id;
            _ptr = (id == L.PartDial || id == L.PartCrank) && PointerOnStage(out var at) ? at : Vector2.Scale(_vp, StageUnits);
            int cell = CellOf(id);
            if (cell >= 0 && _l.Held >= 0 && _l.Held != cell) { _carryGoal[_l.Held] = 0f; _l.PutBack(_l.Held); }
            if (cell >= 0) { _l.TakeCell(cell); _aimSlot[cell] = Mathf.Max(0, _l.NextSlot); _carryGoal[cell] = _carry[cell]; }
            else if (id == L.PartDial) _l.GrabDial();
        }

        public override void OnDrag(string id, Vector2 screenDelta, float along)
        {
            int cell = CellOf(id);
            if (cell >= 0) _carryGoal[cell] = Mathf.Clamp01(_carryGoal[cell] + along);
            else switch (id)
            {
                case L.PartDoor: _l.PullDoor(along * 1.1); break;
                case L.PartWheel: _l.RollWheel(along * 0.9); break;
                case L.PartAntenna: _antGoal = -1f; _l.PullAntenna(along); break;
                case L.PartDial: _l.TurnDial(PointerTurn(_m.Dial.position, screenDelta)); return;
                case L.PartCrank: _l.TurnCrank(PointerTurn(_m.Crank.position, screenDelta)); return;
            }
            _ptr += screenDelta;
        }

        /// <summary>
        /// The knob's turn for this frame's pointer movement. The pointer is read straight from the mouse on the picture
        /// (stage units, whatever the window's fit scale), so it stays on the real pointer through a long drag; without a
        /// mouse or a picture (the scripted solve), the screen's delta.
        /// </summary>
        float PointerTurn(Vector3 hubWorld, Vector2 screenDelta)
        {
            if (PointerOnStage(out var now))
            {
                float turn = ScreenTurn(hubWorld, now - _ptr);
                _ptr = now;
                return turn;
            }
            float t = ScreenTurn(hubWorld, screenDelta);
            _ptr += screenDelta;
            return t;
        }

        /// <summary>The mouse on the studio's picture, in stage units from its lower left (false: no mouse, or no picture found).</summary>
        bool PointerOnStage(out Vector2 p)
        {
            p = default;
            var mouse = Mouse.current;
            if (mouse == null || Studio == null || Studio.Studio == null) return false;
            if (!_view)
            {
                var tex = Studio.Studio.Texture;
                if (!tex) return false;
                foreach (var img in Object.FindObjectsByType<RawImage>(FindObjectsSortMode.None))
                    if (img && img.isActiveAndEnabled && img.texture == tex) { _view = img.rectTransform; break; }
                if (!_view) return false;
            }
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_view, mouse.position.ReadValue(), null, out var lp)) return false;
            var r = _view.rect;
            if (r.width <= 0f || r.height <= 0f) return false;
            p = new Vector2((lp.x - r.xMin) / r.width * StageUnits.x, (lp.y - r.yMin) / r.height * StageUnits.y);
            return true;
        }

        public override void OnRelease(string id)
        {
            if (_grab == id) _grab = null;
            int cell = CellOf(id);
            if (cell >= 0)
            {
                if (_carryGoal[cell] >= InsertAt) TryInsert(cell);
                else { _l.PutBack(cell); _carryGoal[cell] = 0f; }
                return;
            }
            switch (id)
            {
                case L.PartDoor: _l.ReleaseDoor(); break;
                case L.PartDial: _l.ReleaseDial(); break;
            }
        }

        public override void OnClick(string id)
        {
            var l = _l;
            if (!Operable(id)) return;
            if (l.IsCurrent(L.StepLook)) { l.See(id); return; }
            int cell = CellOf(id), slot = SlotOfPart(id);
            if (cell >= 0) { if (_bounce[cell] <= 0f) ClickCell(cell); return; }
            if (slot >= 0) { if (l.Held >= 0) TryInsert(l.Held); return; }
            switch (id)
            {
                case L.PartDoor: if (l.DoorOpen) l.CloseDoor(); else l.OpenDoor(); break;
                case L.PartWheel: l.ToggleWheel(); break;
                case L.PartBand: l.ToggleBand(); break;
                case L.PartAntenna: _antGoal = l.AntennaUp ? 0f : 1f; break;
                case L.PartDial: Studio.FocusOn(_pDial, 0.3f); break;
                case L.PartCrank:
                    if (!l.HandleOut) l.UnfoldCrank(true);
                    else if (Toggle) _crankAuto = !_crankAuto;
                    break;
            }
        }

        /// <summary>
        /// The no-drag way with a cell: a click picks it up and holds it just behind the bay; a click on it there pushes it
        /// in (the held cell sits in front of the slot, so this is the click the slot's ring asks for). F puts it back.
        /// </summary>
        void ClickCell(int cell)
        {
            var l = _l;
            if (l.Held == cell && _carryGoal[cell] >= InsertAt) { TryInsert(cell); return; }
            if (l.Held >= 0 && l.Held != cell) { _carryGoal[l.Held] = 0f; l.PutBack(l.Held); }
            if (!l.TakeCell(cell)) return;
            _aimSlot[cell] = Mathf.Max(0, l.NextSlot);
            _carryGoal[cell] = 1f;
        }

        void TryInsert(int cell)
        {
            switch (_l.Insert(cell))
            {
                case CellTry.Seated: _seat[cell] = 0.001f; break;
                case CellTry.Reversed:
                    _bounce[cell] = 0.45f; // it goes in a little, stops on the wrong contact and comes back out
                    // still in the dragging hand (E pressed mid-drag): it stays held, so R turns it round at once
                    if (_grab == PartCell(cell)) _l.TakeCell(cell);
                    break;
                default: _carryGoal[cell] = 0f; _l.PutBack(cell); break;
            }
        }

        /// <summary>
        /// The knob's turn (degrees, clockwise seen from the front) for a pointer movement: its turn about the hub as the
        /// hub lies on the picture; near the hub, a sideways drag. Seen from behind, the screen's clockwise is the knob's
        /// anticlockwise.
        /// </summary>
        float ScreenTurn(Vector3 hubWorld, Vector2 delta)
        {
            var v = Studio.ViewportOf(hubWorld, out bool _);
            var r = _ptr - Vector2.Scale(v, StageUnits);
            float cw = r.sqrMagnitude > 18f * 18f ? -(r.x * delta.y - r.y * delta.x) / r.sqrMagnitude * Mathf.Rad2Deg : delta.x * 0.6f;
            var cam = Studio.Studio.Cam.transform.position;
            float side = Vector3.Dot(cam - hubWorld, _m.Body.forward) >= 0f ? 1f : -1f;
            return Mathf.Clamp(cw * side, -90f, 90f);
        }

        // ------------------------------------------------------------------ keys and the no-drag path

        static readonly BenchAction[] None = new BenchAction[0];
        static readonly BenchAction[] LookActs = { new(ActNext, "다음 부품 보기", BenchAction.KeyE) };
        static readonly BenchAction[] DoorActs = { new(ActDoor, "덮개 열기", BenchAction.KeyE) };
        static readonly BenchAction[] TakeActs = { new(ActTake, "건전지 집기", BenchAction.KeyE) };
        static readonly BenchAction[] HoldActs = { new(ActInsert, "칸에 넣기", BenchAction.KeyE), new(ActFlip, "뒤집기", BenchAction.KeyR), new(ActPutDown, "내려놓기", BenchAction.KeyF) };
        static readonly BenchAction[] PowerActs = { new(ActPower, "전원 켜기·끄기", BenchAction.KeyE) };
        static readonly BenchAction[] UnfoldActs = { new(ActUnfold, "손잡이 펴기", BenchAction.KeyF), new(ActPower, "전원 켜기·끄기", BenchAction.KeyE) };
        static readonly BenchAction[] CrankActs = { new(ActCrank, "손잡이 돌리기", BenchAction.KeySpace, true), new(ActPower, "전원 켜기·끄기", BenchAction.KeyE) };
        static readonly BenchAction[] CrankActsToggle = { new(ActCrank, "손잡이 돌리기·멈추기", BenchAction.KeySpace), new(ActPower, "전원 켜기·끄기", BenchAction.KeyE) };
        static readonly BenchAction[] BandActs = { new(ActBand, "FM으로 밀기", BenchAction.KeyE) };
        static readonly BenchAction[] AntennaActs = { new(ActAntenna, "안테나 뽑기", BenchAction.KeyE) };
        static readonly BenchAction[] TuneActs = { new("axis", "다이얼 돌리기", BenchAction.Axis), new(ActLeft, "왼쪽으로 조금", BenchAction.KeyR), new(ActRight, "오른쪽으로 조금", BenchAction.KeyF) };
        // the no-drag dial: big steps to come near (a still step never smears the signal, so a big one can land past the
        // station: the small ones bring it back), small steps to lock
        static readonly BenchAction[] TuneActsToggle =
        {
            new(ActBigLeft, "왼쪽으로 크게", BenchAction.KeySpace), new(ActLeft, "왼쪽으로 조금", BenchAction.KeyR),
            new(ActRight, "오른쪽으로 조금", BenchAction.KeyF), new(ActBigRight, "오른쪽으로 크게", BenchAction.KeyE),
        };
        static readonly BenchAction[] ListenActs = { new(ActListen, "듣기", BenchAction.KeyE) };

        public override IReadOnlyList<BenchAction> Actions()
        {
            if (_handover) return None;
            var l = _l;
            switch (l.Current?.Id)
            {
                case L.StepLook: return LookActs;
                case L.StepBatteries: return !l.DoorOpen ? DoorActs : l.Held >= 0 ? HoldActs : TakeActs;
                case L.StepPower:
                    if (l.CrankNow) return !l.HandleOut ? UnfoldActs : Toggle ? CrankActsToggle : CrankActs;
                    return PowerActs;
                case L.StepBand: return BandActs;
                case L.StepAntenna: return AntennaActs;
                case L.StepTune: return Toggle ? TuneActsToggle : TuneActs;
                case L.StepListen: return ListenActs;
                default: return None;
            }
        }

        public override void OnAction(string id, bool down)
        {
            var l = _l;
            switch (id)
            {
                case ActNext: if (down) NextPart(); break;
                case ActDoor: if (down) l.OpenDoor(); break;
                case ActTake: if (down) TakeNext(); break;
                case ActInsert: if (down && l.Held >= 0) { _carryGoal[l.Held] = 1f; TryInsert(l.Held); } break;
                case ActFlip: if (down) l.FlipCell(); break;
                case ActPutDown: if (down && l.Held >= 0) { _carryGoal[l.Held] = 0f; l.PutBack(l.Held); } break;
                case ActPower: if (down) l.ToggleWheel(); break;
                case ActUnfold: if (down) l.UnfoldCrank(true); break;
                case ActCrank:
                    if (Toggle) { if (down) _crankAuto = !_crankAuto; }
                    else _crankKey = down;
                    break;
                case ActBand: if (down) l.SetBand(L.BandFm); break;
                case ActAntenna: if (down) _antGoal = 1f; break;
                case ActLeft: if (down) l.NudgeDial(-NudgeStep); break;
                case ActRight: if (down) l.NudgeDial(NudgeStep); break;
                case ActBigLeft: if (down) l.NudgeDial(-BigStep); break;
                case ActBigRight: if (down) l.NudgeDial(BigStep); break;
                case ActListen: if (down) l.Listen(); break;
            }
        }

        /// <summary>A/D on the dial: the hand turns it slowly at first, faster the longer the key is held; let go, it coasts on a little.</summary>
        public override void OnAxis(float x, float dt)
        {
            // the dial turns by keys only once tuning is due and the radio plays (A/D in an earlier step would move it unseen)
            if (!_l.Ready || _l.Done || !_l.Powered || !(_l.Reached(L.StepTune) || _l.IsDone(L.StepTune))) return;
            if (!_axisHeld) { _axisHeld = true; _axisT = 0f; _l.GrabDial(); }
            _axisSeen = true;
            _axisT += dt;
            float rate = Mathf.Lerp(AxisSlow, AxisFast, Mathf.SmoothStep(0f, 1f, _axisT / AxisRamp));
            _l.TurnDial(x * rate * dt / (float)RadioBenchDial.MhzPerTurn * 360f);
        }

        void TakeNext()
        {
            for (int i = 0; i < 2; i++) if (!_l.CellSeated(i)) { ClickCell(i); return; }
        }

        /// <summary>The look-round by key: turns to the next part not found yet.</summary>
        void NextPart()
        {
            foreach (var id in L.LookParts)
            {
                if (_l.HasSeen(id)) continue;
                Studio.FocusOn(PartOf(id), id == L.PartAntenna ? 0.5f : 0.32f);
                if (id == L.PartAntenna) _antFocus = true; // the key brought it into view: it counts once it is there
                return;
            }
        }
    }
}
