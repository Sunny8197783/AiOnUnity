using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// gallery(view) -> null (original ui/gallery.js). Options: { view: galleryView(...) } or { gallery: stored gallery }.
    /// The 11 endings in order; seen ones show where you ended up and three deeds that led there, unseen ones only a
    /// hint. Keys: ↑ ↓ PageUp PageDown scroll, Enter = 닫기, Esc closes.
    /// </summary>
    public class GalleryScreen : DebriefScreenBase
    {
        GalleryViewModel _v;
        protected override bool EscCloses => true;

        public static async Task<JToken> Open(JObject options)
        {
            var view = DebriefLogic.Gallery(DebriefLogic.GalleryArg(options));
            await Show<GalleryScreen>(s => s._v = view, DebriefListRows.W, DebriefListRows.H);
            return null;
        }

        protected override void Build()
        {
            float y = DebriefListRows.Head(Window, _v.Eyebrow, _v.Title, 48, WindowW - 96) + 18;
            var col = DebriefListRows.List(Window, y, WindowW, WindowH, out var scroll);
            Keys.Scroll = scroll;
            foreach (var r in _v.Rows) DebriefListRows.Add(col, r);
            Footer(("닫기", true, true, () => Finish(null)));
        }
    }

    /// <summary>
    /// A gallery / records list row: number badge on the left, title, small line, sub-list. Also the two screens' shared
    /// head and list: a reading width of about 40 Hangul a line (the window is narrower than the old 1240) and rows that
    /// breathe (padding 16-24, gaps 10).
    /// </summary>
    internal static class DebriefListRows
    {
        public const float W = 1120, H = 980;

        /// <summary>The amber eyebrow and the title, each as tall as its text at this 글자 크기; returns the bottom y.</summary>
        public static float Head(RectTransform window, string eyebrow, string title, float x, float w)
        {
            float y = 30, eh = MenuBits.LineH(Readability.Small), th = MenuBits.LineH(36);
            MenuBits.LabelPx(window, "Eyebrow", eyebrow ?? "", Readability.Small, DebriefUi.Accent, x, y, w, eh, style: FontStyle.Bold);
            MenuBits.LabelPx(window, "Heading", title ?? "", 36, UiKit.Ink, x, y + eh + 6, w, th, style: FontStyle.Bold);
            return y + eh + 6 + th;
        }

        /// <summary>The scrolling column from y down to the footer (a thin bar and a fade while more follows).</summary>
        public static RectTransform List(RectTransform window, float y, float windowW, float windowH, out ScrollRect scroll)
        {
            var col = DebriefUi.Scroll(window, 48, y, windowW - 96, windowH - y - 116, out scroll, 10);
            col.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 16, 4, 16); // room for the scrollbar
            ScrollCue.Attach(scroll, UiKit.Panel); // a thin bar and a bottom fade while more follows
            return col;
        }

        public static void Add(RectTransform col, DebriefListRow r)
        {
            var row = UiKit.Box("Row", col, r.Seen ? UiKit.Row : ScreenDecor.Over(UiKit.Panel, Color.white, 0.03f));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(20, 24, 18, 18); h.spacing = 20;
            h.childControlHeight = true; h.childControlWidth = true; h.childForceExpandHeight = false; h.childForceExpandWidth = false;
            h.childAlignment = TextAnchor.UpperLeft;

            float side = Mathf.Max(52, MenuBits.LineH(Readability.Body) + 16);
            var badge = UiKit.Box("No", row.transform, r.Seen ? UiKit.Teal : new Color(1, 1, 1, 0.08f));
            MenuBits.Fixed(badge, side, side);
            var no = UiKit.LabelPx("Text", badge.transform, r.No ?? "", Readability.Body, r.Seen ? new Color(0.04f, 0.08f, 0.08f) : UiKit.Dim, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Fill(no.rectTransform);

            var body = DebriefUi.Card(row.transform, new Color(0, 0, 0, 0), 0, 0, 6);
            MenuBits.Fixed(body, w: 10, flexW: 1);
            UiKit.LabelPx("Title", body, r.Title ?? "", 25, r.Seen ? UiKit.Ink : UiKit.Dim, style: FontStyle.Bold);
            if (!string.IsNullOrEmpty(r.Small)) UiKit.LabelPx("Small", body, r.Small, Readability.Small, UiKit.Dim);
            foreach (var s in r.Sub) UiKit.LabelPx("Sub", body, $"<color={DebriefUi.Rgb(UiKit.Teal)}>·</color> {s}", Readability.Body, DebriefUi.TextDim);
        }
    }
}
