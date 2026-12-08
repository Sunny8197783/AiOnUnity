using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// The wall-calendar planner (original ui/planner.js), kept as a paper board: red calendar strip, the day, the time
    /// slots as tiles (지남 / 사용 preview), an optional hint, action cards on the left and the detail panel on the right
    /// (cost, slots left, what no longer fits, then '이 일을 한다' / '다시 고르기' once a card is chosen).
    /// Keys as the original: arrows move between cards, Enter/Space choose, Enter confirms (Tab or ←→ switch between the
    /// two confirm buttons), Esc goes back from a choice or closes with null. Rules live in <see cref="PlannerLogic"/>.
    /// </summary>
    public class PlannerScreen : UiScreen
    {
        // style.css planner colours (dim inks darkened to the readable paper dim, Readability.PaperDim)
        static readonly Color Paper = Hex("#f4f0e7"), Paper2 = Hex("#fffdf8"), PInk = Hex("#1c2326"), PDim = Hex("#556068");
        static readonly Color Strip = Hex("#b8312b"), UsedTile = Hex("#ddd7cb"), UsedText = Hex("#4f585d");
        static readonly Color PreviewBg = Hex("#ffe2a3"), PreviewLine = Hex("#c27a00"), HintBg = Hex("#fff4d6"), HintText = Hex("#4a3700");
        static readonly Color SelectedBg = Hex("#fff6df"), BlockedBg = Hex("#ece8df"), FocusLine = Hex("#0f7d72");
        static readonly Color LostBg = Hex("#fde8e6"), LostText = Hex("#6e1915"), NopeBg = Hex("#f6d2cf");
        static readonly Color OkInk = Hex("#0b6a61"), NoInk = Hex("#a3221d"), Eyebrow = Hex("#8a5208"), DetailInk = Hex("#2c373c");
        const string OkHex = "#0b6a61", NoHex = "#a3221d", DimHex = "#556068";

        // Readability pass: a wider, taller board (1800 x 1010), cards that grow with their text (layout groups), and the
        // header, slots, hint and body stacked by a vertical layout, so the 글자 크기 setting pushes down instead of overlapping.
        const float W = 1800, H = 1010, Pad = 40, CardW = 364, Gap = 14;
        const int CardPad = 16;
        const float TileW = 100, TileH = 92, TileStep = 112;

        PlannerLogic _p;
        RectTransform _tiles, _detail;
        ScrollRect _scroll;
        readonly List<CardView> _cards = new();
        int _shownDetail = -2; bool _shownConfirming;
        int _confirmFocus; // 0: 이 일을 한다, 1: 다시 고르기
        Button _confirmBtn, _backBtn;
        int _nope = -1; float _nopeUntil;

        sealed class CardView { public Image Bg; public Outline Line; public Text Title, Desc, Status; }

        static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }

        /// <summary>planner({ day, slots: { total, used }, actions: [{ id, label, desc, cost, done, disabled, reason, icon }], hint }) -> actionId | null</summary>
        public static async Task<JToken> Open(JObject options)
        {
            var logic = PlannerLogic.Parse(options);
            var r = await Show<PlannerScreen>(s => s._p = logic, W, H);
            return r as JToken;
        }

        /// <summary>Adds the planner screen to the story host.</summary>
        public static void Register(AiOn.Story.UnityStoryHost host)
        {
            host.Screens["planner"] = Open;
        }

        // ---------- layout ----------

        protected override void Build()
        {
            var board = UiKit.Box("Board", Window, Paper).rectTransform;
            UiKit.Fill(board);
            // the calendar's paper: a faint grain over the flat colour, and its tear-off strip's punched holes
            // (competition polish, minigames-b), and tactile cards and buttons
            var grain = ScreenDecor.Raw("Grain", board, AiOn.UI.Studio.StudioTextures.Plaster, new Color(0.55f, 0.5f, 0.42f, 0.12f));
            UiKit.Fill((RectTransform)grain.transform);
            grain.uvRect = new Rect(0, 0, W / 420f, H / 420f);
            grain.raycastTarget = false;
            UiKit.At(UiKit.Box("Strip", board, Strip).rectTransform, 0, 0, W, 16);
            for (int k = 0; k < 14; k++)
                UiKit.At(MapPainter.Disc("Hole", board, Hex("#3b1210")).rectTransform, 60 + k * ((W - 120) / 13f) - 5, 3, 10, 10);
            AiOn.UI.Polish.PressFeelAuto.On(Window);

            var close = UiKit.ButtonPx("Close", board, "닫기", Readability.Button, new Color(0, 0, 0, 0.07f), PInk);
            UiKit.At((RectTransform)close.transform, W - Pad - 150, 30, 150, 56);
            close.onClick.AddListener(() => Finish(null));

            // the page: header, slot tiles, hint and the two-column body, top to bottom
            var page = UiKit.Rect("Page", board);
            UiKit.Fill(page);
            page.offsetMin = new Vector2(Pad, 30); page.offsetMax = new Vector2(-Pad, -32);
            var pv = page.gameObject.AddComponent<VerticalLayoutGroup>();
            pv.spacing = 16;
            pv.childControlWidth = true; pv.childForceExpandWidth = true; pv.childControlHeight = true; pv.childForceExpandHeight = false;

            var head = UiKit.Rect("Head", page);
            var hv = head.gameObject.AddComponent<VerticalLayoutGroup>();
            hv.spacing = 4; hv.padding = new RectOffset(0, 190, 0, 0); // clear of 닫기
            hv.childControlWidth = true; hv.childForceExpandWidth = true; hv.childControlHeight = true; hv.childForceExpandHeight = false;
            UiKit.LabelPx("Eyebrow", head, "준비 계획표", Readability.Small, Eyebrow, style: FontStyle.Bold);
            UiKit.LabelPx("Day", head, _p.Day, Readability.Title, PInk, style: FontStyle.Bold);
            UiKit.LabelPx("Sub", head,
                $"남은 칸 <color=#b8312b><b><size={Sz(28)}>{PlannerLogic.JsNum(_p.Left)}</size></b></color> / {PlannerLogic.JsNum(_p.Total)} · 모든 일을 다 할 수는 없습니다.",
                Readability.Body, PDim);

            _tiles = UiKit.Rect("Slots", page);
            UiKit.Height(_tiles, TileH + 4);

            if (_p.Hint != "")
            {
                var hint = UiKit.Box("Hint", page, HintBg);
                hint.gameObject.AddComponent<Outline>().effectColor = Hex("#ecd08a");
                var hl = hint.gameObject.AddComponent<VerticalLayoutGroup>();
                hl.padding = new RectOffset(22, 22, 12, 13);
                hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true; hl.childForceExpandHeight = false;
                UiKit.LabelPx("Text", hint.transform, "※  " + _p.Hint, Readability.Body, HintText);
            }

            var body = UiKit.Rect("Body", page);
            var ble = body.gameObject.AddComponent<LayoutElement>();
            ble.flexibleHeight = 1; ble.minHeight = 200;
            var bh = body.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.spacing = 28;
            bh.childControlWidth = true; bh.childForceExpandWidth = false; bh.childControlHeight = true; bh.childForceExpandHeight = true;

            // Cards (left): three per row in a scrolling list; each row is as tall as its tallest card.
            float gridW = CardW * 3 + Gap * 2 + 12; // the list's content is inset 6 px each side
            var gridBox = UiKit.Rect("Grid", body);
            var gle = gridBox.gameObject.AddComponent<LayoutElement>();
            gle.minWidth = gle.preferredWidth = gridW; gle.flexibleWidth = 0;
            var content = UiKit.ScrollList("Cards", gridBox, Gap);
            _scroll = content.parent.GetComponent<ScrollRect>();
            var view = content.parent.GetComponent<Image>();
            view.color = new Color(0, 0, 0, 0.0f);
            Hover.On(view.gameObject, null, () => { _p.Leave(); Render(); });
            RectTransform row = null;
            for (int i = 0; i < _p.Actions.Count; i++)
            {
                if (i % 3 == 0)
                {
                    row = UiKit.Rect("Row", content);
                    var rh = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                    rh.spacing = Gap; rh.childAlignment = TextAnchor.UpperLeft;
                    rh.childControlWidth = true; rh.childForceExpandWidth = false; rh.childControlHeight = true; rh.childForceExpandHeight = true;
                }
                _cards.Add(Card(row, i));
            }

            // Detail (right): scrolls when a long choice and the 글자 크기 setting need more than the panel
            var detail = UiKit.Box("Detail", body, Paper2).rectTransform;
            detail.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            detail.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.12f);
            _detail = UiKit.ScrollList("Body", detail, 16);
            _detail.parent.GetComponent<Image>().color = new Color(0, 0, 0, 0f);
            _detail.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(24, 24, 26, 26);

            Render();
        }

        CardView Card(RectTransform row, int i)
        {
            var a = _p.Actions[i];
            var bg = UiKit.Box("Card_" + i, row, Paper2, raycast: true);
            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = CardW; le.flexibleWidth = 0;
            var line = bg.gameObject.AddComponent<Outline>();
            line.effectDistance = new Vector2(2, -2);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => Choose(i));
            Hover.On(bg.gameObject, () => { _p.Hover(i); Render(); }, null);
            var v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(CardPad, CardPad, CardPad, CardPad + 2);
            v.spacing = 6;
            v.childControlWidth = true; v.childForceExpandWidth = true; v.childControlHeight = true; v.childForceExpandHeight = false;

            // head: icon, the action's name, its cost chip
            var head = UiKit.Rect("Head", bg.transform);
            var h = head.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10; h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = true; h.childForceExpandWidth = false; h.childControlHeight = true; h.childForceExpandHeight = false;
            var icon = UiKit.Icon("Icon", head, a.Icon != "" ? a.Icon : "•", 28, PInk, TextAnchor.UpperCenter);
            var ile = icon.gameObject.AddComponent<LayoutElement>();
            ile.minWidth = ile.preferredWidth = 34; ile.minHeight = ile.preferredHeight = 34;
            var title = UiKit.LabelPx("Title", head, "", Readability.Button, PInk, style: FontStyle.Bold);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var cost = UiKit.Box("Cost", head, PInk);
            var cle = cost.gameObject.AddComponent<LayoutElement>();
            cle.minWidth = cle.preferredWidth = 76; cle.minHeight = cle.preferredHeight = 36;
            UiKit.Fill(UiKit.LabelPx("Text", cost.transform, PlannerLogic.CostText(a), Readability.Small, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform);

            var desc = UiKit.LabelPx("Desc", bg.transform, "", 21, PDim);
            var status = UiKit.LabelPx("Status", bg.transform, "", Readability.Small, PInk, style: FontStyle.Bold);
            status.gameObject.SetActive(false);
            return new CardView { Bg = bg, Line = line, Title = title, Desc = desc, Status = status };
        }

        /// <summary>A rich-text size tag at the 글자 크기 setting (tags are absolute; the scaler only rescales fontSize).</summary>
        static int Sz(int px) => AiOn.Settings.SettingsMath.Scaled(px, TextScaler.Scale);

        // ---------- render ----------

        void Render()
        {
            // slot tiles
            Clear(_tiles);
            var slots = _p.Slots();
            for (int n = 0; n < slots.Count; n++)
            {
                var s = slots[n];
                var tile = UiKit.Box("Slot", _tiles, s.Used ? UsedTile : s.Preview ? PreviewBg : Paper2);
                UiKit.At(tile.rectTransform, n * TileStep, 0, TileW, TileH);
                var o = tile.gameObject.AddComponent<Outline>();
                o.effectColor = s.Preview ? PreviewLine : new Color(0, 0, 0, s.Used ? 0.1f : 0.22f);
                o.effectDistance = new Vector2(2, -2);
                var fg = s.Used ? UsedText : PInk;
                UiKit.At(UiKit.LabelPx("No", tile.transform, $"<b>{s.No}</b>", 26, fg, TextAnchor.MiddleCenter).rectTransform, 0, 6, TileW, 48);
                UiKit.At(UiKit.LabelPx("State", tile.transform, s.State, Readability.Meta, s.Used ? UsedText : PDim, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0, 54, TileW, 34);
            }

            // cards (built once: only their look changes, so the pointer is never lost)
            for (int i = 0; i < _cards.Count; i++)
            {
                var a = _p.Actions[i];
                var c = _cards[i];
                bool sel = i == _p.Selected, focus = i == _p.Focus && _p.Selected < 0;
                bool nope = i == _nope && Time.unscaledTime < _nopeUntil;
                c.Bg.color = nope ? NopeBg : sel ? SelectedBg : a.Blocked ? BlockedBg : Paper2;
                c.Line.effectColor = sel ? PreviewLine : focus ? FocusLine : new Color(0, 0, 0, 0.12f);
                c.Line.effectDistance = sel || focus ? new Vector2(3, -3) : new Vector2(1, -1);
                c.Title.color = a.Blocked ? PDim : PInk;
                Readability.SetExact(c.Title, a.Label);
                Readability.SetExact(c.Desc, a.Desc);
                var status = PlannerLogic.CardStatus(a);
                if (status == null) { if (c.Status.gameObject.activeSelf) c.Status.gameObject.SetActive(false); }
                else
                {
                    c.Status.color = status.Value.ok ? OkInk : NoInk;
                    Readability.SetExact(c.Status, $"{(status.Value.ok ? "✓" : "✕")} {status.Value.text}");
                    if (!c.Status.gameObject.activeSelf) c.Status.gameObject.SetActive(true);
                }
            }

            if (_p.DetailIndex != _shownDetail || _p.Confirming != _shownConfirming) Detail();
            else FocusConfirm();
        }

        void Detail()
        {
            _shownDetail = _p.DetailIndex; _shownConfirming = _p.Confirming;
            _confirmBtn = _backBtn = null;
            Clear(_detail);
            var col = _detail; // the detail's scrolling column
            if (_p.DetailIndex < 0) { Para(col, PlannerLogic.Placeholder, Readability.Body, PDim); return; }

            var a = _p.Actions[_p.DetailIndex];
            Para(col, $"<b>{(a.Icon != "" && !UiKit.Emoji(a.Icon) ? a.Icon + " " : "")}{a.Label}</b>", Readability.Heading, PInk);
            Para(col, a.Desc, Readability.Button, DetailInk);
            if (a.Blocked)
            {
                Para(col, $"<b><color={NoHex}>✕ {PlannerLogic.BlockedText(a)}</color></b>", Readability.Body, PInk);
                return;
            }
            Para(col, $"<color={DimHex}>드는 시간</color>    <b>{PlannerLogic.CostText(a)}</b>\n<color={DimHex}>남는 칸</color>       <b>{_p.AfterText(a)}</b>", Readability.Body, PInk);
            var lost = _p.Lost(a);
            if (lost.Count > 0)
            {
                var box = UiKit.Box("Lost", col, LostBg);
                var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
                v.padding = new RectOffset(20, 20, 14, 16);
                v.childControlWidth = true; v.childForceExpandWidth = true; v.childControlHeight = true; v.childForceExpandHeight = false;
                var lines = "<b>이걸 하면 못 하게 되는 일</b>";
                foreach (var b in lost) lines += "\n  · " + b.Label;
                UiKit.LabelPx("Text", box.transform, lines, 21, LostText);
            }
            if (_p.Confirming)
            {
                // the two answers stacked full width: the primary on top, room for 글자 크기 아주 크게
                UiKit.Height(UiKit.Rect("Gap", col), 4);
                _confirmBtn = Action(col, "✓ 이 일을 한다", true, () => Finish(_p.Confirm()), 0, 0, 240, 60);
                UiKit.Height(_confirmBtn, 60);
                _backBtn = UiKit.ButtonPx("Back", col, "다시 고르기", Readability.Button, new Color(0, 0, 0, 0.07f), PInk);
                UiKit.Height(_backBtn, 56);
                _backBtn.onClick.AddListener(Back);
                _confirmFocus = 0;
                FocusConfirm();
            }
        }

        void FocusConfirm()
        {
            if (_confirmBtn == null || _backBtn == null) return;
            SetLine(_confirmBtn.gameObject, _confirmFocus == 0);
            SetLine(_backBtn.gameObject, _confirmFocus == 1);
        }

        static void SetLine(GameObject go, bool on)
        {
            var o = go.GetComponent<Outline>();
            if (o == null) o = go.AddComponent<Outline>();
            o.effectColor = FocusLine; o.effectDistance = new Vector2(3, -3); o.enabled = on;
        }

        static void Para(RectTransform col, string text, int size, Color color) => UiKit.LabelPx("P", col, text, size, color);

        // ---------- actions ----------

        void Choose(int i)
        {
            if (!_p.Choose(i)) { _nope = i; _nopeUntil = Time.unscaledTime + 0.35f; }
            else _confirmFocus = 0; // the original re-renders the detail and focuses 이 일을 한다 on every choice
            Render();
        }

        void Back() { _p.Back(); Render(); }

        protected override void Update()
        {
            base.Update(); // EscapeResult is null: Esc is handled here (back first, then close with null)
            // Keys are handled here only: no uGUI selection, so Enter/Space/arrows never also 'submit' or move a Button.
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject) EventSystem.current.SetSelectedGameObject(null);
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            if (_nope >= 0 && Time.unscaledTime >= _nopeUntil) { _nope = -1; Render(); }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_p.Escape()) Finish(null); else Render();
                return;
            }
            bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            if (_p.Selected >= 0)
            {
                if (kb.tabKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                { _confirmFocus = 1 - _confirmFocus; FocusConfirm(); }
                else if (enter) { if (_confirmFocus == 0) Finish(_p.Confirm()); else Back(); }
                return;
            }
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            // Tab / Shift+Tab walk the cards as browser focus does (the 닫기 button is not a stop here: mouse or Esc).
            int step = kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || (kb.tabKey.wasPressedThisFrame && !shift) ? 1
                : kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || (kb.tabKey.wasPressedThisFrame && shift) ? -1 : 0;
            if (step != 0) { _p.Step(step); KeepVisible(_p.Focus); Render(); }
            else if (enter && _p.Focus >= 0) Choose(_p.Focus);
        }

        /// <summary>
        /// More rows of cards than the list shows (scenario packs add rows after the eight built-in actions, and 글자 크기
        /// makes cards taller): the keyboard focus scrolls its card's row into view. A list that fits never moves.
        /// </summary>
        void KeepVisible(int i)
        {
            if (_scroll == null || i < 0 || i >= _cards.Count) return;
            var content = _scroll.content;
            var view = _scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform;
            float h = view.rect.height, total = content.rect.height;
            if (total <= h + 0.5f) return;
            var row = (RectTransform)_cards[i].Bg.transform.parent;
            var corners = new Vector3[4];
            row.GetWorldCorners(corners); // 0 bottom-left, 1 top-left
            float top = -content.InverseTransformPoint(corners[1]).y - 6, bottom = -content.InverseTransformPoint(corners[0]).y + 6;
            float y = content.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + h) y = bottom - h;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0, total - h));
        }

        /// <summary>Pointer enter/exit callbacks for a UI object (mouseenter / mouseleave of the original).</summary>
        sealed class Hover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            Action _enter, _exit;
            public static void On(GameObject go, Action enter, Action exit)
            {
                var h = go.AddComponent<Hover>();
                h._enter = enter; h._exit = exit;
            }
            public void OnPointerEnter(PointerEventData e) => _enter?.Invoke();
            public void OnPointerExit(PointerEventData e) => _exit?.Invoke();
        }
    }
}
