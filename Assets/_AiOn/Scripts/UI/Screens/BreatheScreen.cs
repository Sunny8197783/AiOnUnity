using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Story;
using AiOn.UI.Polish;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// 숨 고르기 ("breathe", competition upgrade; 4장 「임시 거처의 하루」). Hold Space, the mouse on the circle or the pad's
    /// A while breathing in, let go to breathe out; three breaths. Toggle mode (T, or the button; the default for the
    /// mobility, wheelchair and guardian profiles): one press starts a guided rhythm that runs by itself. The circle grows
    /// and shrinks with the breath; under reduce-motion it stays the same size and fills instead. Low vision: the cues are
    /// read aloud. The pace never slows; the experience modes widen how short a breath may be (BreathLogic.Wide).
    /// Options { profile, reduceMotion, with ("child"|""), mind, tension, toggle, wide, facts { id: { text, source } } }
    /// (tension: the 마음 line settles as each breath finishes, by ShelterLifeLogic.BreathDrop.)
    /// -> { played, breaths, mode ("hold"|"toggle"), short }. Esc stops with the breaths so far.
    /// Competition polish (minigames-b): the hall's soft room tone and the breath's own air under the circle
    /// (BreathSound), a singing-bowl tone and a bloom of the circle as each breath completes, a fuller one at the third.
    /// </summary>
    public partial class BreatheScreen : UiScreen
    {
        JObject _o;
        BreathLogic _b;
        bool _reduce, _lowVision, _mouseHold, _touchHold;
        string _lastPhase;
        RectTransform _stage, _disc;

        static Sprite _orb;

        /// <summary>The breath: a soft glowing orb (white, tinted by the image colour), denser toward the middle, its edge fading; 256 px.</summary>
        static Sprite Orb
        {
            get
            {
                if (_orb) return _orb;
                const int n = 256;
                var t = AiOn.UI.Studio.StudioShared.Keep(new Texture2D(n, n, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp }, "BreathOrb");
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float body = Mathf.Clamp01((0.94f - r) / 0.06f);              // the orb's soft rim
                        float core = Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f);           // brighter toward the middle
                        float a = body * (0.42f + 0.5f * core);
                        float hi = Mathf.Clamp01(1f - Mathf.Sqrt((dx + 0.28f) * (dx + 0.28f) + (dy - 0.32f) * (dy - 0.32f)) / 0.45f); // a light from the upper left
                        byte c = (byte)(255 * Mathf.Clamp01(0.82f + 0.18f * hi));
                        px[y * n + x] = new Color32(c, c, c, (byte)(255 * Mathf.Clamp01(a + hi * 0.18f * body)));
                    }
                t.SetPixels32(px);
                t.Apply(true, true);
                return _orb = AiOn.UI.Studio.StudioShared.Keep(Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100), "BreathOrbSprite");
            }
        }
        Image _discImg;
        Text _count, _cue, _progress, _hint, _howTo, _toggleLabel, _mind;
        Button _start, _stop, _done;
        AiOn.Settings.HostSettings _speech;
        double _tension = -1;
        int _shownBreaths = -1;
        /// <summary>The count inside the ring (no string built per frame).</summary>
        static readonly string[] Digits = { "", "1", "2", "3", "4" };

        public static async Task<JToken> Open(JObject options)
        {
            var r = await Show<BreatheScreen>(s => s._o = options ?? new JObject(), W, H);
            return r as JToken ?? new JObject();
        }

        public static void Register(UnityStoryHost host) => host.Screens[ShelterLifeLogic.Screen] = Open;

        /// <summary>1320 x 900 (was 1240 x 780): the right column is 640 wide and has room for its text at 글자 크기 아주 크게.</summary>
        const float W = 1320, H = 900, RightX = 640, RightW = W - RightX - 40;

        protected override object EscapeResult() => Result();

        JObject Result() => new JObject
        {
            ["played"] = _b != null && _b.Breaths > 0, ["breaths"] = _b?.Breaths ?? 0, ["mode"] = _b != null && _b.Toggle ? "toggle" : "hold", ["short"] = _b?.Short ?? 0,
        };

        string Fact(string id) => EasyKorean.Of(_o?["facts"]?[id]?["text"]?.ToString()); // 쉬운 한국어
        string Source(string id) => _o?["facts"]?[id]?["source"]?.ToString();
        bool B(string k) => _o[k]?.Type == JTokenType.Boolean && (bool)_o[k];

        protected override void Build()
        {
            _reduce = B("reduceMotion");
            _lowVision = _o["profile"]?.ToString() == "lowvision";
            _b = new BreathLogic { Toggle = B("toggle"), Wide = B("wide") };
            var tn = _o["tension"];
            if (tn != null && (tn.Type == JTokenType.Integer || tn.Type == JTokenType.Float)) _tension = (double)tn;
            bool child = _o["with"]?.ToString() == "child";
            Title("숨 고르기 · 게임 속 쉬어 가기", child ? "지우와 함께 천천히 숨을 고릅니다" : "천천히 숨을 고릅니다");

            // the circle: a guide ring at full size, and the breath inside it
            _stage = UiKit.Rect("Stage", Window);
            UiKit.At(_stage, 40, 160, 560, 560); // the circle and its cue centred in the left half
            // the circle's area takes the mouse and touch; an invisible hit area (a Graphic that draws nothing)
            var hit = UiKit.Rect("Hit", _stage).gameObject.AddComponent<BreatheHitArea>();
            UiKit.Fill(hit.rectTransform);
            var guide = UiKit.Box("Guide", _stage, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.55f));
            guide.sprite = HudDraw.RingSprite; guide.preserveAspect = true;
            Centre(guide.rectTransform, 440);
            _discImg = UiKit.Box("Breath", _stage, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.32f));
            _discImg.sprite = Orb; _discImg.preserveAspect = true;
            _discImg.color = new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.55f);
            _disc = Centre(_discImg.rectTransform, 420);
            if (_reduce) { _discImg.type = Image.Type.Filled; _discImg.fillMethod = Image.FillMethod.Vertical; _discImg.fillOrigin = 0; _discImg.fillAmount = 0; }
            _count = UiKit.Label("Count", _stage, "", 120, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Centre(_count.rectTransform, 300);
            _cue = UiKit.LabelPx("Cue", Window, "", 34, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.At(_cue.rectTransform, 40, 734, 560, Mathf.Max(56, Terminal.Room(34)));

            // the right column, a stack: the 마음 line, the count, how to breathe, the hint, the mode switch, the buttons;
            // the two sources and the note under them scroll in the room that is left (they never push the buttons away)
            var right = UiKit.Rect("Right", Window);
            UiKit.At(right, RightX, 130, RightW, H - 130 - 40);
            Terminal.VStack(right, 0, 0, 0, 12);
            _mind = UiKit.LabelPx("Mind", right, $"마음: {_o["mind"]?.ToString() ?? "—"}", Readability.Heading - 2, UiKit.Ink, style: FontStyle.Bold);
            _progress = UiKit.LabelPx("Progress", right, "", Readability.Body, UiKit.Dim);
            Terminal.Size(_progress, minH: Terminal.Room(Readability.Body));
            _howTo = UiKit.LabelPx("HowTo", right, "", Readability.Read - 1, UiKit.Ink);
            // the hint comes and goes while breathing: its room is kept so the buttons under it do not jump
            _hint = UiKit.LabelPx("Hint", right, "", Readability.Body, UiKit.Amber);
            Terminal.Size(_hint, minH: Terminal.Room(Readability.Body, 2));
            var tog = UiKit.ButtonPx("Toggle", right, "", Readability.Body, ScreenDecor.Over(UiKit.Panel, Color.white, 0.08f), UiKit.Ink);
            _toggleLabel = tog.GetComponentInChildren<Text>();
            _toggleLabel.alignment = TextAnchor.MiddleLeft;
            Terminal.VStack(tog, 18, 12, 12, 0); // the switch's long label wraps and the button grows with it
            tog.onClick.AddListener(SwitchMode);
            float btnH = Terminal.FitHeight(56);
            _buttonRow = UiKit.Rect("Buttons", right);
            Terminal.Size(_buttonRow, minH: btnH, prefH: btnH);
            _start = Action(_buttonRow, "시작 (Space)", true, () => _b.Start(), 0, 0, (RightW - 20) / 2, btnH);
            _stop = Action(_buttonRow, "그만하기 (Esc)", false, () => Finish(Result()), (RightW + 20) / 2, 0, (RightW - 20) / 2, btnH);
            _done = Action(_buttonRow, "돌아가기 (Enter)", true, () => Finish(Result()), 0, 0, RightW, btnH);
            _done.gameObject.SetActive(false);
            foreach (var b in new[] { tog, _start, _stop, _done }) PressFeel.On(b);
            _sound = BreathSound.Create(Root);
            _bloom = UiKit.Box("Bloom", _stage, new Color(1f, 1f, 1f, 0f));
            _bloom.sprite = Orb; _bloom.preserveAspect = true;
            Centre(_bloom.rectTransform, 460);
            _bloom.transform.SetSiblingIndex(_discImg.transform.GetSiblingIndex()); // under the breath

            var notesArea = UiKit.Rect("Notes", right);
            Terminal.Size(notesArea, minH: 60, flexH: 1);
            var notes = UiKit.ScrollList("List", notesArea, 12);
            var notesBg = notes.parent.GetComponent<Image>();
            if (notesBg) notesBg.color = new Color(0, 0, 0, 0);
            ScrollCue.Attach(notes.parent.GetComponent<ScrollRect>(), UiKit.Panel);
            MenuBits.Gap(notes, 4);
            var breath = Fact("mind_breath");
            if (!string.IsNullOrEmpty(breath))
            {
                UiKit.LabelPx("Breath", notes, breath, Readability.Body, UiKit.Ink);
                UiKit.LabelPx("BreathSrc", notes, $"— {Source("mind_breath")}", Readability.Meta, UiKit.Dim);
            }
            var call = Fact("mind_call");
            if (!string.IsNullOrEmpty(call)) UiKit.LabelPx("Call", notes, $"{call} — {Source("mind_call")}", Readability.Small, UiKit.Dim);
            UiKit.LabelPx("Note", notes, "[게임 동작] 들이쉬고 내쉬는 4초는 이 장면의 속도이며, 진단이나 치료가 아닙니다.", Readability.Meta, UiKit.Dim);
            Refresh();
            Say(_b.Toggle ? "숨 고르기. 시작을 누르면 함께 숫자를 셉니다. 들이쉬기 넷, 내쉬기 넷." : "숨 고르기. 스페이스를 누르고 있는 동안 들이쉬고, 떼면 내쉽니다. 세 번.");
        }

        RectTransform _buttonRow;

        RectTransform Centre(RectTransform rt, float size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        void SwitchMode()
        {
            if (_b.Finished) return;
            _b.SetMode(!_b.Toggle); // the breaths so far are kept; the breath under way starts again
            _lastPhase = null;
            Refresh();
            Say(_b.Toggle ? "켜 두기. 시작을 누르면 함께 셉니다." : "누르고 있기. 누르고 있는 동안 들이쉽니다.");
        }

        void Say(string text)
        {
            if (!_lowVision || string.IsNullOrEmpty(text)) return;
            if (!_speech) _speech = Object.FindFirstObjectByType<AiOn.Settings.HostSettings>();
            if (_speech) _speech.Speak(text);
        }

        bool InStage(Vector2 p) => RectTransformUtility.RectangleContainsScreenPoint(_stage, p, null);

        bool Held(out bool pressed)
        {
            pressed = false;
            var kb = Keyboard.current;
            bool key = kb != null && kb.spaceKey.isPressed;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) pressed = true;
            var gp = Gamepad.current;
            bool pad = gp != null && gp.buttonSouth.isPressed;
            if (gp != null && gp.buttonSouth.wasPressedThisFrame) pressed = true;
            var m = Mouse.current;
            if (m != null)
            {
                if (m.leftButton.wasPressedThisFrame && InStage(m.position.ReadValue())) { _mouseHold = true; pressed = true; }
                if (!m.leftButton.isPressed) _mouseHold = false;
            }
            var ts = Touchscreen.current;
            if (ts != null)
            {
                var pt = ts.primaryTouch;
                if (pt.press.wasPressedThisFrame && InStage(pt.position.ReadValue())) { _touchHold = true; pressed = true; }
                if (!pt.press.isPressed) _touchHold = false;
            }
            return key || pad || _mouseHold || _touchHold;
        }

        void Refresh()
        {
            bool toggle = _b.Toggle;
            _toggleLabel.text = toggle ? "■ 길게 누르기 대신 켜 두기 (T) — 누르지 않아도 함께 셉니다" : "□ 길게 누르기 대신 켜 두기 (T)";
            _howTo.text = toggle
                ? "시작을 누르면 들이쉬기 넷, 내쉬기 넷을 함께 셉니다. 숫자에 맞춰 천천히."
                : "Space나 게임패드 A, 또는 화면의 원을 마우스·손가락으로 누르고 있는 동안 들이쉬고, 떼면 내쉽니다.";
            _progress.text = $"숨 {_b.Breaths} / {BreathLogic.Target}";
            bool start = toggle && _b.Phase == BreathLogic.Ready;
            _start.gameObject.SetActive(start);
            // with no 시작 button beside it, 그만하기 takes the whole row (no empty slot)
            _stop.gameObject.SetActive(!_b.Finished);
            UiKit.At((RectTransform)_stop.transform, start ? (RightW + 20) / 2 : 0, 0, start ? (RightW - 20) / 2 : RightW, _buttonRow.rect.height > 1 ? _buttonRow.rect.height : Terminal.FitHeight(56));
            _done.gameObject.SetActive(_b.Finished);
            if (_shownBreaths != _b.Breaths)
            {
                _shownBreaths = _b.Breaths;
                if (_tension >= 0 && _b.Breaths > 0)
                    _mind.text = ShelterLifeLogic.MindLine(_tension, System.Math.Max(0, _tension - ShelterLifeLogic.BreathDrop(_b.Breaths)));
            }
        }

        protected override void Update()
        {
            base.Update();
            if (_b == null) return;
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null); // Space / Enter never also "submit" a button
            var kb = Keyboard.current;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); // a hitch is not a held breath
            if (Time.unscaledTime - OpenedAt < 0.3f) { Held(out _); return; }

            if (_b.Finished)
            {
                var gp0 = Gamepad.current;
                if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (gp0 != null && gp0.buttonSouth.wasPressedThisFrame)) Finish(Result());
                return;
            }
            if (kb != null && kb.tKey.wasPressedThisFrame) { SwitchMode(); return; }
            var gp = Gamepad.current;
            if (gp != null && gp.buttonNorth.wasPressedThisFrame) { SwitchMode(); return; }

            bool held = Held(out bool pressed);
            if (_b.Toggle && pressed && _b.Phase == BreathLogic.Ready) _b.Start();
            _b.Tick(dt, held);

            // draw
            float fill = (float)_b.Fill;
            if (_sound) _sound.Fill = fill;
            if (_b.Breaths != _bells)
            {
                // a breath done: a soft bowl tone and the circle blooms (a fuller bloom at the last)
                bool last = _b.Breaths >= BreathLogic.Target;
                if (_b.Breaths > _bells) Bloom(last);
                _bells = _b.Breaths;
            }
            if (_reduce) _discImg.fillAmount = fill;
            else { float k = 0.3f + 0.7f * HudMotion.OutCubic(fill); _disc.localScale = new Vector3(k, k, 1); }
            var count = Digits[Mathf.Clamp(_b.Count4, 0, 4)];
            if (!ReferenceEquals(_count.text, count)) _count.text = count;
            var cue = _b.Cue;
            if (_cue.text != cue) _cue.text = cue;
            var hint = _b.Hint ?? "";
            if (_hint.text != hint) _hint.text = hint;
            if (_lastPhase != _b.Phase)
            {
                _lastPhase = _b.Phase;
                Refresh();
                Say(_b.Phase == BreathLogic.In ? "들이쉬세요" : _b.Phase == BreathLogic.Out ? "내쉬세요" : _b.Phase == BreathLogic.Done ? "잘했어요. 엔터로 돌아갑니다." : null);
            }
        }
    }

    /// <summary>The breathing circle's hit area: takes the mouse and touch, draws nothing.</summary>
    public partial class BreatheScreen
    {
        BreathSound _sound;
        Image _bloom;
        int _bells;

        void Bloom(bool last)
        {
            TactileAudio.Play(TactileAudio.Bell, last ? 0.75f : 0.5f, last ? 0.84f : 1f);
            var img = _bloom;
            if (!img) return;
            var rt = img.rectTransform;
            float reach = last ? 1.35f : 1.15f;
            Tween.Run(img.gameObject, last ? 1.4f : 0.9f, k =>
            {
                if (!img) return;
                float a = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * (last ? 0.45f : 0.28f);
                img.color = new Color(0.75f, 1f, 0.95f, a);
                if (!_reduce) rt.localScale = Vector3.one * Mathf.Lerp(0.85f, reach, Ease.OutCubic(k));
            }, () => { if (img) img.color = new Color(1, 1, 1, 0); }, "bloom");
        }
    }

    public sealed class BreatheHitArea : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();
    }
}
