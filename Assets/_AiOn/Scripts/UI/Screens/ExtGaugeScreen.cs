using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Story;
using AiOn.UI.Studio.Polish;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// 1장 소화기 점검 ("extgauge", competition upgrade): the corridor extinguisher's pressure gauge up close. Read where the
    /// needle sits (green band = normal, fact ext_gauge; red or yellow = replace, ext_gauge_bad), then decide: tell the
    /// management office (ext_manage) or leave it. Keys: 1-3 pick, Esc leaves without checking ({}).
    /// Options { needle, profile, reduceMotion, facts { id: { text, source } } } -> { answer, action, needle }.
    /// Rules: <see cref="ExtinguisherCheck"/>.
    /// Competition polish (minigames-a): the gauge picture comes in from arm's length and fades up; a click on the dial
    /// (or T) leans closer and knocks the glass (a tick, the needle wobbling back onto the same reading); reduce motion
    /// keeps the view still.
    /// </summary>
    public class ExtGaugeScreen : UiScreen
    {
        JObject _o;
        double _needle;
        string _answer;
        RectTransform _right;
        readonly List<Button> _choices = new();
        AiOn.Settings.HostSettings _speech;
        bool _lowVision, _reduce;
        AiOn.UI.Studio.GaugeStudio _studio;
        AudioSource _tapSrc;
        Text _tapHint;

        public static async Task<JToken> Open(JObject options)
        {
            var r = await Show<ExtGaugeScreen>(s => s._o = options ?? new JObject(), Layout.WinW, Layout.WinH);
            return r as JToken ?? new JObject();
        }

        /// <summary>
        /// The window's grid in window pixels (top-left origin): the dial on the left, the answer column on the right,
        /// Readability.PadMax (40) at every edge. Kept as numbers so an EditMode test can hold the column inside the
        /// window (the final readability pass widened the column to 780 but left the window at 1400, so the column ran
        /// 60 px past the panel's right edge).
        /// </summary>
        public static class Layout
        {
            public const float WinW = 1500, WinH = 860, Margin = Readability.PadMax;
            public const float DialX = Margin, DialY = 140, DialW = 600, DialH = 560;
            /// <summary>The right column: 780 wide holds about 31 Hangul a line at 25 px.</summary>
            public const float ColX = DialX + DialW + Margin, ColY = DialY, ColW = WinW - ColX - Margin, ColH = WinH - ColY - Margin;
            /// <summary>The heading block spans the window between its margins.</summary>
            public const float HeadW = WinW - 2 * Margin;
        }

        public static void Register(UnityStoryHost host) => host.Screens[ExtinguisherCheck.Screen] = Open;

        protected override object EscapeResult() => new JObject();

        string Fact(string id) => EasyKorean.Of(_o?["facts"]?[id]?["text"]?.ToString()); // 쉬운 한국어
        string Source(string id) => _o?["facts"]?[id]?["source"]?.ToString();

        protected override void Build()
        {
            _needle = _o["needle"] != null && (_o["needle"].Type == JTokenType.Float || _o["needle"].Type == JTokenType.Integer) ? (double)_o["needle"] : ExtinguisherCheck.CorridorNeedle;
            _lowVision = _o["profile"]?.ToString() == "lowvision";
            _reduce = _o["reduceMotion"]?.Type == JTokenType.Boolean && (bool)_o["reduceMotion"];
            // the heading block (Readability): a muted eyebrow and the title, with room under it for 글자 크기 150%
            UiKit.At(UiKit.LabelPx("Kicker", Window, "소화기 점검 · 3층 복도 옥내소화전 옆", Readability.Small, UiKit.Dim).rectTransform, Layout.Margin, 22, Layout.HeadW, 36);
            UiKit.At(UiKit.LabelPx("Title", Window, "압력계를 봅니다", Readability.Title, UiKit.Ink, style: FontStyle.Bold).rectTransform, Layout.Margin, 56, Layout.HeadW, 72);

            var dial = UiKit.Box("Dial", Window, new Color(0.1f, 0.11f, 0.12f)).rectTransform;
            UiKit.At(dial, Layout.DialX, Layout.DialY, Layout.DialW, Layout.DialH);
            // the extinguisher itself, close up at its gauge (UI/Studio/GaugeStudio); the flat dial if the model is missing
            _studio = AiOn.UI.Studio.GaugeStudio.Create(this, AiOn.UI.Studio.MiniStudio.PixelsFor(Root.GetComponent<Canvas>(), new Vector2(600, 560)), _needle, _lowVision, _reduce);
            if (_studio)
            {
                dial.gameObject.AddComponent<RectMask2D>();
                var view = _studio.Studio.Show(dial);
                StudioReveal.On(view, _reduce, 0.7f, 0.1f);
                // the dial is touchable: a click leans closer and knocks the glass
                view.raycastTarget = true;
                var et = view.gameObject.AddComponent<EventTrigger>();
                var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                click.callback.AddListener(_ => Tap());
                et.triggers.Add(click);
                _tapSrc = gameObject.AddComponent<AudioSource>();
                _tapSrc.playOnAwake = false; _tapSrc.spatialBlend = 0; _tapSrc.ignoreListenerPause = true;
                _tapSrc.volume = 0.6f * AiOn.Settings.AudioBus.Ui;
                // plates of 0.9 under the words over the picture (Readability.PlateAlpha), each tall enough for 글자 크기 150%
                var top = UiKit.Box("CaptionPlate", dial, new Color(0.02f, 0.03f, 0.04f, Readability.PlateAlpha)).rectTransform;
                UiKit.At(top, 0, 0, 600, 64);
                var bottom = UiKit.Box("LegendPlate", dial, new Color(0.02f, 0.03f, 0.04f, Readability.PlateAlpha)).rectTransform;
                UiKit.At(bottom, 0, 496, 600, 64);
                UiKit.Fill(UiKit.LabelPx("Caption", top, "압력계 (소화기 손잡이 옆)", Readability.Small, UiKit.Ink, TextAnchor.MiddleCenter).rectTransform, 16, 2);
                UiKit.Fill(UiKit.LabelPx("Legend", bottom, Legend, Readability.Small, UiKit.Ink, TextAnchor.MiddleCenter).rectTransform, 16, 2);
                _tapHint = UiKit.LabelPx("TapHint", Window, "압력계를 클릭(T)하면 더 가까이 봅니다", Readability.Meta, UiKit.Dim, TextAnchor.UpperCenter);
                UiKit.At(_tapHint.rectTransform, 40, 712, 600, 72);
                BuildRight();
                Read();
                return;
            }
            var face = UiKit.Box("Face", dial, Color.white);
            face.sprite = DialSprite();
            UiKit.At(face.rectTransform, 90, 60, 420, 420);
            var needle = UiKit.Box("Needle", face.rectTransform, new Color(0.08f, 0.08f, 0.09f)).rectTransform;
            needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f);
            needle.pivot = new Vector2(0.5f, 0f);
            needle.sizeDelta = new Vector2(8, 165);
            needle.anchoredPosition = Vector2.zero;
            needle.localRotation = Quaternion.Euler(0, 0, NeedleAngle(_needle));
            var hub = UiKit.Box("Hub", face.rectTransform, new Color(0.15f, 0.15f, 0.16f));
            hub.sprite = HudDraw.DiscSprite;
            var hr = hub.rectTransform; hr.anchorMin = hr.anchorMax = hr.pivot = new Vector2(0.5f, 0.5f); hr.sizeDelta = new Vector2(34, 34);
            UiKit.At(UiKit.LabelPx("Caption", dial, "압력계 (소화기 손잡이 옆)", Readability.Small, UiKit.Dim, TextAnchor.MiddleCenter).rectTransform, 0, 6, 600, 50);
            UiKit.At(UiKit.LabelPx("Legend", dial, Legend, Readability.Small, UiKit.Ink, TextAnchor.MiddleCenter).rectTransform, 0, 498, 600, 56);

            BuildRight();
            Read();
        }

        /// <summary>Needle 0..1 across a 240° dial (0 at the lower left, 1 at the lower right).</summary>
        static float NeedleAngle(double v) => 120f - 240f * Mathf.Clamp01((float)v);

        static Sprite _dial;

        static Sprite DialSprite()
        {
            if (_dial) return _dial;
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "GaugeDial" };
            var px = new Color32[n * n];
            Color32 rim = new(60, 64, 68, 255), paper = new(238, 236, 228, 255), clear = new(0, 0, 0, 0);
            Color32 yellow = new(242, 179, 61, 255), green = new(76, 195, 138, 255), red = new(230, 72, 73, 255);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f, r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                    Color32 c = clear;
                    if (r <= 1f) c = r > 0.93f ? rim : paper;
                    if (r > 0.62f && r < 0.86f)
                    {
                        // the angle from straight up, clockwise, mapped to the dial's 0..1 (−120°..+120°)
                        float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 up, + to the right
                        float v = (ang + 120f) / 240f;
                        if (v >= 0 && v <= 1)
                            c = v < ExtinguisherCheck.GreenFrom ? yellow : v <= ExtinguisherCheck.GreenTo ? green : red; // as the legend: left low, right high
                    }
                    px[y * n + x] = c;
                }
            t.SetPixels32(px); t.Apply();
            return _dial = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
        }

        const string Legend = "<color=#F2B33D>■</color> 낮음   <color=#4CC38A>■</color> 정상   <color=#E64849>■</color> 높음";

        /// <summary>
        /// The right column (Readability): a scrolling stack whose blocks take their wrapped height, so a long fact, 쉬운
        /// 한국어 or 글자 크기 150% push the next block down (and scroll) instead of running over it. It sits inside the
        /// 1500 x 860 window (<see cref="Layout"/>): x 680..1460, y 140..820, 780 wide (about 31 Hangul a line at 25 px).
        /// </summary>
        void BuildRight()
        {
            var box = UiKit.Rect("Right", Window);
            UiKit.At(box, Layout.ColX, Layout.ColY, Layout.ColW, Layout.ColH);
            _right = UiKit.ScrollList("Flow", box, Readability.Gap);
            _right.parent.GetComponent<Image>().color = Color.clear; // no tint: the window's own panel
            _right.offsetMin = Vector2.zero; _right.offsetMax = new Vector2(-8, 0);
        }

        Text Para(string rich, int size, Color color, FontStyle style = FontStyle.Normal)
            => UiKit.LabelPx("P", _right, rich, size, color, TextAnchor.UpperLeft, style);

        /// <summary>Extra air between groups (the stack's own gap is Readability.Gap).</summary>
        void Gap(float h) => UiKit.Height(UiKit.Rect("Gap", _right), h);

        /// <summary>A fact on its own soft plate: the words, then the source under them, muted.</summary>
        void FactBlock(string text, string source, int size)
        {
            var plate = UiKit.Box("Fact", _right, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.1f));
            plate.sprite = HudDraw.RoundedSprite; plate.type = Image.Type.Sliced;
            var v = plate.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(20, 20, 14, 16); v.spacing = 6;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            UiKit.LabelPx("Text", plate.transform, text, size, UiKit.Ink);
            if (!string.IsNullOrEmpty(source)) UiKit.LabelPx("Source", plate.transform, "— " + source, Readability.Meta, UiKit.Dim);
        }

        Button Choice(string label, System.Action onClick)
        {
            var b = UiKit.ButtonPx("Choice", _right, $"{_choices.Count + 1}. {label}", Readability.Button, ScreenDecor.Over(UiKit.Panel, Color.white, 0.08f), UiKit.Ink);
            b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            // the button takes its label's wrapped height (64 at least): a long choice at 150% grows instead of spilling
            var v = b.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(24, 24, 14, 14); v.childAlignment = TextAnchor.MiddleLeft;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            b.gameObject.AddComponent<LayoutElement>().minHeight = 64;
            b.onClick.AddListener(() => onClick());
            _choices.Add(b);
            return b;
        }

        void Say(string text)
        {
            if (!_lowVision || string.IsNullOrEmpty(text)) return;
            if (!_speech) _speech = Object.FindFirstObjectByType<AiOn.Settings.HostSettings>();
            if (_speech) _speech.Speak(text);
        }

        void Read()
        {
            Clear(_right); _choices.Clear();
            Para("압력계 바늘이 어디에 있나요?", Readability.Heading, UiKit.Ink, FontStyle.Bold);
            Para("오래된 소화기는 겉보기에 멀쩡해도 압력이 빠져 있을 수 있습니다.", Readability.Body, UiKit.Dim);
            Gap(Readability.Gap);
            foreach (var (id, label) in ExtinguisherCheck.Readings)
            {
                var pick = id;
                Choice(label, () => Answer(pick));
            }
            Say("압력계 바늘이 어디에 있나요? 1, 녹색 구간 안. 2, 녹색보다 왼쪽. 3, 녹색보다 오른쪽. " + (_lowVision ? "바늘은 녹색보다 조금 왼쪽에 있습니다." : ""));
        }

        void Answer(string id)
        {
            _answer = id;
            Clear(_right); _choices.Clear();
            bool ok = id == ExtinguisherCheck.Zone(_needle);
            var fb = ExtinguisherCheck.ReadingFeedback(id, _needle);
            // a stack: each block takes its wrapped height, so a long fact or 글자 크기 150% pushes the rest down (and scrolls)
            Para((ok ? "<color=#4CC38A>✓</color> " : "<color=#F2B33D>△</color> ") + fb, Readability.Read + 1, UiKit.Ink, FontStyle.Bold);
            foreach (var f in new[] { "ext_gauge", "ext_gauge_bad" })
            {
                var text = Fact(f);
                if (string.IsNullOrEmpty(text)) continue;
                FactBlock(text, Source(f), Readability.Body + 2);
            }
            Gap(Readability.Gap);
            Para("어떻게 할까?", Readability.Heading, UiKit.Ink, FontStyle.Bold);
            var manage = Fact("ext_manage");
            if (!string.IsNullOrEmpty(manage)) FactBlock(manage, Source("ext_manage"), Readability.Body);
            foreach (var (aid, label) in ExtinguisherCheck.Actions)
            {
                var pick = aid;
                Choice(label, () => Finish(new JObject { ["answer"] = _answer, ["action"] = pick, ["needle"] = _needle }));
            }
            Say(fb + " 어떻게 할까? 1, 관리사무소에 알려 교체를 부탁한다. 2, 일단 그대로 둔다.");
        }

        /// <summary>Leans closer (or back) and knocks the glass: a tick, and the needle settles back on the same reading.</summary>
        void Tap()
        {
            if (!_studio) return;
            bool close = _studio.Tap();
            if (_tapSrc && !(_o["profile"]?.ToString() == "deaf")) { _tapSrc.pitch = Random.Range(0.94f, 1.06f); _tapSrc.PlayOneShot(PolishAudio.GlassTap()); }
            if (_tapHint) _tapHint.text = close ? "다시 클릭(T)하면 처음 거리로" : "압력계를 클릭(T)하면 더 가까이 봅니다";
        }

        static readonly Key[] NumberKeys = { Key.Digit1, Key.Digit2, Key.Digit3 };

        protected override void Update()
        {
            base.Update();
            var kb = Keyboard.current;
            if (kb == null || Time.unscaledTime - OpenedAt < 0.25f) return;
            if (kb.tKey.wasPressedThisFrame) { Tap(); return; }
            for (int i = 0; i < NumberKeys.Length && i < _choices.Count; i++)
                if (kb[NumberKeys[i]].wasPressedThisFrame) { _choices[i].onClick.Invoke(); return; }
        }
    }
}
