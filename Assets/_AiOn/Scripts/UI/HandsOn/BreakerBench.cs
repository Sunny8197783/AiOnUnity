// 손으로 익히기, the distribution board bench ("breaker"): the Unity half. The rules are BreakerBenchLogic (pure); the
// board is the Breaker model (Resources/HandsOn/Breaker.glb, parts by node name) on a piece of hallway wall built by
// BreakerBenchSet. This class turns the screen's pointer and keys into calls on the rules and shows what they say: the
// cover swinging on its hinge, the earth-leakage lever dropping with a click when its test button is pressed (and the
// wall lamp going out), the lever pushed back up, water coming in, the towel, the main lever going down.
//
// Every step has three ways in: the pointer (drag the cover round its hinge, drag a lever by its end, click the test
// button, the towel, a breaker), the keys (E, F; in the search E steps through the six breakers and F picks one, so
// the keyboard has the same choice; in the flood beat R and F, none on E, so Enter never touches the board by accident) and, for the mobility, wheelchair and guardian profiles, plain clicks with
// nothing dragged (BenchOptions.Toggle). Each sound doubles something seen; none for the deaf profile.
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using UnityEngine;
using L = AiOn.Game.HandsOn.BreakerBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed partial class BreakerBench : Bench
    {
        public const string Title = "분전반", Blurb = "누전차단기 시험 버튼을 눌러 보고, 물이 찰 때 차단기를 내려 본다.";
        public const string Resource = "HandsOn/Breaker";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandsOnCatalog.Register(L.BenchId, Title, Blurb, () => new BreakerBench(), 40);

        /// <summary>The key or click: the cover's swing per second (share), a lever's travel per second (degrees).</summary>
        public const float CoverRate = 1.6f, LeverRate = 150f;
        /// <summary>A drag on the cover or a lever turns it a little more than its end's own path.</summary>
        public const float DragGain = 1.15f;

        const string ActCover = "cover", ActNext = "next", ActPick = "pick", ActTest = "test", ActReset = "reset", ActDry = "dry", ActMain = "main";

        L _l;
        BreakerBenchSet _set;
        Transform _root, _cover, _mainLever, _rcdLever, _test;
        Transform[] _levers;
        Vector3 _latch, _mainTip, _rcdTip, _testRest;
        HandsOnPart _pCover, _pTest, _pTowel;
        readonly HandsOnPart[] _pBreakers = new HandsOnPart[6];
        string _grab, _autoLever;
        bool _autoCover, _blocked;
        int _sel = -1;

        public override BenchLogic Logic => _l;
        public BreakerBenchLogic Rules => _l;
        bool Toggle => Options.Toggle;

        public override string DoneLine => "시험 버튼과 차단기를 직접 다뤄 봤다.";

        public override string Status
        {
            get
            {
                if (_l == null) return null;
                if (_l.IsCurrent(L.StepFind)) return _sel >= 0 ? "보고 있는 차단기: " + L.NameOf(L.Breakers[_sel]) : null;
                if (_l.Flooding && !_l.Done) return _l.HandsWet ? "손: 젖어 있음" : "손: 물기 없음";
                return _l.Power ? "전기: 들어옴" : "전기: 끊김";
            }
        }

        /// <summary>Amber while the hands are wet: touching the board now would be the slip.</summary>
        public override bool StatusWarn => _l != null && _l.HandsWet;

        // ------------------------------------------------------------------ build

        public override void Build(HandsOnStudio s, BenchOptions o)
        {
            _l = new L(o.Mode);
            var go = UtilityHandles.Load(s, Resource, BreakerBenchSet.BoardAt, 0f);
            _root = go.transform;
            _cover = UtilityHandles.Need(_root, "Cover");
            _mainLever = UtilityHandles.Need(_root, "MainLever");
            _rcdLever = UtilityHandles.Need(_root, "RcdLever");
            _test = UtilityHandles.Need(_root, "TestButton");
            _testRest = _test.localPosition;
            _levers = new[]
            {
                _mainLever, _rcdLever,
                UtilityHandles.Need(_root, "Branch1"), UtilityHandles.Need(_root, "Branch2"),
                UtilityHandles.Need(_root, "Branch3"), UtilityHandles.Need(_root, "Branch4"),
            };
            UtilityHandles.HideTurntable(s);
            _set = BreakerBenchSet.Build(s.Studio, s.Table);

            var latch = PropKit_Find(_cover, "CoverLatch");
            _latch = latch ? HandsOnStudio.LocalBounds(_cover, latch).center : new Vector3(-0.29f, 0f, 0.005f);
            if (Mathf.Abs(_latch.x) < 0.05f) _latch = new Vector3(-0.29f, 0f, 0.005f); // the free edge, across from the hinge
            _mainTip = LeverEnd(_mainLever);
            _rcdTip = LeverEnd(_rcdLever);

            AddParts(s);
            s.Frame(new Vector3(0f, 0.7f, 0.05f), 1.05f, 0.2f, 2.4f, 22f, 6f);
            Show(0f);
            Parts();
        }

        static Transform PropKit_Find(Transform root, string name) => AiOn.UI.Studio.Polish.PropKit.Find(root, name);

        static Vector3 LeverEnd(Transform lever)
        {
            var c = HandsOnStudio.LocalBounds(lever, lever).center;
            c.x = 0f; // in the plane the lever flips in
            return c.sqrMagnitude > 1e-8f ? c * 1.5f : new Vector3(0f, 0.012f, 0.004f);
        }

        void AddParts(HandsOnStudio s)
        {
            _pCover = s.AddPart(L.PartCover, "덮개", _cover, UtilityHandles.Box(_cover, _cover), Vector3.forward, 1, 0.004f);
            string[] bodies = { "MainBreaker", "RcdBreaker", "BranchBreaker1", "BranchBreaker2", "BranchBreaker3", "BranchBreaker4" };
            for (int i = 0; i < bodies.Length; i++)
            {
                var b = UtilityHandles.Need(_root, bodies[i]);
                _pBreakers[i] = s.AddPart(L.Breakers[i], L.NameOf(L.Breakers[i]), b, UtilityHandles.Box(b, b), Vector3.forward, 1, 0.003f);
            }
            _pTest = s.AddPart(L.PartTest, "시험 버튼", _test, UtilityHandles.Box(_test, _test, 0.012f), Vector3.forward, 3, 0.006f);
            _pTowel = s.AddPart(L.PartTowel, "수건", _set.Towel, UtilityHandles.Box(_set.Towel, _set.Towel), Vector3.forward, 1, 0.01f);
        }

        HandsOnPart PartOf(string id)
        {
            if (id == L.PartCover) return _pCover;
            if (id == L.PartTest) return _pTest;
            if (id == L.PartTowel) return _pTowel;
            int i = System.Array.IndexOf(L.Breakers, id);
            return i >= 0 ? _pBreakers[i] : null;
        }

        // ------------------------------------------------------------------ the cover and the levers: how they turn

        bool TurnFrame(string id, out Vector3 pivot, out Vector3 axis, out Vector3 tip, out float scale)
        {
            pivot = axis = tip = default;
            scale = 1f;
            Transform t;
            Vector3 local, axisLocal;
            switch (id)
            {
                case L.PartCover: t = _cover; local = _latch; axisLocal = Vector3.up; scale = 1f / (float)L.CoverSwing; break;
                case L.PartMain: t = _mainLever; local = _mainTip; axisLocal = Vector3.right; break;
                case L.PartRcd: t = _rcdLever; local = _rcdTip; axisLocal = Vector3.right; break;
                default: return false;
            }
            if (!t) return false;
            pivot = t.position;
            axis = t.parent ? t.parent.TransformDirection(axisLocal) : axisLocal;
            tip = t.TransformVector(local);
            return true;
        }

        /// <summary>The way each one goes now: the cover opens (+), the main goes down (+), the earth-leakage lever goes up (-).</summary>
        static float WantSign(string id) => id == L.PartRcd ? -1f : 1f;

        // ------------------------------------------------------------------ what can be handled, and how

        public override bool Operable(string id)
        {
            var l = _l;
            if (l.Done) return false;
            switch (id)
            {
                case L.PartCover: return l.IsCurrent(L.StepCover);
                case L.PartTest: return l.IsCurrent(L.StepFind) || l.IsCurrent(L.StepTest);
                case L.PartTowel: return l.IsCurrent(L.StepDry);
                case L.PartRcd: return l.IsCurrent(L.StepFind) || l.IsCurrent(L.StepReset);
                case L.PartMain: return l.IsCurrent(L.StepFind) || l.IsCurrent(L.StepDry) || l.IsCurrent(L.StepMain);
                default: return System.Array.IndexOf(L.Breakers, id) >= 0 && l.IsCurrent(L.StepFind);
            }
        }

        public override bool Grabs(string id)
        {
            if (Toggle || !Operable(id)) return false;
            return (id == L.PartCover) || (id == L.PartRcd && _l.IsCurrent(L.StepReset)) || (id == L.PartMain && (_l.IsCurrent(L.StepMain) || _l.IsCurrent(L.StepDry)));
        }

        public override string HoverHint(string id)
        {
            if (!Operable(id)) return null;
            if (_l.IsCurrent(L.StepFind)) return id == L.PartTest ? "눌러 보기" : "눌러서 고르기";
            switch (id)
            {
                case L.PartCover: return Toggle ? "눌러서 열기" : "끌어서 열기";
                case L.PartTest: return "눌러 보기";
                case L.PartTowel: return "눌러서 손 닦기";
                case L.PartRcd: return Toggle ? "눌러서 올리기" : "위로 끌어 올리기";
                case L.PartMain: return Toggle ? "눌러서 내리기" : "아래로 끌어 내리기";
                default: return null;
            }
        }

        public override bool DragAxis(string id, out Vector3 from, out Vector3 to)
        {
            from = to = default;
            if (!Grabs(id) || !TurnFrame(id, out var pivot, out var axis, out var tip, out _)) return false;
            UtilityHandles.Guide(pivot, axis, tip, WantSign(id), id == L.PartCover ? 0.12f : 0.03f, out from, out to);
            return true;
        }

        // ------------------------------------------------------------------ pointer

        public override void OnGrab(string id)
        {
            _grab = id; _autoLever = null; _autoCover = false;
            // the hand goes to the main lever: with wet hands that is the slip, and it comes away
            _blocked = id == L.PartMain && !_l.TouchMain();
        }

        public override void OnDrag(string id, Vector2 screenDelta, float along)
        {
            if (_blocked || !TurnFrame(id, out var pivot, out var axis, out var tip, out float scale)) return;
            float deg = UtilityHandles.Degrees(Studio, pivot, axis, tip, screenDelta, DragGain);
            if (id == L.PartCover) _l.SwingCover(deg * scale);
            else _l.MoveLever(id, deg);
        }

        public override void OnRelease(string id)
        {
            if (_grab == id) _grab = null;
            _blocked = false;
            _l.Release(id);
        }

        public override void OnClick(string id)
        {
            if (!Operable(id)) return;
            var l = _l;
            if (l.IsCurrent(L.StepFind))
            {
                int i = System.Array.IndexOf(L.Breakers, id);
                if (i >= 0) _sel = i;
                // the test button finds the breaker and trips it in the same press (it never sits still under a press)
                if (id == L.PartTest) { if (l.PressTest()) _pressT = 1f; }
                else l.Pick(id);
                return;
            }
            switch (id)
            {
                case L.PartTest: if (l.PressTest()) _pressT = 1f; break;
                case L.PartTowel: if (l.Dry()) _set.Used(); break;
                case L.PartCover: if (Toggle) _autoCover = true; break;
                case L.PartRcd: if (Toggle) _autoLever = L.PartRcd; else Nudge(id); break;
                case L.PartMain:
                    // a tap on a grabbed part already touched it in OnGrab; the no-drag path touches it here
                    if (Toggle) { if (l.TouchMain()) _autoLever = L.PartMain; }
                    else Nudge(id);
                    break;
            }
        }

        /// <summary>A tap on a lever shows it is firm: it wants a push by its end (or the key).</summary>
        void Nudge(string id)
        {
            if (id == L.PartMain && _l.HandsWet) return;
            if (id == L.PartMain) _mainShown += 4f; else _rcdShown -= 3f;
            UtilityHandles.Play(this, TactileAudio.Press, 0.3f, 0.9f);
        }

        // ------------------------------------------------------------------ keys and the no-drag path

        static readonly BenchAction[] None = new BenchAction[0];
        static readonly BenchAction[] CoverActs = { new(ActCover, "덮개 열기", BenchAction.KeyE) };
        static readonly BenchAction[] FindActs = { new(ActNext, "다음 차단기 보기", BenchAction.KeyE), new(ActPick, "이 차단기 고르기", BenchAction.KeyF) };
        static readonly BenchAction[] TestActs = { new(ActTest, "시험 버튼 누르기", BenchAction.KeyE) };
        static readonly BenchAction[] ResetActs = { new(ActReset, "스위치 올리기", BenchAction.KeyE) };
        // the flood beat: the same two choices the pointer has, none on E (Enter), so pressing on never makes the slip
        // by accident and the first button never gives the answer away
        static readonly BenchAction[] DryActs = { new(ActMain, "주차단기 내리기", BenchAction.KeyR), new(ActDry, "수건으로 손 닦기", BenchAction.KeyF) };
        static readonly BenchAction[] MainActs = { new(ActMain, "주차단기 내리기", BenchAction.KeyE) };

        public override IReadOnlyList<BenchAction> Actions()
        {
            switch (_l.Current?.Id)
            {
                case L.StepCover: return CoverActs;
                case L.StepFind: return FindActs;
                case L.StepTest: return TestActs;
                case L.StepReset: return ResetActs;
                case L.StepDry: return DryActs;
                case L.StepMain: return MainActs;
                default: return None;
            }
        }

        /// <summary>The search by key: the next breaker is looked at (the camera goes to it, it flashes, the status names it).</summary>
        void LookAtNext()
        {
            _sel = (_sel + 1) % L.Breakers.Length;
            Studio.FocusOn(_pBreakers[_sel], 0.34f);
            Studio.Flash(_pBreakers[_sel], HandsOnStudio.GlowTeal);
            UtilityHandles.Play(this, TactileAudio.Detent, 0.4f, 1f + 0.05f * _sel);
        }

        public override void OnAction(string id, bool down)
        {
            if (!down) return;
            var l = _l;
            switch (id)
            {
                case ActCover: if (l.IsCurrent(L.StepCover)) _autoCover = true; break;
                case ActNext: if (l.IsCurrent(L.StepFind)) LookAtNext(); break;
                case ActPick:
                    if (!l.IsCurrent(L.StepFind)) break;
                    // nothing looked at yet: the first press looks at the first breaker (the status says which), never silence
                    if (_sel < 0) LookAtNext();
                    else l.Pick(L.Breakers[_sel]);
                    break;
                case ActTest: if (l.PressTest()) _pressT = 1f; break;
                case ActReset: if (l.IsCurrent(L.StepReset)) _autoLever = L.PartRcd; break;
                case ActDry: if (l.Dry()) _set.Used(); break;
                case ActMain: if (l.TouchMain()) _autoLever = L.PartMain; break;
            }
        }
    }
}
