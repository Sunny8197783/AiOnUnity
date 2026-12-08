// The CPR rhythm minigame (competition upgrade, 2장 대피소). Left: the patient seen from where 정민 kneels, with the
// first-person hands drawn as UI (no body animation), the beat ring and the depth meter; right: the step, the choices,
// the quality gauge (what the rescuer *feels*), the swap and AED buttons. Pages: 조작 안내 -> 반응 확인 -> 도움 요청 ->
// 호흡 확인 -> 가슴압박 (with the AED inside) -> 구급대 인계 -> 돌아보기 (the true quality curve over the gauge).
//
// Timing: the beat grid and every press are on AudioSettings.dspTime (estimated between audio buffer updates with the
// unscaled real time), never Time.time, so DecisionMoment or a time scale cannot slow it; a hitch or a pause shifts the
// clock instead of counting as missed beats. The metronome is our own procedural click scheduled with PlayScheduled.
// The rules live in AiOn.Game.CprLogic; this class only draws and forwards input. Returns CprResult.ToJson(curve: true).
//
// Competition polish (minigames-a): the picture fades up out of the dark and its camera moves with the story (his face
// for 반응 확인, low along the chest for 호흡 확인, onto the hands for the presses, a crane up at the handover); each
// press is heard as the chest giving (a soft thump) and a coach's "하" marks the count-in and every tenth press
// (1, 11, 21..., scheduled on the same dsp grid as the click); the count number punches on the beat; a timing strip under the
// picture shows where each press landed against the beat (빠름 / 늦음) and an off-beat press flashes the edge amber;
// the AED talks in its own sounds (the prompt chime, the analysis hum, the charging whine and the ready alarm until the
// shock button is pressed, the discharge with a moment's dip of the picture). Deaf: no sounds (the steps are on
// screen); reduce motion: no punch, no camera moves, no dip. Rules, timings and texts are unchanged.
//
// The AED by hand (hands-on stream "aed"): with the rendered set, the AED's steps are done on the unit itself
// (UI/HandsOn/AedCprControls over CprStudio's AedRig; the rules in CprLogic.UseAedHands): the real power button, the pads
// dragged onto the chest, the wipe and the separate connector on the later ladder stages, the clear call and the
// flashing shock button. The side button then operates the control in focus, a second one makes the clear call, and the
// hands-on fact (ho_aed_*) behind each AED line is shown under it. Without the set (EditMode, models absent) the old
// one-button path is unchanged.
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
    public class CprScreen : UiScreen
    {
        public const string Name = "cpr";

        public static void Register(UnityStoryHost host) => host.Screens[Name] = Open;

        /// <summary>ui.cpr({ stage, profile, reduceMotion, demo, facts: { id: { text, source } } }) -> CprResult json.</summary>
        public static async Task<JToken> Open(JObject o)
        {
            CprScreen me = null;
            var r = await Show<CprScreen>(s => { s._o = o ?? new JObject(); me = s; }, W, H);
            if (r is JToken t) return t;
            return me != null && me.L != null ? me.L.Result().ToJson(true) : new JObject();
        }

        enum Page { Intro, Steps, Compress, Handover, Debrief }

        JObject _o;
        CprLogic L;
        Page _page;
        string _profile;
        bool _reduce, _wide, _oneButton, _vibrate, _deaf, _lowVision, _demo;

        // Readability: 60 px taller than before for the heading block and a side column that holds the compress page at
        // 글자 크기 100% without scrolling (larger sizes scroll the side; the picture keeps its 820 x 776)
        const float W = 1720, H = 1000;
        const float Top = 136, SideX = 900, SideW = 780;
        static readonly Color Mat = new(0.2f, 0.26f, 0.3f, 1f);
        // the flat stage's floor: the 3D set's (ShelterSet) green epoxy, its saw-cut joints and the yellow floor tape
        static readonly Color EpoxyA = new(0.36f, 0.49f, 0.415f, 1f), EpoxyB = new(0.32f, 0.44f, 0.37f, 1f);
        static readonly Color FloorJoint = new(0.11f, 0.13f, 0.12f, 0.85f), FloorTape = new(0.92f, 0.74f, 0.16f, 1f);
        static readonly Color Shirt = new(0.42f, 0.47f, 0.52f, 1f);
        static readonly Color Skin = new(0.86f, 0.7f, 0.58f, 1f);
        static readonly Color Sleeve = new(0.24f, 0.33f, 0.4f, 1f);
        static readonly Color Ghost = new(1, 1, 1, 0.07f);
        static readonly Color Dark = new(0.04f, 0.08f, 0.08f);

        RectTransform _stage, _side;
        ScrollRect _sideScroll;
        Vector2 _handsBase;
        Image[] _sleeves;
        string _handsOf;
        static readonly Color NeighbourSleeve = new(0.2f, 0.36f, 0.72f, 1f);  // 파란 점퍼
        static readonly Color VolunteerSleeve = new(0.85f, 0.7f, 0.18f, 1f); // 노란 조끼 (the arms of a light top)
        RectTransform _hands, _ring, _point, _padA, _padB, _edge, _torso, _countPlate;
        Image _pointImg;
        float _overlayIn = 1f; // 0..1: the beat ring and the chest spot, waiting for the camera's move onto the hands to land

        /// <summary>The overlay's opacity for its fade-in progress (smoothstep: it settles in rather than switching on).</summary>
        public static float OverlayLevel(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
        Image _ringImg, _edgeImg, _depthFill, _gaugeFill, _beatDot;
        RectTransform _depthFillRt, _gaugeFillRt;
        Text _title, _kicker, _count, _feedback, _timer, _who, _hint, _aedLabel, _gaugeWord, _depthWord;
        Button _swap, _vague, _takeBack, _aedButton, _skip;
        Text _aedButtonText;
        // the AED by hand (null without the rendered set): the controls, the clear call's button, the fact line, the key line
        AiOn.UI.HandsOn.AedCprControls _aedHands;
        Button _clearButton;
        Text _aedFact, _keys;
        string _aedFactId, _shownAedAction, _shownHelper;
        readonly List<GameObject> _compressOnly = new();

        // clock
        double _origin, _paused, _lastDsp = -1, _dspAt, _realAt, _lastClock;
        // input
        bool _down, _mouseHold, _touchHold;
        // view state
        int _seenFeedback = -1, _seenPress = -1, _shownSecond = -1, _shownCount = -1;
        CprPhase _shownPhase = (CprPhase)(-1);
        float _press, _beatFlash;
        int _lastVisualBeat = int.MinValue, _schedBeat = int.MinValue;
        readonly AudioSource[] _src = new AudioSource[2]; // the metronome's two (scheduled clicks alternate)
        AudioSource _cueSrc;                               // the AED's tones: never stops a scheduled click
        readonly AudioSource[] _voice = new AudioSource[2]; // the count's syllables (scheduled like the clicks)
        AudioSource _thumpSrc, _loopSrc;                    // the presses heard; the AED's hum and ready alarm (looping)
        int _flip, _vflip;
        float _readyAt = -1f, _offFlash, _punch, _pressPrev;
        RawImage _view;
        StudioReveal _reveal;
        TimingStrip _strip;
        float _rumbleUntil;
        HostSettingsProxy _speech;

        // ---------------------------------------------------------------- build

        protected override object EscapeResult() => null; // it always ends with the paramedics taking over

        protected override void Build()
        {
            _profile = (string)_o["profile"] ?? "";
            _reduce = _o["reduceMotion"]?.Type == JTokenType.Boolean && (bool)_o["reduceMotion"];
            _deaf = _profile == "deaf";
            _lowVision = _profile == "lowvision";
            _demo = _o["demo"]?.Type == JTokenType.Boolean && (bool)_o["demo"];
            _wide = _profile.Length > 0 && _profile != "none";
            _oneButton = _profile == "mobility" || _profile == "wheelchair" || _profile == "guardian";
            _speech = new HostSettingsProxy();
            for (int i = 0; i < 2; i++)
            {
                _src[i] = gameObject.AddComponent<AudioSource>();
                _src[i].playOnAwake = false; _src[i].spatialBlend = 0; _src[i].ignoreListenerPause = true;
                _src[i].volume = 0.55f * AiOn.Settings.AudioBus.Ui;
            }
            _cueSrc = gameObject.AddComponent<AudioSource>();
            _cueSrc.playOnAwake = false; _cueSrc.spatialBlend = 0; _cueSrc.ignoreListenerPause = true;
            _cueSrc.volume = 0.55f * AiOn.Settings.AudioBus.Ui;
            for (int i = 0; i < 2; i++) _voice[i] = Source(0.42f);
            _thumpSrc = Source(0.5f);
            _loopSrc = Source(0.4f);
            _loopSrc.loop = true;
            _kicker = UiKit.LabelPx("Kicker", Window, CprText.Kicker, Readability.Small, UiKit.Dim);
            UiKit.At(_kicker.rectTransform, 40, 22, 900, 36);
            _title = UiKit.LabelPx("Title", Window, "", Readability.Title, UiKit.Ink, style: FontStyle.Bold);
            UiKit.At(_title.rectTransform, 40, 56, 1640, 72);
            _stage = UiKit.Rect("Stage", Window);
            UiKit.At(_stage, 40, Top, 820, 776);
            // the side: a stack whose blocks take their wrapped height (a long fact, 쉬운 한국어 or 글자 크기 150% push the
            // rest down and the column scrolls) instead of fixed rows the words ran out of; about 31 Hangul a line at 25 px
            var sideBox = UiKit.Rect("SideBox", Window);
            UiKit.At(sideBox, SideX, Top, SideW, H - 40 - Top);
            _side = UiKit.ScrollList("Side", sideBox, Readability.Gap);
            _side.parent.GetComponent<Image>().color = Color.clear;
            _side.offsetMin = Vector2.zero; _side.offsetMax = new Vector2(-8, 0);
            _sideScroll = sideBox.GetComponentInChildren<ScrollRect>();
            BuildStage();
            ShowIntro();
            _origin = RawClock();
        }

        AudioSource Source(float level)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = 0; a.ignoreListenerPause = true;
            a.volume = level * AiOn.Settings.AudioBus.Ui;
            return a;
        }

        static Image Rounded(string name, Transform parent, Color c)
        {
            var img = UiKit.Box(name, parent, c);
            img.sprite = HudDraw.RoundedSprite; img.type = Image.Type.Sliced;
            return img;
        }

        static Image Disc(string name, Transform parent, Color c, Sprite s = null)
        {
            var img = UiKit.Box(name, parent, c);
            img.sprite = s ? s : HudDraw.DiscSprite; img.preserveAspect = true;
            return img;
        }

        /// <summary>Placed by its centre (x right, y down from the parent's top-left), pivot in the middle so it scales and turns in place.</summary>
        static RectTransform Centered(RectTransform rt, float cx, float cy, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Where the hands go in the flat drawing: the lower half of the breastbone (the torso runs 200-640, the collar is at 214).</summary>
        const float ChestY = 330;

        /// <summary>The rendered set (UI/Studio/CprStudio: the Rocketbox grandfather and real arms); null falls back to the flat drawing.</summary>
        AiOn.UI.Studio.CprStudio _studio;
        float _chestX = 380, _chestY = ChestY;

        void BuildStage()
        {
            _stage.gameObject.AddComponent<RectMask2D>(); // the forearms run off the bottom edge
            _studio = AiOn.UI.Studio.CprStudio.Create(this, AiOn.UI.Studio.MiniStudio.PixelsFor(Root.GetComponent<Canvas>(), new Vector2(820, 776)), _reduce, _lowVision);
            if (_studio) BuildStudioStage(); else BuildFlatStage();
            BuildStageOverlay();
        }

        /// <summary>The rendered picture: the set's view under the overlay, the beat ring over the hands' spot as the camera sees it.</summary>
        void BuildStudioStage()
        {
            _view = _studio.Studio.Show(_stage);
            _reveal = StudioReveal.On(_view, _reduce); // the set fades up out of the dark as the window opens
            _studio.Frame(true, cut: true); // the overlay sits where the pressing framing shows his chest
            var v = _studio.ChestOnView;
            _studio.Frame(false, cut: true); // until someone presses: him alone, centred
            _chestX = v.x * 820; _chestY = (1 - v.y) * 776;
            _point = Centered(Disc("Point", _stage, new Color(1, 1, 1, 0.12f), HudDraw.RingSprite).rectTransform, _chestX, _chestY, 62, 62);
            _point.gameObject.SetActive(false); // placed for the pressing framing: shown with it
            _pointImg = _point.GetComponent<Image>();
            _padA = Centered(UiKit.Rect("PadA", _stage), 0, 0, 1, 1); _padB = Centered(UiKit.Rect("PadB", _stage), 0, 0, 1, 1); // the pads are in the set
            _padA.gameObject.SetActive(false); _padB.gameObject.SetActive(false);
            _ring = Centered(Disc("BeatRing", _stage, UiKit.Teal, HudDraw.RingSprite).rectTransform, _chestX, _chestY, 200, 200);
            _ringImg = _ring.GetComponent<Image>();
            _hands = Centered(UiKit.Rect("Hands", _stage), _chestX, _chestY, 10, 10); // the arms are in the set
            _handsBase = _hands.anchoredPosition;
            _sleeves = new Image[0];
            _hands.gameObject.SetActive(false); _ring.gameObject.SetActive(false);
        }

        void BuildFlatStage()
        {
            // the shelter's floor under the mat (not a black void), the same place the 3D set shows (ShelterSet): the
            // level's green epoxy, mottled where the coat was rolled and worn, its saw-cut joints in a grid, a few scuffs,
            // and the yellow floor tape between the rows on the rescuer's side
            UiKit.Fill(Rounded("Floor", _stage, EpoxyA).rectTransform);
            for (int i = 0; i < 7; i++)
            {
                float d = 180 + (i * 53 % 5) * 40;
                var m = Disc("Mottle", _stage, new Color(EpoxyB.r, EpoxyB.g, EpoxyB.b, 0.55f)); m.preserveAspect = false;
                Centered(m.rectTransform, (i * 197 + 60) % 820, (i * 311 + 90) % 776, d, d * 0.8f);
            }
            for (int i = 0; i < 5; i++)
            {
                var sc = Disc("Scuff", _stage, new Color(0.15f, 0.17f, 0.16f, 0.12f)); sc.preserveAspect = false;
                Centered(sc.rectTransform, (i * 263 + 140) % 820, (i * 173 + 420) % 776, 90 + i * 14, 18 + i * 3);
            }
            for (float x = 270; x < 820; x += 270)
                UiKit.At(UiKit.Box("JointX", _stage, FloorJoint).rectTransform, x, 0, 3, 776);
            for (float y = 250; y < 776; y += 270)
                UiKit.At(UiKit.Box("JointY", _stage, FloorJoint).rectTransform, 0, y, 820, 3);
            UiKit.At(UiKit.Box("Tape", _stage, FloorTape).rectTransform, 46, 0, 12, 776);
            Centered(Rounded("Mat", _stage, Mat).rectTransform, 380, 400, 560, 720);
            // the patient, head up the screen (his right side is on our left)
            Centered(Disc("Hair", _stage, new Color(0.72f, 0.72f, 0.7f, 1)).rectTransform, 380, 104, 158, 158);
            Centered(Disc("Head", _stage, Skin * 0.92f + new Color(0, 0, 0, 0.08f)).rectTransform, 380, 130, 140, 140);
            _torso = Centered(Rounded("Torso", _stage, Shirt).rectTransform, 380, 420, 430, 440);
            Centered(Rounded("Collar", _stage, Shirt * 0.8f + new Color(0, 0, 0, 0.2f)).rectTransform, 380, 214, 150, 28);
            Centered(Rounded("ArmL", _stage, Shirt * 0.9f + new Color(0, 0, 0, 0.1f)).rectTransform, 128, 430, 80, 400);
            Centered(Rounded("ArmR", _stage, Shirt * 0.9f + new Color(0, 0, 0, 0.1f)).rectTransform, 632, 430, 80, 400);
            // the centre of the chest (the lower half of the breastbone): about a third of the way down from the collar
            _point = Centered(Disc("Point", _stage, new Color(1, 1, 1, 0.16f), HudDraw.RingSprite).rectTransform, 380, ChestY, 70, 70);
            _padA = Centered(Rounded("PadA", _stage, new Color(0.93f, 0.93f, 0.9f, 1)).rectTransform, 262, 246, 96, 64);
            _padB = Centered(Rounded("PadB", _stage, new Color(0.93f, 0.93f, 0.9f, 1)).rectTransform, 520, 515, 64, 96);
            _padA.gameObject.SetActive(false); _padB.gameObject.SetActive(false);

            _ring = Centered(Disc("BeatRing", _stage, UiKit.Teal, HudDraw.RingSprite).rectTransform, 380, ChestY, 230, 230);
            _ringImg = _ring.GetComponent<Image>();
            _hands = Centered(UiKit.Rect("Hands", _stage), 380, ChestY, 10, 10);
            _handsBase = _hands.anchoredPosition;
            // first person, kneeling at his side: both arms straight and parallel, in from the lower left to the hands stacked on the chest
            var sl = Rounded("ForearmL", _hands, Sleeve); var fl = sl.rectTransform; Centered(fl, 5 - 178, 5 + 156, 76, 420); fl.localRotation = Quaternion.Euler(0, 0, -35);
            var sr = Rounded("ForearmR", _hands, Sleeve); var fr = sr.rectTransform; Centered(fr, 5 - 86, 5 + 220, 76, 420); fr.localRotation = Quaternion.Euler(0, 0, -35);
            _sleeves = new[] { sl, sr };
            Centered(Rounded("PalmUnder", _hands, Skin * 0.95f + new Color(0, 0, 0, 0.05f)).rectTransform, 5, 5 + 8, 128, 100);
            Centered(Rounded("PalmOver", _hands, Skin).rectTransform, 5, 5 - 6, 136, 96);
            for (int i = 0; i < 4; i++) Centered(Rounded("Finger" + i, _hands, Skin * 0.97f + new Color(0, 0, 0, 0.03f)).rectTransform, 5 - 48 + i * 32, 5 - 62, 26, 50);
            _hands.gameObject.SetActive(false); _ring.gameObject.SetActive(false);
        }

        void BuildStageOverlay()
        {
            // depth meter (what the press felt like); the target band is 약 5cm
            if (_studio)
            {
                // a dark plate under the meter, the count and the beat dot, so they read over the picture
                var plate = Rounded("MeterPlate", _stage, new Color(0.03f, 0.05f, 0.06f, Readability.PlateAlpha)).rectTransform;
                UiKit.At(plate, 700, 180, 114, 478);
                _countPlate = Rounded("CountPlate", _stage, new Color(0.03f, 0.05f, 0.06f, Readability.PlateAlpha)).rectTransform;
                UiKit.At(_countPlate, 16, 16, 190, 84);
                _compressOnly.Add(plate.gameObject); _compressOnly.Add(_countPlate.gameObject);
            }
            var meter = Rounded("DepthMeter", _stage, new Color(1, 1, 1, _studio ? 0.14f : 0.08f)).rectTransform;
            UiKit.At(meter, 742, 230, 34, 380);
            var band = UiKit.Box("Target", meter, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.28f)).rectTransform;
            band.anchorMin = new Vector2(0, 0.75f); band.anchorMax = new Vector2(1, 0.92f); band.offsetMin = band.offsetMax = Vector2.zero;
            _depthFill = Rounded("Fill", meter, UiKit.Teal);
            _depthFillRt = _depthFill.rectTransform;
            _depthFillRt.anchorMin = Vector2.zero; _depthFillRt.anchorMax = new Vector2(1, 0); _depthFillRt.pivot = new Vector2(0.5f, 0);
            _depthFillRt.offsetMin = Vector2.zero; _depthFillRt.offsetMax = Vector2.zero;
            // the meter's words: 18 at least, each in a box tall enough for 글자 크기 150% (27 px, 33 a line)
            var lab = UiKit.LabelPx("DepthLabel", _stage, "깊이", Readability.Meta, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.At(lab.rectTransform, 704, 188, 106, 36);
            _depthWord = UiKit.LabelPx("DepthWord", _stage, "약 5cm", Readability.Meta, UiKit.Teal, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.At(_depthWord.rectTransform, 704, 614, 106, 36);
            _depthWord.horizontalOverflow = HorizontalWrapMode.Overflow;
            _compressOnly.Add(meter.gameObject); _compressOnly.Add(lab.gameObject); _compressOnly.Add(_depthWord.gameObject);

            _count = HudTheme.WorldShadowed(UiKit.Label("Count", _stage, "", 64, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold)); // over the picture: a plate and a soft shadow
            float countH = Mathf.Max(80f, Mathf.Ceil(_count.fontSize * 1.25f));
            UiKit.At(_count.rectTransform, 28, 18, 300, countH);
            // the beat punch grows from the left-middle, where the MiddleLeft number sits (not down from the top-left corner)
            _count.rectTransform.pivot = new Vector2(0f, 0.5f);
            _count.rectTransform.anchoredPosition = new Vector2(28f, -18f - countH / 2f);
            // its plate grows with 글자 크기 (the number is 64 x the scale)
            if (_countPlate) _countPlate.sizeDelta = new Vector2(Mathf.Max(190f, Mathf.Ceil(_count.fontSize * 2.6f)), countH + 4f);
            _beatDot = Disc("BeatDot", _stage, UiKit.Teal);
            UiKit.At(_beatDot.rectTransform, 744, 40, 30, 30);
            _compressOnly.Add(_count.gameObject); _compressOnly.Add(_beatDot.gameObject);

            // where each press landed against the beat, under the picture
            _strip = TimingStrip.Build(_stage, 250, 724, 320, 30);
            _compressOnly.Add(_strip.Root);

            // the visual metronome along the stage edge (strong in deaf mode)
            _edgeImg = UiKit.Box("BeatEdge", _stage, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0));
            _edgeImg.sprite = HudDraw.RoundedSprite; _edgeImg.type = Image.Type.Sliced; _edgeImg.fillCenter = false;
            _edge = UiKit.Fill(_edgeImg.rectTransform, -6, -6);
            foreach (var g in _compressOnly) g.SetActive(false);
        }

        // ---------------------------------------------------------------- pages

        void ClearSide()
        {
            Clear(_side);
            _feedback = _timer = _who = _hint = _aedLabel = _gaugeWord = null;
            _swap = _vague = _takeBack = _aedButton = _skip = null;
            _nav.Clear(); _navColors.Clear(); _cursor = -1;
            _gaugeFill = null;
            _factBoxes.Clear(); _compressFact = null; // destroyed with the side
            _choiceKeys.Clear();
            _aedSlot = null;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null); // Space must not press a focused button
            if (_sideScroll) { _sideScroll.StopMovement(); _side.anchoredPosition = new Vector2(_side.anchoredPosition.x, 0); } // a new page starts at its top
        }

        // ---- the side's blocks (Readability): exact spec sizes, wrapped lines spaced 1.15, each block its real height

        /// <summary>A paragraph in the side's stack (or in <paramref name="parent"/>).</summary>
        Text SideLabel(string name, string text, int size, Color c, FontStyle st = FontStyle.Normal, Transform parent = null)
            => UiKit.LabelPx(name, parent ? parent : _side, text, size, c, TextAnchor.UpperLeft, st);

        /// <summary>
        /// A line that is rewritten as the page runs (feedback, who presses, a reminder): it keeps the height of
        /// <paramref name="lines"/> lines even when empty, so the buttons under it do not jump as it comes and goes.
        /// </summary>
        Text SlotLabel(string name, string text, int size, Color c, int lines, FontStyle st = FontStyle.Normal, Transform parent = null)
        {
            var t = SideLabel(name, text, size, c, st, parent);
            t.gameObject.AddComponent<LayoutElement>().minHeight = Readability.BoxHeight(t.fontSize, lines);
            return t;
        }

        /// <summary>Extra air between groups (the stack's own gap is Readability.Gap).</summary>
        void SideGap(float h) => UiKit.Height(UiKit.Rect("Gap", _side), h);

        /// <summary>A vertical stack inside the side (a group whose children take their wrapped heights).</summary>
        static VerticalLayoutGroup Stack(GameObject go, float spacing)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childControlWidth = true; v.childForceExpandWidth = true;
            v.childControlHeight = true; v.childForceExpandHeight = false;
            return v;
        }

        /// <summary>A side button: its label at button size (24), the button as tall as the wrapped label (minH at least).</summary>
        Button SideButton(string label, bool primary, System.Action onClick, float minH = 64, int size = Readability.Button, Transform parent = null)
        {
            var b = UiKit.ButtonPx(label, parent ? parent : _side, label, size, primary ? UiKit.Teal : Ghost, primary ? Dark : UiKit.Ink);
            b.GetComponent<Image>().sprite = HudDraw.RoundedSprite; b.GetComponent<Image>().type = Image.Type.Sliced;
            var t = b.GetComponentInChildren<Text>(); t.alignment = TextAnchor.MiddleLeft;
            if (primary) t.fontStyle = FontStyle.Bold;
            var v = Stack(b.gameObject, 0);
            v.padding = new RectOffset(24, 24, 12, 12); v.childAlignment = TextAnchor.MiddleLeft;
            b.gameObject.AddComponent<LayoutElement>().minHeight = minH;
            b.onClick.AddListener(() => { UiSound.Play("click"); onClick(); });
            _nav.Add(b); _navColors.Add(b.GetComponent<Image>().color);
            return b;
        }

        Text Toggle(string label, bool on, System.Action<bool> set)
        {
            Text t = null;
            bool state = on;
            string Mark() => (state ? "■  " : "□  ") + label;
            var b = SideButton(Mark(), false, () => { state = !state; t.text = Mark(); set(state); }, 56);
            t = b.GetComponentInChildren<Text>();
            return t;
        }

        /// <summary>Scrolls the side so this block is in view (the pad's highlight moving past the fold).</summary>
        void ScrollIntoView(RectTransform item)
        {
            if (!_sideScroll || !item || !_sideScroll.viewport) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_side);
            float viewH = _sideScroll.viewport.rect.height, contentH = _side.rect.height;
            if (contentH <= viewH + 0.5f) return;
            var corners = new Vector3[4];
            item.GetWorldCorners(corners);
            float top = -_side.InverseTransformPoint(corners[1]).y, bottom = -_side.InverseTransformPoint(corners[0]).y;
            if (float.IsNaN(top) || float.IsNaN(bottom)) return;
            float offset = _side.anchoredPosition.y;
            if (top < offset) offset = top - 8;
            else if (bottom > offset + viewH) offset = bottom - viewH + 8;
            offset = Mathf.Clamp(offset, 0, contentH - viewH);
            _sideScroll.StopMovement();
            _side.anchoredPosition = new Vector2(_side.anchoredPosition.x, offset);
        }

        string FactText(string id)
        {
            var f = _o["facts"]?[id];
            return f?["text"]?.Type == JTokenType.String ? EasyKorean.Of((string)f["text"]) : null; // 쉬운 한국어: the fact's plain wording
        }

        string FactSource(string id)
        {
            var f = _o["facts"]?[id];
            return f?["source"]?.Type == JTokenType.String ? (string)f["source"] : null;
        }

        /// <summary>
        /// A fact on its soft teal plate: the words at reading size, the 출처 line under them (18, muted). The plate takes
        /// the words' wrapped height, so a long fact, 쉬운 한국어 or 글자 크기 150% grow it instead of being shrunk to fit.
        /// </summary>
        RectTransform FactBox(string id, Transform parent = null)
        {
            var text = id != null ? FactText(id) : null;
            if (string.IsNullOrEmpty(text)) return null;
            var src = FactSource(id);
            var img = Rounded("Fact_" + id, parent ? parent : _side, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.1f));
            var v = Stack(img.gameObject, 6);
            v.padding = new RectOffset(20, 20, 14, 16);
            UiKit.LabelPx("Text", img.transform, text, Readability.Fact, UiKit.Ink);
            if (src != null) UiKit.LabelPx("Source", img.transform, "출처: " + src, Readability.Meta, UiKit.Dim);
            return img.rectTransform;
        }

        readonly List<GameObject> _factBoxes = new();
        RectTransform _compressFact, _aedSlot;

        /// <summary>A step page's facts (CprText.StepFacts), stacked up from the old place; drawn again after a wrong pick.</summary>
        void ShowStepFacts(CprPhase p, string feedbackId)
        {
            foreach (var g in _factBoxes) if (g) Destroy(g);
            _factBoxes.Clear();
            var ids = CprText.StepFacts(p, feedbackId);
            for (int i = 0; i < ids.Count; i++)
            {
                var box = FactBox(ids[i]); // at the end of the page, under the feedback
                if (box) _factBoxes.Add(box.gameObject);
            }
        }

        /// <summary>A feedback line, then the fact behind it (low vision hears them in the order they are shown).</summary>
        string Told(string feedbackId)
        {
            var line = CprText.Feedback(feedbackId);
            var id = CprText.FactFor(feedbackId);
            var fact = id != null ? FactText(id) : null;
            if (string.IsNullOrEmpty(fact)) return line;
            return line.Length > 0 ? line + " " + fact : fact;
        }

        void ShowIntro()
        {
            _page = Page.Intro;
            ClearSide();
            _kicker.text = "심폐소생술 · 조작 안내";
            _title.text = "두 손의 리듬";
            // the lead (how to press), its note; the three settings as one group; the notes on them; then the way in
            SideLabel("Body", CprText.ControlsLine, Readability.Read, UiKit.Ink);
            SideLabel("Note", "압박 속도는 분당 110회로 고정입니다. 판정을 넓혀도 박자는 느려지지 않습니다.", Readability.Body, UiKit.Dim);
            SideGap(Readability.Gap);
            Toggle(CprText.WideLabel, _wide, v => _wide = v);
            Toggle(CprText.OneButtonLabel, _oneButton, v => _oneButton = v);
            Toggle(CprText.VibrateLabel, _vibrate, v => _vibrate = v);
            SideLabel("OneButton", CprText.OneButtonLine, Readability.Body, UiKit.Dim);
            SideGap(Readability.Gap);
            SideLabel("Practice", CprText.PracticeNote, Readability.Body, UiKit.Amber);
            SideGap(Readability.GroupGap);
            var start = SideButton("시작 ▶", true, Begin, 72);
            start.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            _choiceKeys.Add(Begin);
        }

        void Begin()
        {
            L = new CprLogic(_wide, _oneButton, (string)_o["stage"] ?? "guided", _demo); // 장면 바로가기: the AED comes sooner
            BeginAedHands();
            _kicker.text = CprText.Kicker;
            ShowStep();
        }

        readonly List<System.Action> _choiceKeys = new();

        void ShowStep(string feedbackId = null)
        {
            _page = Page.Steps;
            if (_studio) { _studio.FrameFor(L.Phase); if (_point) _point.gameObject.SetActive(false); }
            ClearSide();
            var p = L.Phase;
            _title.text = CprText.Title(p);
            string body = p == CprPhase.Check ? CprText.CheckBody : p == CprPhase.Call ? CprText.CallBody : CprText.BreathBody;
            // the situation at reading size, the numbered choices right under it (in view at any 글자 크기), then what
            // the pick did, the breathing clock, and the facts
            SideLabel("Body", body, Readability.Read, UiKit.Ink);
            SideGap(4);
            var choices = p == CprPhase.Check ? CprText.CheckChoices : p == CprPhase.Call ? CprText.CallChoices : CprText.BreathChoices;
            for (int i = 0; i < choices.Length; i++)
            {
                var (id, label) = choices[i];
                System.Action act = () => Choose(id);
                SideButton($"{i + 1}  {label}", false, act, 68); // sized through the 글자 크기 setting, not over it
                _choiceKeys.Add(act);
            }
            SideGap(4);
            _feedback = SideLabel("Feedback", CprText.Feedback(feedbackId), Readability.Body + 2, UiKit.Amber);
            if (p == CprPhase.Breath)
            {
                _timer = SlotLabel("Timer", "", Readability.Heading, UiKit.Teal, 1, FontStyle.Bold);
                _shownSecond = -1;
            }
            // the facts: the one behind the feedback (the step just answered) and the breathing check's 10 seconds; a step's
            // answer never shows before its pick (it read as the right choice)
            ShowStepFacts(p, feedbackId);
            // low vision: the whole step in one go (what happened and its fact, the title, the situation, the step's own fact,
            // the numbered choices), in the order shown, never cut
            var spoken = new System.Text.StringBuilder();
            var told = Told(feedbackId);
            if (told.Length > 0) spoken.Append(told).Append(' ');
            spoken.Append(_title.text).Append(". ").Append(body);
            var own = CprText.BeforeFact(p);
            var ownText = own != null ? FactText(own) : null;
            if (!string.IsNullOrEmpty(ownText)) spoken.Append(' ').Append(ownText);
            for (int i = 0; i < choices.Length; i++) spoken.Append(' ').Append(i + 1).Append("번, ").Append(choices[i].label).Append('.');
            _speech.Say(spoken.ToString());
            // ...and the 10-second clock starts once it has been read (about 0.13 s a character): screen-reader time is never late
            if (p == CprPhase.Breath && _lowVision) L.DelayBreath(Mathf.Clamp(spoken.Length * 0.13f, 3f, 30f));
        }

        void Choose(string id)
        {
            double t = Clock();
            switch (L.Phase)
            {
                case CprPhase.Check: L.Check(id); break;
                case CprPhase.Call: L.Call(id, t); break;
                case CprPhase.Breath: L.Breath(id, t); break;
                default: return;
            }
            AfterStep();
        }

        void AfterStep()
        {
            if (L.Phase == CprPhase.Compress) { ShowCompress(); return; }
            bool moved = L.Phase != _shownPhase;
            _shownPhase = L.Phase;
            if (moved && L.Feedback is "checked" or "call_named") ShowStep(L.Feedback); // speaks the feedback with the new step
            else if (_feedback)
            {
                // a wrong pick: the feedback, and now the step's fact with it
                _feedback.text = CprText.Feedback(L.Feedback);
                ShowStepFacts(L.Phase, L.Feedback);
                _speech.Say(Told(L.Feedback));
            }
        }

        void ShowCompress()
        {
            _page = Page.Compress;
            // the camera eases onto the hands; the ring and the spot are placed for where that move ends, so they wait for
            // it to land and then fade in (Draw) rather than float off his chest while the picture is still moving
            if (_studio) { _studio.Frame(true); _overlayIn = _reduce ? 1f : 0f; if (_point) _point.gameObject.SetActive(true); }
            ClearSide();
            _title.text = CprText.Title(CprPhase.Compress);
            _hands.gameObject.SetActive(true); _ring.gameObject.SetActive(true);
            foreach (var g in _compressOnly) g.SetActive(true);
            // In the order it is needed while pressing: the dispatcher's line; the big feedback; who presses now and a
            // reminder; the AED's line (or the breathing check's fact until the first one); the AED and swap buttons; then
            // the meters (time, count, the gauge) and the keys. Each line keeps its slot when empty, so nothing jumps.
            // At 글자 크기 100% the page fits the column; larger sizes scroll it, with the buttons still near the top.
            SideLabel("Body", CprText.CompressBody, Readability.Body, UiKit.Dim);
            _feedback = SlotLabel("Feedback", CprText.Feedback(L.Feedback), 32, UiKit.Ink, 1, FontStyle.Bold);
            _who = SlotLabel("Who", "", Readability.Body, UiKit.Ink, 1);
            _hint = SlotLabel("Hint", "", Readability.Body, UiKit.Amber, 1);
            // the AED's line and, until it first speaks, the breathing check's fact in its place (one slot of two lines)
            _aedSlot = UiKit.Rect("AedSlot", _side);
            Stack(_aedSlot.gameObject, 8);
            _aedLabel = SideLabel("Aed", "", Readability.Button, UiKit.Ink, FontStyle.Bold, _aedSlot);
            _aedSlot.gameObject.AddComponent<LayoutElement>().minHeight = Readability.BoxHeight(_aedLabel.fontSize, 2);
            // the breathing check's fact comes with its feedback (never before the pick); it gives way to the first step line
            _compressFact = FactBox(CprText.FactFor(L.Feedback), _aedSlot);
            _aedButton = SideButton("", true, () => { if (AedByHand) _aedHands.Operate(L, Clock()); else L.AedButton(Clock()); }, 68);
            _aedImage = _aedButton.GetComponent<Image>();
            _logicPhase = CprPhase.Compress;
            _aedButtonText = _aedButton.GetComponentInChildren<Text>();
            _aedButtonText.alignment = TextAnchor.MiddleCenter;
            _skip = SideButton(CprText.SkipButton, false, () => L.SkipToHandover(Clock()), 68);
            _skip.gameObject.SetActive(false);
            _swap = SideButton(CprText.SwapButton, false, () => L.RequestSwap(Clock(), true), 58);
            _takeBack = SideButton(CprText.TakeBackButton, false, () => L.TakeBack(Clock()), 58);
            if (AedByHand)
            {
                _clearButton = SideButton(AiOn.Game.HandsOn.AedText.ClearButton, false, () => _aedHands.Clear(L, Clock()), 58);
                _clearButton.gameObject.SetActive(false);
            }
            _vague = SideButton(CprText.VagueSwapButton, false, () => L.RequestSwap(Clock(), false), 58);
            if (AedByHand)
            {
                // the hands-on fact behind the AED's line, in the "누가 좀" button's place; it grows with its words
                _aedFact = SideLabel("AedFact", "", Readability.Small, new Color(0.62f, 0.86f, 0.8f));
            }
            SideGap(4);
            // the meters: the time and count (with the demo's note), then what the rescuer feels
            _timer = SlotLabel("Timer", "", Readability.Body, UiKit.Dim, 1);
            // 장면 바로가기: the AED comes sooner than in the story; say so on the page
            if (L.Demo) SideLabel("DemoNote", CprText.DemoAedNote, Readability.Meta, UiKit.Amber);
            SideLabel("GaugeLabel", CprText.GaugeLabel, Readability.Small, UiKit.Dim);
            var gaugeRow = UiKit.Rect("GaugeRow", _side);
            UiKit.Height(gaugeRow, 36);
            var track = Rounded("GaugeTrack", gaugeRow, new Color(1, 1, 1, 0.1f)).rectTransform;
            UiKit.At(track, 0, 1, 620, 34);
            _gaugeFill = Rounded("GaugeFill", track, UiKit.Teal);
            _gaugeFillRt = _gaugeFill.rectTransform;
            _gaugeFillRt.anchorMin = Vector2.zero; _gaugeFillRt.anchorMax = new Vector2(0, 1); _gaugeFillRt.pivot = new Vector2(0, 0.5f);
            _gaugeFillRt.offsetMin = _gaugeFillRt.offsetMax = Vector2.zero;
            _gaugeWord = UiKit.LabelPx("GaugeWord", gaugeRow, "", Readability.Body, UiKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.At(_gaugeWord.rectTransform, 630, -4, 140, 44);
            _gaugeWord.horizontalOverflow = HorizontalWrapMode.Overflow;
            SideGap(4);
            string keys = _oneButton ? "Space · 클릭 · 터치: 누르기   길게: 교대 요청   Enter: AED 버튼" : "Space · 클릭 · 터치: 누르기   E: 교대 요청   Enter: AED 버튼";
            if (Gamepad.current != null) keys += "\n게임패드 A: 누르기   Y: 교대 요청   X: \"누가 좀\"   RB: AED 버튼";
            _keys = SideLabel("Keys", keys, Readability.Meta, UiKit.Dim);
            _compressKeys = keys;
            _shownPhase = (CprPhase)(-1); _shownSecond = -1; _shownCount = -1;
            _seenPress = L.PressSeq; _depthWord.text = "약 5cm"; _depthWord.color = UiKit.Dim; _depthFillRt.anchorMax = new Vector2(1, 0);
            _schedBeat = -CprLogic.LeadInBeats;
            // low vision: the breathing check's feedback and its fact, then the dispatcher (and the demo's note), as shown
            var told = Told(L.Feedback);
            _speech.Say((told.Length > 0 ? told + " " : "") + CprText.CompressBody + (L.Demo ? " " + CprText.DemoAedNote : ""));
        }

        CprPhase _logicPhase;
        Image _aedImage;

        /// <summary>
        /// The AED by hand, when the rendered set has the unit: the later ladder stages add the damp chest (hint, free, and
        /// a prepared run) and the unit whose connector ships unplugged (free). One-button players click and press instead
        /// of dragging; the helper still does any step they leave.
        /// </summary>
        void BeginAedHands()
        {
            if (!_studio || !_view || L == null) return;
            bool separate = L.Stage == "free", damp = L.Stage != "guided" || _demo;
            _aedHands = AiOn.UI.HandsOn.AedCprControls.Create(_studio, _view.rectTransform, _stage, separate, damp, _oneButton, _deaf, _reduce, _speech.Say);
            if (_aedHands != null) L.UseAedHands(damp, separate && _aedHands.Rig.HasPlug); // no plug on the stand-in: no connect step
        }

        bool AedByHand => _aedHands != null && L != null && L.AedHands;

        /// <summary>A hands-on fact's words (쉬운 한국어 when on) and source from the session's facts: the options carry only the CPR ones.</summary>
        static string HoFact(string id, out string source)
        {
            source = null;
            if (string.IsNullOrEmpty(id)) return null;
            var gs = GameSession.Current;
            if (!gs || gs.FactsData == null) return null;
            var c = gs.FactsData.Cite(id);
            source = c?.Source;
            return EasyKorean.FactText(gs.FactsData, id);
        }

        // The AED's sounds follow its steps (the deaf profile gets none: the steps are on screen): its start-up when the
        // power goes on and a prompt chime before each spoken step, a low hum while it analyses (hands off), the
        // charging whine and then the ready alarm until the shock button is pressed, the discharge.
        void PhaseCue(CprPhase from, CprPhase to)
        {
            StopLoop();
            _readyAt = -1f;
            switch (to)
            {
                case CprPhase.AedPower: break; // it has just been put down: no tone until the power is on
                case CprPhase.AedPads: Cue("power"); break;
                case CprPhase.AedAnalyze: _padA.gameObject.SetActive(true); _padB.gameObject.SetActive(true); Cue("prompt"); Loop("analyze"); break;
                case CprPhase.AedShock:
                    Cue("prompt"); Cue("charge");
                    _readyAt = Time.unscaledTime + PolishAudio.Aed("charge").length; // then the alarm until the button
                    break;
                case CprPhase.Compress:
                    if (from == CprPhase.AedShock)
                    {
                        Cue("shock");
                        if (_reveal) _reveal.Beat(_reduce ? 0f : 0.45f, 0.5f); // the discharge: a moment's dip of the picture
                    }
                    break;
            }
        }

        void Loop(string kind)
        {
            if (_deaf) return;
            _loopSrc.clip = PolishAudio.Aed(kind);
            _loopSrc.Play();
        }

        void StopLoop() { if (_loopSrc && _loopSrc.isPlaying) _loopSrc.Stop(); }

        void ShowHandover()
        {
            _page = Page.Handover;
            ClearSide();
            StopRumble();
            StopLoop();
            _readyAt = -1f;
            if (!_deaf) _cueSrc.PlayOneShot(PolishAudio.Resolve(), 0.8f); // a quiet resolve: they have him now
            _title.text = CprText.Title(CprPhase.Handover);
            _hands.gameObject.SetActive(false); _ring.gameObject.SetActive(false);
            foreach (var g in _compressOnly) g.SetActive(false);
            _edgeImg.color = new Color(0, 0, 0, 0);
            if (_studio) { _studio.Drive("none", 0f, Vector2.zero, 0f); _studio.Handover(); } // the paramedics have him now: the camera rises
            SideLabel("Body", CprText.HandoverBody, Readability.Read, UiKit.Ink);
            SideGap(4);
            SideLabel("Done", $"가슴압박 {CprLogic.Clock(L.CompressTime(L.EndAt))} · 압박 {L.Compressions}회 · 교대 {L.Swaps}번", Readability.Body, UiKit.Dim);
            SideGap(Readability.GroupGap);
            var b = SideButton("돌아보기 ▶", true, ShowDebrief, 72);
            b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            _choiceKeys.Add(ShowDebrief);
            _speech.Say(CprText.HandoverBody);
        }

        void ShowDebrief()
        {
            _page = Page.Debrief;
            ClearSide();
            var r = L.Result();
            var ev = CprLogic.Evaluate(r);
            _title.text = CprText.DebriefTitle;
            Clear(_stage);
            if (_aedHands != null) { _aedHands.Dispose(); _aedHands = null; }
            if (_studio) { Destroy(_studio.gameObject); _studio = null; } // the chart takes the whole left
            // the chart over the top of the left: the legend in two rows above it (18 px words, one row at 글자 크기 150%
            // would run past the box), the true quality and what the gauge showed, the axes' numbers outside the plot
            const float CW = 820, CH = 384, CL = 64, CR = 24, CT = 88, CB = 44;
            var chartBox = Rounded("ChartBox", _stage, new Color(1, 1, 1, 0.04f)).rectTransform;
            UiKit.At(chartBox, 0, 0, CW, CH);
            var chartRt = UiKit.Rect("Chart", chartBox);
            chartRt.gameObject.AddComponent<CanvasRenderer>();
            var chart = chartRt.gameObject.AddComponent<CprChart>();
            var crt = chart.rectTransform;
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(CL, CB); crt.offsetMax = new Vector2(-CR, -CT);
            chart.raycastTarget = false;
            chart.Set(r.Curve, r.Seconds, r.ShallowAt);
            float plotH = CH - CT - CB, plotW = CW - CL - CR;
            for (int i = 0; i <= 2; i++)
            {
                var yl = UiKit.LabelPx("Y" + i, chartBox, (i * 50) + "%", Readability.Meta, UiKit.Dim, TextAnchor.MiddleRight);
                UiKit.At(yl.rectTransform, 0, CH - CB - i * plotH / 2f - 16, CL - 8, 32);
                yl.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            var xl = UiKit.LabelPx("X", chartBox, "0초", Readability.Meta, UiKit.Dim); UiKit.At(xl.rectTransform, CL, CH - CB + 6, 160, 34);
            var xr = UiKit.LabelPx("XEnd", chartBox, CprLogic.Clock(r.Seconds), Readability.Meta, UiKit.Dim, TextAnchor.UpperRight); UiKit.At(xr.rectTransform, CW - CR - 240, CH - CB + 6, 240, 34);
            Legend(chartBox, CprChart.TrueColor, CprText.ChartTrue, CL, 10);
            Legend(chartBox, CprChart.GaugeColor, CprText.ChartGauge, CL + 300, 10);
            Legend(chartBox, CprChart.SwapColor, "이웃이 누른 구간", CL, 46);
            Legend(chartBox, new Color(1, 1, 1, 0.25f), "AED", CL + 300, 46);
            if (r.ShallowAt >= 0)
            {
                float mx = CL + (float)(r.ShallowAt / System.Math.Max(1, r.Seconds)) * plotW;
                var ml = UiKit.LabelPx("ShallowMark", chartBox, "얕아지기 시작", Readability.Meta, UiKit.Red, TextAnchor.UpperRight, FontStyle.Bold);
                UiKit.At(ml.rectTransform, Mathf.Max(CL, mx - 246), CH - CB - 38, 240, 32); // above the time axis, clear of the 100% lines
                ml.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            // under it, what happened, line by line (a scrolling stack if they outgrow the space)
            var linesBox = UiKit.Rect("Lines", _stage);
            UiKit.At(linesBox, 0, CH + 16, CW, 776 - CH - 16);
            var lines = UiKit.ScrollList("DebriefLines", linesBox, 10);
            lines.parent.GetComponent<Image>().color = Color.clear;
            foreach (var line in CprLogic.DebriefLines(r))
                UiKit.LabelPx("Line", lines, line, Readability.Body, UiKit.Ink);
            // right: the judged rows (a mark and its line), then the facts behind them
            foreach (var row in ev.Rows)
            {
                var rowRt = UiKit.Rect("Row", _side);
                var h = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 12; h.childAlignment = TextAnchor.UpperLeft;
                h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
                var mark = UiKit.LabelPx("Mark", rowRt, row.Ok ? "✓" : "!", Readability.Button, row.Ok ? UiKit.Teal : UiKit.Amber, TextAnchor.UpperCenter, FontStyle.Bold);
                var me = mark.gameObject.AddComponent<LayoutElement>(); me.minWidth = me.preferredWidth = 32;
                var t = UiKit.LabelPx("Row", rowRt, row.Label, Readability.Body + 1, UiKit.Ink);
                t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            }
            SideGap(4);
            FactBox("cpr_fatigue");
            FactBox("cpr_fatigue_why");
            FactBox("cpr_practice");
            SideGap(Readability.GroupGap - Readability.Gap);
            var b = SideButton("계속 ▶", true, () => Finish(r.ToJson(true)), 72);
            b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleCenter;
            _choiceKeys.Add(() => Finish(r.ToJson(true)));
            _speech.Say(string.Join(" ", CprLogic.DebriefLines(r)));
        }

        static void Legend(RectTransform parent, Color c, string label, float x, float y)
        {
            // the swatch, then its words (18, muted; one line, growing to the right at a large 글자 크기)
            UiKit.At(UiKit.Box("Swatch", parent, c).rectTransform, x, y + 12, 24, 8);
            var t = UiKit.LabelPx("Legend", parent, label, Readability.Meta, UiKit.Dim, TextAnchor.MiddleLeft);
            UiKit.At(t.rectTransform, x + 32, y, 260, 32);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // ---------------------------------------------------------------- clock and input

        double RawClock()
        {
            double dsp = AudioSettings.dspTime, real = Time.realtimeSinceStartupAsDouble;
            if (dsp != _lastDsp) { _lastDsp = dsp; _dspAt = dsp; _realAt = real; }
            return _dspAt + (real - _realAt);
        }

        /// <summary>Seconds since the screen opened on the dspTime clock, without pauses; never goes back.</summary>
        double Clock()
        {
            double c = RawClock() - _origin - _paused;
            if (c < _lastClock) c = _lastClock;
            return _lastClock = c;
        }

        bool PointerInStage(Vector2 screenPos) => RectTransformUtility.RectangleContainsScreenPoint(_stage, screenPos, null);

        bool _switchForUnit;

        /// <summary>The one switch is held (Space or the pad's A).</summary>
        static bool SwitchHeld()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return (kb != null && kb.spaceKey.isPressed) || (gp != null && gp.buttonSouth.isPressed);
        }

        /// <summary>The one switch went down this frame (Space or the pad's A).</summary>
        static bool SwitchPressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return (kb != null && kb.spaceKey.wasPressedThisFrame) || (gp != null && gp.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>The compression button: Space, the pad's A, a hold on the picture. pointer / keys false: those go to the AED's controls.</summary>
        /// <summary>
        /// A pointer press in the stage that counts as the hands going to the patient. The AED by hand at "분석 중": only a
        /// press on his chest is a touch; one on the unit or the floor (reaching for a control) does nothing.
        /// </summary>
        bool PointerTouches(Vector2 screen) =>
            PointerInStage(screen) && (!(AedByHand && L.Phase == CprPhase.AedAnalyze) || _aedHands.HitsChest(screen));

        bool ButtonDown(bool pointer = true, bool keys = true)
        {
            var kb = Keyboard.current;
            bool key = keys && kb != null && kb.spaceKey.isPressed;
            var gp = Gamepad.current;
            bool pad = keys && gp != null && gp.buttonSouth.isPressed;
            if (!pointer) { _mouseHold = _touchHold = false; return key || pad; }
            var m = Mouse.current;
            if (m != null)
            {
                if (m.leftButton.wasPressedThisFrame && PointerTouches(m.position.ReadValue())) _mouseHold = true;
                if (!m.leftButton.isPressed) _mouseHold = false;
            }
            var ts = Touchscreen.current;
            if (ts != null)
            {
                var pt = ts.primaryTouch;
                if (pt.press.wasPressedThisFrame && PointerTouches(pt.position.ReadValue())) _touchHold = true;
                if (!pt.press.isPressed) _touchHold = false;
            }
            return key || pad || _mouseHold || _touchHold;
        }

        protected override void Update()
        {
            base.Update();
            if (Time.unscaledDeltaTime > 0.35f) _paused += Time.unscaledDeltaTime - 1 / 60.0; // a hitch or a pause is not missed beats
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            // the project rule (DocsScreen): no uGUI selection, so Space / Enter / the pad's A never also "submit" a button
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            if (Time.unscaledTime - OpenedAt < 0.25f) return;

            if (_page != Page.Compress)
            {
                if (gp != null && PadNav(gp)) return;
                if (_torso) _torso.localScale = GaspScale();
                if (_studio) _studio.Drive("none", 0f, Vector2.zero, Gasp01());
                if (kb != null)
                    for (int i = 0; i < _choiceKeys.Count && i < 3; i++)
                        if ((i == 0 && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame || (_choiceKeys.Count == 1 && kb.enterKey.wasPressedThisFrame)))
                            || (i == 1 && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame))
                            || (i == 2 && (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)))
                        { UiSound.Play("click"); _choiceKeys[i](); return; }
                if (_page == Page.Steps && L != null)
                {
                    L.Tick(Clock());
                    if (L.Phase == CprPhase.Compress) { ShowCompress(); return; }
                    if (_timer)
                    {
                        int left = Mathf.CeilToInt((float)L.BreathLeft);
                        if (left != _shownSecond) { _shownSecond = left; _timer.text = left > 0 ? $"남은 시간 {left}초" : "10초가 지났습니다"; }
                    }
                }
                return;
            }

            double t = Clock();
            // the AED by hand: the pointer works the unit while its controls are up; a one-switch press operates them
            bool unitPointer = AedByHand && AiOn.UI.HandsOn.AedCprControls.OwnsPointer(L.Phase);
            bool unitSwitch = AedByHand && _oneButton && AiOn.UI.HandsOn.AedCprControls.TakesSpace(L);
            if (unitSwitch && SwitchPressed()) { _aedHands.Operate(L, t); _switchForUnit = true; }
            if (_switchForUnit && !SwitchHeld()) _switchForUnit = false; // a press the unit took never becomes a hand on him
            bool down = ButtonDown(!unitPointer, !unitSwitch && !_switchForUnit);
            if (down && !_down) L.Press(t);
            else if (!down && _down) L.Release(t);
            _down = down;
            bool named = false, vague = false, aed = false;
            if (kb != null)
            {
                named = kb.eKey.wasPressedThisFrame; vague = kb.qKey.wasPressedThisFrame;
                aed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            }
            if (gp != null)
            {
                named |= gp.buttonNorth.wasPressedThisFrame; vague |= gp.buttonWest.wasPressedThisFrame; aed |= gp.rightShoulder.wasPressedThisFrame;
            }
            if (named) { if (L.Swap == CprSwap.On) L.TakeBack(t); else L.RequestSwap(t, true); }
            if (vague) L.RequestSwap(t, false);
            if (aed && !AedByHand) L.AedButton(t); // by hand, Enter goes to the control in focus (AedCprControls)
            L.Tick(t);
            if (AedByHand) _aedHands.Tick(L, t, Time.unscaledDeltaTime);
            if (L.Phase != _logicPhase)
            {
                if (AedByHand) _aedHands.PhaseChanged(L, t);
                PhaseCue(_logicPhase, L.Phase); _logicPhase = L.Phase;
            }
            if (L.Phase == CprPhase.Handover) { ShowHandover(); return; }
            Metronome(t);
            Draw(t);
        }

        // ---------------------------------------------------------------- sound and haptics

        void Metronome(double t)
        {
            if (!L.Started) return;
            // by hand, the helper keeps pressing on the beat through "분석 중" until the clear call (CprLogic.VolunteerHands)
            bool quiet = (L.Phase == CprPhase.AedAnalyze && !(AedByHand && L.VolunteerHands)) || L.Phase == CprPhase.AedShock;
            // schedule the next click a little ahead on the dsp clock
            double bt = L.BeatTime(_schedBeat);
            while (bt < t - 0.02) { _schedBeat++; bt = L.BeatTime(_schedBeat); }
            if (bt - t < 0.2)
            {
                if (!quiet && !_deaf)
                {
                    var s = _src[_flip ^= 1];
                    s.clip = ProceduralAudio.MetronomeClick(Mod(_schedBeat, 30) == 0);
                    s.PlayScheduled(bt + _origin + _paused);
                    if (Voiced(_schedBeat, L.Swap == CprSwap.None && L.Phase == CprPhase.Compress))
                    {
                        var v = _voice[_vflip ^= 1];
                        v.clip = PolishAudio.Count(_schedBeat >= 0 && Mod(_schedBeat, 10) == 0);
                        v.PlayScheduled(bt + _origin + _paused);
                    }
                }
                _schedBeat++;
            }
            if (_vibrate && Time.unscaledTime > _rumbleUntil) StopRumble();
        }

        static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

        /// <summary>
        /// Whether the coach's voice marks beat <paramref name="k"/>: the last four of the count-in (to catch the pace), then
        /// only the first of each ten (1, 11, 21...), an accent over the click. One synthesised syllable on every beat read
        /// as a drone on a serious scene (review), so the steady pace is left to the click and the press thump.
        /// Only while 정민 presses (the neighbour counts for themselves).
        /// </summary>
        public static bool Voiced(int k, bool mine)
        {
            if (!mine) return false;
            if (k < 0) return k >= -4;
            return k % 10 == 0;
        }

        void Cue(string kind)
        {
            if (_deaf) return;
            _cueSrc.PlayOneShot(PolishAudio.Aed(kind));
        }

        void Rumble()
        {
            var gp = Gamepad.current;
            if (!_vibrate || gp == null) return;
            gp.SetMotorSpeeds(0.15f, 0.35f);
            _rumbleUntil = Time.unscaledTime + 0.06f;
        }

        void StopRumble()
        {
            if (_rumbleUntil <= 0) return;
            _rumbleUntil = 0;
            Gamepad.current?.SetMotorSpeeds(0, 0);
        }

        void OnDisable() { StopRumble(); StopLoop(); if (_aedHands != null) { _aedHands.Dispose(); _aedHands = null; } }

        // ---------------------------------------------------------------- drawing

        void Draw(double t)
        {
            float dt = Time.unscaledDeltaTime;
            // the beat: the ring closes on the hands at each beat; a flash at the beat (visual metronome)
            int k = L.BeatIndexAt(t);
            double bt = L.BeatTime(k), phase = (t - bt) / CprLogic.Interval; // -0.5 .. 0.5 around the nearest beat
            bool counting = L.Phase == CprPhase.Compress && L.Swap == CprSwap.None;
            // analysing and shocking: everyone off the patient, so no beat at all (no flash, no ring, no vibration)
            bool helperPressing = AedByHand && L.Phase == CprPhase.AedAnalyze && L.VolunteerHands;
            bool handsOff = (L.Phase == CprPhase.AedAnalyze && !helperPressing) || L.Phase == CprPhase.AedShock;
            if (k != _lastVisualBeat && t >= bt)
            {
                _lastVisualBeat = k;
                if (!handsOff) { _beatFlash = 1; Rumble(); }
            }
            if (handsOff) { _beatFlash = 0; phase = 0; }
            if (_beatFlash >= 1f && !_reduce && counting) _punch = 1f; // the count number punches on the beat
            _beatFlash = Mathf.Max(0, _beatFlash - dt * 5f);
            _punch = Mathf.Max(0, _punch - dt * 6f);
            _offFlash = Mathf.Max(0, _offFlash - dt * 2.5f);
            if (_count) { float ps = 1f + 0.14f * _punch * _punch; _count.rectTransform.localScale = new Vector3(ps, ps, 1f); }
            // the ready alarm once the charge has built (until the shock button)
            if (_readyAt > 0 && Time.unscaledTime >= _readyAt && L.Phase == CprPhase.AedShock) { _readyAt = -1f; Loop("ready"); }
            float approach = phase < 0 ? (float)(-phase * 2) : 0f; // 1 half a beat before, 0 on the beat
            float ringScale = 1f + approach * (_reduce ? 0.25f : 0.7f);
            _ring.localScale = new Vector3(ringScale, ringScale, 1);
            var rc = L.Fatigue > 0.4f && L.FeltFatigue > 0 ? UiKit.Amber : UiKit.Teal;
            // the overlay (ring and spot) belongs to the pressing framing: hidden while the camera moves, faded in once it lands
            if (_studio && _studio.CamMoving) _overlayIn = 0f;
            else _overlayIn = Mathf.MoveTowards(_overlayIn, 1f, dt * 3.5f);
            if (_aedHands != null && _aedHands.Framed) _overlayIn = 0f; // the unit is framed: the chest spot is elsewhere
            _ringImg.color = new Color(rc.r, rc.g, rc.b, (counting ? 0.35f + 0.65f * _beatFlash : 0.15f) * OverlayLevel(_overlayIn));
            if (_pointImg) _pointImg.color = new Color(1f, 1f, 1f, 0.12f * OverlayLevel(_overlayIn));
            if (handsOff)
            {
                // a steady amber edge: hands off (no pulse to press to)
                _beatDot.color = new Color(UiKit.Amber.r, UiKit.Amber.g, UiKit.Amber.b, 0.3f);
                _edgeImg.color = new Color(UiKit.Amber.r, UiKit.Amber.g, UiKit.Amber.b, _deaf ? 0.8f : 0.45f);
            }
            else
            {
                _beatDot.color = new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.2f + 0.8f * _beatFlash);
                float edge = (_deaf ? 0.75f : 0.3f) * _beatFlash * (counting ? 1 : 0.4f);
                var ec = Color.Lerp(UiKit.Teal, UiKit.Amber, Mathf.Clamp01(_offFlash * 2f)); // an off-beat press: amber
                _edgeImg.color = new Color(ec.r, ec.g, ec.b, Mathf.Max(edge, 0.55f * _offFlash));
            }

            // the hands: down while pressed, back up on release; they tremble as fatigue sets in (gently with reduce motion).
            // The neighbour's or the volunteer's hands (their own sleeves) press on the beat by themselves.
            var who = L.Compressor;
            bool myHands = who == "me", anyHands = who != "none";
            if (who != _handsOf)
            {
                _handsOf = who;
                var c = who == "neighbour" ? NeighbourSleeve : who == "volunteer" ? VolunteerSleeve : Sleeve;
                foreach (var sv in _sleeves) sv.color = c;
            }
            float target = myHands ? (L.Held ? 1f : 0f) : anyHands && phase >= 0 && phase < 0.3 ? 1f : 0f;
            _press = Mathf.MoveTowards(_press, target, dt * (target > _press ? 14f : 9f));
            // each press heard as the chest giving: a soft thump as the hands go down (fainter when someone else presses)
            if (_pressPrev < 0.55f && _press >= 0.55f && anyHands && !_deaf) _thumpSrc.PlayOneShot(PolishAudio.Press(), myHands ? 0.9f : 0.55f);
            _pressPrev = _press;
            float f = (float)L.Fatigue;
            float amp = myHands ? (_reduce ? 1.2f : 6f) * f : 0f;
            float n = Time.unscaledTime * 23f;
            var shake = new Vector2((Mathf.PerlinNoise(n, 0.3f) - 0.5f) * 2 * amp, (Mathf.PerlinNoise(0.7f, n) - 0.5f) * 2 * amp);
            _hands.anchoredPosition = _handsBase + shake + new Vector2(0, -16 * _press);
            float s = 1f - 0.06f * _press;
            _hands.localScale = new Vector3(s, s, 1);
            if (_hands.gameObject.activeSelf != anyHands) _hands.gameObject.SetActive(anyHands);
            if (_studio)
            {
                // the same press and tremble on the real arms (a pixel of the drawing is about a millimetre there)
                // the AED by hand: when the shock is ready the helper's hands rest on him (no press) until the clear call
                if (AedByHand && L.Phase == CprPhase.AedShock && L.VolunteerHands) _studio.Drive("volunteer", 0f, Vector2.zero, 0f);
                else _studio.Drive(anyHands ? who : "none", _press, shake * 0.001f, 0f);
                _studio.ShowAed(L.Phase != CprPhase.Compress || L.AedDone,
                    L.Phase is CprPhase.AedAnalyze or CprPhase.AedShock || L.AedDone || (AedByHand && L.Phase == CprPhase.AedPads));
                _studio.AedPhase(L.Phase, L.AedDone);
            }

            // the depth meter shows the last press as it felt
            if (L.PressSeq != _seenPress)
            {
                _seenPress = L.PressSeq;
                var lp = L.Last;
                float d = Mathf.Clamp01((float)lp.FeltDepth / 1.2f);
                _depthFillRt.anchorMax = new Vector2(1, d);
                bool ok = lp.FeltDepth >= CprLogic.DepthOk - 0.05;
                _depthFill.color = ok ? UiKit.Teal : UiKit.Amber;
                _depthWord.text = ok ? "약 5cm" : "얕음";
                _depthWord.color = ok ? UiKit.Teal : UiKit.Amber;
                if (_strip != null) _strip.Hit(lp.Offset, lp.Hit == CprHit.Perfect ? 0 : lp.Hit == CprHit.Good ? 1 : 2);
                if (lp.Hit == CprHit.Off) _offFlash = 1f;
            }

            // the count the dispatcher gives (하나, 둘 ... 서른), and the count-in
            int count = k < 0 ? k : Mod(k, 30) + 1;
            if (L.Compressor == "none" && L.Phase != CprPhase.Compress) count = int.MinValue; // hands off: nobody counts
            if (count != _shownCount)
            {
                _shownCount = count;
                _count.text = !L.Started || count == int.MinValue ? "" : k < -4 ? "준비" : k < 0 ? (-k).ToString() : count.ToString();
            }

            if (_strip != null) { _strip.Windows(L.PerfectW, L.GoodW); _strip.Tick(dt); }

            // the gauge: what the rescuer feels
            float g = Mathf.Clamp01((float)L.Gauge);
            _gaugeFillRt.anchorMax = new Vector2(g, 1);
            _gaugeFill.color = g >= 0.7f ? UiKit.Teal : g >= 0.45f ? UiKit.Amber : UiKit.Red;
            int gp = Mathf.RoundToInt(g * 10) * 10;
            if (gp != _shownGauge) { _shownGauge = gp; _gaugeWord.text = gp + "%"; }

            int sec = Mathf.Max(0, (int)L.CompressTime(t));
            if (sec != _shownSecond || L.Compressions != _shownPresses)
            {
                _shownSecond = sec; _shownPresses = L.Compressions;
                _timer.text = $"압박 {CprLogic.Clock(sec)} · {L.Compressions}회";
            }

            if (L.FeedbackSeq != _seenFeedback)
            {
                _seenFeedback = L.FeedbackSeq;
                var line = CprText.Feedback(L.Feedback);
                bool step = L.Feedback != null && (L.Feedback.StartsWith("aed") || L.Feedback.StartsWith("swap") || L.Feedback == "neighbour" || L.Feedback == "take_back");
                if (step)
                {
                    _aedLabel.text = line; _aedLabelAt = Time.unscaledTime;
                    var fact = AedFactFor(L.Feedback); // the AED by hand: the hands-on fact under the line (null otherwise)
                    var said = string.IsNullOrEmpty(fact) ? line : line + " " + fact;
                    // the AED by hand: the control to use now and the helper's hands in the same utterance (a second Speak
                    // in this frame would cut the line off)
                    var tail = AedByHand ? _aedHands.SpeechTail(L) : "";
                    _speech.Say(string.IsNullOrEmpty(tail) ? said : said + " " + tail);
                    if (_compressFact) { Destroy(_compressFact.gameObject); _compressFact = null; } // the step line takes its place
                }
                else _feedback.text = line;
                _feedback.color = L.Feedback == "good" ? UiKit.Teal : UiKit.Ink;
            }
            if (L.Hint != null)
            {
                _hint.text = L.Hint == "swap" ? CprText.HintSwap : CprText.HintPress;
                _hintAt = Time.unscaledTime;
                L.HintShown();
            }
            // a reminder stays 10 s; a step's line 6 s once compressing again (the AED's lines stay while it talks)
            if (_hint.text.Length > 0 && Time.unscaledTime - _hintAt > 10f) _hint.text = "";
            if (_aedLabel.text.Length > 0 && L.Phase == CprPhase.Compress && Time.unscaledTime - _aedLabelAt > 6f) _aedLabel.text = "";

            if (L.Phase != _shownPhase || L.Swap != _shownSwap)
            {
                bool aed = L.Phase != CprPhase.Compress;
                if (aed && _shownPhase == CprPhase.Compress) { _feedback.text = ""; _hint.text = ""; } // the AED talks now
                if (L.Swap != _shownSwap && L.Swap != CprSwap.None) _feedback.text = ""; // the neighbour's presses are not judged
                _shownPhase = L.Phase; _shownSwap = L.Swap;
                _title.text = CprText.Title(L.Phase);
                var label = AedByHand ? null : CprText.AedButton(L.Phase);
                if (!AedByHand) _aedButton.gameObject.SetActive(label != null);
                if (label != null) _aedButtonText.text = label;
                _shownAedAction = null; _shownHelper = null; // the AED by hand redraws its button and its "who" line
                _swap.gameObject.SetActive(!aed && L.Swap == CprSwap.None);
                _skip.gameObject.SetActive(_demo && !aed && L.AedDone);
                _takeBack.gameObject.SetActive(!aed && L.Swap == CprSwap.On);
                _vague.gameObject.SetActive(!aed && L.Swap == CprSwap.None);
                _who.text = L.Compressor switch
                {
                    "me" => "지금 누르는 사람: 나",
                    "neighbour" => "지금 누르는 사람: " + CprText.SwapPerson,
                    "volunteer" => "지금 누르는 사람: " + CprText.AedPerson,
                    _ => L.Phase == CprPhase.AedAnalyze || L.Phase == CprPhase.AedShock ? "모두 환자에게서 떨어져 있습니다" : "손을 바꾸는 중",
                };
                if (L.Phase is CprPhase.AedAnalyze or CprPhase.AedShock || L.AedDone) { _padA.gameObject.SetActive(true); _padB.gameObject.SetActive(true); } // the pads stay on
            }
            if (AedByHand) DrawAedHands();
            else if (L.Phase == CprPhase.AedShock && _aedButton.gameObject.activeSelf)
            {
                float blink = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 10f);
                _aedImage.color = Color.Lerp(UiKit.Amber, UiKit.Red, blink);
            }
            else if (_aedButton.gameObject.activeSelf) _aedImage.color = UiKit.Teal;
            if (L.Phase == CprPhase.AedAnalyze && AedByHand) { } // DrawAedHands writes the "who" line (the helper's hands, then the count)
            else if (L.Phase == CprPhase.AedAnalyze)
            {
                int left = Mathf.CeilToInt((float)L.AnalyzeLeft);
                if (left != _shownAnalyze) { _shownAnalyze = left; _who.text = $"분석 중 · 손을 떼고 기다리세요 ({left})"; }
            }
            else if (L.Swap == CprSwap.On)
            {
                int left = Mathf.CeilToInt((float)L.SwapLeft);
                if (left != _shownAnalyze) { _shownAnalyze = left; _who.text = $"지금 누르는 사람: {CprText.SwapPerson} · {left}초 뒤 다시 교대"; }
            }
            else _shownAnalyze = -1;
        }

        int _shownGauge = -1, _shownPresses = -1, _shownAnalyze = -1;
        string _compressKeys;

        /// <summary>
        /// The AED by hand's side of the page each frame: the operate button's words (the control in focus), the clear
        /// call's button, the helper's hands on the "who" line, the key line, the fact behind the latest AED line.
        /// </summary>
        void DrawAedHands()
        {
            if (!AedByHand || !_aedButton) return;
            bool aed = L.Phase is CprPhase.AedPower or CprPhase.AedPads or CprPhase.AedAnalyze or CprPhase.AedShock;
            var label = aed ? _aedHands.ActionLabel : "";
            if (label != _shownAedAction)
            {
                _shownAedAction = label;
                _aedButton.gameObject.SetActive(label.Length > 0);
                if (label.Length > 0) _aedButtonText.text = EasyKorean.Of(label);
            }
            bool clear = L.Phase is CprPhase.AedAnalyze or CprPhase.AedShock;
            if (_clearButton && _clearButton.gameObject.activeSelf != clear) _clearButton.gameObject.SetActive(clear);
            if (_keys)
            {
                var k = aed ? AiOn.Game.HandsOn.AedText.Keys(_oneButton, Gamepad.current != null) : _compressKeys;
                if (_keys.text != k) _keys.text = k;
            }
            var helper = AiOn.UI.HandsOn.AedCprControls.HelperLine(L);
            if (helper != null && (helper != _shownHelper || (L.Phase == CprPhase.AedAnalyze && !L.VolunteerHands)))
            {
                _shownHelper = helper;
                if (L.Phase == CprPhase.AedAnalyze && !L.VolunteerHands)
                {
                    int left = Mathf.CeilToInt((float)L.AnalyzeLeft);
                    _who.text = $"분석 중 · 손을 떼고 기다리세요 ({left})";
                }
                else _who.text = EasyKorean.Of(L.Phase == CprPhase.AedAnalyze ? "분석 중 · " + helper : helper);
            }
            else if (helper == null) _shownHelper = null;
            // the shock button is lit: the side button blinks with it (amber while a hand is still on him)
            if (L.ShockReady && _aedHands.Focus == AiOn.Game.HandsOn.AedText.Shock && _aedButton.gameObject.activeSelf)
            {
                float blink = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 10f);
                _aedImage.color = L.VolunteerHands ? UiKit.Amber : Color.Lerp(UiKit.Amber, UiKit.Red, blink);
            }
            else if (_aedButton.gameObject.activeSelf) _aedImage.color = UiKit.Teal;
            if (_aedFact && !aed && _aedFact.text.Length > 0 && Time.unscaledTime - _aedLabelAt > 6f)
            {
                _aedFact.text = ""; _aedFactId = null;
                _vague.gameObject.SetActive(L.Phase == CprPhase.Compress && L.Swap == CprSwap.None); // its slot is free again
            }
            // the fact shares the "누가 좀" button's slot: the button waits while the last AED fact is still up
            else if (_aedFact && !aed && _aedFact.text.Length > 0 && _vague.gameObject.activeSelf) _vague.gameObject.SetActive(false);
        }

        /// <summary>The hands-on fact behind an AED line: shown under the step's line and read after it. Returns the words read.</summary>
        string AedFactFor(string feedbackId)
        {
            if (!AedByHand || !_aedFact) return null;
            var id = CprText.AedFactFor(feedbackId, L.Phase);
            if (id == null || id == _aedFactId) return null;
            var text = HoFact(id, out var src);
            if (string.IsNullOrEmpty(text)) return null;
            _aedFactId = id;
            // the source on its own line, 18 and muted (#B8C4D0 on the dark panel, not the old grey)
            var srcSize = AiOn.Settings.SettingsMath.Scaled(Readability.Meta, TextScaler.Scale);
            _aedFact.text = string.IsNullOrEmpty(src) ? text : text + $"\n<size={srcSize}><color=#B8C4D0>{src}</color></size>";
            return text;
        }

        // ---------------------------------------------------------------- gamepad on the pages (no uGUI selection)

        readonly List<Button> _nav = new();
        readonly List<Color> _navColors = new();
        int _cursor = -1;

        /// <summary>D-pad / stick up and down move a highlight over the page's buttons, A presses it. True when it acted.</summary>
        bool PadNav(Gamepad gp)
        {
            if (_nav.Count == 0) return false;
            int move = (gp.dpad.down.wasPressedThisFrame || gp.leftStick.down.wasPressedThisFrame ? 1 : 0)
                     - (gp.dpad.up.wasPressedThisFrame || gp.leftStick.up.wasPressedThisFrame ? 1 : 0);
            bool press = gp.buttonSouth.wasPressedThisFrame;
            if (move == 0 && !press) return false;
            if (_cursor < 0) { SetCursor(_page == Page.Intro ? _nav.Count - 1 : 0); if (!press) return true; }
            else if (move != 0) { SetCursor(Mathf.Clamp(_cursor + move, 0, _nav.Count - 1)); return true; }
            var b = _nav[_cursor];
            if (b) b.onClick.Invoke();
            return true;
        }

        void SetCursor(int i)
        {
            if (_cursor >= 0 && _cursor < _nav.Count && _nav[_cursor]) _nav[_cursor].GetComponent<Image>().color = _navColors[_cursor];
            _cursor = i;
            if (_nav[i]) { _nav[i].GetComponent<Image>().color = Color.Lerp(_navColors[i], UiKit.Amber, 0.55f); ScrollIntoView((RectTransform)_nav[i].transform); }
        }

        /// <summary>The breathing check: his chest stays still but gives a gasp every few seconds (still with reduce motion).</summary>
        Vector3 GaspScale()
        {
            float b = Gasp01();
            return new Vector3(1f + 0.015f * b, 1f + 0.035f * b, 1f);
        }

        /// <summary>The gasp as 0..1 (the rendered chest lifts by it, the flat torso scales by it); 0 with reduce motion.</summary>
        float Gasp01()
        {
            if (_reduce || _page != Page.Steps || L == null || L.Phase != CprPhase.Breath) return 0f;
            float ph = Time.unscaledTime % 3.4f;
            return ph < 0.3f ? Mathf.Sin(ph / 0.3f * Mathf.PI) : 0f;
        }
        float _hintAt, _aedLabelAt;
        CprSwap _shownSwap = (CprSwap)(-1);

        /// <summary>Low-vision speech through the host's settings (only speaks in that mode); quiet in tests and without a host.</summary>
        sealed class HostSettingsProxy
        {
            AiOn.Settings.HostSettings _h;
            bool _looked;
            string _last;

            public void Say(string text)
            {
                if (string.IsNullOrEmpty(text) || text == _last) return;
                _last = text;
                if (!_looked) { _looked = true; _h = Object.FindFirstObjectByType<AiOn.Settings.HostSettings>(); }
                if (_h) _h.Speak(text);
            }
        }
    }
}
