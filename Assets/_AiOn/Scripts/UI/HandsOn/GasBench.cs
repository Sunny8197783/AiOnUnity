// 손으로 익히기, the gas bench ("gas"): the Unity half. The rules are GasBenchLogic (pure); the wall is the GasValve
// model (Resources/HandsOn/GasValve.glb, parts by node name) dressed by GasBenchSet into a kitchen. This class turns the
// screen's pointer and keys into calls on the rules and shows what they say: the range knob turned to 꺼짐 and the flame
// going out, the two red levers turned a quarter, a switch clicking with a spark, the window sliding open.
//
// Every step has three ways in: the pointer (drag the end of a handle round its stem, drag the window), the keys (E
// for the handles; in the beat R, F and Space for the light switch, the window and the hood, in that neutral order and
// none on E, so Enter never makes the choice and the first button never gives the answer away) and, for the mobility,
// wheelchair and guardian profiles, plain clicks with nothing dragged (BenchOptions.Toggle: a click turns the handle
// by itself). Each sound doubles something seen; none for the deaf profile. With reduce motion the camera cuts and
// nothing shakes or flickers. No line says which way a handle turns: the sources only say "잠근다".
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using L = AiOn.Game.HandsOn.GasBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class GasBench : Bench
    {
        public const string Title = "가스 밸브", Blurb = "연소기 콕, 중간밸브, 메인밸브를 차례로 잠그고 환기해 본다.";
        public const string Resource = "HandsOn/GasValve";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandsOnCatalog.Register(L.BenchId, Title, Blurb, () => new GasBench(), 35);

        /// <summary>The model's root on the table: the slice and its window wall centred on the studio.</summary>
        static readonly Vector3 RootAt = new(0.27f, 0f, -0.12f);
        /// <summary>The knob's angle while the burner is lit (the model's 강); the levers' angle shut (a quarter turn).</summary>
        public const float KnobLit = -90f, LeverShut = -90f;
        /// <summary>The key or click turn: share of a quarter turn per second.</summary>
        public const float AutoRate = 1.25f;
        /// <summary>A drag on a handle's end turns it a little more than the end's own path (the stems are stiff but short).</summary>
        public const float DragGain = 1.2f;

        const string ActTurn = "turn", ActWindow = "window", ActLight = "light", ActHood = "hood";

        L _l;
        GasBenchSet _set;
        Transform _root, _knob, _mid, _main;
        Vector3 _knobTip, _midTip, _mainTip;
        HandsOnPart _pKnob, _pMid, _pMain, _pWindow, _pLight, _pHood, _pMeter;
        readonly Dictionary<string, float> _shown = new() { [L.PartKnob] = 0f, [L.PartMid] = 0f, [L.PartMain] = 0f };
        readonly Dictionary<string, float> _tick = new() { [L.PartKnob] = 0f, [L.PartMid] = 0f, [L.PartMain] = 0f };
        string _grab, _auto;
        bool _autoWindow;

        public override BenchLogic Logic => _l;
        public GasBenchLogic Rules => _l;
        bool Toggle => Options.Toggle;
        bool Gallery => Options != null && Options.Mode == BenchLogic.FreeMode;

        public override string DoneLine => Gallery ? "순서를 모두 해 봤다." : "가스를 잠그고 환기까지 해 봤다.";

        public override string Status
        {
            get
            {
                if (_l == null) return null;
                if (_l.IsCurrent(L.StepAir)) return _l.Window > 0.05 ? "창문: 조금 열림" : "창문: 닫힘";
                if (_l.Done) return null;
                int n = 0;
                foreach (var h in L.Handles) if (_l.IsShut(h)) n++;
                return $"잠근 곳: {n} / {L.Handles.Length}";
            }
        }

        // ------------------------------------------------------------------ build

        public override void Build(HandsOnStudio s, BenchOptions o)
        {
            _l = new L(o.Mode);
            var go = UtilityHandles.Load(s, Resource, RootAt, 0f);
            _root = go.transform;
            _knob = UtilityHandles.Need(_root, "RangeKnob");
            _mid = UtilityHandles.Need(_root, "MidValveHandle");
            _main = UtilityHandles.Need(_root, "MainValveHandle");
            UtilityHandles.HideTurntable(s);

            // the end of each handle: the knob's white mark, the far end of each lever (its renderers' middle, a little out)
            var mark = UtilityHandles.Need(_root, "RangeKnobMark");
            _knobTip = HandsOnStudio.LocalBounds(_knob, mark).center;
            if (_knobTip.sqrMagnitude < 1e-8f) _knobTip = new Vector3(0f, 0.012f, 0.026f);
            _midTip = LeverEnd(_mid);
            _mainTip = LeverEnd(_main);

            // the lit burner over the knob: its ports ring under the cap
            var caps = UtilityHandles.Need(_root, "RangeCaps");
            var cb = HandsOnStudio.LocalBounds(_root, caps);
            var knobRoot = _root.InverseTransformPoint(_knob.position);
            var burner = new Vector3(knobRoot.x, cb.min.y - 0.002f, cb.center.z);
            // the set's pieces are adopted as they are made (Part, SoftBox); adopting the root again would turn on the
            // shadows the sky, the glass and the flame were built without, and block the daylight through the window
            _set = GasBenchSet.Build(s.Studio, _root, burner);
            // the model's 퓨즈콕 sits on the same pipe just under the 중간밸브 with the same red lever: it is not part of
            // this bench, so its lever is hidden and the pipe shows one handle (its body stays: the hose joins there)
            var fuseLever = AiOn.UI.Studio.Polish.PropKit.Find(_root, "FuseCockHandle");
            if (fuseLever) fuseLever.gameObject.SetActive(false);

            AddParts(s);
            s.Frame(TableOf(new Vector3(-0.27f, 0.48f, 0.1f)), 2.3f, 0.25f, 3.4f, 16f, 10f);
            Show(0f);
            Parts();
        }

        static Vector3 LeverEnd(Transform handle)
        {
            var b = HandsOnStudio.LocalBounds(handle, handle);
            var c = b.center;
            c.z = 0f; // in the plane the lever turns in
            return c.sqrMagnitude > 1e-8f ? c * 1.4f : new Vector3(0f, 0.05f, 0f);
        }

        Vector3 TableOf(Vector3 rootPoint) => Studio.Table.InverseTransformPoint(_root.TransformPoint(rootPoint));

        void AddParts(HandsOnStudio s)
        {
            _pKnob = s.AddPart(L.PartKnob, "연소기 콕", _knob, UtilityHandles.Box(_knob, _knob, 0.03f), Vector3.forward, 2, 0.008f);
            _pMid = s.AddPart(L.PartMid, "중간밸브", _mid, UtilityHandles.Box(_mid, _mid, 0.022f), Vector3.forward, 2, 0.01f);
            _pMain = s.AddPart(L.PartMain, "메인밸브", _main, UtilityHandles.Box(_main, _main, 0.022f), Vector3.forward, 2, 0.01f);
            var meter = UtilityHandles.Need(_root, "Meter");
            _pMeter = s.AddPart("meter", "가스 계량기", meter, HandsOnStudio.LocalBounds(meter, meter), Vector3.forward, -1, 0f);
            _pMeter.Solid = true;
            _pWindow = s.AddPart(L.PartWindow, "창문", _set.Sash, UtilityHandles.Box(_set.Sash, _set.Sash), Vector3.forward, 1, 0.01f);
            _pLight = s.AddPart(L.PartLight, "전등 스위치", _set.LightPlate, UtilityHandles.Box(_set.LightPlate, _set.LightPlate, 0.03f), Vector3.forward, 2, 0.01f);
            _pHood = s.AddPart(L.PartHood, "환풍기 스위치", _set.HoodButton, new Bounds(new Vector3(0.02f, 0f, 0.003f), new Vector3(0.07f, 0.03f, 0.012f)), Vector3.forward, 2, 0.01f);
        }

        HandsOnPart PartOf(string id) => id switch
        {
            L.PartKnob => _pKnob, L.PartMid => _pMid, L.PartMain => _pMain,
            L.PartWindow => _pWindow, L.PartLight => _pLight, L.PartHood => _pHood,
            _ => null,
        };

        // ------------------------------------------------------------------ the handles: where they turn, which way is shut

        Transform HandleOf(string id) => id == L.PartKnob ? _knob : id == L.PartMid ? _mid : id == L.PartMain ? _main : null;
        Vector3 TipOf(string id) => id == L.PartKnob ? _knobTip : id == L.PartMid ? _midTip : _mainTip;
        /// <summary>The knob shuts turning toward 0 from its lit angle (positive); the levers shut turning to -90 (negative).</summary>
        static float ShutSign(string id) => id == L.PartKnob ? 1f : -1f;

        bool HandleFrame(string id, out Vector3 pivot, out Vector3 axis, out Vector3 tip)
        {
            var h = HandleOf(id);
            pivot = axis = tip = default;
            if (!h) return false;
            pivot = h.position;
            axis = h.parent ? h.parent.TransformDirection(Vector3.forward) : Vector3.forward;
            tip = h.TransformVector(TipOf(id));
            return true;
        }

        static bool IsHandle(string id) => id == L.PartKnob || id == L.PartMid || id == L.PartMain;
        static bool IsSwitch(string id) => id == L.PartLight || id == L.PartHood;

        // ------------------------------------------------------------------ what can be handled, and how

        bool ValveStep => _l.Current != null && L.StepOf(_l.Current.Id) != null;

        public override bool Operable(string id)
        {
            if (_l.Done) return false;
            if (IsHandle(id)) return ValveStep && !_l.IsShut(id);
            if (id == L.PartWindow || IsSwitch(id)) return _l.IsCurrent(L.StepAir);
            return false;
        }

        public override bool Grabs(string id) => !Toggle && Operable(id) && (IsHandle(id) || id == L.PartWindow);

        public override string HoverHint(string id)
        {
            if (!Operable(id)) return null;
            if (IsHandle(id)) return Toggle ? "눌러서 잠그기" : "끝을 잡고 돌리기";
            if (id == L.PartWindow) return Toggle ? "눌러서 열기" : "옆으로 끌어서 열기";
            return "누르기";
        }

        public override bool DragAxis(string id, out Vector3 from, out Vector3 to)
        {
            from = to = default;
            if (IsHandle(id))
            {
                if (!HandleFrame(id, out var pivot, out var axis, out var tip)) return false;
                UtilityHandles.Guide(pivot, axis, tip, ShutSign(id), 0.06f, out from, out to);
                return true;
            }
            if (id == L.PartWindow && _set.Sash)
            {
                var parent = _set.Sash.parent;
                from = parent.TransformPoint(GasBenchSet.SashClosed);
                to = parent.TransformPoint(GasBenchSet.SashClosed + Vector3.right * GasBenchSet.SashTravel);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ pointer

        public override void OnGrab(string id) { _grab = id; _auto = null; _autoWindow = false; }

        public override void OnDrag(string id, Vector2 screenDelta, float along)
        {
            if (IsHandle(id))
            {
                if (!HandleFrame(id, out var pivot, out var axis, out var tip)) return;
                float deg = UtilityHandles.Degrees(Studio, pivot, axis, tip, screenDelta, DragGain);
                _l.Turn(id, deg * ShutSign(id) / 90.0);
            }
            else if (id == L.PartWindow) _l.SlideWindow(along);
        }

        public override void OnRelease(string id)
        {
            if (_grab == id) _grab = null;
            if (IsHandle(id)) _l.Release(id);
        }

        public override void OnClick(string id)
        {
            if (!Operable(id)) return;
            if (IsSwitch(id)) { Press(id); return; }
            if (id == L.PartWindow) { if (Toggle) _autoWindow = true; return; }
            if (!IsHandle(id)) return;
            if (Toggle) { StartAuto(id); return; }
            // a tap only shows the handle is firm: it wants turning by its end (or E)
            if (_l.IsCurrent(L.StepOf(id))) { _shown[id] += 0.04f; UtilityHandles.Play(this, TactileAudio.Press, 0.35f, 0.85f); }
            else Budge(id);
        }

        /// <summary>A handle out of order: the rules hear a budge and let go at once, so the picture shows the budge itself
        /// (the shown angle nudged by Wiggle, easing back) instead of a handle that never moves.</summary>
        void Budge(string id)
        {
            _l.Turn(id, L.Wiggle);
            _l.Release(id);
            _shown[id] = Mathf.Max(_shown[id], (float)L.Wiggle);
        }

        void Press(string id)
        {
            if (_l.TouchSwitch(id))
            {
                if (id == L.PartLight) _rockerT = 1f; else _hoodT = 1f;
            }
        }

        void StartAuto(string id)
        {
            if (!IsHandle(id) || _l.IsShut(id)) return;
            if (!_l.IsCurrent(L.StepOf(id))) { Budge(id); return; }
            _auto = id;
        }

        // ------------------------------------------------------------------ keys and the no-drag path

        static readonly BenchAction[] None = new BenchAction[0];
        static readonly BenchAction[] KnobActs = { new(ActTurn, "연소기 콕 잠그기", BenchAction.KeyE) };
        static readonly BenchAction[] MidActs = { new(ActTurn, "중간밸브 잠그기", BenchAction.KeyE) };
        static readonly BenchAction[] MainActs = { new(ActTurn, "메인밸브 잠그기", BenchAction.KeyE) };
        // the beat: the same three choices the pointer has, in a neutral order and none on E (Enter): no key or button
        // place gives the answer away and pressing on with Enter never makes a choice by accident
        static readonly BenchAction[] AirActs = { new(ActLight, "전등 스위치 누르기", BenchAction.KeyR), new(ActWindow, "창문 열기", BenchAction.KeyF), new(ActHood, "환풍기 켜기", BenchAction.KeySpace) };

        public override IReadOnlyList<BenchAction> Actions()
        {
            switch (_l.Current?.Id)
            {
                case L.StepKnob: return KnobActs;
                case L.StepMid: return MidActs;
                case L.StepMain: return MainActs;
                case L.StepAir: return AirActs;
                default: return None;
            }
        }

        public override void OnAction(string id, bool down)
        {
            if (!down) return;
            switch (id)
            {
                case ActTurn: if (_l.Current != null) StartAuto(_l.Current.Id); break;
                case ActWindow: if (_l.IsCurrent(L.StepAir)) _autoWindow = true; break;
                case ActLight: if (_l.IsCurrent(L.StepAir)) Press(L.PartLight); break;
                case ActHood: if (_l.IsCurrent(L.StepAir)) Press(L.PartHood); break;
            }
        }
    }
}
