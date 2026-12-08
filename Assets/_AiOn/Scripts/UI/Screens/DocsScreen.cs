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
    /// The emergency contact card (original ui/docs.js): on the left the ladder help, the fields to tick ('카드에 적을 것')
    /// and where the card is kept ('카드를 둘 곳'); on the right a desk with the paper card (what is written) and the dead
    /// phone (what is lost when the battery is gone). Keys as the original footer: Tab move · Space 적기/지우기 · ↑↓ 보관
    /// 장소 · Esc 닫기 (Enter also presses the focused 카드 다 썼다). Esc and the button both return the card.
    /// State lives in <see cref="DocsLogic"/>.
    /// </summary>
    public class DocsScreen : UiScreen
    {
        static readonly Color Card = new(1, 1, 1, 0.04f), Muted = Readability.InkMuted, Desk = Hex("#5a3f28"), PaperBg = Hex("#fbf8f0");
        static readonly Color PaperLine = Hex("#dfe6ee"), FocusLine = Hex("#f2b33d"), RecLine = new(0.24f, 0.78f, 0.71f, 0.25f);
        /// <summary>The pen on the paper card, and the printed labels (no lighter than #556068 on paper).</summary>
        static readonly Color Pen = Hex("#1f3d7a");

        const float W = 1720, H = 1000, LeftW = 800;

        DocsLogic _d;
        Button _hintBtn;
        RectTransform _helpBody, _fieldContent, _fieldView, _paperRows;
        float _paperRoom;
        readonly List<(Image bg, Outline line, Text box)> _fields = new();
        readonly List<(Image bg, Outline line, Text dot, string key)> _wheres = new();
        Outline _doneLine;
        Text _phoneText, _phoneOnly, _status;

        static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }

        /// <summary>docs({ mode, fields: [{ id, label, value, why, recommended }], carry }) -> { card: { id: value }, where }</summary>
        public static async Task<JToken> Open(JObject options)
        {
            var logic = DocsLogic.Parse(options);
            var r = await Show<DocsScreen>(s => s._d = logic, W, H);
            return r as JToken ?? logic.Result();
        }

        /// <summary>Adds the docs screen to the story host.</summary>
        public static void Register(AiOn.Story.UnityStoryHost host)
        {
            host.Screens["docs"] = Open;
        }

        protected override object EscapeResult() => _d?.Result();

        // ---------- layout ----------

        protected override void Build()
        {
            float top = MenuBits.Header(Window, "서류·연락처 정리", "비상연락카드", w: 1200) + 22;
            var chip = _d.ModeChip;
            if (chip != null)
            {
                var c = _d.Mode == "guided" ? UiKit.Teal : _d.Mode == "hint" ? UiKit.Amber : Muted;
                var box = UiKit.Box("Mode", Window, new Color(c.r, c.g, c.b, 0.14f)).rectTransform;
                var ct = UiKit.LabelPx("Text", box, chip, Readability.Small, c, TextAnchor.MiddleCenter);
                UiKit.Fill(ct.rectTransform);
                float cw = Mathf.Max(150, Mathf.Ceil(ct.preferredWidth) + 36), chh = MenuBits.LineH(Readability.Small) + 14;
                UiKit.At(box, W - 40 - cw, 34, cw, chh);
            }

            // ----- footer (bottom up): the status and key lines on the left, 카드 다 썼다 on the right -----
            float btnH = Mathf.Max(60, MenuBits.LineH(Readability.Button) + 18);
            float statusH = MenuBits.LineH(21), keysH = MenuBits.LineH(Readability.Meta);
            float footH = Mathf.Max(btnH, statusH + 6 + keysH), footY = H - 32 - footH, bottom = footY - 20;
            float footW = W - 40 - 250 - 40 - 40;
            _status = MenuBits.LabelPx(Window, "Status", "", 21, UiKit.Teal, 40, footY, footW, statusH);
            MenuBits.LabelPx(Window, "Keys", DocsLogic.Keys, Readability.Meta, UiKit.Dim, 40, footY + statusH + 6, footW, keysH);
            var done = Action(Window, "카드 다 썼다", true, () => Finish(_d.Result()), W - 40 - 250, footY + (footH - btnH) / 2, 250, btnH);
            _doneLine = done.gameObject.AddComponent<Outline>();
            _doneLine.effectColor = FocusLine; _doneLine.effectDistance = new Vector2(3, -3);

            // ----- left: help, fields, where -----
            float y = top;
            if (_d.HasHintButton)
            {
                _hintBtn = UiKit.ButtonPx("Hint", Window, _d.HintButtonText, Readability.Button, new Color(1, 1, 1, 0.08f), UiKit.Ink);
                float hw = Mathf.Max(160, Mathf.Max(MenuBits.Measure("힌트 보기", MenuBits.Sc(Readability.Button)), MenuBits.Measure("힌트 닫기", MenuBits.Sc(Readability.Button))) + 44);
                float hh = MenuBits.LineH(Readability.Button) + 18;
                UiKit.At((RectTransform)_hintBtn.transform, 40, y, hw, hh);
                _hintBtn.onClick.AddListener(() => { _d.FocusOn(DocsStop.Hint, 0); _d.ToggleHelp(); Render(); });
                y += hh + 10;
            }
            if (_d.HasHelp)
            {
                _helpBody = UiKit.Box("Help", Window, new Color(0.24f, 0.78f, 0.71f, 0.08f)).rectTransform;
                var lines = DocsLogic.HelpText + (_d.Mode == "hint" ? $"\n<color={Readability.InkMutedHex}>" + DocsLogic.HelpHintText + "</color>" : "");
                var ht = UiKit.LabelPx("Text", _helpBody, lines, 21, UiKit.Ink);
                UiKit.Fill(ht.rectTransform, 18, 12);
                float helpH = MenuBits.HeightAt(ht, LeftW - 36) + 24;
                UiKit.At(_helpBody, 40, y, LeftW, helpH);
                y += helpH + 16;
            }

            // where the card is kept: rows as tall as their text, stacked up from the footer
            var opts = _d.WhereOptions;
            var whereRows = new List<(Image bg, Outline line, Text dot, string key, float h)>();
            foreach (var key in opts) whereRows.Add(WhereRow(key));
            float headH = MenuBits.LineH(Readability.Button), whereH = 0;
            foreach (var w in whereRows) whereH += w.h + 8;
            float whereTop = opts.Count > 0 ? bottom - headH - 10 - whereH : bottom;

            MenuBits.LabelPx(Window, "FieldsHead", "<b>카드에 적을 것</b>", Readability.Button, UiKit.Ink, 40, y, LeftW, headH);
            var list = UiKit.Rect("Fields", Window);
            UiKit.At(list, 40, y + headH + 10, LeftW, whereTop - (y + headH + 10) - 18);
            _fieldContent = UiKit.ScrollList("List", list, 8);
            _fieldContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 16, 6, 10); // room for the scrollbar
            _fieldView = (RectTransform)_fieldContent.parent;
            ScrollCue.Attach(_fieldView.GetComponent<ScrollRect>(), ScreenDecor.Over(UiKit.Panel, Color.black, 0.18f), 48, 2);
            for (int i = 0; i < _d.Fields.Count; i++) _fields.Add(FieldRow(i));

            if (opts.Count > 0)
            {
                MenuBits.LabelPx(Window, "WhereHead", "<b>카드를 둘 곳</b>", Readability.Button, UiKit.Ink, 40, whereTop, LeftW, headH);
                float wy = whereTop + headH + 10;
                foreach (var w in whereRows)
                {
                    UiKit.At(w.bg.rectTransform, 40, wy, LeftW, w.h);
                    _wheres.Add((w.bg, w.line, w.dot, w.key));
                    wy += w.h + 8;
                }
            }

            // ----- right: the desk with the paper and the dead phone -----
            float dx = 40 + LeftW + 40, dw = W - dx - 40, deskH = bottom - top;
            var desk = UiKit.Box("Desk", Window, Desk).rectTransform;
            UiKit.At(desk, dx, top, dw, deskH);
            for (int i = 0; i < 24; i++) // wood grain stripes
                UiKit.At(UiKit.Box("Grain", desk, new Color(0, 0, 0, i % 3 == 0 ? 0.08f : 0.03f)).rectTransform, i * dw / 24f, 0, 6, deskH);

            float phoneH = Mathf.Max(176, 16 + MenuBits.LineH(21) + MenuBits.LineH(Readability.Meta) + 12 + MenuBits.LineH(Readability.Small, 2) + 16);
            float paperH = deskH - 24 - 26 - phoneH - 24;
            var paper = UiKit.Box("Paper", desk, PaperBg).rectTransform;
            UiKit.At(paper, 24, 24, dw - 48, paperH);
            paper.localRotation = Quaternion.Euler(0, 0, 1.2f); // CSS rotate(-1.2deg): y is flipped
            var shadow = paper.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.4f); shadow.effectDistance = new Vector2(0, -10);
            float headPx = MenuBits.LineH(28), subPx = MenuBits.LineH(Readability.Meta), rowsTop = 18 + headPx + 4 + subPx + 18;
            float pitch = Mathf.Ceil(MenuBits.Sc(22) * Readability.LineHeightEm) + 6; // ruled like the handwritten rows
            for (float ly = rowsTop + pitch - 3; ly < paperH - 8; ly += pitch)
                UiKit.At(UiKit.Box("Line", paper, PaperLine).rectTransform, 0, ly, dw - 48, 1);
            MenuBits.LabelPx(paper, "Head", "<b>비상연락카드</b>", 28, Hex("#b3261e"), 22, 18, dw - 92, headPx);
            MenuBits.LabelPx(paper, "Sub", "지갑 크기 종이 한 장 · 볼펜으로", Readability.Meta, Readability.PaperDim, 22, 18 + headPx + 4, dw - 92, subPx);
            var rowsBox = UiKit.Rect("RowsBox", paper);
            _paperRoom = paperH - rowsTop - 14;
            UiKit.At(rowsBox, 22, rowsTop, dw - 92, _paperRoom);
            _paperRows = UiKit.Column(UiKit.Rect("Rows", rowsBox), 6);
            _paperRows.anchorMin = new Vector2(0, 1); _paperRows.anchorMax = new Vector2(1, 1); _paperRows.pivot = new Vector2(0, 1);
            _paperRows.offsetMin = _paperRows.offsetMax = Vector2.zero;

            var phone = UiKit.Box("DeadPhone", desk, new Color(0.04f, 0.05f, 0.055f, 0.82f)).rectTransform;
            UiKit.At(phone, 24, deskH - 24 - phoneH, dw - 48, phoneH);
            var ico = UiKit.Box("Icon", phone, Hex("#4a4f55")).rectTransform;
            UiKit.At(ico, 18, 18, 44, 74);
            var screen = UiKit.Box("Screen", ico, Hex("#050607")).rectTransform;
            UiKit.Fill(screen, 3, 3);
            UiKit.Fill(UiKit.Print("Pct", screen, "<b>0%</b>", Readability.PrintFloor, UiKit.Red, TextAnchor.MiddleCenter).rectTransform); // a numeral on the tiny phone screen
            float tx = 80, tw = dw - 48 - tx - 18, countH = MenuBits.LineH(21) + MenuBits.LineH(Readability.Meta) + 4;
            _phoneText = MenuBits.LabelPx(phone, "Count", "", 21, UiKit.Ink, tx, 16, tw, countH);
            _phoneOnly = MenuBits.LabelPx(phone, "Only", "", Readability.Small, Hex("#ffb0b2"), tx, 16 + countH + 12, tw, phoneH - 16 - countH - 12 - 14);

            _d.InitFocus();
            Render();
        }

        (Image, Outline, Text) FieldRow(int i)
        {
            var f = _d.Fields[i];
            var bg = UiKit.Box("Field_" + f.Id, _fieldContent, Card, raycast: true);
            var line = bg.gameObject.AddComponent<Outline>();
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => { _d.FocusOn(DocsStop.Field, i); Say(_d.Toggle(i)); Render(); });
            var v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            float box = Mathf.Max(26, MenuBits.Sc(Readability.Meta) + 10);
            v.padding = new RectOffset(Mathf.CeilToInt(box) + 34, 18, 14, 14);
            v.childControlWidth = true; v.childForceExpandWidth = true; v.childControlHeight = true; v.childForceExpandHeight = false;

            // the name (23, bold) with its 권장 badge, then what is written (20, muted) and why it matters (20)
            var text = $"<b>{f.Label}</b>" + (_d.ShowBadge(f) ? $"  {MenuBits.Sz(Readability.Meta)}<color=#8fe6da>★ 권장</color></size>" : "") +
                $"\n{MenuBits.Sz(Readability.Small)}<color={Readability.InkMutedHex}>{f.Value}</color></size>" + (_d.ShowWhy(f) ? $"\n{MenuBits.Sz(Readability.Small)}<color=#c9d4da>{f.Why}</color></size>" : "");
            UiKit.LabelPx("Text", bg.transform, text, 23, UiKit.Ink);

            var check = UiKit.Box("Check", bg.transform, new Color(1, 1, 1, 0.1f));
            check.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UiKit.At(check.rectTransform, 18, 14 + Mathf.Max(0, (MenuBits.Sc(23) * Readability.LineHeightEm - box) / 2), box, box);
            var mark = UiKit.LabelPx("Mark", check.transform, "", Readability.Meta, new Color(0.05f, 0.07f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Fill(mark.rectTransform);
            return (bg, line, mark);
        }

        /// <summary>A 카드를 둘 곳 row (placed by Build) and the height its text needs.</summary>
        (Image, Outline, Text, string, float) WhereRow(string key)
        {
            var bg = UiKit.Box("Where_" + key, Window, Card, raycast: true);
            var line = bg.gameObject.AddComponent<Outline>();
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => { _d.FocusOn(DocsStop.Where, 0); _d.SetWhere(key); Render(); });
            var (name, desc) = DocsLogic.WhereText[key];
            var t = UiKit.LabelPx("Text", bg.transform, $"<b>{name}</b>" + (_d.ShowWhereDesc ? $"\n{MenuBits.Sz(Readability.Small)}<color={Readability.InkMutedHex}>{desc}</color></size>" : ""), Readability.Body, UiKit.Ink, TextAnchor.MiddleLeft);
            float h = Mathf.Max(52, MenuBits.HeightAt(t, LeftW - 76) + 20);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(58, 6); t.rectTransform.offsetMax = new Vector2(-18, -6);
            var dot = UiKit.LabelPx("Dot", bg.transform, "", Readability.Body, UiKit.Amber, TextAnchor.MiddleCenter);
            dot.rectTransform.anchorMin = new Vector2(0, 0); dot.rectTransform.anchorMax = new Vector2(0, 1); dot.rectTransform.pivot = new Vector2(0, 0.5f);
            dot.rectTransform.offsetMin = new Vector2(14, 0); dot.rectTransform.offsetMax = new Vector2(46, 0);
            return (bg, line, dot, key, h);
        }

        // ---------- render ----------

        void Render()
        {
            var (kind, index) = _d.Focused;

            if (_hintBtn) _hintBtn.GetComponentInChildren<Text>().text = _d.HintButtonText;
            if (_hintBtn) SetFocus(_hintBtn.gameObject, kind == DocsStop.Hint);
            if (_helpBody) _helpBody.gameObject.SetActive(_d.HelpOpen);

            for (int i = 0; i < _fields.Count; i++)
            {
                var f = _d.Fields[i];
                var (bg, line, mark) = _fields[i];
                bool on = _d.IsOn(f), focus = kind == DocsStop.Field && index == i;
                mark.text = on ? "✓" : "";
                mark.transform.parent.GetComponent<Image>().color = on ? UiKit.Amber : new Color(1, 1, 1, 0.1f);
                bg.color = on ? new Color(0.95f, 0.7f, 0.24f, 0.08f) : Card;
                line.effectColor = focus ? FocusLine : _d.Mode == "guided" && f.Recommended ? RecLine : new Color(0, 0, 0, 0);
                line.effectDistance = focus ? new Vector2(3, -3) : new Vector2(1, -1);
            }
            foreach (var (bg, line, dot, key) in _wheres)
            {
                bool on = _d.Where == key;
                dot.text = on ? "●" : "○";
                bg.color = on ? new Color(0.95f, 0.7f, 0.24f, 0.08f) : Card;
                line.effectColor = kind == DocsStop.Where && on ? FocusLine : new Color(0, 0, 0, 0);
                line.effectDistance = new Vector2(3, -3);
            }
            // a group with no checked option still shows that it has focus
            if (kind == DocsStop.Where && !_wheres.Exists(w => w.key == _d.Where) && _wheres.Count > 0) _wheres[0].line.effectColor = FocusLine;
            _doneLine.enabled = kind == DocsStop.Done;

            // paper
            Clear(_paperRows);
            var written = _d.Written;
            foreach (var f in written) // one handwritten line per field: the printed label (18), then the value in pen (22)
                UiKit.LabelPx("Row", _paperRows, $"{MenuBits.Sz(Readability.Meta)}<color={Readability.PaperDimHex}>{f.Label}</color></size>   <color=#1f3d7a>{f.Value}</color>", 22, Pen);
            if (written.Count == 0) UiKit.LabelPx("Empty", _paperRows, DocsLogic.EmptyPaper, Readability.Small, Readability.PaperDim);
            // a long card at 글자 크기 아주 크게 is drawn a little smaller on the paper rather than running off it
            MenuBits.FitHeight(_paperRows, _paperRoom);

            // dead phone
            Readability.SetExact(_phoneText, $"휴대폰이 꺼져도 카드로 볼 수 있음: <b>{_d.PhoneCount}</b>\n{MenuBits.Sz(Readability.Meta)}<color={Readability.InkMutedHex}>휴대폰 속에만 있어 꺼지면 볼 수 없는 것:</color></size>");
            var left = _d.PhoneOnly;
            if (left.Count == 0) _phoneOnly.text = $"<color=#b7ecd9>✓ {DocsLogic.AllOnPaper}</color>";
            else
            {
                var parts = new List<string>();
                foreach (var f in left) parts.Add("✕ " + f.Label);
                _phoneOnly.text = string.Join("    ", parts);
            }
        }

        static void SetFocus(GameObject go, bool on)
        {
            var o = go.GetComponent<Outline>();
            if (o == null) o = go.AddComponent<Outline>();
            o.effectColor = FocusLine; o.effectDistance = new Vector2(3, -3); o.enabled = on;
        }

        void Say(string text) { if (!string.IsNullOrEmpty(text) && _status) _status.text = text; }

        /// <summary>Scrolls the field list so the focused field is in view.</summary>
        void Reveal()
        {
            var (kind, index) = _d.Focused;
            if (kind != DocsStop.Field || index >= _fields.Count) return;
            Canvas.ForceUpdateCanvases();
            var row = _fields[index].bg.rectTransform;
            float top = -row.anchoredPosition.y - row.rect.height * (1 - row.pivot.y), bottom = top + row.rect.height;
            float off = _fieldContent.anchoredPosition.y, viewH = _fieldView.rect.height;
            if (top < off) off = top - 6;
            else if (bottom > off + viewH) off = bottom - viewH + 6;
            _fieldContent.anchoredPosition = new Vector2(_fieldContent.anchoredPosition.x, Mathf.Max(0, off));
        }

        protected override void Update()
        {
            base.Update(); // Esc: closes with the card (EscapeResult)
            // Keys are handled here only: no uGUI selection, so Space/Enter/arrows never also 'submit' or move a Button.
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject) EventSystem.current.SetSelectedGameObject(null);
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (kb.tabKey.wasPressedThisFrame) { _d.Tab(shift); Render(); Reveal(); }
            else if (kb.upArrowKey.wasPressedThisFrame) { _d.Arrow(-1); Render(); }
            else if (kb.downArrowKey.wasPressedThisFrame) { _d.Arrow(1); Render(); }
            else if (kb.spaceKey.wasPressedThisFrame)
            {
                var said = _d.Space(out var done);
                if (done) { Finish(_d.Result()); return; }
                Say(said); Render();
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                // Enter presses a focused button (done, hint), as in the browser; on a checkbox or radio it does nothing.
                if (_d.Focused.kind == DocsStop.Done) Finish(_d.Result());
                else if (_d.Focused.kind == DocsStop.Hint) { _d.ToggleHelp(); Render(); }
            }
        }
    }
}
