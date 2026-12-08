using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// Keyboard focus for the menu/notebook screens (the original's browser focus: Tab / Shift+Tab move, Enter and Space
    /// press, arrows step a radio group or a range). The focused control gets the original's teal focus outline. The
    /// event system's own selection is cleared every frame so Enter is never handled twice.
    /// </summary>
    public sealed class MenuFocusRing
    {
        public sealed class Stop
        {
            public RectTransform Rt;
            /// <summary>Space (and Enter, unless Enter is set).</summary>
            public Action Activate;
            /// <summary>Enter, when it differs from Space (a form control submits the form).</summary>
            public Action Enter;
            /// <summary>Arrow keys on a value control (radio group, range): -1 / +1.</summary>
            public Action<int> Adjust;
        }

        readonly List<Stop> _stops = new();
        int _i = -1;
        RectTransform _frame;

        /// <summary>Left/Right move focus on stops without Adjust (rows of buttons).</summary>
        public bool ArrowsMove = true;

        public Stop Current => _i >= 0 && _i < _stops.Count ? _stops[_i] : null;
        public int Count => _stops.Count;

        public Stop Add(RectTransform rt, Action activate, Action<int> adjust = null, Action enter = null)
        {
            var s = new Stop { Rt = rt, Activate = activate, Adjust = adjust, Enter = enter };
            _stops.Add(s);
            return s;
        }

        public Stop Add(Button b, Action enter = null)
        {
            var rt = (RectTransform)b.transform;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            return Add(rt, () => { if (b && b.interactable && b.gameObject.activeInHierarchy) b.onClick.Invoke(); }, null, enter);
        }

        public void Clear()
        {
            _stops.Clear();
            _i = -1;
            if (_frame) UnityEngine.Object.Destroy(_frame.gameObject);
            _frame = null;
        }

        public void Focus(int i)
        {
            if (_stops.Count == 0) return;
            _i = ((i % _stops.Count) + _stops.Count) % _stops.Count;
            var rt = _stops[_i].Rt;
            if (!rt) return;
            if (_frame) UnityEngine.Object.Destroy(_frame.gameObject);
            _frame = Outline(rt);
            EnsureVisible(rt);
        }

        public void Focus(RectTransform rt)
        {
            int i = _stops.FindIndex(s => s.Rt == rt);
            if (i >= 0) Focus(i);
        }

        public void Move(int d)
        {
            if (_stops.Count == 0) return;
            int start = _i < 0 ? (d > 0 ? -1 : 0) : _i;
            for (int n = 1; n <= _stops.Count; n++)
            {
                int j = (((start + d * n) % _stops.Count) + _stops.Count) % _stops.Count;
                if (_stops[j].Rt && _stops[j].Rt.gameObject.activeInHierarchy) { Focus(j); return; }
            }
        }

        /// <summary>Handles this frame's keys; true when one was used.</summary>
        public bool Tick(Keyboard kb)
        {
            var es = EventSystem.current;
            if (es && es.currentSelectedGameObject) es.SetSelectedGameObject(null);
            if (kb == null || _stops.Count == 0) return false;
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            var cur = Current;
            if (kb.tabKey.wasPressedThisFrame) { Move(shift ? -1 : 1); return true; }
            if (kb.downArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
            {
                int d = kb.downArrowKey.wasPressedThisFrame ? 1 : -1;
                if (cur?.Adjust != null) cur.Adjust(d); else Move(d);
                return true;
            }
            if (kb.rightArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
            {
                int d = kb.rightArrowKey.wasPressedThisFrame ? 1 : -1;
                if (cur?.Adjust != null) { cur.Adjust(d); return true; }
                if (ArrowsMove) { Move(d); return true; }
                return false;
            }
            if (cur == null) return false;
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { (cur.Enter ?? cur.Activate)?.Invoke(); return true; }
            if (kb.spaceKey.wasPressedThisFrame) { cur.Activate?.Invoke(); return true; }
            return false;
        }

        /// <summary>A 3px teal outline 2px outside rt (drawn as four edges so it never covers the control).</summary>
        static RectTransform Outline(RectTransform rt)
        {
            var root = UiKit.Rect("FocusOutline", rt);
            UiKit.Fill(root);
            var le = root.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true;
            const float o = 2, w = 3;
            Edge(root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(-o - w, o), new Vector2(o + w, o + w));   // top
            Edge(root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(-o - w, -o - w), new Vector2(o + w, -o)); // bottom
            Edge(root, new Vector2(0, 0), new Vector2(0, 1), new Vector2(-o - w, -o), new Vector2(-o, o));         // left
            Edge(root, new Vector2(1, 0), new Vector2(1, 1), new Vector2(o, -o), new Vector2(o + w, o));           // right
            return root;
        }

        static void Edge(RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var e = UiKit.Box("Edge", parent, UiKit.Teal).rectTransform;
            e.anchorMin = aMin; e.anchorMax = aMax; e.offsetMin = oMin; e.offsetMax = oMax;
        }

        /// <summary>Scrolls the ScrollRect around rt (if any) so rt is in view.</summary>
        public static void EnsureVisible(RectTransform rt)
        {
            var sr = rt.GetComponentInParent<ScrollRect>();
            if (!sr || !sr.content || !sr.viewport || !rt.IsChildOf(sr.content)) return;
            Canvas.ForceUpdateCanvases();
            var content = sr.content;
            var r = rt.rect;
            float top = -content.InverseTransformPoint(rt.TransformPoint(new Vector3(r.xMin, r.yMax, 0))).y;
            float bottom = -content.InverseTransformPoint(rt.TransformPoint(new Vector3(r.xMin, r.yMin, 0))).y;
            float view = sr.viewport.rect.height, scroll = content.anchoredPosition.y;
            if (top - 8 < scroll) scroll = top - 8;
            else if (bottom + 8 > scroll + view) scroll = bottom + 8 - view;
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, content.rect.height - view));
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, scroll);
        }

        /// <summary>Scrolls a list by dy pixels (arrow keys on a scrolling page).</summary>
        public static void ScrollBy(RectTransform content, float dy)
        {
            var sr = content ? content.GetComponentInParent<ScrollRect>() : null;
            if (!sr || !sr.viewport) return;
            float max = Mathf.Max(0, content.rect.height - sr.viewport.rect.height);
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(content.anchoredPosition.y + dy, 0, max));
        }
    }

    /// <summary>Small drawing helpers shared by the menu and notebook screens.</summary>
    public static class MenuBits
    {
        public static readonly Color Blue = Hex("#5aa6ff");
        public static readonly Color Ghost = new(1, 1, 1, 0.08f);
        public static readonly Color DarkInk = new(0.04f, 0.08f, 0.08f);
        public static readonly Color Translucent = new(12 / 255f, 18 / 255f, 21 / 255f, 0.97f); // opaque enough that the HUD and scene do not read through

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        public static Color Rgb((int r, int g, int b) c, float a = 1) => new(c.r / 255f, c.g / 255f, c.b / 255f, a);

        /// <summary>Text colour of an info label tag (style.css .tag-*).</summary>
        public static string TagHex(string label) => label switch
        {
            "official" => "#6fe0d2", "site" => "#8cc2ff", "neighbor" => "#c6b3ff", "rumor" => "#c4cbce", _ => "#ffd27f",
        };

        /// <summary>A button in the original's three looks: primary (teal), plain, ghost.</summary>
        public static Button Btn(RectTransform parent, string label, bool primary, bool ghost, Action onClick, int size = 24)
        {
            // faint light fills pre-mixed over the panel (translucent ones read two to three times as strong in linear blending)
            var bg = primary ? UiKit.Teal : ScreenDecor.Over(UiKit.Panel, Color.white, ghost ? 0.04f : 0.08f);
            var b = UiKit.Button(label, parent, label, size, bg, primary ? DarkInk : UiKit.Ink);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            return b;
        }

        public static Text Label(RectTransform parent, string name, string text, int size, Color color, float x, float y, float w, float h,
            TextAnchor align = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var t = UiKit.Label(name, parent, text, size, color, align, style);
            UiKit.At(t.rectTransform, x, y, w, h);
            return t;
        }

        /// <summary>A label row in a scrolling column whose height follows its wrapped text.</summary>
        public static Text Para(RectTransform column, string text, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var t = UiKit.Label("Para", column, text, size, color, TextAnchor.UpperLeft, style);
            t.lineSpacing = Readability.LineSpacing;
            return t;
        }

        // ---------- exact spec sizes (Readability): the menu, archive, docs and lounge screens ----------

        /// <summary>What a spec size (max(size, 18)) draws at under the current 글자 크기.</summary>
        public static int Sc(int px) => AiOn.Settings.SettingsMath.Scaled(Readability.AtLeastFloor(px), TextScaler.Scale);

        /// <summary>A &lt;size=N&gt; tag at a spec size, already scaled (LabelPx keeps it as it is).</summary>
        public static string Sz(int px) => "<size=" + Sc(px) + ">";

        /// <summary>The height of <paramref name="lines"/> lines of a spec size at the current 글자 크기 (line spacing 1.15).</summary>
        public static float LineH(int px, int lines = 1) => Readability.BoxHeight(Sc(px), lines);

        /// <summary>A label at an exact spec size, placed at (x, y, w, h).</summary>
        public static Text LabelPx(RectTransform parent, string name, string text, int size, Color color, float x, float y, float w, float h,
            TextAnchor align = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var t = UiKit.LabelPx(name, parent, text, size, color, align, style);
            UiKit.At(t.rectTransform, x, y, w, h);
            return t;
        }

        /// <summary>A label row in a layout column at an exact spec size (height follows the wrapped text).</summary>
        public static Text ParaPx(RectTransform column, string text, int size, Color color, FontStyle style = FontStyle.Normal)
            => UiKit.LabelPx("Para", column, text ?? "", size, color, TextAnchor.UpperLeft, style);

        /// <summary><see cref="Btn"/> with its label at an exact spec size (Readability.Button 24 by default).</summary>
        public static Button BtnPx(RectTransform parent, string label, bool primary, bool ghost, Action onClick, int size = Readability.Button)
        {
            var bg = primary ? UiKit.Teal : ScreenDecor.Over(UiKit.Panel, Color.white, ghost ? 0.04f : 0.08f);
            var b = UiKit.ButtonPx(label, parent, label, size, bg, primary ? DarkInk : UiKit.Ink);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            return b;
        }

        /// <summary>A screen's kicker and title (kicker 20, title 40), each box as tall as its text at this 글자 크기; returns the bottom y.</summary>
        public static float Header(RectTransform window, string kicker, string title, float x = 40, float y = 28, float w = 1300)
        {
            float kh = LineH(Readability.Small), th = LineH(Readability.Title);
            LabelPx(window, "Kicker", kicker ?? "", Readability.Small, UiKit.Dim, x, y, w, kh);
            LabelPx(window, "Title", title ?? "", Readability.Title, UiKit.Ink, x, y + kh + 4, w, th, style: FontStyle.Bold);
            return y + kh + 4 + th;
        }

        /// <summary>The height a text needs at this width (its own size, spacing and rich text; canvas units).</summary>
        public static float HeightAt(Text t, float width)
        {
            if (!t) return 0;
            var set = t.GetGenerationSettings(new Vector2(Mathf.Max(1, width), 0));
            float ppu = t.pixelsPerUnit > 0 ? t.pixelsPerUnit : 1;
            return Mathf.Ceil(t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, set) / ppu);
        }

        /// <summary>The one-line width of a text at a drawn size (rich text allowed), measured with the UI font.</summary>
        public static float Measure(string text, int drawnPx, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Measure", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var t = go.AddComponent<Text>();
                t.font = UiKit.Font; t.fontSize = drawnPx; t.fontStyle = style; t.supportRichText = true;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.text = text ?? "";
                return Mathf.Ceil(t.preferredWidth);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// A laid-out column (top-left pivot) taller than <paramref name="maxH"/> is scaled down as a whole, but never so far
        /// that its smallest text (18 x 글자 크기) drops under the 18 px floor; at 글자 크기 보통 nothing is scaled.
        /// Returns the height it takes.
        /// </summary>
        public static float FitHeight(RectTransform col, float maxH, float floor = 0.7f)
        {
            if (!col) return 0;
            LayoutRebuilder.ForceRebuildLayoutImmediate(col);
            float h = LayoutUtility.GetPreferredHeight(col);
            float min = Mathf.Max(floor, 1f / Mathf.Max(1f, TextScaler.Scale));
            float k = h > maxH && h > 0 ? Mathf.Max(min, maxH / h) : 1f;
            col.localScale = new Vector3(k, k, 1);
            return h * k;
        }

        /// <summary>A vertical layout group that sizes its children's height and stretches their width.</summary>
        public static VerticalLayoutGroup Stack(Component c, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset(0, 0, 0, 0);
            v.childAlignment = align;
            v.childControlWidth = true; v.childForceExpandWidth = true;
            v.childControlHeight = true; v.childForceExpandHeight = false;
            return v;
        }

        /// <summary>Fixed layout size for a child of a layout group (min = preferred; flexible width when asked).</summary>
        public static LayoutElement Fixed(Component c, float w = -1, float h = -1, float flexW = -1)
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>(); // not ??: Unity's fake null
            if (w >= 0) { le.minWidth = w; le.preferredWidth = w; }
            if (h >= 0) { le.minHeight = h; le.preferredHeight = h; }
            if (flexW >= 0) le.flexibleWidth = flexW;
            return le;
        }

        /// <summary>Takes a child out of its parent's layout group (a decoration drawn over the row).</summary>
        public static void Float(Component c)
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>(); // not ??: Unity's fake null
            le.ignoreLayout = true;
        }

        /// <summary>Anchors a w x h box to the middle of its parent's right edge, <paramref name="right"/> px in.</summary>
        public static RectTransform PinRight(RectTransform rt, float w, float h, float right)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f); rt.pivot = new Vector2(1, 0.5f);
            rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = new Vector2(-right, 0);
            return rt;
        }

        /// <summary>A fixed-height empty row (spacing) in a column.</summary>
        public static void Gap(RectTransform column, float h) => UiKit.Height(UiKit.Rect("Gap", column), h);

        /// <summary>A row in a column that sizes to its children with padding (for wrapped text on a background).</summary>
        public static RectTransform Card(RectTransform column, Color bg, int padX = 16, int padY = 10, float spacing = 4)
        {
            var img = UiKit.Box("Card", column, bg);
            var v = img.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(padX, padX, padY, padY);
            v.spacing = spacing;
            v.childControlWidth = true; v.childForceExpandWidth = true;
            v.childControlHeight = true; v.childForceExpandHeight = false;
            return img.rectTransform;
        }

        public static void Cue()
        {
            var h = AiOn.Story.UnityStoryHost.Instance;
            if (h) h.Cue("click");
        }
    }
}
