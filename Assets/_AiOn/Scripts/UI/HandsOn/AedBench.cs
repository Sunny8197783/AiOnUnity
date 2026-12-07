// 손으로 익히기, the AED gallery bench ("aed", the free-look gallery): the Unity half. The same unit and the same pads as
// the CPR minigame (AedRig on the Blender Aed.glb and AedPad.glb), on the turntable beside a training chest panel with a
// partner's hand on it. The player turns it round to find the labelled parts, then presses the power button, wipes the
// damp chest, drags the pads onto their ghost outlines, plugs in the separate connector, calls everyone clear and presses
// the flashing shock button once the hand is off. The rules are AedBenchLogic (pure).
//
// Three ways in for every step: the pointer (click the buttons; drag the pads, the connector and the cloth), the keys (E
// or Enter: the step's action, F: the clear call) and, for the mobility, wheelchair and guardian profiles, clicks only
// (a pad clicked places itself). Sounds double what is seen and are off for the deaf profile; reduce motion stills the
// ring and the camera.
using System.Collections;
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using AiOn.UI.Studio;
using AiOn.UI.Studio.Polish;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using L = AiOn.Game.HandsOn.AedBenchLogic;

namespace AiOn.UI.HandsOn
{
    public sealed class AedBench : Bench
    {
        public const string Title = "자동심장충격기(AED)", Blurb = "전원, 패드, 커넥터, 충격 버튼을 실제 기기처럼 다뤄 본다.";
        public const string PartChest = "chest";
        /// <summary>The status while the partner's hand is on the chest panel.</summary>
        public const string PartnerTouching = "짝의 손이 가슴에 닿아 있다";
        const string ActNext = "next", ActClear = "clear";
        /// <summary>A part counts as found after facing the camera this long (seconds).</summary>
        public const float Dwell = 0.35f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => HandsOnCatalog.Register(L.BenchId, Title, Blurb, () => new AedBench(), 30);

        // the set (table space, metres): the manikin's chest along x (feet toward +x, its left side toward the camera at
        // +z), the unit beyond its head; the chest frame is AedZones' (across toward its left = +z, down = +x)
        static readonly Vector3 Notch = new(-0.05f, 0.38f, 0f), UnitAt = new(-0.56f, 0f, -0.02f), Centre = new(-0.12f, 0.2f, 0f);
        const float Radius = (float)AedZones.TorsoRadius / 100f;

        L _l;
        AedRig _rig;
        Transform _unit, _hand, _lid;
        Material _led, _shockMat;
        HandsOnPart _pPower, _pShock, _pPlug, _pPad1, _pPad2, _pChest, _pLed, _pPack, _pSocket, _pHandle, _pHand;
        string _grab;
        // the partner's hand starts away and hidden (1 = lifted off): it comes in only when the logic puts it on the chest
        float _handOff = 1f, _t, _dwellPower, _dwellShock, _lidAngle, _lidSign = -1f;
        RawImage _shown;
        Vector2 _lastVp;
        float _dragged; // screen pixels the held part has been carried (a tap is not a drop)

        public override BenchLogic Logic => _l;
        public AedBenchLogic Rules => _l;
        public override string FinishLabel => "마치기";
        public override string DoneLine => "순서를 모두 해 봤다. 실제로는 구급대가 올 때까지 이어 간다.";
        public override string Status =>
            _l == null ? null : _l.HelperHands ? PartnerTouching : _l.Analyzing ? $"분석 중 · 손을 떼고 기다린다 ({Mathf.CeilToInt((float)_l.AnalyzeLeft)})" : null;
        public override bool StatusWarn => _l != null && _l.ShockReady && _l.HelperHands;

        bool Toggle => Options.Toggle;

        // ------------------------------------------------------------------ build

        public override void Build(HandsOnStudio s, BenchOptions o)
        {
            _l = new L(o.Mode);
            BuildChest(s);
            _unit = BuildUnit(s);
            var chest = new AedChest { Notch = Notch, Across = Vector3.forward, Down = Vector3.right, Up = Vector3.up, Radius = Radius };
            _rig = AedRig.Build(s.Studio, s.Table, _unit, chest, null, null, separate: true, damp: true, o.ReduceMotion);
            BuildHand(s);
            s.Frame(Centre, 1.35f, 0.35f, 2.6f, -24f, 30f);
            AddParts(s);
        }

