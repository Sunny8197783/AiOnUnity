// Tactile buttons for the minigame screens (competition polish, minigames-b): a button under the pointer lifts a few
// pixels and grows a hair, a press squashes it, the release springs it back, with a soft tick on hover and a click on
// press. Scale only (layout and hit areas never move); 움직임 줄이기 keeps the sounds and the colour change and drops the
// motion. Add with PressFeel.On(button).
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AiOn.UI.Polish
{
    public sealed class PressFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float HoverScale = 1.03f, PressScale = 0.95f;
        public bool Sounds = true;

        RectTransform _rt;
        Selectable _sel;
        Vector3 _base = Vector3.one;
        bool _over, _down;
        float _scale = 1f, _vel;

        static float _lastHover;

        public static PressFeel On(Component c, bool sounds = true)
        {
            if (!c) return null;
            if (!c.TryGetComponent(out PressFeel f)) f = c.gameObject.AddComponent<PressFeel>(); // not ??: Unity's fake null
            f.Sounds = sounds;
            return f;
        }

        static bool Still => AiOn.Rendering.AtmosphereDirector.ReduceMotion;

        void Awake()
        {
            _rt = (RectTransform)transform;
            _sel = GetComponent<Selectable>();
            _base = _rt.localScale;
        }

        bool Live => !_sel || _sel.IsInteractable();

        public void OnPointerEnter(PointerEventData e)
        {
            _over = true;
            if (Sounds && Live && Time.unscaledTime - _lastHover > 0.06f) { _lastHover = Time.unscaledTime; UiSound.Play("tick"); }
        }

        public void OnPointerExit(PointerEventData e) { _over = false; _down = false; }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !Live) return;
            _down = true;
            if (Sounds) TactileAudio.Play(TactileAudio.Press, 0.5f);
        }

        public void OnPointerUp(PointerEventData e) => _down = false;

        void Update()
        {
            float target = !Live ? 1f : _down ? PressScale : _over ? HoverScale : 1f;
            float was = _scale;
            if (Still) { _scale = 1f; _vel = 0; }
            else if (Mathf.Abs(target - _scale) < 1e-4f && Mathf.Abs(_vel) < 1e-3f) { _scale = target; _vel = 0; } // at rest
            else
            {
                // a stiff spring: the press lands fast, the release overshoots a touch. Stepped at 1/240 s: one long frame
                // (a hitch, a level load) taken as a single explicit step made this spring blow up, and a card grew to fill
                // the screen or its scale went NaN (the "IsFinite(distanceForSort)" assertion)
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                while (dt > 0f)
                {
                    float h = Mathf.Min(dt, 1f / 240f);
                    float a = 900f * (target - _scale) - 38f * _vel;
                    _vel += a * h;
                    _scale += _vel * h;
                    dt -= h;
                }
                if (float.IsNaN(_scale) || float.IsInfinity(_scale) || float.IsNaN(_vel)) { _scale = target; _vel = 0; }
                _scale = Mathf.Clamp(_scale, 0.85f, 1.12f);
            }
            // only a change is written: a still button must not dirty its canvas every frame (a screen holds dozens)
            if (_scale != was) _rt.localScale = _base * _scale;
        }

        void OnDisable()
        {
            _over = _down = false;
            _scale = 1f; _vel = 0;
            if (_rt) _rt.localScale = _base;
        }
    }
}
