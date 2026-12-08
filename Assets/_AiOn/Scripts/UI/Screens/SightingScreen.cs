// 「산에서 내려온 사람들」 · 찜찜한 기억 (competition upgrade, 3장): the report card. Left, what 정민 remembers (the phone
// memo when the traces were noted, else a blurry memory), a sketch of the traces (two trails of footprints of two
// sizes, two tags, a bag; nobody), and the card filling up line by line. Right, the step: how to tell it (from home,
// not by going back) -> the card (언제·어디서·몇 명·복장·이동 방향·남은 물건, one line at a time; "모른다" is an
// honest answer) -> where (112 by call or text) -> 돌아보기 (each line ✓/○/!/✕, the accuracy and when the 통제 lifts,
// a [게임 규칙]). The rules live in AiOn.Game.SightingReport; this class only draws and forwards input.
// Keys: 1-9 or ↑/↓ + Enter/Space, click; the pad's d-pad + A. No timer anywhere (no hold, no rhythm). Low vision: the
// page is read aloud (HostSettings.Speak). Reduce motion: nothing moves here.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Story;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    public class SightingScreen : UiScreen
    {
        public const string Name = MountainScene.Screen;

        public static void Register(UnityStoryHost host) => host.Screens[Name] = Open;

        /// <summary>ui.sighting(SightSetup json + { facts: { id: { text, source } }, reduceMotion }) -> SightingReport.Result().</summary>
        public static async Task<JToken> Open(JObject o)
        {
            SightingScreen me = null;
            var r = await Show<SightingScreen>(s => { s._o = o ?? new JObject(); me = s; }, WinW, WinH);
            if (r is JToken t) return t;
            return me != null && me.L != null ? me.L.Result() : new JObject { ["played"] = false };
        }

        JObject _o;
        SightingReport L;
        bool _lowVision, _review, _shownReview;
        RectTransform _stage, _side;
        Text _title, _keys;
        IDisposable _moment;
        SightPhase _shown = (SightPhase)(-1);
        int _shownField = -1;

        static readonly Color ButtonBg = new(1, 1, 1, 0.07f);
        static readonly Color Dark = new(0.04f, 0.08f, 0.08f);
        static readonly Color Paper = new(0.9f, 0.88f, 0.82f, 1f);
        static readonly Color Ground = new(0.24f, 0.25f, 0.24f, 1f);
        static readonly Color Wet = new(0.12f, 0.15f, 0.17f, 1f);

        // Readability pass: a larger window (1800 x 1010); the memory picture and the report card on the left, the page
        // (question, feedback, choices) on the right in a scrolling column about 36 Hangul wide.
        const float WinW = 1800, WinH = 1010, TopY = 136, StageW = 800, StageH = 790, SideX = 40 + StageW + 30;

        /// <summary>A rich-text size tag at the 글자 크기 setting (tags are absolute; the scaler rescales them later).</summary>
        static int Sz(int px) => AiOn.Settings.SettingsMath.Scaled(px, TextScaler.Scale);

        static float Ph(Text t) => Mathf.Ceil(t.preferredHeight) + 2; // the text's wrapped height at its box width

        protected override object EscapeResult() => null; // nothing is sent

        // ---------------------------------------------------------------- build

        protected override void Build()
        {
            L = new SightingReport(SightSetup.FromOptions(_o));
            _lowVision = L.Setup.Profile == "lowvision";
            // the heading block as UiScreen.Title lays it: the title under the kicker's measured height (at 글자 크기 아주
            // 크게 it ends about 128, above the stage at TopY 136)
            var kicker = UiKit.LabelPx("Kicker", Window, SightingReport.Kicker, Readability.Small, UiKit.Dim);
            UiKit.At(kicker.rectTransform, 40, 20, 1200, 30);
            float kh = Mathf.Max(26, Mathf.Ceil(kicker.preferredHeight));
            UiKit.At(kicker.rectTransform, 40, 20, 1200, kh);
            _title = UiKit.LabelPx("Title", Window, "", Readability.Title, UiKit.Ink, style: FontStyle.Bold);
            UiKit.At(_title.rectTransform, 40, 20 + kh, WinW - 80, Mathf.Max(56, TopY - 8 - 20 - kh));
            _stage = UiKit.Box("Stage", Window, new Color(0.06f, 0.07f, 0.08f, 1f)).rectTransform;
            UiKit.At(_stage, 40, TopY, StageW, StageH);
            _stage.gameObject.AddComponent<RectMask2D>();
            // the page column scrolls when feedback, facts and choices outgrow it (글자 크기 아주 크게)
            var sideBox = UiKit.Rect("Side", Window);
            UiKit.At(sideBox, SideX, TopY, WinW - 40 - SideX, StageH);
            _side = UiKit.ScrollList("Page", sideBox, 14);
            _side.parent.GetComponent<Image>().color = new Color(0, 0, 0, 0f);
            _side.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 10, 4, 12);
            _keys = UiKit.LabelPx("Keys", Window, "", Readability.Small, UiKit.Dim);
            UiKit.At(_keys.rectTransform, 40, TopY + StageH + 16, WinW - 80, 44);
            L.Changed += Render;
            Render();
        }

        void OnDisable() { _moment?.Dispose(); _moment = null; }

        // ---------------------------------------------------------------- the pages

        readonly List<(Button b, Action act, Image img, Color c)> _nav = new();
        int _cursor = -1, _primary = -1;

        void Render()
        {
            if (!this) return;
            var p = L.Phase;
            bool deciding = !_review && (p == SightPhase.How || p == SightPhase.Channel);
            if (deciding && _moment == null) _moment = DecisionMoment.Begin("report");
            else if (!deciding && _moment != null) { _moment.Dispose(); _moment = null; }
            int keep = p == _shown && _review == _shownReview && L.FieldIndex == _shownField ? _cursor : -1;
            Clear(_side);
            _nav.Clear(); _cursor = -1; _primary = -1;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            var spoken = new System.Text.StringBuilder();
            if (_review) RenderReview(spoken);
            else switch (p)
            {
                case SightPhase.How: RenderHow(spoken); break;
                case SightPhase.Card: RenderCard(spoken); break;
                case SightPhase.Channel: RenderChannel(spoken); break;
                default: RenderDone(spoken); break;
            }
            DrawStage();
            Readability.SetExact(_keys, "1~9 또는 ↑↓ + Enter · 클릭" + (Gamepad.current != null ? "   게임패드: 십자키 + A" : "") + "   시간 제한 없음");
            var page = _side.parent ? _side.parent.GetComponent<ScrollRect>() : null;
            if (page && keep < 0) page.verticalNormalizedPosition = 1f; // a new page starts at its top
            _shown = p; _shownReview = _review; _shownField = L.FieldIndex;
            if (keep >= 0 && _nav.Count > 0) SetCursor(Mathf.Min(keep, _nav.Count - 1));
            if (_lowVision) Speak(spoken.ToString());
        }

        Text Para(string rich, int size, Color c, FontStyle st = FontStyle.Normal) => UiKit.LabelPx("P", _side, rich, size, c, TextAnchor.UpperLeft, st);

        Button Choice(string label, Action act, bool primary = false, bool done = false, bool compact = false)
        {
            int n = _nav.Count + 1;
            var img = UiKit.Box("Choice", _side, primary ? UiKit.Teal : done ? new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.16f) : ButtonBg, raycast: true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var lay = img.gameObject.AddComponent<VerticalLayoutGroup>();
            lay.padding = compact ? new RectOffset(22, 22, 10, 10) : new RectOffset(22, 22, 15, 15);
            lay.childAlignment = TextAnchor.MiddleLeft;
            lay.childControlWidth = true; lay.childForceExpandWidth = true;
            lay.childControlHeight = true; lay.childForceExpandHeight = false;
            img.gameObject.AddComponent<LayoutElement>().minHeight = compact ? 52 : 62;
            string mark = n <= 9 ? $"<color=#{(primary ? "0a1414" : "8fd9cf")}>{n}</color>  " : "";
            UiKit.LabelPx("Text", img.transform, mark + label, compact ? Readability.Body : Readability.Button, primary ? Dark : done ? UiKit.Teal : UiKit.Ink, TextAnchor.MiddleLeft, primary ? FontStyle.Bold : FontStyle.Normal);
            b.onClick.AddListener(() => { UiSound.Play("click"); act(); });
            if (primary && _primary < 0) _primary = _nav.Count;
            _nav.Add((b, act, img, img.color));
            return b;
        }

        string FactText(string id) => _o["facts"]?[id]?["text"]?.Type == JTokenType.String ? EasyKorean.Of((string)_o["facts"][id]["text"]) : null; // 쉬운 한국어
        string FactSource(string id) => _o["facts"]?[id]?["source"]?.Type == JTokenType.String ? (string)_o["facts"][id]["source"] : null;

        void FeedbackBox(SightFeedback f, System.Text.StringBuilder spoken)
        {
            if (f == null) return;
            var tone = f.Ok ? UiKit.Teal : UiKit.Amber;
            string tag = f.Ok ? "✓ 맞는 판단" : "! 다시 생각해 볼 점";
            var box = UiKit.Box("Feedback", _side, new Color(tone.r, tone.g, tone.b, 0.1f));
            var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(24, 24, 18, 18); v.spacing = 10;
            v.childControlWidth = true; v.childForceExpandWidth = true; v.childControlHeight = true; v.childForceExpandHeight = false;
            UiKit.LabelPx("Tag", box.transform, $"{tag} · <b>{f.Title}</b>", Readability.Body, tone);
            UiKit.LabelPx("Text", box.transform, f.Text, Readability.Button, UiKit.Ink);
            foreach (var id in f.Facts.Take(2))
            {
                var text = FactText(id);
                if (string.IsNullOrEmpty(text)) continue;
                var src = FactSource(id);
                UiKit.LabelPx("Fact", box.transform, $"<color=#8fd9cf>▸</color> {text}" + (src != null ? $"\n<size={Sz(Readability.Meta)}><color=#94a3b8>출처: {src}</color></size>" : ""), Readability.Fact, UiKit.Ink);
            }
            spoken.Append(tag).Append(". ").Append(f.Title).Append(". ").Append(f.Text).Append(' ');
        }

        void RenderHow(System.Text.StringBuilder spoken)
        {
            _title.text = SightingReport.HowTitle;
            Para(SightingReport.HowBody, Readability.Button, UiKit.Ink);
            spoken.Append(_title.text).Append(". ").Append(SightingReport.HowBody).Append(' ');
            FeedbackBox(L.Feedback, spoken);
            int i = 0;
            foreach (var o in SightingReport.HowOptions)
            {
                var id = o.Id;
                bool tried = L.FirstHow == id || (L.Feedback != null && !L.Feedback.Ok && L.FirstHow != null && id == L.FirstHow);
                Choice(o.Text, () => L.ChooseHow(id), done: tried && id == "report");
                spoken.Append(++i).Append("번, ").Append(o.Text).Append(". ");
            }
        }

        void RenderCard(System.Text.StringBuilder spoken)
        {
            _title.text = SightingReport.CardTitle;
            if (L.FieldIndex == 0 && L.Feedback != null) FeedbackBox(L.Feedback, spoken);
            else { Para(SightingReport.CardBody, Readability.Body, UiKit.Dim); spoken.Append(SightingReport.CardBody).Append(' '); }
            var f = L.Current;
            if (f != null)
            {
                Para($"<b>{f.Label}</b>  <size={Sz(Readability.Small)}><color=#94a3b8>{L.FieldIndex + 1}/{L.Fields.Count}</color></size> · {f.Ask}", 26, UiKit.Ink);
                spoken.Append(f.Label).Append(". ").Append(f.Ask).Append(' ');
                var picked = L.Picked(f);
                int i = 0;
                foreach (var o in f.Options)
                {
                    var id = o.Id;
                    Choice(o.Text, () => L.Pick(id), done: picked?.Id == id, compact: true);
                    spoken.Append(++i).Append("번, ").Append(o.Text).Append(". ");
                }
                if (L.FieldIndex > 0) Choice("◀ 앞 칸 고치기", () => L.Back(), compact: true);
                return;
            }
            Para("카드를 다 썼다. 왼쪽 카드를 한 번 읽어 보고 보낸다.", Readability.Button, UiKit.Ink);
            spoken.Append("카드를 다 썼다. ");
            foreach (var fl in L.Fields) spoken.Append(fl.Label).Append(", ").Append(L.Picked(fl)?.Text ?? "빈칸").Append(". ");
            Choice("신고하기 ▶", () => L.Submit(), primary: true);
            Choice("◀ 마지막 칸 고치기", () => L.Back(), compact: true);
        }

        void RenderChannel(System.Text.StringBuilder spoken)
        {
            _title.text = SightingReport.ChannelTitle;
            Para(SightingReport.ChannelBody, Readability.Button, UiKit.Ink);
            spoken.Append(_title.text).Append(". ").Append(SightingReport.ChannelBody).Append(' ');
            FeedbackBox(L.Feedback, spoken);
            int i = 0;
            foreach (var o in SightingReport.ChannelOptions(L.Setup.Profile, L.Setup.Phone))
            {
                var id = o.Id;
                Choice(o.Text, () => L.ChooseChannel(id));
                spoken.Append(++i).Append("번, ").Append(o.Text).Append(". ");
            }
        }

        void RenderDone(System.Text.StringBuilder spoken)
        {
            _title.text = SightingReport.SentTitle(L.Channel);
            spoken.Append(_title.text).Append(". ");
            FeedbackBox(L.Feedback, spoken);
            Choice("돌아보기 ▶", () => { _review = true; Render(); }, primary: true);
        }

        void RenderReview(System.Text.StringBuilder spoken)
        {
            _title.text = "돌아보기 · 찜찜한 기억";
            spoken.Append(_title.text).Append(". ");
            var rows = new List<string>
            {
                L.FirstHow == "report" ? "✓ 다가가거나 찍으러 가지 않고, 집에서 신고했다." : "! 처음엔 흔적을 확인하러 가려 했다. 다가가지 않고 신고하면 된다.",
            };
            foreach (var f in L.Fields)
            {
                var o = L.Picked(f);
                if (o == null) continue;
                rows.Add(o.Kind switch
                {
                    "exact" => $"✓ {f.Label}: 본 그대로 말했다.",
                    "honest" => $"○ {f.Label}: \"모른다\"고 솔직하게 말했다.",
                    "vague" => $"! {f.Label}: 흐릿했다. {o.Why}",
                    _ => $"✕ {f.Label}: \"{o.Text}\" — {o.Why}",
                });
            }
            if (!SightingReport.ReachesPolice(L.FirstChannel)) rows.Add(L.FirstChannel == "wait" ? "! 처음엔 신고를 미루려 했다." : "! 처음엔 112가 아닌 곳을 골랐다.");
            foreach (var r in rows)
            {
                var c = r.StartsWith("✓") || r.StartsWith("○") ? UiKit.Teal : r.StartsWith("✕") ? UiKit.Red : UiKit.Amber;
                Para(r, Readability.Body, c);
                spoken.Append(r).Append(' ');
            }
            var score = $"신고 정확도 {L.Score}/{L.Full}" + (L.Guesses > 0 ? $" · 짐작 {L.Guesses}칸" : "");
            UiKit.Height(UiKit.Rect("Gap", _side), 4);
            Para($"<b>{score}</b> — {MountainLogic.LiftLine(L.Lift, L.Guesses)}", Readability.Button, UiKit.Ink);
            Para(SightingReport.RuleLine, Readability.Small, UiKit.Dim);
            spoken.Append(score).Append(". ").Append(MountainLogic.LiftLine(L.Lift, L.Guesses)).Append(' ');
            var why = FactText("report_5w");
            if (why != null) Para($"<color=#8fd9cf>▸</color> {why}\n<size={Sz(Readability.Meta)}><color=#94a3b8>출처: {FactSource("report_5w")}</color></size>", Readability.Fact, UiKit.Ink);
            Choice("계속 ▶", () => Finish(L.Result()), primary: true);
        }

        // ---------------------------------------------------------------- the drawing

        void DrawStage()
        {
            Clear(_stage);
            const float W = StageW;
            // the memory: the memo, or a blurry one (its box as tall as its words)
            var memo = UiKit.Box("Memo", _stage, new Color(0.1f, 0.12f, 0.15f)).rectTransform;
            string memoText = L.Setup.Noted
                ? $"<color=#8fd9cf>메모 · 어제 {GameRules.Hhmm(L.Setup.SeenMinute)}</color>\n{MountainScene.TracesMemo}"
                : "<color=#94a3b8>기억 · 어제 아침 급수소 가던 길 (적어 두지 않음)</color>\n뒷산 입구 어디쯤… 젖은 발자국 두 줄, 운동화 택, 가방 하나. 어느 쪽으로 났더라? 몇 시였더라?";
            var mt = UiKit.LabelPx("MemoText", memo, memoText, Readability.Body, UiKit.Ink);
            UiKit.At(mt.rectTransform, 20, 14, W - 88, 100);
            float mh = Ph(mt);
            mt.rectTransform.sizeDelta = new Vector2(W - 88, mh);
            UiKit.At(memo, 24, 16, W - 48, mh + 28);
            // the report card keeps the stage's foot; the picture takes what is left between (never under 120 px)
            float tracesY = 16 + mh + 28 + 12;
            var card = DrawCard(24, W - 48);
            float cardH = card.sizeDelta.y;
            float tracesH = Mathf.Clamp(StageH - 16 - cardH - 12 - tracesY, 120, 220);
            UiKit.At(card, 24, tracesY + tracesH + 12, W - 48, cardH);
            DrawTraces(24, tracesY, W - 48, tracesH);
        }

        /// <summary>A label on a dark plate over the picture (plate alpha 0.9), sized to its words.</summary>
        static void Plate(string name, RectTransform parent, string text, float x, float y, bool right, float boxW)
        {
            var plate = UiKit.Box(name + "Plate", parent, new Color(0.02f, 0.03f, 0.04f, Readability.PlateAlpha)).rectTransform;
            var t = UiKit.LabelPx(name, parent, text, Readability.Meta, UiKit.Ink, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            float w = Mathf.Ceil(t.preferredWidth) + 24, h = Mathf.Ceil(t.fontSize * Readability.LineHeightEm) + 10;
            float px = right ? boxW - 8 - w : x;
            UiKit.At(plate, px, y, w, h);
            UiKit.At(t.rectTransform, px, y, w, h);
        }

        /// <summary>The remembered path mouth as a lit set (UI/Studio/SightStudio); made once, null if it cannot be.</summary>
        AiOn.UI.Studio.SightStudio _studio;
        bool _studioTried, _revealOnce;

        /// <summary>The path's mouth seen from above: the pavement, two trails of wet prints (one larger), two tags, the bag. Nobody.</summary>
        void DrawTraces(float x, float y, float w, float h)
        {
            if (_studio == null && !_studioTried)
            {
                _studioTried = true;
                bool reduce = _o["reduceMotion"]?.Type == JTokenType.Boolean && (bool)_o["reduceMotion"];
                _studio = AiOn.UI.Studio.SightStudio.Create(this, AiOn.UI.Studio.MiniStudio.PixelsFor(Root.GetComponent<Canvas>(), new Vector2(w, h)), reduce);
                _revealOnce = true; // the first picture fades up; later redraws of the page show it at once
            }
            if (_studio)
            {
                // the remembered path mouth, lit (UI/Studio/SightStudio), its two labels on plates
                var view = UiKit.Box("Ground", _stage, Ground).rectTransform;
                UiKit.At(view, x, y, w, h);
                view.gameObject.AddComponent<RectMask2D>();
                var pic = _studio.Studio.Show(view);
                if (_revealOnce) { _revealOnce = false; AiOn.UI.Studio.Polish.StudioReveal.On(pic, _o["reduceMotion"]?.Type == JTokenType.Boolean && (bool)_o["reduceMotion"], 0.8f, 0.15f); }
                Plate("HillLabel", view, "뒷산 산책로", 8, 8, false, w);
                Plate("RoadLabel", view, "큰길·버스정류장 →", 0, 8, true, w);
                return;
            }
            var g = UiKit.Box("Ground", _stage, Ground).rectTransform;
            UiKit.At(g, x, y, w, h);
            UiKit.At(UiKit.Box("Hill", g, new Color(0.16f, 0.22f, 0.16f)).rectTransform, 0, 0, 170, h);
            Plate("HillLabel", g, "뒷산 산책로", 8, 8, false, w);
            Plate("RoadLabel", g, "큰길·버스정류장 →", 0, 8, true, w);
            // two trails from the hill toward the road, the second with larger prints
            for (int t = 0; t < 2; t++)
            {
                float size = t == 0 ? 14 : 19, row = t == 0 ? 82 : 128;
                for (int i = 0; i < 9; i++)
                {
                    var p = UiKit.Box("Print", g, new Color(Wet.r, Wet.g, Wet.b, 0.95f - i * 0.08f));
                    p.sprite = HudDraw.DiscSprite;
                    UiKit.At(p.rectTransform, 150 + i * 56, row + (i % 2 == 0 ? -7 : 7), size, size * 1.5f);
                }
            }
            // two torn tags and the bag by the path (never opened)
            for (int i = 0; i < 2; i++)
            {
                var tag = UiKit.Box("Tag", g, Paper).rectTransform;
                UiKit.At(tag, 200 + i * 26, 170, 16, 24);
                tag.localRotation = Quaternion.Euler(0, 0, i == 0 ? 18 : -24);
            }
            UiKit.At(UiKit.Box("Bag", g, new Color(0.05f, 0.05f, 0.06f)).rectTransform, 60, 150, 62, 44);
            UiKit.At(UiKit.Box("Strap", g, new Color(0.18f, 0.18f, 0.2f)).rectTransform, 74, 140, 34, 10);
        }

        /// <summary>The report card: one line per field, filled as answered; in the review each with its mark.</summary>
        RectTransform DrawCard(float x, float w)
        {
            var card = UiKit.Box("Card", _stage, new Color(0.11f, 0.14f, 0.15f)).rectTransform;
            UiKit.At(card, x, 0, w, 100);
            var ct = UiKit.LabelPx("CardTitle", card, "신고 카드" + (L.Phase == SightPhase.Done ? SightingReport.SentTag(L.Channel) : ""), Readability.Body, UiKit.Teal, style: FontStyle.Bold);
            UiKit.At(ct.rectTransform, 20, 14, w - 40, 30);
            float th = Ph(ct);
            ct.rectTransform.sizeDelta = new Vector2(w - 40, th);
            const float fieldW = 156; // the field's name (어디서, 언제, ...), 5 syllables at 글자 크기 아주 크게
            float rowY = 14 + th + 10;
            for (int i = 0; i < L.Fields.Count; i++)
            {
                var f = L.Fields[i];
                var o = L.Picked(f);
                bool here = !_review && L.Phase == SightPhase.Card && i == L.FieldIndex;
                var line = UiKit.Box("Line", card, here ? new Color(UiKit.Amber.r, UiKit.Amber.g, UiKit.Amber.b, 0.14f) : new Color(1, 1, 1, 0.03f)).rectTransform;
                string mark = "";
                if (_review && o != null) mark = o.Kind == "exact" ? "<color=#3cc6b5>✓</color> " : o.Kind == "honest" ? "<color=#3cc6b5>○</color> " : o.Kind == "vague" ? "<color=#f2b33d>!</color> " : "<color=#e5484d>✕</color> ";
                var fl = UiKit.LabelPx("Field", line, $"{mark}<b>{f.Label}</b>", Readability.Small, here ? UiKit.Amber : UiKit.Dim, TextAnchor.MiddleLeft);
                var an = UiKit.LabelPx("Answer", line, o?.Text ?? (here ? "← 고르는 중" : "—"), 21, o != null ? UiKit.Ink : UiKit.Dim, TextAnchor.MiddleLeft);
                UiKit.At(fl.rectTransform, 14, 4, fieldW, 44);
                UiKit.At(an.rectTransform, 14 + fieldW + 8, 4, w - 24 - 14 - fieldW - 8 - 14, 44);
                float lh = Mathf.Max(52, Mathf.Max(Ph(fl), Ph(an)) + 14);
                UiKit.At(fl.rectTransform, 14, 4, fieldW, lh - 8);
                UiKit.At(an.rectTransform, 14 + fieldW + 8, 4, w - 24 - 14 - fieldW - 8 - 14, lh - 8);
                UiKit.At(line, 12, rowY, w - 24, lh);
                rowY += lh + 4;
            }
            card.sizeDelta = new Vector2(w, rowY + 10);
            return card;
        }

        // ---------------------------------------------------------------- input

        protected override void Update()
        {
            base.Update();
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            if (L == null || Time.unscaledTime - OpenedAt < 0.25f || _nav.Count == 0) return;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int move = 0; bool press = false;
            if (kb != null)
            {
                move += (kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
                press |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                for (int i = 0; i < 9 && i < _nav.Count; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) { Press(i); return; }
            }
            if (gp != null)
            {
                move += (gp.dpad.down.wasPressedThisFrame || gp.leftStick.down.wasPressedThisFrame ? 1 : 0) - (gp.dpad.up.wasPressedThisFrame || gp.leftStick.up.wasPressedThisFrame ? 1 : 0);
                press |= gp.buttonSouth.wasPressedThisFrame;
            }
            if (move != 0) { SetCursor(_cursor < 0 ? 0 : Mathf.Clamp(_cursor + move, 0, _nav.Count - 1)); return; }
            if (!press) return;
            if (_cursor >= 0) Press(_cursor);
            else if (_primary >= 0) Press(_primary); // Enter with nothing highlighted: the page's main (teal) button
            else SetCursor(0);                        // a choice page has none: the first Enter only shows where it is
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
            if (_nav[i].img) _nav[i].img.color = Color.Lerp(_nav[i].c, UiKit.Amber, 0.5f);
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
