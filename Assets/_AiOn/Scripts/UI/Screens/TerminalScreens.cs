using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Player;
using AiOn.Story;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>The facts as the terminal screens read them (loaded once from the session's facts JSON).</summary>
    static class TerminalData
    {
        public static Facts Facts
        {
            get
            {
                var s = GameSession.Current;
                return s ? s.FactsData : Facts.Empty; // facts.json + facts-ext.json, cached by the session
            }
        }
    }

    /// <summary>
    /// 생존 가이드: the emergency terminal's briefing. One card per situation (air raid, CBRN, power and water cuts, moving
    /// to a shelter, fire and smoke, checking news), each an icon and at most three FACTS sentences marked ✓ do / ! take
    /// care / ✕ do not, with who published them. Opened with K while roaming, or as the "guide" screen.
    /// </summary>
    public class GuideScreen : UiScreen
    {
        public const float W = 1760, H = 990;
        List<GuideCard> _cards;

        public static void Register(UnityStoryHost host)
        {
            host.Screens["guide"] = Open;
            host.Screens["report"] = ReportScreen.Open;
            if (!host.TryGetComponent(out GuideHotkey _)) host.gameObject.AddComponent<GuideHotkey>();
        }

        public static async Task<JToken> Open(JObject _)
        {
            var cards = GuideLogic.Cards(TerminalData.Facts);
            UiSound.Play("radio"); // the terminal keys up
            await Show<GuideScreen>(s => s._cards = cards, W, H);
            return null;
        }

        protected override object EscapeResult() => _more ? null : "close";

        /// <summary>A fact line on a guide card: primary reading text (24-26).</summary>
        const int FactPx = Readability.Fact;
        ScrollRect _scroll;

        protected override void Build()
        {
            var body = Terminal.Frame(Window, "생존 가이드 · 상황별 행동요령", "긴급 재난 단말기", Terminal.Amber);
            float bw = W - Terminal.Inset * 2, bh = H - Terminal.Inset * 2 - Terminal.HeaderH - 2;
            const float pad = 32, gap = 20;

            string Mark(string kind, string word) => $"<b><color={Terminal.Rgb(Terminal.KindColor(kind))}>{word}</color></b>";
            var legend = UiKit.LabelPx("Legend", body,
                $"문장은 공식 자료에서 확인한 그대로입니다.   {Mark("do", "✓ 이렇게 한다")}   {Mark("warn", "! 주의한다")}   {Mark("never", "✕ 하지 않는다")}",
                Readability.Small, Terminal.Muted, TextAnchor.MiddleLeft);
            UiKit.At(legend.rectTransform, pad, 18, bw - pad * 2, Terminal.Room(Readability.Small));
            float legendH = Mathf.Max(Terminal.Room(Readability.Small), Mathf.Ceil(legend.preferredHeight) + 2); // two lines at 글자 크기 아주 크게
            legend.rectTransform.sizeDelta = new Vector2(bw - pad * 2, legendH);
            float top = 18 + legendH + 16;

            // footer: 더 알아보기 and 닫기, each as wide as its label at this 글자 크기
            float btnH = Terminal.FitHeight(), foot = btnH + 36;
            var close = Terminal.Button(body, "닫기  ·  Esc", Terminal.Amber, true);
            var more = Terminal.Button(body, "더 알아보기 · 기록관", Terminal.Amber, false);
            float closeW = Terminal.FitWidth(close, 220), moreW = Terminal.FitWidth(more, 280);
            UiKit.At((RectTransform)close.transform, bw - pad - closeW, bh - 18 - btnH, closeW, btnH);
            close.onClick.AddListener(() => { if (!_more) Finish("close"); });
            // 더 알아보기: the archive, the town's people and the drill calendar, without leaving the run
            UiKit.At((RectTransform)more.transform, bw - pad - closeW - 16 - moreW, bh - 18 - btnH, moreW, btnH);
            more.onClick.AddListener(OpenMore);

            // the cards, two to a row (about 32 Hangul a line at 24 px; three narrow columns could not hold readable text),
            // in a scrolling list: each card is as tall as its sentences, a row as tall as its taller card
            var list = DebriefUi.Scroll(body, pad - 6, top, bw - pad * 2 + 12, bh - top - foot, out _scroll, gap);
            ScrollCue.Attach(_scroll, Terminal.Bg);
            float cw = Mathf.Floor((bw - pad * 2 - gap) / 2);
            for (int i = 0; i < _cards.Count; i += 2)
            {
                var row = UiKit.Rect("Row", list);
                Terminal.HStack(row, gap).childForceExpandHeight = true;
                for (int k = i; k < Mathf.Min(i + 2, _cards.Count); k++)
                {
                    var rt = Card(row, _cards[k]);
                    Terminal.Size(rt, minW: cw, prefW: cw);
                    UiAppear.On(rt.gameObject, 0.08f + k * 0.05f, slide: false);
                }
            }
        }

        bool _more;

        async void OpenMore()
        {
            if (_more) return;
            _more = true;
            try { await ArchiveUi.OpenFromGame(); }
            catch (System.Exception e) { Debug.LogException(e); }
            finally { _more = false; }
        }

        /// <summary>
        /// The guide's list scrolls with PageUp / PageDown / Home / End (the mouse wheel and the bar as well): keys the
        /// screen did not use before. ↑↓ are left to the buttons' existing focus navigation, so one press never both
        /// scrolls and moves the focus.
        /// </summary>
        protected override void Update()
        {
            base.Update();
            if (!this || !_scroll || _more || !IsTop || Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            float view = _scroll.viewport ? _scroll.viewport.rect.height : 600;
            float d = 0;
            if (kb.pageDownKey.wasPressedThisFrame) d += view * 0.9f;
            if (kb.pageUpKey.wasPressedThisFrame) d -= view * 0.9f;
            if (kb.homeKey.wasPressedThisFrame) d = -1e6f;
            if (kb.endKey.wasPressedThisFrame) d = 1e6f;
            if (d != 0) MenuFocusRing.ScrollBy(_scroll.content, d);
        }

        /// <summary>
        /// One situation card: a header row (icon badge, title, tag), then each sentence with its ✓ / ! / ✕ mark, then
        /// who published them. A vertical stack, so the card is as tall as its text at any 글자 크기.
        /// </summary>
        static RectTransform Card(Transform parent, GuideCard card)
        {
            Color tone = Terminal.ToneColor(card.Tone);
            var plate = UiKit.Box(card.Id, parent, Terminal.Plate);
            HudTheme.Round(plate);
            var rt = plate.rectTransform;
            Terminal.VStack(plate, 28, 26, 26, 16);
            var bar = UiKit.Box("Tone", rt, tone).rectTransform;
            bar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1); bar.pivot = new Vector2(0.5f, 1);
            bar.offsetMin = new Vector2(14, -3); bar.offsetMax = new Vector2(-14, 0);

            // header: badge, title (takes the room left), tag chip
            var head = UiKit.Rect("Head", rt);
            Terminal.HStack(head, 16, TextAnchor.MiddleLeft);
            var badge = UiKit.Box("Badge", head, Terminal.Tint(tone, 0.16f)); badge.sprite = HudDraw.DiscSprite;
            Terminal.Size(badge, 56, 56, 56, 56, 0, 0);
            var icon = Terminal.Icon(badge.transform, card.Icon, tone, 30);
            var irt = icon.rectTransform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f); irt.anchoredPosition = Vector2.zero;
            var title = UiKit.LabelPx("Title", head, card.Title, Readability.Heading, Terminal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Terminal.Size(title, minW: 0, flexW: 1);
            var tag = UiKit.Box("Tag", head, Terminal.Tint(tone, 0.18f)); HudTheme.Round(tag);
            Terminal.HStack(tag, 0, TextAnchor.MiddleCenter).padding = new RectOffset(14, 14, 5, 5);
            var tagText = UiKit.LabelPx("T", tag.transform, card.Tag, Readability.Meta, tone, TextAnchor.MiddleCenter, FontStyle.Bold);
            tagText.horizontalOverflow = HorizontalWrapMode.Overflow;
            Terminal.Size(tag, minW: Mathf.Ceil(tagText.preferredWidth) + 30, flexW: 0); // the chip never squeezes; the title wraps instead

            if (card.Lines.Count == 0)
            {
                UiKit.LabelPx("None", rt, "이 게임이 확인한 공식 자료에는 이 상황의 행동요령이 아직 없습니다. 지어낸 문장으로 채우지 않고 비워 둡니다.", Readability.Body, Terminal.Muted);
                return rt;
            }
            float lineH = Mathf.Ceil(Terminal.Px(FactPx) * Readability.LineHeightEm);
            foreach (var line in card.Lines)
            {
                var row = UiKit.Rect("Line", rt);
                Terminal.HStack(row, 14);
                var holder = UiKit.Rect("Mark", row); // the mark sits on the first line of its sentence
                Terminal.Size(holder, 24, lineH, 24, lineH, 0, 0);
                var mark = Terminal.Icon(holder, Terminal.KindIcon(line.Kind), Terminal.KindColor(line.Kind), 20);
                var mrt = mark.rectTransform; mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0.5f, 0.5f); mrt.anchoredPosition = Vector2.zero;
                var t = UiKit.LabelPx("Text", row, line.Text, FactPx, Terminal.Ink);
                Terminal.Size(t, minW: 0, flexW: 1);
            }
            var sources = card.Lines.Select(l => l.Source).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            if (sources.Count > 0)
                UiKit.LabelPx("Source", rt, "출처 · " + string.Join(", ", sources), Readability.Meta, Terminal.Muted);
            return rt;
        }
    }

    /// <summary>K while roaming opens the survival guide (not in a cutscene, a dialog or under another window).</summary>
    public sealed class GuideHotkey : MonoBehaviour
    {
        bool _open;

        void Update()
        {
            var kb = Keyboard.current;
            if (_open || kb == null || !kb.kKey.wasPressedThisFrame) return;
            var host = UnityStoryHost.Instance;
            if (!host || host.LevelId == null || host.Loading) return;
            if (InputGate.Blocked || UiScreen.OpenCount > 0 || GameHud.Cinematic || StoryOverlay.TalkOpen) return;
            Run();
        }

        async void Run()
        {
            _open = true;
            try { await GuideScreen.Open(null); }
            catch (System.Exception e) { Debug.LogException(e); }
            finally { _open = false; }
        }
    }

    /// <summary>
    /// 생존 학습 리포트: the run read back as a dashboard. Left: the share of judged actions that matched the guidance
    /// (ring gauge), the golden time (alert to shelter) and the final condition. Middle: the areas as a radar chart and
    /// bars. Right: every judged action as O / X, and for each X the guidance that applies, word for word from the facts.
    /// </summary>
    public class ReportScreen : UiScreen
    {
        public const float W = 1760, H = 1000;
        LearningReportData _d;
        TerminalGauge _gauge;
        TerminalRadar _radar;
        Text _rateText;
        int _shownPct; // the figure _rateText shows (it starts at "0%")
        readonly List<(RectTransform fill, float value)> _bars = new();

        GameState _g;
        Text _status;

        public static async Task<JToken> Open(JObject _)
        {
            var host = UnityStoryHost.Instance;
            var g = host ? host.getState?.Invoke() : null;
            var data = LearningReport.Build(g);
            UiSound.Play("report");
            await Show<ReportScreen>(s => { s._d = data; s._g = g; }, W, H);
            return null;
        }

        static StoryDirector Director()
        {
            var runner = Object.FindFirstObjectByType<StoryRunner>();
            return runner ? runner.Director : null;
        }

        /// <summary>"story", "demo" (장면 바로가기) or "teacher": what kind of run the export comes from.</summary>
        static string RunMode()
        {
            var d = Director();
            return d == null ? "story" : d.Ctx.TeacherRun ? "teacher" : d.DemoRun ? "demo" : "story";
        }

        /// <summary>
        /// 플레이테스트 기록 내보내기: this run as JSON + CSV under persistentDataPath/exports. Its own status line says where,
        /// by the file name only (the full path holds the computer's account name); the disclaimer line stays.
        /// </summary>
        void Export()
        {
            try
            {
                var data = PlaytestExport.Build(_g, RunMode(), System.DateTime.UtcNow, seed: Director()?.ExportSeed);
                string path = PlaytestExport.Write(data, System.IO.Path.Combine(Application.persistentDataPath, PlaytestExport.Folder), System.DateTime.Now);
                if (_status) { _status.text = PlaytestExport.SavedLine(path); _status.color = Terminal.Emerald; }
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                if (_status) { _status.text = "저장하지 못했습니다: " + e.GetType().Name; _status.color = Terminal.Red; }
            }
        }

        static Color ChangeColor(string change) => change switch
        {
            "learned" => Terminal.Emerald,
            "kept" or "postRight" => Terminal.Sky,
            "slipped" => Terminal.Amber,
            "preOnly" => Terminal.Muted,
            _ => Terminal.Red,
        };

        static string Mark(string state) => state switch { "right" => "○", "wrong" => "✕", "unsure" => "?", _ => "–" };

        /// <summary>
        /// 사전 → 사후 퀴즈 plate: the headline, then one row per concept (○/✕/? before → after, and the change). With only
        /// the pre quiz (skipped at the ending, or a class whose post quiz comes after it) the headline and one line, no
        /// marks: the pre quiz promised its answers only with the post quiz. A stack: as tall as its rows.
        /// </summary>
        void QuizPlate(Transform parent)
        {
            var q = _d.Quiz;
            var p = Plate(parent, "사전 → 사후 퀴즈");
            bool postLater = RunMode() == "teacher";
            UiKit.LabelPx("Head", p, QuizLogic.Headline(q, postLater), Readability.Body, Terminal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (!q.HasPost) return;
            int chipChars = q.Rows.Count == 0 ? 6 : q.Rows.Max(r => (r.ChangeText ?? "").Length);
            float markW = Mathf.Ceil(Terminal.Px(Readability.Small) * 4.6f), chipW = Mathf.Ceil(chipChars * Terminal.Px(Readability.Meta) * 0.98f) + 32;
            float chipH = Terminal.Room(Readability.Meta) + 6;
            foreach (var row in q.Rows)
            {
                Color c = ChangeColor(row.Change);
                var r = UiKit.Rect("Row", p);
                Terminal.HStack(r, 12, TextAnchor.MiddleLeft);
                Terminal.Size(UiKit.LabelPx("Concept", r, row.Label, Readability.Small, Terminal.Ink, TextAnchor.MiddleLeft), minW: 0, flexW: 1);
                var marks = UiKit.LabelPx("Marks", r, $"{Mark(row.Pre)} → {Mark(row.Post)}", Readability.Small, Terminal.Muted, TextAnchor.MiddleCenter);
                marks.horizontalOverflow = HorizontalWrapMode.Overflow;
                Terminal.Size(marks, markW, -1, markW, -1, 0);
                var chip = UiKit.Box("Chip", r, ScreenDecor.Over(Terminal.Plate, c, 0.14f)); HudTheme.Round(chip); // opaque: a translucent tint reads too strong
                Terminal.Size(chip, chipW, chipH, chipW, chipH, 0, 0);
                var ct = UiKit.LabelPx("T", chip.transform, row.ChangeText, Readability.Meta, c, TextAnchor.MiddleCenter, FontStyle.Bold);
                ct.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiKit.Fill(ct.rectTransform);
            }
            UiKit.LabelPx("Note", p, "같은 개념을 처음과 끝에 다른 문장으로 물었습니다 · ○ 맞음 ✕ 틀림 ? 모름", Readability.Meta, Terminal.Muted);
        }

        protected override object EscapeResult() => _homePrep ? null : "close";

        bool _homePrep;

        async void OpenHomePrep()
        {
            if (_homePrep) return;
            _homePrep = true;
            try { await HomePrepScreen.Open(null); }
            catch (System.Exception e) { Debug.LogException(e); }
            finally { _homePrep = false; }
        }

        static Color RateColor(float rate) => rate >= 0.75f ? Terminal.Emerald : rate >= 0.5f ? Terminal.Amber : Terminal.Red;

        /// <summary>A plate that stacks its title (Readability.Small, bold, muted) and contents; as tall as they are.</summary>
        static RectTransform Plate(Transform parent, string title)
        {
            var p = UiKit.Box("Plate", parent, Terminal.Plate); HudTheme.Round(p);
            Terminal.VStack(p, 22, 16, 18, 10);
            if (title != null) UiKit.LabelPx("H", p.transform, title, Readability.Small, Terminal.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            return p.rectTransform;
        }

        /// <summary>A column of plates in a scrolling view (it scrolls only when 글자 크기 makes it taller than the room).</summary>
        static RectTransform ScrollColumn(Transform parent, float x, float y, float w, float h, float gap)
        {
            var col = DebriefUi.Scroll((RectTransform)parent, x - 6, y, w + 12, h, out var sr, gap);
            ScrollCue.Attach(sr, Terminal.Bg);
            return col;
        }

        /// <summary>The width of a bar's label column: its longest label at Readability.Small on one line.</summary>
        static float BarLabelW(IEnumerable<string> labels) =>
            Mathf.Ceil(Mathf.Max(3, labels.Select(l => (l ?? "").Length).DefaultIfEmpty(3).Max()) * Terminal.Px(Readability.Small) * 1.0f) + 12;

        /// <summary>A bar row: the label, a track that fills, and the figure on the right.</summary>
        void Bar(Transform parent, string label, float value, Color color, string right, float labelW, float rightW)
        {
            float rowH = Mathf.Ceil(Terminal.Px(Readability.Small) * Readability.LineHeightEm) + 8;
            var row = UiKit.Rect("Bar", parent);
            Terminal.Size(row, minH: rowH, prefH: rowH);
            var l = UiKit.LabelPx("L", row, label, Readability.Small, Terminal.Ink, TextAnchor.MiddleLeft);
            l.horizontalOverflow = HorizontalWrapMode.Overflow;
            Side(l.rectTransform, 0, labelW, false);
            var track = UiKit.Box("Track", row, Terminal.Rule).rectTransform;
            track.anchorMin = new Vector2(0, 0.5f); track.anchorMax = new Vector2(1, 0.5f); track.pivot = new Vector2(0.5f, 0.5f);
            track.offsetMin = new Vector2(labelW + 12, -5); track.offsetMax = new Vector2(-(rightW + 12), 5);
            var fill = UiKit.Box("Fill", track, color); fill.sprite = HudTheme.GradientSprite;
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            _bars.Add((fill.rectTransform, Mathf.Clamp01(value)));
            var r = UiKit.LabelPx("R", row, right, Readability.Small, color, TextAnchor.MiddleRight, FontStyle.Bold);
            r.horizontalOverflow = HorizontalWrapMode.Overflow;
            Side(r.rectTransform, 0, rightW, true);
        }

        /// <summary>Pins a child to its parent's left (or right) edge at this width, full height.</summary>
        static void Side(RectTransform rt, float inset, float width, bool right)
        {
            rt.anchorMin = new Vector2(right ? 1 : 0, 0); rt.anchorMax = new Vector2(right ? 1 : 0, 1); rt.pivot = new Vector2(right ? 1 : 0, 0.5f);
            rt.sizeDelta = new Vector2(width, 0); rt.anchoredPosition = new Vector2(right ? -inset : inset, 0);
        }

        protected override void Build()
        {
            var body = Terminal.Frame(Window, "생존 학습 리포트", "시뮬레이션 종료 · 기록 분석", Terminal.Emerald);
            float bw = W - Terminal.Inset * 2, bh = H - Terminal.Inset * 2 - Terminal.HeaderH - 2;
            const float pad = 32, gap = 20, top = 20;

            // ---- footer first: its height follows the 글자 크기 (buttons as wide as their labels, the two notes beside them) ----
            float btnH = Terminal.FitHeight();
            var close = Terminal.Button(body, "닫기  ·  Esc", Terminal.Emerald, true);
            close.onClick.AddListener(() => Finish("close"));
            var export = Terminal.Button(body, "기록 내보내기", Terminal.Emerald, false);
            export.onClick.AddListener(Export);
            // 우리 집 안전 준비 (비상연락카드, 안전 점검표, 안전체험관): from the game to the player's own home
            var home = Terminal.Button(body, "우리 집 안전 준비", Terminal.Emerald, false);
            home.onClick.AddListener(OpenHomePrep);
            float bx = bw - pad;
            float[] bws = { Terminal.FitWidth(close, 200), Terminal.FitWidth(export, 220), Terminal.FitWidth(home, 240) };
            var btns = new[] { close, export, home };
            var btnX = new float[3];
            for (int i = 0; i < 3; i++) { bx -= bws[i]; btnX[i] = bx; bx -= 14; }
            const string fictionText = "가상의 체험 기록입니다. 실제 상황에서는 정부와 지자체의 안내를 따르세요.";
            float noteW = bx - 24 - pad + 14;
            float fictionH = Terminal.Room(Readability.Meta, Terminal.LinesFor(fictionText.Length, Readability.Meta, noteW));
            float statusH = Terminal.Room(Readability.Meta, Terminal.LinesFor(62, Readability.Meta, noteW)); // the saved line, file name included
            float footIn = Mathf.Max(btnH, fictionH + 4 + statusH), foot = footIn + 36;
            for (int i = 0; i < 3; i++) UiKit.At((RectTransform)btns[i].transform, btnX[i], bh - 18 - (footIn + btnH) / 2, bws[i], btnH);
            var fiction = UiKit.LabelPx("Fiction", body, fictionText, Readability.Meta, Terminal.Muted, TextAnchor.UpperLeft);
            UiKit.At(fiction.rectTransform, pad, bh - 18 - footIn, noteW, fictionH);
            _status = UiKit.LabelPx("Status", body, "", Readability.Meta, Terminal.Muted, TextAnchor.UpperLeft);
            UiKit.At(_status.rectTransform, pad, bh - 18 - footIn + fictionH + 4, noteW, statusH);

            float colH = bh - top - foot;
            float lw = 440, mw = 500, rw = bw - pad * 2 - lw - mw - gap * 2;
            float lx = pad, mx = lx + lw + gap, rx = mx + mw + gap;

            // ---- left: the headline, the golden time, the final condition ----
            var left = ScrollColumn(body, lx, top, lw, colH, 16);
            var rateP = Plate(left, "행동요령 준수율");
            var gaugeBox = UiKit.Rect("GaugeBox", rateP);
            Terminal.Size(gaugeBox, minH: 172, prefH: 172);
            var gaugeGo = new GameObject("Gauge", typeof(RectTransform), typeof(CanvasRenderer));
            gaugeGo.transform.SetParent(gaugeBox, false);
            _gauge = gaugeGo.AddComponent<TerminalGauge>();
            _gauge.raycastTarget = false; _gauge.Thickness = 18; _gauge.color = RateColor(_d.Rate);
            var grt = _gauge.rectTransform; grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(0.5f, 0.5f); grt.anchoredPosition = Vector2.zero; grt.sizeDelta = new Vector2(172, 172);
            // the figure inside the ring: a numeral in a small graphic (UiKit.Print), held at 42 px at every 글자 크기 so
            // "100%" stays inside the 136 px hole (it is already twice the body size)
            _rateText = UiKit.Print("Rate", gaugeBox, _d.Total == 0 ? "–" : "0%", Mathf.RoundToInt(42 / Mathf.Max(1f, TextScaler.Scale)), Terminal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            _rateText.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Fill(_rateText.rectTransform);
            string of = _d.Total == 0 ? "판정할 행동 기록이 아직 없습니다" : $"판정한 행동 {_d.Total}개 중 {_d.Ok}개가 행동요령과 같았습니다";
            UiKit.LabelPx("Of", rateP, of, Readability.Body, Terminal.Ink, TextAnchor.UpperCenter);
            UiKit.LabelPx("Note", rateP, "생존 확률이 아니라, 기록된 행동의 비율입니다", Readability.Meta, Terminal.Muted, TextAnchor.UpperCenter);

            var goldP = Plate(left, "경보에서 대피소까지");
            if (_d.GoldenMinutes.HasValue)
            {
                bool ok = _d.GoldenOk == true;
                Color c = ok ? Terminal.Emerald : Terminal.Red;
                var row = UiKit.Rect("Row", goldP);
                Terminal.HStack(row, 14, TextAnchor.MiddleLeft);
                var clock = Terminal.Icon(row, "clock", c, 44);
                Terminal.Size(clock, 44, 44, 44, 44, 0, 0);
                var min = UiKit.LabelPx("Min", row, $"{_d.GoldenMinutes}분", 40, Terminal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                min.horizontalOverflow = HorizontalWrapMode.Overflow;
                Terminal.Size(UiKit.Rect("Gap", row), minW: 0, flexW: 1);
                var chip = UiKit.Box("Chip", row, Terminal.Tint(c, 0.18f)); HudTheme.Round(chip);
                Terminal.HStack(chip, 0, TextAnchor.MiddleCenter).padding = new RectOffset(18, 18, 8, 8);
                var ct = UiKit.LabelPx("T", chip.transform, ok ? "O  제때" : "X  늦음", Readability.Body, c, TextAnchor.MiddleCenter, FontStyle.Bold);
                ct.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiKit.LabelPx("Limit", goldP, $"이 이야기의 제한 시간 {LearningReport.GoldenLimit}분", Readability.Small, Terminal.Muted, TextAnchor.MiddleLeft);
            }
            else UiKit.LabelPx("None", goldP, "이번 체험에는 경보 뒤 대피소에 도착한 기록이 없습니다.", Readability.Body, Terminal.Muted);

            var vitP = Plate(left, "종료 시 상태");
            var stats = new (string key, string label, double v, bool worse)[] { ("health", "체력", _d.Health, false), ("thirst", "갈증", _d.Thirst, true), ("fatigue", "피로", _d.Fatigue, true), ("tension", "긴장", _d.Tension, true) };
            var words = stats.Select(s => GameRules.StatWord(s.key, s.v)).ToArray();
            float vitLabelW = BarLabelW(stats.Select(s => s.label));
            float vitRightW = BarLabelW(words);
            for (int i = 0; i < stats.Length; i++)
            {
                var s = stats[i];
                Bar(vitP, s.label, (float)((s.worse ? 100 - s.v : s.v) / 100.0), HudTheme.StatColor(words[i]), words[i], vitLabelW, vitRightW);
            }

            // ---- middle: areas ----
            var middle = ScrollColumn(body, mx, top, mw, colH, 16);
            var areaP = Plate(middle, "영역별 대처");
            if (_d.Axes.Count >= 3)
            {
                const float rs = 200;
                float labelH = Terminal.Room(Readability.Small, 2), sideW = (mw - 44 - rs) / 2 - 14;
                var block = UiKit.Rect("RadarBlock", areaP);
                float blockH = rs + labelH * 2 + 24;
                Terminal.Size(block, minH: blockH, prefH: blockH);
                var radarGo = new GameObject("Radar", typeof(RectTransform), typeof(CanvasRenderer));
                radarGo.transform.SetParent(block, false);
                _radar = radarGo.AddComponent<TerminalRadar>();
                _radar.raycastTarget = false; _radar.color = Terminal.Emerald; _radar.Grow = 0;
                _radar.SetValues(_d.Axes.Select(a => a.Score));
                var rrt = _radar.rectTransform;
                rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f); rrt.pivot = new Vector2(0.5f, 0.5f);
                rrt.anchoredPosition = Vector2.zero; rrt.sizeDelta = new Vector2(rs, rs);
                for (int i = 0; i < _d.Axes.Count; i++)
                {
                    // each axis name sits just outside its corner: to the side for the left and right corners, above or
                    // below for the top and bottom ones (two lines of room at 글자 크기 아주 크게)
                    var dir = TerminalRadar.AxisDir(i, _d.Axes.Count);
                    bool side = Mathf.Abs(dir.x) > 0.3f;
                    var align = !side ? TextAnchor.MiddleCenter : dir.x > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                    var l = UiKit.LabelPx("Axis", block, _d.Axes[i].Label, Readability.Small, Terminal.Ink, align, FontStyle.Bold);
                    var lrt = l.rectTransform;
                    lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
                    Vector2 at = dir * (rs / 2 + 10);
                    if (side)
                    {
                        lrt.pivot = new Vector2(dir.x > 0 ? 0 : 1, 0.5f);
                        lrt.sizeDelta = new Vector2(sideW, labelH);
                    }
                    else
                    {
                        lrt.pivot = new Vector2(0.5f, dir.y > 0 ? 0 : 1);
                        lrt.sizeDelta = new Vector2(Mathf.Min(mw - 44, 260), labelH);
                    }
                    lrt.anchoredPosition = at;
                }
            }
            else if (_d.Axes.Count > 0)
                UiKit.LabelPx("Few", areaP, "판정된 영역이 3개가 되면 레이더 차트로 보여 줍니다.", Readability.Body, Terminal.Muted);
            else UiKit.LabelPx("None", areaP, "아직 판정할 기록이 없습니다. 준비 단계와 경보 이후의 행동이 여기에 쌓입니다.", Readability.Body, Terminal.Muted);
            if (_d.Axes.Count > 0)
            {
                float axLabelW = BarLabelW(_d.Axes.Select(a => a.Label));
                float axRightW = BarLabelW(_d.Axes.Select(a => $"{a.Ok}/{a.Total}"));
                foreach (var a in _d.Axes) Bar(areaP, a.Label, a.Score, RateColor(a.Score), $"{a.Ok}/{a.Total}", axLabelW, axRightW);
            }

            // ---- right: 사전 → 사후 퀴즈 (when the run has one), then the judged actions (the list takes the rest and scrolls) ----
            var right = UiKit.Rect("Right", body);
            UiKit.At(right, rx, top, rw, colH);
            Terminal.VStack(right, 0, 0, 0, gap);
            if (_d.Quiz != null) QuizPlate(right);
            int bad = _d.Total - _d.Ok;
            var listP = Plate(right, $"대처 항목     O {_d.Ok}  ·  X {bad}");
            Terminal.Size(listP, minH: 160, flexH: 1);
            var listArea = UiKit.Rect("ListArea", listP);
            Terminal.Size(listArea, minH: 80, flexH: 1);
            var col = UiKit.ScrollList("List", listArea, 10);
            var listScroll = col.parent.GetComponent<ScrollRect>();
            var listBg = col.parent.GetComponent<Image>();
            if (listBg) listBg.color = new Color(0, 0, 0, 0);
            ScrollCue.Attach(listScroll, Terminal.Plate); // the fold cut the last row mid-line with no sign there was more
            var facts = TerminalData.Facts;
            int n = 0;
            foreach (var row in _d.Rows.OrderBy(r => r.Ok))
            {
                Color c = row.Ok ? Terminal.Emerald : Terminal.Red;
                var card = DebriefUi.Card(col, row.Ok ? Terminal.PlateHi : ScreenDecor.Over(Terminal.Plate, Terminal.Red, 0.08f), 20, 14, 8);
                HudTheme.Round(card.GetComponent<Image>());
                UiKit.LabelPx("Label", card, $"<b><color={Terminal.Rgb(c)}>{(row.Ok ? "O" : "X")}</color></b>   {row.Label}", Readability.Body, Terminal.Ink, style: row.Ok ? FontStyle.Normal : FontStyle.Bold);
                var f = row.Ok ? null : facts.Fact(row.FactId);
                if (f != null)
                {
                    UiKit.LabelPx("Why", card, "실제 상황에서는", Readability.Meta, Terminal.Amber, style: FontStyle.Bold);
                    UiKit.LabelPx("Fact", card, f.Text, FactPx, Terminal.Ink);
                    string pub = facts.Source(f.SourceId)?.Publisher;
                    if (!string.IsNullOrEmpty(pub)) UiKit.LabelPx("Src", card, "출처 · " + pub, Readability.Meta, Terminal.Muted);
                }
                UiAppear.On(card.gameObject, 0.25f + n++ * 0.05f, slide: false);
            }
            if (_d.Rows.Count == 0) UiKit.LabelPx("Empty", col, "기록된 행동이 없습니다.", Readability.Body, Terminal.Muted);
        }

        /// <summary>The fact under a judged action: primary reading text (24-26).</summary>
        const int FactPx = Readability.Fact;

        /// <summary>How far the gauge and bars have filled, 0..1, this long after the screen opened (pure; tested).</summary>
        public static float Fill(float sinceOpen, bool reduceMotion) => reduceMotion ? 1f : HudMotion.OutCubic(Mathf.Clamp01((sinceOpen - 0.3f) / 0.9f));

        protected override void Update()
        {
            base.Update();
            if (_d == null || !_gauge) return;
            float k = Fill(Time.unscaledTime - OpenedAt, AiOn.Rendering.AtmosphereDirector.ReduceMotion);
            _gauge.Value = _d.Rate * k;
            if (_d.Total > 0)
            {
                int pct = Mathf.RoundToInt(_d.Rate * k * 100f);
                if (pct != _shownPct) { _shownPct = pct; _rateText.text = pct + "%"; } // formats only when the figure changes
            }
            if (_radar) _radar.Grow = k;
            foreach (var (fill, value) in _bars) if (fill) fill.anchorMax = new Vector2(value * k, 1);
        }
    }
}
