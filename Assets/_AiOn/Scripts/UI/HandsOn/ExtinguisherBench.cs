// 손으로 익히기, the extinguisher bench ("extinguisher"): the Unity half. The rules are ExtinguisherBenchLogic (pure); the
// object is ExtinguisherBenchModel; this class turns the screen's pointer and keys into calls on the rules and shows
// what they say: the pin sliding stiffly and springing back, binding while the glove is on the lever, the seal and the
// pin dropping onto the plate, the nozzle coming out of its clip, powder on the practice boards, the needle falling.
//
// Every step has three ways in: the pointer (drag the seal, the pin ring, the nozzle; hold the lever), the keys (E, F,
// Space, A/D) and, for the mobility, wheelchair and guardian profiles, plain clicks with nothing held or dragged
// (BenchOptions.Toggle). Each sound here doubles something seen (a flash, a part moving, a line): none for the deaf
// profile. With reduce motion the camera cuts and nothing shakes.
using System.Collections;
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.Story;
using AiOn.UI.Polish;
using AiOn.UI.Studio.Polish;
using Newtonsoft.Json.Linq;
using UnityEngine;
using L = AiOn.Game.HandsOn.ExtinguisherBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class ExtinguisherBench : Bench
    {
        public const string Title = "분말 소화기", Blurb = "봉인줄, 안전핀, 노즐, 손잡이를 순서대로 직접 다뤄 본다.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandsOnCatalog.Register(L.BenchId, Title, Blurb, () => new ExtinguisherBench(), 10);

        /// <summary>A drag covers this share of what it would by geometry alone: the pin is stiff, the nozzle sits firmly in its clip.</summary>
        public const float PinDragScale = 0.5f, NozzleDragScale = 0.7f;
        /// <summary>The key or click pull: the pin's travel per second, and how long it strains against a bind before the hand lets go.</summary>
        public const float AutoPullRate = 2.4f, AutoPullGiveUp = 0.4f;
        /// <summary>A part counts as found (or the gauge as read) after facing the camera this long (seconds).</summary>
        public const float Dwell = 0.3f;

        // the framings of the steps (table space; yaw, pitch in degrees, distance in metres). Each centre sits a little
        // under what the step is about: the screen's "지금" plate and key row lie over the bottom of the picture, so the
        // part is shown above the middle and what is needed with it (the grip band under the pin) stays clear of them
        static readonly Vector3 LookCentre = new(0f, 0.25f, 0f), PinCentre = new(0.002f, 0.45f, 0.025f), NozzleCentre = new(0.04f, 0.28f, 0f), SprayCentre = new(0.1f, 0.22f, -0.5f);
        /// <summary>The gauge face on the table: the view turns and zooms about it while it is read.</summary>
        static readonly Vector3 GaugeCentre = HeldKit.FaceCentre + ExtinguisherBenchModel.Offset;
        const float LookDistance = 1.55f, PinDistance = 0.8f;

        const string ActNext = "next", ActGauge = "gauge", ActSeal = "seal", ActBody = "body", ActPin = "pin", ActNozzle = "nozzle", ActSqueeze = "squeeze", ActLeft = "left", ActRight = "right", ActSweep = "sweep";

        L _l;
        ExtinguisherBenchModel _m;
        HandsOnPart _pGauge, _pPin, _pNozzle, _pSeal, _pLever, _pBody, _pLabel, _pTarget;
        NeedleSpring _needle, _pinSpring;
        readonly float[] _dwell = new float[3];
        string _grab, _hand;
        bool _pulling, _aimStepping, _handover, _wasSeal, _wasPin, _wasNozzle, _wasSpray, _wasSwept, _wasGauge, _wasDone;
        float _pullStrain, _pinShown, _liftShown, _squeeze, _roar, _aimShown, _aimGoal, _gaugeDwell, _lastPointerX = -1f, _camAt = -1f, _pinTick;
        int _seen, _slips, _camStep = -1;

        public override BenchLogic Logic => _l;
        public ExtinguisherBenchLogic Rules => _l;
        public ExtinguisherBenchModel Model => _m;

        // (the gallery has no fire to carry it to: there the bench simply ends)
        bool Gallery => Options != null && Options.Mode == BenchLogic.FreeMode;
        public override string FinishLabel => Gallery ? "마치기" : "소화기 들기";
        public override string DoneLine => Gallery ? "순서를 모두 해 봤다." : "순서를 모두 해 봤다. 이제 소화기를 든다.";
        public override string QuickLabel => "바로 든다";

        public override string Status =>
            _l == null || !_l.Reached(L.StepSeal) || _l.PinOut ? null : _l.Hand == L.HandLever ? "손 위치: 손잡이" : "손 위치: 몸통";
        /// <summary>Amber only while the hand on the lever would bind the pin that is due now.</summary>
        public override bool StatusWarn => _l != null && !_l.PinOut && _l.IsCurrent(L.StepPin) && _l.Hand == L.HandLever;

        // ------------------------------------------------------------------ build

        public override void Build(HandsOnStudio s, BenchOptions o)
        {
            // gaugeChecked / needle: 1장 read this same extinguisher's gauge a moment ago (ExtinguisherScene.BenchExtra)
            var nd = o.Raw?["needle"];
            double needle = nd != null && (nd.Type == JTokenType.Float || nd.Type == JTokenType.Integer) ? (double)nd : double.NaN;
            _l = new L(o.Mode, o.Flag("low"), o.Flag("gaugeChecked"), needle);
            _wasGauge = _l.GaugeRead; // read before the bench (1장's check): no tap on the first frame
            _m = ExtinguisherBenchModel.Build(s, o.ReduceMotion);
            _needle = new NeedleSpring((float)_l.Needle);
            _pinSpring = new NeedleSpring(0f) { Stiffness = 420f, Damping = 22f }; // a short, slightly lively return
            _hand = _l.Hand;
            AddParts(s);
            // the first meeting starts from behind: the gauge, the pin and the nozzle are found by turning it
            if (_l.Has(L.StepLook)) s.Frame(LookCentre, LookDistance, 0.3f, 2.6f, -150f, 14f);
            else s.Frame(PinCentre, PinDistance, 0.3f, 2.6f, 48f, 22f);
            _camStep = _l.CurrentIndex;
            if (_l.Reached(L.StepNozzle)) _m.ShowTarget();
            Show(0f);
            Parts();
        }

        void AddParts(HandsOnStudio s)
        {
            var kit = _m.Kit;
            var model = kit.Model;
            float axisZ = ExtinguisherBenchModel.TankAxisZ, r = ExtinguisherBenchModel.TankRadius;
            _pBody = s.AddPart(L.PartBody, "몸통", model, new Bounds(new Vector3(0f, 0.29f, axisZ), new Vector3(r * 2f, 0.44f, r * 2f)), default, -1, 0f);
            _pBody.Solid = true; // a click on the back of the tank does not find the gauge or the nozzle on its far side
            _pGauge = s.AddPart(L.PartGauge, "압력계", model, new Bounds(HeldKit.FaceCentre, new Vector3(0.05f, 0.05f, 0.014f)), Vector3.forward, 2, 0.008f);
            _pLabel = s.AddPart(L.PartLabel, "제조 연월", model, new Bounds(new Vector3(0f, 0.335f, axisZ - r - 0.002f), new Vector3(0.07f, 0.06f, 0.008f)), Vector3.back, 1, 0.006f);
            _pLever = kit.Lever
                ? s.AddPart(L.PartLever, "손잡이", kit.Lever, new Bounds(new Vector3(-0.058f, 0.025f, 0f), new Vector3(0.14f, 0.072f, 0.03f)), default, 1, 0.018f)
                : s.AddPart(L.PartLever, "손잡이", model, new Bounds(new Vector3(-0.034f, 0.624f, 0.03f), new Vector3(0.14f, 0.072f, 0.03f)), default, 1, 0.018f);
            _pPin = _m.Pin
                ? s.AddPart(L.PartPin, "안전핀", _m.Pin, new Bounds(new Vector3(0f, 0f, 0.0175f), new Vector3(0.032f, 0.008f, 0.034f)), new Vector3(0f, 0.45f, 1f), 3, 0.012f)
                : s.AddPart(L.PartPin, "안전핀", model, new Bounds(new Vector3(0.002f, 0.6115f, 0.0635f), new Vector3(0.032f, 0.008f, 0.034f)), new Vector3(0f, 0.45f, 1f), 3, 0.012f);
            _pSeal = s.AddPart(L.PartSeal, "봉인줄", _m.Seal ? _m.Seal : model, new Bounds(ExtinguisherBenchModel.SealCentre, new Vector3(0.008f, 0.026f, 0.018f)), new Vector3(-0.2f, 0f, 1f), 4, 0.012f);
            _pNozzle = s.AddPart(L.PartNozzle, "노즐", _m.NozzleRoot, new Bounds(new Vector3(0f, 0f, -0.063f), new Vector3(0.03f, 0.03f, 0.128f)), Vector3.up, 2, 0.012f);
            _pTarget = s.AddPart("target", "연습 표적", _m.Target, new Bounds(new Vector3(0f, ExtinguisherBenchModel.TargetMidY, 0f), new Vector3(ExtinguisherBenchModel.TargetHalf * 2f, ExtinguisherBenchModel.BoardHeight, 0.03f)), Vector3.forward, 0, 0f);
            _pTarget.LabelPoint = new Vector3(0f, ExtinguisherBenchModel.TargetMidY + ExtinguisherBenchModel.BoardHeight / 2f, 0f);
            // the body's name points at where the hand takes it (the grip band)
            _pBody.LabelPoint = new Vector3(0f, ExtinguisherBenchModel.GripY, axisZ);
        }

        HandsOnPart PartOf(string id) => Studio != null ? Studio.Part(id) : null;

        // ------------------------------------------------------------------ what can be handled, and how

        bool Toggle => Options.Toggle;

        /// <summary>
        /// At the squeeze the whole extinguisher is the lever's handle for the pointer: from across the studio the lever
        /// itself is a small thing to catch, and holding the extinguisher is what the hand does anyway.
        /// </summary>
        string AsLever(string id) => id == L.PartBody && _l.IsCurrent(L.StepSqueeze) ? L.PartLever : id;

        public override bool Operable(string id)
        {
            var l = _l;
            if (l.Done || _handover) return false;
            bool look = l.IsCurrent(L.StepLook);
            switch (id)
            {
                case L.PartGauge: return (look && !l.HasSeen(id)) || l.IsCurrent(L.StepGauge);
                case L.PartPin: return look ? !l.HasSeen(id) : l.Reached(L.StepSeal) && !l.PinOut;
                case L.PartNozzle: return look ? !l.HasSeen(id) : l.IsCurrent(L.StepNozzle);
                case L.PartSeal: return l.IsCurrent(L.StepSeal);
                case L.PartLever: return l.Reached(L.StepSeal);
                case L.PartBody: return l.IsCurrent(L.StepSqueeze) || (l.Reached(L.StepSeal) && !l.PinOut && l.Hand == L.HandLever);
                case L.PartLabel: return l.Mode != BenchLogic.Recall && !l.LabelRead && !l.Reached(L.StepSeal);
                default: return false;
            }
        }

        public override bool Grabs(string id)
        {
            if (Toggle || !Operable(id) || _l.IsCurrent(L.StepLook)) return false;
            id = AsLever(id);
            return id == L.PartSeal || id == L.PartPin || id == L.PartNozzle || id == L.PartLever;
        }

        public override string HoverHint(string id)
        {
            if (!Operable(id)) return null;
            if (_l.IsCurrent(L.StepLook) && id != L.PartLabel) return "눌러서 확인";
            switch (AsLever(id))
            {
                case L.PartGauge: return "눌러서 가까이 보기";
                case L.PartLabel: return "눌러서 제조 연월 보기";
                case L.PartSeal: return Toggle ? "눌러서 떼기" : "끌어서 떼기";
                case L.PartPin: return Toggle ? "눌러서 뽑기" : "끌어서 끝까지 뽑기";
                case L.PartNozzle: return Toggle ? "눌러서 빼기" : "끌어서 빼기";
                case L.PartLever: return Toggle ? (_l.Squeezing ? "눌러서 놓기" : "눌러서 쥐기") : _l.IsCurrent(L.StepSqueeze) ? "누른 채 좌우로 쓸기" : "누르고 있기";
                case L.PartBody: return "눌러서 몸통 잡기";
                default: return null;
            }
        }

        public override bool DragAxis(string id, out Vector3 from, out Vector3 to)
        {
            from = to = default;
            switch (id)
            {
                case L.PartPin: return _m.PinAxis(out from, out to);
                case L.PartSeal: _m.SealAxis(out from, out to); return true;
                case L.PartNozzle: _m.NozzleAxis(out from, out to); return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ pointer

        public override void OnGrab(string id)
        {
            _grab = id;
            _pulling = false;
        }

        public override void OnDrag(string id, Vector2 screenDelta, float along)
        {
            switch (AsLever(id))
            {
                case L.PartSeal: _l.PullSeal(along); break;
                case L.PartPin: _l.PullPin(along * PinDragScale); break;
                case L.PartNozzle: _l.LiftNozzle(along * NozzleDragScale); break;
                // the hand on the lever also carries the aim: left and right across the target
                case L.PartLever: _aimStepping = false; _l.SetAim(_l.Aim + screenDelta.x / 260.0); break;
            }
        }

        public override void OnRelease(string id)
        {
            if (_grab == id) _grab = null;
            switch (id)
            {
                case L.PartSeal: _l.ReleaseSeal(); break;
                case L.PartPin: LetGoOfPin(); break;
                case L.PartNozzle: _l.ReleaseNozzle(); break;
            }
        }

        void LetGoOfPin()
        {
            if (_l.PinOut) return;
            _pinSpring.Value = _pinShown; _pinSpring.Velocity = 0f;
            if (_l.ReleasePin()) Snd(TactileAudio.Settle, 0.7f, 0.9f); // it went back: the amber line says why
        }

        public override void OnPress(string id, bool held)
        {
            if (AsLever(id) == L.PartLever && !Toggle) _l.Squeeze(held);
        }

        public override void OnClick(string id)
        {
            var l = _l;
            if (!Operable(id)) return;
            if (l.IsCurrent(L.StepLook) && id != L.PartLabel) { l.See(id); return; }
            switch (AsLever(id))
            {
                case L.PartGauge: Studio.FocusOn(_pGauge, 0.36f); break;
                case L.PartLabel:
                    Studio.FocusOn(_pLabel, 0.42f);
                    if (l.ReadLabel()) Snd(TactileAudio.Detent, 0.5f);
                    break;
                case L.PartBody: l.GripBody(); break;
                case L.PartSeal: l.RemoveSeal(); break;
                case L.PartPin:
                    if (Toggle) StartPull();
                    else { _pinSpring.Value = 0.07f; _pinSpring.Velocity = 0f; Snd(TactileAudio.Press, 0.35f, 0.8f); } // a tap only shows it is stiff: it wants a pull
                    break;
                case L.PartNozzle: if (Toggle) l.TakeNozzle(); break;
                case L.PartLever: if (Toggle) l.Squeeze(!l.Squeezing); break;
            }
        }

        public override void OnPointer(Vector2 viewport, bool inside)
        {
            // squeezing with the key leaves the pointer free: the powder goes to where the pointer is across the boards
            if (inside && _l.Squeezing && _grab == null && _lastPointerX >= 0f && Mathf.Abs(viewport.x - _lastPointerX) > 0.0008f)
            {
                _aimStepping = false;
                _l.SetAim(AimAt(viewport));
            }
            _lastPointerX = inside ? viewport.x : -1f;
        }

        /// <summary>The aim that lands under a point of the picture: its ray met with the boards' plane (the picture's width when it never meets it).</summary>
        float AimAt(Vector2 viewport)
        {
            var ray = Studio.RayAt(viewport);
            var o = Studio.Table.InverseTransformPoint(ray.origin);
            var d = Studio.Table.InverseTransformDirection(ray.direction);
            if (Mathf.Abs(d.z) > 1e-4f)
            {
                float t = (ExtinguisherBenchModel.TargetAt.z - o.z) / d.z;
                if (t > 0f) return ExtinguisherBenchModel.AimOf(o.x + d.x * t);
            }
            return Mathf.Clamp((viewport.x - 0.5f) * 2.6f, -1f, 1f);
        }

        // ------------------------------------------------------------------ keys and the no-drag path

        static readonly BenchAction[] None = new BenchAction[0];
        static readonly BenchAction[] LookActs = { new(ActNext, "다음 부품 보기", BenchAction.KeyE) };
        static readonly BenchAction[] GaugeActs = { new(ActGauge, "압력계 가까이 보기", BenchAction.KeyE) };
        static readonly BenchAction[] SealActs = { new(ActSeal, "봉인줄 떼기", BenchAction.KeyE), new(ActBody, "몸통 잡기", BenchAction.KeyF) };
        static readonly BenchAction[] PinActs = { new(ActBody, "몸통 잡기", BenchAction.KeyF), new(ActPin, "안전핀 당기기", BenchAction.KeyE), new(ActSqueeze, "손잡이 쥐기", BenchAction.KeySpace, true) };
        static readonly BenchAction[] PinActsToggle = { new(ActBody, "몸통 잡기", BenchAction.KeyF), new(ActPin, "안전핀 당기기", BenchAction.KeyE), new(ActSqueeze, "손잡이 쥐기·놓기", BenchAction.KeySpace) };
        static readonly BenchAction[] NozzleActs = { new(ActNozzle, "노즐 빼서 잡기", BenchAction.KeyE), new(ActSqueeze, "손잡이 쥐기", BenchAction.KeySpace, true) };
        static readonly BenchAction[] NozzleActsToggle = { new(ActNozzle, "노즐 빼서 잡기", BenchAction.KeyE), new(ActSqueeze, "손잡이 쥐기·놓기", BenchAction.KeySpace) };
        static readonly BenchAction[] SqueezeActs = { new(ActSqueeze, "손잡이 쥐기", BenchAction.KeySpace, true), new(ActSweep, "좌우로 쓸기", BenchAction.Axis) };
        static readonly BenchAction[] SqueezeActsToggle = { new(ActSqueeze, "손잡이 쥐기·놓기", BenchAction.KeySpace), new(ActLeft, "왼쪽으로", BenchAction.KeyR), new(ActRight, "오른쪽으로", BenchAction.KeyF) };
        static readonly BenchAction[] SqueezeActsRecall = { new(ActSqueeze, "손잡이 쥐기", BenchAction.KeySpace, true) };
        static readonly BenchAction[] SqueezeActsRecallToggle = { new(ActSqueeze, "손잡이 쥐기·놓기", BenchAction.KeySpace) };

        public override IReadOnlyList<BenchAction> Actions()
        {
            if (_handover) return None;
            bool recall = _l.Mode == BenchLogic.Recall;
            switch (_l.Current?.Id)
            {
                case L.StepLook: return LookActs;
                case L.StepGauge: return GaugeActs;
                case L.StepSeal: return SealActs;
                case L.StepPin: return Toggle ? PinActsToggle : PinActs;
                case L.StepNozzle: return Toggle ? NozzleActsToggle : NozzleActs;
                case L.StepSqueeze: return recall ? (Toggle ? SqueezeActsRecallToggle : SqueezeActsRecall) : Toggle ? SqueezeActsToggle : SqueezeActs;
                default: return None;
            }
        }

        public override void OnAction(string id, bool down)
        {
            var l = _l;
            switch (id)
            {
                case ActNext: if (down) NextPart(); break;
                case ActGauge: if (down) Studio.FocusOn(_pGauge, 0.36f); break;
                case ActSeal: if (down) l.RemoveSeal(); break;
                case ActBody: if (down) l.GripBody(); break;
                case ActPin: if (down) StartPull(); break;
                case ActNozzle: if (down) l.TakeNozzle(); break;
                case ActSqueeze:
                    if (Toggle) { if (down) l.Squeeze(!l.Squeezing); }
                    else l.Squeeze(down);
                    break;
                case ActLeft: if (down) StepAim(-1); break;
                case ActRight: if (down) StepAim(1); break;
            }
        }

        public override void OnAxis(float x, float dt)
        {
            _aimStepping = false;
            _l.SetAim(_l.Aim + x * dt * 1.5);
        }

        /// <summary>The look-round by key: turns to the next part not found yet (it lights up once it faces the camera).</summary>
        void NextPart()
        {
            foreach (var id in L.LookParts)
            {
                if (_l.HasSeen(id)) continue;
                Studio.FocusOn(PartOf(id), id == L.PartNozzle ? 0.9f : 0.7f);
                return;
            }
        }

        /// <summary>The pull by key or click: the same pull as a drag, at a steady hand's pace, against the same binds.</summary>
        void StartPull()
        {
            if (_l.PinOut || _pulling || !_l.Reached(L.StepSeal)) return;
            _pulling = true; _pullStrain = 0f;
        }

        void AutoPull(float dt)
        {
            var r = _l.PullPin(dt * AutoPullRate);
            if (r == PinPull.Out || r == PinPull.None) { _pulling = false; return; }
            if (r != PinPull.BoundByLever && r != PinPull.BoundBySeal) return;
            _pullStrain += dt;
            if (_pullStrain < AutoPullGiveUp) return;
            _pulling = false;
            LetGoOfPin();
        }

        /// <summary>The aim by click (the no-drag sweep): one board to the left or right, eased.</summary>
        void StepAim(int dir)
        {
            float from = _aimStepping ? _aimGoal : Mathf.Round((float)_l.Aim / 0.72f) * 0.72f;
            _aimGoal = Mathf.Clamp(from + dir * 0.72f, -0.72f, 0.72f);
            _aimStepping = true;
        }
    }
}
