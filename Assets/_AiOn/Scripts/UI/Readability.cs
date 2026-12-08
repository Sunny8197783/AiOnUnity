using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using AiOn.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI
{
    /// <summary>
    /// The readability spec in one place (reference canvas 1920 x 1080): the type sizes by role, the size floor, line
    /// spacing, line length, padding and the contrast colours. <see cref="UiKit.Label"/> applies it to every label it
    /// makes (sizes lifted by <see cref="Size"/>, rich-text sizes by <see cref="FloorRichSizes(string)"/>, wrapped text
    /// spaced by <see cref="Paragraph"/>); <see cref="UiKit.LabelPx"/> takes the role sizes below as they are.
    /// </summary>
    public static class Readability
    {
        // ------------------------------------------------------------------ sizes (px on the reference canvas, 글자 크기 1)

        /// <summary>Nothing on screen is drawn smaller than this.</summary>
        public const int Floor = 18;
        /// <summary>World-space prints and numerals inside small graphics (dial ticks) only.</summary>
        public const int PrintFloor = 14;
        /// <summary>Meta lines, eyebrows, key hints, chips, footnotes, sources.</summary>
        public const int Meta = 18;
        /// <summary>Small secondary text: sub-lines under a choice, captions of a picture.</summary>
        public const int Small = 20;
        /// <summary>Secondary body (21-22).</summary>
        public const int Body = 22;
        /// <summary>Primary reading text: card bodies, talk lines, notes, documents, fact lines (24-26).</summary>
        public const int Read = 25;
        /// <summary>Fact lines (the official guidance quoted on a screen): one size everywhere, primary reading text.</summary>
        public const int Fact = Read - 1;
        /// <summary>Buttons and choice labels (22-26).</summary>
        public const int Button = 24;
        /// <summary>Section headings (26-30).</summary>
        public const int Heading = 28;
        /// <summary>Screen titles (36-44).</summary>
        public const int Title = 40;
        /// <summary>HUD values (20-22).</summary>
        public const int HudValue = 21;

        // ------------------------------------------------------------------ rhythm

        /// <summary>Text.lineSpacing for wrapped text (Korean needs air).</summary>
        public const float LineSpacing = 1.15f;
        /// <summary>Space between paragraphs, in em (multiply by the font size).</summary>
        public const float ParagraphGap = 0.6f;
        /// <summary>Panel padding: at least, usual, at most (px).</summary>
        public const int PadMin = 24, Pad = 32, PadMax = 40;
        /// <summary>Gap between related items / between groups (px).</summary>
        public const int Gap = 12, GroupGap = 24;
        /// <summary>A body line holds about this many Hangul (30-42).</summary>
        public const int LineCharsMin = 30, LineChars = 36, LineCharsMax = 42;
        /// <summary>Pretendard's line height in em (ascender 0.952 + descender 0.248).</summary>
        public const float LineHeightEm = 1.2f;
        /// <summary>The largest 글자 크기 (SettingsMath.TextScale): fixed boxes must leave room for it.</summary>
        public const float MaxTextScale = 1.5f;

        // ------------------------------------------------------------------ colours

        /// <summary>Opacity of a plate behind text over the 3D world.</summary>
        public const float PlateAlpha = 0.9f;
        /// <summary>Body text on a dark plate (#F1F5F9).</summary>
        public static readonly Color Ink = new Color32(0xF1, 0xF5, 0xF9, 255);
        /// <summary>Muted text on a dark plate: never darker than this (#B8C4D0).</summary>
        public static readonly Color InkMuted = new Color32(0xB8, 0xC4, 0xD0, 255);
        /// <summary>Ink on a light paper skin (#1C2326).</summary>
        public static readonly Color PaperInk = new Color32(0x1C, 0x23, 0x26, 255);
        /// <summary>Dim text on a light paper skin: never lighter than this (#556068).</summary>
        public static readonly Color PaperDim = new Color32(0x55, 0x60, 0x68, 255);
        public const string InkHex = "#F1F5F9", InkMutedHex = "#B8C4D0", PaperInkHex = "#1C2326", PaperDimHex = "#556068";

        // ------------------------------------------------------------------ size floor

        /// <summary>
        /// An authored size lifted into the spec: 15 and under -> 18, 16 -> 19, 17 -> 20, 18 -> 20, 19 -> 21, 20 -> 22,
        /// 21-23 -> +1, 24 and over unchanged (titles do not blow up). Never smaller than the input; 0 and below unchanged.
        /// Not idempotent (18 -> 20 -> 22): apply it once, to an authored size.
        /// </summary>
        public static int Size(int authored)
        {
            if (authored <= 0) return authored;
            if (authored <= 15) return Floor;
            switch (authored)
            {
                case 16: return 19;
                case 17: return 20;
                case 18: return 20;
                case 19: return 21;
                case 20: return 22;
            }
            return authored <= 23 ? authored + 1 : authored;
        }

        /// <summary>What <see cref="UiKit.Label"/> draws an authored size at right now (lifted, then 글자 크기).</summary>
        public static int Px(int authored) => SettingsMath.Scaled(Size(authored), TextScaler.Scale);

        /// <summary>An exact size at the floor: max(size, 18). What <see cref="UiKit.LabelPx"/> uses (idempotent).</summary>
        public static int AtLeastFloor(int size) => Math.Max(Floor, size);

        // ------------------------------------------------------------------ rich text

        static readonly Regex SizeRx = new(@"<size=(\d+)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex MutedRx = new(@"<color=(#(?:9aa6ad|94a3b8|9fb0b5|8fa3a8|a3b1c2|9ca3af|8b949e)(?:ff)?)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Every &lt;size=N&gt; lifted like <see cref="Size"/> at the current 글자 크기.</summary>
        public static string FloorRichSizes(string text) => FloorRichSizes(text, TextScaler.Scale);

        /// <summary>
        /// Every &lt;size=N&gt; lifted like <see cref="Size"/> at text scale <paramref name="scale"/>. A tag may be authored
        /// (16) or already scaled by the caller (SettingsMath.Scaled(16, scale)): N / scale is taken as the authored size,
        /// so a scaled tag is not scaled twice, and a tag never gets smaller. Apply once, to the original string.
        /// </summary>
        public static string FloorRichSizes(string text, float scale)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("<size=", StringComparison.OrdinalIgnoreCase) < 0) return text;
            if (!(scale > 0)) scale = 1f;
            return SizeRx.Replace(text, m =>
            {
                if (!int.TryParse(m.Groups[1].Value, out int n)) return m.Value;
                int authored = Math.Max(1, (int)Math.Round(n / scale, MidpointRounding.AwayFromZero));
                return "<size=" + Math.Max(n, SettingsMath.Scaled(Size(authored), scale)) + ">";
            });
        }

        /// <summary>Every &lt;size=N&gt; raised to at least the floor at this scale (idempotent: safe on text read back).</summary>
        public static string ClampRichSizes(string text) => ClampRichSizes(text, TextScaler.Scale);

        public static string ClampRichSizes(string text, float scale)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("<size=", StringComparison.OrdinalIgnoreCase) < 0) return text;
            if (!(scale > 0)) scale = 1f;
            int floor = SettingsMath.Scaled(Floor, scale);
            return SizeRx.Replace(text, m => int.TryParse(m.Groups[1].Value, out int n) && n < floor ? "<size=" + floor + ">" : m.Value);
        }

        /// <summary>Every &lt;size=N&gt; times ratio (the 글자 크기 changed while the text was on screen).</summary>
        public static string RescaleRichSizes(string text, float ratio)
        {
            if (string.IsNullOrEmpty(text) || !(ratio > 0) || Math.Abs(ratio - 1f) < 0.001f || text.IndexOf("<size=", StringComparison.OrdinalIgnoreCase) < 0) return text;
            return SizeRx.Replace(text, m => int.TryParse(m.Groups[1].Value, out int n) ? "<size=" + Math.Max(1, (int)Math.Round(n * ratio, MidpointRounding.AwayFromZero)) + ">" : m.Value);
        }

        /// <summary>The smallest &lt;size=N&gt; in a text, or 0 when it has none.</summary>
        public static int SmallestRichSize(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("<size=", StringComparison.OrdinalIgnoreCase) < 0) return 0;
            int min = 0;
            foreach (Match m in SizeRx.Matches(text))
                if (int.TryParse(m.Groups[1].Value, out int n) && (min == 0 || n < min)) min = n;
            return min;
        }

        /// <summary>The dim greys of the old palette (#9aa6ad, #94a3b8, #9fb0b5 ...) brightened to <see cref="InkMutedHex"/> (dark plates only).</summary>
        public static string LiftMuted(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("<color=#", StringComparison.OrdinalIgnoreCase) < 0) return text;
            return MutedRx.Replace(text, "<color=" + InkMutedHex + ">");
        }

        /// <summary>
        /// The rich-text pass <see cref="UiKit.Label"/> runs on its text: sizes lifted, and when the label's own colour is
        /// light (so it sits on a dark plate) the old dim greys brightened. Apply once, to the original string.
        /// </summary>
        public static string Rich(string text, Color ink) => IsLight(ink) ? LiftMuted(FloorRichSizes(text)) : FloorRichSizes(text);

        /// <summary>The idempotent pass <see cref="UiKit.LabelPx"/> runs: sizes only raised to the floor, greys brightened on dark.</summary>
        public static string RichExact(string text, Color ink) => IsLight(ink) ? LiftMuted(ClampRichSizes(text)) : ClampRichSizes(text);

        /// <summary>Sets a label's text later on with the same pass as <see cref="UiKit.Label"/> (give it the original string, not t.text).</summary>
        public static void Set(Text t, string text)
        {
            if (!t) return;
            string s = Rich(text, t.color);
            if (t.text != s) t.text = s;
        }

        /// <summary>Sets a label's text with the idempotent pass (floor only; safe to call every frame).</summary>
        public static void SetExact(Text t, string text)
        {
            if (!t) return;
            string s = RichExact(text, t.color);
            if (t.text != s) t.text = s;
        }

        // ------------------------------------------------------------------ paragraphs and boxes

        /// <summary>Line spacing for wrapped text (single lines are not moved).</summary>
        public static Text Paragraph(Text t, float spacing = LineSpacing)
        {
            if (t && t.horizontalOverflow == HorizontalWrapMode.Wrap) t.lineSpacing = spacing;
            return t;
        }

        /// <summary>Height (px) of <paramref name="lines"/> lines at <paramref name="px"/> with this spacing, plus 2 px slack.</summary>
        public static float BoxHeight(int px, int lines, float spacing = LineSpacing)
        {
            lines = Math.Max(1, lines);
            return Mathf.Ceil(px * LineHeightEm * (1f + (lines - 1) * spacing)) + 2f;
        }

        /// <summary>The height a fixed box needs so <paramref name="lines"/> lines of an authored size still fit at 글자 크기 아주 크게 (1.5).</summary>
        public static float RoomFor(int px, int lines, float spacing = LineSpacing) => BoxHeight(SettingsMath.Scaled(px, MaxTextScale), lines, spacing);

        /// <summary>Width (px) of a line of about <paramref name="hangul"/> Hangul at <paramref name="px"/> (spaces included).</summary>
        public static float LineWidth(int px, int hangul = LineChars) => Mathf.Round(px * hangul * 0.92f);

        /// <summary>A paragraph gap (px) for text of this size.</summary>
        public static float GapAfter(int px) => Mathf.Ceil(px * ParagraphGap);

        // ------------------------------------------------------------------ contrast

        /// <summary>Perceived brightness 0..1 (Rec. 601 on the gamma values).</summary>
        public static float Brightness(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        /// <summary>A light text colour (it belongs on a dark plate).</summary>
        public static bool IsLight(Color c) => Brightness(c) > 0.5f;

        /// <summary>WCAG relative luminance of an sRGB colour.</summary>
        public static float Luminance(Color c)
        {
            static float Lin(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);
        }

        /// <summary>WCAG contrast ratio (1..21) between two opaque colours.</summary>
        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>A grey that is neither ink nor paper dim: unreadable on dark plates and on paper alike (grey-on-grey).</summary>
        public static bool IsMidGrey(Color c)
        {
            Color.RGBToHSV(c, out _, out float s, out _);
            float b = Brightness(c);
            return s < 0.25f && b > 0.40f && b < 0.70f;
        }

        // ------------------------------------------------------------------ exemptions (small prints the audit lets through)

        static readonly HashSet<Text> Exempt = new();
        // destroyed texts leave the set when it has doubled since the last sweep (bag tiles' stars are rebuilt on every
        // click), so it stays about the size of the live prints (the same pattern as TextScaler's registry)
        const int ExemptSweepFloor = 128;
        static int _exemptSweepAt = ExemptSweepFloor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Exempt.Clear(); _exemptSweepAt = ExemptSweepFloor; }

        /// <summary>A text allowed down to <see cref="PrintFloor"/> (a numeral inside a small graphic).</summary>
        public static void MarkExempt(Text t)
        {
            if (t) Exempt.Add(t);
            if (Exempt.Count >= _exemptSweepAt) { SweepExempt(); _exemptSweepAt = Math.Max(ExemptSweepFloor, Exempt.Count * 2); }
        }

        public static bool IsExempt(Text t) => t && Exempt.Contains(t);

        /// <summary>Drops destroyed texts from the exemption list.</summary>
        public static void SweepExempt() => Exempt.RemoveWhere(t => !t);
    }
}
