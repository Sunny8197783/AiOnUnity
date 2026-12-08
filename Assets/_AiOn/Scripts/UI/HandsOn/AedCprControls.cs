// The AED by hand inside the CPR minigame: CprScreen's input and overlay for the unit's real controls. When the AED
// arrives (the helper keeps compressing) the camera eases to frame the unit and the chest; the player presses the real
// power button (a pulsing ring on it), drags pad 1 and pad 2 from the pack onto the ghost outlines on the chest (a pad
// let go elsewhere slides back with the unit's prompt), wipes a damp chest first, plugs a separate connector in, calls
// everyone clear at "분석 중" and when the shock is ready, and presses the flashing shock button. The rhythm game goes on
// around it exactly as before (CprLogic's clock, the helper's presses, the metronome).
//
// Every control has three ways in: the pointer on the 3D unit (CprStudio's picture), the keys (Tab: the next control,
// Enter: operate it, F: the clear call; the gamepad's LB, RB and Y) and, for the one-switch profiles (mobility,
// wheelchair, guardian: CprScreen's one-button mode), clicks with nothing dragged and Space as Enter: a pad then places
// itself. Low vision hears the control in focus and what Enter will do (with the step's line, in one utterance); deaf players get every cue on screen (the ring,
// the callout, the helper's hands), the sounds only double them; reduce motion cuts the camera and stills the ring.
// The rules are CprLogic's (Game/HandsOn/AedCprHands.cs); this class only turns input into calls and draws.
using System.Collections.Generic;
using AiOn.Game;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using AiOn.UI.Studio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI.HandsOn
{
    public sealed class AedCprControls
    {
        readonly CprStudio _studio;
        readonly AedRig _rig;
        readonly RectTransform _view, _overlay;
        readonly bool _toggle, _deaf, _reduce;
        readonly System.Action<string> _speak;

        string _focus, _hover, _drag, _spokenFocus;
        bool _userFocus, _framed, _pressOnStage;
        Vector2 _pressAt;
        bool _dragging, _moved;
        readonly List<string> _controls = new();
        RectTransform _callout, _place;
        Text _calloutText, _placeText;

        /// <summary>The AED's controls are on the 3D unit (else CprScreen keeps its one-button path).</summary>
        public AedRig Rig => _rig;
        /// <summary>The camera frames the unit and the chest (CprScreen hides its beat ring meanwhile).</summary>
        public bool Framed => _framed;
        /// <summary>The control Enter operates now (an AedDrill / AedText control id), or null.</summary>
        public string Focus => _focus;

        AedCprControls(CprStudio studio, AedRig rig, RectTransform view, RectTransform overlay, bool toggle, bool deaf, bool reduce, System.Action<string> speak)
        {
            _studio = studio; _rig = rig; _view = view; _overlay = overlay;
            _toggle = toggle; _deaf = deaf; _reduce = reduce; _speak = speak;
        }

        /// <summary>
        /// The controls on <paramref name="studio"/>'s unit, shown on <paramref name="view"/> (the picture) with callouts on
        /// <paramref name="overlay"/>. toggle: no drags (the one-switch profiles). Null without the 3D unit: the old path stays.
        /// </summary>
        public static AedCprControls Create(CprStudio studio, RectTransform view, RectTransform overlay, bool separate, bool damp,
            bool toggle, bool deaf, bool reduce, System.Action<string> speak)
        {
            if (!studio || !view) return null;
            var rig = studio.MakeAedRig(separate, damp);
            if (rig == null) return null;
            var c = new AedCprControls(studio, rig, view, overlay, toggle, deaf, reduce, speak);
            c.BuildOverlay();
            return c;
        }

        void BuildOverlay()
        {
            if (!_overlay) return;
            (_callout, _calloutText) = Plate("AedCallout", UiKit.Teal);
            (_place, _placeText) = Plate("AedPlace", UiKit.Ink);
        }

        (RectTransform, Text) Plate(string name, Color ink)
        {
            var img = UiKit.Box(name, _overlay, new Color(0.03f, 0.05f, 0.06f, Readability.PlateAlpha)); // over the picture: a 0.9 plate
            img.sprite = HudDraw.RoundedSprite; img.type = Image.Type.Sliced;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(260, 40);
            var t = UiKit.LabelPx("Text", rt, "", Readability.Meta, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Fill(t.rectTransform, 10, 2);
            rt.gameObject.SetActive(false);
            return (rt, t);
        }

        // ------------------------------------------------------------------ which controls now

        /// <summary>The AED phases where the unit's controls take the pointer (the analysis is not one: a press there is a touch).</summary>
        public static bool OwnsPointer(CprPhase p) => p is CprPhase.AedPower or CprPhase.AedPads or CprPhase.AedShock;

        /// <summary>The one-switch press (Space) goes to the controls now rather than to the chest.</summary>
        public static bool TakesSpace(CprLogic l) =>
            l != null && l.AedHands && (OwnsPointer(l.Phase) || (l.Phase == CprPhase.AedAnalyze && l.VolunteerHands));

        /// <summary>The controls that can be operated now, the next one first (pure: the tests read it).</summary>
        public static void ControlsFor(CprLogic l, List<string> into)
        {
            into.Clear();
            if (l == null || !l.AedHands) return;
            switch (l.Phase)
            {
                case CprPhase.AedPower: into.Add(AedDrill.Power); break;
                case CprPhase.AedPads: into.AddRange(l.Drill.Controls()); break;
                case CprPhase.AedAnalyze: if (l.VolunteerHands) into.Add(AedText.Clear); break;
                case CprPhase.AedShock:
                    if (l.VolunteerHands) into.Add(AedText.Clear);
                    into.Add(AedText.Shock);
                    break;
            }
        }

        /// <summary>The side button's words: what Enter does now ("" when nothing).</summary>
        public string ActionLabel => _focus == null ? "" : AedText.Action(_focus) + (_toggle ? " (Enter · Space)" : " (Enter)");

        /// <summary>The helper's hands, for the "who" line (null outside the analysis and the shock).</summary>
        public static string HelperLine(CprLogic l)
        {
            if (l == null || !l.AedHands) return null;
            if (l.Phase == CprPhase.AedAnalyze) return l.VolunteerHands ? AedText.HelperPressing : AedText.AllClear;
            if (l.Phase == CprPhase.AedShock) return l.VolunteerHands ? AedText.HelperTouching : AedText.AllClear;
            return null;
        }

        // ------------------------------------------------------------------ the frame

        /// <summary>One frame: the camera, the keys, the pointer, then the unit catches up with the rules.</summary>
        public void Tick(CprLogic l, double t, float dt)
        {
            if (l == null || !l.AedHands) return;
            bool aedPhase = l.Phase is CprPhase.AedPower or CprPhase.AedPads or CprPhase.AedAnalyze or CprPhase.AedShock;
            if (aedPhase != _framed)
            {
                _framed = aedPhase;
                _studio.FrameAed(aedPhase, _reduce);
                if (!aedPhase) { CancelDrag(l, t); _userFocus = false; }
            }
            ControlsFor(l, _controls);
            if (_focus == null || !_controls.Contains(_focus) || !_userFocus) { _focus = _controls.Count > 0 ? _controls[0] : null; _userFocus = false; }
            if (aedPhase) { Keys(l, t); Pointer(l, t); }
            var d = l.Drill;
            _rig.Sync(d.Pad1, d.Pad2, d.Plugged, d.Wiped01, l.Phase == CprPhase.AedPads, _dragging ? null : _focus);
            _rig.RingColor(_focus == AedText.Shock && l.VolunteerHands);
            _rig.Tick(dt);
            Overlay(l);
            // low vision: the focus is read with the step's line (SpeechTail, one utterance: speech cancels the line before
            // it); on its own only when the player moved it with Tab, when no line comes with it
            if (_userFocus && _focus != _spokenFocus)
            {
                _spokenFocus = _focus;
                if (_focus != null) _speak?.Invoke(AedText.Spoken(_focus, _toggle));
            }
        }

        /// <summary>
        /// What low vision hears after a step's line (CprScreen reads line, fact and this as one utterance): the control
        /// Enter operates now, as it is after this frame's input, and the helper's hands at the analysis and the shock.
        /// </summary>
        public string SpeechTail(CprLogic l)
        {
            if (l == null || !l.AedHands) return "";
            ControlsFor(l, _controls);
            string f = _userFocus && _focus != null && _controls.Contains(_focus) ? _focus : _controls.Count > 0 ? _controls[0] : null;
            _spokenFocus = f;
            var helper = HelperLine(l);
            var focus = f != null ? AedText.Spoken(f, _toggle) : "";
            if (string.IsNullOrEmpty(helper)) return focus;
            return focus.Length > 0 ? helper + ". " + focus : helper + ".";
        }

        /// <summary>
        /// A press on the picture at "분석 중" lands on the chest (a hand on the patient); a press on the unit or the floor
        /// is not a touch. True also when the press is outside the picture's 3D view (the screen decides those as before).
        /// </summary>
        public bool HitsChest(Vector2 screen)
        {
            if (!Viewport(screen, out var v)) return true;
            var ray = _studio.Studio.Cam.ViewportPointToRay(new Vector3(v.x, v.y, 0));
            return _rig.ChestAt(ray, out _, out _, out _, out _);
        }

        void Keys(CprLogic l, double t)
        {
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool next = (kb != null && kb.tabKey.wasPressedThisFrame) || (gp != null && gp.leftShoulder.wasPressedThisFrame);
            bool op = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) || (gp != null && gp.rightShoulder.wasPressedThisFrame);
            bool clear = (kb != null && kb.fKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame);
            if (next && _controls.Count > 0)
            {
                int i = _controls.IndexOf(_focus);
                _focus = _controls[(i + 1) % _controls.Count];
                _userFocus = true;
                Sound(TactileAudio.Detent, 0.35f);
            }
            if (op) Operate(l, t);
            if (clear) Clear(l, t);
        }

        /// <summary>Operates the control in focus (Enter, the side button, the one-switch press).</summary>
        public void Operate(CprLogic l, double t)
        {
            if (l == null || _focus == null || _dragging) return;
            Do(l, t, _focus);
            _userFocus = false;
        }

        /// <summary>The clear call (F, the side button, the gamepad's Y).</summary>
        public void Clear(CprLogic l, double t)
        {
            if (l != null && l.AedClear(t)) Sound(TactileAudio.Bell, 0.5f);
        }

        void Do(CprLogic l, double t, string control)
        {
            switch (control)
            {
                case AedDrill.Power:
                    _rig.Press(control); Sound(TactileAudio.Press, 0.8f);
                    l.AedPowerOn(t);
                    break;
                case AedDrill.Wipe:
                    if (l.AedWipe(t, AedDrill.WipeNeed)) Sound(TactileAudio.Settle, 0.35f);
                    break;
                case AedDrill.PadOne:
                case AedDrill.PadTwo:
                    if (l.AedPlacePad(t, control == AedDrill.PadTwo ? 2 : 1) == AedDrop.Placed) Sound(TactileAudio.Settle, 0.7f);
                    break;
                case AedDrill.Connect:
                    if (l.AedPlug(t)) Sound(TactileAudio.Detent, 0.9f);
                    break;
                case AedText.Clear: Clear(l, t); break;
                case AedText.Shock:
                    _rig.Press(control); Sound(TactileAudio.Press, 0.9f);
                    if (!l.PressShock(t) && l.Feedback == "aed_shock_unclear") Sound(TactileAudio.Buzz, 0.6f);
                    break;
            }
        }

        // ------------------------------------------------------------------ the pointer

        bool Viewport(Vector2 screen, out Vector2 v)
        {
            v = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_view, screen, null, out var local)) return false;
            var r = _view.rect;
            v = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
            return v.x >= 0 && v.x <= 1 && v.y >= 0 && v.y <= 1;
        }

        void Pointer(CprLogic l, double t)
        {
            Vector2 screen; bool down, pressed, released;
            var m = Mouse.current;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed || ts != null && ts.primaryTouch.press.wasReleasedThisFrame)
            {
                var pt = ts.primaryTouch;
                screen = pt.position.ReadValue(); down = pt.press.isPressed; pressed = pt.press.wasPressedThisFrame; released = pt.press.wasReleasedThisFrame;
            }
            else if (m != null)
            {
                screen = m.position.ReadValue(); down = m.leftButton.isPressed; pressed = m.leftButton.wasPressedThisFrame; released = m.leftButton.wasReleasedThisFrame;
            }
            else return;
            bool inside = Viewport(screen, out var v);
            var cam = _studio.Studio.Cam;
            var ray = cam.ViewportPointToRay(new Vector3(v.x, v.y, 0));
            if (!OwnsPointer(l.Phase)) { _hover = null; return; }
            _hover = inside && !_dragging ? _rig.Pick(ray, _controls) : null;

            if (pressed && inside)
            {
                _pressOnStage = true; _pressAt = screen; _moved = false;
                if (_hover != null && !_toggle && Draggable(_hover)) StartDrag(l, t, _hover);
            }
            if (_pressOnStage && (screen - _pressAt).sqrMagnitude >= 400f) _moved = true;
            if (_dragging && down) HoldDrag(l, t, ray);
            if (released)
            {
                if (_dragging) EndDrag(l, t, ray);
                else if (_pressOnStage && inside && (screen - _pressAt).sqrMagnitude < 400f)
                {
                    var hit = _rig.Pick(ray, _controls);
                    if (hit != null) { _focus = hit; Do(l, t, hit); _userFocus = false; }
                }
                _pressOnStage = false;
            }
        }

        /// <summary>A place no pad zone reaches (cm): AedDrill counts it as a pad let go in the wrong place.</summary>
        const double OffChest = 999;

        static bool Draggable(string c) => c == AedDrill.PadOne || c == AedDrill.PadTwo || c == AedDrill.Connect || c == AedDrill.Wipe;

        void StartDrag(CprLogic l, double t, string c)
        {
            _drag = c; _dragging = true;
            l.AedBusy(t);
            if (c == AedDrill.PadOne || c == AedDrill.PadTwo) { _rig.GrabPad(c == AedDrill.PadTwo ? 2 : 1); Sound(TactileAudio.Lift, 0.6f); }
            else if (c == AedDrill.Connect) { _rig.GrabPlug(); Sound(TactileAudio.Lift, 0.5f); }
        }

        void HoldDrag(CprLogic l, double t, Ray ray)
        {
            l.AedBusy(t); // the helper's clock waits while a pad is in the hand
            switch (_drag)
            {
                case AedDrill.PadOne: case AedDrill.PadTwo: _rig.HoldPad(_drag == AedDrill.PadTwo ? 2 : 1, ray, out _, out _); break;
                case AedDrill.Connect: _rig.HoldPlug(ray); break;
                case AedDrill.Wipe:
                    float m = _rig.WipeAt(ray);
                    if (m > 0 && l.AedWipe(t, m / AedRig.WipeMetres)) { Sound(TactileAudio.Settle, 0.35f); _rig.EndWipe(); _dragging = false; _drag = null; }
                    break;
            }
        }

        void EndDrag(CprLogic l, double t, Ray ray)
        {
            switch (_drag)
            {
                case AedDrill.PadOne:
                case AedDrill.PadTwo:
                {
                    int pad = _drag == AedDrill.PadTwo ? 2 : 1;
                    if (_rig.HoldPad(pad, ray, out var across, out var down))
                    {
                        var r = l.AedDropPad(t, pad, across, down);
                        _rig.SettlePad(pad, r == AedDrop.Placed);
                        Sound(r == AedDrop.Placed ? TactileAudio.Settle : TactileAudio.Drop, 0.7f);
                    }
                    else
                    {
                        // let go off the chest (in the air, on the floor, on the unit): back to the pack with the unit's prompt
                        // and a retry, as a wrong place on the chest; a click that never carried it slides back quietly
                        if (_moved) l.AedDropPad(t, pad, OffChest, OffChest);
                        _rig.SettlePad(pad, false); Sound(TactileAudio.Drop, 0.4f);
                    }
                    break;
                }
                case AedDrill.Connect:
                {
                    bool near = _rig.HoldPlug(ray);
                    bool ok = near && l.AedPlug(t);
                    _rig.SettlePlug(ok);
                    Sound(ok ? TactileAudio.Detent : TactileAudio.Drop, ok ? 0.9f : 0.4f);
                    break;
                }
                case AedDrill.Wipe: _rig.EndWipe(); break;
            }
            _dragging = false; _drag = null;
        }

        void CancelDrag(CprLogic l, double t)
        {
            if (!_dragging) return;
            if (_drag == AedDrill.PadOne || _drag == AedDrill.PadTwo) _rig.SettlePad(_drag == AedDrill.PadTwo ? 2 : 1, l.Drill.HasPad(_drag == AedDrill.PadTwo ? 2 : 1));
            else if (_drag == AedDrill.Connect) _rig.SettlePlug(l.Drill.Plugged);
            else _rig.EndWipe();
            _dragging = false; _drag = null;
        }

        /// <summary>
        /// The helper took over a step while a pad was in the hand (the player waited far too long): the hand lets go.
        /// Called by the screen when the phase changes.
        /// </summary>
        public void PhaseChanged(CprLogic l, double t) => CancelDrag(l, t);

        // ------------------------------------------------------------------ the callouts

        void Overlay(CprLogic l)
        {
            if (!_callout) return;
            string show = _dragging ? null : _hover ?? _focus;
            bool on = _framed && show != null && show != AedText.Clear && !_studio.CamMoving;
            if (on)
            {
                var vp = _studio.Studio.Cam.WorldToViewportPoint(_rig.WorldOf(show));
                on = vp.z > 0;
                if (on)
                {
                    // a pad: where its picture says it goes; under the pointer: what a press does; in focus: Enter
                    string words = show == AedDrill.PadOne || show == AedDrill.PadTwo ? AedText.Label(show) + " · " + AedText.PadPlace(show == AedDrill.PadTwo ? 2 : 1)
                        : AedText.Label(show) + " · " + (show == _hover ? AedText.Hover(show, _toggle) : "Enter");
                    Place(_callout, _calloutText, vp, words, 34f);
                }
            }
            if (_callout.gameObject.activeSelf != on) _callout.gameObject.SetActive(on);
            // while a pad is carried: where it goes, under its ghost
            bool place = _dragging && (_drag == AedDrill.PadOne || _drag == AedDrill.PadTwo);
            if (place)
            {
                int pad = _drag == AedDrill.PadTwo ? 2 : 1;
                var vp = _studio.Studio.Cam.WorldToViewportPoint(_rig.TargetOf(pad));
                place = vp.z > 0;
                if (place) Place(_place, _placeText, vp, AedText.PadPlace(pad), -64f);
            }
            if (_place.gameObject.activeSelf != place) _place.gameObject.SetActive(place);
        }

        void Place(RectTransform rt, Text text, Vector3 vp, string words, float lift)
        {
            var r = _overlay.rect;
            var w = EasyKorean.Of(words);
            if (text.text != w) text.text = w;
            rt.sizeDelta = new Vector2(Mathf.Clamp(text.preferredWidth + 28f, 120f, 420f), 40f);
            // as tall as its words need at the 글자 크기 (a long callout wraps at 420)
            float h = Mathf.Max(40f, Mathf.Ceil(text.preferredHeight) + 8f);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            float x = Mathf.Clamp(vp.x * r.width, rt.sizeDelta.x * 0.5f + 8f, r.width - rt.sizeDelta.x * 0.5f - 8f);
            float y = Mathf.Clamp(-(1f - vp.y) * r.height + lift, -r.height + 8f + h, -8f - h);
            rt.anchoredPosition = new Vector2(x, y);
        }

        void Sound(string clip, float volume)
        {
            if (_deaf) return;
            TactileAudio.Play(clip, volume); // TactileAudio applies the effects bus once
        }

        public void Dispose() { if (_rig != null) _rig.Dispose(); }
    }
}