        void BuildChest(HandsOnStudio s)
        {
            var st = s.Studio;
            var skin = st.Lit(new Color(0.84f, 0.67f, 0.56f), 0.38f);
            // the chest: a cylinder of the AedZones radius along x, its top line through the notch, resting on the table
            var torso = st.Part(PrimitiveType.Cylinder, "Chest", s.Table, new Vector3(Notch.x + 0.22f, Notch.y - Radius, 0f), new Vector3(0, 0, 90), new Vector3(Radius * 2f, 0.25f, Radius * 2f), skin);
            torso.name = "Chest";
            st.Part(PrimitiveType.Sphere, "Head", s.Table, new Vector3(Notch.x - 0.16f, 0.11f, 0f), Vector3.zero, new Vector3(0.17f, 0.16f, 0.19f), skin);
            st.Part(PrimitiveType.Cylinder, "Neck", s.Table, new Vector3(Notch.x - 0.06f, 0.14f, 0f), new Vector3(0, 0, 90), new Vector3(0.1f, 0.05f, 0.1f), skin);
            // the printed marks of a training chest: the collarbones and the breastbone, faint
            var ink = st.Lit(new Color(0.62f, 0.45f, 0.38f), 0.3f);
            st.Part(PrimitiveType.Cube, "Sternum", s.Table, new Vector3(Notch.x + 0.1f, Notch.y + 0.0006f, 0f), Vector3.zero, new Vector3(0.17f, 0.001f, 0.012f), ink, false);
            for (int k = -1; k <= 1; k += 2)
            {
                var a = new Vector3(Notch.x + 0.01f, 0, k * 0.012f);
                float ang = Mathf.Asin(0.12f / Radius) * Mathf.Rad2Deg;
                var bone = st.Part(PrimitiveType.Cube, "Collarbone", s.Table, Vector3.zero, Vector3.zero, new Vector3(0.012f, 0.001f, 0.12f), ink, false);
                // along the curve: tilted down toward the shoulder
                var mid = new Vector3(a.x, Notch.y - Radius + Radius * Mathf.Cos(ang * 0.5f * Mathf.Deg2Rad), k * Radius * Mathf.Sin(ang * 0.5f * Mathf.Deg2Rad));
                bone.transform.localPosition = mid;
                bone.transform.localRotation = Quaternion.Euler(-k * ang * 0.5f, 0, 0);
            }
        }

