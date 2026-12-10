// 3D 소화기 (competition upgrade): the extinguisher in 정민's hands, first person. The kit (Story/Extinguisher/HeldKit:
// Resources/Props/KoreanExtinguisherHeld.glb, the CC0 한국형 소화기 with 정민's own (Rocketbox) hands, our pin and seal, the nozzle horn)
// sits low on the right with the right hand on the lever; the left hand holds the nozzle where the view points, and a
// rubber hose (HoseMesh) runs between them. The gauge's needle falls as the powder runs out.
// Input (hold inputs become toggles when the setup says so), read here every frame whether or not the cursor is locked:
//   pin      drag the mouse down with the left button held (the view stays still meanwhile), or hold R / gamepad LB
//   handle   the left mouse button (after the pin is out and the button was let go once), or hold Space / gamepad RT
//            (jumping is off meanwhile; F stays the flashlight)
//   sweep    move the view left and right across the base of the fire while squeezing
//   T        "불이야!"     Q twice / gamepad Select twice   물러나 알리기 (one press asks)     Y   hint (H stays 조작법)
//   Esc      the menu (the Director's, as anywhere); the hands let go meanwhile
// A gamepad trigger or shoulder counts only once it has been seen at rest (PadGuard): a device whose axis rests high
// used to squeeze and pull on its own. The panel on the left lists every control with the current step marked and the
// way out (Q twice) last, scaled to fit the safe area at any resolution; after a few idle seconds a line says what to
// press. The cursor is locked when the extinguisher comes out and again when the window gets the focus back.
// While it is held: the general key strip, the prompts of the fire and the extinguisher points, and PlayerHands' keys
// stand aside (what was in hand is set down and falls as usual); the view, chalk and first-aid keys wait (ctx.HandsFull).
// Each frame it measures the aim (HeldExtinguisherLogic.Aim against the fire's base and flames, a wall in the way
// blocks it), the distance, whether the exit is behind, and hands that to the logic as its Input; the story ticks the
// logic (ExtinguisherScene.Run3D). It draws what the logic says: the powder (PowderFx: jet, impact puffs, the cloud
// over the base, settling dust, all lit by the fire), the fire's level (FireFx.SetLevel), extra smoke when the exit is
// not behind, the sound (ExtinguisherAudio: pin, seal, lever, the discharge roar and its tail, coughs and a muffled
// world in thick smoke), the feel (recoil and a fine shake while it discharges, the breath in the hands; none under
// reduce motion) and the "out" moment (ExtinguisherOutro: the flames collapse into steam, the glow fades, a quiet beat).
//
// Robustness (the build bug where nothing answered once it was in hand): nothing here asks for a shader by name
// (SafeMaterials); if building the view throws anyway, Begin undoes what it changed (keys, prompts, jump) and the story
// falls back to the 2D screen (ExtinguisherScene.Run3D); a control gate held far longer than any card while it is out
// is reported in development builds (GateWatch).
using System;
using AiOn.Game;
using AiOn.Interaction;
using AiOn.Levels;
using AiOn.Player;
using AiOn.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.Story
{
    [DefaultExecutionOrder(1001)] // after the camera rig placed the camera (the kit rides on it)
    public class HeldExtinguisher : MonoBehaviour, IDisposable, IExtinguisherOutro
    {
        /// <summary>The older model, the stand-in when the held kit (.glb) is missing.</summary>
        public const string PrefabPath = HeldKit.FallbackPath;
        /// <summary>Mouse pixels of downward drag for a full pull of the pin.</summary>
        const float PinPixels = 170f;
        /// <summary>Seconds of a held key for a full pull.</summary>
        const float PinHold = 0.6f;

        UnityStoryHost _host;
        HeldExtinguisherLogic _logic;
        ExtinguisherScene.Place _place;
        Camera _cam;
        Transform _modelRoot, _nozzleRoot;
        HeldKit _kit;
        HoseMesh _hose;
        PowderFx _powder;
        readonly ExtinguisherOutro _outro = new();
        FireFx _fire, _ownFire;
        SmokeFx _smoke;
        float _smokeBase, _smokeSet = -1, _fxShown = -1, _smokeNow;
        Vector3 _fireAt, _exitAt, _hitAt;
        PlayerHands _hands;
        bool _handsKeysWere, _handsSuppressed, _muted, _stripped, _jumpChanged;
        float _sens = -1;
        bool _dragging, _needRelease, _toggleOn, _hintOpen, _disposed, _built, _wasFree;
        float _lightWas = 1f;
        bool _jumpWas;
        Light _fill;

        // input guards
        readonly PadGuard _padSqueeze = new(), _padPin = new();
        Gamepad _padSeen;
        readonly GateWatch _gate = new();
        float _idle;

        // feel
        float _recoil, _squeezeK, _tug, _needle = -1, _lower, _cough;
        Quaternion _nozzleAim = Quaternion.identity;
        bool _aimSet, _wasSpraying, _sealHeard, _pinHeard;

        // sound
        AudioSource _roar, _sfx;
        float _roarEnv;
        AudioLowPassFilter _lowPass;
        bool _lowPassOurs;
        float _coughIn = 6f, _steamIn = -1;

        // HUD
        Canvas _canvas;
        RectTransform _panel, _powderFill, _fireFill, _pinFill, _pinBar;
        Image _powderImg, _fireImg, _reticle, _hintPlate;
        Text _powderText, _fireText, _exitText, _hint, _guide, _exitKeys;
        Text _title, _chip, _guideTitle, _powderLabel, _fireLabel;
        RectTransform _powderTrack, _fireTrack, _rule;
        int _fireShown = -1, _guideShown = -1;
        string _hintShown = "";
        Vector2Int _screenSeen;
        Rect _safeSeen;
        float _objSeen = -2; // the objective plate's bottom (pixels) the panel was last fitted under; -1 = none showing
        const float UnderObjectiveGap = 12;

        public HeldExtinguisherLogic Logic => _logic;

        /// <summary>How long the story holds on a fire put out before the recap (ExtinguisherScene waits for it).</summary>
        public double OutroSeconds => _logic != null && _logic.Practice ? ExtinguisherScene.EndHold : ExtinguisherOutro.Seconds;

        public static HeldExtinguisher Begin(UnityStoryHost host, HeldExtinguisherLogic logic, ExtinguisherScene.Place place)
        {
            var go = new GameObject("HeldExtinguisher");
            var h = go.AddComponent<HeldExtinguisher>();
            try { h.Init(host, logic, place); }
            catch (Exception)
            {
                // a half-built view must not stay behind with the keys turned off (the build bug): undo, then let the
                // story fall back to the 2D screen
                h.Dispose();
                throw;
            }
            return h;
        }

        void Init(UnityStoryHost host, HeldExtinguisherLogic logic, ExtinguisherScene.Place place)
        {
            _host = host; _logic = logic; _place = place;
            _cam = host && host.cameraRig ? host.cameraRig.cam : Camera.main;
            _fireAt = LevelLayout.ToUnity((float)place.FireX, (float)place.FireY, (float)place.FireZ);
            _exitAt = LevelLayout.ToUnity((float)place.ExitX, (float)place.ExitY, (float)place.ExitZ);
            if (logic.Practice || host == null || host.StoryFire == null)
            {
                // practice: a translucent teal stand-in fire (no real flames in 1장)
                _ownFire = StoryFx.CreateFire(transform, "PracticeFire", _fireAt, (float)place.Scale);
                _ownFire.Tint(new Color(0.35f, 0.95f, 0.85f, 0.55f), new Color(0.6f, 1f, 0.95f, 0.45f));
                _ownFire.LightScale = 0.2f;
                _fire = _ownFire;
                // an empty box under it: the base to aim at
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(box.GetComponent<Collider>());
                box.name = "PracticeBox";
                box.transform.SetParent(transform, false);
                box.transform.position = _fireAt + Vector3.up * 0.2f * (float)place.Scale;
                box.transform.localScale = new Vector3(0.55f, 0.4f, 0.45f) * (float)place.Scale;
                SafeMaterials.Apply(box.GetComponent<Renderer>(), SafeMaterials.Lit("PracticeBox", new Color(0.62f, 0.47f, 0.3f), 0.15f));
            }
            else { _fire = host.StoryFire; _lightWas = _fire.LightScale; _fire.LightScale = 0.3f; } // up close: less glare on the boxes
            _smoke = host ? host.StorySmoke : null;
            _smokeBase = _smoke ? _smoke.Density : 0;
            _hands = host ? host.GetComponent<PlayerHands>() : null;
            if (!_hands) _hands = FindFirstObjectByType<PlayerHands>();
            // G/Q stay off while both hands hold it; what was in hand is set down and falls (PlayerHands keeps running)
            if (_hands) { _hands.Drop(); _handsKeysWere = _hands.SuppressKeys; _hands.SuppressKeys = true; _handsSuppressed = true; }
            foreach (var id in ExtinguisherScene.MutedPoints) PlayerInteractor.Muted.Add(id);
            _muted = true;
            UiKeys.StripSuppressed = true;
            _stripped = true;
            if (host && host.player) { _jumpWas = host.player.canJump; host.player.canJump = false; _jumpChanged = true; } // Space is the handle
            BuildModel();
            BuildHud();
            if (_fire) { _fxShown = FxLevel(logic.FireLv); _fire.SetLevel(_fxShown); }
            // the hands are on it now: the mouse belongs to the view and the pin (a click on a card just before may have
            // left the cursor free in a player), and no button the last card selected may take Space or Enter as Submit
            LockCursor();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            _built = true;
        }

        static void LockCursor()
        {
            if (!PlayerInputReader.PointerWanted && !InputGate.Blocked) PlayerInputReader.SetCursorLocked(true);
        }

        void OnApplicationFocus(bool focused)
        {
            // alt-tab or a click on another window let the cursor go; back in the game with the extinguisher out, it is
            // locked again at once instead of waiting for the click that would also squeeze the handle
            if (focused && _built && !_disposed) LockCursor();
        }

        /// <summary>
        /// The drawn fire for the logic's level: never below a clearly visible flame while it burns, so the shrinking shows
        /// on the fire itself (0.36 at the start reads about 0.57, nearly out about 0.32), and none once out.
        /// </summary>
        static float FxLevel(double lv) => lv <= 0.02 ? 0f : Mathf.Clamp01(0.3f + 0.75f * (float)lv);

        // ---------------------------------------------------------------- model and particles

        void BuildModel()
        {
            _modelRoot = new GameObject("Extinguisher").transform;
            _modelRoot.SetParent(transform, false);
            _nozzleRoot = new GameObject("Nozzle").transform;
            _nozzleRoot.SetParent(transform, false);
            _kit = HeldKit.Build(_modelRoot, _nozzleRoot);

            // a soft light on the hands and the valve (the corridor can be dark and the fire is ahead, not behind)
            _fill = new GameObject("HandLight").AddComponent<Light>();
            _fill.transform.SetParent(transform, false);
            _fill.type = LightType.Point; _fill.range = 1.1f; _fill.intensity = 0.45f; _fill.color = new Color(1f, 0.93f, 0.85f); _fill.shadows = LightShadows.None;

            var rubber = SafeMaterials.Lit("HoseRubber", new Color(0.035f, 0.035f, 0.04f), 0.32f);
            if (rubber && rubber.HasProperty("_Cull")) rubber.SetFloat("_Cull", 0f); // either winding draws
            _hose = HoseMesh.Create(transform, rubber);
            _powder = PowderFx.Create(transform);
        }

        // ---------------------------------------------------------------- HUD

        void BuildHud()
        {
            _canvas = UiKit.ScreenCanvas("ExtinguisherHud", 120);
            _canvas.transform.SetParent(transform, false);
            foreach (var gr in _canvas.GetComponents<GraphicRaycaster>()) gr.enabled = false; // nothing here is clicked
            var root = (RectTransform)_canvas.transform;

            // the nozzle's aim: a ring at the centre (teal on the base, amber on the flames, dim elsewhere)
            _reticle = UiKit.Box("Aim", root, new Color(1, 1, 1, 0.5f));
            _reticle.sprite = HudDraw.RingSprite;
            var rr = _reticle.rectTransform;
            rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 0.5f); rr.sizeDelta = new Vector2(46, 46);

            // the pin's pull (while dragging)
            _pinBar = UiKit.Box("PinBar", root, HudTheme.Track).rectTransform;
            _pinBar.anchorMin = _pinBar.anchorMax = _pinBar.pivot = new Vector2(0.5f, 0.5f);
            _pinBar.anchoredPosition = new Vector2(0, -70); _pinBar.sizeDelta = new Vector2(180, 8);
            var pf = UiKit.Box("Fill", _pinBar, HudTheme.Warn).rectTransform;
            pf.anchorMin = Vector2.zero; pf.anchorMax = new Vector2(0, 1); pf.offsetMin = pf.offsetMax = Vector2.zero;
            _pinFill = pf;
            _pinBar.gameObject.SetActive(false);

            // the panel: bottom left, above the vitals (the extinguisher is in the bottom right of the view). It grows with
            // the guide and is scaled down to fit the safe area (LayoutPanel)
            var plate = HudTheme.Plate("Panel", root).rectTransform;
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0, 0);
            _panel = plate;
            // type by role (exact px, LabelPx): the panel's name as its one heading, labels and the eyebrow muted, values and
            // the how-to in ink, the way out in amber. Every row is placed by its measured height in Guide (Relayout), so
            // the panel grows with 글자 크기 instead of letting rows run into each other
            _title = UiKit.LabelPx("Title", plate, _logic.Practice ? "소화기 · 가상 연습" : "소화기", HudTheme.Body, HudTheme.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            var chip = ExtinguisherLogic.ModeText.TryGetValue(_logic.Mode ?? "", out var mt) ? mt : null;
            if (chip != null) _chip = UiKit.LabelPx("Mode", plate, chip, HudTheme.Eyebrow, HudTheme.Accent, TextAnchor.UpperRight);

            (_powderLabel, _powderTrack, _powderFill, _powderImg, _powderText) = Meter(plate, "남은 분말");
            (_fireLabel, _fireTrack, _fireFill, _fireImg, _fireText) = Meter(plate, "불");
            _exitText = UiKit.LabelPx("Exit", plate, ExitNo, HudTheme.Value, HudTheme.Text);
            _rule = UiKit.Box("Rule", plate, HudTheme.Hairline).rectTransform;
            _guideTitle = UiKit.LabelPx("GuideTitle", plate, "조작법", HudTheme.Eyebrow, HudTheme.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
            _guide = UiKit.LabelPx("Guide", plate, "", HudTheme.Body, HudTheme.Text); // line spacing 1.15 from LabelPx
            // the way out, on its own line in amber: always there, never inside a wrapped paragraph
            _exitKeys = UiKit.LabelPx("WayOut", plate, HeldControls.ExitLine(_logic.Practice), HudTheme.Body, HudTheme.Warn, TextAnchor.UpperLeft, FontStyle.Bold);

            // the next step / hint line: bottom centre, on its own dark plate (bare text was lost on the bright flames)
            _hintPlate = HudTheme.Plate("HintPlate", root);
            var hp = _hintPlate.rectTransform;
            hp.anchorMin = hp.anchorMax = hp.pivot = new Vector2(0.5f, 0);
            hp.anchoredPosition = new Vector2(0, 146); hp.sizeDelta = new Vector2(400, 56);
            _hint = UiKit.LabelPx("Hint", hp, "", Readability.Read, HudTheme.Text, TextAnchor.MiddleCenter);
            UiKit.Fill(_hint.rectTransform, HintPadX, HintPadY);
            _hintPlate.gameObject.SetActive(false);
            Guide(true);
        }

        // panel rhythm (px on the reference canvas): padding, the gap inside a group and between groups
        const float PanelPad = Readability.PadMin, RowGap = 8f, GroupGap = 16f, HintPadX = 28f, HintPadY = 12f;
        // the longest thing a meter's value says (its row is sized for it, so the row never jumps as the value changes)
        const string LongestMeterValue = "금방 떨어진다 · 제품 표시 확인";

        (Text label, RectTransform track, RectTransform fill, Image img, Text value) Meter(RectTransform plate, string label)
        {
            var l = UiKit.LabelPx("Label", plate, label, HudTheme.Label, HudTheme.Muted);
            var t = UiKit.LabelPx("Value", plate, "", HudTheme.Value, HudTheme.Text, TextAnchor.UpperRight);
            var track = UiKit.Box("Track", plate, HudTheme.Track).rectTransform;
            var img = UiKit.Box("Fill", track, HudTheme.Accent);
            img.sprite = HudTheme.GradientSprite;
            var f = img.rectTransform;
            f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(1, 1); f.offsetMin = f.offsetMax = Vector2.zero;
            return (l, track, f, img, t);
        }

        /// <summary>Height (canvas units) of <paramref name="s"/> set in <paramref name="t"/>'s style, wrapped at width w.</summary>
        static float TextHeight(Text t, string s, float w)
        {
            var gen = t.GetGenerationSettings(new Vector2(Mathf.Max(1, w), 0));
            float ppu = t.pixelsPerUnit > 0 ? t.pixelsPerUnit : 1;
            float h = t.cachedTextGeneratorForLayout.GetPreferredHeight(s ?? "", gen) / ppu;
            return float.IsFinite(h) ? Mathf.Max(Mathf.Ceil(t.fontSize * Readability.LineHeightEm), Mathf.Ceil(h) + 2) : t.fontSize * 2;
        }

        /// <summary>Unwrapped width (canvas units) of <paramref name="s"/> in <paramref name="t"/>'s style.</summary>
        static float TextWidth(Text t, string s)
        {
            var gen = t.GetGenerationSettings(Vector2.zero);
            float ppu = t.pixelsPerUnit > 0 ? t.pixelsPerUnit : 1;
            float w = t.cachedTextGeneratorForLayout.GetPreferredWidth(s ?? "", gen) / ppu;
            return float.IsFinite(w) ? Mathf.Ceil(w) : 0;
        }

        /// <summary>
        /// The panel's content width: about 20 Hangul of the guide at 글자 크기 1 (472 px), a little wider at the larger sizes
        /// so the guide's lines do not break into single words (552 px at 아주 크게).
        /// </summary>
        float PanelContentWidth() => Mathf.Round(472f + Mathf.Clamp01((TextScaler.Scale - 1f) / 0.5f) * 80f);

        /// <summary>The guide's lines for now (rebuilt when the step changes), then the panel's size and fit.</summary>
        void Guide(bool force)
        {
            var l = _logic;
            int key = (l.PinOut ? 1 : 0) | (l.Ended ? 2 : 0) | (_guide.fontSize << 2); // the 글자 크기 setting resizes it too
            if (!force && key == _guideShown) return;
            _guideShown = key;
            var lines = HeldControls.Guide(l.Setup.Toggle, l.PinOut, l.Practice, l.Mode == "hint", l.Ended);
            lines.RemoveAt(lines.Count - 1); // the way out has its own amber line
            _guide.text = string.Join("\n", lines);
            Relayout();
            LayoutPanel(true);
        }

        /// <summary>
        /// Stacks the panel's rows top to bottom by their measured heights at the current 글자 크기: heading (with the mode
        /// chip on the right), the two meters (label left, value right, wrapping under itself when long, then the bar),
        /// the exit check, a hairline, the how-to and the way out. The panel is as tall as what it holds.
        /// </summary>
        void Relayout()
        {
            float cw = PanelContentWidth(), x = PanelPad, y = PanelPad - 4; // a cap height of air is already in the first line
            float chipW = _chip ? Mathf.Min(cw * 0.45f, TextWidth(_chip, _chip.text) + 4) : 0;
            float titleW = cw - (chipW > 0 ? chipW + 12 : 0);
            float th = TextHeight(_title, _title.text, titleW);
            UiKit.At(_title.rectTransform, x, y, titleW, th);
            if (_chip) UiKit.At(_chip.rectTransform, x + cw - chipW, y + Mathf.Max(0, (th - TextHeight(_chip, _chip.text, chipW)) * 0.5f), chipW, TextHeight(_chip, _chip.text, chipW));
            y += th + GroupGap;

            y = PlaceMeter(_powderLabel, _powderText, _powderTrack, x, y, cw) + GroupGap;
            y = PlaceMeter(_fireLabel, _fireText, _fireTrack, x, y, cw) + GroupGap;

            float eh = Mathf.Max(TextHeight(_exitText, ExitNo, cw), TextHeight(_exitText, ExitOk, cw));
            UiKit.At(_exitText.rectTransform, x, y, cw, eh);
            y += eh + GroupGap;
            UiKit.At(_rule, x, y, cw, 1);
            y += 1 + GroupGap;

            float gth = TextHeight(_guideTitle, _guideTitle.text, cw);
            UiKit.At(_guideTitle.rectTransform, x, y, cw, gth);
            y += gth + RowGap;
            float gh = TextHeight(_guide, _guide.text, cw);
            UiKit.At(_guide.rectTransform, x, y, cw, gh);
            y += gh + Readability.GapAfter(_guide.fontSize);
            float wh = TextHeight(_exitKeys, _exitKeys.text, cw);
            UiKit.At(_exitKeys.rectTransform, x, y, cw, wh);
            y += wh + PanelPad;
            _panel.sizeDelta = new Vector2(cw + 2 * PanelPad, Mathf.Ceil(y));
        }

        /// <summary>A meter at y: label left, value right (sized for its longest wording), the bar under both. Returns the y under it.</summary>
        float PlaceMeter(Text label, Text value, RectTransform track, float x, float y, float cw)
        {
            float lw = Mathf.Min(cw * 0.45f, TextWidth(label, label.text) + 4);
            float lh = TextHeight(label, label.text, lw);
            float vw = cw - lw - 16;
            float vh = TextHeight(value, LongestMeterValue, vw);
            UiKit.At(label.rectTransform, x, y, lw, lh);
            UiKit.At(value.rectTransform, x + lw + 16, y, vw, vh);
            y += Mathf.Max(lh, vh) + RowGap;
            UiKit.At(track, x, y, cw, 10);
            return y + 10;
        }

        /// <summary>
        /// Keeps the panel inside the screen's safe area at any resolution and text size: its corner sits above the vitals
        /// at the safe area's left, and it shrinks (never below about half) when the room above is shorter than it is.
        /// The room above ends under the 현재 목표 plate when that shows (same left column, drawn on top), so the larger
        /// readable objective never prints over the panel's rows; it refits whenever the objective grows or shrinks.
        /// </summary>
        void LayoutPanel(bool force)
        {
            var root = (RectTransform)_canvas.transform;
            var size = new Vector2Int(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            float? objPx = StoryOverlay.Instance ? StoryOverlay.Instance.ObjectiveBottomPx : null;
            float objKey = objPx ?? -1f;
            if (!force && size == _screenSeen && safe == _safeSeen && Mathf.Abs(objKey - _objSeen) < 0.5f) return;
            _screenSeen = size; _safeSeen = safe; _objSeen = objKey;
            float k = Screen.width > 0 ? root.rect.width / Screen.width : 1f; // pixels -> canvas units
            float left = safe.xMin * k, bottom = safe.yMin * k, top = (Screen.height - safe.yMax) * k;
            float x = left + HudTheme.Edge, y = bottom + HudTheme.Edge + 128;
            float availW = root.rect.width - x - HudTheme.Edge - (Screen.width - safe.xMax) * k;
            float ceiling = root.rect.height - top - HudTheme.Edge; // the highest the panel's top may reach (canvas units from the bottom)
            if (objPx.HasValue) ceiling = Mathf.Min(ceiling, objPx.Value * k - UnderObjectiveGap);
            float availH = ceiling - y;
            float s = HeldControls.FitScale(availW, availH, _panel.sizeDelta.x, _panel.sizeDelta.y);
            if (s < 0.999f && availH < _panel.sizeDelta.y * s)
            {
                // not even scaled does it fit above the vitals: let it come down over the bottom margin instead
                y = Mathf.Max(bottom + 8f, ceiling - _panel.sizeDelta.y * s);
            }
            _panel.anchoredPosition = new Vector2(x, y);
            _panel.localScale = Vector3.one * s;
        }

        // ---------------------------------------------------------------- input and aim

        void Update()
        {
            if (_disposed || _logic == null || !_cam) return;
            var l = _logic;
            float dt = Time.deltaTime;
            // the gate held far longer than any card or menu while the extinguisher is out: say who holds it (the logs of a
            // development build), so a leak shows up instead of a game that silently stops answering
            if (_gate.Tick(Time.unscaledDeltaTime, InputGate.Blocked) && Debug.isDebugBuild)
                Debug.LogWarning($"[Extinguisher] the control gate has been held for {GateWatch.WarnAfter:0} s with the extinguisher out " +
                                 $"(holds {InputGate.Holds}, screens open {UiScreen.OpenCount}, pointer wanted {PlayerInputReader.PointerWanted}, timeScale {Time.timeScale})");
            bool free = !InputGate.Blocked && Time.timeScale > 0;
            // Init ran inside the roam point's modal (the gate held), so LockCursor could not lock then: the first free
            // frame does it, or the look stays dead until a click that would also squeeze the handle
            if (free && !_wasFree) LockCursor();
            _wasFree = free;
            var mouse = Mouse.current; var kb = Keyboard.current; var pad = Gamepad.current;
            if (pad != _padSeen) { _padSeen = pad; _padSqueeze.Reset(); _padPin.Reset(); } // another device: it shows it is at rest first
            bool padSqueeze = _padSqueeze.Update(pad != null ? pad.rightTrigger.ReadValue() : 0f);
            bool padPin = _padPin.Update(pad != null && pad.leftShoulder.isPressed ? 1f : 0f);
            var a = l.Input;
            a.Squeeze = false;
            if (!free) l.Hold(); // a menu or the pause: the hands let go (the roam does not tick meanwhile)
            if (free && !l.Ended)
            {
                // the mouse works whether or not the cursor is locked (a player that lost the lock to a focus change or a
                // card's click still pulls and squeezes; the click that locks it again is the same press)
                bool lmbDown = mouse != null && mouse.leftButton.isPressed;
                bool lmbPress = mouse != null && mouse.leftButton.wasPressedThisFrame;
                bool rHeld = (kb != null && kb.rKey.isPressed) || padPin;
                bool rPress = (kb != null && kb.rKey.wasPressedThisFrame) || _padPin.Pressed;
                if (lmbPress || rPress || (kb != null && kb.spaceKey.wasPressedThisFrame) || _padSqueeze.Pressed) _idle = 0;
                if (!l.PinOut)
                {
                    if (l.Setup.Toggle)
                    {
                        if (rPress || lmbPress) l.PullPin(1);
                    }
                    else
                    {
                        if (lmbDown)
                        {
                            if (!_dragging) { _dragging = true; Freeze(true); }
                            float dy = -mouse.delta.ReadValue().y;
                            if (dy > 0) l.PullPin(dy / PinPixels);
                        }
                        else if (rHeld) l.PullPin(dt / PinHold);
                        else if (_dragging || l.PinProgress > 0) { if (_dragging) { _dragging = false; Freeze(false); } l.ReleasePin(); }
                    }
                    if (l.PinOut) { _needRelease = true; PinFree(); }
                }
                if (l.PinOut && _dragging) { _dragging = false; Freeze(false); }
                if (_needRelease && (mouse == null || !mouse.leftButton.isPressed) && !rHeld) _needRelease = false;

                bool fHeld = (kb != null && kb.spaceKey.isPressed) || padSqueeze;
                bool fPress = (kb != null && kb.spaceKey.wasPressedThisFrame) || _padSqueeze.Pressed;
                if (l.Setup.Toggle)
                {
                    if ((fPress || (lmbPress && !_needRelease)) && l.PinOut) _toggleOn = !_toggleOn;
                    else if (fPress && !l.PinOut) a.Squeeze = true; // says the pin is still in
                    a.Squeeze |= _toggleOn;
                }
                else a.Squeeze = fHeld || (lmbDown && l.PinOut && !_needRelease);
                if (l.Powder <= 0) _toggleOn = false;

                if ((kb != null && kb.tKey.wasPressedThisFrame) || (pad != null && pad.dpad.up.wasPressedThisFrame))
                    if (l.Shout()) Sound("shout");
                if ((kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame)) l.RetreatPress();
                if ((kb != null && kb.yKey.wasPressedThisFrame) || (pad != null && pad.dpad.down.wasPressedThisFrame)) _hintOpen = !_hintOpen;
                if (!a.Squeeze && !_dragging && !rHeld) _idle += dt; else _idle = 0;
            }
            else if (_dragging) { _dragging = false; Freeze(false); }

            // where the nozzle points (the view's centre), against the fire
            var o = _cam.transform.position; var d = _cam.transform.forward;
            float lv = Mathf.Max(0.15f, FxLevel(l.FireLv));
            float sc = (float)_place.Scale;
            float half = (0.3f + 0.35f * lv) * sc, baseTop = 0.45f * sc, flameTop = baseTop + (0.5f + 1.3f * lv) * sc;
            var hit = HeldExtinguisherLogic.Aim(o.x, o.y, o.z, d.x, d.y, d.z, _fireAt.x, _fireAt.y, _fireAt.z, half, baseTop, flameTop);
            bool onFire = hit.OnBase || hit.OnFlame;
            if (onFire)
            {
                // a wall or a door between the nozzle and the fire stops the powder
                float far = Vector3.Distance(o, _fireAt);
                if (Physics.Raycast(o, d, out var wall, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && wall.distance < far - 1.2f
                    && !(_host && _host.player && wall.collider.transform.IsChildOf(_host.player.transform)))
                    hit = new AimHit(false, false, hit.Lateral, hit.Height);
            }
            var p = _host && _host.player ? _host.player.transform.position : o;
            var toFire = _fireAt - p; toFire.y = 0;
            var toExit = _exitAt - p; toExit.y = 0;
            var face = d; face.y = 0;
            a.OnBase = hit.OnBase; a.OnFlame = hit.OnFlame; a.Lateral = hit.Lateral;
            a.Distance = toFire.magnitude;
            a.ExitBehind = HeldExtinguisherLogic.Behind(face.x, face.z, toExit.x, toExit.z);
            a.Away = _place.Level == "apartment" && p.y < 4f && _fireAt.y > 4f;
            a.Seen = true;
            l.Input = a;
        }

        /// <summary>While the pin is dragged the view holds still (the mouse pulls the pin, not the head).</summary>
        void Freeze(bool on)
        {
            var pl = _host ? _host.player : null;
            if (!pl) return;
            if (on) { if (_sens < 0) _sens = pl.sensitivity; pl.sensitivity = 0; }
            else if (_sens >= 0) { pl.sensitivity = _sens; _sens = -1; }
        }

        bool Reduced => _host && _host.ReduceMotion;

        void PinFree()
        {
            if (_pinHeard) return;
            _pinHeard = true;
            _kit?.ReleasePin(Reduced);
            Play("pin", 0.9f);
            _tug = 1f;
        }

        void Sound(string what)
        {
            if (!_host) return;
            if (what == "shout") _host.Cue("door");
        }

        void Play(string clip, float volume, float pitch = 1f)
        {
            var c = ExtinguisherAudio.Clip(clip);
            if (!c) return;
            if (!_sfx) { _sfx = gameObject.AddComponent<AudioSource>(); _sfx.spatialBlend = 0; _sfx.playOnAwake = false; }
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(c, volume * AiOn.Settings.AudioBus.Effects);
        }

        // ---------------------------------------------------------------- drawing

        void LateUpdate()
        {
            if (_disposed || _logic == null || !_cam) return;
            var l = _logic;
            var c = _cam.transform;
            float dt = Time.deltaTime, t = Time.time;
            bool reduced = Reduced;
            // only while the controls are on: behind a menu the powder, the puff and the roar stop
            bool live = !InputGate.Blocked && !l.Ended;
            bool spraying = live && l.Spraying, hitting = live && l.Hitting;
            bool outro = l.Ended && l.EndKind == "out";
            float pressure = l.Capacity > 0 ? Mathf.Clamp01((float)(l.Powder / l.Capacity)) : 0f;

            // ---- the feel: recoil and a fine shake while it discharges, the hands' breath, the pin's tug (none reduced)
            _recoil = Mathf.Lerp(_recoil, spraying && !reduced ? (l.Low ? 0.6f : 1f) : 0f, 1f - Mathf.Exp(-12f * dt));
            _tug = Mathf.MoveTowards(_tug, 0f, dt * 3f);
            _lower = Mathf.MoveTowards(_lower, outro ? 1f : 0f, dt * 0.8f); // the arms come down a little once it is out
            float jitter = spraying && !reduced ? Mathf.PerlinNoise(t * 21f, 0.4f) - 0.5f : 0f;
            float jitter2 = spraying && !reduced ? Mathf.PerlinNoise(0.8f, t * 17f) - 0.5f : 0f;
            float breath = reduced ? 0f : 1f;
            var sway = new Vector3(Mathf.Sin(t * 0.73f) * 0.003f, Mathf.Sin(t * 1.21f) * 0.004f, 0) * breath;
            // the rig places the camera afresh every frame, so a kick added after it never builds up; a camera nobody
            // resets (no rig: a test scene) gets none
            if (!reduced && _host && _host.cameraRig && _host.cameraRig.cam == _cam)
            {
                // the view itself: a small kick up and back while discharging, the tug as the pin comes free, a cough's jolt
                float cough = _cough > 0 ? Mathf.Sin(_cough * 30f) * _cough : 0f;
                c.rotation *= Quaternion.Euler(-0.35f * _recoil + jitter * 0.35f - 0.8f * _tug * _tug + cough * 1.2f, jitter2 * 0.3f, jitter * 0.25f);
                c.position += c.rotation * new Vector3(jitter2 * 0.004f, jitter * 0.004f, -0.006f * _recoil);
            }
            _cough = Mathf.MoveTowards(_cough, 0f, dt * 2.5f);

            _modelRoot.SetPositionAndRotation(
                c.TransformPoint(HeldKit.HoldAt + sway + new Vector3(0, 0.006f * jitter - 0.06f * _lower, -0.018f * _recoil)),
                c.rotation * Quaternion.Euler(HeldKit.HoldTilt + new Vector3(4f * _lower, 0, 0)));
            _modelRoot.localScale = Vector3.one * HeldKit.HoldScale;

            // the nozzle: in the left hand, pointing where the view's centre lands (so the powder goes to the ring on screen)
            var nozzlePos = c.TransformPoint(HeldKit.NozzleAt + sway * 1.3f + new Vector3(0.004f * jitter2, 0.003f * jitter - 0.05f * _lower, -0.012f * _recoil));
            var target = Physics.Raycast(c.position, c.forward, out var aimHit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                         && !(_host && _host.player && aimHit.collider.transform.IsChildOf(_host.player.transform))
                ? aimHit.point : c.position + c.forward * 6f;
            var wantAim = Quaternion.LookRotation((target - nozzlePos).normalized, c.up) * Quaternion.Euler(10f * _lower, 0, 0);
            _nozzleAim = _aimSet ? Quaternion.Slerp(_nozzleAim, wantAim, 1f - Mathf.Exp(-18f * dt)) : wantAim;
            _aimSet = true;
            _nozzleRoot.SetPositionAndRotation(nozzlePos, _nozzleAim);
            _fill.transform.position = c.TransformPoint(new Vector3(0.1f, -0.25f, 0.3f));

            // ---- the kit: the pin as it is drawn, the lever as it is squeezed, the gauge as it empties
            if (_kit != null)
            {
                if (!l.PinOut)
                {
                    _kit.SetPin((float)l.PinProgress, reduced);
                    if (!_sealHeard && l.PinProgress > 0.35) { _sealHeard = true; Play("seal", 0.7f); }
                }
                bool pressing = l.Input.Squeeze && !InputGate.Blocked && !l.Ended;
                float squeezeWant = spraying ? 1f : pressing && !l.PinOut ? 0.12f : 0f; // the pin holds the lever: it barely moves
                _squeezeK = Mathf.MoveTowards(_squeezeK, squeezeWant, dt * 9f);
                _kit.SetSqueeze(_squeezeK);
                float needle = (float)HeldControls.Needle(l.Low, l.Practice, l.Powder, l.Capacity);
                _needle = _needle < 0 ? needle : Mathf.Lerp(_needle, needle + (spraying && !reduced ? (Mathf.PerlinNoise(t * 13f, 2.1f) - 0.5f) * 0.02f : 0f), 1f - Mathf.Exp(-6f * dt));
                _kit.SetNeedle(_needle);
                _kit.Tick(dt);
                if (_hose && _kit.HoseOut && _kit.HoseOutDir && _kit.HoseIn && _kit.HoseInDir)
                {
                    var d0 = (_kit.HoseOutDir.position - _kit.HoseOut.position).normalized;
                    var d3 = (_kit.HoseInDir.position - _kit.HoseIn.position).normalized;
                    _hose.Lay(_kit.HoseOut.position - d0 * 0.006f, d0, _kit.HoseIn.position + d3 * 0.004f, d3, 0.09f);
                }
            }
            if (spraying && !_wasSpraying) Play("lever", 0.6f);
            _wasSpraying = spraying;

            // ---- the powder: from the nozzle; the cloud and the dust where it meets the base (or the floor in front)
            if (hitting)
            {
                var o = c.position; var d = c.forward;
                float tt = Mathf.Max(0.5f, Vector3.Dot(_fireAt - o, Flat(d)) / Mathf.Max(0.2f, Vector3.Dot(d, Flat(d))));
                var at = o + d * tt; at.y = Mathf.Max(_fireAt.y + 0.2f, Mathf.Min(at.y, _fireAt.y + 0.6f));
                _hitAt = at;
            }
            _powder?.Tick(dt, spraying, hitting, l.Low, pressure, _nozzleRoot.position, _nozzleRoot.rotation, _hitAt);

            // ---- the fire and the smoke follow the rules
            float fx = FxLevel(l.FireLv);
            if (_fire && Mathf.Abs(fx - _fxShown) > 0.002f) { _fxShown = fx; _fire.SetLevel(fx); }
            if (_smoke)
            {
                // the story may set the smoke meanwhile (the fire spreading): that becomes the base the extra adds to
                if (_smokeSet >= 0 && Mathf.Abs(_smoke.Density - _smokeSet) > 0.001f) _smokeBase = _smoke.Density;
                float want = Mathf.Clamp01(_smokeBase + (float)l.SmokeExtra);
                if (Mathf.Abs(want - _smoke.Density) > 0.001f) _smoke.SetDensity(want);
                _smokeSet = _smoke.Density;
                _smokeNow = _smoke.Density;
            }

            // ---- the out moment
            if (outro && !l.Practice)
            {
                if (!_outro.Running && _outro.Elapsed <= 0)
                {
                    float glow = FireFx.LightIntensity * (float)_place.Scale * 0.5f * (_fire ? _fire.LightScale : 0.3f);
                    _outro.Begin(transform, _fireAt, (float)_place.Scale, glow);
                    _powder?.Settle(_fireAt);
                    _steamIn = 0.12f;
                }
                _outro.Tick(dt);
            }
            if (_steamIn >= 0 && (_steamIn -= dt) < 0) Play("steam", 0.75f);

            Sounds(dt, spraying, pressure, live);
            Hud(dt);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        // ---------------------------------------------------------------- sound

        void Sounds(float dt, bool spraying, float pressure, bool live)
        {
            var l = _logic;
            // the discharge: a hard attack, then a tail that dies away when the hand lets go (or the powder runs out)
            _roarEnv = ExtinguisherAudio.Envelope(_roarEnv, spraying, dt);
            if (_roarEnv > 0.002f || spraying)
            {
                if (!_roar)
                {
                    _roar = gameObject.AddComponent<AudioSource>();
                    _roar.clip = ExtinguisherAudio.Clip("roar"); _roar.loop = true; _roar.spatialBlend = 0; _roar.playOnAwake = false;
                }
                float sputter = pressure < 0.25f ? 0.55f + 0.45f * Mathf.PerlinNoise(Time.time * 9f, 0.3f) : 1f;
                _roar.volume = 0.62f * _roarEnv * AiOn.Settings.AudioBus.Effects * (l.Low ? 0.7f : 1f) * Mathf.Lerp(0.55f, 1f, pressure) * sputter;
                _roar.pitch = (l.Low ? 0.86f : 1f) * Mathf.Lerp(0.88f, 1f, pressure);
                if (_roar.clip && !_roar.isPlaying) _roar.Play();
            }
            else if (_roar && _roar.isPlaying) _roar.Stop();

            // thick smoke: the world goes muffled and 정민 coughs now and then (not in practice: no real smoke)
            float muffle = l.Practice ? 0f : ExtinguisherAudio.Muffle(_smokeNow);
            if (muffle > 0.01f || _lowPass)
            {
                if (!_lowPass)
                {
                    var listener = FindFirstObjectByType<AudioListener>();
                    if (listener)
                    {
                        _lowPass = listener.GetComponent<AudioLowPassFilter>();
                        if (!_lowPass) { _lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>(); _lowPassOurs = true; _lowPass.cutoffFrequency = 22000f; }
                    }
                }
                if (_lowPass && _lowPassOurs) _lowPass.cutoffFrequency = Mathf.Lerp(_lowPass.cutoffFrequency, ExtinguisherAudio.Cutoff(muffle), 1f - Mathf.Exp(-3f * dt));
            }
            if (live && muffle > 0.3f)
            {
                _coughIn -= dt;
                if (_coughIn <= 0)
                {
                    _coughIn = UnityEngine.Random.Range(5f, 9f) * Mathf.Lerp(1.4f, 0.8f, muffle);
                    Play("cough", 0.5f, UnityEngine.Random.Range(0.95f, 1.05f));
                    _cough = 0.5f;
                }
            }
        }

        // ---------------------------------------------------------------- HUD

        const string ExitOk = "<color=#3DC7B5>✓</color> 출구가 등 뒤에 있다", ExitNo = "<color=#F2B33D>△</color> 출구를 등지고 서세요";

        void Hud(float dt)
        {
            var l = _logic;
            var a = l.Input;
            LayoutPanel(false);
            Guide(false);
            float share = (float)l.PowderShare;
            _powderFill.anchorMax = new Vector2(share, 1);
            _powderImg.color = share > 0.45f ? HudTheme.Accent : share > 0.15f ? HudTheme.Warn : HudTheme.Danger;
            _powderText.text = l.Practice ? "가상 분말" : share <= 0 ? "다 떨어짐" : l.Low ? "<color=#F2B33D>압력이 낮다</color>" : "금방 떨어진다 · 제품 표시 확인";
            float fire = Mathf.Clamp01((float)l.FireLv);
            _fireFill.anchorMax = new Vector2(fire, 1);
            _fireImg.color = fire > 0.66f ? HudTheme.Danger : fire > 0.25f ? HudTheme.Warn : HudTheme.Accent;
            // the texts change a few times a try: rebuilt only when what they say changes (no per-frame strings)
            int fk = (l.FireLv > 0.66 ? 3 : l.FireLv > 0.25 ? 2 : l.FireLv > 0.02 ? 1 : 0) | (l.Grown ? 4 : 0);
            if (fk != _fireShown) { _fireShown = fk; _fireText.text = HeldExtinguisherLogic.FireWord(l.FireLv) + (l.Grown ? " · 번졌다" : ""); }
            string exit = a.ExitBehind ? ExitOk : ExitNo;
            if (!ReferenceEquals(_exitText.text, exit)) _exitText.text = exit;
            bool done = l.Ended;
            _reticle.enabled = !done; // the out moment is the fire's, not the HUD's
            _reticle.color = a.OnBase ? new Color(0.24f, 0.78f, 0.71f, 0.95f) : a.OnFlame ? new Color(0.95f, 0.7f, 0.24f, 0.9f) : new Color(1, 1, 1, 0.4f);
            _reticle.rectTransform.sizeDelta = Vector2.one * (l.Spraying ? 54f : 46f);
            _pinBar.gameObject.SetActive(!l.PinOut && l.PinProgress > 0);
            _pinFill.anchorMax = new Vector2((float)l.PinProgress, 1);
            bool showHint = l.Mode == "guided" || (l.Mode == "hint" && _hintOpen);
            string hint = showHint && !done ? l.Hint() ?? "" : "";
            // nothing pressed for a while (and the try has barely started): what to press, in the guided and hint modes
            if (!done && l.Mode != "free" && _idle > HeldControls.NudgeAfter && !l.Done("squeeze"))
                hint = HeldControls.Nudge(l.Setup.Toggle, l.PinOut);
            if (hint != _hintShown)
            {
                _hintShown = hint;
                _hint.text = hint;
                _hintPlate.gameObject.SetActive(hint.Length > 0);
                if (hint.Length > 0)
                {
                    var root = (RectTransform)_canvas.transform;
                    // at most about 36 Hangul a line (Readability.LineWidth), and clear of the guide panel on the left: the
                    // plate is centred, so its half-width stops short of the panel's right edge
                    float panelRight = _panel.anchoredPosition.x + _panel.sizeDelta.x * _panel.localScale.x + 20f;
                    float room = Mathf.Max(560f, root.rect.width - 2 * Mathf.Max(HudTheme.Edge, panelRight));
                    float cap = Mathf.Min(room, Readability.LineWidth(_hint.fontSize) + 2 * HintPadX);
                    float w = Mathf.Min(cap, TextWidth(_hint, hint) + 2 * HintPadX + 4);
                    // a hint that wraps at a large 글자 크기 grows the plate (bottom pivot: upward) instead of spilling out of it
                    float h = Mathf.Max(56f, TextHeight(_hint, hint, w - 2 * HintPadX) + 2 * HintPadY + 4);
                    _hintPlate.rectTransform.sizeDelta = new Vector2(w, h);
                }
            }
        }

        // ---------------------------------------------------------------- end

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Restore();
            if (_smoke) _smoke.SetDensity(_smokeBase); // the story's own level (it tracked any change the story made meanwhile)
            if (this) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (!_disposed) { _disposed = true; Restore(); }
        }

        /// <summary>Puts back exactly what Init changed (safe on a half-built view: each change is undone only if it was made).</summary>
        void Restore()
        {
            Freeze(false);
            if (_handsSuppressed && _hands) _hands.SuppressKeys = _handsKeysWere;
            _handsSuppressed = false;
            if (_muted) foreach (var id in ExtinguisherScene.MutedPoints) PlayerInteractor.Muted.Remove(id);
            _muted = false;
            if (_stripped) UiKeys.StripSuppressed = false;
            _stripped = false;
            if (_fire && _fire != _ownFire) _fire.LightScale = _lightWas;
            if (_jumpChanged && _host && _host.player) _host.player.canJump = _jumpWas;
            _jumpChanged = false;
            if (_lowPass && _lowPassOurs) Destroy(_lowPass);
            _lowPass = null;
            _kit?.Dispose();
            _powder?.Dispose();
            _outro.Dispose();
        }
    }
}
