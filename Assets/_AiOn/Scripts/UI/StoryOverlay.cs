using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Player;
using AiOn.Story;
using AiOn.UI.Readable;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// What the shared dialogue box, cards and time skips say aloud in the low-vision profile (pure, EditMode-tested).
    /// The voice is HostSettings.Speak (Windows System.Speech, ko-KR when installed); each new line cancels the one before.
    /// Rich-text tags are dropped; choices are numbered as the keys 1-9 pick them.
    /// </summary>
    public static class OverlaySpeech
    {
        static readonly System.Text.RegularExpressions.Regex Tags = new("<[^>]+>");

        public static string Plain(string text) => string.IsNullOrEmpty(text) ? "" : Tags.Replace(text, "").Trim();

        /// <summary>" 고르세요. 1번, …. 2번, … (고를 수 없음)."</summary>
        public static string Choices(IReadOnlyList<TalkChoice> choices)
        {
            if (choices == null || choices.Count == 0) return "";
            var sb = new System.Text.StringBuilder(" 고르세요.");
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                sb.Append(' ').Append(i + 1).Append("번, ").Append(Plain(c.Label));
                if (c.Disabled) sb.Append(c.Taken ? " (이미 함)" : " (고를 수 없음)");
                sb.Append('.');
            }
            return sb.ToString();
        }

        /// <summary>One talk line: the speaker (and role) before the first, the numbered choices after the last.</summary>
        public static string TalkLine(TalkOptions o, string line, bool first, bool withChoices)
        {
            var sb = new System.Text.StringBuilder();
            if (first && !string.IsNullOrEmpty(o?.Speaker))
            {
                sb.Append(Plain(o.Speaker));
                if (!string.IsNullOrEmpty(o.Role)) sb.Append(", ").Append(Plain(o.Role));
                sb.Append(". ");
            }
            sb.Append(Plain(line));
            if (withChoices) sb.Append(Choices(o?.Choices));
            return sb.ToString();
        }

        /// <summary>A card: its kind, title, meta, body and the buttons.</summary>
        public static string Card(string kindLabel, CardOptions o, IReadOnlyList<CardAction> actions)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(kindLabel)) parts.Add(kindLabel);
            if (!string.IsNullOrEmpty(o?.Title)) parts.Add(Plain(o.Title));
            if (!string.IsNullOrEmpty(o?.Meta)) parts.Add(Plain(o.Meta));
            if (o?.Body != null) foreach (var b in o.Body) if (!string.IsNullOrEmpty(b)) parts.Add(Plain(b));
            var said = string.Join(". ", parts.ConvertAll(p => p.TrimEnd('.')));
            if (actions != null && actions.Count > 0)
            {
                var labels = new List<string>(actions.Count);
                foreach (var a in actions) labels.Add(Plain(a.Label));
                said += ". 버튼: " + string.Join(", ", labels) + ".";
            }
            return said;
        }

        /// <summary>A time-skip line: where the clock goes before the first line.</summary>
        public static string Skip(string to, string line, bool first) => (first ? Plain(to) + ". " : "") + Plain(line);
    }

    /// <summary>
    /// The small "계속" mark at the bottom right of the talk box while it waits for Enter / Space / E / a click (pure,
    /// EditMode-tested). It blinks softly; under 움직임 줄이기 it stays still.
    /// </summary>
    public static class ContinueCue
    {
        public const string Text = "▼ Space · 클릭";
        /// <summary>One blink (seconds): bright, dim, bright.</summary>
        public const float Period = 1.2f;
        public const float Low = 0.3f, High = 1f, Steady = 0.85f;

        /// <summary>The mark's alpha t seconds after it showed: from High down to Low and back each Period; Steady under reduced motion.</summary>
        public static float Alpha(float t, bool reduceMotion)
        {
            if (reduceMotion) return Steady;
            float k = 0.5f + 0.5f * Mathf.Cos(Mathf.Max(0, t) * 2 * Mathf.PI / Period);
            return Mathf.Lerp(Low, High, k);
        }

        /// <summary>Whether line i of n waits for the advance key: every line but the last one of a talk with choices (those are clicked or numbered).</summary>
        public static bool Waits(int line, int lines, bool hasChoices) => !(hasChoices && line >= lines - 1);
    }

    /// <summary>
    /// 장면 바로가기 / 교사용 모드 (StoryDirector.DemoRun): F10 goes back to the title from anywhere, and the key strip says
    /// so (pure, EditMode-tested). The player's own story shows no such key.
    /// </summary>
    public static class DemoKeyHint
    {
        public const string Key = "F10", Word = "처음 화면으로";
        /// <summary>A prepared run is playing (the Director sets it; the title return clears it).</summary>
        public static bool On;

        /// <summary>The key strip with F10 on a line of its own under it while on.</summary>
        public static string Strip(string strip, bool on) =>
            on ? (string.IsNullOrEmpty(strip) ? "" : strip + "\n") + "<b><color=#e8eef0>" + Key + "</color></b> " + Word : strip;
    }

    /// <summary>Keyboard focus on a card's actions (pure, EditMode-tested).</summary>
    public static class CardFocus
    {
        /// <summary>The original's armedAfter(220): a card ignores keys and clicks this long after it opens.</summary>
        public const float ArmSeconds = 0.22f;

        /// <summary>
        /// Whether a key takes a card's primary action (not a decision card, which needs a focused button first): Enter
        /// always, and Space when the card has one button only, as the talk box's "▼ Space · 클릭" taught. With two or more
        /// buttons Space does nothing, so a player still pressing through the talk before does not pick for them.
        /// </summary>
        public static bool Confirms(int actions, bool enter, bool space) => enter || (space && actions == 1);

        /// <summary>
        /// The next focused action. From none (-1) an arrow lands on the button on its side (left: the first, right:
        /// the last) and Tab on the first (Shift+Tab the last); after that arrows stop at the ends and Tab wraps.
        /// </summary>
        public static int Step(int focus, int count, int dir, bool wrap)
        {
            if (count <= 0) return -1;
            if (focus < 0) return wrap ? (dir < 0 ? count - 1 : 0) : (dir < 0 ? 0 : count - 1);
            int n = focus + dir;
            return wrap ? ((n % count) + count) % count : Mathf.Clamp(n, 0, count - 1);
        }

        /// <summary>
        /// The next focus on a card with several buttons that is not a decision: the first move (Tab, an arrow, the pad)
        /// lands on the primary button whichever way it went, so Enter still means what it meant; after that as Step.
        /// </summary>
        public static int StepFromPrimary(int focus, int count, int dir, bool wrap, int primary)
            => count <= 0 ? -1 : focus < 0 ? Mathf.Clamp(primary, 0, count - 1) : Step(focus, count, dir, wrap);

        /// <summary>The action Enter takes on such a card: the one in focus, or the primary one while nothing is.</summary>
        public static int EnterTakes(int focus, int count, int primary) => focus >= 0 && focus < count ? focus : primary;
    }

    /// <summary>
    /// The story's overlay (original ui/hud.js + ui/dialog.js), built in code: chapter and clock, the objective card,
    /// battery and bag chips, the four condition bars, label-tagged toasts, captions, letterbox, tension vignette, hurt
    /// flash and fades; plus the modal dialog (lines then choices), story cards and time-skip interstitials.
    /// Implements IStoryHud and the typed part of IStoryUi.
    /// </summary>
    public class StoryOverlay : MonoBehaviour, IStoryHud
    {
        public static StoryOverlay Instance { get; private set; }

        /// <summary>
        /// The objective plate's bottom edge in screen pixels (0 = the screen's bottom) while it shows, else null. Panels
        /// that stack up from the bottom-left (the held extinguisher's) stop under it instead of growing over it.
        /// </summary>
        public float? ObjectiveBottomPx
        {
            get
            {
                if (!_objective || !_objective.activeInHierarchy) return null;
                var c = new Vector3[4];
                ((RectTransform)_objective.transform).GetWorldCorners(c); // a screen-space overlay canvas: corners are pixels
                return c[0].y;
            }
        }

        // Info labels (original ui/dom.js LABELS and style.css .tag-*).
        static readonly Dictionary<string, (string text, Color color)> Labels = new()
        {
            ["official"] = ("공식 안내", Hex("#6fe0d2")),
            ["site"] = ("현장 확인", Hex("#8cc2ff")),
            ["neighbor"] = ("이웃에게 들음", Hex("#c6b3ff")),
            ["rumor"] = ("소문·미확인", Hex("#c4cbce")),
            ["self"] = ("내 기록", Hex("#ffd27f")),
        };
        static readonly (string key, string label, bool worse)[] StatRows =
        {
            ("health", "체력", false), ("thirst", "갈증", true), ("fatigue", "피로", true), ("tension", "긴장", true),
        };

        static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }
        // The HUD's plates: translucent dark slate (HudTheme), rounded; their text carries a shadow for pale walls.
        static readonly Color PanelBg = HudTheme.Slate;
        static readonly Color Red = Hex("#e5484d");

        Canvas _canvas;
        RectTransform _root;
        // The roaming HUD (chapter, clock, objective, chips, toasts, stats, compass, minimap, stamina, keys, banner): one
        // layer that fades out under a modal window. The talk box, captions, letterbox and fades stay on the root.
        RectTransform _hud;
        CanvasGroup _hudGroup;
        readonly ToastQueue _toastQ = new();
        readonly List<string> _toastLabels = new(8);
        GameObject _torchChip;
        bool _torchOn;
        // chapter banner and objective flash (original hud.js setChapter / setObjective)
        GameObject _banner;
        CanvasGroup _bannerGroup;
        Text _bannerNo, _bannerTitle;
        float _bannerAt = -100;
        bool _bannerPending;
        string _lastChapter, _lastObjective;
        CanvasGroup _objFlash;
        float _flashAt = -100;
        bool _flashPending;
        // key strip
        CanvasGroup _keysGroup;
        readonly KeyStripTimer _keyTimer = new();
        // minimap: the last frame (drawn when the map shows again) and the level it was drawn for
        Newtonsoft.Json.Linq.JObject _lastMap;
        string _hostLevel;
        bool _mapDirty;

        /// <summary>A story dialog (Talk) is on screen: GameHud keeps its dot and prompt off.</summary>
        public static bool TalkOpen { get; private set; }
        Text _chapterNo, _chapterTitle, _clock, _objTitle, _objBody, _objSteps, _battery, _bag, _captionSpeaker, _captionText;
        GameObject _objective, _batteryChip, _bagChip, _caption, _stats, _letterTop, _letterBottom;
        Image _bagFill, _vignette, _hurt, _fade;
        GameObject _smokeHint, _topLeft;
        RectTransform _chapterBg;
        readonly Dictionary<GameObject, bool> _cineHidden = new();
        /// <summary>One meter of the vitals plate: label, track, fill, word; the trail lags behind a loss.</summary>
        sealed class MeterRow
        {
            public RectTransform Root;
            public Image Fill, Trail;
            public Text Word, Label;
            public RectTransform Track;
            public float Shown = 1, TrailK = 1, LossAt = -10;
        }
        MeterRow _healthRow, _staminaRow, _exposureRow;
        readonly Dictionary<string, Text> _miniStats = new();
        RectTransform _statsRt, _statsRule;
        bool _exposureOn;
        int _vitalsFont, _objFont; // the label sizes the vitals and objective were laid out at (글자 크기 can change under them)
        float _health = 100, _danger, _sinceBeat = 10, _beatEvery;
        AudioSource _heart;
        RectTransform _toasts;
        float _hurtLevel, _tension;
        static readonly Color HurtTint = new Color(0.16f, 0.13f, 0.1f);
        int _captionToken;
        bool _hidden, _batteryWanted, _bagWanted, _statsWanted = true;
        Text _keysText;
        bool _keysPov, _keysWalk, _keysDemo;

        // Compass strip, minimap, stamina bar and key strip (original hud.js 59-68): each is wanted by the story or the
        // player's state, and shows only while the HUD is up and no cutscene runs.
        HudCompass _compass;
        RectTransform _mapRoot;
        HudMinimap _minimap;
        GameObject _keys;
        Image _staminaFill;
        bool _cinematic, _compassWanted, _mapWanted, _staminaWanted;
        float _staminaShown = -1;
        bool _windedShown;
        /// <summary>The level layout the minimap draws (walk zones, solids); the host sets it.</summary>
        public Func<string, AiOn.Levels.LevelLayout> MapLayout;
        /// <summary>A layout solid's live off state (doors, closures, gates; the host's level state); null: as authored.</summary>
        public Func<AiOn.Levels.LevelLayout.SolidBox, bool> MapSolidOff;
        /// <summary>Fills the solids the story added at runtime (rubble); the host sets it.</summary>
        public Action<List<AiOn.Levels.LevelLayout.SolidBox>> MapExtraSolids;
        readonly List<AiOn.Levels.LevelLayout.SolidBox> _mapExtra = new();

        // the chips are 52 tall from 24 px down: the minimap and the toasts start under them
        const float MapSize = 240, MapTop = 88, ToastTop = 88, ToastW = 600, ChapterMinW = 240, ChapterMaxW = 600, ChapterPad = 16;
        static readonly Color StaminaOk = Hex("#7fe0a0"), StaminaWinded = Hex("#ff8a6a");

        void Awake()
        {
            Instance = this;
            _canvas = UiKit.ScreenCanvas("StoryOverlay", 150);
            _canvas.transform.SetParent(transform, false);
            _root = (RectTransform)_canvas.transform;
            Build();
            CompanionPanel.Ensure(); // 도우미 모드 (shows itself only while the setting is on)
            Hide(); // the whole HUD waits for the Director's Hud.Show() (original hud.js: .hud starts hidden)
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            // Torn down mid-card or mid-talk (title return, scene teardown): the awaits that would close them never resume,
            // so the counts they hold go now, or the next run starts with the HUD faded out and no dot or prompt.
            for (int i = _scopes.Count - 1; i >= 0; i--) _scopes[i].Dispose();
            _scopes.Clear();
            _talkDepth = 0; TalkOpen = false;
            GameHud.Cinematic = false;
            DecisionMoment.Reset();
            StagePresentation.DebugOff(); // a staged-look preview left on does not follow the player into the next run
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _talkDepth = 0; TalkOpen = false; DemoKeyHint.On = false; }

        /// <summary>The cards, time skips and talks open now (ModalScope): OnDestroy lets go of what they hold.</summary>
        readonly List<ModalScope> _scopes = new(4);

        static readonly Color ObjBody = Hex("#c9d2d6");
        // the goal plate: 540 wide, so a 22 px step line holds about 24 syllables before it wraps
        const float ObjX = 24, ObjW = 500, ObjPlateW = ObjX + ObjW + 16;
        Text _objEyebrow;
        RectTransform _clockBg;
        float _objY = 134;
        // the top-right chips (battery, torch, bag): 52 tall, as wide as their words
        const float ChipH = 52, ChipGap = 10, BatteryMinW = 180, BagMinW = 240;
        // the smoke hint's parts, laid out to their words (LayoutSmokeHint)
        RectTransform _smokeKey;
        Text _smokeKeyText, _smokeText;

        /// <summary>
        /// The top edge of the vitals plate (bottom-left), in canvas units from the bottom of the screen; 0 while it is not
        /// shown. 도우미 모드's chip sits above it.
        /// </summary>
        public float VitalsTop => _stats && _stats.activeInHierarchy && _statsRt ? HudTheme.Edge + _statsRt.sizeDelta.y : 0;

        // ---------- layout ----------

        void Build()
        {
            // Effects under everything else.
            _vignette = UiKit.Box("Vignette", _root, new Color(0.35f, 0, 0, 0));
            UiKit.Fill(_vignette.rectTransform);
            _vignette.sprite = RadialSprite();
            // a dim, dusty edge when health drops (not a red flash: the game shows no injuries)
            _hurt = UiKit.Box("Hurt", _root, new Color(HurtTint.r, HurtTint.g, HurtTint.b, 0));
            UiKit.Fill(_hurt.rectTransform);
            _hurt.sprite = _vignette.sprite;

            _letterTop = UiKit.Box("LetterTop", _root, Color.black).gameObject;
            Anchor((RectTransform)_letterTop.transform, new Vector2(0, 1), new Vector2(1, 1), 0, 110);
            _letterBottom = UiKit.Box("LetterBottom", _root, Color.black).gameObject;
            Anchor((RectTransform)_letterBottom.transform, new Vector2(0, 0), new Vector2(1, 0), 0, 110);
            _letterTop.SetActive(false); _letterBottom.SetActive(false);

            _hud = UiKit.Rect("Hud", _root); UiKit.Fill(_hud);
            _hudGroup = _hud.gameObject.AddComponent<CanvasGroup>();
            _hudGroup.blocksRaycasts = false; _hudGroup.interactable = false;

            // Top-left: chapter, clock, objective.
            var tl = UiKit.Rect("TopLeft", _hud); UiKit.At(tl, 28, 24, ChapterMaxW, 560);
            _topLeft = tl.gameObject;
            // A soft dark plate behind the chapter lines: the shadow alone left them ghostly over a pale ceiling. The
            // chapter number is the eyebrow (amber, small), the chapter's name the heading under it. LayoutTopLeft stacks
            // them, the clock and the goal by their measured heights, so a larger 글자 크기 pushes down instead of overlapping.
            _chapterBg = HudTheme.Plate("ChapterBg", tl).rectTransform;
            UiKit.At(_chapterBg, 0, 0, ChapterMinW, 74); // one left edge with the clock and objective, never narrower than the clock
            _chapterNo = UiKit.LabelPx("ChapterNo", tl, "", Readability.Small, UiKit.Amber, style: FontStyle.Bold);
            _chapterTitle = UiKit.LabelPx("ChapterTitle", tl, "", Readability.Button, HudTheme.Text, style: FontStyle.Bold);
            foreach (var t in new[] { _chapterNo, _chapterTitle }) // readable over a bright wall or sky
            {
                var sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, 0.75f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            }
            var clockBg = _clockBg = HudTheme.Plate("Clock", tl).rectTransform; UiKit.At(clockBg, 0, 82, ChapterMinW, 40);
            _clock = HudTheme.Shadowed(UiKit.LabelPx("Text", clockBg, "", HudTheme.Value, HudTheme.Text, TextAnchor.MiddleCenter));
            _clock.horizontalOverflow = HorizontalWrapMode.Overflow; // one line; the plate grows to it (SizeClock)
            UiKit.Fill(_clock.rectTransform);
            // The mission: the one thing on the HUD set in the title size. A teal bar down its left edge marks it out.
            var obj = HudTheme.Plate("Objective", tl).rectTransform; UiKit.At(obj, 0, _objY, ObjPlateW, 230);
            _objective = obj.gameObject;
            var accent = UiKit.Box("Accent", obj, HudTheme.Accent).rectTransform;
            accent.anchorMin = new Vector2(0, 0); accent.anchorMax = new Vector2(0, 1); accent.pivot = new Vector2(0, 0.5f);
            accent.offsetMin = new Vector2(0, 10); accent.offsetMax = new Vector2(4, -10);
            // eyebrow, the goal as the heading, a short body, then the steps (LayoutObjective stacks them by height)
            _objEyebrow = UiKit.LabelPx("Eyebrow", obj, "현재 목표", Readability.Small, HudTheme.Accent, style: FontStyle.Bold);
            UiKit.At(_objEyebrow.rectTransform, ObjX, 14, ObjW, 24);
            _objTitle = HudTheme.Shadowed(UiKit.LabelPx("Title", obj, "", HudTheme.Title, HudTheme.Text, style: FontStyle.Bold)); UiKit.At(_objTitle.rectTransform, ObjX, 42, ObjW, 38);
            _objBody = HudTheme.Shadowed(UiKit.LabelPx("Body", obj, "", HudTheme.Body, ObjBody)); UiKit.At(_objBody.rectTransform, ObjX, 84, ObjW, 56);
            _objSteps = HudTheme.Shadowed(UiKit.LabelPx("Steps", obj, "", HudTheme.Body, HudTheme.Text)); UiKit.At(_objSteps.rectTransform, ObjX, 140, ObjW, 96);
            // The amber border that flashes twice when the goal changes (style.css .hud-objective.flash).
            var fl = UiKit.Rect("Flash", obj); UiKit.Fill(fl, -3, -3);
            _objFlash = fl.gameObject.AddComponent<CanvasGroup>(); _objFlash.alpha = 0; _objFlash.blocksRaycasts = false;
            foreach (var (a0, a1, o0, o1) in new[]
            {
                (new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -3), Vector2.zero), (new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 3)),
                (new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(3, 0)), (new Vector2(1, 0), new Vector2(1, 1), new Vector2(-3, 0), Vector2.zero),
            })
            {
                var bar = UiKit.Box("Edge", fl, UiKit.Amber).rectTransform;
                bar.anchorMin = a0; bar.anchorMax = a1; bar.offsetMin = o0; bar.offsetMax = o1;
            }
            _objective.SetActive(false);
            LayoutTopLeft();

            // Top-right: battery and bag chips, toasts under them (LayoutChips sizes them to their words, right to left).
            _batteryChip = Chip("Battery", BatteryMinW, out _battery);
            _bagChip = Chip("Bag", BagMinW, out _bag);
            _bag.rectTransform.offsetMin = new Vector2(_bag.rectTransform.offsetMin.x, 14); // the words above the load meter
            var meter = UiKit.Box("Meter", _bagChip.transform, new Color(1, 1, 1, 0.12f)).rectTransform;
            meter.anchorMin = new Vector2(0, 0); meter.anchorMax = new Vector2(1, 0); meter.pivot = new Vector2(0.5f, 0);
            meter.offsetMin = new Vector2(16, 7); meter.offsetMax = new Vector2(-16, 13);
            _bagFill = UiKit.Box("Fill", meter, UiKit.Teal);
            _bagFill.rectTransform.anchorMin = Vector2.zero; _bagFill.rectTransform.anchorMax = new Vector2(0, 1);
            _bagFill.rectTransform.offsetMin = _bagFill.rectTransform.offsetMax = Vector2.zero;
            _batteryChip.SetActive(false); _bagChip.SetActive(false);
            // The torch glyph left of the battery chip while the phone light is on (SetTorch).
            var torch = HudTheme.Plate("Torch", _hud).rectTransform;
            torch.anchorMin = torch.anchorMax = torch.pivot = new Vector2(1, 1); torch.anchoredPosition = new Vector2(-28 - BatteryMinW - ChipGap, -24); torch.sizeDelta = new Vector2(ChipH, ChipH);
            var ti = UiKit.Icon("Glyph", torch, "\U0001F526", 24, UiKit.Amber); UiKit.Fill(ti.rectTransform, 10, 10);
            _torchChip = torch.gameObject;
            _torchChip.SetActive(false);
            LayoutChips();

            _toasts = UiKit.Rect("Toasts", _hud);
            _toasts.anchorMin = _toasts.anchorMax = _toasts.pivot = new Vector2(1, 1);
            _toasts.anchoredPosition = new Vector2(-28, -ToastTop); _toasts.sizeDelta = new Vector2(ToastW, 600);
            var v = _toasts.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10; v.childAlignment = TextAnchor.UpperRight; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false;

            // Bottom-left: vitals. Health and stamina as meters, smoke exposure only while there is smoke, then the slow
            // needs (thirst, fatigue, tension) as coloured words.
            var st = HudTheme.Plate("Stats", _hud).rectTransform;
            st.anchorMin = st.anchorMax = st.pivot = new Vector2(0, 0); st.anchoredPosition = new Vector2(HudTheme.Edge, HudTheme.Edge);
            _stats = st.gameObject; _statsRt = st;
            _healthRow = Meter(st, "Health", "체력");
            _staminaRow = Meter(st, "Stamina", "기력");
            _staminaRow.Fill.color = StaminaOk;
            _staminaFill = _staminaRow.Fill;
            _exposureRow = Meter(st, "Exposure", "연기 노출");
            _statsRule = UiKit.Box("Rule", st, HudTheme.Hairline).rectTransform;
            for (int i = 1; i < StatRows.Length; i++)
            {
                var t = UiKit.LabelPx(StatRows[i].key, st, "", HudTheme.Label, HudTheme.Muted, TextAnchor.MiddleLeft);
                _miniStats[StatRows[i].key] = t;
            }
            LayoutVitals(false);

            BuildMapParts();
            BuildBanner();

            // Caption: bottom centre, above the prompt.
            // a subtitle: the speaker as a small amber eyebrow, the words at reading size, about 40 syllables a line
            var cap = HudTheme.Plate("Caption", _root, dense: true).rectTransform;
            cap.anchorMin = cap.anchorMax = cap.pivot = new Vector2(0.5f, 0); cap.anchoredPosition = new Vector2(0, 300); cap.sizeDelta = new Vector2(CaptionW, 90);
            _caption = cap.gameObject;
            _captionSpeaker = UiKit.LabelPx("Speaker", cap, "", Readability.Small, UiKit.Amber, style: FontStyle.Bold); UiKit.At(_captionSpeaker.rectTransform, CaptionPad, 14, CaptionW - CaptionPad * 2, 26);
            _captionText = UiKit.LabelPx("Text", cap, "", CaptionSize, UiKit.Ink); UiKit.At(_captionText.rectTransform, CaptionPad, 42, CaptionW - CaptionPad * 2, 44);
            foreach (var t in new[] { _captionSpeaker, _captionText }) { var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.6f); sh.effectDistance = new Vector2(1, -1); }
            _caption.SetActive(false);

            // The smoke escape's key hint (original hud.js smokeHint): why to get low, while the smoke grade is up.
            var hint = HudTheme.Plate("SmokeHint", _hud, dense: true).rectTransform;
            hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(0.5f, 0); hint.anchoredPosition = new Vector2(0, 164); hint.sizeDelta = new Vector2(420, 52);
            _smokeKey = UiKit.Box("Key", hint, new Color(1, 1, 1, 0.14f)).rectTransform;
            _smokeKeyText = UiKit.LabelPx("K", _smokeKey, "C", Readability.Small, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Fill(_smokeKeyText.rectTransform);
            _smokeText = UiKit.LabelPx("Text", hint, "몸을 낮추면 연기를 덜 마신다", Readability.Body, UiKit.Ink, TextAnchor.MiddleLeft);
            _smokeText.horizontalOverflow = HorizontalWrapMode.Overflow; // one line; the plate grows to it
            _smokeHint = hint.gameObject;
            LayoutSmokeHint();
            _smokeHint.SetActive(false);

            _fade = UiKit.Box("Fade", _root, new Color(0, 0, 0, 0));
            UiKit.Fill(_fade.rectTransform);
            _fade.raycastTarget = false;
        }

        void BuildMapParts()
        {
            // Compass strip: top centre (360 x 34 in the original, x1.3 here like the rest of the HUD).
            var cr = UiKit.Rect("Compass", _hud);
            cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0.5f, 1); cr.anchoredPosition = new Vector2(0, -16); cr.sizeDelta = new Vector2(470, 44);
            cr.gameObject.AddComponent<CanvasRenderer>();
            _compass = cr.gameObject.AddComponent<HudCompass>();
            _compass.raycastTarget = false;
            cr.gameObject.SetActive(false);

            // Minimap: top right under the battery / bag chips, a dark disc with the map clipped to it.
            _mapRoot = UiKit.Rect("Minimap", _hud);
            _mapRoot.anchorMin = _mapRoot.anchorMax = _mapRoot.pivot = new Vector2(1, 1);
            _mapRoot.anchoredPosition = new Vector2(-28, -MapTop); _mapRoot.sizeDelta = new Vector2(MapSize, MapSize);
            var shadow = UiKit.Box("Shadow", _mapRoot, new Color(0, 0, 0, 0.35f));
            shadow.sprite = HudDraw.DiscSprite; UiKit.Fill(shadow.rectTransform, -6, -6); shadow.rectTransform.anchoredPosition = new Vector2(0, -4);
            var disc = UiKit.Box("Disc", _mapRoot, new Color32(8, 12, 15, 230));
            disc.sprite = HudDraw.DiscSprite; UiKit.Fill(disc.rectTransform);
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var mr = UiKit.Rect("Map", disc.transform); UiKit.Fill(mr);
            mr.gameObject.AddComponent<CanvasRenderer>();
            _minimap = mr.gameObject.AddComponent<HudMinimap>();
            _minimap.raycastTarget = false;
            var ring = UiKit.Box("Ring", _mapRoot, new Color(1, 1, 1, 0.22f));
            ring.sprite = HudDraw.RingSprite; UiKit.Fill(ring.rectTransform);
            float e = MapSize / 2 - 14;
            foreach (var (t, x, y, north) in new[] { ("N", 0f, e, true), ("S", 0f, -e, false), ("E", e, 0f, false), ("W", -e, 0f, false) })
            {
                var b = UiKit.Box("Badge" + t, _mapRoot, new Color32(8, 12, 15, 217));
                b.sprite = HudDraw.DiscSprite;
                var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(26, 26);
                // a letter inside a small disc: print size (exempt from the 18 px floor, never under 14)
                var letter = UiKit.Print("T", rt, t, 16, north ? Hex("#ff5a4a") : Hex("#e8eef0"), TextAnchor.MiddleCenter, FontStyle.Bold);
                letter.horizontalOverflow = HorizontalWrapMode.Overflow; letter.verticalOverflow = VerticalWrapMode.Overflow;
                UiKit.Fill(letter.rectTransform);
            }
            _mapRoot.gameObject.SetActive(false);

            // The key strip (hud-keys): bottom right on a dark rounded plate, from the one key table (UiKeys). It fades
            // after 20 s of roaming and comes back for 8 s on H and on each level entry.
            var plate = UiKit.Box("Keys", _hud, HudTheme.Slate);
            plate.sprite = HudDraw.RoundedSprite; plate.type = Image.Type.Sliced;
            var pr = plate.rectTransform; pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(1, 0); pr.anchoredPosition = new Vector2(-28, 24);
            var ph = plate.gameObject.AddComponent<HorizontalLayoutGroup>();
            ph.padding = new RectOffset(20, 20, 12, 12); ph.childControlWidth = true; ph.childControlHeight = true; ph.childForceExpandWidth = false; ph.childForceExpandHeight = false;
            var pf = plate.gameObject.AddComponent<ContentSizeFitter>();
            pf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize; pf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // the keys in near-white bold (the strip's own tags), their words in the muted ink: 20 px, rows 1.25 apart
            var keys = UiKit.LabelPx("Text", plate.transform, UiKeys.StripText(6), Readability.Small, HudTheme.Muted, TextAnchor.LowerRight);
            _keysText = keys;
            keys.lineSpacing = 1.25f;
            keys.horizontalOverflow = HorizontalWrapMode.Overflow; // three fixed rows: a key never parts from its word
            _keysGroup = plate.gameObject.AddComponent<CanvasGroup>(); _keysGroup.alpha = 0; _keysGroup.blocksRaycasts = false;
            _keys = plate.gameObject;
            _keys.SetActive(false);
        }

        // the vitals plate: 344 wide; a meter row is as tall as its label needs (at least 28), 4 apart
        const float VitalsW = 344, VitalsPad = 16, MeterH = 28, MeterGap = 4;

        MeterRow Meter(RectTransform parent, string name, string label)
        {
            var row = UiKit.Rect(name, parent);
            float w = VitalsW - VitalsPad * 2;
            var lab = HudTheme.Shadowed(UiKit.LabelPx("Label", row, label, HudTheme.Label, HudTheme.Muted, TextAnchor.MiddleLeft));
            UiKit.At(lab.rectTransform, 0, 0, 84, MeterH);
            var track = UiKit.Box("Track", row, HudTheme.Track).rectTransform; UiKit.At(track, 88, 10, w - 88 - 62, 6);
            var trail = UiKit.Box("Trail", track, new Color(1, 1, 1, 0.6f));
            var fill = UiKit.Box("Fill", track, HudTheme.Accent);
            fill.sprite = HudTheme.GradientSprite;
            foreach (var im in new[] { trail, fill })
            {
                im.rectTransform.anchorMin = Vector2.zero; im.rectTransform.anchorMax = Vector2.one;
                im.rectTransform.offsetMin = im.rectTransform.offsetMax = Vector2.zero;
            }
            var word = UiKit.LabelPx("Word", row, "", HudTheme.Label, HudTheme.Text, TextAnchor.MiddleRight, FontStyle.Bold); // no shadow: it smears small bold text
            UiKit.At(word.rectTransform, w - 58, 0, 58, MeterH);
            return new MeterRow { Root = row, Fill = fill, Trail = trail, Word = word, Label = lab, Track = track };
        }

        /// <summary>Stacks the vitals rows; the exposure meter takes a row only while there is smoke.</summary>
        void LayoutVitals(bool exposure)
        {
            float w = VitalsW - VitalsPad * 2, y = 14;
            // The label column fits the widest label (연기 노출 at 글자 크기 150% is wider than 84 px and wrapped onto the
            // rows around it); the track gives up the difference. Rows and the word column grow with the text size.
            float labelW = 84, rowH = MeterH;
            foreach (var row in new[] { _healthRow, _staminaRow, _exposureRow })
                if (row.Label)
                {
                    labelW = Mathf.Max(labelW, Mathf.Ceil(row.Label.preferredWidth) + 2);
                    rowH = Mathf.Max(rowH, Mathf.Ceil(row.Label.preferredHeight) + 4);
                }
            float wordW = Mathf.Max(62, Mathf.Ceil((_healthRow.Word ? _healthRow.Word.fontSize : HudTheme.Label) * 2.2f) + 6); // two syllables (좋음, 숨참)
            labelW = Mathf.Min(labelW, w - wordW - 40);
            _vitalsFont = _healthRow.Label ? _healthRow.Label.fontSize : 0;
            foreach (var row in new[] { _healthRow, _staminaRow, _exposureRow })
            {
                if (row.Label) UiKit.At(row.Label.rectTransform, 0, 0, labelW, rowH);
                if (row.Track) UiKit.At(row.Track, labelW + 6, Mathf.Round((rowH - 6) / 2), w - labelW - 6 - wordW - 6, 6);
                if (row.Word) UiKit.At(row.Word.rectTransform, w - wordW, 0, wordW, rowH);
                bool on = row != _exposureRow || exposure;
                SetActive(row.Root.gameObject, on);
                if (!on) continue;
                UiKit.At(row.Root, VitalsPad, y, w, rowH);
                y += rowH + MeterGap;
            }
            // someone else's POV (서연, 어르신): only her two meters; thirst / fatigue / tension are 정민's needs
            bool pov = _povName != null;
            SetActive(_statsRule.gameObject, !pov);
            foreach (var t in _miniStats.Values) SetActive(t.gameObject, !pov);
            if (pov) { _statsRt.sizeDelta = new Vector2(VitalsW, y + 10); return; }
            y += 4;
            UiKit.At(_statsRule, VitalsPad, y, w, 1);
            y += 9;
            int i = 0;
            float cellH = 26; // a word that wraps in its third (마음  조금 불안, or any of them at 글자 크기 150%) grows the row, not past the plate
            foreach (var t in _miniStats.Values)
            {
                UiKit.At(t.rectTransform, VitalsPad + i++ * (w / 3f), y, w / 3f, 26);
                if (!string.IsNullOrEmpty(t.text)) cellH = Mathf.Max(cellH, Mathf.Ceil(t.preferredHeight));
            }
            foreach (var t in _miniStats.Values) t.rectTransform.sizeDelta = new Vector2(w / 3f, cellH);
            _statsRt.sizeDelta = new Vector2(VitalsW, y + cellH + 12);
        }

        static void SetMeter(MeterRow row, float k, Color color, string word)
        {
            if (!row.Fill || !row.Word) return;
            k = Mathf.Clamp01(k);
            if (k < row.Shown - 0.004f) row.LossAt = Time.unscaledTime; // the trail holds, then drains
            if (k > row.TrailK) row.TrailK = k;
            row.Shown = k;
            row.Fill.rectTransform.anchorMax = new Vector2(k, 1);
            row.Fill.color = color;
            if (row.Word.text != word) row.Word.text = word;
            row.Word.color = color;
        }

        void PlayHeart(float volume)
        {
            if (!_heart)
            {
                _heart = gameObject.AddComponent<AudioSource>();
                _heart.playOnAwake = false; _heart.spatialBlend = 0; _heart.priority = 40;
            }
            float v = volume * AiOn.Settings.AudioBus.Effects;
            if (v > 0.001f) _heart.PlayOneShot(AiOn.Story.ProceduralAudio.Heartbeat(), v);
        }

        static void SetActive(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }

        void BuildBanner()
        {
            // The chapter banner (hud.js .hud-banner): centred near 30 % from the top, the number in amber over the title.
            var b = UiKit.Rect("Banner", _hud);
            b.anchorMin = b.anchorMax = b.pivot = new Vector2(0.5f, 1); b.anchoredPosition = new Vector2(0, -290); b.sizeDelta = new Vector2(1400, 120);
            _bannerGroup = b.gameObject.AddComponent<CanvasGroup>(); _bannerGroup.alpha = 0; _bannerGroup.blocksRaycasts = false;
            // a soft dark pool behind the words: they read over a white wall or sky
            // A faint pool sized to the words (SizeBannerBacking): a stand-in for the original's wide blurred text-shadow,
            // not a visible plate.
            var pool = UiKit.Box("Backing", b, new Color(0.02f, 0.03f, 0.04f, 0.32f));
            pool.sprite = HudDraw.SoftSprite;
            var pr = pool.rectTransform; pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0.5f); pr.anchoredPosition = new Vector2(0, -4); pr.sizeDelta = new Vector2(700, 200);
            _bannerBacking = pr;
            _bannerNo = UiKit.LabelPx("No", b, "", Readability.Button, UiKit.Amber, TextAnchor.UpperCenter, FontStyle.Bold);
            UiKit.At(_bannerNo.rectTransform, 0, 0, 1400, 32);
            _bannerTitle = UiKit.LabelPx("Title", b, "", 52, UiKit.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            UiKit.At(_bannerTitle.rectTransform, 0, 38, 1400, 72);
            foreach (var t in new[] { _bannerNo, _bannerTitle })
            {
                var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.85f); sh.effectDistance = new Vector2(2, -2);
                var wide = t.gameObject.AddComponent<Outline>(); wide.effectColor = new Color(0, 0, 0, 0.28f); wide.effectDistance = new Vector2(3, -3);
            }
            _banner = b.gameObject;
            _banner.SetActive(false);
        }

        RectTransform _bannerBacking;

        void SizeBannerBacking()
        {
            // the title under the number by their measured heights (a larger 글자 크기 does not run them together)
            float noH = Mathf.Max(32, Mathf.Ceil(_bannerNo.preferredHeight));
            UiKit.At(_bannerNo.rectTransform, 0, 0, 1400, noH);
            UiKit.At(_bannerTitle.rectTransform, 0, noH + 6, 1400, 72);
            float th = Mathf.Max(72, Mathf.Ceil(_bannerTitle.preferredHeight));
            UiKit.At(_bannerTitle.rectTransform, 0, noH + 6, 1400, th);
            ((RectTransform)_banner.transform).sizeDelta = new Vector2(1400, noH + 6 + th);
            float w = Mathf.Max(_bannerNo.preferredWidth, _bannerTitle.preferredWidth);
            _bannerBacking.sizeDelta = new Vector2(Mathf.Clamp(w * 1.5f + 120, 360, 1100), 200);
        }

        GameObject Chip(string name, float w, out Text text)
        {
            var c = HudTheme.Plate(name, _hud).rectTransform;
            c.anchorMin = c.anchorMax = c.pivot = new Vector2(1, 1); c.anchoredPosition = new Vector2(-28, -24); c.sizeDelta = new Vector2(w, ChipH);
            text = HudTheme.Shadowed(UiKit.LabelPx("Text", c, "", HudTheme.Value, HudTheme.Text, TextAnchor.MiddleCenter));
            text.horizontalOverflow = HorizontalWrapMode.Overflow; // one line: the chip grows to it (LayoutChips)
            UiKit.Fill(text.rectTransform, 14, 4);
            return c.gameObject;
        }

        /// <summary>
        /// The top-right chips from the right edge: the phone chip, the torch glyph (while the light is on), then the bag,
        /// each as wide as its words need at the current 글자 크기 (never narrower than before), 10 px apart.
        /// </summary>
        void LayoutChips()
        {
            if (!_battery || !_bag || !_torchChip) return;
            float x = -28;
            var b = (RectTransform)_batteryChip.transform;
            float bw = Mathf.Max(BatteryMinW, Mathf.Ceil(_battery.preferredWidth) + 32);
            b.anchoredPosition = new Vector2(x, -24); b.sizeDelta = new Vector2(bw, ChipH);
            x -= bw + ChipGap;
            var t = (RectTransform)_torchChip.transform;
            t.anchoredPosition = new Vector2(x, -24); t.sizeDelta = new Vector2(ChipH, ChipH);
            if (_torchOn) x -= ChipH + ChipGap;
            var g = (RectTransform)_bagChip.transform;
            g.anchoredPosition = new Vector2(x, -24); g.sizeDelta = new Vector2(Mathf.Max(BagMinW, Mathf.Ceil(_bag.preferredWidth) + 36), ChipH);
            _chipFont = _battery.fontSize;
        }

        int _chipFont;

        /// <summary>The smoke hint's key cap and line, sized to the words at the current 글자 크기.</summary>
        void LayoutSmokeHint()
        {
            if (!_smokeKey || !_smokeText) return;
            float key = Mathf.Max(34, Mathf.Ceil(_smokeKeyText.preferredHeight) + 8);
            float textW = Mathf.Ceil(_smokeText.preferredWidth) + 4, textH = Mathf.Ceil(_smokeText.preferredHeight);
            float h = Mathf.Max(52, Mathf.Max(key, textH) + 16);
            UiKit.At(_smokeKey, 14, Mathf.Round((h - key) / 2), key, key);
            UiKit.At(_smokeText.rectTransform, 14 + key + 12, 0, textW, h);
            ((RectTransform)_smokeHint.transform).sizeDelta = new Vector2(14 + key + 12 + textW + 20, h);
        }

        /// <summary>
        /// The chapter plate, the clock and the goal stacked from the top by their measured heights: the eyebrow (chapter
        /// number), the chapter's name, then the clock plate and the goal plate under it, 8 and 12 px apart.
        /// </summary>
        void LayoutTopLeft()
        {
            if (!_chapterNo || !_chapterTitle || !_clockBg) return;
            float w = ChapterMaxW - ChapterPad * 2;
            UiKit.At(_chapterNo.rectTransform, ChapterPad, 8, w, 24);
            float noH = Mathf.Max(24, Mathf.Ceil(_chapterNo.preferredHeight));
            UiKit.At(_chapterNo.rectTransform, ChapterPad, 8, w, noH);
            float titleY = 8 + noH + 2;
            UiKit.At(_chapterTitle.rectTransform, ChapterPad, titleY, w, 30);
            float titleH = Mathf.Max(30, Mathf.Ceil(_chapterTitle.preferredHeight));
            UiKit.At(_chapterTitle.rectTransform, ChapterPad, titleY, w, titleH);
            float bgH = titleY + titleH + 10;
            float textW = Mathf.Max(_chapterNo.preferredWidth, _chapterTitle.preferredWidth);
            _chapterBg.gameObject.SetActive(textW > 0);
            UiKit.At(_chapterBg, 0, 0, Mathf.Clamp(Mathf.Ceil(textW) + ChapterPad * 2, ChapterMinW, ChapterMaxW), bgH);
            float clockY = bgH + 8, clockH = Mathf.Max(40, Mathf.Ceil(_clock.preferredHeight) + 14);
            UiKit.At(_clockBg, 0, clockY, ChapterMinW, clockH);
            SizeClock();
            _objY = clockY + clockH + 12;
            LayoutObjective();
        }

        /// <summary>The clock plate as wide as its words (never narrower than the chapter plate's least).</summary>
        void SizeClock()
        {
            if (!_clockBg || !_clock) return;
            _clockBg.sizeDelta = new Vector2(Mathf.Max(ChapterMinW, Mathf.Ceil(_clock.preferredWidth) + 32), _clockBg.sizeDelta.y);
        }

        static void Anchor(RectTransform rt, Vector2 min, Vector2 max, float x, float h)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = new Vector2(0.5f, min.y);
            rt.offsetMin = new Vector2(x, 0); rt.offsetMax = new Vector2(-x, 0); rt.sizeDelta = new Vector2(0, h);
            rt.anchoredPosition = Vector2.zero;
        }

        static Sprite RadialSprite()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                    float a = Mathf.SmoothStep(0.35f, 1.15f, Mathf.Sqrt(dx * dx + dy * dy));
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // ---------- IStoryHud ----------

        public void SetClock(string text) { if (_clock) { _clock.text = text ?? ""; SizeClock(); } } // a story step can land while the app quits

        bool _mind;
        Stats _lastStats;

        /// <summary>
        /// 「임시 거처의 하루」: the tension row reads 마음 with calm words (ShelterLifeLogic.MindWord) while on. The same stat
        /// and colours as 긴장; nothing else on the plate changes.
        /// </summary>
        public void SetMindMode(bool on)
        {
            if (_mind == on) return;
            _mind = on;
            if (_lastStats != null) SetStats(_lastStats);
        }

        public void SetStats(Stats s)
        {
            if (s == null || !this) return; // the overlay is already gone (a modal resolving while the app quits)
            _lastStats = s;
            if (_povName != null) return; // her meters are on the plate: 정민's come back with EndPovVitals
            if (!_statsWanted) { _statsWanted = true; ShowPart(_stats, !_hidden); }
            _health = (float)s.Health;
            string hw = GameRules.StatWord("health", s.Health); // the one word table, shared with the cards and the debrief
            SetMeter(_healthRow, _health / 100f, HudTheme.StatColor(hw), hw);
            bool relayout = false;
            foreach (var (key, label, _) in StatRows)
            {
                if (!_miniStats.TryGetValue(key, out var t)) continue;
                double v = key switch { "thirst" => s.Thirst, "fatigue" => s.Fatigue, _ => s.Tension };
                string w = GameRules.StatWord(key, v);
                bool mind = _mind && key == "tension";
                string text = $"{(mind ? "마음" : label)}  <b><color=#{ColorUtility.ToHtmlStringRGB(HudTheme.StatColor(w))}>{(mind ? ShelterLifeLogic.MindWord(v) : w)}</color></b>";
                if (t.text != text) { t.text = text; relayout = true; }
            }
            if (relayout) LayoutVitals(_exposureOn); // the word cells fit their new text
        }

        public void SetBattery(double percent)
        {
            _batteryWanted = true;
            if (!this || !_battery) return; // quitting: the HUD is already destroyed while the title loop still runs
            ShowPart(_batteryChip, !_hidden);
            int p = (int)Math.Floor(PhoneLogic.ClampBattery(percent) + 0.5); // the phone screen's rounding (JS Math.round), so both read the same %
            _battery.text = $"휴대폰 {p}%";
            _battery.color = p <= 15 ? Red : p <= 30 ? UiKit.Amber : UiKit.Ink;
            LayoutChips();
        }

        string _povName;

        /// <summary>The plate shows the POV character's own meters (서연, 어르신), labelled with her name.</summary>
        public bool PovVitalsOn => _povName != null;

        /// <summary>
        /// Someone else's POV (서연's relay, 304호 어르신's stairs): the vitals plate shows HER 체력 and 기력, labelled
        /// "서연 체력" / "서연 기력" so they are not read as 정민's; his need words (thirst, fatigue, tension) step aside. The
        /// 기력 bar keeps its per-frame feed (the controller's stamina, which the host gives her own value for the POV).
        /// The label column grows to the longer label (Readability: boxes grow, text never shrinks).
        /// </summary>
        public void SetPovVitals(string name, double health)
        {
            if (!this || _healthRow == null || string.IsNullOrEmpty(name)) return; // not built yet / quitting
            bool relabel = _povName != name;
            _povName = name;
            if (!_statsWanted) { _statsWanted = true; ShowPart(_stats, !_hidden); }
            if (relabel)
            {
                if (_healthRow.Label) _healthRow.Label.text = name + " 체력";
                if (_staminaRow.Label) _staminaRow.Label.text = name + " 기력";
                LayoutVitals(_exposureOn);
            }
            _health = (float)health;
            string hw = GameRules.StatWord("health", health);
            SetMeter(_healthRow, _health / 100f, HudTheme.StatColor(hw), hw);
        }

        /// <summary>Back to 정민: his labels, his need words and his last stats at once.</summary>
        public void EndPovVitals()
        {
            if (_povName == null) return;
            _povName = null;
            if (!this || _healthRow == null) return;
            if (_healthRow.Label) _healthRow.Label.text = "체력";
            if (_staminaRow.Label) _staminaRow.Label.text = "기력";
            LayoutVitals(_exposureOn);
            if (_lastStats != null) SetStats(_lastStats);
        }

        /// <summary>Hides the stats panel until the next SetStats (the director no longer uses it: a POV shows her own meters).</summary>
        public void HideStats()
        {
            _statsWanted = false;
            ShowPart(_stats, false);
        }

        /// <summary>Hides the phone chip until the next SetBattery (someone else's POV: it is not their phone).</summary>
        public void HideBattery()
        {
            _batteryWanted = false;
            ShowPart(_batteryChip, false);
        }

        public void SetBag(double? weightKg, double limitKg)
        {
            _bagWanted = weightKg.HasValue;
            ShowPart(_bagChip, weightKg.HasValue && !_hidden);
            if (!weightKg.HasValue) return;
            _bag.text = $"가방 {BagDrill.FormatKg(weightKg.Value)} / {BagDrill.FormatKg(limitKg)}";
            LayoutChips();
            float k = (float)(weightKg.Value / Math.Max(0.01, limitKg));
            _bagFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1);
            _bagFill.color = k > 1 ? Red : k > 0.8f ? UiKit.Amber : UiKit.Teal;
        }

        public void SetTension(double amount01) => _tension = Mathf.Clamp01((float)amount01);
        public void SetStamina(double amount01) => SetStamina(amount01, false);

        /// <summary>hud.setStamina(v, winded): the bar fills with what is left and turns orange while you are winded.</summary>
        public void SetStamina(double amount01, bool winded)
        {
            float k = Mathf.Clamp01((float)amount01);
            _staminaWanted = k <= 0.995f || winded;
            if (Mathf.Abs(k - _staminaShown) > 0.002f) { _staminaShown = k; _staminaFill.rectTransform.anchorMax = new Vector2(k, 1); _staminaRow.Trail.rectTransform.anchorMax = new Vector2(k, 1); }
            if (winded != _windedShown)
            {
                _windedShown = winded;
                _staminaFill.color = winded ? StaminaWinded : StaminaOk;
                _staminaRow.Word.text = winded ? "숨참" : ""; _staminaRow.Word.color = StaminaWinded;
            }
        }
        public void Prompt(string label) { } // the interact prompt is GameHud's

        /// <summary>
        /// A label-tagged toast. While a modal window is open it waits and comes out after it closes (0.6 s apart); the
        /// "메모:" echo of an alert the popup shows is dropped; at most two official toasts are up at once.
        /// </summary>
        public void Toast(string text, string label, int ms)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_toastQ.IsAlertEcho(text)) return;
            if (UiScreen.OpenCount > 0 || _toastQ.Pending > 0) { _toastQ.Enqueue(text, label, ms); return; }
            ShowToast(text, label, ms);
        }

        /// <summary>Above every window (UiScreen orders are 220 and up), so a Notice shows over a card or a screen.</summary>
        public const int NoticeOrder = 400;
        GameObject _notice;

        /// <summary>
        /// A short line at the top, over everything (cards and screens included), for a key the player just pressed
        /// (교사용 모드's first F10: "press again"). A toast waits for open windows to close, which is too late for that.
        /// </summary>
        public void Notice(string text, int ms)
        {
            if (!this || string.IsNullOrEmpty(text)) return;
            if (_notice) Destroy(_notice);
            var go = new GameObject("Notice", typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true; canvas.sortingOrder = NoticeOrder;
            UiKit.Fill((RectTransform)go.transform);
            var plate = UiKit.Box("Plate", go.transform, new Color(0.05f, 0.08f, 0.09f, 0.94f)).rectTransform;
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0.5f, 1);
            plate.anchoredPosition = new Vector2(0, -36); plate.sizeDelta = new Vector2(820, 64);
            var line = UiKit.LabelPx("Text", plate, EasyKorean.Of(text), Readability.Button, UiKit.Ink, TextAnchor.MiddleCenter);
            // the plate fits the line: wider for a long one (to 1400), taller when it wraps or the text is larger
            plate.sizeDelta = new Vector2(Mathf.Clamp(Mathf.Ceil(line.preferredWidth) + 72, 820, 1400), 64);
            UiKit.Fill(line.rectTransform, 32, 0);
            plate.sizeDelta = new Vector2(plate.sizeDelta.x, Mathf.Max(64, Mathf.Ceil(line.preferredHeight) + 24));
            Read(text); // low vision: said as well
            _notice = go;
            _ = DropNotice(go, ms / 1000f);
        }

        async Task DropNotice(GameObject go, float seconds)
        {
            await Wait(seconds); // unscaled: a decision card slows time
            if (go) Destroy(go);
        }

        /// <summary>The alert popup's text (the phone's 안전안내문자 / 위급재난문자): a "메모:" toast repeating it is dropped.</summary>
        public void SetAlert(string text) => _toastQ.AlertText = text;

        void ShowToast(string text, string label, int ms)
        {
            var key = label != null && Labels.ContainsKey(label) ? label : "self";
            var (tagText, tagColor) = Labels[key];
            text = EasyKorean.Of(text); // 쉬운 한국어: the plain wording when there is one
            text = Readability.Rich(text, UiKit.Ink); // the readability pass once, here: the view shows it as given and the queue compares it
            // At most two official notices on screen: the oldest one makes way.
            _toastLabels.Clear(); _toastTexts.Clear();
            for (int i = 0; i < _toasts.childCount; i++)
            {
                var c = _toasts.GetChild(i);
                _toastLabels.Add(c.name);
                var tx = c.Find("Text") is { } tt ? tt.GetComponent<Text>() : null;
                _toastTexts.Add(tx ? tx.text : null);
            }
            // the same advice again (two sourced facts that say nearly the same): it takes the older card's place
            int evict = ToastQueue.RepeatIndex(_toastLabels, _toastTexts, key, text);
            if (evict < 0) evict = ToastQueue.EvictIndex(_toastLabels, key);
            if (evict >= 0) Detach(_toasts.GetChild(evict));
            // icon, source tag and the text as given (the child named "Text": RepeatIndex above reads it back)
            var bg = ToastView.Build(_toasts, key, tagText, tagColor, text);
            bg.transform.SetAsLastSibling();
            // Destroy is deferred to the end of the frame: detach first, or childCount never drops and this never ends
            // (a fifth toast while four are up froze the game in the smoke escape).
            while (_toasts.childCount > 4) Detach(_toasts.GetChild(0));
            // up long enough to be read: never shorter than the reading-time floor, whatever the caller asked for
            Destroy(bg.gameObject, Mathf.Max(1.2f, ReadTime.ToastMs(ms, text) / 1000f));
        }

        readonly List<string> _toastTexts = new();

        static void Detach(Transform t)
        {
            t.SetParent(null, false);
            Destroy(t.gameObject);
        }

        public async Task Caption(string text, string speaker = null, int? ms = null)
        {
            int token = ++_captionToken;
            _caption.SetActive(!string.IsNullOrEmpty(text));
            Readability.Set(_captionSpeaker, speaker ?? "");
            text = EasyKorean.Of(text);
            Readability.Set(_captionText, text ?? "");
            // The plate fits its lines: a long caption (or any at 글자 크기 150%) wraps inside it, not onto the scene. No
            // speaker: no empty row above the words.
            float w = CaptionW - CaptionPad * 2;
            UiKit.At(_captionText.rectTransform, CaptionPad, 0, w, 44);
            bool named = !string.IsNullOrEmpty(speaker);
            float sh = named ? Mathf.Max(26, Mathf.Ceil(_captionSpeaker.preferredHeight)) : 0;
            float th = Mathf.Max(32, Mathf.Ceil(_captionText.preferredHeight));
            float ty = 14 + (named ? sh + 6 : 0);
            UiKit.At(_captionSpeaker.rectTransform, CaptionPad, 14, w, Mathf.Max(1, sh));
            UiKit.At(_captionText.rectTransform, CaptionPad, ty, w, th);
            ((RectTransform)_caption.transform).sizeDelta = new Vector2(CaptionW, ty + th + 16);
            int wait = ms ?? Math.Min(7000, 1500 + (text?.Length ?? 0) * 60);
            await Wait(wait / 1000f);
            if (token == _captionToken) _caption.SetActive(false);
        }

        public void ClearCaption() { _captionToken++; _caption.SetActive(false); }

        /// <summary>The caption plate's width and side padding (984 px of line: about 40 syllables at 26 px) and its text size.</summary>
        const float CaptionW = 1040, CaptionPad = 28;
        const int CaptionSize = Readability.Read + 1;

        public void SetObjective(string title, string body, IReadOnlyList<ObjectiveStep> steps)
        {
            Companion.SetObjective(title, body, steps); // 도우미 모드's hint reads the goal as the story set it
            _objectiveEasy = EasyKorean.On;
            title = EasyKorean.Of(title); body = EasyKorean.Of(body); steps = EasyKorean.Steps(steps);
            _objective.SetActive(!string.IsNullOrEmpty(title) && !_hidden);
            Readability.Set(_objTitle, title ?? "");
            Readability.Set(_objBody, body ?? "");
            Readability.Set(_objSteps, StepsText(steps)); // the done steps' grey lifted to the muted ink on the dark plate
            LayoutObjective();
            // A new goal or a step ticked: the plate's border flashes amber twice (hud.js .flash).
            var key = string.IsNullOrEmpty(title) ? null : title + "\n" + _objSteps.text;
            if (key != null && key != _lastObjective) { _flashPending = true; _flashAt = -100; } // Update starts it where it can be seen
            _lastObjective = key;
        }

        /// <summary>
        /// The panel fits its text: no empty box under a one-line goal, no steps spilling out under a long one, and a
        /// title that wraps (a long goal, or 글자 크기 150%) pushes the body down instead of drawing over it.
        /// </summary>
        void LayoutObjective()
        {
            _objFont = _objTitle.fontSize;
            float eyH = _objEyebrow ? Mathf.Max(24, Mathf.Ceil(_objEyebrow.preferredHeight)) : 24;
            if (_objEyebrow) UiKit.At(_objEyebrow.rectTransform, ObjX, 14, ObjW, eyH);
            float titleY = 14 + eyH + 4;
            UiKit.At(_objTitle.rectTransform, ObjX, titleY, ObjW, 38); // measure at the full width
            float titleH = Mathf.Max(36, Mathf.Ceil(_objTitle.preferredHeight));
            UiKit.At(_objTitle.rectTransform, ObjX, titleY, ObjW, titleH);
            float bodyY = titleY + titleH + 4;
            float bodyH = string.IsNullOrEmpty(_objBody.text) ? 0 : Mathf.Ceil(_objBody.preferredHeight);
            float stepsH = string.IsNullOrEmpty(_objSteps.text) ? 0 : Mathf.Ceil(_objSteps.preferredHeight);
            float y = bodyY + bodyH + (bodyH > 0 ? 12 : 0); // a paragraph's gap between the body and the steps
            UiKit.At(_objBody.rectTransform, ObjX, bodyY, ObjW, Mathf.Max(1, bodyH));
            UiKit.At(_objSteps.rectTransform, ObjX, y, ObjW, Mathf.Max(1, stepsH));
            UiKit.At((RectTransform)_objective.transform, 0, _objY, ObjPlateW, y + stepsH + 18);
        }

        /// <summary>
        /// The objective's step lines: ✓ done, ○ to do; exclusive options (ObjectiveStep.Choice) are ◇ under one
        /// "다음 중 하나를 고르세요" line, so six endings do not read as six boxes to tick.
        /// </summary>
        public static string StepsText(IReadOnlyList<ObjectiveStep> steps)
        {
            if (steps == null || steps.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            bool choiceHead = false;
            foreach (var s in steps)
            {
                if (s == null) continue;
                if (sb.Length > 0) sb.Append('\n');
                if (s.Choice)
                {
                    if (!choiceHead) { choiceHead = true; sb.Append("<color=#9aa6ad>다음 중 하나를 고르세요</color>\n"); }
                    sb.Append(s.Done ? "<color=#3cc6b5>◆</color>  <color=#9aa6ad>" + s.Text + "</color>" : "<color=#f2b33d>◇</color>  " + s.Text);
                }
                else sb.Append(s.Done ? "<color=#3cc6b5>✓</color>  <color=#9aa6ad>" + s.Text + "</color>" : "○  " + s.Text);
            }
            return sb.ToString();
        }

        public void SetChapter(string title, string subtitle)
        {
            _chapterNo.text = title ?? ""; _chapterTitle.text = subtitle ?? "";
            var w = Mathf.Max(_chapterNo.preferredWidth, _chapterTitle.preferredWidth);
            LayoutTopLeft(); // the plate fits the lines; the clock and the goal follow under it
            // A new chapter: the centred banner (hud.js setChapter). While the HUD is hidden it waits for Show().
            var key = (title ?? "") + "|" + (subtitle ?? "");
            if (key == _lastChapter || w <= 0) return;
            _lastChapter = key;
            _bannerNo.text = title ?? ""; _bannerTitle.text = subtitle ?? "";
            SizeBannerBacking();
            // It waits while the HUD is hidden or a window / card is up (the HUD layer is faded out then): Update starts it.
            _bannerPending = true; _bannerAt = -100;
        }

        /// <summary>The phone light on / off: a small torch glyph by the battery chip (StoryDirector.ToggleFlashlight).</summary>
        public void SetTorch(bool on)
        {
            if (!_torchChip) return;
            _torchOn = on;
            ShowPart(_torchChip, on && !_hidden);
            LayoutChips(); // the bag chip moves over to make room
        }

        /// <summary>A HUD part on/off; during a cinematic only remembered for when the letterbox lifts.</summary>
        void ShowPart(GameObject go, bool on)
        {
            if (!go) return; // the HUD part is already gone (quitting, or a title return in the same frame)
            if (_cineHidden.ContainsKey(go)) _cineHidden[go] = on;
            else go.SetActive(on);
        }

        /// <summary>
        /// Letterbox on/off. Like the original (.hud.cinematic > * { opacity: 0 }) everything but the bars goes: the chapter
        /// and clock would sit under the cine title, the toasts over the shot. Off puts back what was showing.
        /// </summary>
        public void SetCinematic(bool on)
        {
            if (!this || !_letterTop) return; // play mode tearing down while a run starts (the landing resolves on destroy)
            _letterTop.SetActive(on); _letterBottom.SetActive(on);
            _cinematic = on;
            GameHud.Cinematic = on; // every GameHud (the persistent one, a level's own) drops the dot and the prompt
            if (_cineParts == null) _cineParts = new[] { _topLeft, _toasts.gameObject, _stats, _batteryChip, _bagChip, _torchChip };
            if (on)
            {
                foreach (var go in _cineParts)
                {
                    if (!_cineHidden.ContainsKey(go)) _cineHidden[go] = go.activeSelf;
                    go.SetActive(false);
                }
                return;
            }
            foreach (var kv in _cineHidden) if (kv.Key) kv.Key.SetActive(kv.Value);
            _cineHidden.Clear();
            // a hidden HUD (after the run, the gallery, the records) stays hidden when the letterbox lifts
            _topLeft.SetActive(!_hidden); _toasts.gameObject.SetActive(true);
            _stats.SetActive(!_hidden && _statsWanted);
            if (_mapWanted) _mapDirty = true;
        }

        GameObject[] _cineParts;

        public void Hurt(double amount01) => _hurtLevel = Mathf.Clamp01(_hurtLevel + (float)amount01);
        public void Show()
        {
            // puts back what the story set while hidden (the overlay starts hidden, so the first objective may come first)
            _hidden = false;
            ShowPart(_topLeft, true);
            ShowPart(_stats, _statsWanted);
            ShowPart(_batteryChip, _batteryWanted);
            ShowPart(_bagChip, _bagWanted);
            ShowPart(_torchChip, _torchOn);
            _objective.SetActive(!string.IsNullOrEmpty(_objTitle.text));
            if (_mapWanted) _mapDirty = true;
        }

        /// <summary>The whole roaming HUD goes: chapter and clock, objective, chips, stats, compass, minimap, keys, banner.</summary>
        public void Hide()
        {
            _hidden = true;
            _objective.SetActive(false);
            ShowPart(_topLeft, false);
            ShowPart(_stats, false); ShowPart(_batteryChip, false); ShowPart(_bagChip, false); ShowPart(_torchChip, false);
            _bannerAt = -100;
        }

        public void SetMap(Newtonsoft.Json.Linq.JObject map)
        {
            _mapWanted = map != null;
            _lastMap = map;
            if (map == null) return;
            if (_hidden || _cinematic) { _mapDirty = true; return; }
            DrawMap(map);
        }

        void DrawMap(Newtonsoft.Json.Linq.JObject map)
        {
            _mapDirty = false;
            _mapExtra.Clear();
            MapExtraSolids?.Invoke(_mapExtra);
            _minimap.SetMap(map, MapLayout?.Invoke((string)map["level"]), MapSolidOff, _mapExtra);
        }

        /// <summary>Heading in degrees clockwise from north; null hides the strip.</summary>
        public void SetCompass(double? yaw)
        {
            _compassWanted = yaw.HasValue;
            if (yaw.HasValue && !_hidden && !_cinematic) _compass.SetHeading(yaw.Value);
        }

        /// <summary>Black over the whole screen (0..1) over seconds.</summary>
        public async Task FadeTo(double black, double seconds)
        {
            float from = _fade.color.a, to = Mathf.Clamp01((float)black), t = 0, dur = Mathf.Max(0.001f, (float)seconds);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                _fade.color = new Color(0, 0, 0, Mathf.Lerp(from, to, t / dur));
                await Task.Yield();
            }
            _fade.color = new Color(0, 0, 0, to);
        }

        bool _objectiveEasy;

        void Update()
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            // 쉬운 한국어 switched in the settings: the goal on screen is shown again in the new wording at once
            if (_objectiveEasy != EasyKorean.On && Companion.ObjectiveTitle != null)
                SetObjective(Companion.ObjectiveTitle, Companion.ObjectiveBody, Companion.ObjectiveSteps);
            _hurtLevel = Mathf.MoveTowards(_hurtLevel, 0, dt * 0.8f);
            _hurt.color = new Color(HurtTint.r, HurtTint.g, HurtTint.b, _hurtLevel * 0.55f);
            // Tension edge: a muted, capped red — at 0.45 a saturated maroon swallowed the dark blackout scenes.
            bool smoke = AiOn.Levels.EnvironmentController.SmokeActive && !_hidden;
            if (_smokeHint.activeSelf != smoke) _smokeHint.SetActive(smoke);

            // Danger (tension, low health, smoke): the red edge beats with a heartbeat that quickens as it rises. One
            // signal, two channels (sight and sound); under reduce-motion the edge holds steady instead of pulsing.
            bool reduceFx = AiOn.Rendering.AtmosphereDirector.ReduceMotion;
            bool quiet = _hidden || _cinematic || UiScreen.OpenCount > 0;
            _danger = HudMotion.Approach(_danger, quiet ? 0 : DangerMath.Level(_tension, _health, AiOn.Levels.EnvironmentController.SmokeLevel), 2f, dt);
            _sinceBeat += dt;
            if (_danger > DangerMath.HeartFrom && !quiet)
            {
                if (_sinceBeat >= _beatEvery)
                {
                    _sinceBeat = 0;
                    _beatEvery = 60f / DangerMath.Bpm(_danger);
                    PlayHeart(DangerMath.HeartVolume(_danger));
                }
            }
            else _beatEvery = 0; // the next one lands as soon as the danger is back
            _vignette.color = new Color(0.18f, 0.05f, 0.05f, DangerMath.EdgeAlpha(_tension, _danger, DangerMath.Beat(_sinceBeat), reduceFx));

            // Vitals: the exposure meter while there is smoke, the health trail draining after a loss.
            if (smoke != _exposureOn) { _exposureOn = smoke; LayoutVitals(smoke); }
            else if (_healthRow.Label && _healthRow.Label.fontSize != _vitalsFont) LayoutVitals(_exposureOn); // 글자 크기 changed
            if (_objTitle.fontSize != _objFont) LayoutTopLeft(); // the chapter plate, clock and goal (it ends with LayoutObjective)
            if (_battery && _battery.fontSize != _chipFont) { LayoutChips(); LayoutSmokeHint(); }
            if (smoke)
            {
                float lv = AiOn.Levels.EnvironmentController.SmokeLevel;
                SetMeter(_exposureRow, lv, lv > 0.66f ? HudTheme.Danger : lv > 0.33f ? HudTheme.Warn : HudTheme.Muted, lv > 0.66f ? "위험" : lv > 0.33f ? "주의" : "낮음");
                _exposureRow.Trail.rectTransform.anchorMax = new Vector2(lv, 1);
            }
            float trail = HudMotion.Trail(_healthRow.TrailK, _healthRow.Shown, now - _healthRow.LossAt, dt);
            if (trail != _healthRow.TrailK || _healthRow.Trail.rectTransform.anchorMax.x != trail)
            {
                _healthRow.TrailK = trail;
                _healthRow.Trail.rectTransform.anchorMax = new Vector2(trail, 1);
            }

            // Under a modal window the roaming HUD fades out (0.15 s) and comes back after; the talk box and captions stay.
            float layer = HudVisibility.LayerAlpha(UiScreen.OpenCount);
            if (_hudGroup.alpha != layer) _hudGroup.alpha = Mathf.MoveTowards(_hudGroup.alpha, layer, dt / 0.15f);
            if (_toastQ.TryNext(now, UiScreen.OpenCount > 0, out var queued)) ShowToast(queued.Text, queued.Label, queued.Ms);

            // A new level: the minimap drops the last level's plan at once and redraws from the next frame for this one.
            var host = AiOn.Story.UnityStoryHost.Instance;
            var level = host ? host.LevelId : null;
            if (!ReferenceEquals(level, _hostLevel) && level != _hostLevel)
            {
                _hostLevel = level;
                _minimap.Clear();
                _mapDirty = true;
                _keyTimer.Show(KeyStripTimer.Again);
            }

            bool up = !_hidden && !_cinematic;
            SetActive(_compass.gameObject, HudVisibility.Part(_compassWanted, _hidden, _cinematic));
            bool map = HudVisibility.Part(_mapWanted, _hidden, _cinematic);
            if (map != _mapRoot.gameObject.activeSelf)
            {
                _mapRoot.gameObject.SetActive(map);
                _toasts.anchoredPosition = new Vector2(-28, -(map ? MapTop + MapSize + 20 : ToastTop)); // toasts go under the map
            }
            if (map && _mapDirty && _lastMap != null && (level == null || (string)_lastMap["level"] == level)) DrawMap(_lastMap);

            // The key strip: free roam only (a dialog or menu has its own keys), for a while after start, H and level entry.
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) _keyTimer.Show(KeyStripTimer.Again);
            // the editor only: Ctrl+Shift+F9 previews the staged look of talks, choices and cards, skin by skin
            if (Application.isEditor && kb != null && kb.f9Key.wasPressedThisFrame && kb.ctrlKey.isPressed && kb.shiftKey.isPressed)
                Notice("연출 화면 미리보기: " + StagePresentation.DebugLabel(StagePresentation.DebugCycle()), 1600);
            bool roaming = up && _compassWanted && !InputGate.Blocked;
            // someone else's turn: only their keys; a prepared run: F10 처음 화면으로 under them
            if (UiKeys.OtherPov != _keysPov || UiKeys.WalkOnly != _keysWalk || DemoKeyHint.On != _keysDemo)
            {
                _keysPov = UiKeys.OtherPov; _keysWalk = UiKeys.WalkOnly; _keysDemo = DemoKeyHint.On;
                if (_keysText) _keysText.text = DemoKeyHint.Strip(UiKeys.StripText(6, _keysPov, _keysWalk), _keysDemo);
                _keyTimer.Show(KeyStripTimer.Again);
            }
            bool keys = HudVisibility.KeyStrip(up, roaming, _keyTimer.Tick(roaming, dt)) && !UiKeys.StripSuppressed;
            float ka = Mathf.MoveTowards(_keysGroup.alpha, keys ? 1 : 0, dt / (keys ? 0.25f : 0.8f));
            if (ka != _keysGroup.alpha) _keysGroup.alpha = ka;
            SetActive(_keys, keys || ka > 0);

            // chapter banner and the objective's flash: each starts once the HUD is up and no window covers it
            if (ChapterBanner.ShouldStart(_bannerPending, _hidden, UiScreen.OpenCount)) { _bannerPending = false; _bannerAt = now; }
            if (ChapterBanner.ShouldStart(_flashPending, _hidden || _cinematic, UiScreen.OpenCount)) { _flashPending = false; _flashAt = now; }
            bool reduce = host && host.ReduceMotion;
            float ba = up || _cinematic ? ChapterBanner.Alpha(now - _bannerAt, reduce) : 0;
            if (_hidden) ba = 0;
            SetActive(_banner, ba > 0);
            if (ba > 0) _bannerGroup.alpha = ba;
            float fa = reduce ? 0 : ChapterBanner.Flash(now - _flashAt);
            if (fa != _objFlash.alpha) _objFlash.alpha = fa;
        }

        // ---------- low vision: the dialogue box, cards and time skips read themselves (OverlaySpeech) ----------

        AiOn.Settings.HostSettings _voice;

        /// <summary>Says this through the host's voice; HostSettings.Speak is silent outside the low-vision profile.</summary>
        void Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!_voice) _voice = FindFirstObjectByType<AiOn.Settings.HostSettings>();
            if (_voice) _voice.Speak(text);
        }

        /// <summary>움직임 줄이기 is on (the setting, as the camera and the story read it).</summary>
        static bool ReduceMotionNow
        {
            get { var host = AiOn.Story.UnityStoryHost.Instance; return AiOn.Rendering.AtmosphereDirector.ReduceMotion || (host && host.ReduceMotion); }
        }

        /// <summary>The low-vision profile is on: the voice reads each line whole, so nothing types itself out.</summary>
        static bool LowVisionNow
        {
            get { var host = AiOn.Story.UnityStoryHost.Instance; return host && host.settings != null && host.settings.Profile == "lowvision"; }
        }

        static async Task Wait(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end) await Task.Yield();
        }

        // ---------- dialog, cards, time skips (IStoryUi typed part) ----------

        /// <summary>Lines one at a time (Enter / Space / E / click), then the choices (click or 1-9). Returns the choice id.</summary>
        /// <summary>Raised when a dialog opens: speaker and role (TalkFacing turns the player toward that person).</summary>
        public static event System.Action<string, string> TalkStarted;
        /// <summary>Raised when that dialog closes (TalkFacing hands the camera back).</summary>
        public static event System.Action TalkEnded;
        /// <summary>Raised as each line (page) of a dialog shows, with its text as shown (TalkFacing moves the speaker's mouth for it).</summary>
        public static event System.Action<string> TalkLineShown;

        public async Task<string> Talk(TalkOptions o)
        {
            try { TalkStarted?.Invoke(o.Speaker, o.Role); } catch (System.Exception e) { Debug.LogException(e); }
            _talkDepth++; TalkOpen = true;
            try { return await TalkBody(o); }
            finally
            {
                _talkDepth = Mathf.Max(0, _talkDepth - 1); TalkOpen = _talkDepth > 0;
                try { TalkEnded?.Invoke(); } catch (System.Exception e) { Debug.LogException(e); }
            }
        }

        static int _talkDepth;

        /// <summary>The speaker name the story gives a choice the player makes alone, under pressure.</summary>
        public static bool IsJudgement(string speaker) => speaker == "판단";

        /// <summary>
        /// The talk box (TalkView) sized to its line, at the bottom: the centre stays free for the speaker. The line types
        /// itself out; in a staged scene (StagePresentation) the box is a slim subtitle plate.
        /// </summary>
        async Task<string> TalkBody(TalkOptions o)
        {
            if (!this) await Abandoned(); // the old run after a title return: no box under the destroyed root (left in the new scene)
            o = EasyKorean.Talk(o); // 쉬운 한국어: lines and choices as shown (the ids are the same)
            var lines = new List<string>();
            foreach (var l in o.Lines ?? new List<string>()) if (!string.IsNullOrEmpty(l)) lines.Add(l);
            if (lines.Count == 0) lines.Add("…");
            bool hasChoices = o.Choices != null && o.Choices.Count > 0;
            using var modal = new ModalScope(this, hasChoices);
            // A judgement under pressure: time slows and the world blurs behind the choices (DecisionMoment).
            using var moment = hasChoices && IsJudgement(o.Speaker) ? DecisionMoment.Begin() : null;
            // the line types itself out (one press finishes it, the next goes on); whole at once under 움직임 줄이기 and in
            // the low-vision profile, where the voice reads it
            bool type = TalkReveal.Enabled(ReduceMotionNow, LowVisionNow);
            RectTransform box = null;
            try
            {
                var view = TalkView.Build(_root, o, lines.Count, StagePresentation.Shown, _cinematic);
                box = view.Box;
                for (int i = 0; i < lines.Count; i++)
                {
                    bool waits = ContinueCue.Waits(i, lines.Count, hasChoices);
                    // drawn with its numbers accented; the voice and TalkLineShown get the line as the story wrote it
                    view.Show(i, lines.Count, ReadableText.Emphasize(lines[i], view.EmphasisHex), waits, o.Progress, type);
                    bool last = i == lines.Count - 1;
                    Read(OverlaySpeech.TalkLine(o, lines[i], i == 0, last && hasChoices)); // low vision: each line as it shows
                    try { TalkLineShown?.Invoke(lines[i]); } catch (System.Exception e) { Debug.LogException(e); }
                    if (!waits) break;
                    await Advance(this, view.Cue, view.Typer);
                }
                if (!hasChoices) return null;
                await Typed(this, view.Typer); // the question is all there before its answers come up
                // 도우미 모드: a judgement stops for the pair to talk it over before the choices come up (once per
                // judgement, not on each pass of a loop that asks it again; only the choices the player can still pick)
                if (IsJudgement(o.Speaker) || o.Role == "판단")
                    await CompanionPanel.Discuss(lines[lines.Count - 1], Companion.OpenChoices(o.Choices));
                return await Choose(box, o.Choices);
            }
            finally { if (box) Destroy(box.gameObject); }
        }

        /// <summary>
        /// The choices (ChoiceListView) stacked right above the talk box (8 px gap), one column as wide as the longest
        /// (520 to 1000 px), opaque: a key cap with the number that picks it, an icon from the label's words, the note
        /// (TalkChoice.Why) as a tag under it. Taken (TalkChoice.Taken) reads "✓" and dim; any other disabled choice is
        /// dimmer with a "⊘" and its reason, if it has one. In a staged scene they are chips beside the thing they are
        /// about (StagePresentation.Anchor), with a thin leader line.
        /// Picked by a click or 1-9 as before; the arrows / d-pad / stick move a focus that Enter, Space or the pad's A
        /// then takes (those keys do nothing until the focus was moved, so pressing through the talk never picks).
        /// </summary>
        async Task<string> Choose(RectTransform box, List<TalkChoice> choices)
        {
            if (!this) await Abandoned(); // torn down before the choices were built (a title return): never resumes
            bool staged = StagePresentation.Shown;
            var tcs = new TaskCompletionSource<string>();
            ChoiceListView view = null;
            bool byKeys = false; // the focus was moved by the arrows or the pad (a pointer resting on a row is not a choice)
            try
            {
                view = ChoiceListView.Build(_root, choices, staged,
                    i => { if (!choices[i].Disabled && tcs.TrySetResult(choices[i].Id)) UiSound.Play("confirm"); },
                    (i, on) =>
                    {
                        if (view == null) return;
                        if (on) { UiSound.Play("tick"); byKeys = false; view.SetFocus(i); }
                        else if (view.Focus == i && !byKeys) view.SetFocus(-1);
                    });
                // the top of the talk box, from the bottom of the screen
                float talkTop = box ? box.anchoredPosition.y + box.sizeDelta.y : TalkView.Bottom + TalkView.MinH;
                if (staged) view.PlaceStaged(_root, talkTop); else view.Dock(new Vector2(0, talkTop + ChoiceListView.Gap));
                await Task.Yield();
                float armAt = Time.unscaledTime + CardFocus.ArmSeconds; // the key that opened the choices is still down
                while (!tcs.Task.IsCompleted)
                {
                    if (!this) await Abandoned(); // torn down under the choices (a title return): never resumes
                    if (staged) view.PlaceStaged(_root, talkTop); // the camera may move: the chips stay beside their anchor
                    var kb = Keyboard.current; var pad = Gamepad.current;
                    if (kb != null)
                        for (int i = 0; i < choices.Count && i < 9; i++)
                            if (!choices[i].Disabled && (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) && tcs.TrySetResult(choices[i].Id))
                                UiSound.Play("confirm");
                    if (!tcs.Task.IsCompleted && Time.unscaledTime >= armAt)
                    {
                        int dir = 0;
                        if (kb != null) dir = kb.downArrowKey.wasPressedThisFrame ? 1 : kb.upArrowKey.wasPressedThisFrame ? -1 : 0;
                        if (dir == 0 && pad != null)
                            dir = pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame ? 1
                                : pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame ? -1 : 0;
                        if (dir != 0)
                        {
                            int next = ChoiceFocus.Step(view.Focus, view.Open, dir);
                            if (next >= 0)
                            {
                                byKeys = true;
                                view.SetFocus(next);
                                UiSound.Play("tick");
                                Read((next + 1) + "번, " + OverlaySpeech.Plain(choices[next].Label)); // low vision: the choice in focus
                            }
                        }
                        else if (byKeys && view.Focus >= 0)
                        {
                            bool take = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
                            if (take && tcs.TrySetResult(choices[view.Focus].Id)) UiSound.Play("confirm");
                        }
                    }
                    await Task.Yield();
                }
                return await tcs.Task;
            }
            finally { if (view != null) view.Destroy(); }
        }

        /// <summary>
        /// A choice's first line and its second (null: none). The second is TalkChoice.Why (an open choice's note, as the
        /// original's choice-note, or a locked one's reason), or for a disabled choice without one, a trailing "(…)" of
        /// its label ("라디오를 켠다 (라디오가 없다)"), kept verbatim. An open choice's label stays whole.
        /// </summary>
        public static (string head, string why) ChoiceParts(TalkChoice c)
        {
            var label = c?.Label ?? "";
            if (c == null) return (label, null);
            if (!string.IsNullOrEmpty(c.Why)) return (label, c.Why);
            if (!c.Disabled || c.Taken) return (label, null);
            int open = label.LastIndexOf(" (", StringComparison.Ordinal);
            if (open > 0 && label.EndsWith(")", StringComparison.Ordinal)) return (label.Substring(0, open), label.Substring(open + 1));
            return (label, null);
        }

        /// <summary>
        /// A story / notice card (CardView): a header band in the kind's skin, title, meta, the body as blocks, the
        /// action buttons pinned under them. Returns the action id. A body too tall for the screen scrolls inside the
        /// card. A "decision" card (a two-way choice) gets a larger title and equal-width buttons that light up under
        /// focus; an action with a Hint shows it as a consequence tag under its label. In a staged scene the card is a
        /// lower-third plate with no shade. The blocks stagger in: a confirm key pressed before they are all there
        /// shows them first, and confirms on the next press.
        /// </summary>
        public async Task<string> Card(CardOptions o)
        {
            if (!this) await Abandoned(); // the old run after a title return: no card under the destroyed root
            o = EasyKorean.Card(o); // 쉬운 한국어
            var actions = o.Actions != null && o.Actions.Count > 0 ? o.Actions : new List<CardAction> { new("ok", "확인", true) };
            bool decision = o.Kind == "decision";
            using var modal = new ModalScope(this, true, counts: true);
            using var moment = decision ? DecisionMoment.Begin() : null;
            string kindLabel = string.IsNullOrEmpty(o.Kind) ? null : KindLabel(o.Kind);
            CardView view = null;
            try
            {
                view = CardView.Build(_root, o, kindLabel, StagePresentation.Shown, _cinematic, ReduceMotionNow);
                Read(OverlaySpeech.Card(kindLabel, o, actions)); // low vision: the whole card, as the story wrote it
                var tcs = new TaskCompletionSource<string>();
                // the original's armedAfter(): nothing counts for the first 220 ms, so a key still held from the dialogue
                // before cannot pick an action on a card the player has not seen
                float armAt = Time.unscaledTime + CardFocus.ArmSeconds;
                CardActions buttons = null; // a decision starts with no button focused: Enter does nothing until one is chosen
                buttons = CardActions.Build(view.Actions, actions, view.Skin, decision,
                    i => { if (Time.unscaledTime >= armAt) tcs.TrySetResult(actions[i].Id); },
                    i => { if (decision && buttons != null) { buttons.Focus = i; buttons.Paint(); } }); // the pointer focuses too
                view.Fit(_root.rect.height);
                if (decision && Companion.Offered && Companion.CardDiscusses(o))
                {
                    // 도우미 모드: talk it over first (the card stays behind, its buttons wait)
                    await CompanionPanel.Discuss(o.Title, actions.ConvertAll(a => string.IsNullOrEmpty(a.Hint) ? a.Label : a.Label + " (" + a.Hint + ")"), atBottom: true);
                    armAt = Time.unscaledTime + CardFocus.ArmSeconds;
                }
                var primaryAction = actions.Find(a => a.Primary) ?? actions[0];
                int primaryIndex = actions.IndexOf(primaryAction);
                void Focus(int i)
                {
                    buttons.Focus = i; buttons.Paint(); UiSound.Play("tick");
                    if (i >= 0) Read(OverlaySpeech.Plain(actions[i].Label)); // low vision: the button in focus
                }
                // a confirm key while the blocks are still coming in shows them all; the next press confirms
                void Take(string id) { if (view.RevealPending) view.CompleteReveal(); else tcs.TrySetResult(id); }
                bool multi = !decision && actions.Count > 1;
                int frames = 0;
                float fitScale = TextScaler.Scale;
                while (!tcs.Task.IsCompleted)
                {
                    if (!this) await Abandoned(); // torn down under the card (a title return): never resumes
                    // fitted again one frame on, after the canvas has laid the card out for real, and whenever the
                    // 글자 크기 setting changes under an open card
                    if (frames == 1 || TextScaler.Scale != fitScale) { fitScale = TextScaler.Scale; view.Fit(_root.rect.height); }
                    if (frames < 2) frames++;
                    var kb = Keyboard.current; var pad = Gamepad.current;
                    // a decision's buttons take the up and down arrows for focus, unless its body scrolls: then they
                    // scroll (as on every other card) and left / right / A / D / Tab move the focus
                    bool arrowsFocus = decision && !view.Scrolls;
                    view.ScrollInput(kb, pad, arrowsFocus, Time.unscaledDeltaTime);
                    if (Time.unscaledTime >= armAt)
                    {
                        bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
                        bool space = kb != null && kb.spaceKey.wasPressedThisFrame;
                        bool south = pad != null && pad.buttonSouth.wasPressedThisFrame;
                        int padDir = pad == null ? 0
                            : pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame ? -1
                            : pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame ? 1 : 0;
                        if (decision)
                        {
                            bool tab = kb != null && kb.tabKey.wasPressedThisFrame;
                            int dir = kb == null ? 0
                                : kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || (arrowsFocus && kb.upArrowKey.wasPressedThisFrame) ? -1
                                : kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || (arrowsFocus && kb.downArrowKey.wasPressedThisFrame) ? 1
                                : tab ? (kb.shiftKey.isPressed ? -1 : 1) : 0;
                            if (dir == 0) dir = padDir;
                            if (dir != 0) Focus(CardFocus.Step(buttons.Focus, actions.Count, dir, tab));
                            else if ((enter || space || south) && buttons.Focus >= 0) Take(actions[buttons.Focus].Id);
                        }
                        else
                        {
                            if (multi)
                            {
                                // several buttons: Tab / Shift+Tab, the left and right arrows, the d-pad or the stick move
                                // a focus along them (the first move lands on the primary one); the pad's A takes the one
                                // in focus, and so does Enter. Until the focus is moved Enter takes the primary, as before.
                                bool tab = kb != null && kb.tabKey.wasPressedThisFrame;
                                int dir = kb == null ? 0
                                    : kb.leftArrowKey.wasPressedThisFrame ? -1 : kb.rightArrowKey.wasPressedThisFrame ? 1
                                    : tab ? (kb.shiftKey.isPressed ? -1 : 1) : 0;
                                if (dir == 0) { dir = padDir; tab = false; }
                                if (dir != 0 || (south && buttons.Focus < 0)) Focus(CardFocus.StepFromPrimary(buttons.Focus, actions.Count, dir, tab, primaryIndex));
                                else if (south) Take(actions[buttons.Focus].Id);
                                south = false;
                            }
                            // Enter takes the primary action (the one in focus, once the focus was moved); Space (and
                            // the pad's A) only when it is the one button
                            if (CardFocus.Confirms(actions.Count, enter, space || south))
                                Take(actions[CardFocus.EnterTakes(buttons.Focus, actions.Count, primaryIndex)].Id);
                        }
                    }
                    await Task.Yield();
                }
                return await tcs.Task;
            }
            finally { if (view != null) view.Destroy(); }
        }

        static string KindLabel(string kind) => kind switch
        {
            // the original ui/dialog.js KIND table; anything else shows as info. "decision" is the port's choice card.
            "alert" => "경보", "news" => "뉴스", "notice" => "안내문", "sms" => "문자", "decision" => "선택", "record" => "기록 카드", "anatomy" => "루머 해부", _ => "알아 둘 것",
        };

        /// <summary>
        /// A time skip: from -> to over a black screen, then the lines one at a time. Like the original's timeSkip, each
        /// line continues by itself after a reading-time delay (StoryScreens.TimeSkipMs, shown as a thin progress bar),
        /// or earlier on any key or click once 0.4 s have passed.
        /// </summary>
        public async Task TimeSkip(string from, string to, IReadOnlyList<string> text)
        {
            if (!this) await Abandoned(); // the old run after a title return (a cutscene that threw falls back here): never resumes
            using var modal = new ModalScope(this, false, counts: true);
            // as dark as the original's .96 veil (uGUI blends in linear space here)
            var shade = UiKit.Box("TimeSkip", _root, new Color(0, 0, 0, ScreenDecor.A(0.96f)), raycast: true).rectTransform; UiKit.Fill(shade);
            try
            {
                // one group centred on the screen, as the original's .skip-inner: when, the line, the 260 x 3 progress
                // track right under it and the ghost 계속 control; re-laid out per line so the bar follows the text
                RectTransform Top(Graphic gr, float w, float h)
                {
                    var rt = gr.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 1); rt.sizeDelta = new Vector2(w, h); return rt;
                }
                // when (the old time muted, the new one bold) as the heading, the line under it at the talk's size, about
                // 40 syllables a line
                var when = UiKit.LabelPx("When", shade, $"<color=#9aa6ad>{from}</color>   →   <b>{to}</b>", 32, UiKit.Ink, TextAnchor.MiddleCenter);
                var whenRt = Top(when, 1400, 48);
                var body = UiKit.LabelPx("Text", shade, "", TalkView.LineSize, UiKit.Ink, TextAnchor.UpperCenter);
                var bodyRt = Top(body, SkipBodyW, 40);
                // the original's .skip-progress: 260 x 3, a faint track the accent fills over the delay
                var track = UiKit.Box("Progress", shade, ScreenDecor.Over(Color.black, Color.white, 0.14f));
                var trackRt = Top(track, 260, 3);
                var fill = UiKit.Box("Fill", track.transform, UiKit.Teal).rectTransform;
                fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
                // dialog.js: btn('계속', { iconName: 'arrow', ghost: true }); any click on the screen continues, this included
                var cont = UiKit.ButtonPx("Continue", shade, "계속  →", Readability.Body, ScreenDecor.Over(Color.black, Color.white, 0.08f), UiKit.Dim);
                var contText = cont.GetComponentInChildren<Text>();
                var contRt = (RectTransform)cont.transform;
                contRt.anchorMin = contRt.anchorMax = new Vector2(0.5f, 0.5f); contRt.pivot = new Vector2(0.5f, 1); contRt.sizeDelta = new Vector2(140, 46);
                var contImg = cont.GetComponent<Image>(); contImg.sprite = ScreenDecor.Pill; contImg.type = Image.Type.Sliced;
                void Layout()
                {
                    float whenH = Mathf.Max(48, Mathf.Ceil(when.preferredHeight));
                    whenRt.sizeDelta = new Vector2(1400, whenH);
                    // the ghost button fits its words at the current 글자 크기
                    float contH = 46;
                    if (contText)
                    {
                        contH = Mathf.Max(46, Mathf.Ceil(contText.preferredHeight) + 16);
                        contRt.sizeDelta = new Vector2(Mathf.Max(140, Mathf.Ceil(contText.preferredWidth) + 48), contH);
                    }
                    float bodyH = string.IsNullOrEmpty(body.text) ? 0 : Mathf.Ceil(body.preferredHeight);
                    var ys = StoryScreens.SkipLayout(whenH, bodyH, 3, contH);
                    whenRt.anchoredPosition = new Vector2(0, ys[0]);
                    bodyRt.anchoredPosition = new Vector2(0, ys[1]); bodyRt.sizeDelta = new Vector2(SkipBodyW, Mathf.Max(1, bodyH));
                    trackRt.anchoredPosition = new Vector2(0, ys[2]);
                    contRt.anchoredPosition = new Vector2(0, ys[3]);
                }
                if (text == null || text.Count == 0) { Layout(); await SkipLine("", fill); return; }
                bool firstLine = true;
                foreach (var raw in text) { var t = EasyKorean.Of(raw); Readability.Set(body, t); Layout(); Read(OverlaySpeech.Skip(to, t, firstLine)); firstLine = false; await SkipLine(t, fill); }
            }
            finally { Destroy(shade.gameObject); }
        }

        /// <summary>The time skip's line width: about 40 syllables at the talk's 28 px.</summary>
        const float SkipBodyW = 1100;

        /// <summary>One time-skip line: fills the bar over the line's reading time, ending early on any key or click.</summary>
        static async Task SkipLine(string line, RectTransform fill)
        {
            float secs = StoryScreens.TimeSkipMs(line) / 1000f, t0 = Time.unscaledTime;
            while (true)
            {
                float k = (Time.unscaledTime - t0) / secs;
                if (fill) fill.anchorMax = new Vector2(Mathf.Clamp01(k), 1);
                if (k >= 1) return;
                if (AdvanceRequested) { AdvanceRequested = false; return; }
                if (Time.unscaledTime - t0 >= 0.4f && AnyPress()) return;
                await Task.Yield();
            }
        }

        /// <summary>Any key but Tab and the modifiers (the original's timeSkip onKey), a click, or the pad's south button.</summary>
        static bool AnyPress()
        {
            var kb = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame && !kb.tabKey.wasPressedThisFrame && !kb.shiftKey.wasPressedThisFrame
                && !kb.ctrlKey.wasPressedThisFrame && !kb.altKey.wasPressedThisFrame && !kb.leftMetaKey.wasPressedThisFrame && !kb.rightMetaKey.wasPressedThisFrame) return true;
            return (m != null && m.leftButton.wasPressedThisFrame) || (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>Set to advance the current line as if a key was pressed (tests and automation drive the dialog this way).</summary>
        public static bool AdvanceRequested;

        /// <summary>
        /// Waits for a fresh Enter / Space / E / click (the press that opened the screen does not count). While the line
        /// is still typing itself out (typer), that press shows the rest of it and the next one goes on. The cue (the talk
        /// box's "계속" mark) shows once the whole line is there and blinks (ContinueCue) until the press comes.
        /// </summary>
        static async Task Advance(StoryOverlay owner, Text cue, TalkTyper typer = null)
        {
            await Wait(0.22f);
            float shown = -1;
            try
            {
                while (true)
                {
                    if (!owner) await Abandoned(); // torn down under the talk (a title return): never resumes
                    if (AdvanceRequested) { AdvanceRequested = false; if (typer) typer.Complete(); return; }
                    bool typing = typer && typer.Typing;
                    var kb = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
                    bool press = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                        || (m != null && m.leftButton.wasPressedThisFrame) || (g != null && g.buttonSouth.wasPressedThisFrame);
                    if (press)
                    {
                        if (!typing) return;
                        typer.Complete();
                    }
                    else if (cue && !typing)
                    {
                        if (shown < 0) shown = Time.unscaledTime;
                        if (!cue.gameObject.activeSelf) cue.gameObject.SetActive(true);
                        var host = AiOn.Story.UnityStoryHost.Instance;
                        cue.canvasRenderer.SetAlpha(ContinueCue.Alpha(Time.unscaledTime - shown, host && host.ReduceMotion));
                    }
                    await Task.Yield();
                }
            }
            finally { if (cue) cue.gameObject.SetActive(false); }
        }

        /// <summary>
        /// Waits until a talk line has typed itself out (the last line before its choices); any key, click or pad button
        /// shows the rest at once. Returns at once when nothing is typing.
        /// </summary>
        static async Task Typed(StoryOverlay owner, TalkTyper typer)
        {
            float t0 = Time.unscaledTime;
            while (typer && typer.Typing)
            {
                if (!owner) await Abandoned(); // torn down under the talk (a title return): never resumes
                // (never longer than a few seconds, whatever became of the typing: the choices must come up)
                if (AdvanceRequested) { AdvanceRequested = false; typer.Complete(); } // used up, as Advance does
                else if (Time.unscaledTime - t0 > 6f || (Time.unscaledTime - t0 >= CardFocus.ArmSeconds && AnyPress())) typer.Complete();
                else await Task.Yield();
            }
            // the typer went with the overlay (a title return while the last line typed): the loop above ended on the
            // dead typer, so this is the check that keeps the old run from going on to its choices
            if (!owner) await Abandoned();
        }

        /// <summary>
        /// The await of a talk, choice or card whose overlay was destroyed (a title return mid-talk): a task that never
        /// completes and that nothing keeps, so the old run's chain is let go instead of touching the destroyed boxes the
        /// next time a key is pressed (StoryDirector.Stale stops the awaits that do come back).
        /// </summary>
        static Task Abandoned() => new TaskCompletionSource<bool>().Task;

        /// <summary>While a dialog or card is open the player is held and the cursor is free for clicking.</summary>
        sealed class ModalScope : IDisposable
        {
            readonly bool _cursor, _counts;
            readonly StoryOverlay _owner;
            bool _done;
            /// <summary>counts: a card or time skip, which the HUD fades under like a UiScreen (UiScreen.PushModal).</summary>
            public ModalScope(StoryOverlay owner, bool freeCursor, bool counts = false)
            {
                _owner = owner;
                // an overlay already destroyed (a title return; the old run's chain goes on to a talk or card): its
                // OnDestroy that would let go has run, so the scope holds nothing and the next run is not left frozen
                if (!owner) { _done = true; return; }
                _owner._scopes.Add(this);
                _cursor = freeCursor;
                _counts = counts;
                InputGate.Hold();
                if (_counts) UiScreen.PushModal();
                if (_cursor) PlayerInputReader.HoldPointer(); // choices and cards are clicked
            }
            /// <summary>Once only: the await's using, or the overlay's OnDestroy when that await never resumes.</summary>
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                _owner._scopes.Remove(this);
                InputGate.Release();
                if (_counts) UiScreen.PopModal();
                if (_cursor) PlayerInputReader.ReleasePointer();
            }
        }
    }
}
