// 손으로 익히기 (hands-on benches): what is drawn over the 3D picture, as a modelling viewport does it. Each labelled part
// gets a callout: a dot on the part, a thin leader line with one elbow, and a small name plate out to the side it is on
// (plates on one side never overlap; a part turned away from the camera loses its callout). The part under the pointer
// gets selection brackets round its box, and a small hint by the cursor says what a press or a drag will do there.
// A part that is dragged shows its travel: a thin line from where it sits to where it comes free, with a dot running
// along it, so the hand knows which way to pull before it pulls.
// Everything follows the camera every frame; with reduce motion nothing pulses.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.HandsOn
{
    public sealed class HandsOnOverlay
    {
        /// <summary>The name plate sits this far out from its dot and this far above it (canvas units); plates keep this much apart.</summary>
        public const float Reach = 104f, Rise = 44f, Spacing = 36f;
        /// <summary>A name plate's padding round its label (canvas units: each side, above and below).</summary>
        public const float PlatePadX = 12f, PlatePadY = 5f;
        /// <summary>The cursor hint wraps past this width (canvas units) instead of running across the picture.</summary>
        public const float HintMaxWidth = 460f;

        /// <summary>A name plate's height for its label's font size (one line, Pretendard's 1.2 em; pure; tested).</summary>
        public static float PlateHeight(int fontSize) => Mathf.Ceil(fontSize * Readability.LineHeightEm) + 2f * PlatePadY;

        /// <summary>How far apart plates on one side are kept: never nearer than a plate's height and a small gap (pure; tested).</summary>
        public static float SpacingFor(float plateHeight) => Mathf.Max(Spacing, plateHeight + 6f);

        sealed class Callout
        {
            public HandsOnPart Part;
            public RectTransform Root, Dot, Pulse, Seg1, Seg2, Plate;
            public Image DotImg, PulseImg, Seg1Img, Seg2Img, PlateImg;
            public Text Label;
            public CanvasGroup Group;
            public float Alpha, Width;
            public int Side;
            public Vector2 At, Want;
            public bool Placed, Visible;
            public string Shown;
            public bool ShownLit;
            public int ShownSize;
        }

        readonly RectTransform _stage;
        readonly HandsOnStudio _studio;
        readonly bool _reduce;
        readonly RectTransform _layer;
        readonly Dictionary<HandsOnPart, Callout> _callouts = new();
        readonly List<Callout> _order = new();

        readonly RectTransform[] _bracket = new RectTransform[8];
        readonly CanvasGroup _bracketGroup;
        Rect _bracketRect;
        HandsOnPart _bracketPart;
        float _bracketAlpha;

        readonly RectTransform _guideLine, _guideEnd, _guideDot;
        readonly CanvasGroup _guideGroup;
        float _guideAlpha;

        readonly RectTransform _hint;
        readonly Text _hintText;
        readonly CanvasGroup _hintGroup;
        float _hintAlpha;
        string _hintShown;
        int _hintSize;

        // the name plates sit on the 3D picture: dense enough (Readability.PlateAlpha) that a pale part never shows through
        static readonly Color Line = new(1f, 1f, 1f, 0.5f), PlateColor = new(0.02f, 0.03f, 0.04f, 0.92f);

        public HandsOnOverlay(RectTransform stage, HandsOnStudio studio, bool reduceMotion)
        {
            _stage = stage; _studio = studio; _reduce = reduceMotion;
            _layer = UiKit.Rect("Overlay", stage);
            UiKit.Fill(_layer);

            var br = UiKit.Rect("Brackets", _layer);
            UiKit.Fill(br);
            _bracketGroup = br.gameObject.AddComponent<CanvasGroup>();
            _bracketGroup.alpha = 0; _bracketGroup.blocksRaycasts = false; _bracketGroup.interactable = false;
            for (int i = 0; i < 8; i++)
            {
                _bracket[i] = UiKit.Box("B" + i, br, HudTheme.Accent).rectTransform;
                _bracket[i].anchorMin = _bracket[i].anchorMax = Vector2.zero;
            }

            var guide = UiKit.Rect("Guide", _layer);
            UiKit.Fill(guide);
            _guideGroup = guide.gameObject.AddComponent<CanvasGroup>();
            _guideGroup.alpha = 0; _guideGroup.blocksRaycasts = false; _guideGroup.interactable = false;
            var accent = HudTheme.Accent;
            _guideLine = UiKit.Box("Line", guide, new Color(accent.r, accent.g, accent.b, 0.7f)).rectTransform;
            var end = UiKit.Box("End", guide, accent); end.sprite = HudDraw.RingSprite; _guideEnd = end.rectTransform;
            var dot = UiKit.Box("Dot", guide, Color.white); dot.sprite = HudDraw.DiscSprite; _guideDot = dot.rectTransform;
            foreach (var rt in new[] { _guideLine, _guideEnd, _guideDot }) rt.anchorMin = rt.anchorMax = Vector2.zero;
            _guideLine.pivot = new Vector2(0, 0.5f);
            _guideEnd.pivot = _guideDot.pivot = new Vector2(0.5f, 0.5f);
            _guideEnd.sizeDelta = new Vector2(20, 20);
            _guideDot.sizeDelta = new Vector2(8, 8);

            var hint = HudTheme.Plate("CursorHint", _layer, true);
            _hint = hint.rectTransform;
            _hint.anchorMin = _hint.anchorMax = Vector2.zero; _hint.pivot = new Vector2(0, 1);
            _hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            _hintGroup.alpha = 0; _hintGroup.blocksRaycasts = false; _hintGroup.interactable = false;
            _hintText = UiKit.LabelPx("Text", _hint, "", HudTheme.Label, HudTheme.Text, TextAnchor.MiddleCenter);
            UiKit.Fill(_hintText.rectTransform, 14, 6);
        }

        /// <summary>
        /// Lifts the cursor hint over everything on the stage (the "지금" plate, the action row, the view pad) while the
        /// callouts and brackets stay under them. Call once the stage's chrome is built. The overlay layer fills the
        /// stage, so the hint keeps the same coordinates.
        /// </summary>
        public void RaiseHint()
        {
            if (!_hint || !_stage) return;
            _hint.SetParent(_stage, false);
            _hint.SetAsLastSibling();
        }

        /// <summary>A viewport point (0..1 from the lower left) in the stage's own units from its lower left corner.</summary>
        public Vector2 ToStage(Vector2 viewport) => Vector2.Scale(viewport, _stage.rect.size);

        Callout Make(HandsOnPart part)
        {
            var c = new Callout { Part = part };
            c.Root = UiKit.Rect("Callout_" + part.Id, _layer);
            UiKit.Fill(c.Root);
            c.Root.SetAsFirstSibling(); // under the brackets and the cursor hint
            c.Group = c.Root.gameObject.AddComponent<CanvasGroup>();
            c.Group.alpha = 0; c.Group.blocksRaycasts = false; c.Group.interactable = false;
            c.Seg1Img = UiKit.Box("Seg1", c.Root, Line); c.Seg1 = c.Seg1Img.rectTransform;
            c.Seg2Img = UiKit.Box("Seg2", c.Root, Line); c.Seg2 = c.Seg2Img.rectTransform;
            c.PulseImg = UiKit.Box("Pulse", c.Root, HudTheme.Warn); c.PulseImg.sprite = HudDraw.RingSprite; c.Pulse = c.PulseImg.rectTransform;
            c.DotImg = UiKit.Box("Dot", c.Root, Color.white); c.DotImg.sprite = HudDraw.DiscSprite; c.Dot = c.DotImg.rectTransform;
            c.PlateImg = HudTheme.Plate("Plate", c.Root, true); c.PlateImg.color = PlateColor; c.Plate = c.PlateImg.rectTransform;
            c.Label = UiKit.LabelPx("Label", c.Plate, "", HudTheme.Label, HudTheme.Text, TextAnchor.MiddleCenter);
            c.Label.horizontalOverflow = HorizontalWrapMode.Overflow; // a name is one line; the plate is sized to it
            UiKit.Fill(c.Label.rectTransform, PlatePadX - 4f, 0);
            foreach (var rt in new[] { c.Seg1, c.Seg2, c.Pulse, c.Dot, c.Plate }) rt.anchorMin = rt.anchorMax = Vector2.zero;
            c.Seg1.pivot = c.Seg2.pivot = new Vector2(0, 0.5f);
            c.Dot.pivot = c.Pulse.pivot = new Vector2(0.5f, 0.5f);
            c.Dot.sizeDelta = new Vector2(9, 9);
            _callouts[part] = c;
            return c;
        }

        static void Segment(RectTransform rt, Vector2 a, Vector2 b, float thick)
        {
            var d = b - a;
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(d.magnitude, thick);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// Pushes plates on one side apart so none is nearer than spacing to the next (y, top first), keeping them as
        /// near their wanted heights as that allows (pure; tested).
        /// </summary>
        public static void Spread(List<float> ys, float spacing)
        {
            // ys sorted descending by the caller: push each one down under the one above it
            for (int i = 1; i < ys.Count; i++)
                if (ys[i - 1] - ys[i] < spacing) ys[i] = ys[i - 1] - spacing;
        }

        readonly List<Callout> _side = new();
        readonly List<float> _ys = new();

        /// <summary>One frame. pointer: the pointer in stage units from the lower left. hint: the cursor hint (null: none).</summary>
        public void Tick(float dt, HandsOnPart hover, Vector2 pointer, bool pointerInside, string hint)
        {
            var size = _stage.rect.size;
            float cx = ToStage(_studio.ViewportOf(_studio.ToWorld(_studio.HomeCentre), out _)).x;

            // ---- callouts
            _order.Clear();
            foreach (var part in _studio.Parts)
            {
                if (string.IsNullOrEmpty(part.Label)) continue;
                if (!_callouts.TryGetValue(part, out var c)) c = Make(part);
                bool show = part.Alive && part.Labelled;
                Vector2 p = default;
                if (show)
                {
                    p = ToStage(_studio.ViewportOf(part.WorldLabelPoint, out bool front));
                    show = front && p.x > 12 && p.x < size.x - 12 && p.y > 12 && p.y < size.y - 12 && _studio.Facing(part) > 0.1f;
                }
                c.Visible = show;
                c.Alpha = Mathf.MoveTowards(c.Alpha, show ? 1f : 0f, dt * (show ? 6f : 9f));
                c.Group.alpha = c.Alpha;
                if (!show) { if (c.Alpha <= 0) c.Placed = false; continue; }
                // the side it is on, with a little stickiness so a part near the middle does not flip every frame
                if (c.Side == 0 || Mathf.Abs(p.x - cx) > 26f) c.Side = p.x >= cx ? 1 : -1;
                c.At = p;
                c.Want = new Vector2(p.x + c.Side * Reach, p.y + Rise);
                string text = part.Lit ? part.Label + " ✓" : part.Label;
                if (c.Shown != text || c.ShownLit != part.Lit || c.ShownSize != c.Label.fontSize)
                {
                    c.Shown = text; c.ShownLit = part.Lit; c.ShownSize = c.Label.fontSize; // 글자 크기 changed: measured again
                    c.Label.text = AiOn.Game.EasyKorean.Of(text);
                    c.Label.color = part.Lit ? HudTheme.Accent : HudTheme.Text;
                    c.Width = Mathf.Max(64f, Mathf.Ceil(c.Label.preferredWidth) + 2f * PlatePadX);
                }
                _order.Add(c);
            }
            // one height for every plate (one line at the labels' size), and plates kept at least that far apart
            float plateH = 30f;
            foreach (var c in _order) plateH = Mathf.Max(plateH, PlateHeight(c.Label.fontSize));
            float spacing = SpacingFor(plateH);
            for (int side = -1; side <= 1; side += 2)
            {
                _side.Clear(); _ys.Clear();
                foreach (var c in _order) if (c.Side == side) _side.Add(c);
                _side.Sort((a, b) => b.Want.y.CompareTo(a.Want.y));
                foreach (var c in _side) _ys.Add(c.Want.y);
                Spread(_ys, spacing);
                for (int i = 0; i < _side.Count; i++) _side[i].Want.y = _ys[i];
            }
            float pulse = _reduce ? 0.5f : Mathf.Repeat(Time.unscaledTime * 0.9f, 1f);
            foreach (var c in _order)
            {
                // inside the picture, and the plate eases to its place so a turning view does not make it jitter
                float halfH = plateH / 2f;
                c.Want.x = Mathf.Clamp(c.Want.x, c.Side > 0 ? 8f : c.Width + 8f, c.Side > 0 ? size.x - c.Width - 8f : size.x - 8f);
                c.Want.y = Mathf.Clamp(c.Want.y, halfH + 6f, size.y - halfH - 6f);
                var plateAt = c.Placed ? Vector2.Lerp((Vector2)c.Plate.anchoredPosition, c.Want, 1f - Mathf.Exp(-16f * dt)) : c.Want;
                c.Placed = true;
                c.Plate.pivot = new Vector2(c.Side > 0 ? 0f : 1f, 0.5f);
                c.Plate.anchoredPosition = plateAt;
                c.Plate.sizeDelta = new Vector2(c.Width, halfH * 2f);
                var elbow = new Vector2(c.At.x + c.Side * Mathf.Min(Mathf.Abs(plateAt.y - c.At.y), Mathf.Abs(plateAt.x - c.At.x) * 0.7f), plateAt.y);
                Segment(c.Seg1, c.At, elbow, 1.5f);
                Segment(c.Seg2, elbow, plateAt, 1.5f);
                c.Dot.anchoredPosition = c.At;
                var tint = c.Part.Lit ? HudTheme.Accent : c.Part.Attention ? HudTheme.Warn : Color.white;
                c.DotImg.color = tint;
                var lc = c.Part.Lit ? new Color(HudTheme.Accent.r, HudTheme.Accent.g, HudTheme.Accent.b, 0.7f) : Line;
                c.Seg1Img.color = c.Seg2Img.color = lc;
                // the part the step is about: a ring opening out from its dot, again and again
                bool ring = c.Part.Attention && !c.Part.Lit;
                c.PulseImg.enabled = ring;
                if (ring)
                {
                    c.Pulse.anchoredPosition = c.At;
                    float s = Mathf.Lerp(12f, 40f, pulse);
                    c.Pulse.sizeDelta = new Vector2(s, s);
                    c.PulseImg.color = new Color(HudTheme.Warn.r, HudTheme.Warn.g, HudTheme.Warn.b, _reduce ? 0.7f : 0.9f * (1f - pulse));
                }
            }

            // ---- selection brackets round the hovered part
            bool hasRect = false;
            Rect want = default;
            if (hover != null && hover.Alive && _studio.ScreenRect(hover, out var vr))
            {
                var a = ToStage(vr.min); var b = ToStage(vr.max);
                want = Rect.MinMaxRect(a.x - 8, a.y - 8, b.x + 8, b.y + 8);
                hasRect = want.width < size.x * 0.95f || want.height < size.y * 0.95f;
            }
            if (hasRect)
            {
                if (_bracketPart != hover || _bracketAlpha <= 0.01f) _bracketRect = want;
                else
                {
                    float k = 1f - Mathf.Exp(-24f * dt);
                    _bracketRect = Rect.MinMaxRect(Mathf.Lerp(_bracketRect.xMin, want.xMin, k), Mathf.Lerp(_bracketRect.yMin, want.yMin, k),
                        Mathf.Lerp(_bracketRect.xMax, want.xMax, k), Mathf.Lerp(_bracketRect.yMax, want.yMax, k));
                }
                _bracketPart = hover;
                LayBrackets(_bracketRect);
            }
            _bracketAlpha = Mathf.MoveTowards(_bracketAlpha, hasRect ? 1f : 0f, dt * (hasRect ? 9f : 6f));
            _bracketGroup.alpha = _bracketAlpha;

            // ---- the cursor hint
            bool showHint = pointerInside && !string.IsNullOrEmpty(hint);
            if (showHint)
            {
                if (_hintShown != hint || _hintSize != _hintText.fontSize)
                {
                    _hintShown = hint; _hintSize = _hintText.fontSize;
                    _hintText.text = AiOn.Game.EasyKorean.Of(hint);
                    // the width first (one line up to HintMaxWidth, then it wraps): the wrapped height is measured at
                    // the label's current width
                    float hw = Mathf.Min(HintMaxWidth, Mathf.Ceil(_hintText.preferredWidth) + 32f);
                    _hint.sizeDelta = new Vector2(hw, _hint.sizeDelta.y);
                    _hint.sizeDelta = new Vector2(hw, Mathf.Max(PlateHeight(_hintText.fontSize) + 4f, Mathf.Ceil(_hintText.preferredHeight) + 14f));
                }
                var at = pointer + new Vector2(20, -24);
                at.x = Mathf.Clamp(at.x, 6f, size.x - _hint.sizeDelta.x - 6f);
                at.y = Mathf.Clamp(at.y, _hint.sizeDelta.y + 6f, size.y - 6f);
                _hint.anchoredPosition = at;
            }
            _hintAlpha = Mathf.MoveTowards(_hintAlpha, showHint ? 1f : 0f, dt * (showHint ? 10f : 7f));
            _hintGroup.alpha = _hintAlpha;
        }

        /// <summary>
        /// The drag guide (stage units from the lower left): a line from where the part sits to where the drag takes
        /// it, a ring at that end, a dot running along it (still, in the middle, with reduce motion).
        /// </summary>
        public void Guide(float dt, bool show, Vector2 from, Vector2 to)
        {
            if (show)
            {
                Segment(_guideLine, from, to, 2f);
                _guideEnd.anchoredPosition = to;
                float k = _reduce ? 0.5f : Mathf.Repeat(Time.unscaledTime * 0.85f, 1f);
                _guideDot.anchoredPosition = Vector2.Lerp(from, to, k * k * (3f - 2f * k));
            }
            _guideAlpha = Mathf.MoveTowards(_guideAlpha, show ? 1f : 0f, dt * (show ? 8f : 6f));
            _guideGroup.alpha = _guideAlpha;
        }

        void LayBrackets(Rect r)
        {
            float len = Mathf.Clamp(Mathf.Min(r.width, r.height) * 0.28f, 8f, 22f);
            const float t = 2f;
            // each corner: one bar along x, one along y
            Bar(0, r.xMin, r.yMax, len, t, 0, 1); Bar(1, r.xMin, r.yMax, t, len, 0, 1);
            Bar(2, r.xMax, r.yMax, len, t, 1, 1); Bar(3, r.xMax, r.yMax, t, len, 1, 1);
            Bar(4, r.xMin, r.yMin, len, t, 0, 0); Bar(5, r.xMin, r.yMin, t, len, 0, 0);
            Bar(6, r.xMax, r.yMin, len, t, 1, 0); Bar(7, r.xMax, r.yMin, t, len, 1, 0);
        }

        void Bar(int i, float x, float y, float w, float h, float px, float py)
        {
            var rt = _bracket[i];
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