        /// <summary>The unit (the Blender model dressed like the CPR scene's, lid open; or a box stand-in with the same part names).</summary>
        Transform BuildUnit(HandsOnStudio s)
        {
            var st = s.Studio;
            _led = st.Glow(new Color(0.25f, 1f, 0.45f), 0f);
            _shockMat = st.Lit(new Color(0.95f, 0.38f, 0.06f), 0.55f);
            _shockMat.EnableKeyword("_EMISSION");
            _shockMat.SetColor("_EmissionColor", Color.black);
            var shell = st.Lit(new Color(0.05f, 0.4f, 0.23f), 0.5f, 0, StudioTextures.Plaster, new Vector2(1.5f, 1.5f), StudioTextures.PlasterNormal, 0.12f);
            var rubber = st.Lit(new Color(0.035f, 0.04f, 0.042f), 0.22f, 0, StudioTextures.Fabric, new Vector2(2, 2), StudioTextures.FabricNormal, 0.5f);
            var face = st.Lit(new Color(0.8f, 0.81f, 0.8f), 0.45f);
            var dark = st.Lit(new Color(0.03f, 0.03f, 0.035f), 0.5f);
            var dress = new Dictionary<string, Material>
            {
                ["Body"] = shell, ["Lid"] = shell, ["Bumper"] = rubber, ["Handle"] = rubber, ["Plug"] = rubber,
                ["Panel"] = face, ["LidLabel"] = face, ["LidInner"] = face,
                ["PowerButton"] = st.Lit(new Color(0.1f, 0.6f, 0.22f), 0.55f), ["ShockButton"] = _shockMat,
                ["PowerRing"] = dark, ["ShockRing"] = dark, ["Socket"] = dark, ["Seam"] = dark, ["Grille"] = st.Lit(new Color(0.05f, 0.055f, 0.06f), 0.3f),
                ["StatusLed"] = _led, ["PadPack"] = st.Lit(new Color(0.7f, 0.72f, 0.75f), 0.62f, 0.7f),
            };
            var prefab = PropKit.Load(PropKit.Aed);
            var go = prefab ? PropKit.Place(st, prefab, null, s.Table, UnitAt, Quaternion.Euler(0, 15, 0), Vector3.one, dress, dark) : null;
            if (go)
            {
                go.name = "Aed";
                _lid = PropKit.Find(go.transform, "Lid");
                if (_lid)
                {
                    var mf = _lid.GetComponent<MeshFilter>();
                    _lidSign = CprStudio.OpenSign(mf && mf.sharedMesh ? mf.sharedMesh.bounds.center : new Vector3(0, 0, 0.08f));
                    // posed open at once: the gallery's pictures never run Tick, so a lid left to Unit() would show shut there
                    _lidAngle = CprStudio.LidOpen;
                    _lid.localRotation = Quaternion.AngleAxis(_lidSign * _lidAngle, Vector3.right);
                }
                Decal(st, PropKit.Find(go.transform, "ShockButton"), Pictograms.Bolt, 0.017f);
                Decal(st, PropKit.Find(go.transform, "PowerButton"), Pictograms.Power, 0.013f);
                return go.transform;
            }
            var g = st.Empty("Aed", s.Table, UnitAt, new Vector3(0, 15, 0));
            st.Part(PrimitiveType.Cube, "Case", g.transform, new Vector3(0, 0.045f, 0), Vector3.zero, new Vector3(0.28f, 0.09f, 0.24f), shell);
            st.Part(PrimitiveType.Cube, "Panel", g.transform, new Vector3(0, 0.091f, 0.01f), Vector3.zero, new Vector3(0.24f, 0.004f, 0.17f), face);
            st.Part(PrimitiveType.Cylinder, "ShockButton", g.transform, new Vector3(0.06f, 0.095f, 0.05f), Vector3.zero, new Vector3(0.04f, 0.004f, 0.04f), _shockMat);
            st.Part(PrimitiveType.Cylinder, "PowerButton", g.transform, new Vector3(-0.07f, 0.095f, 0.05f), Vector3.zero, new Vector3(0.028f, 0.004f, 0.028f), dress["PowerButton"]);
            return g.transform;
        }

        static void Decal(MiniStudio st, Transform button, Texture2D tex, float size)
        {
            if (!button) return;
            var b = HandsOnStudio.LocalBounds(button, button);
            var top = button.TransformPoint(new Vector3(b.center.x, b.max.y + 0.0003f, b.center.z));
            var m = MiniStudio.Cutout(st.Lit(Color.white, 0.5f, 0, tex), 0.4f);
            var q = st.Part(PrimitiveType.Quad, "Icon", button, Vector3.zero, Vector3.zero, Vector3.one * size, m, false);
            q.transform.position = top;
            q.transform.rotation = (button.parent ? button.parent.rotation : Quaternion.identity) * Quaternion.Euler(90, 180, 0);
        }

        /// <summary>The training partner's hand on the chest (a sleeve and a palm, from the far side).</summary>
        void BuildHand(HandsOnStudio s)
        {
            var st = s.Studio;
            _hand = st.Empty("PartnerHand", s.Table, Vector3.zero, Vector3.zero).transform;
            var sleeve = st.Lit(new Color(0.2f, 0.36f, 0.72f), 0.3f, 0, StudioTextures.Fabric, Vector2.one, StudioTextures.FabricNormal, 0.6f);
            var palm = st.Lit(new Color(0.86f, 0.7f, 0.58f), 0.35f);
            st.SoftBox("Palm", _hand, new Vector3(0, 0.014f, 0), Vector3.zero, new Vector3(0.085f, 0.028f, 0.1f), 0.012f, palm);
            var arm = st.Part(PrimitiveType.Capsule, "Sleeve", _hand, new Vector3(0, 0.09f, -0.17f), new Vector3(-62f, 0, 0), new Vector3(0.075f, 0.16f, 0.075f), sleeve);
            arm.name = "Sleeve";
            _hand.gameObject.SetActive(false);
        }

