// The original ui/notebook.js screens: the notebook (what 정민 learned, by day, with where it came from) and the
// inventory (home stock vs bag). Sorting, filtering, rows, tags and meters are in NotebookLogic.cs.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Story;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>Registers notebook and inventory on the story host.</summary>
    public static class NotebookScreens
    {
        public static void Register(UnityStoryHost host)
        {
            host.Screens["notebook"] = NotebookScreen.Open;
            host.Screens["inventory"] = InventoryScreen.Open;
        }
    }

    // =====================================================================================================
    // notebook({ entries: [{ day, minute, text, label, place }] }) -> null   (also accepts { info: [...] })
    // =====================================================================================================
    public class NotebookScreen : UiScreen
    {
        List<NotebookLogic.Entry> _list;
        string _filter = "all";
        readonly MenuFocusRing _ring = new();
        readonly List<(string key, Button b)> _filters = new();
        RectTransform _bodyView, _body, _legend;
        Button _legendBtn;
        bool _legendOpen;

        public static async Task<JToken> Open(JObject o)
        {
            var list = NotebookLogic.Prepare(NotebookLogic.EntriesOf(o));
            await Show<NotebookScreen>(s => s._list = list, 1400, 940);
            return null;
        }

        // Layout (1400 x 940): the filters down a sidebar on the left (each with its count, never squeezed onto two lines),
        // the pages on the right in a column of about 38 Hangul at 25 px (the full 1320 px width ran past 50), the legend
        // under the pages when it is open.
        const float Top = 140, Bottom = 40, SideX = 40, SideW = 320, PageX = SideX + SideW + 28, PageW = 1400 - 40 - PageX;
        const int EntryPx = Readability.Read, MetaPx = Readability.Small;

        protected override void Build()
        {
            Title(NotebookLogic.Eyebrow, NotebookLogic.Title);
            var close = MenuBits.Btn(Window, NotebookLogic.Close, false, true, () => Finish(null), 22);
            UiKit.At((RectTransform)close.transform, 1400 - 40 - 140, 34, 140, Terminal.FitHeight(52));
            _ring.Add(close); // DOM order: the close button sits in the header, before the filters

            // filters: 전체 + one per label, each with its count, stacked down the sidebar
            var counts = NotebookLogic.Counts(_list);
            var keys = new List<string> { "all" };
            keys.AddRange(NotebookLogic.Labels.Select(l => l.key));
            float fh = Mathf.Max(56, Mathf.Ceil(Terminal.Px(Readability.Body) * Readability.LineHeightEm) + 22), fy = Top;
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                var name = k == "all" ? NotebookLogic.AllFilter : NotebookLogic.LabelText(k);
                var hex = k == "all" ? Readability.InkHex : MenuBits.TagHex(k);
                var n = k == "all" ? _list.Count : counts[k];
                var b = UiKit.ButtonPx("Filter_" + k, Window, $"<color={hex}><b>{name}</b></color>   <color={Readability.InkMutedHex}>{n}</color>", Readability.Body, UiKit.Row, UiKit.Ink);
                var bt = b.GetComponentInChildren<Text>();
                bt.alignment = TextAnchor.MiddleLeft;
                UiKit.Fill(bt.rectTransform, 20, 4);
                var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
                UiKit.At((RectTransform)b.transform, SideX, fy, SideW, fh);
                fy += fh + 10;
                b.onClick.AddListener(() => { _filter = k; Render(); _ring.Focus((RectTransform)b.transform); });
                _filters.Add((k, b));
                _ring.Add(b);
            }

            _bodyView = UiKit.Rect("Pages", Window);
            _body = UiKit.ScrollList("List", _bodyView, 12);

            // legend (original <details>): its toggle under the filters, the panel under the pages
            _legendBtn = MenuBits.Btn(Window, $"▶ {NotebookLogic.LegendSummary}", false, true, ToggleLegend, 20);
            var lt = _legendBtn.GetComponentInChildren<Text>(); lt.alignment = TextAnchor.MiddleLeft;
            UiKit.Fill(lt.rectTransform, 18, 4);
            float lbH = Terminal.Room(Readability.Small + 2, 2) + 16; // its question wraps to two lines in the sidebar
            UiKit.At((RectTransform)_legendBtn.transform, SideX, Mathf.Max(fy + 14, 940 - Bottom - lbH), SideW, lbH);

            _legend = UiKit.Box("Legend", Window, new Color(0, 0, 0, 0.18f)).rectTransform;
            Terminal.VStack(_legend, 24, 18, 18, 10);
            float tagW = Mathf.Ceil(Terminal.Px(Readability.Small) * 6.4f);
            for (int i = 0; i < NotebookLogic.Labels.Length; i++)
            {
                var (k, text) = NotebookLogic.Labels[i];
                var row = UiKit.Rect("Row", _legend);
                Terminal.HStack(row, 16);
                var tag = UiKit.LabelPx("Tag", row, $"<color={MenuBits.TagHex(k)}><b>{text}</b></color>", Readability.Small, UiKit.Ink);
                Terminal.Size(tag, tagW, -1, tagW, -1, 0);
                Terminal.Size(UiKit.LabelPx("Why", row, NotebookLogic.LabelWhy[k], Readability.Small, UiKit.Dim), minW: 0, flexW: 1);
            }
            _ring.Add(_legendBtn);
            Layout();
            Render();
            _ring.Focus((RectTransform)_filters[0].b.transform); // filterBtns[0].focus()
        }

        void ToggleLegend()
        {
            _legendOpen = !_legendOpen;
            Readability.SetExact(_legendBtn.GetComponentInChildren<Text>(), $"{(_legendOpen ? "▼" : "▶")} {NotebookLogic.LegendSummary}");
            Layout();
        }

        void Layout()
        {
            float total = 940 - Bottom - Top, legendH = 0;
            if (_legendOpen)
            {
                // the panel is as tall as its rows at this 글자 크기; the pages take what is left
                UiKit.At(_legend, PageX, Top, PageW, 10);
                _legend.gameObject.SetActive(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_legend);
                legendH = Mathf.Min(total * 0.5f, Mathf.Ceil(LayoutUtility.GetPreferredHeight(_legend)));
            }
            float bodyH = _legendOpen ? total - legendH - 12 : total;
            UiKit.At(_bodyView, PageX, Top, PageW, bodyH);
            UiKit.At(_legend, PageX, Top + bodyH + 12, PageW, legendH);
            _legend.gameObject.SetActive(_legendOpen);
        }

        void Render()
        {
            foreach (var (k, b) in _filters) b.GetComponent<Image>().color = k == _filter ? UiKit.RowSelected : UiKit.Row; // aria-pressed
            Clear(_body);
            var empty = NotebookLogic.EmptyText(_list, _filter);
            if (empty != null)
            {
                UiKit.Height(UiKit.LabelPx("Empty", _body, empty, Readability.Body, UiKit.Dim, TextAnchor.MiddleCenter), 140);
                return;
            }
            bool first = true;
            foreach (var (day, entries) in NotebookLogic.ByDay(NotebookLogic.Filter(_list, _filter)))
            {
                MenuBits.Gap(_body, first ? 4 : 14); // a day is a group: more air above it than between its entries
                first = false;
                UiKit.LabelPx("Day", _body, NotebookLogic.DayLabel(day), Readability.Heading, UiKit.Ink, style: FontStyle.Bold);
                foreach (var e in entries)
                {
                    var card = MenuBits.Card(_body, UiKit.Row, 24, 16, 8);
                    var place = e.PlaceText != null ? $"   <color={Readability.InkMutedHex}>· {e.PlaceText}</color>" : "";
                    UiKit.LabelPx("Meta", card, $"<color={Readability.InkMutedHex}>{e.Time}</color>   <color={MenuBits.TagHex(e.Kind)}><b>{NotebookLogic.LabelText(e.Kind)}</b></color>{place}", MetaPx, UiKit.Ink);
                    UiKit.LabelPx("Text", card, e.Text, EntryPx, UiKit.Ink);
                }
            }
            // body.scrollTop = body.scrollHeight: newest at the bottom, in view
            Canvas.ForceUpdateCanvases();
            var sr = _body.GetComponentInParent<ScrollRect>();
            if (sr) sr.verticalNormalizedPosition = 0;
        }

        protected override void Update()
        {
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Finish(null); return; }
            if (kb != null)
            {
                // the pages scroll with the arrow / Page keys; Tab and ←→ move between the filters and buttons
                if (kb.downArrowKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_body, 80); return; }
                if (kb.upArrowKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_body, -80); return; }
                if (kb.pageDownKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_body, 400); return; }
                if (kb.pageUpKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_body, -400); return; }
            }
            _ring.Tick(kb);
        }
    }

    // =====================================================================================================
    // inventory({ home, bag, catalog, load: { weightKg, volumeL, over }, limit: { weightKg, volumeL }, cells: { used, total } }) -> null
    // =====================================================================================================
    public class InventoryScreen : UiScreen
    {
        JObject _home, _bag, _catalog;
        JToken _load, _limit, _cells;
        readonly MenuFocusRing _ring = new();
        RectTransform _homeList, _bagList;

        public static async Task<JToken> Open(JObject o)
        {
            o ??= new JObject();
            await Show<InventoryScreen>(s =>
            {
                s._home = o["home"] as JObject ?? new JObject();
                s._bag = o["bag"] as JObject ?? new JObject();
                s._catalog = o["catalog"] as JObject ?? new JObject();
                s._load = o["load"]; s._limit = o["limit"]; s._cells = o["cells"];
            }, 1600, 900);
            return null;
        }

        protected override void Build()
        {
            Title(InventoryLogic.Eyebrow, InventoryLogic.Title);
            var close = MenuBits.Btn(Window, NotebookLogic.Close, false, true, () => Finish(null), 22);
            UiKit.At((RectTransform)close.transform, 1420, 34, 140, Terminal.FitHeight(52));
            _ring.Add(close);

            // the note along the bottom (one line, two at 글자 크기 아주 크게), the panes above it
            const float noteW = 1100;
            float top = Mathf.Max(134, HeaderBottom + 8); // under the measured heading block
            float noteH = Terminal.Room(Readability.Body, Terminal.LinesFor(InventoryLogic.Note.Length, Readability.Body, noteW));
            float noteY = 900 - 32 - noteH, paneH = noteY - 20 - top, headH = Terminal.Room(Readability.Heading) + 8;

            // home pane
            var home = UiKit.Rect("HomePane", Window); UiKit.At(home, 40, top, 740, paneH);
            UiKit.At(UiKit.LabelPx("Head", home, $"<color=#3cc6b5>■</color>  {InventoryLogic.HomeHead}", Readability.Heading, UiKit.Ink, style: FontStyle.Bold).rectTransform, 0, 0, 740, headH);
            var homeBody = UiKit.Rect("Body", home); UiKit.At(homeBody, 0, headH + 8, 740, paneH - headH - 8);
            _homeList = UiKit.ScrollList("List", homeBody, 8);
            Rows(_homeList, "home");

            // bag pane: meters, then the list
            var bag = UiKit.Rect("BagPane", Window); UiKit.At(bag, 820, top, 740, paneH);
            UiKit.At(UiKit.LabelPx("Head", bag, $"<color=#f2b33d>■</color>  {InventoryLogic.BagHead}", Readability.Heading, UiKit.Ink, style: FontStyle.Bold).rectTransform, 0, 0, 740, headH);
            float y = headH + 8;
            var meters = InventoryLogic.Meters(_load, _limit, _cells);
            float meterH = Terminal.Room(Readability.Small) + 16;
            if (meters != null)
                foreach (var m in meters) { Meter(bag, y, meterH, m); y += meterH; }
            var bagBody = UiKit.Rect("Body", bag); UiKit.At(bagBody, 0, y + 8, 740, paneH - y - 8);
            _bagList = UiKit.ScrollList("List", bagBody, 8);
            Rows(_bagList, "bag");

            UiKit.At(UiKit.LabelPx("Note", Window, InventoryLogic.Note, Readability.Body, UiKit.Dim).rectTransform, 40, noteY, noteW, noteH);
            _ring.Focus(0); // the close button
        }

        void Meter(RectTransform pane, float y, float h, InventoryLogic.Meter m)
        {
            var color = m.State == "over" ? UiKit.Red : m.State == "near" ? UiKit.Amber : UiKit.Teal;
            float labelW = Mathf.Ceil(Terminal.Px(Readability.Small) * 3.2f) + 8, valueW = 264, textH = Terminal.Room(Readability.Small);
            var l = UiKit.LabelPx("MeterLabel", pane, m.Label, Readability.Small, UiKit.Dim, TextAnchor.MiddleLeft);
            UiKit.At(l.rectTransform, 0, y + (h - textH) / 2, labelW, textH);
            var track = UiKit.Box("Track", pane, new Color(1, 1, 1, 0.08f)).rectTransform;
            UiKit.At(track, labelW + 8, y + h / 2 - 8, 740 - labelW - 8 - valueW - 16, 16);
            var fill = UiKit.Box("Fill", track, color).rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(Mathf.Clamp01((float)(m.Pct / 100.0)), 1); // a negative CSS width is ignored
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var v = UiKit.LabelPx("MeterValue", pane, m.Value, Readability.Small, m.State == "ok" ? UiKit.Ink : color, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.At(v.rectTransform, 740 - valueW, y + (h - textH) / 2, valueW, textH);
        }

        void Rows(RectTransform list, string where)
        {
            var rows = InventoryLogic.Rows(where, _home, _bag, _catalog);
            if (rows.Count == 0)
            {
                UiKit.Height(UiKit.LabelPx("Empty", list, InventoryLogic.EmptyText(where), Readability.Body, UiKit.Dim, TextAnchor.MiddleCenter), 96);
                return;
            }
            // each row a stack: category · name (wraps when long) · quantity, then the tags under the name
            float catW = Mathf.Ceil(Terminal.Px(Readability.Small) * 5.2f);
            foreach (var r in rows)
            {
                var row = UiKit.Box("Row_" + r.Id, list, UiKit.Row);
                Terminal.VStack(row, 20, 14, 14, 6);
                var top = UiKit.Rect("Top", row.rectTransform);
                Terminal.HStack(top, 14, TextAnchor.MiddleLeft);
                var cat = UiKit.LabelPx("Cat", top, r.CategoryText, Readability.Small, UiKit.Dim, TextAnchor.MiddleLeft);
                Terminal.Size(cat, catW, -1, catW, -1, 0);
                Terminal.Size(UiKit.LabelPx("Name", top, r.Name, Readability.Body + 2, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold), minW: 0, flexW: 1);
                var qty = UiKit.LabelPx("Qty", top, r.Qty, Readability.Body + 2, UiKit.Ink, TextAnchor.MiddleRight);
                qty.horizontalOverflow = HorizontalWrapMode.Overflow;
                float qw = Mathf.Ceil(qty.preferredWidth) + 4;
                Terminal.Size(qty, qw, -1, qw, -1, 0);
                if (r.Tags.Count > 0)
                {
                    var tags = string.Join("    ", r.Tags.Select(t =>
                        $"<color={(t.Kind == "ok" ? "#3cc6b5" : t.Kind == "warn" ? "#f2b33d" : "#e5484d")}>{(t.Kind == "ok" ? "✓ " : "")}{t.Text}</color>"));
                    var under = UiKit.Rect("Under", row.rectTransform);
                    Terminal.HStack(under, 14);
                    Terminal.Size(UiKit.Rect("Indent", under), catW, -1, catW, -1, 0);
                    Terminal.Size(UiKit.LabelPx("Tags", under, tags, Readability.Small, UiKit.Ink), minW: 0, flexW: 1);
                }
            }
        }

        protected override void Update()
        {
            if (Time.unscaledTime - OpenedAt < 0.2f) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame)) { Finish(null); return; }
            if (kb != null)
            {
                if (kb.downArrowKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_homeList, 80); MenuFocusRing.ScrollBy(_bagList, 80); return; }
                if (kb.upArrowKey.wasPressedThisFrame) { MenuFocusRing.ScrollBy(_homeList, -80); MenuFocusRing.ScrollBy(_bagList, -80); return; }
            }
            _ring.Tick(kb);
        }
    }
}
