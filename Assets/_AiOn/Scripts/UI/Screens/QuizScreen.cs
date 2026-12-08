// 사전/사후 퀴즈 (competition upgrade): the terminal that asks QuizLogic's seven questions. Pages: the offer (풀기 /
// 건너뛰기) -> one question at a time (no answer shown) -> the pre quiz's "마쳤습니다" or, after the post quiz, the result:
// per concept 사전 → 사후 (몰랐음 → 앎 …), the answer given, the right one, and the facts that say it with who published
// them. The result page can write the 플레이테스트 기록 (PlaytestExport) to Application.persistentDataPath/exports and
// shows where. Keys: 1-9 or ↑/↓ + Enter/Space, Backspace = 이전 문항, PgUp/PgDn scroll; pad d-pad + A, B = 이전.
// No timer. Low vision: each page is read aloud (HostSettings.Speak). Reduce motion: nothing moves but the window.
// Competition polish (minigames-b): choices lift under the pointer and squash when pressed; the chosen one lights up
// for a beat before the next question slides in, and the progress bar runs on to the new count. Nothing tells right
// from wrong before the result page (the quiz's rule).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.UI.Polish;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    public class QuizScreen : UiScreen
    {
        /// <summary>1120 wide: a body line holds about 40 Hangul at 25 px (1320 ran past 50); 1000 tall for 글자 크기 아주 크게.</summary>
        public const float W = 1120, H = 1000;

        public static void Register(AiOn.Story.UnityStoryHost host) => host.Screens[QuizLogic.Screen] = Open;

        /// <summary>
        /// ui.quiz({ phase: "pre"|"post", seed, profile, pre: answers json (post), export: PlaytestExport base (post), mode,
        /// concepts: the concept ids to ask (a class; default all), exportSeed: the export's anonymous id seed })
        /// -> the answers json (QuizAnswers.ToJson) or { phase, skipped: true }.
        /// </summary>
        public static async Task<JToken> Open(JObject o)
        {
            var r = await Show<QuizScreen>(s => s._o = o ?? new JObject(), W, H);
            return r as JToken ?? new JObject { ["phase"] = (string)(o?["phase"]) ?? QuizLogic.Pre, ["skipped"] = true };
        }

        enum Page { Intro, Question, PreDone, Result }

        JObject _o;
        string _phase;
        uint _seed;
        bool _lowVision;
        List<QuizLogic.Question> _qs;
        QuizAnswers _answers, _pre;
        int _index;
        Page _page;
        RectTransform _body, _content;
        Text _status;
        ScrollRect _scroll;
        string _exportedPath;
        bool _teacher;
        float _pageAt;
        /// <summary>The results page ignores Enter / Space / A this long: a press meant for the last question must not skip it.</summary>
        const float ResultHold = 1.2f;

        protected override object EscapeResult() => _page == Page.Intro ? Skipped() : null; // mid-quiz Esc does nothing

        JObject Skipped() => new JObject { ["phase"] = _phase, ["skipped"] = true };

        protected override void Build()
        {
            _phase = (string)_o["phase"] == QuizLogic.Post ? QuizLogic.Post : QuizLogic.Pre;
            _seed = _o["seed"] != null && _o["seed"].Type == JTokenType.Integer ? unchecked((uint)(long)_o["seed"]) : 1u;
            _lowVision = (string)_o["profile"] == "lowvision";
            _pre = QuizAnswers.Read(_o["pre"]);
            _teacher = (string)_o["mode"] == "teacher";
            var only = _o["concepts"] is JArray ca && ca.Count > 0 ? ca.Select(x => (string)x).Where(x => QuizLogic.Item(x) != null).ToList() : null;
            _qs = QuizLogic.Questions(_phase, QuizLogic.SeedFor(_seed, _phase), only != null && only.Count > 0 ? only : null);
            _answers = new QuizAnswers { Phase = _phase, Seed = _seed };
            _body = Terminal.Frame(Window, QuizLogic.IntroTitle(_phase) + $" · {_qs.Count}문항",
                _phase == QuizLogic.Post ? "이야기를 마친 뒤 · 다시 확인" : "시작하기 전 · 지금 아는 만큼", _phase == QuizLogic.Post ? Terminal.Emerald : Terminal.Amber);
            Show(Page.Intro);
        }

        float BW => W - Terminal.Inset * 2;
        float BH => H - Terminal.Inset * 2 - Terminal.HeaderH - 2;
        const float Pad = 40; // 32-40 padding (Readability.PadMax)

        // ---------------------------------------------------------------- pages

        readonly List<(Button b, Action act, Image img, Color c)> _nav = new();
        int _cursor = -1, _primary = -1;

        /// <summary>A pick is lighting up before the next page: further presses wait for it.</summary>
        bool _advancing;
        float _shownFill;
        static bool Still => AiOn.Rendering.AtmosphereDirector.ReduceMotion;

        void Show(Page p)
        {
            _advancing = false;
            Tween.Stop(gameObject, "answer"); // a page change (이전 문항 during the highlight) cancels the queued advance
            bool slide = _page != p || p == Page.Question;
            _page = p;
            _pageAt = Time.unscaledTime;
            Clear(_body);
            _nav.Clear(); _cursor = -1; _primary = -1; _scroll = null; _status = null;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            // the key line along the bottom (meta size; two lines of room when 글자 크기 makes it wrap)
            string keysText = KeysLine();
            float keysH = Terminal.Room(Readability.Meta, Terminal.LinesFor(keysText.Length, Readability.Meta, BW - Pad * 2));
            _keysY = BH - 16 - keysH;
            var spoken = new System.Text.StringBuilder();
            switch (p)
            {
                case Page.Intro: Intro(spoken); break;
                case Page.Question: Question(spoken); break;
                case Page.PreDone: PreDone(spoken); break;
                default: Result(spoken); break;
            }
            var keys = UiKit.LabelPx("Keys", _body, keysText, Readability.Meta, Terminal.Muted, TextAnchor.LowerLeft);
            UiKit.At(keys.rectTransform, Pad, _keysY, BW - Pad * 2, keysH);
            if (_lowVision) Speak(spoken.ToString());
            if (slide) SlideIn();
        }

        /// <summary>Top of the key line (the footer's buttons and the pages' lists sit above it).</summary>
        float _keysY;

        /// <summary>The new page's content slides in from the right and fades up (not under 움직임 줄이기).</summary>
        void SlideIn()
        {
            if (Still || !Application.isPlaying) return;
            var kids = new List<RectTransform>();
            foreach (Transform c in _body) if (c is RectTransform r && r.name != "Keys") kids.Add(r);
            var starts = kids.Select(k => k.anchoredPosition).ToList();
            var groups = kids.Select(k => { if (!k.TryGetComponent(out CanvasGroup g)) g = k.gameObject.AddComponent<CanvasGroup>(); return g; }).ToList();
            Tween.Run(_body.gameObject, 0.22f, t =>
            {
                float e = Ease.OutCubic(t);
                for (int i = 0; i < kids.Count; i++)
                {
                    if (!kids[i]) continue;
                    kids[i].anchoredPosition = starts[i] + new Vector2(28f * (1 - e), 0);
                    groups[i].alpha = e;
                }
            }, null, "slide");
        }

        string KeysLine()
        {
            bool pad = Gamepad.current != null;
            return _page switch
            {
                Page.Question => "1~9 또는 ↑↓ + Enter · 클릭   Backspace 이전 문항" + (pad ? "   게임패드: 십자키 + A, B 이전" : "") + "   시간 제한 없음",
                Page.Result => "↑↓ + Enter · 클릭   PgUp/PgDn 스크롤" + (pad ? "   게임패드: 십자키 + A, 오른쪽 스틱 스크롤" : ""),
                _ => "1~9 또는 ↑↓ + Enter · 클릭" + (pad ? "   게임패드: 십자키 + A" : "") + (_page == Page.Intro ? "   Esc 건너뛰기" : ""),
            };
        }

        /// <summary>
        /// The page's column, from y down to bottom: a scrolling list (so a long question or 글자 크기 아주 크게 never
        /// spills over the footer; the cursor scrolls its row into view). PgUp/PgDn and the right stick scroll it.
        /// </summary>
        RectTransform Column(float y, float bottom, float spacing = 14)
        {
            var col = DebriefUi.Scroll(_body, Pad - 6, y, BW - Pad * 2 + 12, Mathf.Max(120, bottom - y), out _scroll, spacing);
            ScrollCue.Attach(_scroll, Terminal.Bg);
            return col;
        }

        /// <summary>A heading at the top of the page (beside the badge when there is one); returns the y under it.</summary>
        float PageTitle(string title, int size, float x, float y, float minH)
        {
            float w = BW - Pad - x;
            var t = UiKit.LabelPx("Title", _body, title, size, Terminal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.At(t.rectTransform, x, y, w, minH);
            float h = Mathf.Max(minH, Mathf.Ceil(t.preferredHeight) + 2);
            t.rectTransform.sizeDelta = new Vector2(w, h);
            return y + h;
        }

        Button Choice(Transform parent, string label, Action act, bool primary = false, int size = Readability.Button)
        {
            int n = _nav.Count + 1;
            var bg = primary ? Terminal.Tint(_phase == QuizLogic.Post ? Terminal.Emerald : Terminal.Amber, 1f) : Terminal.PlateHi;
            var img = UiKit.Box("Choice", parent, bg, raycast: true);
            HudTheme.Round(img);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var lay = img.gameObject.AddComponent<VerticalLayoutGroup>();
            lay.padding = new RectOffset(28, 28, 18, 18);
            lay.childAlignment = TextAnchor.MiddleLeft;
            lay.childControlWidth = true; lay.childForceExpandWidth = true; lay.childControlHeight = true; lay.childForceExpandHeight = false;
            img.gameObject.AddComponent<LayoutElement>().minHeight = 68;
            string mark = n <= 9 ? $"<b><color={(primary ? "#0B0F19" : Terminal.Rgb(Terminal.Muted))}>{n}</color></b>   " : "";
            UiKit.LabelPx("Text", img.transform, mark + label, size, primary ? Terminal.Bg : Terminal.Ink, TextAnchor.MiddleLeft, primary ? FontStyle.Bold : FontStyle.Normal);
            var trig = img.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => UiSound.Play("tick"));
            trig.triggers.Add(enter);
            PressFeel.On(b, sounds: false).HoverScale = 1.015f; // the tick is the trigger's; a wide row grows only a little
            b.onClick.AddListener(() => { UiSound.Play("click"); act(); });
            if (primary && _primary < 0) _primary = _nav.Count;
            _nav.Add((b, act, img, bg));
            return b;
        }

        void Badge(string icon, Color tone, float x, float y)
        {
            var badge = UiKit.Box("Badge", _body, Terminal.Tint(tone, 0.16f)); badge.sprite = HudDraw.DiscSprite;
            UiKit.At(badge.rectTransform, x, y, 72, 72);
            var ic = Terminal.Icon(badge.transform, icon, tone, 38);
            var irt = ic.rectTransform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f); irt.anchoredPosition = Vector2.zero;
        }

        void Intro(System.Text.StringBuilder spoken)
        {
            Color tone = _phase == QuizLogic.Post ? Terminal.Emerald : Terminal.Amber;
            Badge(_phase == QuizLogic.Post ? "check" : "radio", tone, Pad, 40);
            string title = _phase == QuizLogic.Post ? (_pre != null ? "처음에 풀었던 내용을 다시 확인해요" : "이번 체험에서 배운 것을 확인해요") : "시작하기 전에, 지금 아는 만큼";
            float y = PageTitle(title, 36, Pad + 96, 40, 72);
            var col = Column(y + 24, _keysY - 16, 16);
            string body = QuizLogic.IntroBody(_phase, _pre != null, _qs.Count, _teacher);
            UiKit.LabelPx("Body", col, body, Readability.Read, Terminal.Ink);
            // what it asks about: neutral topic names (the labels would give answers away: "엘리베이터 대신 계단")
            UiKit.LabelPx("Topics", col, "다루는 것 · " + string.Join(" · ", _qs.Select(q => q.Item.Topic)), Readability.Small, Terminal.Muted);
            UiKit.LabelPx("Note", col, QuizLogic.IntroNote, Readability.Small, Terminal.Muted);
            var gap = UiKit.Rect("Gap", col); gap.gameObject.AddComponent<LayoutElement>().minHeight = 12;
            Choice(col, "풀기 ▶", () => { _index = 0; Show(Page.Question); }, primary: true);
            Choice(col, "건너뛰기", () => Finish(Skipped()));
            spoken.Append(title).Append(". ").Append(body).Append(' ').Append(QuizLogic.IntroNote).Append(" 1번, 풀기. 2번, 건너뛰기.");
        }

        void Question(System.Text.StringBuilder spoken)
        {
            var q = _qs[_index];
            int n = _qs.Count;
            float countH = Terminal.Room(Readability.Small);
            UiKit.At(UiKit.LabelPx("Count", _body, $"문항 {_index + 1} / {n}", Readability.Small, Terminal.Muted, TextAnchor.MiddleLeft, FontStyle.Bold).rectTransform, Pad, 26, 400, countH);
            float trackY = 26 + countH + 10;
            var track = UiKit.Box("Track", _body, Terminal.Rule).rectTransform; UiKit.At(track, Pad, trackY, BW - Pad * 2, 6);
            var fill = UiKit.Box("Fill", track, _phase == QuizLogic.Post ? Terminal.Emerald : Terminal.Amber).rectTransform;
            float to = (_index + 1f) / n, from = Mathf.Clamp(_shownFill, 0, 1);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(to, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            if (!Still && Mathf.Abs(to - from) > 0.001f)
                Tween.Run(fill.gameObject, 0.35f, t => { if (fill) fill.anchorMax = new Vector2(Mathf.Lerp(from, to, Ease.OutCubic(t)), 1); }, null, "fill");
            _shownFill = to;
            // 이전 문항 sits in the footer, above the key line (its row is kept on the first question too, so the list does not jump)
            float btnH = Terminal.FitHeight(52), btnY = _keysY - 14 - btnH;
            var col = Column(trackY + 6 + 22, btnY - 14, 14);
            var prompt = UiKit.LabelPx("Prompt", col, q.Prompt, 30, Terminal.Ink, style: FontStyle.Bold);
            prompt.lineSpacing = 1.15f;
            var gap = UiKit.Rect("Gap", col); gap.gameObject.AddComponent<LayoutElement>().minHeight = 10;
            spoken.Append($"문항 {_index + 1}. ").Append(EasyKorean.Of(q.Prompt)).Append(' ');
            string was = _answers.Pick(q.Item.Id);
            int i = 0;
            foreach (var opt in q.Options)
            {
                var id = opt.Id;
                Choice(col, opt.Text + (was == id ? $"   <color={Readability.InkMutedHex}>(고른 답)</color>" : ""), () => Answer(q, id), size: opt.Id == QuizLogic.Unsure ? Readability.Body : Readability.Button);
                spoken.Append(++i).Append("번, ").Append(opt.Text).Append(". ");
            }
            if (_index > 0)
            {
                var back = Terminal.Button(_body, "◀ 이전 문항", Terminal.Muted, false);
                float bw = Terminal.FitWidth(back, 220);
                UiKit.At((RectTransform)back.transform, Pad, btnY, bw, btnH);
                back.onClick.AddListener(Back);
            }
        }

        void Answer(QuizLogic.Question q, string id)
        {
            if (_advancing) return;
            _answers.Picks[q.Item.Id] = id;
            if (!_answers.Order.Contains(q.Item.Id)) _answers.Order.Add(q.Item.Id);
            // the chosen row lights up for a beat (a choice, not a verdict: the same colour whatever was picked)
            int chosen = q.Options.FindIndex(o => o.Id == id);
            if (!Still && Application.isPlaying && chosen >= 0 && chosen < _nav.Count && _nav[chosen].img)
            {
                _advancing = true;
                var img = _nav[chosen].img;
                var lit = Color.Lerp(_nav[chosen].c, _phase == QuizLogic.Post ? Terminal.Emerald : Terminal.Amber, 0.55f);
                img.color = lit;
                Tween.Run(gameObject, 0.17f, _ => { }, Next, "answer");
                return;
            }
            Next();
        }

        void Next()
        {
            if (_index + 1 < _qs.Count) { _index++; Show(Page.Question); return; }
            if (_phase == QuizLogic.Pre) Show(Page.PreDone);
            else Show(Page.Result);
        }

        void Back()
        {
            if (_page != Page.Question || _index == 0) return;
            UiSound.Play("click");
            _index--; Show(Page.Question);
        }

        void PreDone(System.Text.StringBuilder spoken)
        {
            Badge("check", Terminal.Amber, Pad, 40);
            float y = PageTitle(QuizLogic.PreDoneTitle, 36, Pad + 96, 40, 72);
            var col = Column(y + 24, _keysY - 16, 16);
            string doneBody = QuizLogic.PreDoneBody(_teacher);
            UiKit.LabelPx("Body", col, doneBody, Readability.Read, Terminal.Ink);
            int unsure = _answers.Picks.Values.Count(v => v == QuizLogic.Unsure);
            if (unsure > 0) UiKit.LabelPx("Unsure", col, $"'잘 모르겠어요'를 고른 문항 {unsure}개 · {(_teacher ? "수업" : "이야기")} 속에서 만나게 됩니다.", Readability.Small, Terminal.Muted);
            var gap = UiKit.Rect("Gap", col); gap.gameObject.AddComponent<LayoutElement>().minHeight = 12;
            Choice(col, "계속 ▶", () => Finish(_answers.ToJson()), primary: true);
            spoken.Append(QuizLogic.PreDoneTitle).Append(". ").Append(doneBody);
        }

        static Color ChangeColor(string change) => change switch
        {
            "learned" => Terminal.Emerald,
            "kept" or "postRight" => Terminal.Sky,
            "slipped" => Terminal.Amber,
            _ => Terminal.Red,
        };

        /// <summary>What changed first: newly learned, then what slipped or is still to review, then what was already known.</summary>
        static int ResultOrder(string change) => change switch { "learned" => 0, "slipped" => 1, "missed" => 2, "postWrong" => 3, "kept" => 4, _ => 5 };

        void Result(System.Text.StringBuilder spoken)
        {
            var cmp = QuizLogic.Compare(_pre, _answers);
            string head = QuizLogic.Headline(cmp);
            float y = PageTitle(head, 32, Pad, 24, Terminal.Room(32));
            var note = UiKit.LabelPx("Note", _body, QuizLogic.ResultNote, Readability.Small, Terminal.Muted, TextAnchor.UpperLeft);
            UiKit.At(note.rectTransform, Pad, y + 6, BW - Pad * 2, Terminal.Room(Readability.Small));
            float noteH = Mathf.Max(Terminal.Room(Readability.Small), Mathf.Ceil(note.preferredHeight) + 2);
            note.rectTransform.sizeDelta = new Vector2(BW - Pad * 2, noteH);
            y += 6 + noteH + 18;
            spoken.Append(head).Append(". ");

            // footer: the status line on the left, 기록 내보내기 and 계속 on the right, above the key line
            float btnH = Terminal.FitHeight();
            var export = MakeButton("기록 내보내기", false, Export);
            var done = MakeButton("계속 ▶", true, () => Finish(_answers.ToJson()));
            float doneW = Terminal.FitWidth(done, 220), exportW = Terminal.FitWidth(export, 240);
            float statusW = BW - Pad * 2 - doneW - exportW - 16 - 28;
            const string statusText = "기록 내보내기: 이 컴퓨터에 JSON·CSV 파일로만 저장합니다 (네트워크 없음, 이름 없음).";
            float statusH = Terminal.Room(Readability.Meta, Mathf.Max(Terminal.LinesFor(statusText.Length, Readability.Meta, statusW), Terminal.LinesFor(62, Readability.Meta, statusW)));
            float rowH = Mathf.Max(btnH, statusH), rowY = _keysY - 14 - rowH;
            UiKit.At((RectTransform)export.transform, BW - Pad - doneW - 16 - exportW, rowY + (rowH - btnH) / 2, exportW, btnH);
            UiKit.At((RectTransform)done.transform, BW - Pad - doneW, rowY + (rowH - btnH) / 2, doneW, btnH);
            _status = UiKit.LabelPx("Status", _body, statusText, Readability.Meta, Terminal.Muted, TextAnchor.MiddleLeft);
            UiKit.At(_status.rectTransform, Pad, rowY, statusW, rowH);

            var facts = TerminalData.Facts;
            _content = DebriefUi.Scroll(_body, Pad - 6, y, BW - Pad * 2 + 12, Mathf.Max(120, rowY - 16 - y), out _scroll, 14);
            ScrollCue.Attach(_scroll, Terminal.Bg);
            foreach (var row in cmp.Rows.OrderBy(r => ResultOrder(r.Change)))
            {
                var item = QuizLogic.Item(row.Concept);
                var card = DebriefUi.Card(_content, Terminal.Plate, 26, 20, 10);
                HudTheme.Round(card.GetComponent<Image>());
                Color c = ChangeColor(row.Change);
                UiKit.LabelPx("Concept", card, $"<b><color={Terminal.Rgb(c)}>[{row.ChangeText}]</color></b>   <b>{row.Label}</b>", Readability.Body + 2, Terminal.Ink);
                var ask = item.Post;
                var pick = _answers.Pick(item.Id);
                var picked = pick == QuizLogic.Unsure ? QuizLogic.UnsureText : ask.Options.FirstOrDefault(o => o.Id == pick)?.Text ?? "—";
                bool right = row.Post == "right";
                UiKit.LabelPx("Mine", card, $"<color={Terminal.Rgb(right ? Terminal.Emerald : Terminal.Red)}>{(right ? "✓" : "✕")}</color>  내 답 · {picked}", Readability.Body, Terminal.Ink);
                if (!right) UiKit.LabelPx("Right", card, $"<color={Terminal.Rgb(Terminal.Emerald)}>✓</color>  맞는 답 · {ask.Right?.Text}", Readability.Body, Terminal.Ink);
                spoken.Append(row.Label).Append(", ").Append(row.ChangeText).Append(". ");
                // low vision hears the payoff too: the right answer and the fact behind it where the answer was not right
                if (!right)
                {
                    spoken.Append("맞는 답, ").Append(ask.Right?.Text).Append(". ");
                    var first = item.Facts.FirstOrDefault(id => facts.Fact(id) != null);
                    if (first != null) spoken.Append("근거, ").Append(EasyKorean.FactText(facts, first) ?? facts.Fact(first).Text).Append(' ');
                }
                foreach (var id in item.Facts)
                {
                    var f = facts.Fact(id);
                    if (f == null) continue;
                    string pub = facts.Source(f.SourceId)?.Publisher;
                    // the mode-aware wording: the ▸ prefix would keep UiKit.Label's whole-string 쉬운 한국어 lookup from matching
                    string shown = EasyKorean.FactText(facts, id) ?? f.Text;
                    // the source on its own line under the sentence (meta size), not squeezed onto its end
                    string src = string.IsNullOrEmpty(pub) ? "" : $"\n<size={AiOn.Settings.SettingsMath.Scaled(Readability.Meta, TextScaler.Scale)}><color={Terminal.Rgb(Terminal.Muted)}>출처 · {pub}</color></size>";
                    UiKit.LabelPx("Fact", card, $"<color={Terminal.Rgb(Terminal.Amber)}>▸</color> {shown}" + src, FactPx, Terminal.Ink);
                }
            }
        }

        /// <summary>A fact sentence on the result page: primary reading text (24-26).</summary>
        const int FactPx = Readability.Fact;

        Button MakeButton(string label, bool primary, Action act)
        {
            var b = Terminal.Button(_body, label, Terminal.Emerald, primary);
            PressFeel.On(b);
            var img = b.GetComponent<Image>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => act());
            if (primary && _primary < 0) _primary = _nav.Count;
            _nav.Add((b, act, img, img.color));
            return b;
        }

        void Export()
        {
            try
            {
                uint? exportSeed = _o["exportSeed"] != null && _o["exportSeed"].Type == JTokenType.Integer ? unchecked((uint)(long)_o["exportSeed"]) : (uint?)null;
                var basis = _o["export"] as JObject ?? PlaytestExport.Build(null, (string)_o["mode"] ?? "story", DateTime.UtcNow, seed: exportSeed ?? _seed);
                var data = PlaytestExport.WithQuiz((JObject)basis.DeepClone(), _phase == QuizLogic.Post ? _pre : _answers, _phase == QuizLogic.Post ? _answers : null);
                _exportedPath = PlaytestExport.Write(data, System.IO.Path.Combine(Application.persistentDataPath, PlaytestExport.Folder), DateTime.Now);
                if (_status) { _status.text = PlaytestExport.SavedLine(_exportedPath); _status.color = Terminal.Emerald; }
                if (_lowVision) Speak("기록을 이 컴퓨터에 저장했습니다.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (_status) { _status.text = "저장하지 못했습니다: " + e.GetType().Name; _status.color = Terminal.Red; }
            }
        }

        // ---------------------------------------------------------------- input

        protected override void Update()
        {
            base.Update();
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            if (Time.unscaledTime - OpenedAt < 0.25f || _nav.Count == 0) return;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int move = 0; bool press = false, back = false; float scroll = 0;
            if (kb != null)
            {
                move += (kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
                press |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                back |= kb.backspaceKey.wasPressedThisFrame;
                scroll += (kb.pageUpKey.wasPressedThisFrame ? 1 : 0) - (kb.pageDownKey.wasPressedThisFrame ? 1 : 0);
                if (_page != Page.Result)
                    for (int i = 0; i < 9 && i < _nav.Count; i++)
                        if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) { Press(i); return; }
            }
            if (gp != null)
            {
                move += (gp.dpad.down.wasPressedThisFrame || gp.leftStick.down.wasPressedThisFrame ? 1 : 0) - (gp.dpad.up.wasPressedThisFrame || gp.leftStick.up.wasPressedThisFrame ? 1 : 0);
                press |= gp.buttonSouth.wasPressedThisFrame;
                back |= gp.buttonEast.wasPressedThisFrame;
                if (_scroll) _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition + gp.rightStick.ReadValue().y * Time.unscaledDeltaTime * 0.8f);
            }
            if (scroll != 0 && _scroll) _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition + scroll * 0.25f);
            if (back) { Back(); return; }
            if (move != 0) { SetCursor(_cursor < 0 ? 0 : Mathf.Clamp(_cursor + move, 0, _nav.Count - 1)); return; }
            if (!press) return;
            if (_page == Page.Result && Time.unscaledTime - _pageAt < ResultHold) return; // the facts page is not skipped by a held-over press
            if (_cursor >= 0) Press(_cursor);
            else if (_primary >= 0) Press(_primary);
            else SetCursor(0);
        }

        void Press(int i)
        {
            if (i < 0 || i >= _nav.Count) return;
            UiSound.Play("click");
            _nav[i].act();
        }

        void SetCursor(int i)
        {
            if (_cursor >= 0 && _cursor < _nav.Count && _nav[_cursor].img) _nav[_cursor].img.color = _nav[_cursor].c;
            _cursor = i;
            if (_nav[i].img) _nav[i].img.color = Color.Lerp(_nav[i].c, Terminal.Amber, 0.45f);
            if (_nav[i].b) Reveal((RectTransform)_nav[i].b.transform);
        }

        /// <summary>Scrolls the page's list so a row the cursor moved to is in view (rows outside the list are left alone).</summary>
        void Reveal(RectTransform item)
        {
            if (!_scroll || !item || !_scroll.content || !_scroll.viewport || !item.IsChildOf(_scroll.content)) return;
            var content = _scroll.content;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            var corners = new Vector3[4];
            item.GetWorldCorners(corners);
            float top = -content.InverseTransformPoint(corners[1]).y, bottom = -content.InverseTransformPoint(corners[0]).y; // from the content's top edge
            float view = _scroll.viewport.rect.height, at = content.anchoredPosition.y;
            if (top - 8 < at) at = top - 8;
            else if (bottom + 8 > at + view) at = bottom + 8 - view;
            at = Mathf.Clamp(at, 0, Mathf.Max(0, content.rect.height - view));
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, at);
        }

        // ---------------------------------------------------------------- speech (low vision)

        AiOn.Settings.HostSettings _host;
        bool _looked;
        string _said;

        void Speak(string text)
        {
            if (string.IsNullOrEmpty(text) || text == _said) return;
            _said = text;
            if (!_looked) { _looked = true; _host = FindFirstObjectByType<AiOn.Settings.HostSettings>(); }
            if (_host) _host.Speak(text);
        }
    }
}