        void AddParts(HandsOnStudio s)
        {
            if (_rig == null) return;
            _pPower = s.AddPart(AedDrill.Power, "전원 버튼", _rig.PowerT, HandsOnStudio.LocalBounds(_rig.PowerT, _rig.PowerT), Vector3.up, 3, 0.01f);
            _pShock = s.AddPart(AedText.Shock, "충격 버튼", _rig.ShockT, HandsOnStudio.LocalBounds(_rig.ShockT, _rig.ShockT), Vector3.up, 3, 0.01f);
            if (_rig.PlugT) _pPlug = s.AddPart(AedDrill.Connect, "패드 커넥터", _rig.PlugT, HandsOnStudio.LocalBounds(_rig.PlugT, _rig.PlugT), default, 3, 0.014f);
            for (int i = 1; i <= 2; i++)
            {
                var p = s.AddPart(i == 1 ? AedDrill.PadOne : AedDrill.PadTwo, AedText.Label(i == 1 ? AedDrill.PadOne : AedDrill.PadTwo), _rig.PadT(i), new Bounds(new Vector3(0, 0.002f, 0), new Vector3(0.13f, 0.012f, 0.09f)), Vector3.up, 4, 0.006f);
                if (i == 1) _pPad1 = p; else _pPad2 = p;
            }
            var chestT = s.Table.Find("Chest");
            if (chestT) _pChest = s.AddPart(PartChest, "훈련용 가슴", chestT, new Bounds(Vector3.zero, new Vector3(1f, 2f, 1f)), default, 0, 0f);
            HandsOnPart Label(string id, string label, string node)
            {
                var t = PropKit.Find(_unit, node);
                return t ? s.AddPart(id, label, t, HandsOnStudio.LocalBounds(t, t), default, -1, 0f) : null;
            }
            _pLed = Label("led", "상태 표시등", "StatusLed");
            _pPack = Label("pack", "패드 보관함", "PadPack");
            _pSocket = Label("socket", "커넥터 자리", "Socket");
            _pHandle = Label("handle", "손잡이", "Handle");
            if (_hand) _pHand = s.AddPart("hand", "짝의 손", _hand, new Bounds(new Vector3(0, 0.014f, 0), new Vector3(0.085f, 0.03f, 0.1f)), default, -1, 0f);
            Parts();
        }

        static void Mark(HandsOnPart p, bool labelled, bool lit, bool attention)
        {
            if (p == null) return;
            p.Labelled = labelled; p.Lit = lit; p.Attention = attention;
        }

        /// <summary>Which names are on screen, which are ticked, which one the step points at (every frame, like the other benches).</summary>
        void Parts()
        {
            if (_l == null) return;
            var d = _l.Drill;
            bool look = _l.IsCurrent(L.StepLook), pads = _l.IsCurrent(L.StepPad1) || _l.IsCurrent(L.StepPad2);
            bool connect = _l.IsCurrent(L.StepConnect), wipe = _l.IsCurrent(L.StepWipe);
            bool end = _l.IsCurrent(L.StepClear) || _l.IsCurrent(L.StepShock);
            string step = StepControl();
            Mark(_pPower, look || _l.IsCurrent(L.StepPower), look ? _l.HasSeen(L.PartPower) : d.Powered, step == AedDrill.Power);
            Mark(_pShock, look || _l.IsCurrent(L.StepShock), look ? _l.HasSeen(L.PartShock) : _l.IsDone(L.StepShock), step == AedText.Shock);
            Mark(_pPad1, pads, d.Pad1, step == AedDrill.PadOne);
            Mark(_pPad2, pads, d.Pad2, step == AedDrill.PadTwo);
            Mark(_pChest, wipe, false, wipe);
            Mark(_pPlug, connect, d.Plugged, connect);
            Mark(_pSocket, look || connect, d.Plugged, false);
            Mark(_pLed, look || end, false, false);
            Mark(_pPack, look, false, false);
            Mark(_pHandle, look, false, false);
            // the partner's hand is a part only while it is there: a hidden hand has no callout and cannot be picked
            if (_pHand != null)
            {
                _pHand.Enabled = _hand && _hand.gameObject.activeSelf;
                Mark(_pHand, _l.HelperHands, false, _l.HelperHands && end);
            }
        }

        // ------------------------------------------------------------------ what can be handled

