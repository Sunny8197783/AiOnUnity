// Staged scenes (StagePresentation.Active): the palette of each stage skin, the pure placement of the choice chips
// beside a point in the world, and the toast plate. The placement math is EditMode-tested.
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Readable
{
    /// <summary>The colours a staged talk plate and its choice chips are drawn in.</summary>
    public sealed class StageLook
    {
        public string Skin;
        public Color Plate, Chip, ChipOff, Cap, Ink, Dim, Accent;
        /// <summary>A light plate with dark ink (paper): the pale voice colours and the dark key-cap ink do not hold on it.</summary>
        public bool Light;

        static Color Hex(string s, float a = 1f) { ColorUtility.TryParseHtmlString(s, out var c); c.a = a; return c; }

        static StageLook Make(string skin, Color plate, Color ink, Color dim, Color accent, bool light = false)
        {
            var flat = plate; flat.a = 1;
            Color Mix(Color tint, float k) { var c = Color.Lerp(flat, tint, k); c.a = Mathf.Max(plate.a, 0.94f); return c; }
            return new StageLook
            {
                Skin = skin, Plate = plate, Ink = ink, Dim = dim, Accent = accent, Light = light,
                Chip = Mix(light ? Color.black : Color.white, 0.05f), ChipOff = Mix(Color.black, light ? 0.10f : 0.35f), Cap = Mix(light ? Color.black : Color.white, 0.16f),
            };
        }

        /// <summary>The look for a stage skin: null (the HUD's slate), "phone", "intercom", "desk", "night", "paper". Unknown names read as null.</summary>
        public static StageLook Of(string skin)
        {
            switch (skin)
            {
                case "phone": return Make(skin, new Color(0.05f, 0.07f, 0.1f, 0.94f), UiKit.Ink, UiKit.Dim, Hex("#8cc2ff"));
                // muted lines no darker than the spec's #B8C4D0 on the dark plates (a tint of each skin), paper's dim no lighter than #556068
                case "intercom": return Make(skin, new Color(0.04f, 0.08f, 0.07f, 0.94f), Hex("#e3f5ea"), Hex("#b3d1c1"), Hex("#7fe0a0"));
                case "desk": return Make(skin, new Color(0.11f, 0.09f, 0.07f, 0.93f), Hex("#f5efe4"), Hex("#d0c5b4"), UiKit.Amber);
                case "night": return Make(skin, new Color(0.02f, 0.03f, 0.05f, 0.92f), Hex("#e6ecf2"), Hex("#b8c4d0"), Hex("#9db8e8"));
                case "paper": return Make(skin, Hex("#f4f0e7", 0.97f), Readability.PaperInk, Readability.PaperDim, Hex("#8a4f00"), light: true);
                default: return Make(null, HudTheme.SlateDense, UiKit.Ink, UiKit.Dim, UiKit.Teal);
            }
        }
    }

    /// <summary>Where the staged choice chips sit (canvas units, origin at the screen centre). Pure.</summary>
    public static class StagePlacement
    {
        /// <summary>Between the anchor and the chips; from the safe area's edge.</summary>
        public const float Gap = 64f, Margin = 36f;

        /// <summary>A viewport point (0..1) on a canvas of this size, from its centre.</summary>
        public static Vector2 ToCanvas(Vector2 viewport, Vector2 canvasSize) => new((viewport.x - 0.5f) * canvasSize.x, (viewport.y - 0.5f) * canvasSize.y);

        /// <summary>The screen's safe area (pixels) on the canvas.</summary>
        public static Rect SafeBounds(Rect safePixels, Vector2 screen, Vector2 canvasSize)
        {
            if (screen.x <= 0 || screen.y <= 0) return new Rect(-canvasSize.x * 0.5f, -canvasSize.y * 0.5f, canvasSize.x, canvasSize.y);
            var min = ToCanvas(new Vector2(safePixels.xMin / screen.x, safePixels.yMin / screen.y), canvasSize);
            var max = ToCanvas(new Vector2(safePixels.xMax / screen.x, safePixels.yMax / screen.y), canvasSize);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// The bounds with their bottom raised so a list placed in them (Place, Clamp) stays this far above a plate at
        /// the foot of the screen. floor: the lowest y the list's bottom edge may reach (canvas units from the centre).
        /// </summary>
        public static Rect Above(Rect bounds, float floor)
        {
            float yMin = Mathf.Min(Mathf.Max(bounds.yMin, floor - Margin), bounds.yMax);
            return Rect.MinMaxRect(bounds.xMin, yMin, bounds.xMax, bounds.yMax);
        }

        /// <summary>Whether the anchor is on screen (inside the bounds, a margin in).</summary>
        public static bool InView(Vector2 anchor, Rect bounds) =>
            anchor.x >= bounds.xMin + Margin && anchor.x <= bounds.xMax - Margin && anchor.y >= bounds.yMin + Margin && anchor.y <= bounds.yMax - Margin;

        /// <summary>The side the chips take: as asked ("left" / "right"), else away from the anchor (the half with more room).</summary>
        public static bool Left(Vector2 anchor, Rect bounds, string side) => side == "left" || (side != "right" && anchor.x >= bounds.center.x);

        /// <summary>The centre of a list of this size beside the anchor, kept inside the bounds.</summary>
        public static Vector2 Place(Vector2 anchor, Vector2 size, Rect bounds, string side)
        {
            bool left = Left(anchor, bounds, side);
            float x = left ? anchor.x - Gap - size.x * 0.5f : anchor.x + Gap + size.x * 0.5f;
            return Clamp(new Vector2(x, anchor.y), size, bounds);
        }

        /// <summary>The centre of a list in the lower third: centred, its bottom edge this far above the bounds' bottom.</summary>
        public static Vector2 LowerThird(Vector2 size, Rect bounds, float bottom) => Clamp(new Vector2(bounds.center.x, bounds.yMin + bottom + size.y * 0.5f), size, bounds);

        public static Vector2 Clamp(Vector2 centre, Vector2 size, Rect bounds)
        {
            float hx = size.x * 0.5f, hy = size.y * 0.5f;
            float x0 = bounds.xMin + Margin + hx, x1 = bounds.xMax - Margin - hx, y0 = bounds.yMin + Margin + hy, y1 = bounds.yMax - Margin - hy;
            return new Vector2(x0 > x1 ? bounds.center.x : Mathf.Clamp(centre.x, x0, x1), y0 > y1 ? bounds.center.y : Mathf.Clamp(centre.y, y0, y1));
        }

        /// <summary>Where the leader meets the list: the middle of the edge facing the anchor.</summary>
        public static Vector2 LeaderEnd(Vector2 anchor, Vector2 centre, Vector2 size) =>
            new(centre.x + (anchor.x >= centre.x ? size.x * 0.5f : -size.x * 0.5f), Mathf.Clamp(anchor.y, centre.y - size.y * 0.5f + 12, centre.y + size.y * 0.5f - 12));

        /// <summary>A line from a to b as a length and an angle in degrees (counter-clockwise from +x).</summary>
        public static (float length, float angle) Leader(Vector2 a, Vector2 b)
        {
            var d = b - a;
            return (d.magnitude, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }

    /// <summary>
    /// One toast: an icon and the source tag on the first row, the text under it, the label's colour down the left edge.
    /// The child named "Text" holds the text as given (ToastQueue.RepeatIndex reads it back from there).
    /// </summary>
    static class ToastView
    {
        public static Image Build(Transform parent, string key, string tagText, Color tagColor, string text)
        {
            // the source as an eyebrow (meta size, bold, its colour), the notice under it as secondary body, 1.15 spaced
            var bg = HudTheme.Plate(key, parent, dense: true);
            ReadableUi.Col(bg, 22, 20, 12, 14, 6);
            ReadableUi.Bar(bg.transform, tagColor, 4, 8);
            var head = UiKit.Rect("Head", bg.transform);
            ReadableUi.Row(head, 0, 0, 0, 0, 8, TextAnchor.MiddleLeft);
            float icon = Mathf.Round(19 * ReadableUi.Grow);
            ReadableUi.Fixed(IconView.Make("Icon", head, ToastLook.Icon(key), icon, tagColor, 2.2f), icon, icon);
            UiKit.LabelPx("Tag", head, tagText, Readability.Meta, tagColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            var body = UiKit.LabelPx("Text", bg.transform, "", Readability.Body, UiKit.Ink);
            body.text = text ?? ""; // as given (StoryOverlay already ran the readability pass): the queue compares it with the next toast's text
            return bg;
        }
    }
}
