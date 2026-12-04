// 손으로 익히기 ("handson"), the screen's input (the other half of HandsOnScreen.cs): the pointer over the 3D picture
// (hover, a press that grabs a part or turns the view, a drag as a share of the part's travel, the wheel) and the keys
// and the pad (turning, zooming, the view buttons, the bench's own actions, Esc twice to leave). The bench decides what
// its parts do; this only routes.
using AiOn.Game.HandsOn;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AiOn.UI.HandsOn
{
    public sealed partial class HandsOnScreen
    {
        // ------------------------------------------------------------------ pointer

        /// <summary>The screen point inside the picture: local (stage units from its lower left) and viewport (0..1).</summary>
        bool StagePoint(Vector2 screen, out Vector2 local, out Vector2 viewport)
        {
            local = viewport = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_stage, screen, null, out var lp)) return false;
            var r = _stage.rect;
            local = lp - r.min;
            viewport = new Vector2(local.x / r.width, local.y / r.height);
            if (!r.Contains(lp)) return false;
            foreach (var b in _blockers)
                if (b && b.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(b, screen, null)) return false;
            return true;
        }

        void Pointer(float dt)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var screen = mouse.position.ReadValue();
            bool inside = StagePoint(screen, out _, out var vp);
            float scale = _canvas && _canvas.scaleFactor > 0 ? _canvas.scaleFactor : 1f;
            var delta = mouse.delta.ReadValue() / scale;
            bool left = mouse.leftButton.isPressed, other = mouse.rightButton.isPressed || mouse.middleButton.isPressed;

            if (_grabbed != null)
            {
                if (!left) { ReleaseGrab(); return; }
                if (delta.sqrMagnitude > 0)
                {
                    _moved += delta.magnitude;
                    _bench.OnDrag(_grabbed.Id, delta, Along(_grabbed, delta));
                }
                return;
            }
            if (_orbiting)
            {
                if (!left && !other) { _orbiting = false; _tap = null; _studio.Orbit.Release(); return; }
                _studio.Orbit.Drag(delta.x, delta.y, dt);
                return;
            }
            if (_tap != null)
            {
                // a press on a clicked-only part: a click if it stays put, a turn of the view once it moves
                _moved += delta.magnitude;
                if (!left)
                {
                    var t = _tap; _tap = null;
                    if (_moved < ClickSlop && _bench.Operable(t.Id)) _bench.OnClick(t.Id);
                    return;
                }
                if (_moved >= ClickSlop) { _tap = null; _orbiting = true; _studio.Orbit.Grab(); }
                return;
            }

            _hover = inside ? _studio.Pick(vp, p => _bench.Operable(p.Id)) : null;
            _studio.Hover = _hover;
            _bench.OnPointer(vp, inside);
            if (!inside) return;

            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f) _studio.Orbit.Zoom(Mathf.Clamp(Mathf.Abs(wheel) >= 20f ? wheel / 120f : wheel, -3f, 3f));

            if (mouse.leftButton.wasPressedThisFrame)
            {
                _moved = 0;
                if (_hover != null && _bench.Grabs(_hover.Id))
                {
                    _grabbed = _hover;
                    _bench.OnGrab(_grabbed.Id);
                    _bench.OnPress(_grabbed.Id, true);
                }
                else if (_hover != null) _tap = _hover;
                else { _orbiting = true; _studio.Orbit.Grab(); }
            }
            else if (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
            {
                _orbiting = true; _studio.Orbit.Grab();
            }
        }

        void ReleaseGrab()
        {
            var g = _grabbed; _grabbed = null;
            if (g == null) return;
            _bench.OnRelease(g.Id);
            _bench.OnPress(g.Id, false);
            if (_moved < ClickSlop) _bench.OnClick(g.Id);
        }

        /// <summary>Whatever the pointer held is let go (the screen is closing, or a scripted solve takes over).</summary>
        void Drop()
        {
            if (_grabbed != null) { var g = _grabbed; _grabbed = null; _bench.OnRelease(g.Id); _bench.OnPress(g.Id, false); }
            if (_orbiting) { _orbiting = false; _studio.Orbit.Release(); }
            _tap = null; _hover = null; _studio.Hover = null;
            foreach (var id in _held) _bench.OnAction(id, false);
            _held.Clear();
        }

        /// <summary>The share of the part's travel a pointer movement covers (signed), by its travel as it lies on the screen.</summary>
        float Along(HandsOnPart part, Vector2 delta)
        {
            if (!_bench.DragAxis(part.Id, out var from, out var to)) return 0f;
            var a = _overlay.ToStage(_studio.ViewportOf(from, out bool fa));
            var b = _overlay.ToStage(_studio.ViewportOf(to, out bool fb));
            return AlongAxis(delta, fa && fb ? b - a : Vector2.zero);
        }

        /// <summary>
        /// The share of a travel (as it lies on the screen, canvas units) that a pointer movement covers. A travel that
        /// points at the camera has almost no length on the screen: then pulling down the screen is the pull, BlindTravel
        /// units for the whole way, as in the first-person view (pure; tested).
        /// </summary>
        public static float AlongAxis(Vector2 delta, Vector2 screenAxis)
        {
            float len = screenAxis.magnitude;
            if (len < BlindAxis) return -delta.y / BlindTravel;
            // a short travel on the screen would make a tiny movement the whole pull: it never counts as shorter than this
            float span = Mathf.Max(len, MinSpan);
            return Vector2.Dot(delta, screenAxis / len) / span;
        }

        /// <summary>A travel shorter than BlindAxis on the screen points at the camera; none counts as shorter than MinSpan (canvas units).</summary>
        public const float BlindAxis = 28f, MinSpan = 90f;

        /// <summary>
        /// The line the drag guide draws for a travel lying from a to b on the screen: the same reading as AlongAxis
        /// (along the travel and never shorter than MinSpan; straight down when the travel points at the camera) (pure; tested).
        /// </summary>
        public static void DragGuide(Vector2 a, Vector2 b, out Vector2 from, out Vector2 to)
        {
            var axis = b - a;
            float len = axis.magnitude;
            from = a;
            to = len < BlindAxis ? a + Vector2.down * (BlindTravel * 0.5f) : a + axis / len * Mathf.Max(len, MinSpan);
        }

        // ------------------------------------------------------------------ keys and pad

        void Keys(float dt)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            var orbit = _studio.Orbit;
            float turn = 0, tilt = 0, axis = 0;
            bool done = _bench.Logic.Done;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) turn -= 1; if (kb.rightArrowKey.isPressed) turn += 1;
                if (kb.upArrowKey.isPressed) tilt += 1; if (kb.downArrowKey.isPressed) tilt -= 1;
                if (kb.aKey.isPressed) axis -= 1; if (kb.dKey.isPressed) axis += 1;
                if (kb.digit1Key.wasPressedThisFrame) _studio.View(OrbitState.Front);
                else if (kb.digit2Key.wasPressedThisFrame) _studio.View(OrbitState.Side);
                else if (kb.digit3Key.wasPressedThisFrame) _studio.View(OrbitState.Back);
                else if (kb.digit4Key.wasPressedThisFrame) _studio.View(OrbitState.Top);
                else if (kb.digit0Key.wasPressedThisFrame || kb.homeKey.wasPressedThisFrame) _studio.Home();
                if (kb.pageUpKey.wasPressedThisFrame || kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) orbit.Zoom(1.5);
                if (kb.pageDownKey.wasPressedThisFrame || kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) orbit.Zoom(-1.5);
                if (kb.escapeKey.wasPressedThisFrame && IsTop) // the base screen has already taken this frame's Esc (and does nothing with it: EscapeResult is null)
                {
                    // Esc twice: one stray press never throws the bench away
                    if (Time.unscaledTime - _escAt < 1.8f) { Skip(); return; }
                    _escAt = Time.unscaledTime;
                    Note(new BenchNote { Text = "Esc를 한 번 더 누르면 그만둔다." });
                }
                if (done && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)) { Complete(); return; }
            }
            if (pad != null)
            {
                var rs = pad.rightStick.ReadValue(); var ls = pad.leftStick.ReadValue();
                if (Mathf.Abs(rs.x) > 0.2f) turn += rs.x; if (Mathf.Abs(rs.y) > 0.2f) tilt += rs.y;
                if (Mathf.Abs(ls.x) > 0.25f) axis += ls.x;
                if (pad.leftShoulder.wasPressedThisFrame) orbit.Zoom(-1.5);
                if (pad.rightShoulder.wasPressedThisFrame) orbit.Zoom(1.5);
                if (done && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)) { Complete(); return; }
                if ((pad.buttonEast.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame) && IsTop)
                {
                    // B twice, like Esc twice: the pad cannot reach the on-screen skip button (the selection is cleared every frame)
                    if (Time.unscaledTime - _escAt < 1.8f) { Skip(); return; }
                    _escAt = Time.unscaledTime;
                    Note(new BenchNote { Text = "B를 한 번 더 누르면 그만둔다." });
                }
            }
            // the arrows and the stick move the camera the way they point: right goes round to the camera's right, which
            // is towards a smaller yaw (seen from the camera the world's +x is on the left); up goes higher
            if (turn != 0 || tilt != 0) orbit.Nudge(-Mathf.Clamp(turn, -1, 1) * 110f * dt, Mathf.Clamp(tilt, -1, 1) * 70f * dt);
            if (axis != 0) _bench.OnAxis(Mathf.Clamp(axis, -1, 1), dt);

            foreach (var (act, _) in _actionButtons)
            {
                if (act.Key == BenchAction.Axis) continue;
                bool down = false, up = false;
                if (kb != null)
                {
                    var k = KeyOf(act.Key);
                    if (k != Key.None) { down |= kb[k].wasPressedThisFrame; up |= kb[k].wasReleasedThisFrame; }
                    if (act.Key == BenchAction.KeyE && !act.Hold) down |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                }
                if (pad != null)
                {
                    var pb = act.Key == BenchAction.KeyE ? pad.buttonSouth : act.Key == BenchAction.KeyR ? pad.buttonWest : act.Key == BenchAction.KeyF ? pad.buttonNorth : pad.rightTrigger;
                    down |= pb.wasPressedThisFrame; up |= pb.wasReleasedThisFrame;
                }
                if (down)
                {
                    if (act.Hold) _held.Add(act.Id);
                    _bench.OnAction(act.Id, true);
                    return; // the action list may have changed under the loop
                }
                if (up && act.Hold && _held.Remove(act.Id)) { _bench.OnAction(act.Id, false); return; }
            }
        }

        static Key KeyOf(string key) => key switch
        {
            BenchAction.KeyE => Key.E, BenchAction.KeyR => Key.R, BenchAction.KeyF => Key.F, BenchAction.KeySpace => Key.Space, _ => Key.None,
        };
    }
}