        /// <summary>The control the current step is about (the ring's place, the key's action).</summary>
        string StepControl()
        {
            if (_l.IsCurrent(L.StepPower)) return AedDrill.Power;
            if (_l.IsCurrent(L.StepWipe)) return AedDrill.Wipe;
            if (_l.IsCurrent(L.StepPad1) || _l.IsCurrent(L.StepPad2)) return _l.Drill.Pad1 ? AedDrill.PadTwo : AedDrill.PadOne;
            if (_l.IsCurrent(L.StepConnect)) return AedDrill.Connect;
            if (_l.IsCurrent(L.StepClear)) return AedText.Clear;
            if (_l.IsCurrent(L.StepShock)) return _l.HelperHands ? AedText.Clear : _l.ShockReady ? AedText.Shock : null;
            return null;
        }

        public override bool Operable(string id)
        {
            if (_l == null || _l.Done || _rig == null) return false;
            bool look = _l.IsCurrent(L.StepLook);
            switch (id)
            {
                case AedDrill.Power: return look || _l.IsCurrent(L.StepPower);
                case AedText.Shock: return look ? !_l.HasSeen(L.PartShock) : _l.ShockReady;
                case AedDrill.PadOne: return _l.Reached(L.StepPad1) && !_l.Drill.Pad1 && !_l.IsCurrent(L.StepWipe);
                case AedDrill.PadTwo: return _l.Reached(L.StepPad1) && !_l.Drill.Pad2 && !_l.IsCurrent(L.StepWipe);
                case AedDrill.Connect: return _l.IsCurrent(L.StepConnect);
                case PartChest: return _l.IsCurrent(L.StepWipe);
                default: return false;
            }
        }

        public override bool Grabs(string id) =>
            !Toggle && Operable(id) && (id == AedDrill.PadOne || id == AedDrill.PadTwo || id == AedDrill.Connect || id == PartChest);

        public override string HoverHint(string id)
        {
            if (!Operable(id)) return null;
            if (_l.IsCurrent(L.StepLook) && (id == AedText.Shock || id == AedDrill.Power)) return "눌러서 확인"; // a click there only finds it
            return AedText.Hover(id == PartChest ? AedDrill.Wipe : id, Toggle);
        }

        // ------------------------------------------------------------------ pointer

        public override void OnPointer(Vector2 viewport, bool inside) { _lastVp = viewport; }

        /// <summary>The pointer's place on the picture during a drag (the screen sends only deltas then).</summary>
        Ray PointerRay()
        {
            if (!_shown && Studio.Studio.Texture)
                foreach (var ri in Object.FindObjectsByType<RawImage>(FindObjectsSortMode.None))
                    if (ri.texture == Studio.Studio.Texture) { _shown = ri; break; }
            // a finger on a touch screen (down, or lifting this frame), else the mouse
            var ts = Touchscreen.current;
            var m = Mouse.current;
            bool touch = ts != null && (ts.primaryTouch.press.isPressed || ts.primaryTouch.press.wasReleasedThisFrame);
            bool have = touch || m != null;
            Vector2 screen = touch ? ts.primaryTouch.position.ReadValue() : m != null ? m.position.ReadValue() : default;
            if (have && _shown && RectTransformUtility.ScreenPointToLocalPointInRectangle(_shown.rectTransform, screen, null, out var local))
            {
                var r = _shown.rectTransform.rect;
                _lastVp = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
            }
            return Studio.RayAt(_lastVp);
        }

        public override void OnGrab(string id)
        {
            _grab = id; _dragged = 0f;
            if (id == AedDrill.PadOne || id == AedDrill.PadTwo) { _rig.GrabPad(id == AedDrill.PadTwo ? 2 : 1); Sound(TactileAudio.Lift, 0.6f); }
            else if (id == AedDrill.Connect) { _rig.GrabPlug(); Sound(TactileAudio.Lift, 0.5f); }
        }

        public override void OnDrag(string id, Vector2 screenDelta, float along)
        {
            _dragged += screenDelta.magnitude;
            var ray = PointerRay();
            switch (_grab)
            {
                case AedDrill.PadOne: case AedDrill.PadTwo: _rig.HoldPad(_grab == AedDrill.PadTwo ? 2 : 1, ray, out _, out _); break;
                case AedDrill.Connect: _rig.HoldPlug(ray); break;
                case PartChest:
                    float m = _rig.WipeAt(ray);
                    if (m > 0 && _l.Wipe(m / AedRig.WipeMetres)) { Sound(TactileAudio.Settle, 0.35f); _rig.EndWipe(); _grab = null; }
                    break;
            }
        }

