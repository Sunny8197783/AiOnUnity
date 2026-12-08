// "불나면 살펴서 대피" (competition upgrade, 3장): left a drawing of what 정민 is looking at (the front door from inside
// with its handle and the gap, the balcony partition, or the phone with the 119 call), right the step, the buttons, the
// feedback with its reason and the sourced facts. Pages follow LookFirstLogic.Phase: 살피기 -> 어디? -> 어떻게? ->
// (문틈 막기 | 경량칸막이) -> 119 신고 -> 돌아보기. The judgement pages are DecisionMoments (the world slows behind them).
// Keys: 1-9 or ↑/↓ + Enter/Space; the pad's d-pad + A. Enter / A acts on the highlighted item, or on the page's main
// (teal) button; a judgement page has none, so the first Enter there only highlights item 1. The highlight stays put
// while the same page redraws. The partition can be pressed (5 times) or held (Space, pad A, or the mouse on the
// button), and with "길게 누르기 대신 켜 두기" one press keeps going (on by default in the mobility, wheelchair and
// guardian modes); while it goes only its gauge is redrawn, not the page.
// The rules live in AiOn.Game.LookFirstLogic; this class only draws and forwards input. Returns LookFirstLogic.Result().
// Competition polish (minigames-a): the picture fades up as the screen opens; the camera goes to what was just checked
// (the handle, the slit, the door's face) and stands back for the decisions; each kick at the partition is heard and
// jolts the view, and the break-through lands with a heavier crunch and a moment's dip of the picture.
using System;
using System.Collections.Generic;
using System.Linq;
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
    public class LookFirstScreen : UiScreen
    {
        public const string Name = LookFirstScene.Screen;

        public static void Register(UnityStoryHost host) => host.Screens[Name] = Open;

        /// <summary>ui.lookfirst(LookSetup json + { facts: { id: { text, source } }, reduceMotion }) -> LookFirstLogic.Result().</summary>
        public static async Task<JToken> Open(JObject o)
        {
            LookFirstScreen me = null;
            var r = await Show<LookFirstScreen>(s => { s._o = o ?? new JObject(); me = s; });
            if (r is JToken t) return t;
            return me != null && me.L != null ? me.L.Result() : new JObject();
        }

        JObject _o;
        LookFirstLogic L;
        bool _reduce, _toggleHold, _autoPush, _lowVision;
        RectTransform _stage, _side, _list;
        ScrollRect _sideScroll;
        Text _title, _kicker, _keys;
        IDisposable _moment;
        LookPhase _shown = (LookPhase)(-1);
        bool _review, _shownReview; // after Done: the 돌아보기 page

        static readonly Color ButtonBg = new(1, 1, 1, 0.07f);
        static readonly Color Dark = new(0.04f, 0.08f, 0.08f);
        static readonly Color Wall = new(0.16f, 0.17f, 0.18f, 1f);
        static readonly Color DoorC = new(0.36f, 0.27f, 0.2f, 1f);
        static readonly Color Smoke = new(0.6f, 0.6f, 0.62f, 1f);
        static readonly Color Fire = new(1f, 0.55f, 0.18f, 1f);
        static readonly Color Box = new(0.62f, 0.46f, 0.28f, 1f);

        protected override object EscapeResult() => null; // a judgement is made; nothing to skip

        // ---------------------------------------------------------------- build

        protected override void Build()
        {
            var setup = LookSetup.FromOptions(_o);
            L = new LookFirstLogic(setup);
            _reduce = _o["reduceMotion"]?.Type == JTokenType.Boolean && (bool)_o["reduceMotion"];
            _lowVision = setup.Profile == "lowvision";
            _toggleHold = setup.Profile == "mobility" || setup.Profile == "wheelchair" || setup.Profile == "guardian";
            // the heading block (Readability): a muted eyebrow, the page title, then the picture and the reading column,
            // with room under the title for 글자 크기 150%
            _kicker = UiKit.LabelPx("Kicker", Window, LookFirstLogic.Kicker, Readability.Small, UiKit.Dim);
            UiKit.At(_kicker.rectTransform, 40, 22, 1200, 36);
            _title = UiKit.LabelPx("Title", Window, "", Readability.Title, UiKit.Ink, style: FontStyle.Bold);
            UiKit.At(_title.rectTransform, 40, 56, 1640, 72);
            _stage = UiKit.Box("Stage", Window, new Color(0.06f, 0.07f, 0.08f, 1f)).rectTransform;
            UiKit.At(_stage, 40, 132, 760, 740);
            _stage.gameObject.AddComponent<RectMask2D>();
            // the lit sets (UI/Studio/LookStudio) under the captions; the flat drawing only if the studio cannot be made
            _studio = AiOn.UI.Studio.LookStudio.Create(this, AiOn.UI.Studio.MiniStudio.PixelsFor(Root.GetComponent<Canvas>(), new Vector2(760, 740)), _reduce);
            if (_studio)
            {
                _view = _studio.Studio.Show(_stage);
                _reveal = StudioReveal.On(_view, _reduce);
                _kickSrc = gameObject.AddComponent<AudioSource>();
                _kickSrc.playOnAwake = false; _kickSrc.spatialBlend = 0; _kickSrc.ignoreListenerPause = true;
                _kickSrc.volume = 0.6f * AiOn.Settings.AudioBus.Ui;
                _art = UiKit.Rect("Art", _stage);
                UiKit.Fill(_art);
            }
            // the side column scrolls: with every clue seen (notes and facts) or at a large 글자 크기 it can be taller than
            // its 740 px, and the last button must never sit under the key line or past the window's edge
            var sideView = UiKit.Rect("SideView", Window);
            UiKit.At(sideView, 840, 132, 840, 740); // 800 px of text: about 32 Hangul a line at 24-25 px
            _side = UiKit.ScrollList("Side", sideView, 14);
            _sideScroll = _side.parent.GetComponent<ScrollRect>();
            var sideBg = _side.parent.GetComponent<Image>();
            if (sideBg) sideBg.color = new Color(0, 0, 0, 0);
            _side.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            _keys = UiKit.LabelPx("Keys", Window, "", Readability.Meta, UiKit.Dim, TextAnchor.MiddleLeft);
            UiKit.At(_keys.rectTransform, 40, 882, 1640, 48);
            L.Changed += Render;
            Render();
        }

        void OnDisable() { _moment?.Dispose(); _moment = null; }

        AiOn.UI.Studio.LookStudio _studio;
        RawImage _view;
        StudioReveal _reveal;
        AudioSource _kickSrc;
        int _kicksHeard;
        bool _broke;
        RectTransform _art;
        /// <summary>Where the captions and the phone go: over the studio picture, or the flat stage.</summary>
        RectTransform Art => _art ? _art : _stage;

        // ---------------------------------------------------------------- the pages

        readonly List<(Button b, Action act, Image img, Color c)> _nav = new();
        int _cursor = -1, _primary = -1;

        void Render()
        {
            if (!this) return;
            var p = L.Phase;
            bool deciding = !_review && (p == LookPhase.Where || p == LookPhase.Act);
            if (deciding && _moment == null) _moment = DecisionMoment.Begin("fire");
            else if (!deciding && _moment != null) { _moment.Dispose(); _moment = null; }
            bool samePage = p == _shown && _review == _shownReview;
            int keep = samePage ? _cursor : -1; // the same page redrawn keeps its highlight
            Clear(_side);
            if (!samePage && _sideScroll) { _sideScroll.StopMovement(); _side.anchoredPosition = new Vector2(_side.anchoredPosition.x, 0); } // a new page starts at its top
            _nav.Clear(); _cursor = -1; _primary = -1;
            _pushLabel = null; _pointerHeld = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            var spoken = new System.Text.StringBuilder();
            if (_review) RenderReview(spoken);
            else switch (p)
            {
                case LookPhase.Look: RenderLook(spoken); break;
                case LookPhase.Where: RenderWhere(spoken); break;
                case LookPhase.Act: RenderAct(spoken); break;
                case LookPhase.Seal: RenderSeal(spoken); break;
                case LookPhase.Partition: RenderPartition(spoken); break;
                case LookPhase.Report: RenderReport(spoken); break;
                default: RenderDone(spoken); break;
            }
            DrawStage();
            _keys.text = "1~9 또는 ↑↓ + Enter · 클릭" + (Gamepad.current != null ? "   게임패드: 십자키 + A" : "") + (p == LookPhase.Partition ? "   칸막이: Space를 누르거나 길게" : "");
            _shown = p; _shownReview = _review;
            if (keep >= 0 && _nav.Count > 0) SetCursor(Mathf.Min(keep, _nav.Count - 1));
            if (_lowVision) Speak(spoken.ToString());
        }

        Text Para(string rich, int size, Color c, FontStyle st = FontStyle.Normal)
        {
            // exact spec sizes (Readability.Read / Body / Small), wrapped lines spaced 1.15
            var t = UiKit.LabelPx("P", _side, rich, size, c, TextAnchor.UpperLeft, st);
            return t;
        }

        Button Choice(string label, Action act, bool primary = false, bool done = false, bool compact = false)
        {
            int n = _nav.Count + 1;
            var img = UiKit.Box("Choice", _side, primary ? UiKit.Teal : done ? new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.16f) : ButtonBg, raycast: true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var lay = img.gameObject.AddComponent<VerticalLayoutGroup>();
            lay.padding = compact ? new RectOffset(22, 22, 10, 10) : new RectOffset(22, 22, 14, 14);
            lay.childAlignment = TextAnchor.MiddleLeft;
            lay.childControlWidth = true; lay.childForceExpandWidth = true;
            lay.childControlHeight = true; lay.childForceExpandHeight = false;
            img.gameObject.AddComponent<LayoutElement>().minHeight = compact ? 54 : 64;
            string mark = n <= 9 ? $"<color=#{(primary ? "0a1414" : "8fd9cf")}>{n}</color>  " : "";
            UiKit.LabelPx("Text", img.transform, mark + label, compact ? Readability.Body : Readability.Button, primary ? Dark : done ? UiKit.Teal : UiKit.Ink, TextAnchor.MiddleLeft, primary ? FontStyle.Bold : FontStyle.Normal);
            b.onClick.AddListener(() => { UiSound.Play("click"); act(); });
            if (primary && _primary < 0) _primary = _nav.Count;
            _nav.Add((b, act, img, img.color));
            return b;
        }

        void FeedbackBox(LookFeedback f, System.Text.StringBuilder spoken)
        {
            if (f == null) return;
            var tone = f.Verdict switch
            {
                LookVerdict.Good => UiKit.Teal, LookVerdict.Caution => UiKit.Amber, LookVerdict.Wrong => UiKit.Red, LookVerdict.Corrected => UiKit.Amber, _ => UiKit.Ink,
            };
            string tag = f.Tag ?? f.Verdict switch
            {
                LookVerdict.Good => "✓ 맞는 판단", LookVerdict.Caution => "! 다시 생각해 볼 점", LookVerdict.Wrong => "✕ 지침과 다름", LookVerdict.Corrected => "! 이웃이 말린다",
                LookVerdict.Step => "진행", _ => "살핀 것",
            };
            var box = UiKit.Box("Feedback", _side, new Color(tone.r, tone.g, tone.b, 0.1f));
            var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
            // the verdict (tag and title) as the box's heading, what happened at reading size, then each fact with its source
            v.padding = new RectOffset(24, 24, 18, 20); v.spacing = 10;
            v.childControlWidth = true; v.childForceExpandWidth = true; v.childControlHeight = true; v.childForceExpandHeight = false;
            UiKit.LabelPx("Tag", box.transform, $"{tag} · <b>{f.Title}</b>", Readability.Body, tone);
            UiKit.LabelPx("Text", box.transform, f.Text, Readability.Read - 1, UiKit.Ink);
            foreach (var id in f.Facts.Take(2))
            {
                var text = FactText(id);
                if (string.IsNullOrEmpty(text)) continue;
                var src = FactSource(id);
                UiKit.LabelPx("Fact", box.transform, $"<color=#8fd9cf>▸</color> {text}" + (src != null ? $"\n<size={Px(Readability.Meta)}><color=#b8c4d0>출처: {src}</color></size>" : ""), Readability.Fact, UiKit.Ink);
            }
            spoken.Append(tag).Append(". ").Append(f.Title).Append(". ").Append(f.Text).Append(' ');
        }

        /// <summary>A rich &lt;size&gt; for an exact spec size at the current 글자 크기 (LabelPx keeps it as written).</summary>
        static int Px(int size) => AiOn.Settings.SettingsMath.Scaled(size, TextScaler.Scale);

        string FactText(string id) => _o["facts"]?[id]?["text"]?.Type == JTokenType.String ? EasyKorean.Of((string)_o["facts"][id]["text"]) : null; // 쉬운 한국어
        string FactSource(string id) => _o["facts"]?[id]?["source"]?.Type == JTokenType.String ? (string)_o["facts"][id]["source"] : null;

        void RenderLook(System.Text.StringBuilder spoken)
        {
            _title.text = LookFirstLogic.LookTitle;
            Para(LookFirstLogic.LookBody, Readability.Read - 1, UiKit.Ink);
            spoken.Append(_title.text).Append(". ").Append(LookFirstLogic.LookBody).Append(' ');
            if (L.Feedback != null && L.Feedback.Verdict == LookVerdict.Info) spoken.Append(L.Feedback.Text).Append(' ');
            if (L.Grew) Para("<b>그사이 불이 상자 더미로 번졌다.</b> 살피는 것도 짧게.", Readability.Body, UiKit.Amber);
            int i = 0;
            foreach (var c in L.AllClues)
            {
                bool seen = L.Notes.TryGetValue(c.Id, out var note);
                var id = c.Id;
                string label = seen
                    ? $"{c.Icon}  <b>{c.Short}</b>  <size={Px(Readability.Body)}><color=#e8eded>{note}</color></size>"
                    : $"{c.Icon}  {c.Label}  <size={Px(Readability.Small)}><color=#b8c4d0>약 {c.Seconds:0}초</color></size>";
                if (seen && c.Fact != null && FactText(c.Fact) != null)
                    label += $"\n<size={Px(Readability.Small)}><color=#8fd9cf>▸ {FactText(c.Fact)}</color> <color=#b8c4d0>— {FactSource(c.Fact)}</color></size>";
                Choice(label, () => L.Examine(id), done: seen);
                spoken.Append(++i).Append("번, ").Append(c.Label).Append(seen ? ", 살펴봄. " : ". ");
            }
            Choice(L.Examined.Count == 0 ? "살피지 않고 바로 판단한다" : "다 살폈다 · 판단한다 ▶", L.ToWhere, primary: L.Examined.Count > 0);
            spoken.Append(++i).Append("번, 판단한다.");
        }

        void RenderWhere(System.Text.StringBuilder spoken)
        {
            _title.text = LookFirstLogic.WhereTitle;
            spoken.Append(_title.text).Append(". ");
            if (L.Notes.Count == 0) { Para("아무것도 살피지 않았다.", Readability.Body, UiKit.Dim); spoken.Append("아무것도 살피지 않았다. "); }
            foreach (var id in L.Examined)
            {
                var c = L.Clue(id);
                var line = $"<b>{c?.Short}</b>  {L.Notes[id]}";
                Para(line, Readability.Body, UiKit.Dim);
                spoken.Append(c?.Short).Append(", ").Append(L.Notes[id]).Append(' ');
            }
            int i = 0;
            foreach (var (id, label) in LookFirstLogic.WhereChoices)
            {
                var a = id;
                Choice(label, () => L.JudgeWhere(a));
                spoken.Append(++i).Append("번, ").Append(label).Append(". ");
            }
        }

        void RenderAct(System.Text.StringBuilder spoken)
        {
            _title.text = LookFirstLogic.ActTitle;
            spoken.Append(_title.text).Append(". ");
            FeedbackBox(L.Feedback, spoken);
            int i = 0;
            foreach (var id in LookFirstLogic.ActIds)
            {
                var a = id;
                var label = LookFirstLogic.ActLabel(id, L.Setup.Profile);
                if (id == "partition" && !L.Setup.PartitionCleared) label += $"  <size={Px(Readability.Small)}><color=#f2b33d>(앞에 상자가 쌓여 있다)</color></size>";
                Choice(label, () => L.Choose(a));
                spoken.Append(++i).Append("번, ").Append(LookFirstLogic.ActLabel(id, L.Setup.Profile)).Append(". ");
            }
        }

        void RenderSeal(System.Text.StringBuilder spoken)
        {
            _title.text = LookFirstLogic.SealTitle;
            spoken.Append(_title.text).Append(". ");
            FeedbackBox(L.Feedback, spoken);
            int i = 0;
            foreach (var (id, label) in LookFirstLogic.SealSteps)
            {
                var a = id;
                bool done = L.Sealed.Contains(id);
                Choice(label + (done ? $"  <size={Px(Readability.Small)}>· 했다</size>" : ""), () => L.DoSeal(a), done: done);
                spoken.Append(++i).Append("번, ").Append(label).Append(done ? ", 했음. " : ". ");
            }
        }

        void RenderPartition(System.Text.StringBuilder spoken)
        {
            _title.text = LookFirstLogic.PartitionTitle;
            spoken.Append(_title.text).Append(". ");
            FeedbackBox(L.Feedback, spoken);
            if (L.BoxesLeft > 0)
            {
                Choice($"상자 옮기기 ({LookFirstLogic.Boxes - L.BoxesLeft + 1}/{LookFirstLogic.Boxes})", () => L.MoveBox(), primary: true);
                spoken.Append("1번, 상자 옮기기.");
                return;
            }
            _pushLabel = Para(PushText(), Readability.Heading - 2, UiKit.Ink, FontStyle.Bold);
            var kick = LookFirstLogic.KickLabel(L.Setup.Profile);
            var push = Choice(_autoPush ? "부수는 중… (다시 누르면 멈춤)" : kick + (_toggleHold ? " (누르면 계속)" : " (누르기 · 길게 누르기)"), PushPressed, primary: true);
            HoldOn(push.gameObject);
            Choice((_toggleHold ? "■ " : "□ ") + "길게 누르기 대신 켜 두기", () => { _toggleHold = !_toggleHold; _autoPush = false; Render(); });
            spoken.Append("1번, ").Append(kick).Append(". 2번, 길게 누르기 대신 켜 두기.");
        }

        Text _pushLabel;
        bool _pointerHeld;
        float _heldPushAt = -1;

        string PushText() => $"칸막이 부수기 · {Mathf.RoundToInt((float)L.Push * 100)}%";

        /// <summary>Pointer down / up on the push button: the mouse (or a touch) can hold it like Space.</summary>
        void HoldOn(GameObject go)
        {
            var et = go.AddComponent<EventTrigger>();
            void On(EventTriggerType type, bool down)
            {
                var e = new EventTrigger.Entry { eventID = type };
                e.callback.AddListener(_ => _pointerHeld = down);
                et.triggers.Add(e);
            }
            On(EventTriggerType.PointerDown, true);
            On(EventTriggerType.PointerUp, false);
            On(EventTriggerType.PointerExit, false);
        }

        void PushPressed()
        {
            if (_toggleHold) { _autoPush = !_autoPush; Render(); return; }
            if (_heldPushAt >= 0 && Time.unscaledTime - _heldPushAt < 0.15f) return; // the release of a held press is not one more kick
            L.PushPartition();
        }

        /// <summary>While holding (or the toggle runs): only the gauge, the wall's shade and its cracks change.</summary>
        void UpdatePushGauge()
        {
            if (_pushLabel) _pushLabel.text = PushText();
            if (_wallImg) _wallImg.color = WallShade();
            if (_studio) _studio.Push(L.Push);
            KickFeel();
            int n = Mathf.RoundToInt((float)L.Push * _cracks.Count);
            for (int i = 0; i < _cracks.Count; i++) if (_cracks[i]) _cracks[i].SetActive(i < n);
        }

        /// <summary>
        /// The kicks felt: each fifth of the way through (a press is one kick; a hold kicks on as it goes) a thud and a
        /// jolt of the view; at the break-through a heavier crunch and the picture dips for a moment.
        /// </summary>
        void KickFeel()
        {
            int kicks = Mathf.FloorToInt((float)L.Push * 5f + 1e-4f);
            bool deaf = L.Setup.Profile == "deaf";
            if (kicks > _kicksHeard)
            {
                _kicksHeard = kicks;
                bool breaks = L.Push >= AiOn.UI.Studio.LookStudio.HoleAt && !_broke;
                if (breaks) _broke = true;
                if (_kickSrc && !deaf) { _kickSrc.pitch = UnityEngine.Random.Range(0.93f, 1.05f); _kickSrc.PlayOneShot(PolishAudio.Kick(breaks)); }
                if (_studio) _studio.Kick(breaks);
                if (breaks && _reveal && !_reduce) _reveal.Beat(0.35f, 0.45f);
            }
        }

        void RenderReport(System.Text.StringBuilder spoken)
        {
            _title.text = LookFirstLogic.ReportTitle;
            if (L.Feedback != null && L.Setup.Mode != "report" && L.Picked.Count == 0)
                Para((L.Feedback.Verdict == LookVerdict.Good ? "<color=#3cc6b5>✓</color>" : "<color=#f2b33d>!</color>") + $" {L.Feedback.Title} — 이제 119에 알린다.", Readability.Body, UiKit.Dim);
            Para(LookFirstLogic.ReportBody, Readability.Read - 1, UiKit.Ink);
            spoken.Append(_title.text).Append(". ").Append(LookFirstLogic.ReportBody).Append(' ');
            int i = 0;
            foreach (var c in L.Cards)
            {
                var id = c.Id;
                int at = L.Picked.IndexOf(id);
                Choice((at >= 0 ? $"<b>[{at + 1}]</b> " : "") + c.Text, () => L.Toggle(id), done: at >= 0, compact: true);
                spoken.Append(++i).Append("번, ").Append(c.Text).Append(at >= 0 ? " (골랐음) " : " ");
            }
            if (L.Picked.Count > 0) Choice($"말하기 ▶ ({L.Picked.Count}/{LookFirstLogic.MaxCards}) · Enter", () => L.Submit(), primary: true);
        }

        void RenderDone(System.Text.StringBuilder spoken)
        {
            _title.text = L.Act == "leave" ? "현관을 나선다" : L.Report.Played ? "신고를 마쳤다" : "판단을 마쳤다";
            spoken.Append(_title.text).Append(". ");
            FeedbackBox(L.Feedback, spoken);
            if (L.Setup.Mode == "report") { Choice("계속 ▶", () => Finish(L.Result()), primary: true); return; }
            Choice("돌아보기 ▶", () => { _review = true; Render(); }, primary: true);
        }

        void RenderReview(System.Text.StringBuilder spoken)
        {
            _title.text = "돌아보기 · 불나면 살펴서 대피";
            spoken.Append(_title.text).Append(". ");
            var rows = new List<string>();
            rows.Add(L.Examined.Count >= 2 ? $"✓ 문을 열기 전에 {L.Examined.Count}가지를 살폈다 (약 {L.LookSeconds:0}초)." : L.Examined.Count == 1 ? "! 단서 하나만 보고 판단했다." : "✕ 살피지 않고 판단했다.");
            if (L.Grew) rows.Add("! 살피는 사이 불이 커졌다. 살피되 짧게.");
            rows.Add(!L.WhereRight ? "✕ 불이 난 곳을 잘못 짚었다. 실제는 현관 밖 복도였다."
                : L.Located >= 2 ? "✓ 불이 난 곳: 현관 밖 복도 (304호 앞)." : L.Located == 1 ? "! 불이 난 곳은 맞혔지만, 단서 하나로 짐작했다." : "! 불이 난 곳은 맞혔지만, 단서 없이 짐작했다.");
            if (L.Elevator > 0) rows.Add("! 엘리베이터로 가려다 이웃이 말렸다. 불이 나면 계단으로.");
            rows.Add((L.ActVerdict == LookVerdict.Good ? "✓ " : "! ") + "고른 방법: " + LookFirstLogic.ActLabel(L.Act ?? "", L.Setup.Profile)
                + (L.ActVerdict != LookVerdict.Good ? " — " + Judged() : ""));
            if (L.Act == "partition") rows.Add(L.Setup.PartitionCleared ? "✓ 1장에서 칸막이 앞 상자를 치워 두어 바로 넘어갔다." : "! 칸막이 앞 상자를 먼저 옮겨야 했다.");
            if (L.Report.Played) rows.Add((L.Report.Score >= LookReport.Full ? "✓ " : "! ") + $"119 신고: 필요한 말 {L.Report.Score}/{LookReport.Full}.");
            foreach (var r in rows)
            {
                var c = r.StartsWith("✓") ? UiKit.Teal : r.StartsWith("✕") ? UiKit.Red : UiKit.Amber;
                Para(r, Readability.Read - 1, c);
                spoken.Append(r).Append(' ');
            }
            var why = FactText("fire_look");
            if (why != null) Para($"<color=#8fd9cf>▸</color> {why}\n<size={Px(Readability.Meta)}><color=#b8c4d0>출처: {FactSource("fire_look")}</color></size>", Readability.Body, UiKit.Ink);
            Para("건물마다 피난시설이 다릅니다. 우리 집 베란다에 경량칸막이·대피공간·하향식 피난구가 있는지, 그 앞이 비어 있는지 확인해 보세요.", Readability.Body, UiKit.Dim);
            Choice(L.Act == "leave" ? "복도로 나간다 ▶" : "계속 ▶", () => Finish(L.Result()), primary: true);
        }

        /// <summary>The choice's own verdict title (judged on the fire as it was when choosing).</summary>
        string Judged() => LookFirstLogic.Judge(L.Now, L.Act, L.Setup.PartitionCleared).Title;

        // ---------------------------------------------------------------- the drawing

        void DrawStage()
        {
            if (_studio) { DrawStudio(); return; }
            Clear(_stage);
            float W = 760, H = 740;
            var p = _review ? LookPhase.Done : L.Phase;
            bool large = L.Size == "large";
            if (p == LookPhase.Partition) { DrawPartition(W, H); return; }
            if (p == LookPhase.Report || (p == LookPhase.Done && L.Report.Played)) { DrawPhone(W, H); return; }
            // the front door from inside: wall, door, handle, the gap under it with smoke and the orange light
            UiKit.At(UiKit.Box("Wall", _stage, Wall).rectTransform, 0, 0, W, H);
            UiKit.At(UiKit.Box("Floor", _stage, new Color(0.11f, 0.1f, 0.09f)).rectTransform, 0, 600, W, 140);
            var door = UiKit.Box("Door", _stage, DoorC).rectTransform;
            UiKit.At(door, 230, 90, 300, 510);
            UiKit.At(UiKit.Box("Frame", _stage, new Color(0.22f, 0.2f, 0.19f)).rectTransform, 222, 82, 8, 518);
            UiKit.At(UiKit.Box("Frame", _stage, new Color(0.22f, 0.2f, 0.19f)).rectTransform, 530, 82, 8, 518);
            var handle = UiKit.Box("Handle", _stage, L.Examined.Contains("handle") ? (large ? new Color(0.95f, 0.62f, 0.3f) : new Color(0.85f, 0.75f, 0.55f)) : new Color(0.75f, 0.75f, 0.72f));
            handle.sprite = HudDraw.DiscSprite; handle.preserveAspect = true;
            UiKit.At(handle.rectTransform, 480, 350, 34, 34);
            UiKit.At(UiKit.Box("Lever", _stage, new Color(0.75f, 0.75f, 0.72f)).rectTransform, 452, 360, 46, 12);
            // the gap: light from the right (304 is down the corridor that way), smoke rising from it
            float glow = large ? 0.85f : 0.45f;
            UiKit.At(UiKit.Box("Gap", _stage, new Color(Fire.r, Fire.g, Fire.b, glow)).rectTransform, 230, 596, 300, 6);
            UiKit.At(UiKit.Box("GapRight", _stage, new Color(Fire.r, Fire.g, Fire.b, glow * 0.7f)).rectTransform, 430, 590, 100, 12);
            int puffs = large ? 9 : 4;
            for (int i = 0; i < puffs; i++)
            {
                var s = UiKit.Box("Smoke", _stage, new Color(Smoke.r, Smoke.g, Smoke.b, large ? 0.32f : 0.18f));
                s.sprite = HudDraw.DiscSprite;
                float x = 250 + i * (260f / puffs), y = 560 - (i % 3) * 26 - (large ? 40 : 0);
                UiKit.At(s.rectTransform, x, y, large ? 90 : 60, large ? 70 : 44);
            }
            if (L.Phase == LookPhase.Seal || (p == LookPhase.Done && L.Act == "stay"))
            {
                if (L.Sealed.Contains("towel")) UiKit.At(UiKit.Box("Towel", _stage, L.Wet == "dry" ? new Color(0.85f, 0.85f, 0.8f) : new Color(0.45f, 0.62f, 0.78f)).rectTransform, 226, 588, 308, 22);
                if (L.Sealed.Contains("window")) Caption("창문 닫음", 40, 40, UiKit.Teal);
                if (L.Sealed.Contains("away")) Caption("안방으로", 40, 80, UiKit.Teal);
            }
            Caption("302호 현관", 40, 612, UiKit.Dim);
            // the corridor outside, in order (apartment level: 302 x -1.3, elevator 1.2, stairs 5, 304 18.8): all to the right
            var strip = UiKit.LabelPx("Corridor", _stage, "문 밖 복도 →  엘리베이터 · <b>계단 (가까움)</b> · 303호 · " + (large ? "<color=#f2b33d>304호 (불)</color>" : "304호 (불)"), Readability.Small, UiKit.Dim);
            UiKit.At(strip.rectTransform, 40, 658, 690, 76);
        }

        /// <summary>The lit sets: the door (with the fire as it is now), the balcony partition, or the phone (UI) for the 119 call.</summary>
        void DrawStudio()
        {
            Clear(_art);
            float W = 760, H = 740;
            var p = _review ? LookPhase.Done : L.Phase;
            bool large = L.Size == "large";
            if (p == LookPhase.Report || (p == LookPhase.Done && L.Report.Played))
            {
                _view.enabled = false; _studio.Off();
                DrawPhone(W, H);
                return;
            }
            _view.enabled = true;
            if (p == LookPhase.Partition)
            {
                _studio.Partition(L.BoxesLeft, L.Push);
                KickFeel();
                Plate(0, H - 80, W, 80);
                Caption("302호 베란다", 40, H - 62, UiKit.Ink);
                Plate(W / 2 - 180, 20, 360, 52);
                var over = UiKit.LabelPx("Over", Art, "벽 너머 301호 베란다", Readability.Small, UiKit.Ink, TextAnchor.MiddleCenter);
                UiKit.At(over.rectTransform, W / 2 - 180, 20, 360, 52);
                return;
            }
            string handle = !L.Examined.Contains("handle") ? "none" : large ? "hot" : "warm";
            bool sealing = L.Phase == LookPhase.Seal || (p == LookPhase.Done && L.Act == "stay");
            // the camera on what was just checked (on the 살피기 page only); the decisions stand back
            _studio.Focus(!_review && p == LookPhase.Look && L.Examined.Count > 0 ? L.Examined[L.Examined.Count - 1] : null);
            _studio.Door(large, handle, sealing && L.Sealed.Contains("towel"), L.Wet);
            if (sealing && (L.Sealed.Contains("window") || L.Sealed.Contains("away")))
            {
                // two captions of a line each, with room for 글자 크기 150% (30 px a line, 36 high)
                Plate(24, 24, 240, L.Sealed.Contains("window") && L.Sealed.Contains("away") ? 104 : 56);
                float y = 32;
                if (L.Sealed.Contains("window")) { Caption("✓ 창문 닫음", 40, y, UiKit.Teal); y += 44; }
                if (L.Sealed.Contains("away")) Caption("✓ 안방으로", 40, y, UiKit.Teal);
            }
            Plate(0, H - 140, W, 140);
            Caption("302호 현관", 40, H - 124, UiKit.Ink);
            var strip = UiKit.LabelPx("Corridor", Art, "문 밖 복도 →  엘리베이터 · <b>계단 (가까움)</b> · 303호 · " + (large ? "<color=#f2b33d>304호 (불)</color>" : "304호 (불)"), Readability.Small, UiKit.Ink);
            UiKit.At(strip.rectTransform, 40, H - 82, 690, 76);
        }

        /// <summary>A dark plate under captions so they read over the picture.</summary>
        void Plate(float x, float y, float w, float h)
        {
            var img = UiKit.Box("Plate", Art, new Color(0.02f, 0.03f, 0.04f, Readability.PlateAlpha)); // words over the picture: a 0.9 plate
            UiKit.At(img.rectTransform, x, y, w, h);
        }

        Image _wallImg;
        readonly List<GameObject> _cracks = new();
        Color WallShade() => Color.Lerp(new Color(0.82f, 0.82f, 0.8f), new Color(0.25f, 0.24f, 0.23f), (float)L.Push);

        void Caption(string text, float x, float y, Color c)
        {
            var t = UiKit.LabelPx("Cap", Art, text, Readability.Small, c);
            UiKit.At(t.rectTransform, x, y, 340, 40);
            t.horizontalOverflow = HorizontalWrapMode.Overflow; // a short name on one line
        }

        void DrawPartition(float W, float H)
        {
            UiKit.At(UiKit.Box("Sky", _stage, new Color(0.07f, 0.09f, 0.14f)).rectTransform, 0, 0, W, H);
            UiKit.At(UiKit.Box("Floor", _stage, new Color(0.2f, 0.2f, 0.21f)).rectTransform, 0, 560, W, 180);
            _wallImg = UiKit.Box("Partition", _stage, WallShade());
            var wall = _wallImg.rectTransform;
            UiKit.At(wall, 380, 120, 300, 440);
            // the sign printed on the board (dark red ink on a light wall)
            var sign = UiKit.LabelPx("Sign", wall, $"경량칸막이\n<size={Px(Readability.Meta)}>비상시 파괴 후 옆 세대로 대피</size>", Readability.Body, new Color(0.62f, 0.1f, 0.1f), TextAnchor.UpperCenter, FontStyle.Bold);
            UiKit.At(sign.rectTransform, 8, 24, 284, 110);
            _cracks.Clear();
            for (int i = 0; i < 6; i++)
            {
                var c = UiKit.Box("Crack", wall, new Color(0.15f, 0.14f, 0.14f)).rectTransform;
                UiKit.At(c, 60 + (i * 37) % 180, 160 + (i * 53) % 220, 70, 5);
                c.localRotation = Quaternion.Euler(0, 0, (i * 47) % 90 - 45);
                _cracks.Add(c.gameObject);
            }
            UpdatePushGauge();
            // the boxes: two on the floor, one on top between them, each with the tape down its top flaps (they read as three)
            for (int i = 0; i < L.BoxesLeft; i++)
            {
                float bx = i < 2 ? 386 + i * 128 : 450, by = i < 2 ? 440 : 318;
                UiKit.At(UiKit.Box("Box", _stage, i == 1 ? Color.Lerp(Box, Color.black, 0.12f) : Box).rectTransform, bx, by, 116, 116);
                UiKit.At(UiKit.Box("Tape", _stage, new Color(0.9f, 0.84f, 0.68f)).rectTransform, bx + 50, by, 16, 44);
            }
            Caption("302호 베란다", 40, 690, UiKit.Dim);
            Caption("벽 너머 301호 베란다", 380, 72, UiKit.Dim);
        }

        void DrawPhone(float W, float H)
        {
            UiKit.At(UiKit.Box("Bg", Art, new Color(0.05f, 0.06f, 0.07f)).rectTransform, 0, 0, W, H);
            var phoneImg = UiKit.Box("Phone", Art, new Color(0.1f, 0.12f, 0.15f));
            if (_studio)
            {
                // a phone, not a box: a dark bezel with rounded corners around the call screen, the camera dot on top
                var bezel = UiKit.Box("Bezel", Art, new Color(0.015f, 0.017f, 0.02f));
                bezel.sprite = HudDraw.RoundedSprite; bezel.type = Image.Type.Sliced; bezel.pixelsPerUnitMultiplier = 0.35f;
                UiKit.At(bezel.rectTransform, 156, 16, 448, 708);
                bezel.rectTransform.SetSiblingIndex(phoneImg.rectTransform.GetSiblingIndex());
                phoneImg.sprite = HudDraw.RoundedSprite; phoneImg.type = Image.Type.Sliced; phoneImg.pixelsPerUnitMultiplier = 0.5f;
                phoneImg.color = new Color(0.07f, 0.09f, 0.11f);
                var dot = UiKit.Box("Camera", Art, new Color(0.12f, 0.13f, 0.15f)); dot.sprite = HudDraw.DiscSprite;
                UiKit.At(dot.rectTransform, 375, 19, 10, 10);
            }
            var phone = phoneImg.rectTransform;
            UiKit.At(phone, 170, 30, 420, 680);
            UiKit.At(UiKit.LabelPx("Call", phone, "119 · 통화 중", Readability.Button, UiKit.Teal, TextAnchor.UpperCenter, FontStyle.Bold).rectTransform, 0, 22, 420, 44);
            // the said lines as chat bubbles, each as tall as its words; newest at the bottom, the oldest go off the top
            // (masked) if six long lines at 글자 크기 150% outgrow the screen
            var thread = UiKit.Rect("Thread", phone);
            UiKit.At(thread, 20, 78, 380, 584);
            thread.gameObject.AddComponent<RectMask2D>();
            var col = UiKit.Rect("Lines", thread);
            col.anchorMin = new Vector2(0, 0); col.anchorMax = new Vector2(1, 0); col.pivot = new Vector2(0.5f, 0);
            col.offsetMin = col.offsetMax = Vector2.zero;
            UiKit.Column(col, 10);
            var lines = L.Picked.Select(id => L.Card(id)?.Text).Where(s => s != null).ToList();
            foreach (var s in lines)
            {
                var bubImg = UiKit.Box("Bubble", col, new Color(UiKit.Teal.r, UiKit.Teal.g, UiKit.Teal.b, 0.22f));
                if (_studio) { bubImg.sprite = HudDraw.RoundedSprite; bubImg.type = Image.Type.Sliced; }
                var bv = bubImg.gameObject.AddComponent<VerticalLayoutGroup>();
                bv.padding = new RectOffset(16, 16, 10, 12);
                bv.childControlWidth = bv.childControlHeight = true; bv.childForceExpandWidth = true; bv.childForceExpandHeight = false;
                UiKit.LabelPx("T", bubImg.transform, s, Readability.Small, UiKit.Ink);
            }
            if (lines.Count == 0) UiKit.At(UiKit.LabelPx("Hint", phone, "전할 말을 오른쪽에서 고릅니다.", Readability.Small, UiKit.Dim, TextAnchor.UpperCenter).rectTransform, 20, 300, 380, 90);
        }

        // ---------------------------------------------------------------- input

        float _pushHeld;

        protected override void Update()
        {
            base.Update();
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            if (L == null || Time.unscaledTime - OpenedAt < 0.25f) return;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            float dt = Time.unscaledDeltaTime;

            // the partition: held Space / A / mouse on the push button, or the toggle's continuous push
            if (!_review && L.Phase == LookPhase.Partition && L.BoxesLeft == 0)
            {
                bool held = (kb != null && kb.spaceKey.isPressed) || (gp != null && gp.buttonSouth.isPressed) || _pointerHeld;
                if (_autoPush || (held && !_toggleHold && (_pushHeld += dt) > 0.3f))
                {
                    if (!_autoPush) _heldPushAt = Time.unscaledTime;
                    L.PushPartition(dt); // no Changed while it holds: the page is not rebuilt
                    if (L.Phase != LookPhase.Partition) { _autoPush = false; return; } // through: Changed rebuilt the page
                    UpdatePushGauge();
                }
                if (!held) _pushHeld = 0;
            }

            if (_nav.Count == 0) return;
            int move = 0; bool press = false;
            if (kb != null)
            {
                move += (kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
                press |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || (kb.spaceKey.wasPressedThisFrame && L.Phase != LookPhase.Partition);
                for (int i = 0; i < 9 && i < _nav.Count; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) { Press(i); return; }
                if (kb.spaceKey.wasPressedThisFrame && L.Phase == LookPhase.Partition && !_review) { Press(0); return; }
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
            else SetCursor(0);                        // a judgement page has none: the first Enter only shows where it is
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
            if (_nav[i].img) { _nav[i].img.color = Color.Lerp(_nav[i].c, UiKit.Amber, 0.5f); ScrollIntoView(_nav[i].img.rectTransform); }
        }

        /// <summary>Scrolls the side column so the highlighted item is fully in view (keys and the pad move the highlight).</summary>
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
