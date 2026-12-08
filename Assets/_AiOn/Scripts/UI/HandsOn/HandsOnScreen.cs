// 손으로 익히기 ("handson"): the one screen every bench plays on. Most of the window is a modelling viewport (the bench's
// object on the HandsOnStudio turntable): a drag on empty space or on the object turns it, the wheel zooms, the view
// buttons (정면 / 옆 / 뒤 / 위) snap, parts carry thin leader-line names, and a part that can be handled now glows under
// the pointer with a hint of what a drag will do. On the left a rail of steps (an icon and a short title each, never a
// paragraph); under the picture one "지금" line, and when something goes wrong one amber line with the verified fact
// behind it. Nothing here is a modal inside the modal: the player never stops handling the object to read.
//
// Input: mouse (press, drag, hold, wheel), keyboard (arrows turn, 1-4 views, the bench's own action keys, A/D, Enter to
// finish, Esc twice to leave) and a gamepad. The bench decides what its parts do; this screen only routes. For the
// mobility, wheelchair and guardian profiles the bench's actions are buttons (no drag, no held key); low vision hears
// every line (HostSettings.Speak); reduce motion cuts between views. The screen never touches Time.timeScale.
//
// Other code reaches the open screen through Current (the player smoke test: Current.Skip() or Current.RunAuto()).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Game.HandsOn;
using AiOn.UI.Polish;
using AiOn.UI.Studio;
using AiOn.UI.Studio.Polish;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI.HandsOn
{
    public sealed partial class HandsOnScreen : UiScreen
    {
        public const float Width = 1840, Height = 1010;
        /// <summary>
        /// The picture (canvas units inside the window). Its size is the benches' StageUnits (RadioBench, UtilityHandles):
        /// it stays 1420 x 760 so their pointer maths holds; the rail and the footer grew around it instead.
        /// </summary>
        public const float StageX = 388, StageY = 136, StageW = 1420, StageH = 760;
        /// <summary>The step rail left of the picture.</summary>
        public const float RailX = 32, RailW = 340;
        /// <summary>The top of the footer (the key legend and the two buttons) and its buttons' size.</summary>
        public const float FooterY = StageY + StageH + 16, FooterButtonW = 240, FooterButtonH = 64;
        /// <summary>The "지금" plate's width: about 36 Hangul of the 24 px note text per line (Readability.LineWidth).</summary>
        public const float NowWidth = 1000, NowLeft = 108, NowPad = 32;
        /// <summary>Seconds after opening before any input counts (the key that opened the screen is still down).</summary>
        public const float OpenGuard = 0.22f;
        /// <summary>A press that moved less than this (canvas units) is a click, not a drag.</summary>
        public const float ClickSlop = 8f;
        /// <summary>The fallback pull when a part's travel points at the camera: this many canvas units down the screen is the whole travel.</summary>
        public const float BlindTravel = 170f;
        /// <summary>Seconds a hand-over may take before the screen closes anyway (a bench's HandOver that threw or hangs).</summary>
        public const float CloseWatchdog = 4f;
        /// <summary>Seconds a scripted solve may run before it is given up (an AutoSolve that threw inside a nested wait).</summary>
        public const float AutoDeadline = 120f;
        /// <summary>The window's margin to the canvas edge when it is scaled down to fit a narrow (4:3, 5:4) display.</summary>
        public const float FitMargin = 24f;

        static HandsOnScreen _current;
        /// <summary>The open hands-on screen, or null.</summary>
        public static HandsOnScreen Current => _current ? _current : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _current = null;

        HandsOnCatalog.Entry _entry;
        JObject _o;
        BenchOptions _opt;
        Bench _bench;
        HandsOnStudio _studio;
        HandsOnOverlay _overlay;
        Canvas _canvas;
        RectTransform _stage, _nowPlate, _actionRow, _railList;
        Text _nowText, _feedback, _fact, _viewTag, _status, _keys, _eyebrow, _railTitle;
        float _railView;
        int _railFont = -1;
        /// <summary>The view pad's buttons, right to left: the button, its label, its least width, the gap left of it.</summary>
        readonly List<(RectTransform rt, Text cap, float minW, float gap)> _viewPad = new();
        Button _finish, _skip;
        readonly List<Row> _rows = new();
        readonly List<RectTransform> _blockers = new();
        readonly List<(BenchAction action, Button button)> _actionButtons = new();
        readonly HashSet<string> _held = new();
        /// <summary>The held actions that came from pressing an on-screen button (not a key or the pad).</summary>
        readonly HashSet<string> _buttonHeld = new();
        string _actionsKey, _railKey, _nowShown, _viewShown, _statusShown;
        BenchNote _note;
        float _noteAt = -100f, _noteHold = NoteSeconds, _escAt = -100f, _doneAt = -1f, _closeAt = -1f, _autoAt = -1f, _fitFor = -1f;
        bool _failed, _closing, _ended, _lowVision, _spokeOpen, _doneKeys;
        AiOn.Settings.HostSettings _speech;

        // pointer state
        HandsOnPart _hover, _grabbed, _tap;
        bool _orbiting, _tapOrbit;
        float _moved;

        sealed class Row { public Image Bg, Bar, Disc, Icon; public Text Num, Title; public float Top, H; }

        public Bench Bench => _bench;
        public BenchLogic Logic => _bench?.Logic;
        /// <summary>The scripted solve is running (RunAuto).</summary>
        public bool AutoRunning { get; private set; }
        /// <summary>The hand-over is playing or the screen is about to close: input is ignored.</summary>
        public bool Closing => _closing;

        public static async Task<JObject> Open(HandsOnCatalog.Entry entry, JObject options)
        {
            var r = await Show<HandsOnScreen>(s => { s._entry = entry; s._o = options ?? new JObject(); }, Width, Height);
            return r as JObject;
        }

        // ------------------------------------------------------------------ build

        protected override void Build()
        {
            _current = this;
            _opt = BenchOptions.From(_o, HandsOnCatalog.Cite);
            _lowVision = _opt.LowVision;
            _canvas = Root.GetComponent<Canvas>();
            string kicker = _opt.Mode == BenchLogic.Recall ? "손으로 떠올리기 · 지금은 실제 상황" : _opt.Mode == BenchLogic.FreeMode ? "손으로 익히기 · 자유 연습" : "손으로 익히기";
            // the header: a small kicker over the title, stacked by their measured heights so 글자 크기 아주 크게 still
            // ends above the picture (StageY)
            var kick = UiKit.LabelPx("Kicker", Window, kicker, Readability.Small, _opt.Mode == BenchLogic.Recall ? UiKit.Amber : UiKit.Dim);
            UiKit.At(kick.rectTransform, 40, 24, 1240, 30);
            float headY = 24 + FitHeight(kick) + 2;
            var title = UiKit.LabelPx("Title", Window, _entry?.Title ?? "", 36, UiKit.Ink, style: FontStyle.Bold);
            UiKit.At(title.rectTransform, 40, headY, 1240, 48);
            FitHeight(title);

            var stageBox = UiKit.Box("Stage", Window, HandsOnStudio.Backdrop);
            _stage = stageBox.rectTransform;
            UiKit.At(_stage, StageX, StageY, StageW, StageH);
            _stage.gameObject.AddComponent<RectMask2D>();

            try
            {
                _studio = HandsOnStudio.Create(this, MiniStudio.PixelsFor(_canvas, new Vector2(StageW, StageH)), _opt.ReduceMotion);
                _studio.Sound = new HandsOnSound(gameObject);
                _bench = _entry.Factory();
                _bench.Begin(_studio, _opt);
                var view = _studio.Studio.Show(_stage);
                StudioReveal.On(view, _opt.ReduceMotion, 0.45f, 0.05f);
                _overlay = new HandsOnOverlay(_stage, _studio, _opt.ReduceMotion);
                gameObject.AddComponent<Janitor>().Gone = Cleanup;

                BuildRail();
                BuildStageChrome();
                BuildFooter();
                _overlay.RaiseHint(); // the cursor hint over the chrome, never hidden under the "지금" plate or the view pad
                PressFeelAuto.On(this);
                RefreshRail(true);
                RefreshNow(true);
            }
            catch (Exception e)
            {
                // a bench that cannot be built never traps the player: the screen closes itself with a skipped result
                Debug.LogWarning("[HandsOn] the bench could not be built, skipping it: " + e);
                _failed = true;
            }
        }

        /// <summary>
        /// The window is wider than a 4:3 or 5:4 canvas (the screen canvas matches width and height half and half): it is
        /// scaled down as a whole to fit, so the finish button is never off the edge.
        /// </summary>
        void Fit()
        {
            if (!Root || !Window) return;
            float cw = Root.rect.width;
            if (cw <= 0 || Mathf.Approximately(cw, _fitFor)) return;
            _fitFor = cw;
            float k = FitScale(cw, Root.rect.height);
            Window.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>The window's scale on a canvas of this size: 1 when it fits, smaller when it does not (pure; tested).</summary>
        public static float FitScale(float canvasWidth, float canvasHeight)
        {
            if (canvasWidth <= 0 || canvasHeight <= 0) return 1f;
            float k = Mathf.Min((canvasWidth - 2 * FitMargin) / Width, (canvasHeight - 2 * FitMargin) / Height);
            return Mathf.Clamp(k, 0.5f, 1f);
        }

        void Cleanup()
        {
            try { _bench?.Dispose(); } catch (Exception e) { Debug.LogException(e); }
            if (_current == this) _current = null;
        }

        /// <summary>Runs an action when the screen's object goes (a UiScreen's own OnDestroy must stay the base's).</summary>
        sealed class Janitor : MonoBehaviour
        {
            public Action Gone;
            void OnDestroy() { var g = Gone; Gone = null; g?.Invoke(); }
        }

        /// <summary>A label's box made as tall as its wrapped text (its width already set); returns that height.</summary>
        static float FitHeight(Text t)
        {
            var rt = t.rectTransform;
            float h = Mathf.Ceil(t.preferredHeight) + 2f;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            return h;
        }

        void BuildRail()
        {
            var rail = HudTheme.Plate("Rail", Window, true).rectTransform;
            UiKit.At(rail, RailX, StageY, RailW, StageH);
            _railTitle = UiKit.LabelPx("RailTitle", rail, "순서", Readability.Small, HudTheme.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
            // the steps scroll inside their own viewport when they need more room than the rail has (8 steps at 글자 크기
            // 아주 크게); the current one is always brought into view (RefreshRail)
            var view = UiKit.Rect("Steps", rail);
            view.gameObject.AddComponent<RectMask2D>();
            _railList = UiKit.Rect("List", view);
            _railList.anchorMin = _railList.anchorMax = _railList.pivot = new Vector2(0, 1);
            var steps = _bench.Logic.Steps;
            for (int i = 0; i < steps.Count; i++)
            {
                var row = new Row();
                row.Bg = UiKit.Box("Step" + i, _railList, UiKit.Row);
                HudTheme.Round(row.Bg);
                row.Bar = UiKit.Box("Bar", row.Bg.rectTransform, HudTheme.Accent);
                row.Disc = UiKit.Box("Disc", row.Bg.rectTransform, HudTheme.Track);
                row.Disc.sprite = HudDraw.DiscSprite;
                row.Icon = UiKit.Box("Icon", row.Disc.rectTransform, Color.white);
                UiKit.Fill(row.Icon.rectTransform, 6, 6);
                row.Icon.sprite = HandsOnIcons.For(steps[i].Icon);
                row.Icon.enabled = row.Icon.sprite;
                row.Num = UiKit.LabelPx("Num", row.Disc.rectTransform, (i + 1).ToString(), Readability.Small, HudTheme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiKit.Fill(row.Num.rectTransform);
                row.Title = UiKit.LabelPx("Title", row.Bg.rectTransform, steps[i].Title, _lowVision ? 24 : Readability.Body, HudTheme.Text, TextAnchor.MiddleLeft);
                _rows.Add(row);
            }
            _status = UiKit.LabelPx("Status", rail, "", Readability.Body, HudTheme.Text, TextAnchor.LowerLeft, FontStyle.Bold);
            LayRail();
        }

        /// <summary>
        /// Lays the rail out at the current 글자 크기: the heading, each step row as tall as its (possibly wrapped) title,
        /// room for a three-line status at the foot, the list's viewport between them. Run again when 글자 크기 changes.
        /// </summary>
        void LayRail()
        {
            const float pad = 20f, rowGap = 8f, discSize = 44f, titleX = 70f;
            UiKit.At(_railTitle.rectTransform, pad, 18, RailW - 2 * pad, 30);
            float top = 18 + FitHeight(_railTitle) + 10;
            float statusH = Readability.BoxHeight(_status.fontSize, 3);
            UiKit.At(_status.rectTransform, pad, StageH - 18 - statusH, RailW - 2 * pad, statusH);
            _railView = Mathf.Max(80f, StageH - 18 - statusH - 10 - top);
            UiKit.At((RectTransform)_railList.parent, 0, top, RailW, _railView);
            float w = RailW - 20, y = 0;
            foreach (var r in _rows)
            {
                // measured bold (the current step's weight), so a row never changes height when it becomes current
                var style = r.Title.fontStyle;
                r.Title.fontStyle = FontStyle.Bold;
                UiKit.At(r.Title.rectTransform, titleX, 0, w - titleX - 12, 10);
                float th = Mathf.Ceil(r.Title.preferredHeight);
                r.Title.fontStyle = style;
                float h = Mathf.Max(64f, th + 22f);
                UiKit.At(r.Bg.rectTransform, 10, y, w, h);
                UiKit.At(r.Title.rectTransform, titleX, 0, w - titleX - 12, h);
                UiKit.At(r.Bar.rectTransform, 0, 12, 4, h - 24);
                UiKit.At(r.Disc.rectTransform, 16, Mathf.Round((h - discSize) / 2f), discSize, discSize);
                r.Top = y; r.H = h;
                y += h + rowGap;
            }
            _railList.sizeDelta = new Vector2(RailW, Mathf.Max(0f, y - rowGap));
            _railList.anchoredPosition = Vector2.zero;
            _railFont = _rows.Count > 0 ? _rows[0].Title.fontSize : _status.fontSize;
        }

        /// <summary>
        /// The list's scroll (canvas units down) that shows the row at top..top+h in a view this tall: the row centred
        /// when the list is longer than the view, never past either end (pure; tested).
        /// </summary>
        public static float RailScroll(float top, float h, float listH, float viewH)
        {
            if (listH <= viewH) return 0f;
            return Mathf.Clamp(top + h / 2f - viewH / 2f, 0f, listH - viewH);
        }

        void BuildStageChrome()
        {
            // the viewport's own tag, as a modelling viewport names its view
            // (over the picture with no plate: a soft shadow keeps it legible on a pale object)
            _viewTag = HudTheme.WorldShadowed(UiKit.LabelPx("ViewTag", _stage, "", Readability.Small, HudTheme.Muted, TextAnchor.MiddleLeft));

            // the view pad: four snaps, the starting view, zoom in and out (laid out right to left by LayViewPad)
            void ViewButton(string label, float w, float gapAfter, Action onClick)
            {
                var b = UiKit.ButtonPx("View_" + label, _stage, label, Readability.Body, new Color(0.08f, 0.1f, 0.12f, 0.92f), HudTheme.Text);
                HudTheme.Round(b.GetComponent<Image>());
                b.onClick.AddListener(() => { if (Ready) onClick(); });
                _blockers.Add((RectTransform)b.transform);
                _viewPad.Add(((RectTransform)b.transform, b.GetComponentInChildren<Text>(), w, gapAfter));
            }
            ViewButton("－", 44, 6, () => _studio.Orbit.Zoom(-1.5));
            ViewButton("＋", 44, 16, () => _studio.Orbit.Zoom(1.5));
            ViewButton("0 처음", 86, 6, () => _studio.Home());
            ViewButton("4 위", 68, 6, () => _studio.View(OrbitState.Top));
            ViewButton("3 뒤", 68, 6, () => _studio.View(OrbitState.Back));
            ViewButton("2 옆", 68, 6, () => _studio.View(OrbitState.Side));
            ViewButton("1 정면", 84, 6, () => _studio.View(OrbitState.Front));
            LayViewPad();

            _nowPlate = HudTheme.Plate("Now", _stage, true).rectTransform;
            _nowPlate.anchorMin = _nowPlate.anchorMax = new Vector2(0.5f, 0); _nowPlate.pivot = new Vector2(0.5f, 0);
            _nowPlate.anchoredPosition = new Vector2(0, 16);
            // hierarchy: the step (bold, largest), then the note on it, then the verified fact behind the note (muted)
            _eyebrow = UiKit.LabelPx("Eyebrow", _nowPlate, "지금", Readability.Small, HudTheme.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            _nowText = UiKit.LabelPx("NowText", _nowPlate, "", _lowVision ? 32 : 28, HudTheme.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            _feedback = UiKit.LabelPx("Feedback", _nowPlate, "", _lowVision ? 27 : 24, HudTheme.Text);
            _fact = UiKit.LabelPx("Fact", _nowPlate, "", _lowVision ? 26 : 24, HudTheme.Muted);
            _blockers.Add(_nowPlate);

            _actionRow = UiKit.Rect("Actions", _stage);
            _actionRow.anchorMin = _actionRow.anchorMax = new Vector2(0.5f, 0); _actionRow.pivot = new Vector2(0.5f, 0);
            _actionRow.sizeDelta = Vector2.zero; // a point at the plate's top centre: the buttons are laid out round it
        }

        /// <summary>
        /// The view pad along the picture's top right, each button wide and tall enough for its label at the current
        /// 글자 크기 (all of one height), and the view tag on the same line to its left. Run again when 글자 크기 changes.
        /// </summary>
        void LayViewPad()
        {
            float x = StageW - 14, padH = 42f;
            foreach (var (_, cap, _, _) in _viewPad)
                if (cap) padH = Mathf.Max(padH, Mathf.Ceil(cap.fontSize * Readability.LineHeightEm) + 16f);
            foreach (var (rt, cap, minW, gap) in _viewPad)
            {
                // the label has 12 units of padding each side (UiKit.ButtonPx)
                float w = cap ? Mathf.Max(minW, Mathf.Ceil(cap.preferredWidth) + 30f) : minW;
                x -= w;
                UiKit.At(rt, x, 14, w, padH);
                x -= gap;
            }
            UiKit.At(_viewTag.rectTransform, 18, 14, Mathf.Max(160f, x - 18 - 10), padH);
        }

        void BuildFooter()
        {
            float finishX = Width - 32 - FooterButtonW, skipX = finishX - 16 - FooterButtonW;
            // the key legend: one line at 글자 크기 1, room for two at 아주 크게
            _keys = UiKit.LabelPx("Keys", Window, KeysLine(false), Readability.Small, UiKit.Dim, TextAnchor.MiddleLeft);
            UiKit.At(_keys.rectTransform, 40, FooterY - 10, skipX - 40 - 24, FooterButtonH + 20);
            bool recall = _opt.Mode == BenchLogic.Recall;
            string skipLabel = recall ? _bench.QuickLabel : _opt.Mode == BenchLogic.FreeMode ? "닫기" : "건너뛰기";
            // an emergency is running: the way straight to the real thing is the prominent button until the bench is done
            _skip = Action(Window, skipLabel, recall, Skip, skipX, FooterY, FooterButtonW, FooterButtonH);
            _finish = Action(Window, _bench.FinishLabel, false, () => { if (Logic != null && Logic.Done) Complete(); }, finishX, FooterY, FooterButtonW, FooterButtonH);
            _finish.interactable = false;
        }

        /// <summary>The footer's key legend; once every step is done it also names the finishing key.</summary>
        public static string KeysLine(bool done) =>
            "끌기: 돌려 보기   휠: 확대   방향키: 돌리기   1-4: 보는 방향   " + (done ? "Enter: 마치기" : "Esc 두 번(패드 B): 그만두기");

        /// <summary>How a key cap is read aloud for low vision (pure; tested).</summary>
        public static string KeySpoken(string key) => key switch
        {
            BenchAction.KeySpace => "스페이스",
            BenchAction.Axis => "A와 D",
            null => "",
            _ => key,
        };

        /// <summary>The actions as one spoken line: "E, 다음 부품 보기. 스페이스, 손잡이 쥐기" (pure; tested).</summary>
        public static string SpokenActions(IReadOnlyList<BenchAction> acts)
        {
            if (acts == null || acts.Count == 0) return null;
            var parts = new List<string>();
            foreach (var a in acts)
                if (a != null && !string.IsNullOrEmpty(a.Label)) parts.Add(KeySpoken(a.Key) + ", " + a.Label);
            return parts.Count == 0 ? null : string.Join(". ", parts);
        }

        // ------------------------------------------------------------------ what the player reads

        void RefreshRail(bool force = false)
        {
            var logic = _bench.Logic;
            int cur = logic.CurrentIndex;
            string key = cur + ":" + logic.Steps.Count;
            if (!force && key == _railKey) return;
            _railKey = key;
            if (cur >= 0 && cur < _rows.Count && _railList)
                _railList.anchoredPosition = new Vector2(0, RailScroll(_rows[cur].Top, _rows[cur].H, _railList.sizeDelta.y, _railView));
            for (int i = 0; i < _rows.Count && i < logic.Steps.Count; i++)
            {
                var r = _rows[i];
                bool done = logic.Steps[i].Done, now = i == cur;
                r.Bg.color = now ? UiKit.RowSelected : new Color(UiKit.Row.r, UiKit.Row.g, UiKit.Row.b, done ? 0.35f : 0.6f);
                r.Bar.enabled = now;
                r.Disc.color = done ? HudTheme.Accent : now ? new Color(0.93f, 0.95f, 0.96f) : HudTheme.Track;
                bool icon = r.Icon.sprite && !done;
                r.Icon.enabled = icon;
                r.Icon.color = now ? new Color(0.05f, 0.08f, 0.1f) : HudTheme.Muted;
                r.Num.enabled = !icon;
                r.Num.text = done ? "✓" : (i + 1).ToString();
                r.Num.color = done || now ? new Color(0.05f, 0.08f, 0.1f) : HudTheme.Muted;
                r.Title.color = now ? HudTheme.Text : HudTheme.Muted;
                r.Title.fontStyle = now ? FontStyle.Bold : FontStyle.Normal;
                if (now && !force && !_opt.ReduceMotion)
                {
                    var rt = r.Bg.rectTransform;
                    Tween.Run(rt.gameObject, 0.28f, k => rt.localScale = Vector3.one * Mathf.LerpUnclamped(1.05f, 1f, Ease.OutBack(k)), null, "pop");
                }
            }
        }

        void RefreshNow(bool force = false)
        {
            var logic = _bench.Logic;
            var step = logic.Current;
            string now = step != null ? step.Hint : _bench.DoneLine;
            bool noteLive = _note != null && Time.unscaledTime - _noteAt < _noteHold;
            string key = now + "|" + (noteLive ? _note.Text + _note.FactId : "") + "|" + _nowText.fontSize;
            if (!force && key == _nowShown) return;
            bool stepChanged = _nowShown == null || !_nowShown.StartsWith(now + "|", StringComparison.Ordinal);
            _nowShown = key;
            const float w = NowWidth, left = NowLeft, top = 20;
            const float tw = w - left - NowPad;
            _nowText.text = EasyKorean.Of(now);
            UiKit.At(_nowText.rectTransform, left, top, tw, 40);
            float y = top + FitHeight(_nowText);
            // the eyebrow sits on the step's first line, centred on it
            UiKit.At(_eyebrow.rectTransform, 28, top, left - 36, Mathf.Ceil(_nowText.fontSize * Readability.LineHeightEm));
            string factLine = null;
            if (noteLive)
            {
                var cite = string.IsNullOrEmpty(_note.FactId) ? null : _opt.Cite?.Invoke(_note.FactId);
                if (cite != null && !string.IsNullOrEmpty(cite.Text))
                    factLine = EasyKorean.Of(cite.Text) + (string.IsNullOrEmpty(cite.Source) ? "" : "\n— " + cite.Source);
                _feedback.text = (_note.Warn ? "△ " : "") + EasyKorean.Of(_note.Text);
                _feedback.color = _note.Warn ? HudTheme.Warn : HudTheme.Text;
                y += 12;
                UiKit.At(_feedback.rectTransform, left, y, tw, 30);
                y += FitHeight(_feedback);
            }
            _feedback.enabled = noteLive;
            _fact.enabled = factLine != null;
            if (factLine != null)
            {
                _fact.text = factLine;
                y += Readability.GapAfter(_fact.fontSize) * 0.5f; // a half paragraph gap: the fact belongs to the note above it
                UiKit.At(_fact.rectTransform, left, y, tw, 40);
                y += FitHeight(_fact);
            }
            _nowPlate.sizeDelta = new Vector2(w, y + 20);
            _actionRow.anchoredPosition = new Vector2(0, 16 + y + 20 + 12);
            // a new step is spoken even when a note forced the relayout in the same frame (the note and the step are
            // usually taken together); before the opening line the opening itself names the step
            if (stepChanged && _spokeOpen) Say(now);
        }

        void Note(BenchNote n)
        {
            _note = n; _noteAt = Time.unscaledTime;
            var cite = string.IsNullOrEmpty(n.FactId) ? null : _opt.Cite?.Invoke(n.FactId);
            _noteHold = HoldFor(n.Warn, cite?.Text);
            Say(EasyKorean.Of(n.Text) + (cite != null && !string.IsNullOrEmpty(cite.Text) ? " " + EasyKorean.Of(cite.Text) : ""));
            if (n.Warn && !_opt.ReduceMotion)
            {
                // the amber line arrives with a small nudge: seen, never a modal
                var rt = _feedback.rectTransform;
                Tween.Run(_nowPlate.gameObject, 0.3f, k => rt.localScale = Vector3.one * Mathf.LerpUnclamped(1.04f, 1f, Ease.OutBack(k)), null, "warn");
            }
            RefreshNow(true);
        }

        /// <summary>
        /// The notes of one frame as one (pure; tested): their lines joined with a space so none replaces another, the
        /// first fact any of them carries, amber when any of them is a slip.
        /// </summary>
        public static BenchNote Merge(IReadOnlyList<BenchNote> notes)
        {
            if (notes == null || notes.Count == 0) return null;
            if (notes.Count == 1) return notes[0];
            var text = new List<string>();
            string fact = null;
            bool warn = false;
            foreach (var n in notes)
            {
                if (n == null) continue;
                if (!string.IsNullOrEmpty(n.Text) && !text.Contains(n.Text)) text.Add(n.Text);
                if (string.IsNullOrEmpty(fact) && !string.IsNullOrEmpty(n.FactId)) fact = n.FactId;
                warn |= n.Warn;
            }
            return new BenchNote { Text = string.Join(" ", text), FactId = fact, Warn = warn };
        }

        /// <summary>A feedback line stays this long (seconds); a slip and a long fact sentence under it stay longer.</summary>
        public const float NoteSeconds = 6.5f, SlipSeconds = 9f;

        /// <summary>How long a note stays on screen: its base time plus reading time for the fact under it (pure; tested).</summary>
        public static float HoldFor(bool warn, string factText) =>
            (warn ? SlipSeconds : NoteSeconds) + Mathf.Clamp(((factText?.Length ?? 0) - 40) * 0.06f, 0f, 6f);

        // The speech engine cancels what it is saying for each new line, so the lines of one frame (a note, the new step,
        // its keys, the hand's status) are gathered and spoken together at the end of the frame.
        readonly List<string> _sayQueue = new();

        void Say(string text)
        {
            if (!_lowVision || string.IsNullOrEmpty(text)) return;
            _sayQueue.Add(EasyKorean.Of(text));
        }

        void FlushSpeech()
        {
            if (_sayQueue.Count == 0 || !_spokeOpen) return; // held until the opening line (it goes first)
            string line = string.Join(" ", _sayQueue);
            _sayQueue.Clear();
            if (!_speech) _speech = FindFirstObjectByType<AiOn.Settings.HostSettings>();
            if (_speech) _speech.Speak(line);
        }

        void RefreshActions()
        {
            var acts = _bench.Logic.Done ? null : _bench.Actions();
            var sb = new System.Text.StringBuilder();
            if (acts != null) foreach (var a in acts) sb.Append(a.Id).Append('/').Append(a.Label).Append('/').Append(a.Key).Append(a.Hold ? 'h' : 'p').Append(';');
            // the 글자 크기 too: the buttons are measured for it, so a change rebuilds them at their new size
            if (acts != null && acts.Count > 0) sb.Append('@').Append(_nowText ? _nowText.fontSize : 0);
            string key = sb.ToString();
            if (key == _actionsKey) return;
            _actionsKey = key;
            // a key held for an action that is gone is let go for it; one still in the list on the same key stays held
            // (its release still arrives through Keys). A hold from an on-screen button is always let go: the button is
            // rebuilt below and its PointerUp never arrives.
            var keep = new HashSet<string>();
            if (acts != null)
                foreach (var a in acts)
                {
                    if (a == null || !a.Hold || !_held.Contains(a.Id) || _buttonHeld.Contains(a.Id)) continue;
                    foreach (var (old, _) in _actionButtons)
                        if (old != null && old.Id == a.Id && old.Key == a.Key) { keep.Add(a.Id); break; }
                }
            foreach (var id in _held) if (!keep.Contains(id)) _bench.OnAction(id, false);
            _held.IntersectWith(keep);
            _buttonHeld.Clear();
            foreach (var (_, b) in _actionButtons) if (b) { _blockers.Remove((RectTransform)b.transform); Destroy(b.gameObject); }
            _actionButtons.Clear();
            if (acts == null || acts.Count == 0) return;
            var made = new List<(RectTransform rt, float w)>();
            float bh = _lowVision ? 54f : 48f;
            foreach (var a in acts)
            {
                var act = a;
                bool axis = act.Key == BenchAction.Axis;
                var b = UiKit.ButtonPx("Act_" + act.Id, _actionRow, $"<b>{act.Key}</b>  {EasyKorean.Of(act.Label)}", _lowVision ? 26 : Readability.Body, new Color(0.1f, 0.13f, 0.15f, 0.94f), HudTheme.Text);
                HudTheme.Round(b.GetComponent<Image>());
                var label = b.GetComponentInChildren<Text>();
                float w = Mathf.Max(132f, label.preferredWidth + 44f);
                bh = Mathf.Max(bh, Mathf.Ceil(label.fontSize * Readability.LineHeightEm) + 20f);
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 0);
                made.Add((rt, w));
                if (axis) b.interactable = false; // a key legend: the axis is held on the keyboard or moved with the pointer
                else if (act.Hold)
                {
                    var et = b.gameObject.AddComponent<EventTrigger>();
                    var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                    down.callback.AddListener(_ => { if (Ready) { _held.Add(act.Id); _buttonHeld.Add(act.Id); _bench.OnAction(act.Id, true); } });
                    var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                    up.callback.AddListener(_ => { _buttonHeld.Remove(act.Id); if (_held.Remove(act.Id)) _bench.OnAction(act.Id, false); });
                    et.triggers.Add(down); et.triggers.Add(up);
                }
                else b.onClick.AddListener(() => { if (Ready) _bench.OnAction(act.Id, true); });
                _actionButtons.Add((act, b));
                _blockers.Add(rt);
            }
            // one centred row; when the buttons are wider than the picture (글자 크기 아주 크게), more rows stacked upwards
            var widths = new List<float>();
            foreach (var m in made) widths.Add(m.w);
            var lines = ActionRows(widths, StageW - 80f, ActionGap);
            int k = 0;
            for (int li = 0; li < lines.Count; li++)
            {
                float lineW = 0;
                for (int j = 0; j < lines[li]; j++) lineW += made[k + j].w + (j > 0 ? ActionGap : 0f);
                float at = -lineW / 2f, ly = (lines.Count - 1 - li) * (bh + 10f);
                for (int j = 0; j < lines[li]; j++, k++)
                {
                    var (rt, w) = made[k];
                    rt.sizeDelta = new Vector2(w, bh);
                    rt.anchoredPosition = new Vector2(at, ly);
                    at += w + ActionGap;
                }
            }
            // low vision hears what can be done and with which key, as ExtGaugeScreen speaks its options (the first
            // set is spoken with the title when the screen has settled)
            if (_spokeOpen) Say(SpokenActions(acts));
        }

        /// <summary>Space between two action buttons on a row (canvas units).</summary>
        public const float ActionGap = 12f;

        /// <summary>How many buttons go on each row so no row is wider than maxWidth (at least one a row; pure; tested).</summary>
        public static List<int> ActionRows(IReadOnlyList<float> widths, float maxWidth, float gap)
        {
            var rows = new List<int>();
            if (widths == null || widths.Count == 0) return rows;
            int n = 0; float used = 0;
            foreach (var w in widths)
            {
                if (n > 0 && used + gap + w > maxWidth) { rows.Add(n); n = 0; used = 0; }
                used += (n > 0 ? gap : 0f) + w;
                n++;
            }
            rows.Add(n);
            return rows;
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Input counts: past the opening guard, not closing, no scripted solve running.</summary>
        bool Ready => IsTop && !_closing && !AutoRunning && !_failed && Time.unscaledTime - OpenedAt >= OpenGuard;

        protected override void Update()
        {
            base.Update();
            if (_ended) return;
            if (_failed)
            {
                if (!_closing) { _closing = true; End(new JObject { ["id"] = _entry?.Id, ["done"] = false, ["skipped"] = true, ["error"] = true, ["seconds"] = 0, ["mistakes"] = new JArray(), ["steps"] = new JArray() }); }
                return;
            }
            if (_bench == null || !_studio) return;
            Fit();
            // watchdogs: a hand-over or a scripted solve that threw (or never ends) never holds the modal for good
            if (_closing && _closeAt >= 0 && Time.unscaledTime - _closeAt > CloseWatchdog)
            {
                Debug.LogWarning("[HandsOn] the hand-over did not finish, closing anyway");
                End(SafeResult());
                return;
            }
            if (AutoRunning && _autoAt >= 0 && Time.unscaledTime - _autoAt > AutoDeadline)
            {
                Debug.LogWarning("[HandsOn] the scripted solve did not finish, leaving the bench");
                StopAllCoroutines();
                AutoRunning = false;
                if (_bench.Logic.Done) Complete(); else Skip();
                return;
            }
            // the project rule (DocsScreen, CprScreen): no uGUI selection, so Space / Enter / the pad's A never also
            // "submit" the button that was clicked last (Space is the lever here)
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (!_spokeOpen && Time.unscaledTime - OpenedAt > 0.3f)
            {
                _spokeOpen = true;
                // the title and the step first, then whatever was said while the screen settled, then the keys
                if (_lowVision) _sayQueue.Insert(0, EasyKorean.Of((_entry?.Title ?? "") + ". " + (_bench.Logic.Current?.Hint ?? "")));
                if (!_bench.Logic.Done) Say(SpokenActions(_bench.Actions()));
            }

            if (Ready) { Pointer(dt); Keys(dt); }
            else if (_grabbed != null || _orbiting || _held.Count > 0) Drop(); // a screen opened above: let go of everything

            _bench.Tick(dt);
            _studio.Tick(dt);

            var notes = _bench.Logic.TakeNotes();
            if (notes != null && notes.Count > 0) Note(Merge(notes));
            // 글자 크기 changed while the bench is open: the rail's rows are measured again
            if (_rows.Count > 0 && _rows[0].Title.fontSize != _railFont) { LayRail(); LayViewPad(); RefreshRail(true); }
            RefreshRail();
            RefreshNow();
            RefreshActions();
            string status = _bench.Status ?? "";
            if (status != _statusShown)
            {
                _statusShown = status;
                _status.text = EasyKorean.Of(status);
                Say(status);
            }
            // amber only for a state that is a slip in the making (the hand on the lever at the pin); the right state is plain
            var statusColour = _bench.StatusWarn ? HudTheme.Warn : HudTheme.Text;
            if (_status.color != statusColour) _status.color = statusColour;
            string view = ViewName(_studio.Orbit.Nearest());
            if (view != _viewShown) { _viewShown = view; _viewTag.text = "원근 · " + view; }

            var mouse = Mouse.current;
            Vector2 local = default; bool inside = false;
            if (mouse != null) inside = StagePoint(mouse.position.ReadValue(), out local, out _);
            string hint = Ready && _grabbed == null && !_orbiting && _hover != null ? _bench.HoverHint(_hover.Id) : null;
            var held = Ready ? (_grabbed ?? _hover) : null;
            _overlay.Tick(dt, held, local, inside, hint);
            // a part that is dragged shows its travel: which way to pull, before the hand pulls
            bool guide = false;
            Vector2 guideFrom = default, guideTo = default;
            if (held != null && held.Alive && _bench.Grabs(held.Id) && _bench.DragAxis(held.Id, out var travelFrom, out var travelTo))
            {
                var a = _overlay.ToStage(_studio.ViewportOf(travelFrom, out bool frontA));
                var b = _overlay.ToStage(_studio.ViewportOf(travelTo, out bool frontB));
                guide = frontA && frontB;
                if (guide) DragGuide(a, b, out guideFrom, out guideTo);
            }
            _overlay.Guide(dt, guide, guideFrom, guideTo);

            // the end: the finish button wakes; in an emergency the bench hands over by itself
            bool done = _bench.Logic.Done;
            if (done && _doneAt < 0)
            {
                _doneAt = Time.unscaledTime;
                _finish.interactable = true;
                _finish.GetComponent<Image>().color = UiKit.Teal;
                _finish.GetComponentInChildren<Text>().color = new Color(0.04f, 0.08f, 0.08f);
                if (_skip) _skip.gameObject.SetActive(false);
                if (!_doneKeys) { _doneKeys = true; _keys.text = EasyKorean.Of(KeysLine(true)); }
                if (_studio.Sound != null) _studio.Sound.Play(PolishAudio.Resolve(), 0.5f);
            }
            if (done && !_closing && !AutoRunning && _opt.Mode == BenchLogic.Recall && Time.unscaledTime - _doneAt > 0.7f) Complete();
            FlushSpeech();
        }

        static string ViewName(string id) => id switch
        {
            OrbitState.Front => "정면", OrbitState.Side => "옆", OrbitState.Back => "뒤", OrbitState.Top => "위", _ => "자유",
        };
    }
}