        public override void OnRelease(string id)
        {
            var ray = PointerRay();
            switch (_grab)
            {
                case AedDrill.PadOne:
                case AedDrill.PadTwo:
                {
                    int pad = _grab == AedDrill.PadTwo ? 2 : 1;
                    bool placed = false;
                    if (_rig.HoldPad(pad, ray, out var across, out var down)) placed = _l.DropPad(pad, across, down) == AedDrop.Placed;
                    // carried and let go off the chest: the same prompt and retry as a wrong place (a tap is OnClick's)
                    else if (_dragged > 20f) _l.DropPad(pad, 999, 999);
                    _rig.SettlePad(pad, placed);
                    Sound(placed ? TactileAudio.Settle : TactileAudio.Drop, 0.7f);
                    break;
                }
                case AedDrill.Connect:
                {
                    bool ok = _rig.HoldPlug(ray) && _l.Plug();
                    _rig.SettlePlug(ok);
                    Sound(ok ? TactileAudio.Detent : TactileAudio.Drop, ok ? 0.9f : 0.4f);
                    break;
                }
                case PartChest: _rig.EndWipe(); break;
            }
            _grab = null;
        }

        public override void OnClick(string id)
        {
            if (_rig == null || _rig.Holding) return;
            switch (id)
            {
                case AedDrill.Power:
                    _rig.Press(id); Sound(TactileAudio.Press, 0.8f);
                    if (_l.IsCurrent(L.StepLook)) _l.See(L.PartPower); else _l.PressPower();
                    break;
                case AedText.Shock:
                    _rig.Press(id); Sound(TactileAudio.Press, 0.9f);
                    if (_l.IsCurrent(L.StepLook)) _l.See(L.PartShock);
                    else if (!_l.PressShock() && _l.LastSlip == L.SlipShockTouch) { Sound(TactileAudio.Buzz, 0.6f); Studio.Flash(_pShock, HandsOnStudio.GlowAmber); }
                    break;
                case AedDrill.PadOne: case AedDrill.PadTwo:
                    if (_l.PlacePad(id == AedDrill.PadTwo ? 2 : 1) == AedDrop.Placed) Sound(TactileAudio.Settle, 0.7f);
                    break;
                case AedDrill.Connect: if (_l.Plug()) Sound(TactileAudio.Detent, 0.9f); break;
                case PartChest: if (_l.Wipe(AedDrill.WipeNeed)) Sound(TactileAudio.Settle, 0.35f); break;
            }
        }

        // ------------------------------------------------------------------ keys

        public override IReadOnlyList<BenchAction> Actions()
        {
            var a = new List<BenchAction>();
            if (_l == null || _l.Done) return a;
            if (_l.IsCurrent(L.StepLook)) { a.Add(new BenchAction(ActNext, "둘러봤다", BenchAction.KeyE)); return a; }
            var c = StepControl();
            if (c != null && c != AedText.Clear) a.Add(new BenchAction(ActNext, AedText.Action(c), BenchAction.KeyE));
            if (_l.IsCurrent(L.StepClear) || _l.IsCurrent(L.StepShock)) a.Add(new BenchAction(ActClear, AedText.Action(AedText.Clear), BenchAction.KeyF));
            return a;
        }

        public override void OnAction(string id, bool down)
        {
            if (!down || _l == null || (_rig != null && _rig.Holding)) return;
            if (id == ActClear) { if (_l.Clear()) Sound(TactileAudio.Bell, 0.5f); return; }
            if (id != ActNext) return;
            var c = StepControl();
            if (c == AedDrill.Power || c == AedText.Shock) _rig?.Press(c);
            bool wasShock = c == AedText.Shock;
            if (_l.Next()) Sound(c == AedDrill.Connect ? TactileAudio.Detent : c == AedText.Shock || c == AedDrill.Power ? TactileAudio.Press : TactileAudio.Settle, 0.7f);
            else if (wasShock && _l.LastSlip == L.SlipShockTouch) Sound(TactileAudio.Buzz, 0.6f);
        }

        // ------------------------------------------------------------------ frame

