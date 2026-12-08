using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AiOn.UI
{
    /// <summary>
    /// Checks the screen-space text on screen now against the readability spec (Readability) and lists what is wrong,
    /// one line a problem, each starting with the text's path (canvas/.../object). Read-only; called from the editor
    /// (AiOn/QA/Readability Audit, or execute_code on each open screen).
    /// Checks: clipped text (Truncate), text that spills out of its row or its box (Overflow), single lines wider than
    /// their box, text off the canvas, sizes under the floor (after the canvas and parent scales, &lt;size=N&gt; tags
    /// included), faint or mid-grey text, and sibling texts whose ink overlaps.
    /// </summary>
    public static class ReadabilityAudit
    {
        /// <summary>Slack (px) before an overflow or overlap counts.</summary>
        public const float Tolerance = 2f;

        static readonly Regex TagRx = new(@"</?(?:color|size|b|i|material|quad)(?:=[^<>]*)?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        sealed class Entry
        {
            public Text Text;
            public string Path;
            public Vector3[] Ink; // the drawn text's corners in world space
        }

        /// <summary>The problems under <paramref name="root"/> (null: every active text in the loaded scenes).</summary>
        public static List<string> Scan(Transform root = null)
        {
            var problems = new List<string>();
            Readability.SweepExempt();
            Text[] texts;
            try
            {
                texts = root ? root.GetComponentsInChildren<Text>(false) : Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            }
            catch (Exception e) { problems.Add("readability audit: could not list texts: " + e.Message); return problems; }

            var drawn = new List<Entry>(texts.Length);
            foreach (var t in texts)
            {
                if (!t || !t.isActiveAndEnabled) continue;
                string path = null;
                try
                {
                    var canvas = TopCanvas(t.transform);
                    if (!canvas || !canvas.isActiveAndEnabled || canvas.renderMode == RenderMode.WorldSpace) continue;
                    string visible = TagRx.Replace(t.text ?? "", "");
                    if (string.IsNullOrWhiteSpace(visible) || Hidden(t)) continue;
                    path = Path(t.transform) + " \"" + Snippet(visible) + "\"";
                    var e = Check(t, canvas, path, problems);
                    if (e != null) drawn.Add(e);
                }
                catch (Exception ex) { problems.Add((path ?? Path(t.transform)) + ": audit failed: " + ex.Message); }
            }
            Overlaps(drawn, problems);
            return problems;
        }

        /// <summary><see cref="Scan"/> as one block of text (for a log line or an execute_code result).</summary>
        public static string Report(Transform root = null)
        {
            var list = Scan(root);
            if (list.Count == 0) return "Readability audit: no problems" + (root ? " under " + Path(root) : "") + ".";
            var sb = new StringBuilder();
            sb.Append("Readability audit: ").Append(list.Count).Append(" problem(s)").Append(root ? " under " + Path(root) : "").Append('\n');
            foreach (var p in list) sb.Append("- ").Append(p).Append('\n');
            return sb.ToString();
        }

        static Entry Check(Text t, Canvas canvas, string path, List<string> problems)
        {
            var rt = t.rectTransform;
            var r = rt.rect;
            bool wrap = t.horizontalOverflow == HorizontalWrapMode.Wrap;

            // ---- size floor (canvas units: the reference 1920 x 1080 at CanvasScaler Expand)
            float rel = RelScale(t.transform, canvas.transform);
            int px = t.fontSize;
            if (t.resizeTextForBestFit)
            {
                var gen = t.cachedTextGenerator;
                if (gen != null && gen.fontSizeUsedForBestFit > 0) px = gen.fontSizeUsedForBestFit;
            }
            int tag = Readability.SmallestRichSize(t.text);
            if (tag > 0 && tag < px) px = tag;
            bool exempt = Readability.IsExempt(t);
            float floor = (exempt ? Readability.PrintFloor : Readability.Floor) * Mathf.Min(1f, TextScaler.Scale);
            float eff = px * rel;
            if (eff < floor - 0.5f)
                problems.Add($"{path}: {eff:0.#} px is under the {floor:0.#} px floor{(tag > 0 && tag == px ? " (a <size=" + tag + "> tag)" : "")}");

            // ---- colour
            var col = t.color;
            if (col.a < 0.6f) problems.Add($"{path}: faint text (alpha {col.a:0.00}); use a dimmer colour at full alpha");
            else if (Readability.IsMidGrey(col))
                problems.Add($"{path}: grey on grey (#{ColorUtility.ToHtmlStringRGB(col)}); use {Readability.InkMutedHex} on a dark plate or {Readability.PaperDimHex} on paper");

            if (wrap && r.width < 1f) { problems.Add($"{path}: wrapping text in a box with no width"); return null; }

            // ---- the drawn ink box (local space)
            float prefW = t.preferredWidth, prefH = t.preferredHeight;
            float w = wrap ? Mathf.Min(prefW, r.width) : prefW;
            float h = t.verticalOverflow == VerticalWrapMode.Truncate ? Mathf.Min(prefH, r.height) : prefH;
            var ink = Align(r, w, h, t.alignment);

            if (!t.resizeTextForBestFit)
            {
                if (t.verticalOverflow == VerticalWrapMode.Truncate && prefH > r.height + Tolerance)
                    problems.Add($"{path}: clipped: needs {prefH:0} px of height, the box has {r.height:0}");
                if (!wrap && r.width > 1f && prefW > r.width + Tolerance)
                    problems.Add($"{path}: one line is {prefW:0} px wide in a {r.width:0} px box (horizontal overflow)");
            }

            bool spills = ink.xMin < r.xMin - Tolerance || ink.xMax > r.xMax + Tolerance || ink.yMin < r.yMin - Tolerance || ink.yMax > r.yMax + Tolerance;
            bool masked = UnderMask(t.transform);
            var corners = Corners(rt, ink);

            // ---- spills out of its row (layout) or out of its box (the nearest plate above it)
            if (spills && !t.resizeTextForBestFit)
            {
                var parent = rt.parent;
                bool laidOut = parent && parent.TryGetComponent(out LayoutGroup lg) && lg.enabled && !(rt.TryGetComponent(out LayoutElement le) && le.ignoreLayout);
                if (laidOut)
                    problems.Add($"{path}: spills past its row: needs {prefH:0} x {w:0} px, the row gives {r.height:0} x {r.width:0}");
                else
                {
                    var box = Box(rt);
                    if (box && !Masks(box))
                    {
                        var out_ = Outside(corners, box);
                        if (out_ > Tolerance) problems.Add($"{path}: spills {out_:0} px out of {Path(box)} (needs {prefH:0} px of height, its box has {r.height:0})");
                    }
                }
            }

            // ---- off the canvas
            if (!masked)
            {
                var crt = (RectTransform)canvas.transform;
                float off = Outside(corners, crt);
                if (off > Tolerance) problems.Add($"{path}: {off:0} px off the screen");
            }

            return new Entry { Text = t, Path = path, Ink = corners };
        }

        // the ink rect of a text w x h placed in its rect by its alignment
        static Rect Align(Rect r, float w, float h, TextAnchor a)
        {
            int col = (int)a % 3, row = (int)a / 3; // col 0 left 1 centre 2 right; row 0 upper 1 middle 2 lower
            float x = col == 0 ? r.xMin : col == 1 ? r.center.x - w * 0.5f : r.xMax - w;
            float y = row == 0 ? r.yMax - h : row == 1 ? r.center.y - h * 0.5f : r.yMin;
            return new Rect(x, y, w, h);
        }

        static Vector3[] Corners(RectTransform rt, Rect local)
        {
            return new[]
            {
                rt.TransformPoint(new Vector3(local.xMin, local.yMin)), rt.TransformPoint(new Vector3(local.xMin, local.yMax)),
                rt.TransformPoint(new Vector3(local.xMax, local.yMax)), rt.TransformPoint(new Vector3(local.xMax, local.yMin)),
            };
        }

        // how far (px in the box's space) world corners reach outside a rect transform
        static float Outside(Vector3[] world, RectTransform box)
        {
            var r = box.rect;
            float worst = 0;
            foreach (var p in world)
            {
                var q = box.InverseTransformPoint(p);
                worst = Mathf.Max(worst, r.xMin - q.x, q.x - r.xMax, r.yMin - q.y, q.y - r.yMax);
            }
            return worst;
        }

        static Rect InSpace(Vector3[] world, Transform space)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in world)
            {
                var q = space.InverseTransformPoint(p);
                x0 = Mathf.Min(x0, q.x); y0 = Mathf.Min(y0, q.y); x1 = Mathf.Max(x1, q.x); y1 = Mathf.Max(y1, q.y);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        static void Overlaps(List<Entry> drawn, List<string> problems)
        {
            var byParent = new Dictionary<Transform, List<Entry>>();
            foreach (var e in drawn)
            {
                var p = e.Text.transform.parent;
                if (!p) continue;
                if (!byParent.TryGetValue(p, out var list)) byParent[p] = list = new List<Entry>();
                list.Add(e);
            }
            foreach (var kv in byParent)
            {
                var list = kv.Value;
                if (list.Count < 2) continue;
                var rects = new Rect[list.Count];
                for (int i = 0; i < list.Count; i++) rects[i] = InSpace(list[i].Ink, kv.Key);
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        float ow = Mathf.Min(rects[i].xMax, rects[j].xMax) - Mathf.Max(rects[i].xMin, rects[j].xMin);
                        float oh = Mathf.Min(rects[i].yMax, rects[j].yMax) - Mathf.Max(rects[i].yMin, rects[j].yMin);
                        if (ow > Tolerance * 2 && oh > Tolerance * 2)
                            problems.Add($"{list[i].Path}: overlaps {list[j].Text.name} by {ow:0} x {oh:0} px");
                    }
            }
        }

        // ------------------------------------------------------------------ hierarchy helpers

        static Canvas TopCanvas(Transform tr)
        {
            Canvas top = null;
            for (var p = tr; p; p = p.parent)
                if (p.TryGetComponent(out Canvas c)) top = c;
            return top;
        }

        static float RelScale(Transform t, Transform canvas)
        {
            float a = Mathf.Abs(t.lossyScale.y), b = Mathf.Abs(canvas.lossyScale.y);
            return b > 1e-6f ? a / b : 1f;
        }

        static bool Hidden(Text t)
        {
            if (t.color.a <= 0.01f) return true;
            float a = 1f;
            for (var p = t.transform; p; p = p.parent)
            {
                if (!p.TryGetComponent(out CanvasGroup g) || !g.enabled) continue;
                a *= g.alpha;
                if (a <= 0.01f) return true;
                if (g.ignoreParentGroups) break;
            }
            return false;
        }

        static bool Masks(Transform t) => t.TryGetComponent(out RectMask2D _) || t.TryGetComponent(out Mask m) && m.enabled;

        static bool UnderMask(Transform t)
        {
            for (var p = t.parent; p; p = p.parent)
                if (Masks(p)) return true;
            return false;
        }

        // the visible box a text sits in: the nearest ancestor with a graphic of its own (a panel, a plate, a button)
        static RectTransform Box(RectTransform rt)
        {
            for (var p = rt.parent; p; p = p.parent)
            {
                if (p.TryGetComponent(out Canvas _)) return null;
                if (p.TryGetComponent(out Graphic g) && g.enabled && !(g is Text) && p is RectTransform prt && prt.rect.width > 1f && prt.rect.height > 1f) return prt;
            }
            return null;
        }

        /// <summary>canvas/.../object (the object's path up to its topmost canvas).</summary>
        public static string Path(Transform t)
        {
            if (!t) return "(none)";
            var parts = new List<string>();
            for (var p = t; p; p = p.parent)
            {
                parts.Add(p.name);
                if (p.TryGetComponent(out Canvas c) && c.isRootCanvas) break;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        static string Snippet(string s)
        {
            s = s.Replace('\n', ' ').Trim();
            return s.Length <= 24 ? s : s.Substring(0, 24) + "…";
        }
    }
}
