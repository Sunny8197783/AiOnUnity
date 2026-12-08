// 더 알아보기 (competition upgrade): the hub ("more", from the title and the survival guide) and its screens:
// 기록관 「사건이 제도를 바꿨다」 with the 신고 번호 카드, 연무동 지도와 사람들 (the town map drawn by RoutemapLogic with pins
// and resident profiles that follow the latest run), 훈련 달력, and 우리 집 안전 준비 (HomePrepScreen).
// Data and rules: Game/Archive.cs. Every history or guidance sentence is a fact, shown with who published it.
// Readability: text at the spec sizes (facts 24, secondary 21-22, meta 18), wrapped lines spaced 1.15 and capped at
// about 42 Hangul; every list and detail grows with its text or scrolls, so 글자 크기 아주 크게 never spills a box.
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
    /// <summary>Shared bits of the 더 알아보기 screens.</summary>
    static class ArchiveUi
    {
        public static readonly Color Tone = Terminal.Sky;
        /// <summary>Muted text on the terminal plates: #B8C4D0 (Terminal.Muted #94A3B8 reads grey on grey).</summary>
        public static readonly Color Muted = Readability.InkMuted;
        /// <summary>Secondary text: the ink a little softer, still well above the muted grey.</summary>
        public static readonly Color Soft = Terminal.Tint(Terminal.Ink, 0.86f);

        /// <summary>A label sized to its text at width w, placed at (x, y); returns its height.</summary>
        public static float Para(Transform parent, string name, string text, int size, Color color, float x, float y, float w, FontStyle style = FontStyle.Normal)
        {
            var t = UiKit.LabelPx(name, parent, text, size, color, TextAnchor.UpperLeft, style);
            UiKit.At(t.rectTransform, x, y, w, 10);
            float h = MenuBits.HeightAt(t, w);
            t.rectTransform.sizeDelta = new Vector2(w, h);
            return h;
        }

        /// <summary>"출처 · 발행처 「제목」": the publishers of these facts, once each.</summary>
        public static string Sources(Facts facts, IEnumerable<string> factIds)
        {
            var pubs = factIds.Select(facts.SourceId).Where(id => id != null).Distinct().Select(facts.Source).Where(s => s != null)
                .Select(s => s.Publisher).Where(p => !string.IsNullOrEmpty(p)).Distinct().ToList();
            return pubs.Count == 0 ? null : "출처 · " + string.Join(", ", pubs);
        }

        /// <summary>A rounded chip with its label (sized to the text); w and h are its size.</summary>
        public static Image ChipBox(Transform parent, string text, Color c, int size, out float w, out float h)
        {
            var chip = UiKit.Box("Chip", parent, Terminal.Tint(c, 0.18f)); HudTheme.Round(chip);
            var t = UiKit.LabelPx("T", chip.transform, text, size, c, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Fill(t.rectTransform);
            w = Mathf.Ceil(t.preferredWidth) + 24; h = MenuBits.LineH(size) + 8;
            return chip;
        }

        public static Image Chip(Transform parent, string text, Color c, float x, float y, int size = Readability.Meta)
        {
            var chip = ChipBox(parent, text, c, size, out float w, out float h);
            UiKit.At(chip.rectTransform, x, y, w, h);
            return chip;
        }

        public static TerminalIcon Badge(Transform parent, string icon, Color c, float x, float y, float size)
        {
            var badge = UiKit.Box("Badge", parent, Terminal.Tint(c, 0.16f)); badge.sprite = HudDraw.DiscSprite;
            UiKit.At(badge.rectTransform, x, y, size, size);
            var ic = Terminal.Icon(badge.transform, icon, c, size * 0.54f);
            var irt = ic.rectTransform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f); irt.anchoredPosition = Vector2.zero;
            return ic;
        }

        /// <summary>A scrolling column (no frame) at (x, y, w, h); a thin bar and a fade in <paramref name="fade"/> while more follows.</summary>
        public static RectTransform Scroll(Transform parent, float x, float y, float w, float h, Color fade, out ScrollRect sr, float spacing = 10)
        {
            var area = UiKit.Rect("Area", parent);
            UiKit.At(area, x, y, w, h);
            var col = UiKit.ScrollList("Scroll", area, spacing);
            col.parent.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            col.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 16, 4, 16); // room for the scrollbar
            sr = col.parent.GetComponent<ScrollRect>();
            ScrollCue.Attach(sr, fade, 48, 2);
            return col;
        }

        /// <summary>A text line in a layout column (its height follows the wrapped text).</summary>
        public static Text Line(RectTransform col, string name, string text, int size, Color c, FontStyle style = FontStyle.Normal)
            => UiKit.LabelPx(name, col, text ?? "", size, c, TextAnchor.UpperLeft, style);

        /// <summary>A fact line in a column: a mark (an icon, or a bar beside the whole text when icon is null) and the text.</summary>
        public static Text Mark(RectTransform col, string name, string text, int size, Color ink, Color mark, string icon)
        {
            var row = UiKit.Rect(name, col);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16; h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = icon == null;
            if (icon == null) MenuBits.Fixed(UiKit.Box("Bar", row, Terminal.Tint(mark, 0.6f)), 4);
            else
            {
                var slot = UiKit.Rect("Mark", row);
                MenuBits.Fixed(slot, 22, MenuBits.LineH(size));
                var ic = Terminal.Icon(slot, icon, mark, 20);
                var irt = ic.rectTransform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f); irt.anchoredPosition = Vector2.zero;
            }
            var t = UiKit.LabelPx("Text", row, text ?? "", size, ink);
            MenuBits.Fixed(t, w: 10, flexW: 1);
            return t;
        }

        /// <summary>A thin rule in a column.</summary>
        public static void Rule(RectTransform col) => MenuBits.Fixed(UiKit.Box("Rule", col, Terminal.Rule), h: 1);

        public static ArchiveProgress Parse(JObject o) => Archive.Read(o?["progress"]);

        /// <summary>The story director, when a run or the title loop is up.</summary>
        public static StoryDirector Director()
        {
            var runner = UnityEngine.Object.FindFirstObjectByType<StoryRunner>();
            return runner ? runner.Director : null;
        }

        /// <summary>Opens the hub from inside a run (the survival guide): the stored archive with this run on top.</summary>
        public static async Task OpenFromGame()
        {
            var d = Director();
            var view = d != null ? d.ArchiveView() : new ArchiveProgress();
            var r = await MoreScreen.Open(d != null ? d.MoreOptions(view) : new JObject { ["progress"] = view.ToJObject() });
            if (JsSem.Is(r, StoryDirector.MoreSeen)) d?.ArchiveSeen(view); // only once the 기록관 itself was opened
        }

        /// <summary>Grows a terminal window (and its body under the header) to a body height of <paramref name="bodyH"/>.</summary>
        public static void FitWindow(RectTransform window, RectTransform body, float bodyH)
        {
            float w = window.sizeDelta.x;
            window.sizeDelta = new Vector2(w, bodyH + Terminal.Inset * 2 + Terminal.HeaderH + 2);
            body.sizeDelta = new Vector2(body.sizeDelta.x, bodyH);
        }
    }

    // =====================================================================================================
    // hub: more -> null
    // =====================================================================================================
    public class MoreScreen : UiScreen
    {
        public const float W = 1640, H = 700;

        public static void Register(UnityStoryHost host) => host.Screens[Archive.Screen] = Open;

        /// <summary>Answers StoryDirector.MoreSeen when the 기록관 was opened (its "새로" marks are then spent), else null.</summary>
        public static async Task<JToken> Open(JObject o)
        {
            var p = ArchiveUi.Parse(o);
            var chapter = JsSem.Str(o?["chapter"]);
            MoreScreen me = null;
            await Show<MoreScreen>(s => { me = s; s._p = p; s._chapter = chapter; }, W, H);
            return me != null && me._seen ? StoryDirector.MoreSeen : null;
        }

        ArchiveProgress _p;
        /// <summary>The chapter being played (mid-run, from the guide), or null.</summary>
        string _chapter;
        bool _child, _seen;
        readonly List<Text> _status = new();
        int _cursor;
        readonly List<(Image img, Color c)> _tiles = new();
        readonly HomePrepVoice _voice = new();

        (string id, string icon, string title, string line, string status)[] Tiles() => new[]
        {
            ("archive", "book", "기록관", "사건이 제도를 바꾼 순간들, 이야기 속에서 모은 신고 번호 카드와 루머 수법.",
                Archive.CountLine(_p) + $" · 수법 {_p.Techniques.Count}/{RumorAnatomy.Techniques.Count}" + (_p.NewCount > 0 ? $" · 새로 {_p.NewCount}" : "")),
            ("town", "pin", "연무동 지도와 사람들", "103동, 대피소, 급수소, 뒷산 산책로. 이웃들의 이야기는 지난 판에 따라 바뀝니다.",
                $"이야기에서 만난 이웃 {Archive.NeighborsMet(_p)}명"),
            ("calendar", "calendar", "훈련 달력", "민방위 훈련은 언제, 누구를 대상으로 열릴까요? 2026년 계획으로 봅니다.", "실제 일정은 매년 행정안전부 공지"),
            ("home", "card", HomePrepScreen.Heading, "비상연락카드, 우리 집 안전 점검표, 안전체험관 안내.", "게임 밖 · 실제 우리 집"),
        };

        protected override object EscapeResult() => _child ? null : "close";

        protected override void Build()
        {
            var body = Terminal.Frame(Window, Archive.Heading, "연무동 기록 · 실제 제도와 훈련", ArchiveUi.Tone);
            float bw = W - Terminal.Inset * 2;
            const float pad = 36, gap = 20;
            var intro = UiKit.LabelPx("Intro", body, "이야기 밖으로 한 걸음. 연무동은 가상의 동네지만, 여기 적힌 사건과 제도, 훈련은 실제 자료에서 확인한 것입니다.", Readability.Body, Terminal.Ink);
            float iw = Mathf.Min(bw - pad * 2, Readability.LineWidth(MenuBits.Sc(Readability.Body), 44)), ih = MenuBits.HeightAt(intro, iw);
            UiKit.At(intro.rectTransform, pad, 26, iw, ih);
            float ty = 26 + ih + 24;

            // four tiles, all as tall as the tallest needs (at least 380)
            var tiles = Tiles();
            float tw = (bw - pad * 2 - gap * (tiles.Length - 1)) / tiles.Length, th = 380;
            var made = new List<RectTransform>();
            for (int i = 0; i < tiles.Length; i++)
            {
                int k = i;
                var rt = Tile(body, tiles[i], tw, () => OpenChild(k));
                UiKit.At(rt, pad + i * (tw + gap), ty, tw, th);
                made.Add(rt);
            }
            foreach (var rt in made) { LayoutRebuilder.ForceRebuildLayoutImmediate(rt); th = Mathf.Max(th, Mathf.Ceil(LayoutUtility.GetPreferredHeight(rt))); }
            for (int i = 0; i < made.Count; i++)
            {
                made[i].sizeDelta = new Vector2(tw, th);
                UiAppear.On(made[i].gameObject, 0.06f + i * 0.05f);
            }

            // footer: the keys on the left, 닫기 on the right; the window is as tall as all of it
            float btnH = Mathf.Max(52, MenuBits.LineH(23) + 16), kw = bw - pad * 2 - 240 - 32;
            var keys = UiKit.LabelPx("Keys", body, "1~4 또는 ←→ + Enter · 클릭 · 패드 A 고르기   Esc·B 닫기", Readability.Meta, ArchiveUi.Muted, TextAnchor.MiddleLeft);
            float kh = MenuBits.HeightAt(keys, kw), footY = ty + th + 28, footH = Mathf.Max(btnH, kh);
            UiKit.At(keys.rectTransform, pad, footY + (footH - kh) / 2, kw, kh);
            var close = Terminal.Button(body, "닫기  ·  Esc", ArchiveUi.Tone, false);
            UiKit.At((RectTransform)close.transform, bw - pad - 240, footY + (footH - btnH) / 2, 240, btnH);
            close.onClick.AddListener(() => { if (!_child) Finish("close"); });
            ArchiveUi.FitWindow(Window, body, footY + footH + 26);
            SetCursor(0);
            _voice.Say(Archive.Heading + ". " + string.Join(". ", tiles.Select((t, i) => $"{i + 1}번, {t.title}. {t.line}")) + " 숫자로 고릅니다.");
        }

        RectTransform Tile(Transform parent, (string id, string icon, string title, string line, string status) t, float w, Action open)
        {
            var img = UiKit.Box(t.id, parent, Terminal.Plate, raycast: true);
            HudTheme.Round(img);
            var rt = img.rectTransform;
            // the badge and number sit over the top; the words flow below them, status and 열기 pinned to the bottom
            MenuBits.Stack(img, 10, new RectOffset(26, 26, 124, 26));
            var tone = UiKit.Box("Tone", rt, ArchiveUi.Tone).rectTransform;
            MenuBits.Float(tone); UiKit.At(tone, 14, 0, w - 28, 3);
            var badge = ArchiveUi.Badge(rt, t.icon, ArchiveUi.Tone, 26, 28, 76);
            MenuBits.Float(badge.transform.parent);
            var no = MenuBits.LabelPx(rt, "No", (_tiles.Count + 1).ToString(), Readability.Small, ArchiveUi.Muted, w - 74, 30, 48, MenuBits.LineH(Readability.Small), TextAnchor.MiddleRight, FontStyle.Bold);
            MenuBits.Float(no);
            UiKit.LabelPx("Title", rt, t.title, 26, Terminal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.LabelPx("Line", rt, t.line, 21, ArchiveUi.Muted);
            var spring = UiKit.Rect("Spring", rt);
            var sle = MenuBits.Fixed(spring, h: 8); sle.flexibleHeight = 1;
            var st = UiKit.LabelPx("Status", rt, t.status, Readability.Meta, ArchiveUi.Soft, TextAnchor.UpperLeft, FontStyle.Bold);
            _status.Add(st);
            UiKit.LabelPx("Open", rt, "열기 ▶", 21, ArchiveUi.Tone, TextAnchor.UpperLeft, FontStyle.Bold);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { UiSound.Play("click"); open(); });
            var trig = img.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            int idx = _tiles.Count;
            enter.callback.AddListener(_ => { UiSound.Play("tick"); SetCursor(idx); });
            trig.triggers.Add(enter);
            _tiles.Add((img, img.color));
            return rt;
        }

        void SetCursor(int i)
        {
            if (_tiles.Count == 0) return;
            i = Mathf.Clamp(i, 0, _tiles.Count - 1);
            for (int k = 0; k < _tiles.Count; k++) _tiles[k].img.color = k == i ? Terminal.PlateHi : _tiles[k].c;
            _cursor = i;
        }

        async void OpenChild(int i)
        {
            if (_child) return;
            _child = true;
            try
            {
                switch (Tiles()[i].id)
                {
                    case "archive":
                        await ArchiveScreen.Open(_p, _chapter);
                        _seen = true;
                        Archive.MarkViewed(_p); // the hub's own count follows; the director stores it when the hub closes
                        break;
                    case "town": await TownScreen.Open(_p, _chapter); break;
                    case "calendar": await DrillCalendarScreen.Open(); break;
                    default: await HomePrepScreen.Open(null); break;
                }
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { _child = false; }
            var tiles = Tiles();
            for (int k = 0; k < _status.Count && k < tiles.Length; k++) if (_status[k]) _status[k].text = tiles[k].status;
        }

        protected override void Update()
        {
            base.Update();
            if (_child || !IsTop || Time.unscaledTime - OpenedAt < 0.25f) return;
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int move = 0; bool press = false;
            if (kb != null)
            {
                for (int k = 0; k < _tiles.Count; k++)
                    if (kb[Key.Digit1 + k].wasPressedThisFrame || kb[Key.Numpad1 + k].wasPressedThisFrame) { SetCursor(k); OpenChild(k); return; }
                move += (kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
                press |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            }
            if (gp != null)
            {
                move += (gp.dpad.right.wasPressedThisFrame ? 1 : 0) - (gp.dpad.left.wasPressedThisFrame ? 1 : 0);
                press |= gp.buttonSouth.wasPressedThisFrame;
                if (gp.buttonEast.wasPressedThisFrame) { Finish("close"); return; }
            }
            if (move != 0) { SetCursor(_cursor + move); _voice.Say(Tiles()[_cursor].title); }
            else if (press) OpenChild(_cursor);
        }
    }

    // =====================================================================================================
    // 기록관: 사건이 제도를 바꿨다 · 신고 번호 카드 · 루머 수법
    // Every tab is a list on the left (rows as tall as their text, scrolling when long) and the chosen item's whole
    // text on the right (one reading column, scrolling with PageUp / PageDown or the wheel when it runs long).
    // =====================================================================================================
    public class ArchiveScreen : UiScreen
    {
        public const float W = 1760, H = 1000;
        const float Pad = 28, Gap = 18, TabY = 16, ListW = 500;
        const string RevealAll = "모두 펼쳐 보기 · 수업·심사용", RevealMine = "내가 연 것만 보기";

        ArchiveProgress _mine, _p;
        /// <summary>The chapter being played (opened mid-run from the guide), or null: hints further on stay vague, no reveal.</summary>
        string _chapter;
        bool _reveal;
        /// <summary>0 사건과 제도 · 1 신고 번호 카드 · 2 루머 수법 (루머 해부).</summary>
        int _tab;
        bool MidRun => _chapter != null;
        int _sel;
        /// <summary>Plates slide in only when the page first shows (open, tab, reveal), not on every highlight move.</summary>
        bool _animate = true;
        RectTransform _body, _page, _detail;
        Text _status;
        Button _tabEvents, _tabCards, _tabTricks, _revealBtn;
        readonly HomePrepVoice _voice = new();
        float _topY = 86, _foot = 84;
        float BW => W - Terminal.Inset * 2;
        float BH => H - Terminal.Inset * 2 - Terminal.HeaderH - 2;
        float PageH => BH - _topY - _foot;
        float DetailX => Pad + ListW + Gap;
        float DetailW => BW - Pad - DetailX;

        public static async Task Open(ArchiveProgress p, string chapter = null)
        {
            UiSound.Play("radio");
            await Show<ArchiveScreen>(s => { s._mine = p ?? new ArchiveProgress(); s._p = s._mine; s._chapter = chapter; }, W, H);
        }

        protected override object EscapeResult() => "close";

        protected override void Build()
        {
            _body = Terminal.Frame(Window, "기록관 · 사건이 제도를 바꿨다", Archive.CountLine(_mine), ArchiveUi.Tone);
            _status = _body.parent.Find("Header/Status")?.GetComponent<Text>();
            // tabs and the reveal toggle: wide and tall enough for their labels at this 글자 크기 (Terminal.Button draws 23)
            int tabPx = MenuBits.Sc(23);
            float tabH = Mathf.Max(52, MenuBits.LineH(23) + 18), tabW = 236;
            foreach (var s in new[] { "사건과 제도", "신고 번호 카드", "루머 수법" }) tabW = Mathf.Max(tabW, MenuBits.Measure(s, tabPx, FontStyle.Bold) + 44);
            _tabEvents = Tab("사건과 제도", Pad, tabW, tabH, () => SetTab(0));
            _tabCards = Tab("신고 번호 카드", Pad + (tabW + 14), tabW, tabH, () => SetTab(1));
            _tabTricks = Tab("루머 수법", Pad + 2 * (tabW + 14), tabW, tabH, () => SetTab(2));
            float rw = Mathf.Max(360, Mathf.Max(MenuBits.Measure(RevealAll, tabPx, FontStyle.Bold), MenuBits.Measure(RevealMine, tabPx, FontStyle.Bold)) + 44);
            _revealBtn = Terminal.Button(_body, "", ArchiveUi.Tone, false);
            UiKit.At((RectTransform)_revealBtn.transform, BW - Pad - rw, TabY, rw, tabH);
            _revealBtn.onClick.AddListener(ToggleReveal);
            // mid-run (the guide) the toggle would spoil the chapters ahead: it is for the title, teacher mode and scene select
            _revealBtn.gameObject.SetActive(!MidRun);
            _topY = TabY + tabH + 18;

            // footer: what the archive covers and the keys, stacked on the left; 닫기 on the right
            float fw = BW - Pad * 2 - 240 - 32;
            var note = UiKit.LabelPx("Note", _body, "사건과 제도만 다루고, 사람의 이름과 희생 장면은 다루지 않습니다.", Readability.Meta, ArchiveUi.Muted);
            var keys = UiKit.LabelPx("Keys", _body, MidRun
                ? "Tab 사건 / 카드 / 수법 · ↑↓ 고르기 · Esc 닫기   (패드: LB/RB · 위아래 · B)"
                : "Tab 사건 / 카드 / 수법 · ↑↓ 고르기 · R 모두 펼쳐 보기 · Esc 닫기   (패드: LB/RB · 위아래 · Y · B)", Readability.Meta, ArchiveUi.Muted);
            float nh = MenuBits.HeightAt(note, fw), kh = MenuBits.HeightAt(keys, fw);
            _foot = Mathf.Max(tabH, nh + 4 + kh) + 32;
            UiKit.At(note.rectTransform, Pad, BH - _foot + 16, fw, nh);
            UiKit.At(keys.rectTransform, Pad, BH - _foot + 16 + nh + 4, fw, kh);
            var close = Terminal.Button(_body, "닫기  ·  Esc", ArchiveUi.Tone, true);
            UiKit.At((RectTransform)close.transform, BW - Pad - 240, BH - _foot + (_foot - tabH) / 2, 240, tabH);
            close.onClick.AddListener(() => Finish("close"));
            _sel = Math.Max(0, Archive.Entries.ToList().FindIndex(e => _p.IsNew(e.Id)));
            Render();
            // low vision: the screen, then the entry it opened on
            _voice.Say("기록관, 사건이 제도를 바꿨다. " + Archive.CountLine(_mine) + ". " + EntrySpeech() + " Tab으로 신고 번호 카드와 루머 수법.");
        }

        Button Tab(string label, float x, float w, float h, Action click)
        {
            var b = Terminal.Button(_body, label, ArchiveUi.Tone, false);
            UiKit.At((RectTransform)b.transform, x, TabY, w, h);
            b.onClick.AddListener(() => click());
            return b;
        }

        void Paint(Button b, bool on)
        {
            b.GetComponent<Image>().color = on ? ArchiveUi.Tone : Terminal.PlateHi;
            var t = b.GetComponentInChildren<Text>(); if (t) t.color = on ? Terminal.Bg : Terminal.Ink;
        }

        void SetTab(int tab)
        {
            tab = ((tab % 3) + 3) % 3;
            if (_tab == tab) return;
            _tab = tab; _animate = true; Render();
            _voice.Say(tab == 1 ? "신고 번호 카드. " + CardSpeech() : tab == 2 ? "루머 수법. " + TrickSpeech() : "사건과 제도. " + EntrySpeech());
        }

        void ToggleReveal()
        {
            if (MidRun) return;
            _reveal = !_reveal;
            _p = _reveal ? Archive.RevealAll(_mine) : _mine;
            _animate = true;
            Render();
            _voice.Say(_reveal ? "모든 기록과 카드를 펼쳤습니다. 내 기록에는 남지 않습니다." : "내가 연 기록만 봅니다.");
        }

        void Render()
        {
            Paint(_tabEvents, _tab == 0); Paint(_tabCards, _tab == 1); Paint(_tabTricks, _tab == 2);
            var rt = _revealBtn.GetComponentInChildren<Text>();
            if (rt) rt.text = _reveal ? RevealMine : RevealAll;
            if (_status) _status.text = _reveal ? "모두 펼친 상태 · 내 기록에는 남지 않습니다" : Archive.CountLine(_mine);
            if (_page) Destroy(_page.gameObject);
            _page = UiKit.Rect("Page", _body);
            UiKit.At(_page, 0, _topY, BW, PageH);
            _detail = null;
            bool animate = _animate;
            _animate = false;
            if (_tab == 1) CardsPage(animate); else if (_tab == 2) TricksPage(animate); else EventsPage(animate);
        }

        // ---------- the list and the detail plate (all three tabs) ----------

        RectTransform MasterList() => ArchiveUi.Scroll(_page, Pad, 0, ListW, PageH, Terminal.Bg, out _, 12);

        /// <summary>A list row as tall as its text; the chosen one is lit with an edge in <paramref name="edge"/>.</summary>
        RectTransform Row(RectTransform list, string name, bool on, Color edge, Action pick, float right = 72)
        {
            var img = UiKit.Box(name, list, on ? Terminal.PlateHi : Terminal.Plate, raycast: true); HudTheme.Round(img);
            MenuBits.Stack(img, 4, new RectOffset(26, Mathf.CeilToInt(right), 16, 16), TextAnchor.MiddleLeft);
            MenuBits.Fixed(img).minHeight = 68;
            if (on)
            {
                var e = UiKit.Box("Edge", img.transform, edge).rectTransform;
                MenuBits.Float(e);
                e.anchorMin = new Vector2(0, 0); e.anchorMax = new Vector2(0, 1); e.pivot = new Vector2(0, 0.5f);
                e.offsetMin = new Vector2(0, 10); e.offsetMax = new Vector2(4, -10);
            }
            var b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => pick());
            return img.rectTransform;
        }

        /// <summary>The lock or the "새로" chip at a row's right edge; returns the room the row keeps free for it.</summary>
        static float RowMark(RectTransform row, bool locked, bool fresh)
        {
            if (locked)
            {
                var ic = Terminal.Icon(row, "lock", ArchiveUi.Muted, 22);
                MenuBits.Float(ic); MenuBits.PinRight(ic.rectTransform, 22, 22, 26);
                return 72;
            }
            if (!fresh) return 26;
            var chip = ArchiveUi.ChipBox(row, "새로", Terminal.Amber, Readability.Meta, out float w, out float h);
            MenuBits.Float(chip); MenuBits.PinRight(chip.rectTransform, w, h, 18);
            return Mathf.Max(72, w + 30);
        }

        static void Keep(RectTransform row, float right)
        {
            var v = row.GetComponent<VerticalLayoutGroup>();
            if (v) v.padding.right = Mathf.CeilToInt(right);
        }

        /// <summary>The detail plate; its reading column (capped at about 42 Hangul a line) is <see cref="_detail"/>.</summary>
        RectTransform DetailPlate(out RectTransform plate)
        {
            var img = UiKit.Box("Detail", _page, Terminal.Plate); HudTheme.Round(img);
            plate = img.rectTransform;
            UiKit.At(plate, DetailX, 0, DetailW, PageH);
            float cw = Mathf.Min(DetailW - 80, Readability.LineWidth(MenuBits.Sc(Readability.Read - 1), 42) + 16);
            _detail = ArchiveUi.Scroll(plate, 40, 26, cw, PageH - 44, Terminal.Plate, out _, 12);
            UiAppear.On(plate.gameObject, 0f, slide: false, duration: 0.18f);
            return _detail;
        }

        /// <summary>A locked item: a lock, an optional big line (the number, the name), the heading and how to open it, centred.</summary>
        void Locked(string top, string heading, string hint)
        {
            var img = UiKit.Box("Detail", _page, Terminal.Plate); HudTheme.Round(img);
            var plate = img.rectTransform;
            UiKit.At(plate, DetailX, 0, DetailW, PageH);
            float tw = Mathf.Min(DetailW - 80, 820);
            var stack = UiKit.Rect("Locked", plate);
            UiKit.At(stack, (DetailW - tw) / 2, 0, tw, 0);
            var v = MenuBits.Stack(stack, 12, null, TextAnchor.UpperCenter);
            v.childForceExpandWidth = false;
            stack.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var slot = UiKit.Rect("Lock", stack); MenuBits.Fixed(slot, 64, 76);
            var ic = Terminal.Icon(slot, "lock", ArchiveUi.Muted, 64);
            var irt = ic.rectTransform; irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f); irt.anchoredPosition = Vector2.zero;
            if (!string.IsNullOrEmpty(top)) UiKit.LabelPx("Top", stack, top, 40, ArchiveUi.Muted, TextAnchor.UpperCenter, FontStyle.Bold);
            UiKit.LabelPx("Locked", stack, heading, Readability.Heading, Terminal.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
            UiKit.LabelPx("Hint", stack, hint, Readability.Body, ArchiveUi.Muted, TextAnchor.UpperCenter);
            LayoutRebuilder.ForceRebuildLayoutImmediate(stack);
            float sh = LayoutUtility.GetPreferredHeight(stack);
            stack.anchoredPosition = new Vector2((DetailW - tw) / 2, -Mathf.Max(24, (PageH - sh) / 2 - 20));
            UiAppear.On(plate.gameObject, 0f, slide: false, duration: 0.18f);
        }

        static void Source(RectTransform col, string src)
        {
            if (src == null) return;
            MenuBits.Gap(col, 10);
            ArchiveUi.Rule(col);
            ArchiveUi.Line(col, "Source", src, Readability.Meta, ArchiveUi.Muted);
        }

        // ---------- 사건과 제도 ----------

        void EventsPage(bool animate)
        {
            var list = MasterList();
            RectTransform chosen = null;
            for (int i = 0; i < Archive.Entries.Count; i++)
            {
                var e = Archive.Entries[i];
                bool open = _p.Entries.Contains(e.Id), on = i == _sel;
                int k = i;
                var row = Row(list, "Entry" + e.Id, on, ArchiveUi.Tone, () => { if (_sel != k) { _sel = k; UiSound.Play("tick"); Render(); SpeakEntry(); } });
                Keep(row, RowMark(row, !open, open && _p.IsNew(e.Id)));
                Color c = open ? Terminal.Ink : ArchiveUi.Muted;
                UiKit.LabelPx("Year", row, e.Year, 26, open ? ArchiveUi.Tone : ArchiveUi.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
                UiKit.LabelPx("Title", row, open ? e.Title : "아직 열리지 않은 기록", Readability.Body, c, TextAnchor.UpperLeft, open ? FontStyle.Bold : FontStyle.Normal);
                if (animate) UiAppear.On(row.gameObject, 0.03f + i * 0.03f, slide: false);
                if (on) chosen = row;
            }
            if (chosen) MenuFocusRing.EnsureVisible(chosen);
            Detail(Archive.Entries[_sel % Archive.Entries.Count]);
        }

        void Detail(ArchiveEntry e)
        {
            if (!_p.Entries.Contains(e.Id)) { Locked(null, $"{e.Year} · 아직 열리지 않은 기록", Archive.HintFor(e, _chapter)); return; }
            var col = DetailPlate(out _);
            var facts = TerminalData.Facts;
            var head = UiKit.Rect("Head", col);
            var hh = head.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.spacing = 18; hh.childAlignment = TextAnchor.MiddleLeft;
            hh.childControlWidth = hh.childControlHeight = true; hh.childForceExpandWidth = hh.childForceExpandHeight = false;
            UiKit.LabelPx("Year", head, e.Year, 46, ArchiveUi.Tone, TextAnchor.MiddleLeft, FontStyle.Bold);
            var chip = ArchiveUi.ChipBox(head, KindChip(e.Kind), e.Kind == "기록" ? Terminal.Emerald : e.Kind == "안내" ? ArchiveUi.Tone : Terminal.Amber, Readability.Meta, out float cw, out float ch);
            MenuBits.Fixed(chip, cw, ch);
            ArchiveUi.Line(col, "Title", e.Title, 30, Terminal.Ink, FontStyle.Bold);

            void Block(string heading, Color c, IEnumerable<string> ids)
            {
                MenuBits.Gap(col, 10);
                ArchiveUi.Line(col, "Head", heading, Readability.Small, c, FontStyle.Bold);
                foreach (var id in ids)
                {
                    var t = facts.Text(id);
                    if (string.IsNullOrEmpty(t)) continue;
                    ArchiveUi.Mark(col, "Fact", t, Readability.Read - 1, Terminal.Ink, c, null);
                }
            }
            if (e.EventFacts.Length > 0) Block($"사건  ·  {e.EventWhen}", Terminal.Amber, e.EventFacts);
            Block(ChangeHead(e.Kind) + "  ·  " + e.ChangeTitle + (string.IsNullOrEmpty(e.ChangeWhen) ? "" : $" ({e.ChangeWhen})"), Terminal.Emerald, e.ChangeFacts);
            MenuBits.Gap(col, 10);
            ArchiveUi.Line(col, "GameHead", "이 게임에서는", Readability.Small, ArchiveUi.Tone, FontStyle.Bold);
            ArchiveUi.Line(col, "Game", e.InGame, Readability.Body, ArchiveUi.Soft);
            Source(col, ArchiveUi.Sources(facts, e.FactIds));
        }

        /// <summary>The chip over an open entry: what kind of change followed.</summary>
        public static string KindChip(string kind) => kind == "기록" ? "기록 · 시민의 대응" : kind == "안내" ? "안내가 나옴" : "제도가 바뀜";

        /// <summary>The heading over the change facts.</summary>
        public static string ChangeHead(string kind) => kind == "기록" ? "그때 시민들은" : kind == "안내" ? "그 뒤 나온 안내" : "그래서 바뀐 것";

        void SpeakEntry() => _voice.Say(EntrySpeech());

        string EntrySpeech()
        {
            var e = Archive.Entries[_sel % Archive.Entries.Count];
            if (!_p.Entries.Contains(e.Id)) return $"{e.Year}년. 아직 열리지 않은 기록. {Archive.HintFor(e, _chapter)}";
            var f = TerminalData.Facts;
            return $"{e.Year}년, {e.Title}. " + string.Join(" ", e.FactIds.Select(f.Text).Where(t => t != null)) + " 이 게임에서는, " + e.InGame;
        }

        // ---------- 신고 번호 카드 ----------

        void CardsPage(bool animate)
        {
            var list = MasterList();
            int n = Archive.Cards.Count;
            RectTransform chosen = null;
            for (int i = 0; i < n; i++)
            {
                var c = Archive.Cards[i];
                bool got = _p.Cards.Contains(c.Id), on = i == _sel % n;
                Color tone = got ? NumberColor(c.Id) : ArchiveUi.Muted;
                int k = i;
                var row = Row(list, "Card" + c.Id, on, tone, () => { if (_sel % n != k) { _sel = k; UiSound.Play("tick"); Render(); SpeakCard(); } });
                Keep(row, RowMark(row, !got, got && _p.IsNew(c.Id)));
                UiKit.LabelPx("Number", row, c.Number, 28, got ? Terminal.Ink : ArchiveUi.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
                UiKit.LabelPx("Title", row, c.Title, 21, got ? tone : ArchiveUi.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
                if (animate) UiAppear.On(row.gameObject, 0.04f + i * 0.04f, slide: false);
                if (on) chosen = row;
            }
            if (chosen) MenuFocusRing.EnsureVisible(chosen);
            CardDetail(Archive.Cards[_sel % n]);
        }

        void CardDetail(NumberCard c)
        {
            if (!_p.Cards.Contains(c.Id)) { Locked(c.Number, "아직 모으지 않은 카드", Archive.HintFor(c, _chapter)); return; }
            var col = DetailPlate(out _);
            var facts = TerminalData.Facts;
            Color tone = NumberColor(c.Id);
            var head = UiKit.Rect("Head", col);
            var hh = head.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.spacing = 18; hh.childAlignment = TextAnchor.MiddleLeft;
            hh.childControlWidth = hh.childControlHeight = true; hh.childForceExpandWidth = hh.childForceExpandHeight = false;
            UiKit.LabelPx("Number", head, c.Number, c.Number.Length > 4 ? 40 : 58, Terminal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (_p.IsNew(c.Id))
            {
                var chip = ArchiveUi.ChipBox(head, "새로", Terminal.Amber, Readability.Meta, out float cw, out float ch);
                MenuBits.Fixed(chip, cw, ch);
            }
            ArchiveUi.Line(col, "Title", c.Title, 26, tone, FontStyle.Bold);
            ArchiveUi.Rule(col);
            ArchiveUi.Line(col, "When", "언제 쓰나", Readability.Small, Terminal.Amber, FontStyle.Bold);
            foreach (var id in c.Facts)
            {
                var t = facts.Text(id);
                if (string.IsNullOrEmpty(t)) continue;
                ArchiveUi.Mark(col, "Fact", t, Readability.Read - 1, Terminal.Ink, Terminal.Emerald, "check");
            }
            MenuBits.Gap(col, 10);
            bool earned = _mine.Cards.Contains(c.Id); // revealed but not earned: how to earn it
            ArchiveUi.Line(col, "StoryHead", earned ? "이야기 속에서" : "얻는 법", Readability.Small, ArchiveUi.Tone, FontStyle.Bold);
            ArchiveUi.Line(col, "Story", earned ? c.Earned : c.Hint, Readability.Body, ArchiveUi.Soft);
            Source(col, ArchiveUi.Sources(facts, c.Facts));
        }

        static Color NumberColor(string id) => id switch { "c112" => Terminal.Sky, "c119" => Terminal.Red, "c1338" => Terminal.Amber, _ => Terminal.Emerald };

        void SpeakCard() => _voice.Say(CardSpeech());

        string CardSpeech()
        {
            var c = Archive.Cards[_sel % Archive.Cards.Count];
            if (!_p.Cards.Contains(c.Id)) return $"{c.Number}. 아직 모으지 않은 카드. {Archive.HintFor(c, _chapter)}";
            var f = TerminalData.Facts;
            return $"{c.Number}, {c.Title}. " + string.Join(" ", c.Facts.Select(f.Text).Where(t => t != null));
        }

        protected override void Update()
        {
            base.Update();
            if (!IsTop || Time.unscaledTime - OpenedAt < 0.2f) return;
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int move = 0;
            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame) { SetTab(_tab + (kb.shiftKey.isPressed ? -1 : 1)); return; }
                if (kb.rKey.wasPressedThisFrame && !MidRun) { ToggleReveal(); return; }
                // a long text on the right scrolls by the page (the arrows still choose the item)
                if (_detail && kb.pageDownKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_detail, 420); return; }
                if (_detail && kb.pageUpKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_detail, -420); return; }
                move += (kb.downArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            }
            if (gp != null)
            {
                if (gp.leftShoulder.wasPressedThisFrame) { SetTab(_tab - 1); return; }
                if (gp.rightShoulder.wasPressedThisFrame) { SetTab(_tab + 1); return; }
                if (gp.buttonNorth.wasPressedThisFrame && !MidRun) { ToggleReveal(); return; }
                if (gp.buttonEast.wasPressedThisFrame) { Finish("close"); return; }
                move += (gp.dpad.down.wasPressedThisFrame || gp.dpad.right.wasPressedThisFrame ? 1 : 0) - (gp.dpad.up.wasPressedThisFrame || gp.dpad.left.wasPressedThisFrame ? 1 : 0);
            }
            if (move == 0) return;
            int n = _tab == 1 ? Archive.Cards.Count : _tab == 2 ? RumorAnatomy.Techniques.Count : Archive.Entries.Count;
            _sel = ((_sel % n) + move + n) % n;
            UiSound.Play("tick");
            Render();
            if (_tab == 1) SpeakCard(); else if (_tab == 2) SpeakTrick(); else SpeakEntry();
        }

        // ---------- 루머 수법 (루머 해부) ----------

        void TricksPage(bool animate)
        {
            var list = MasterList();
            var all = RumorAnatomy.Techniques;
            int n = all.Count;
            RectTransform chosen = null;
            for (int i = 0; i < n; i++)
            {
                var t = all[i];
                bool got = _p.Techniques.Contains(t.Id), on = i == _sel % n;
                int k = i;
                var row = Row(list, "Trick" + t.Id, on, got ? Terminal.Amber : ArchiveUi.Muted, () => { if (_sel % n != k) { _sel = k; UiSound.Play("tick"); Render(); SpeakTrick(); } });
                Keep(row, RowMark(row, !got, false));
                UiKit.LabelPx("Name", row, t.Name, Readability.Button, got ? Terminal.Ink : ArchiveUi.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
                if (animate) UiAppear.On(row.gameObject, 0.04f + i * 0.04f, slide: false);
                if (on) chosen = row;
            }
            if (chosen) MenuFocusRing.EnsureVisible(chosen);
            TrickDetail(all[_sel % n]);
        }

        void TrickDetail(RumorTechnique t)
        {
            if (!_p.Techniques.Contains(t.Id)) { Locked(t.Name, "아직 짚어 보지 않은 수법", TrickHint); return; }
            var col = DetailPlate(out _);
            var facts = TerminalData.Facts;
            ArchiveUi.Line(col, "Name", t.Name, 34, Terminal.Ink, FontStyle.Bold);
            ArchiveUi.Rule(col);
            ArchiveUi.Line(col, "What", t.What, Readability.Read - 1, Terminal.Ink);
            MenuBits.Gap(col, 8);
            ArchiveUi.Line(col, "AskHead", "스스로 묻기", Readability.Small, Terminal.Amber, FontStyle.Bold);
            ArchiveUi.Line(col, "Ask", t.Ask, Readability.Read - 1, Terminal.Tint(Terminal.Ink, 0.92f));
            var (post, mark) = RumorAnatomy.Example(t.Id, _p.Posts);
            if (post != null)
            {
                MenuBits.Gap(col, 8);
                ArchiveUi.Line(col, "ExHead", "이야기 속 예", Readability.Small, ArchiveUi.Tone, FontStyle.Bold);
                ArchiveUi.Line(col, "Example", "<color=#F2B33D><b>“" + mark.Phrase + "”</b></color>  " + post.Where, Readability.Body, ArchiveUi.Soft);
            }
            MenuBits.Gap(col, 8);
            ArchiveUi.Line(col, "HabitHead", "막는 습관", Readability.Small, Terminal.Emerald, FontStyle.Bold);
            var habit = facts.Text(RumorAnatomy.HabitFacts[0]);
            ArchiveUi.Line(col, "Habit", habit ?? RumorAnatomy.Habit, Readability.Read - 1, Terminal.Ink);
            ArchiveUi.Line(col, "Channels", RumorAnatomy.Channels, Readability.Small, Terminal.Emerald);
            Source(col, ArchiveUi.Sources(facts, RumorAnatomy.HabitFacts.Take(1)));
        }

        /// <summary>How a technique is collected (shown while locked).</summary>
        public const string TrickHint = "이야기 속 소문을 확인하거나 바로잡으면, 그 글을 해부하는 카드가 나옵니다.";

        void SpeakTrick() => _voice.Say(TrickSpeech());

        string TrickSpeech()
        {
            var t = RumorAnatomy.Techniques[_sel % RumorAnatomy.Techniques.Count];
            if (!_p.Techniques.Contains(t.Id)) return $"{t.Name}. 아직 짚어 보지 않은 수법. {TrickHint}";
            var (post, mark) = RumorAnatomy.Example(t.Id, _p.Posts);
            return $"{t.Name}. {t.What} 스스로 묻기: {t.Ask}" + (post != null ? $" 이야기 속 예: {mark.Phrase}, {post.Where}." : "");
        }
    }

    // =====================================================================================================
    // 연무동 지도와 사람들
    // =====================================================================================================
    public class TownScreen : UiScreen
    {
        public const float W = 1760, H = 1000;
        const float Pad = 28, Gap = 20, MapW = 900, MapH = 760, Px = 1.1f;

        ArchiveProgress _p;
        string _chapter;
        int _sel;
        MapProjector _proj;
        RectTransform _ring, _list;
        ScrollRect _scroll;
        readonly List<(Image img, Color c)> _rows = new();
        readonly HomePrepVoice _voice = new();

        public static async Task Open(ArchiveProgress p, string chapter = null)
        {
            await Show<TownScreen>(s => { s._p = p ?? new ArchiveProgress(); s._chapter = chapter; }, W, H);
        }

        /// <summary>Mid-run, a neighbour the story has not reached yet stays unnamed (no spoiler of the chapters ahead).</summary>
        bool Hidden(Resident r) => !_p.Residents.ContainsKey(r.Id) && Archive.Ahead(r.Ch, _chapter);

        protected override object EscapeResult() => "close";

        static Color KindColor(string kind) => kind switch
        {
            "home" => Terminal.Sky, "shelter" => Terminal.Emerald, "water" => Terminal.Hex("#38BDF8"), "hill" => Terminal.Hex("#84CC16"),
            "road" => Terminal.Red, "work" => Terminal.Hex("#C084FC"), _ => Terminal.Amber,
        };

        protected override void Build()
        {
            var body = Terminal.Frame(Window, "연무동 지도와 사람들", "가상의 동네 · 지난 이야기에 따라 바뀝니다", ArchiveUi.Tone);
            float bw = W - Terminal.Inset * 2, bh = H - Terminal.Inset * 2 - Terminal.HeaderH - 2;
            const float top = 20;

            // ---- the map: the town as the route map draws it (no labels), then the archive's pins ----
            var frame = UiKit.Box("MapFrame", body, Terminal.Tint(ArchiveUi.Tone, 0.35f)).rectTransform;
            UiKit.At(frame, Pad - 1, top - 1, MapW + 2, MapH + 2);
            var map = UiKit.Box("Map", body, Terminal.Plate).rectTransform;
            UiKit.At(map, Pad, top, MapW, MapH);
            map.gameObject.AddComponent<RectMask2D>();
            _proj = MapProjector.Fit(MapW, MapH);
            var baseLayer = UiKit.Rect("Base", map); UiKit.At(baseLayer, 0, 0, MapW, MapH);
            MapPainter.Paint(baseLayer, RoutemapLogic.BaseLayer(_proj, Array.Empty<string>(), Px, labels: false));
            var pins = UiKit.Rect("Pins", map); UiKit.At(pins, 0, 0, MapW, MapH);
            _ring = UiKit.Rect("Ring", pins);
            var ringImg = MapPainter.Disc("RingDisc", _ring, Terminal.Tint(Terminal.Ink, 0.22f));
            UiKit.Fill(ringImg.rectTransform);
            for (int i = 0; i < Archive.Pins.Count; i++) Pin(pins, Archive.Pins[i], i + 1);
            var north = UiKit.LabelPx("North", map, "▲ 북", Readability.Meta, ArchiveUi.Muted, TextAnchor.MiddleRight, FontStyle.Bold);
            float nw = Mathf.Ceil(north.preferredWidth) + 4;
            UiKit.At(north.rectTransform, MapW - 14 - nw, 10, nw, MenuBits.LineH(Readability.Meta));

            // ---- the residents: heading, a short lead, then the list ----
            float lx = Pad + MapW + Gap, lw = bw - lx - Pad;
            float hh = MenuBits.LineH(26);
            UiKit.At(UiKit.LabelPx("Head", body, "연무동 사람들", 26, Terminal.Ink, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform, lx, top, lw, hh);
            var sub = UiKit.LabelPx("Sub", body, "가상의 인물입니다. 아래 줄은 그 이웃을 가장 최근에 만난 내 이야기에서 일어난 일입니다.", Readability.Small, ArchiveUi.Muted);
            float sh = MenuBits.HeightAt(sub, lw);
            UiKit.At(sub.rectTransform, lx, top + hh + 6, lw, sh);
            float listY = top + hh + 6 + sh + 16;
            _list = DebriefUi.Scroll(body, lx, listY, lw, top + MapH - listY, out _scroll, 10);
            _list.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 16, 4, 12); // room for the scrollbar
            ScrollCue.Attach(_scroll, Terminal.Bg, 48, 2);
            for (int i = 0; i < Archive.Residents.Count; i++) Row(Archive.Residents[i], i);

            // ---- footer: how the map and list go together, and 닫기 ----
            float btnH = Mathf.Max(52, MenuBits.LineH(23) + 16), fw = bw - Pad * 2 - 240 - 32;
            var legend = UiKit.LabelPx("Legend", body, "사람을 누르거나 ↑↓로 고르면 그 사람이 있는 곳이 지도에서 밝아집니다. 뒷산 산책로는 지도 위쪽 바깥입니다.", Readability.Meta, ArchiveUi.Muted, TextAnchor.MiddleLeft);
            float lh = MenuBits.HeightAt(legend, fw), footY = top + MapH + 20, footH = Mathf.Max(btnH, lh);
            UiKit.At(legend.rectTransform, Pad, footY + (footH - lh) / 2, fw, lh);
            var close = Terminal.Button(body, "닫기  ·  Esc", ArchiveUi.Tone, true);
            UiKit.At((RectTransform)close.transform, bw - Pad - 240, footY + (footH - btnH) / 2, 240, btnH);
            close.onClick.AddListener(() => Finish("close"));
            ArchiveUi.FitWindow(Window, body, Mathf.Max(footY + footH + 22, bh - 40));
            Select(0, speak: false);
            _voice.Say("연무동 지도와 사람들. " + string.Join(". ", Archive.Pins.Select(p => p.Label)));
        }

        (float x, float y) PinXY(MapPin pin)
        {
            var (x, y) = _proj.P(pin.X, pin.Z);
            if (pin.Edge) y = Mathf.Max(y, 34);
            return (Mathf.Clamp(x, 20, MapW - 20), Mathf.Clamp(y, 20, MapH - 20));
        }

        void Pin(RectTransform parent, MapPin pin, int no)
        {
            var (x, y) = PinXY(pin);
            Color c = KindColor(pin.Kind);
            if (pin.Edge)
            {
                var arrow = UiKit.Print("Arrow", parent, "▲", 20, c, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiKit.At(arrow.rectTransform, x - 14, y - 34, 28, 22);
            }
            var dot = MapPainter.Disc("Pin" + pin.Id, parent, c);
            UiKit.At(dot.rectTransform, x - 14, y - 14, 28, 28);
            // the pin's number is a numeral inside the 28 px disc (a print in the graphic); the name beside it is text
            UiKit.Fill(UiKit.Print("No", dot.transform, no.ToString(), 15, Terminal.Bg, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform);
            var t = UiKit.LabelPx("Label", parent, pin.Label, Readability.Meta, Terminal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            float tw = Mathf.Ceil(t.preferredWidth), ph = Mathf.Ceil(MenuBits.Sc(Readability.Meta) * 1.2f) + 8;
            bool below = pin.Side == "below", left = !below && (pin.Side == "left" || x + 22 + tw > MapW - 6);
            float lx = below ? Mathf.Clamp(x - tw / 2 - 4, 6, MapW - tw - 14) : left ? x - 22 - tw - 8 : x + 20;
            float ly = below ? y + 16 + ph / 2 : y;
            var pill = ScreenDecor.Rounded("Pill", parent, new Color(0.04f, 0.06f, 0.1f, 0.9f));
            UiKit.At(pill.rectTransform, lx - 4, ly - ph / 2, tw + 16, ph);
            UiKit.At(t.rectTransform, lx + 4, ly - ph / 2, tw + 4, ph);
            t.transform.SetAsLastSibling();
        }

        void Row(Resident r, int i)
        {
            var card = DebriefUi.Card(_list, Terminal.Plate, 22, 16, 6);
            var img = card.GetComponent<Image>(); HudTheme.Round(img); img.raycastTarget = true;
            var pin = Archive.Pin(r.Pin);
            string muted = Readability.InkMutedHex;
            if (Hidden(r))
            {
                UiKit.LabelPx("Name", card, $"<color={muted}>●</color> <b>아직 만나지 않은 이웃</b>", Readability.Button, ArchiveUi.Muted);
                UiKit.LabelPx("None", card, Archive.AheadHint.Replace("열립니다", "만납니다"), Readability.Small, ArchiveUi.Muted);
                AddRow(card, img, i);
                return;
            }
            string no = pin != null ? $"<color={Terminal.Rgb(KindColor(pin.Kind))}>●</color> " : "";
            UiKit.LabelPx("Name", card, $"{no}<b>{r.Name}</b>   {MenuBits.Sz(Readability.Meta)}<color={muted}>{r.Role}</color></size>", Readability.Button, Terminal.Ink);
            UiKit.LabelPx("Profile", card, r.Profile, 21, ArchiveUi.Muted);
            if (_p.Residents.TryGetValue(r.Id, out var lines) && lines.Count > 0)
                foreach (var l in lines) UiKit.LabelPx("Line", card, $"<color={Terminal.Rgb(ArchiveUi.Tone)}>▸</color> {l}", Readability.Body, Terminal.Ink);
            else UiKit.LabelPx("None", card, "아직 내 이야기에서 함께한 일이 없습니다.", Readability.Small, ArchiveUi.Muted);
            AddRow(card, img, i);
        }

        void AddRow(RectTransform card, Image img, int i)
        {
            var b = card.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.navigation = new Navigation { mode = Navigation.Mode.None };
            int k = i;
            b.onClick.AddListener(() => { UiSound.Play("tick"); Select(k); });
            _rows.Add((img, img.color));
            UiAppear.On(card.gameObject, 0.05f + i * 0.03f, slide: false);
        }

        void Select(int i, bool speak = true, bool reveal = false)
        {
            _sel = Mathf.Clamp(i, 0, Archive.Residents.Count - 1);
            for (int k = 0; k < _rows.Count; k++) _rows[k].img.color = k == _sel ? Terminal.PlateHi : _rows[k].c;
            var r = Archive.Residents[_sel];
            var pin = Hidden(r) ? null : Archive.Pin(r.Pin);
            // keyboard and pad: keep the chosen row in view (rows 7 and 8 sit below the fold); a click leaves the list where it is
            if (reveal) Reveal(_sel);
            if (pin != null)
            {
                var (x, y) = PinXY(pin);
                UiKit.At(_ring, x - 26, y - 26, 52, 52);
                _ring.gameObject.SetActive(true);
            }
            else _ring.gameObject.SetActive(false);
            if (speak)
            {
                if (Hidden(r)) { _voice.Say("아직 만나지 않은 이웃. " + Archive.AheadHint.Replace("열립니다", "만납니다")); return; }
                var lines = _p.Residents.TryGetValue(r.Id, out var l) ? string.Join(". ", l) : "아직 함께한 일이 없습니다";
                _voice.Say($"{r.Name}, {r.Role}. {r.Profile} {lines}");
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsTop || Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int move = 0;
            if (kb != null) move += (kb.downArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.upArrowKey.wasPressedThisFrame ? 1 : 0);
            if (gp != null)
            {
                if (gp.buttonEast.wasPressedThisFrame) { Finish("close"); return; }
                move += (gp.dpad.down.wasPressedThisFrame ? 1 : 0) - (gp.dpad.up.wasPressedThisFrame ? 1 : 0);
            }
            if (move != 0) Select(_sel + move, reveal: true);
        }

        /// <summary>Scrolls the list just enough to show the row whole (rows differ in height).</summary>
        void Reveal(int i)
        {
            if (!_scroll || i < 0 || i >= _rows.Count) return;
            var content = _scroll.content;
            var view = _scroll.viewport ? _scroll.viewport : (RectTransform)_scroll.transform;
            if (!content) return;
            Canvas.ForceUpdateCanvases();
            float viewH = view.rect.height, span = content.rect.height - viewH;
            if (span <= 0.5f) return;
            var corners = new Vector3[4];
            _rows[i].img.rectTransform.GetWorldCorners(corners);
            float top = content.rect.yMax - content.InverseTransformPoint(corners[1]).y;
            float bottom = content.rect.yMax - content.InverseTransformPoint(corners[0]).y;
            float off = (1f - _scroll.verticalNormalizedPosition) * span;
            if (top < off) off = top - 6;
            else if (bottom > off + viewH) off = bottom - viewH + 6;
            else return;
            _scroll.velocity = Vector2.zero;
            _scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(off / span);
        }
    }

    // =====================================================================================================
    // 훈련 달력
    // =====================================================================================================
    public class DrillCalendarScreen : UiScreen
    {
        public const float W = 1320, H = 700;
        /// <summary>Months a row: two rows of six, so each month's words have room at 20 px (twelve narrow columns did not).</summary>
        const int PerRow = 6;
        readonly HomePrepVoice _voice = new();

        public static async Task Open() { await Show<DrillCalendarScreen>(null, W, H); }

        protected override object EscapeResult() => "close";

        protected override void Build()
        {
            var body = Terminal.Frame(Window, "훈련 달력", "2026년 계획 · 날짜는 해마다 달라요", Terminal.Amber);
            float bw = W - Terminal.Inset * 2;
            const float pad = 34, gap = 10;

            // the footer first (its height is known), then the content scrolls in the space above it when it runs long
            float btnH = Mathf.Max(52, MenuBits.LineH(23) + 16), fw = bw - pad * 2 - 240 - 32;
            var facts = TerminalData.Facts;
            var src = ArchiveUi.Sources(facts, Archive.CalendarFacts);
            Text srcText = src != null ? UiKit.LabelPx("Source", body, src, Readability.Meta, ArchiveUi.Muted, TextAnchor.MiddleLeft) : null;
            float sh = srcText ? MenuBits.HeightAt(srcText, fw) : 0, footH = Mathf.Max(btnH, sh);

            // ---- the content column: the year in months, the facts, the note ----
            float colW = bw - pad * 2;
            var col = UiKit.Rect("Content", body); // measured here, then moved into the scroll view below
            UiKit.At(col, pad, 24, colW, 10);
            MenuBits.Stack(col, 14).childForceExpandWidth = false; // the fact lines keep their capped width

            var months = UiKit.Rect("Months", col);
            float cw = (bw - pad * 2 - gap * (PerRow - 1)) / PerRow;
            var cells = new List<(RectTransform rt, int row)>();
            for (int m = 1; m <= 12; m++)
            {
                var plan = Archive.DrillMonths.FirstOrDefault(d => d.Month == m);
                int slot = (m - 1) % PerRow, row = (m - 1) / PerRow;
                // 10~11월: one drill, one cell over both months (kept inside its row of six)
                int span = plan == null ? 1 : Mathf.Clamp(plan.Span, 1, Mathf.Min(13 - m, PerRow - slot));
                float w = cw * span + gap * (span - 1);
                Color tone = plan == null ? ArchiveUi.Muted : plan.Main ? Terminal.Amber : ArchiveUi.Tone;
                var cell = UiKit.Box("M" + m, months, plan == null ? Terminal.Plate : Terminal.Tint(tone, plan.Main ? 0.24f : 0.14f)); HudTheme.Round(cell);
                var rt = cell.rectTransform;
                UiKit.At(rt, slot * (cw + gap), 0, w, 10);
                var v = MenuBits.Stack(cell, 6, new RectOffset(10, 10, 16, 14), TextAnchor.UpperCenter);
                var bar = UiKit.Box("Top", rt, plan == null ? Terminal.Rule : tone).rectTransform;
                MenuBits.Float(bar); UiKit.At(bar, 0, 0, w, 4);
                string month = span > 1 ? $"{m}~{m + span - 1}월" : m + "월";
                UiKit.LabelPx("Month", rt, month, 26, plan == null ? ArchiveUi.Muted : Terminal.Ink, TextAnchor.UpperCenter, FontStyle.Bold);
                if (plan != null)
                {
                    UiKit.LabelPx("Label", rt, plan.Label, Readability.Small, Terminal.Ink, TextAnchor.UpperCenter, plan.Main ? FontStyle.Bold : FontStyle.Normal);
                    if (!string.IsNullOrEmpty(plan.Who))
                        UiKit.LabelPx("Who", rt, plan.Who, Readability.Meta, plan.Main ? Terminal.Amber : ArchiveUi.Soft, TextAnchor.UpperCenter, FontStyle.Bold);
                }
                cells.Add((rt, row));
                UiAppear.On(rt.gameObject, 0.03f * m, slide: false);
                m += span - 1;
            }
            // every cell in a row as tall as the tallest in it
            float[] rowH = { 0, 0 };
            foreach (var (rt, row) in cells) { LayoutRebuilder.ForceRebuildLayoutImmediate(rt); rowH[row] = Mathf.Max(rowH[row], Mathf.Ceil(LayoutUtility.GetPreferredHeight(rt)), 96); }
            foreach (var (rt, row) in cells)
            {
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, rowH[row]);
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -(row == 0 ? 0 : rowH[0] + gap));
            }
            MenuBits.Fixed(months, colW, rowH[0] + gap + rowH[1]);
            MenuBits.Gap(col, 8);

            float lineW = Mathf.Min(colW, Readability.LineWidth(MenuBits.Sc(Readability.Body), 44) + 38);
            foreach (var id in Archive.CalendarFacts)
            {
                var text = facts.Text(id);
                if (string.IsNullOrEmpty(text)) continue;
                var line = ArchiveUi.Mark(col, "Fact", text, Readability.Body, Terminal.Ink, id == "alert_levels" ? Terminal.Amber : ArchiveUi.Tone, id == "alert_levels" ? "siren" : "calendar");
                MenuBits.Fixed(line.transform.parent.GetComponent<RectTransform>(), w: lineW);
            }
            MenuBits.Gap(col, 4);
            var note = UiKit.Box("Note", col, Terminal.Tint(Terminal.Amber, 0.14f)); HudTheme.Round(note);
            MenuBits.Stack(note, 0, new RectOffset(20, 20, 14, 14));
            MenuBits.Fixed(note, w: colW);
            UiKit.LabelPx("T", note.transform, "<b>매년 행안부 공지 확인</b>   " + Archive.CalendarNote, 21, Terminal.Ink);

            // ---- the window takes the content's height (up to the screen); a taller content scrolls with a cue ----
            LayoutRebuilder.ForceRebuildLayoutImmediate(col);
            float contentH = Mathf.Ceil(LayoutUtility.GetPreferredHeight(col));
            float chrome = Terminal.Inset * 2 + Terminal.HeaderH + 2, footGap = 24;
            float bodyH = Mathf.Min(24 + contentH + footGap + footH + 22, 1010 - chrome);
            float viewH = bodyH - 24 - footGap - footH - 22;
            // the view's content column is 12 px narrower than the view and keeps 16 px for the scrollbar: the measured
            // column keeps its width inside it
            var view = ArchiveUi.Scroll(body, pad - 6, 24, colW + 28, viewH, Terminal.Bg, out _, 0);
            view.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 16, 0, 8);
            col.SetParent(view, false);

            float footY = bodyH - 22 - footH;
            if (srcText) UiKit.At(srcText.rectTransform, pad, footY + (footH - sh) / 2, fw, sh);
            var close = Terminal.Button(body, "닫기  ·  Esc", Terminal.Amber, true);
            UiKit.At((RectTransform)close.transform, bw - pad - 240, footY + (footH - btnH) / 2, 240, btnH);
            close.onClick.AddListener(() => Finish("close"));
            ArchiveUi.FitWindow(Window, body, bodyH);
            _voice.Say("훈련 달력. " + string.Join(". ", Archive.DrillMonths.Select(d => $"{(d.Span > 1 ? $"{d.Month}~{d.Month + d.Span - 1}" : d.Month.ToString())}월, {d.Label}, 대상 {d.Who}"))
                + ". " + string.Join(" ", Archive.CalendarFacts.Select(facts.Text).Where(t => !string.IsNullOrEmpty(t))) + " " + Archive.CalendarNote);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsTop || Time.unscaledTime - OpenedAt < 0.2f) return;
            var gp = Gamepad.current;
            if (gp != null && gp.buttonEast.wasPressedThisFrame) Finish("close");
        }
    }
}