        public override void Tick(float dt)
        {
            if (_l == null) return;
            _t += dt;
            _l.Tick(dt);
            Look(dt);
            if (_rig != null)
            {
                var d = _l.Drill;
                _rig.Sync(d.Pad1, d.Pad2, d.Plugged, d.Wiped01, _l.Reached(L.StepPad1) && !(d.Pad1 && d.Pad2), StepControl());
                _rig.RingColor(_l.ShockReady && _l.HelperHands);
                _rig.Tick(dt);
            }
            Unit(dt);
            Hand(dt);
            Parts();
        }

        /// <summary>The look step: a button facing the camera for a moment counts as found.</summary>
        void Look(float dt)
        {
            if (!_l.IsCurrent(L.StepLook) || Studio == null) return;
            _dwellPower = Studio.Facing(_pPower) > 0.55f && Studio.DistanceTo(_pPower) < 1.6f ? _dwellPower + dt : 0f;
            _dwellShock = Studio.Facing(_pShock) > 0.55f && Studio.DistanceTo(_pShock) < 1.6f ? _dwellShock + dt : 0f;
            if (_dwellPower >= Dwell) _l.See(L.PartPower);
            if (_dwellShock >= Dwell) _l.See(L.PartShock);
        }

        void Unit(float dt)
        {
            if (_lid)
            {
                _lidAngle = Options.ReduceMotion ? CprStudio.LidOpen : Mathf.MoveTowards(_lidAngle, CprStudio.LidOpen, dt * 200f);
                _lid.localRotation = Quaternion.AngleAxis(_lidSign * _lidAngle, Vector3.right);
            }
            var green = new Color(0.25f, 1f, 0.45f);
            Color led = !_l.Drill.Powered ? Color.black
                : _l.Analyzing || (_l.IsCurrent(L.StepClear)) ? new Color(1f, 0.7f, 0.15f) * (Mathf.Repeat(_t, 0.5f) < 0.3f ? 3f : 0.6f)
                : _l.ShockReady ? new Color(1f, 0.3f, 0.08f) * (Mathf.Repeat(_t, 0.25f) < 0.12f ? 4f : 0.4f)
                : green * (Mathf.Repeat(_t, 1f) < 0.5f ? 2.5f : 0.4f);
            if (_led) _led.SetColor("_EmissionColor", led);
            if (_shockMat)
            {
                float glow = _l.ShockReady ? (Options.ReduceMotion ? 1.6f : 1.1f + 0.9f * Mathf.Sin(_t * 12f)) : 0f;
                _shockMat.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.05f) * glow);
            }
        }

        /// <summary>The partner's hand: on the breastbone while it is on, lifted up and away once the clear call is made.</summary>
        void Hand(float dt)
        {
            if (!_hand) return;
            bool on = _l.HelperHands;
            bool shown = on || _handOff < 1f;
            float goal = on ? 0f : 1f;
            _handOff = Options.ReduceMotion ? goal : Mathf.MoveTowards(_handOff, goal, dt * 2.5f);
            if (on && !_hand.gameObject.activeSelf) _handOff = Options.ReduceMotion ? 0f : 1f; // it comes in from away
            if (_hand.gameObject.activeSelf != shown) _hand.gameObject.SetActive(shown);
            if (!shown) return;
            float k = StudioCam.Ease(_handOff);
            var rest = new Vector3(Notch.x + 0.12f, Notch.y + 0.002f, -0.02f);
            _hand.localPosition = rest + new Vector3(0, 0.22f, -0.22f) * k;
            _hand.localRotation = Quaternion.Euler(-30f * k, 0, 0);
        }

        // ------------------------------------------------------------------ the scripted solve, the end

        public override IEnumerator AutoSolve()
        {
            float spent = 0f;
            while (!_l.Done && spent < 60f)
            {
                if (_l.Analyzing) { yield return Wait(0.2f); spent += 0.2f; continue; }
                if (_l.IsCurrent(L.StepShock) && _l.HelperHands) OnAction(ActClear, true);
                else OnAction(ActNext, true);
                yield return Wait(0.55f);
                spent += 0.55f;
            }
        }

        void Sound(string clip, float volume)
        {
            if (Options == null || Options.Deaf) return;
            if (Studio && Studio.Sound != null) Studio.Sound.Play(clip, volume);
        }

        public override void Dispose() { if (_rig != null) _rig.Dispose(); }
    }
}
