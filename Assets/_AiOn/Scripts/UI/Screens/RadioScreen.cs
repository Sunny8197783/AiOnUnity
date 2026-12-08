using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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
    /// Portable radio or the phone's FM app (original ui/radio.js): switch it on, pull out the antenna (the phone needs
    /// earphones), then turn the tuning knob (drag it round, scroll on it or on the dial, ←/→ with Shift for fine steps,
    /// PgUp/PgDn, Home/End) while the needle crawls along the dial. Signal bars, waveform and the static loop follow the
    /// clarity; tuned in, the broadcast arrives line by line as captions and '메모' keeps a line.
    /// Options { mode, stations: [{ freq, name, kind, lines }], start, battery, extraSeconds, device, onSignal? } ->
    /// { station, official, heard, noted: [{ text, kind }] }. The state machine is RadioTuner (RadioLogic.cs).
    /// Competition polish (minigames-b): the body and the knob are a real radio rendered in Blender (MinigameArt plates)
    /// under the live LCD, wave and dial; the sound is RadioStatic (hiss and crackle that clear as the needle closes on
    /// a station, a whistle near it, a murmur coming through), the knob clicks through its detents, and locking onto a
    /// station lights the LED and chimes once.
    /// </summary>
    public class RadioScreen : UiScreen
    {
        // Readability: two columns. Left, the radio (drawn at BodyScale) with its help and status; right, a reading column
        // for what is heard (the caption, then the transcript, tall enough to scroll back through) about 30 Hangul a line.
        const float W = 1800, H = 1010;
        const float BodyW = 1080, BodyH = 404, BodyScale = 0.85f;
        const float LeftW = BodyW * BodyScale;          // 918
        const float ColTop = 140, ColBottom = H - 40;   // both columns
        const float RightX = 40 + LeftW + 32, RightW = W - 40 - RightX; // 770
        const float FaceW = 914;                // radio face width (dial, wave)
        const float DialScale = FaceW / 720f;   // the original's 720x112 dial canvas, scaled to the face
        const float WaveW = FaceW, WaveH = 70;

        static readonly Color AmberLcd = Hex("#ffc861");
        static readonly Color LcdBg = Hex("#120e06");
        static readonly Color BodyBg = Hex("#2a2c2f");
        static readonly Color Needle = Hex("#ff4a35");
        static readonly Color PrimaryBg = Hex("#f2b33d");
        static readonly Color PrimaryFg = Hex("#1b1406");
        static readonly Color Ghost = new(1, 1, 1, 0.08f);

        RadioTuner _t;
        System.Action<double?> _onSignal;

        // faceplate
        Image _led, _dialBg, _glow, _needle, _knob;
        RectTransform _dialArea, _wave, _knobRt;
        readonly List<Graphic> _tickInk = new();
        readonly List<Image> _bars = new();
        readonly List<Image> _waveDots = new();
        Text _readout, _unit, _sigText, _status, _capWho, _capText, _powerText, _antText;
        RectTransform _statusRow;
        Image _loadTrack, _loadFill;
        Button _powerBtn;
        RectTransform _transcript;
        ScrollRect _transcriptScroll;
        bool _helpOpen;
        RectTransform _help;
        float _loadStart;
        bool _scrollDown;
        readonly System.Random _noise = new();

        /// <summary>Opens the radio (original ui.radio). onSignal gets the clarity while on and null when off/closed.</summary>
        public static async Task<JToken> Open(JObject options, System.Action<double?> onSignal, bool sound = false)
        {
            var opts = RadioOptions.Parse(options);
            var r = await Show<RadioScreen>(s => { s.Setup(opts, onSignal); s._sound = sound; }, W, H);
            return r as JToken ?? JValue.CreateNull();
        }

        public static Task<JToken> Open(JObject options) => Open(options, null);

        /// <summary>
        /// Registers "radio". The screen's own sound (RadioStatic) follows the signal unless options.onSignal is false;
        /// it replaced the host's recorded static loop, which played the same hiss whatever the clarity.
        /// </summary>
        public static void Register(UnityStoryHost host)
        {
            host.Screens["radio"] = o =>
            {
                bool sound = o == null || o["onSignal"] == null || RadioLogic.Truthy(o["onSignal"]);
                return Open(o, null, sound);
            };
        }

        bool _sound;
        RadioStatic _static;
        double _lastDetent = double.NaN;
        bool _locked;
        float _lockFlash = -10f;

        void Setup(RadioOptions opts, System.Action<double?> onSignal)
        {
            _t = new RadioTuner(opts);
            _onSignal = onSignal;
            _helpOpen = opts.Mode == "guided";
        }

        static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }

        // ---------- layout ----------

        protected override void Build()
        {
            var win = Window;
            UiKit.At(UiKit.LabelPx("Eyebrow", win, _t.Eyebrow, Readability.Small, UiKit.Amber, style: FontStyle.Bold).rectTransform, 40, 24, 800, 36);
            UiKit.At(UiKit.LabelPx("Title", win, _t.Title, Readability.Title, UiKit.Ink, style: FontStyle.Bold).rectTransform, 40, 58, 1460, 74);
            if (RadioLogic.ModeText.TryGetValue(_t.Mode, out var modeText))
            {
                var col = _t.Mode == "guided" ? UiKit.Teal : _t.Mode == "hint" ? UiKit.Amber : UiKit.Dim;
                var chip = UiKit.Box("Mode", win, new Color(col.r, col.g, col.b, 0.14f)).rectTransform;
                chip.GetComponent<Image>().sprite = HudDraw.RoundedSprite; chip.GetComponent<Image>().type = Image.Type.Sliced;
                UiKit.At(chip, W - 40 - 200, 34, 200, 50);
                UiKit.Fill(UiKit.LabelPx("Text", chip, modeText, Readability.Small, col, TextAnchor.MiddleCenter).rectTransform, 10, 2);
            }

            // the left column: help, the radio, the status line, stacked by their real heights
            var left = UiKit.Rect("Left", win);
            UiKit.At(left, 40, ColTop, LeftW, ColBottom - ColTop);
            var lv = Stack(left, 16);
            lv.childForceExpandHeight = false;
            _help = UiKit.Rect("Help", left);
            Stack(_help, 8);
            Help();

            // Radio body: speaker grille | face. The rendered radio (its grille, screws and recessed window) when it is
            // there; else the flat body with drawn holes. Drawn at BodyScale so the words beside it get a column of their own.
            var slot = UiKit.Rect("BodySlot", left);
            UiKit.Height(slot, BodyH * BodyScale);
            var bodyArt = MinigameArt.Plate("radio_body");
            var body = UiKit.Box("Body", slot, bodyArt ? Color.white : BodyBg).rectTransform;
            UiKit.At(body, 0, 0, BodyW, BodyH);
            body.localScale = new Vector3(BodyScale, BodyScale, 1f);
            if (bodyArt) body.GetComponent<Image>().sprite = bodyArt;
            else
            {
                var spk = UiKit.Box("Speaker", body, Hex("#1d1e20")).rectTransform;
                UiKit.At(spk, 18, 18, 150, 368);
                for (int y = 0; y < 30; y++)
                    for (int x = 0; x < 12; x++)
                        UiKit.At(UiKit.Box("Hole", spk, Hex("#0c0d0e")).rectTransform, 12 + x * 11.5f, 12 + y * 11.8f, 4, 4);
            }

            var face = UiKit.Rect("Face", body); UiKit.At(face, 186, 18, FaceW, 368);

            // LCD: led, frequency, MHz, signal bars + word
            var lcd = UiKit.Box("Lcd", face, LcdBg).rectTransform; UiKit.At(lcd, 0, 0, FaceW, 64);
            _led = UiKit.Box("Led", lcd, Hex("#3b1a14")); UiKit.At(_led.rectTransform, 14, 27, 10, 10);
            // the radio's own print (inside the 0.85 body: 22 here is about 19 on screen); the unit follows the number
            _readout = UiKit.LabelPx("Freq", lcd, "", 38, AmberLcd, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.At(_readout.rectTransform, 34, 0, 200, 64);
            _readout.horizontalOverflow = HorizontalWrapMode.Overflow;
            _unit = UiKit.LabelPx("Unit", lcd, "MHz", 22, AmberLcd, TextAnchor.MiddleLeft);
            UiKit.At(_unit.rectTransform, 186, 0, 90, 64);
            _unit.horizontalOverflow = HorizontalWrapMode.Overflow;
            for (int i = 0; i < 5; i++)
            {
                float bh = 22 * (i + 1) / 5f;
                var b = UiKit.Box("Bar" + i, lcd, AmberLcd);
                UiKit.At(b.rectTransform, FaceW - 420 + i * 7, 20 + (22 - bh), 5, bh);
                _bars.Add(b);
            }
            _sigText = UiKit.LabelPx("Signal", lcd, "", 22, Hex("#e9c27a"), TextAnchor.MiddleLeft);
            UiKit.At(_sigText.rectTransform, FaceW - 378, 0, 368, 64);

            // Waveform
            _wave = UiKit.Box("Wave", face, LcdBg).rectTransform; UiKit.At(_wave, 0, 74, WaveW, WaveH);
            _wave.gameObject.AddComponent<RectMask2D>();
            for (float x = 0; x <= WaveW; x += 6)
            {
                var d = UiKit.Box("W", _wave, AmberLcd);
                UiKit.At(d.rectTransform, x, WaveH / 2, 3, 2);
                _waveDots.Add(d);
            }

            // Dial (the original 720x112 canvas, scaled up)
            _dialArea = UiKit.Rect("Dial", face); UiKit.At(_dialArea, 0, 154, 720, 112);
            _dialArea.localScale = new Vector3(DialScale, DialScale, 1);
            BuildDial();
            var dialInput = _dialArea.gameObject.AddComponent<RadioKnobInput>();
            dialInput.Scroll = up => { _t.Wheel(up); Render(); };

            // Knob row: power, antenna, label, knob
            var row = UiKit.Rect("KnobRow", face); UiKit.At(row, 0, 300, FaceW, 68);
            // the body's buttons: 24 x 0.85 on screen; wide enough for "FM 라디오 앱 켜기" at 글자 크기 150%
            _powerBtn = Action(row, _t.PowerLabel, false, () => { _t.TogglePower(); Render(); }, 0, 4, 330, 60);
            _powerText = _powerBtn.GetComponentInChildren<Text>();
            var ant = Action(row, _t.AntennaLabel, false, () => { _t.ToggleAntenna(); Render(); }, 344, 4, 240, 60);
            _antText = ant.GetComponentInChildren<Text>();
            // grows to the left at a large 글자 크기 (one line, right-aligned), into the free space before the knob
            var tuning = UiKit.LabelPx("TuningLabel", row, "TUNING · 돌리기", 22, Hex("#b4b9bd"), TextAnchor.MiddleRight);
            UiKit.At(tuning.rectTransform, FaceW - 330, 4, 240, 60);
            tuning.horizontalOverflow = HorizontalWrapMode.Overflow;
            var knobArt = MinigameArt.Plate("radio_knob");
            _knob = UiKit.Box("Knob", row, knobArt ? Color.white : Hex("#45494d"), raycast: true);
            _knobRt = _knob.rectTransform;
            _knobRt.anchorMin = _knobRt.anchorMax = new Vector2(0, 1);
            _knobRt.pivot = new Vector2(0.5f, 0.5f);
            _knobRt.anchoredPosition = new Vector2(FaceW - 40, -34);
            _knobRt.sizeDelta = knobArt ? new Vector2(84, 84) : new Vector2(64, 64);
            if (knobArt) { _knob.sprite = knobArt; _knob.preserveAspect = true; }
            else
            {
                var rim = UiKit.Box("Cap", _knobRt, Hex("#2d3033")).rectTransform; UiKit.Fill(rim, 7, 7);
                var mark = UiKit.Box("Mark", _knobRt, UiKit.Amber).rectTransform;
                mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 1); mark.pivot = new Vector2(0.5f, 1);
                mark.anchoredPosition = new Vector2(0, -5); mark.sizeDelta = new Vector2(4, 16);
            }
            var knobInput = _knob.gameObject.AddComponent<RadioKnobInput>();
            knobInput.Scroll = up => { _t.Wheel(up); Render(); };
            knobInput.Down = _ => _t.KnobDown();
            knobInput.Turn = d => { _t.KnobTurn(d); Render(); };
            knobInput.Up = () => { _t.KnobUp(); Render(); };

            // Status (with the battery-loading bar just after its words), under the radio
            _statusRow = UiKit.Rect("StatusRow", left);
            _status = UiKit.LabelPx("Status", _statusRow, "", Readability.Body, Hex("#ffd58a"), TextAnchor.MiddleLeft);
            UiKit.Fill(_status.rectTransform);
            _status.horizontalOverflow = HorizontalWrapMode.Overflow; // one line; the bar moves along after it
            UiKit.Height(_statusRow, Mathf.Ceil(_status.fontSize * Readability.LineHeightEm) + 12);
            _loadTrack = UiKit.Box("LoadTrack", _statusRow, Ghost);
            var lt = _loadTrack.rectTransform;
            lt.anchorMin = lt.anchorMax = lt.pivot = new Vector2(0, 0.5f);
            lt.sizeDelta = new Vector2(180, 10); lt.anchoredPosition = new Vector2(380, 0);
            _loadFill = UiKit.Box("Fill", _loadTrack.transform, UiKit.Amber);
            _loadFill.rectTransform.anchorMin = Vector2.zero; _loadFill.rectTransform.anchorMax = new Vector2(0, 1);
            _loadFill.rectTransform.offsetMin = _loadFill.rectTransform.offsetMax = Vector2.zero;

            // the right column: what is heard now, then everything heard (it takes the rest), the keys and the way out
            var right = UiKit.Rect("Right", win);
            UiKit.At(right, RightX, ColTop, RightW, ColBottom - ColTop);
            var rv = Stack(right, 12);
            rv.childForceExpandHeight = false;

            var cap = UiKit.Box("Caption", right, new Color(0, 0, 0, 0.45f));
            cap.sprite = HudDraw.RoundedSprite; cap.type = Image.Type.Sliced;
            var cv = Stack(cap.rectTransform, 8);
            cv.padding = new RectOffset(20, 20, 16, 18);
            cap.gameObject.AddComponent<LayoutElement>().minHeight = 150; // room for two lines before anything is heard
            _capWho = UiKit.LabelPx("Who", cap.transform, "", Readability.Small, UiKit.Dim);
            _capText = UiKit.LabelPx("Text", cap.transform, "", Readability.Read, UiKit.Ink);

            UiKit.LabelPx("SubHead", right, "들은 내용", Readability.Heading - 2, UiKit.Ink, style: FontStyle.Bold);
            var trBox = UiKit.Rect("TranscriptBox", right);
            var tle = trBox.gameObject.AddComponent<LayoutElement>();
            tle.minHeight = 140; tle.flexibleHeight = 1;
            _transcript = UiKit.ScrollList("Transcript", trBox, 8);
            _transcriptScroll = trBox.GetComponentInChildren<ScrollRect>();

            // Footer: the keys (muted) and the primary way out
            UiKit.LabelPx("Keys", right, RadioLogic.KeysHint, Readability.Meta, UiKit.Dim);
            var offRow = UiKit.Rect("OffRow", right);
            UiKit.Height(offRow, 64);
            var off = UiKit.ButtonPx("Off", offRow, _t.OffLabel, Readability.Button, PrimaryBg, PrimaryFg);
            var ort = (RectTransform)off.transform;
            ort.anchorMin = ort.anchorMax = ort.pivot = new Vector2(1, 0.5f);
            ort.anchoredPosition = Vector2.zero; ort.sizeDelta = new Vector2(280, 64);
            off.onClick.AddListener(Close);

            // Buttons: no arrow-key navigation (arrows tune the dial), Enter/Space still press the selected one.
            foreach (var b in Window.GetComponentsInChildren<Button>(true)) b.navigation = new Navigation { mode = Navigation.Mode.None };

            foreach (var b in Window.GetComponentsInChildren<Button>(true)) PressFeel.On(b);
            if (_sound) _static = RadioStatic.Create(Root);

            // after the bench it opens already playing: the power button is then "끄기", so it is not pre-selected
            if (_t.Begin() == 0 && !_t.Power) SelectPower();
            _loadStart = Time.unscaledTime;
            Render();
        }

        void BuildDial()
        {
            const float dw = 720, dh = 112;
            _dialBg = UiKit.Box("Bg", _dialArea, Hex("#2a2927"), raycast: true); // takes the wheel
            UiKit.At(_dialBg.rectTransform, 0, 0, dw, dh);
            _glow = UiKit.Box("Glow", _dialArea, new Color(1f, 0.78f, 0.43f, 0.16f));
            UiKit.At(_glow.rectTransform, 0, 8, 160, dh - 16);
            for (int i = 0; i <= 40; i++)
            {
                double f = 88 + i * 0.5;
                float x = (float)RadioLogic.DialX(f, dw);
                bool major = i % 4 == 0, mid = i % 2 == 0;
                var tick = UiKit.Box("Tick", _dialArea, Color.white);
                UiKit.At(tick.rectTransform, x - 1, 16, 2, major ? 24 : mid ? 15 : 8);
                _tickInk.Add(tick);
                if (major)
                {
                    // numerals on the dial: print (the dial is drawn x1.27, the body x0.85: 19 here is about 20.5 on screen)
                    var l = UiKit.Print("Num", _dialArea, RadioLogic.FreqText(f), 19, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                    UiKit.At(l.rectTransform, x - 40, 42, 80, 30);
                    l.horizontalOverflow = HorizontalWrapMode.Overflow;
                    _tickInk.Add(l);
                }
            }
            var fm = UiKit.Print("FM", _dialArea, "FM", 16, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.At(fm.rectTransform, 8, 84, 60, 24); _tickInk.Add(fm);
            var mhz = UiKit.Print("MHz", _dialArea, "MHz", 16, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.At(mhz.rectTransform, dw - 68, 84, 60, 24); _tickInk.Add(mhz);
            fm.horizontalOverflow = mhz.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.At(UiKit.Box("Base", _dialArea, new Color(1, 1, 1, 0.12f)).rectTransform, 30, 81, dw - 60, 2);
            _needle = UiKit.Box("Needle", _dialArea, Needle);
            UiKit.At(_needle.rectTransform, 0, 8, 3, dh - 16);
            UiKit.At(UiKit.Box("Glass", _dialArea, new Color(1, 1, 1, 0.07f)).rectTransform, 0, 0, dw, dh * 0.45f);
        }

        void Help()
        {
            Clear(_help);
            if (_t.Mode != "guided" && _t.Mode != "hint") return;
            if (_t.Mode == "hint")
            {
                var holder = UiKit.Rect("ToggleRow", _help);
                var b = UiKit.ButtonPx("HintToggle", holder, _helpOpen ? "힌트 닫기" : "힌트 보기", Readability.Button, Ghost, UiKit.Ink);
                // as wide and tall as its label at the 글자 크기 (24 px, the button size)
                var bl = b.GetComponentInChildren<Text>();
                float bw = Mathf.Max(190, Mathf.Ceil(bl.preferredWidth) + 44), bh = Mathf.Max(48, Mathf.Ceil(bl.preferredHeight) + 18);
                UiKit.Height(holder, bh);
                UiKit.At((RectTransform)b.transform, 0, 0, bw, bh);
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => { _helpOpen = !_helpOpen; Help(); });
                PressFeel.On(b); // rebuilt on every toggle: the new button keeps the radio's press feel
            }
            if (!_helpOpen) return;
            // the hint: the step at body size, the why under it muted; the box takes their wrapped height
            var lines = _t.HelpLines();
            var box = UiKit.Box("Note", _help, new Color(0.24f, 0.78f, 0.71f, 0.08f)).rectTransform;
            var nv = Stack(box, 4);
            nv.padding = new RectOffset(22, 18, 12, 14);
            var edge = UiKit.Box("Edge", box, UiKit.Teal).rectTransform;
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            edge.anchorMin = Vector2.zero; edge.anchorMax = new Vector2(0, 1); edge.pivot = new Vector2(0, 0.5f);
            edge.offsetMin = Vector2.zero; edge.offsetMax = new Vector2(3, 0);
            UiKit.LabelPx("Text", box, lines[0], Readability.Body, UiKit.Ink);
            UiKit.LabelPx("Why", box, lines[1], Readability.Small, UiKit.Dim);
        }

        /// <summary>A vertical stack on rt whose children take their preferred (wrapped) heights and the full width.</summary>
        static VerticalLayoutGroup Stack(RectTransform rt, float spacing)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childControlWidth = true; v.childForceExpandWidth = true;
            v.childControlHeight = true; v.childForceExpandHeight = false;
            return v;
        }

        void SelectPower()
        {
            if (_powerBtn && EventSystem.current) EventSystem.current.SetSelectedGameObject(_powerBtn.gameObject);
        }

        // ---------- render ----------

        void Render()
        {
            if (_t == null || _t.Closed) return;
            bool on = _t.Power;
            _readout.text = _t.Readout;
            // the unit sits just after the number (its width grows with 글자 크기)
            float ux = 34f + Mathf.Ceil(_readout.preferredWidth) + 10f;
            if (!Mathf.Approximately(_unit.rectTransform.anchoredPosition.x, ux)) _unit.rectTransform.anchoredPosition = new Vector2(ux, _unit.rectTransform.anchoredPosition.y);
            _led.color = on ? Hex("#ff5a3c") : Hex("#3b1a14");
            for (int i = 0; i < _bars.Count; i++) _bars[i].color = _t.BarOn(i) ? AmberLcd : new Color(1f, 0.78f, 0.38f, 0.2f);
            _sigText.text = _t.SignalText;
            _powerText.text = _t.PowerLabel;
            _antText.text = _t.AntennaLabel;
            _knobRt.localEulerAngles = new Vector3(0, 0, -(float)_t.KnobDegrees); // clockwise as in the original

            // dial
            _dialBg.color = on ? Hex("#5a4113") : Hex("#2a2927");
            var ink = on ? Hex("#ffd79a") : Hex("#77736c");
            foreach (var g in _tickInk) g.color = ink;
            float nx = (float)RadioLogic.DialX(_t.Freq, 720);
            _needle.rectTransform.anchoredPosition = new Vector2(nx - 1.5f, -8);
            _needle.color = on ? Hex("#ff5a3c") : Needle;
            _glow.gameObject.SetActive(on);
            _glow.rectTransform.anchoredPosition = new Vector2(nx - 80, -8);

            // status + caption
            _status.text = _t.Status;
            PlaceLoadTrack();
            var who = _t.CaptionName == "" ? "" : $"<b>{_t.CaptionName}</b>";
            if (_t.CaptionPill != null)
            {
                var (icon, text) = RadioLogic.Pill(_t.CaptionPill);
                var col = _t.CaptionPill == "official" ? "#3cc6b5" : "#b9c0c3";
                who += $"   <color={col}>{icon} {text}</color>";
            }
            _capWho.text = who;
            _capText.text = _t.CaptionText;
            Feel(on);
            NotifySignal();
        }

        /// <summary>The knob's detents, the lock-on beat, and the static's mix (RadioStatic).</summary>
        void Feel(bool on)
        {
            // a click per 0.1 MHz the needle passes (not one per frame of a drag)
            double step = Math.Round(_t.Freq * 10);
            if (on && !double.IsNaN(_lastDetent) && step != _lastDetent) TactileAudio.Play(TactileAudio.Detent, 0.35f, 0.9f + (float)(step % 3) * 0.05f);
            _lastDetent = step;
            bool locked = on && _t.Clarity >= RadioLogic.Lock;
            if (locked && !_locked) { UiSound.Play("confirm"); _lockFlash = Time.unscaledTime; }
            _locked = locked;
            if (_static)
            {
                _static.On = on && !_t.Closed;
                _static.Clarity = (float)_t.Clarity;
                double best = 99;
                foreach (var st in _t.Options.Stations) best = Math.Min(best, Math.Abs(st.Freq - _t.Freq));
                _static.Offset = (float)best;
                _static.Station = _t.Current != null;
            }
        }

        /// <summary>
        /// The battery-loading bar sits just after the status sentence, so a larger 글자 크기 pushes it along instead of
        /// drawing it over the end of the words.
        /// </summary>
        void PlaceLoadTrack()
        {
            bool loading = _t.LoadingSeconds > 0;
            _loadTrack.gameObject.SetActive(loading);
            if (!loading) return;
            float x = Mathf.Min(Mathf.Ceil(_status.preferredWidth) + 12f, LeftW - 180f);
            var rt = _loadTrack.rectTransform;
            if (!Mathf.Approximately(rt.anchoredPosition.x, x)) rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        void NotifySignal()
        {
            try { _onSignal?.Invoke(_t.SignalValue); } catch (Exception e) { Debug.LogWarning($"[Radio] onSignal: {e.Message}"); } // audio is optional
        }

        void AddTranscriptRow(RadioHeard h)
        {
            // a row: the line (its station's frequency first, small and amber) beside its 메모 button; both take their
            // real sizes, so a long line wraps and the button grows with 글자 크기 instead of covering the words
            var row = UiKit.Box("Line", _transcript, UiKit.Row);
            var fit = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            fit.padding = new RectOffset(16, 10, 10, 10); fit.spacing = 14;
            fit.childAlignment = TextAnchor.MiddleLeft;
            fit.childControlWidth = true; fit.childForceExpandWidth = false;
            fit.childControlHeight = true; fit.childForceExpandHeight = false;
            var line = UiKit.LabelPx("Text", row.transform, $"<size={AiOn.Settings.SettingsMath.Scaled(Readability.Meta + 1, TextScaler.Scale)}><color=#ffc861>{RadioLogic.FreqText(h.Station.Freq)}MHz</color></size>   {h.Text}", Readability.Body, UiKit.Ink);
            line.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var memo = UiKit.ButtonPx("Memo", row.transform, "✎ 메모", Readability.Small, Ghost, UiKit.Ink);
            memo.navigation = new Navigation { mode = Navigation.Mode.None };
            PressFeel.On(memo);
            var label = memo.GetComponentInChildren<Text>();
            var mle = memo.gameObject.AddComponent<LayoutElement>();
            mle.minWidth = mle.preferredWidth = Mathf.Ceil(label.fontSize * 5f) + 32; // "✓ 메모함" and its padding
            mle.minHeight = mle.preferredHeight = Mathf.Max(44, Mathf.Ceil(label.fontSize * 1.2f) + 12);
            var bg = memo.GetComponent<Image>();
            memo.onClick.AddListener(() =>
            {
                if (_t.Closed) return;
                bool kept = _t.ToggleNote(h);
                label.text = kept ? "✓ 메모함" : "✎ 메모";
                bg.color = kept ? new Color(0.95f, 0.7f, 0.24f, 0.22f) : Ghost;
            });
            _scrollDown = true;
        }

        void DrawWave()
        {
            bool on = _t.Power;
            float t = Time.unscaledTime;
            for (int i = 0; i < _waveDots.Count; i++)
            {
                var d = _waveDots[i];
                if (!on) { if (d.enabled) d.enabled = false; continue; }
                d.enabled = true;
                double x = i * 6 * (360.0 / WaveW); // the original's 360px wave, stretched
                double off = RadioLogic.WaveOffset(x, t, _t.Clarity, _t.Current != null, WaveH, _noise.NextDouble() * 2 - 1);
                var rt = d.rectTransform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -(WaveH / 2 + (float)off) + 1);
            }
        }

        // ---------- frame ----------

        protected override void Update()
        {
            base.Update();
            if (_t == null || _t.Closed) return;
            bool wasReady = _t.CanPower;
            var heard = _t.Tick(Time.unscaledDeltaTime);
            if (heard != null) AddTranscriptRow(heard);
            if (!wasReady && _t.CanPower) SelectPower();
            if (_t.LoadingSeconds > 0)
                _loadFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((Time.unscaledTime - _loadStart) / (float)_t.LoadingSeconds), 1);
            _status.text = _t.Status;
            PlaceLoadTrack();
            _capText.text = _t.CaptionText;
            DrawWave();
            if (_t.Power)
            {
                // the LED flares as a station locks in, then glows with the signal
                float flash = Mathf.Clamp01(1f - (Time.unscaledTime - _lockFlash) / 0.6f);
                float lit = 0.6f + 0.4f * (float)_t.Clarity;
                var glow = Hex("#ff5a3c");
                _led.color = Color.Lerp(new Color(glow.r * lit, glow.g * lit, glow.b * lit, 1f), new Color(1f, 0.85f, 0.6f), flash);
            }
            if (_static) { _static.Clarity = (float)_t.Clarity; _static.On = _t.Power && !_t.Closed; }
            if (_scrollDown && _transcriptScroll)
            {
                Canvas.ForceUpdateCanvases();
                _transcriptScroll.verticalNormalizedPosition = 0;
                _scrollDown = false;
            }
            Keys();
        }

        void Keys()
        {
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb == null || !_t.Power) return;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            double fine = RadioTuner.ArrowStep(shift);
            if (kb.rightArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) _t.Nudge(fine);
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) _t.Nudge(-fine);
            else if (kb.pageUpKey.wasPressedThisFrame) _t.Nudge(1);
            else if (kb.pageDownKey.wasPressedThisFrame) _t.Nudge(-1);
            else if (kb.homeKey.wasPressedThisFrame) _t.SetFreq(RadioLogic.Min);
            else if (kb.endKey.wasPressedThisFrame) _t.SetFreq(RadioLogic.Max);
            else return;
            Render();
        }

        void Close()
        {
            if (_t.Closed) return;
            var result = _t.Result();
            _t.Close();
            if (_static) _static.On = false;
            try { _onSignal?.Invoke(null); } catch (Exception e) { Debug.LogWarning($"[Radio] onSignal: {e.Message}"); }
            Finish(result);
        }

        /// <summary>Esc switches it off and returns what was heard, like '라디오 끄기'.</summary>
        protected override object EscapeResult()
        {
            if (_t == null) return null;
            var result = _t.Result();
            if (!_t.Closed)
            {
                _t.Close();
                try { _onSignal?.Invoke(null); } catch (Exception e) { Debug.LogWarning($"[Radio] onSignal: {e.Message}"); }
            }
            return result;
        }
    }

    /// <summary>Pointer input for the tuning knob and the dial: drag round the centre (clockwise positive radians) and scroll.</summary>
    public class RadioKnobInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IScrollHandler
    {
        public Func<PointerEventData, bool> Down;
        public Action<double> Turn;
        public Action Up;
        public Action<bool> Scroll;
        float? _angle;

        float AngleOf(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var p);
            var rt = (RectTransform)transform;
            var c = rt.rect.center;
            return Mathf.Atan2(-(p.y - c.y), p.x - c.x); // screen-down positive, like the browser's clientY
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Down == null || !Down(e)) return;
            // Measure against the parent so the knob's own rotation does not feed back into the angle.
            _angle = ParentAngle(e);
        }

        float ParentAngle(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            if (!parent) return AngleOf(e);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out var p);
            Vector2 c = rt.localPosition;
            return Mathf.Atan2(-(p.y - c.y), p.x - c.x);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_angle == null) return;
            float a = ParentAngle(e);
            double d = a - _angle.Value;
            _angle = a;
            Turn?.Invoke(d);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_angle == null) return;
            _angle = null;
            Up?.Invoke();
        }

        public void OnScroll(PointerEventData e)
        {
            if (Scroll == null || e.scrollDelta.y == 0) return;
            Scroll(e.scrollDelta.y > 0);
        }
    }
}
