// View helpers shared by the readable story surfaces: the one-mesh line icon, labels that keep a fragment's wording
// as passed, layout shorthands, the left accent bar, and the staggered reveal of a card's blocks. Sizes follow the
// readability spec (Readability: 1920 x 1080 reference, 18 px floor, 1.15 line spacing for wrapped text).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Readable
{
    /// <summary>A line icon from IconGlyphs, drawn as one mesh in the graphic's colour (round joins, scales with its box).</summary>
    public sealed class IconView : MaskableGraphic
    {
        string _name;
        float _stroke = 2f;

        public static IconView Make(string name, Transform parent, string glyph, float size, Color color, float stroke = 2f)
        {
            var rt = UiKit.Rect(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            var v = rt.gameObject.AddComponent<IconView>();
            v._name = glyph; v._stroke = stroke;
            v.color = color; v.raycastTarget = false;
            return v;
        }

        public string Glyph
        {
            get => _name;
            set { if (_name == value) return; _name = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var shapes = IconGlyphs.Get(_name);
            if (shapes == null) return;
            var r = GetPixelAdjustedRect();
            float s = Mathf.Min(r.width, r.height) / IconGlyphs.Grid;
            Vector2 c = r.center;
            float half = Mathf.Max(0.75f, _stroke * s * 0.5f);
            Color32 col = color;
            Vector2 P(float[] p, int i) => new Vector2(c.x + (p[i * 2] - 12f) * s, c.y - (p[i * 2 + 1] - 12f) * s);
            foreach (var shape in shapes)
            {
                var p = shape.Points;
                int n = p.Length / 2;
                if (shape.Fill)
                {
                    int i0 = vh.currentVertCount;
                    for (int i = 0; i < n; i++) vh.AddVert(P(p, i), col, Vector4.zero);
                    for (int i = 1; i < n - 1; i++) vh.AddTriangle(i0, i0 + i, i0 + i + 1);
                    continue;
                }
                int segs = shape.Closed ? n : n - 1;
                for (int i = 0; i < segs; i++) Segment(vh, P(p, i), P(p, (i + 1) % n), half, col);
                for (int i = 0; i < n; i++) { var q = P(p, i); HudDraw.Disc(vh, q.x, q.y, half, col, 8); } // round joins and caps
            }
        }

        static void Segment(VertexHelper vh, Vector2 a, Vector2 b, float half, Color32 col)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            d.Normalize();
            Vector2 nrm = new Vector2(-d.y, d.x) * half;
            int i = vh.currentVertCount;
            vh.AddVert(a - nrm, col, Vector4.zero);
            vh.AddVert(a + nrm, col, Vector4.zero);
            vh.AddVert(b + nrm, col, Vector4.zero);
            vh.AddVert(b - nrm, col, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    static class ReadableUi
    {
        /// <summary>
        /// A label whose text is shown exactly as given. UiKit.Label looks every text up in 쉬운 한국어; a fragment cut out
        /// of a paragraph (a bullet without its mark, a table value) must not turn into another wording than the voice
        /// reads, so it is set after the label is made. Size and font still follow the 글자 크기 setting.
        /// </summary>
        public static Text Raw(string name, Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var t = UiKit.Label(name, parent, "", size, color, align, style);
            Readability.Set(t, text ?? ""); // the readability pass (size tags lifted, old greys brightened), no 쉬운 한국어 lookup
            return t;
        }

        /// <summary>
        /// As <see cref="Raw"/>, at an exact spec size (Readability.* px, UiKit.LabelPx). The text's own &lt;size&gt; tags
        /// are authored sizes and are lifted as UiKit.Label lifts them.
        /// </summary>
        public static Text RawPx(string name, Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var t = UiKit.LabelPx(name, parent, "", size, color, align, style);
            Readability.Set(t, text ?? "");
            return t;
        }

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant();

        public static Color Rgb(string hex, Color fallback) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;

        public static LayoutElement Element(Component c)
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>(); // not ??: Unity's fake null
            return le;
        }

        /// <summary>A fixed size inside a layout group (a negative side is left to the group).</summary>
        public static LayoutElement Fixed(Component c, float w, float h)
        {
            var le = Element(c);
            if (w >= 0) { le.minWidth = w; le.preferredWidth = w; le.flexibleWidth = 0; }
            if (h >= 0) { le.minHeight = h; le.preferredHeight = h; le.flexibleHeight = 0; }
            return le;
        }

        /// <summary>Takes the row's spare width.</summary>
        public static LayoutElement Flex(Component c)
        {
            var le = Element(c);
            le.flexibleWidth = 1;
            return le;
        }

        /// <summary>A column: children as wide as it, each as tall as it needs.</summary>
        public static VerticalLayoutGroup Col(Component c, int left, int right, int top, int bottom, float spacing, bool stretch = true)
        {
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(left, right, top, bottom); v.spacing = spacing; v.childAlignment = TextAnchor.UpperLeft;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = stretch; v.childForceExpandHeight = false;
            return v;
        }

        /// <summary>A row: children at their own width (Flex takes the rest), each as tall as it needs.</summary>
        public static HorizontalLayoutGroup Row(Component c, int left, int right, int top, int bottom, float spacing, TextAnchor align)
        {
            var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(left, right, top, bottom); h.spacing = spacing; h.childAlignment = align;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return h;
        }

        public static Image Rounded(string name, Transform parent, Color color, bool raycast = false)
        {
            var img = UiKit.Box(name, parent, color, raycast);
            HudTheme.Round(img);
            return img;
        }

        /// <summary>A thin bar down the left edge of a box (outside its layout).</summary>
        public static Image Bar(Transform parent, Color color, float width = 4, float inset = 8)
        {
            var img = UiKit.Box("Accent", parent, color);
            Element(img).ignoreLayout = true;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 0.5f);
            rt.offsetMin = new Vector2(0, inset); rt.offsetMax = new Vector2(width, -inset);
            return img;
        }

        /// <summary>A 1 px rule across a column.</summary>
        public static Image Rule(Transform parent, Color color)
        {
            var img = UiKit.Box("Rule", parent, color);
            Fixed(img, -1, 1);
            return img;
        }

        /// <summary>The 글자 크기 setting, never below 1 (boxes that hold text grow with it, they do not shrink).</summary>
        public static float Grow => Mathf.Max(1f, TextScaler.Scale);
    }

    /// <summary>
    /// A card's blocks fading in one after another (StaggerMath) on unscaled time. Complete() shows them all at once:
    /// the first press of the confirm key does that, the next one confirms.
    /// </summary>
    public sealed class RevealGroup : MonoBehaviour
    {
        readonly List<CanvasGroup> _groups = new();
        float _t;

        public bool Done { get; private set; }

        public static RevealGroup On(GameObject host, IReadOnlyList<GameObject> items, float startDelay)
        {
            var g = host.AddComponent<RevealGroup>();
            g._t = -Mathf.Max(0, startDelay);
            foreach (var item in items)
            {
                if (!item) continue;
                if (!item.TryGetComponent(out CanvasGroup cg)) cg = item.AddComponent<CanvasGroup>();
                cg.alpha = 0;
                g._groups.Add(cg);
            }
            if (g._groups.Count == 0) g.Done = true;
            return g;
        }

        public void Complete()
        {
            if (Done) return;
            Done = true;
            foreach (var cg in _groups) if (cg) cg.alpha = 1;
        }

        void Update()
        {
            if (Done) return;
            _t += Time.unscaledDeltaTime;
            for (int i = 0; i < _groups.Count; i++)
                if (_groups[i]) _groups[i].alpha = StaggerMath.Alpha(_t, i);
            if (_t >= StaggerMath.Total(_groups.Count)) Complete();
        }
    }
}
