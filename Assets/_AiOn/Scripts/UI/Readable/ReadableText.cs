// Pure text rules behind the readable story surfaces (cards, talk, choices): what kind of block a card paragraph is,
// which numbers get an accent, and how a line is revealed a letter at a time. No UnityEngine: EditMode-tested.
// Nothing here changes a sentence: the text handed to speech (OverlaySpeech) and to 쉬운 한국어 stays as the story wrote it;
// these rules only decide how the same words are laid out.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace AiOn.UI.Readable
{
    /// <summary>How a card paragraph is drawn.</summary>
    public enum BlockKind
    {
        /// <summary>The opening sentence, a size larger.</summary>
        Lead,
        /// <summary>A plain paragraph.</summary>
        Body,
        /// <summary>A line that starts with a mark ("· ", "✓ ", "○ ", "1. "): the mark sits in its own column.</summary>
        Bullet,
        /// <summary>"label: value" or "key — text": a row of a two-column table.</summary>
        KeyValue,
        /// <summary>"A → B → C": step chips with arrows between them.</summary>
        Chain,
        /// <summary>A lead-in ending "▸" and what it introduces: a tinted box.</summary>
        Callout,
        /// <summary>Small print (a source, a disclaimer): gathered into the footer strip.</summary>
        Citation,
    }

    /// <summary>One card paragraph, taken apart for drawing. Raw is the paragraph exactly as passed.</summary>
    public sealed class Block
    {
        public BlockKind Kind;
        public string Raw;
        /// <summary>The words to draw (rich-text tags kept): the bullet's text, the value, what follows "▸".</summary>
        public string Text;
        /// <summary>Bullet: the mark and the colour the story gave it (null: the skin's).</summary>
        public string Mark, MarkColor;
        /// <summary>KeyValue: the key. Chain: its label (null: none). Callout: the lead-in without "▸".</summary>
        public string Head;
        /// <summary>Small print that belongs to this paragraph (a trailing grey note, a "— source" line), drawn under it.</summary>
        public string Note;
        /// <summary>Chain: the steps in order.</summary>
        public IReadOnlyList<string> Steps;
        /// <summary>The key and value this paragraph would have as a table row, when only its second dash kept it a sentence.</summary>
        internal string RowKey, RowValue;
    }

    public static class ReadableText
    {
        /// <summary>A whole paragraph set this small (px at text scale 1) or smaller is small print.</summary>
        public const int SmallPrint = 20;
        /// <summary>Longest key of a key-value row, lead-in of a callout, step of a chain, opening sentence drawn as the lead.</summary>
        public const int KeyMax = 18, CalloutHeadMax = 30, StepMax = 34, LeadMax = 80;

        const string Marks = "·•∙✓✔○◯◇◆▪■□△▲✕✗×※☐☑";
        static readonly Regex TagRx = new(@"</?(?:color|size|b|i|material)(?:=[^<>]*)?>", RegexOptions.IgnoreCase);
        static readonly Regex ColorTagRx = new(@"</?color(?:=[^<>]*)?>", RegexOptions.IgnoreCase);
        static readonly Regex SizeOpenRx = new(@"<size=(\d+)>", RegexOptions.IgnoreCase);
        static readonly Regex BulletRx = new(@"^\s*(?:<color=(#[0-9A-Fa-f]{3,8})>\s*([" + Marks + @"])\s*</color>|([" + Marks + @"]))\s+(\S.*)$", RegexOptions.Singleline);
        static readonly Regex NumberedRx = new(@"^\s*(\d{1,2})[.)]\s+(\S.*)$", RegexOptions.Singleline);
        static readonly Regex NoteRx = new(@"\s*<size=\d+>\s*<color=#[0-9A-Fa-f]{3,8}>([^<]+)</color>\s*</size>\s*$", RegexOptions.IgnoreCase);
        static readonly Regex LeadCloseRx = new(@"^(?:\s*</(?:color|size|b|i)>)+", RegexOptions.IgnoreCase);
        static readonly Regex SecondLabelRx = new(@" · [^·:]{1,12}: ");
        static readonly char[] SentenceEnd = { '.', '?', '!' };
        static readonly char[] KeyStops = { '.', '?', '!', '"', '“', '”', ',' };

        // ------------------------------------------------------------------ tags

        /// <summary>The text without its rich-text tags (colour, size, bold, italic). Other angle brackets stay.</summary>
        public static string Strip(string text) => string.IsNullOrEmpty(text) ? "" : TagRx.Replace(text, "");

        /// <summary>How many letters the reader sees (tags do not count).</summary>
        public static int VisibleLength(string text) => Strip(text).Length;

        /// <summary>The text without its colour tags (a paper card draws in its own ink).</summary>
        public static string StripColor(string text) => string.IsNullOrEmpty(text) ? "" : ColorTagRx.Replace(text, "");

        /// <summary>Every opening tag has its closing tag, in order.</summary>
        public static bool Balanced(string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            var open = new List<string>();
            foreach (Match m in TagRx.Matches(text))
            {
                string name = TagName(m.Value);
                if (m.Value[1] != '/') { open.Add(name); continue; }
                if (open.Count == 0 || open[open.Count - 1] != name) return false;
                open.RemoveAt(open.Count - 1);
            }
            return open.Count == 0;
        }

        static string TagName(string tag)
        {
            int from = tag[1] == '/' ? 2 : 1, to = from;
            while (to < tag.Length && char.IsLetter(tag[to])) to++;
            return tag.Substring(from, to - from).ToLowerInvariant();
        }

        /// <summary>One tag pair around the whole text: its name ("size", "color"), its value and what is inside.</summary>
        public static bool TryUnwrap(string text, out string name, out string value, out string inner)
        {
            name = value = inner = null;
            if (string.IsNullOrEmpty(text)) return false;
            var t = text.Trim();
            var first = TagRx.Match(t);
            if (!first.Success || first.Index != 0 || first.Value[1] == '/') return false;
            int depth = 0;
            foreach (Match m in TagRx.Matches(t))
            {
                depth += m.Value[1] == '/' ? -1 : 1;
                if (depth < 0) return false;
                if (depth > 0) continue;
                if (m.Index + m.Length != t.Length) return false;
                name = TagName(first.Value);
                int eq = first.Value.IndexOf('=');
                value = eq > 0 ? first.Value.Substring(eq + 1, first.Value.Length - eq - 2) : null;
                inner = t.Substring(first.Length, m.Index - first.Length);
                return true;
            }
            return false;
        }

        /// <summary>
        /// &lt;size=N&gt; tags at the 글자 크기 setting: a size tag is absolute and the text scaler only rescales a label's own
        /// font size, so small print written as a tag would stay small at 150 %.
        /// </summary>
        public static string ScaleSizes(string text, float scale)
        {
            if (string.IsNullOrEmpty(text) || scale <= 0 || Math.Abs(scale - 1f) < 0.001f) return text ?? "";
            return SizeOpenRx.Replace(text, m => "<size=" + Math.Max(1, (int)Math.Round(int.Parse(m.Groups[1].Value) * scale, MidpointRounding.AwayFromZero)) + ">");
        }

        // ------------------------------------------------------------------ paragraphs

        /// <summary>
        /// The card's paragraphs as blocks, in order (empty ones dropped). scale: the 글자 크기 setting, for cards that
        /// scale their own size tags. The first plain paragraph of a card with more to say is the lead.
        /// </summary>
        public static List<Block> Classify(IReadOnlyList<string> body, float scale = 1f)
        {
            var list = new List<Block>();
            if (body == null) return list;
            foreach (var p in body)
                if (!string.IsNullOrWhiteSpace(p)) list.Add(One(p, scale));
            // "key — text — more" next to key-value lines is a row of that table (the key list), not a sentence with an
            // aside: forward, then backward, so a run of them joins from either end
            for (int pass = 0; pass < 2; pass++)
                for (int k = pass == 0 ? 0 : list.Count - 1; k >= 0 && k < list.Count; k += pass == 0 ? 1 : -1)
                {
                    var b = list[k];
                    if (b.Kind != BlockKind.Body || b.RowKey == null) continue;
                    bool inTable = (k > 0 && list[k - 1].Kind == BlockKind.KeyValue) || (k + 1 < list.Count && list[k + 1].Kind == BlockKind.KeyValue);
                    if (inTable) { b.Kind = BlockKind.KeyValue; b.Head = b.RowKey; b.Text = b.RowValue; }
                }
            int said = 0;
            foreach (var b in list) if (b.Kind != BlockKind.Citation) said++;
            if (said >= 2 && list[0].Kind == BlockKind.Body && VisibleLength(list[0].Text) <= LeadMax) list[0].Kind = BlockKind.Lead;
            return list;
        }

        /// <summary>
        /// Where the card's source footer starts: the index of the first block of the run of citations that ends the
        /// card (blocks.Count when the card does not end with one). A source line with more of the card after it is not
        /// gathered: it stays where the story put it, under what it is the source of, so it never reads as the source of
        /// what follows it.
        /// </summary>
        public static int FooterStart(IReadOnlyList<Block> blocks)
        {
            int at = blocks?.Count ?? 0;
            while (at > 0 && blocks[at - 1].Kind == BlockKind.Citation) at--;
            return at;
        }

        static Block One(string p, float scale)
        {
            var b = new Block { Raw = p, Text = p, Kind = BlockKind.Body };
            string seen = Strip(p).Trim();
            if (seen.StartsWith("출처:", StringComparison.Ordinal) || seen.StartsWith("출처 :", StringComparison.Ordinal) || seen.StartsWith("자료:", StringComparison.Ordinal))
            {
                b.Kind = BlockKind.Citation; b.Text = p.Trim();
                return b;
            }
            if (TryUnwrap(p, out var name, out var value, out var inner) && name == "size" && int.TryParse(value, out int px)
                && px <= SmallPrint * (scale > 0 ? scale : 1f) + 0.5f)
            {
                b.Kind = BlockKind.Citation; b.Text = inner.Trim();
                return b;
            }

            string work = p.Trim();
            int source = work.LastIndexOf("\n— ", StringComparison.Ordinal); // StoryContext.FactLine: "text\n— Publisher · Title"
            if (source > 0) { b.Note = work.Substring(source + 1).Trim(); work = work.Substring(0, source).TrimEnd(); }
            else
            {
                var n = NoteRx.Match(work);
                if (n.Success && n.Index > 0) { b.Note = n.Groups[1].Value.Trim(); work = work.Substring(0, n.Index).TrimEnd(); }
            }
            b.Text = work;

            var m = BulletRx.Match(work);
            if (m.Success)
            {
                b.Kind = BlockKind.Bullet;
                b.MarkColor = m.Groups[1].Success ? m.Groups[1].Value : null;
                b.Mark = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                b.Text = m.Groups[4].Value.Trim();
                return b;
            }
            m = NumberedRx.Match(work);
            if (m.Success)
            {
                b.Kind = BlockKind.Bullet; b.Mark = m.Groups[1].Value; b.Text = m.Groups[2].Value.Trim();
                return b;
            }
            if (Callout(work, b) || Chain(work, b) || KeyValue(work, b)) return b;
            return b;
        }

        static bool Callout(string work, Block b)
        {
            string w = work;
            if (TryUnwrap(w, out var name, out _, out var inner) && name == "color") w = inner; // a lead-in line tinted whole
            int at = w.IndexOf('▸');
            if (at <= 0) return false;
            string head = Strip(w.Substring(0, at)).Trim();
            if (head.Length == 0 || head.Length > CalloutHeadMax || head.IndexOfAny(SentenceEnd) >= 0) return false;
            string rest = LeadCloseRx.Replace(w.Substring(at + 1), "").Trim();
            if (!Balanced(rest)) rest = Strip(rest).Trim();
            b.Kind = BlockKind.Callout; b.Head = head; b.Text = rest;
            return true;
        }

        static bool Chain(string work, Block b)
        {
            int arrow = work.IndexOf('→');
            if (arrow < 0 || TagRx.IsMatch(work)) return false;
            string label = null, rest = work;
            int colon = work.IndexOf(": ", StringComparison.Ordinal);
            if (colon > 0 && colon < arrow && colon <= CalloutHeadMax) { label = work.Substring(0, colon).Trim(); rest = work.Substring(colon + 2); }
            var parts = rest.Split('→');
            if (parts.Length < 2) return false;
            var steps = new List<string>(parts.Length);
            foreach (var s in parts)
            {
                var t = s.Trim();
                if (t.Length == 0 || t.Length > StepMax) return false;
                steps.Add(t);
            }
            b.Kind = BlockKind.Chain; b.Head = string.IsNullOrEmpty(label) ? null : label; b.Steps = steps; b.Text = rest.Trim();
            return true;
        }

        static bool KeyValue(string work, Block b)
        {
            int colon = work.IndexOf(": ", StringComparison.Ordinal), dash = work.IndexOf(" — ", StringComparison.Ordinal);
            bool byColon = colon > 0 && (dash <= 0 || colon < dash);
            int at = byColon ? colon : dash;
            if (at <= 0) return false;
            string key = work.Substring(0, at).Trim();
            string value = work.Substring(at + (byColon ? 2 : 3)).Trim();
            if (key.Length == 0 || key.Length > KeyMax || value.Length == 0) return false;
            if (TagRx.IsMatch(key) || key.IndexOfAny(KeyStops) >= 0) return false;
            if (byColon && key.IndexOf('·') >= 0) return false;                               // "휴대폰 62% · 몸 상태: …" is a sentence of two halves
            if (byColon && SecondLabelRx.IsMatch(value)) return false;                        // "박 소장: "…" · 서연: "…"": two speakers, not one row
            if (!byColon && value.IndexOf(" — ", StringComparison.Ordinal) >= 0)
            {
                b.RowKey = key; b.RowValue = value; // dashes used as asides, unless the line sits in a table (Classify)
                return false;
            }
            b.Kind = BlockKind.KeyValue; b.Head = key; b.Text = value;
            return true;
        }

        // ------------------------------------------------------------------ emphasis

        // 1,606.5 (thousands commas, then a decimal point) or 97.3
        const string Num = @"(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.\d+)?";
        const string Range = @"\s?[~∼\-–]\s?";
        const string Clock = @"\d{1,3}:\d{1,2}";
        const string Latin = @"(?:km|cm|mm|kg|mg|mL|ml|MHz|kHz|Hz|kW|m|g|L|W|V|N)(?![A-Za-z])";
        // the longer words first: "3일분" is one amount, not "3일" and a stray "분"
        const string Hangul = @"(?:시간|개월|주일|일분|일치|인분|초|분|시|일|주|월|년|회|배|리터|미터)";
        const string Won = @"(?:만\s?|천\s?|억\s?)?원";
        // phone numbers, clock times, their ranges and ratios (14:00, 09:30~17:00, 30:2), numbers with a unit (5cm, 2~3일,
        // 62%, 526.5~1,606.5kHz), the short emergency numbers (not inside an address such as 119metaverse…, not a count
        // such as 120만 명; "119만 누르면" is still the number, 만 there means "only")
        static readonly Regex EmRx = new(
            @"(?<![\dA-Za-z#.,:~\-])(?:" +
            @"\d{2,4}-\d{3,4}-\d{4}(?![\d\-])|1\d{3}-\d{4}(?![\d\-])|" +
            Clock + "(?:" + Range + Clock + @")?(?![\d:])|" +
            Num + "(?:" + Range + Num + @")?(?:\s?" + Latin + "|" + Hangul + @"|\s?" + Won + @"|\s?%|\s?℃|°C?)|" +
            @"(?:1339|1345|1366|1338|119|112|110|120|129|122|182|111)(?!\d|[A-Za-z]|[.,]\d|[:~\-]\d|\s?(?:호|동|번지|쪽|명|개|층|장|병|권)|(?:만|천|억|여)\s?(?:명|개|원|건|곳|대|가구|세대|톤))" +
            ")");

        /// <summary>
        /// Numbers a reader must not miss (119, 5cm, 14:00, 30:2, 2~3일) in bold and the accent colour. Only in plain
        /// stretches: nothing inside a tag, and nothing the story already coloured or resized.
        /// </summary>
        public static string Emphasize(string text, string hex)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(hex)) return text ?? "";
            var sb = new StringBuilder(text.Length + 48);
            int pos = 0, styled = 0;
            foreach (Match m in TagRx.Matches(text))
            {
                Plain(sb, text, pos, m.Index - pos, styled == 0, hex);
                sb.Append(m.Value);
                string name = TagName(m.Value);
                if (name == "color" || name == "size") styled = Math.Max(0, styled + (m.Value[1] == '/' ? -1 : 1));
                pos = m.Index + m.Length;
            }
            Plain(sb, text, pos, text.Length - pos, styled == 0, hex);
            return sb.ToString();
        }

        static void Plain(StringBuilder sb, string text, int from, int length, bool open, string hex)
        {
            if (length <= 0) return;
            string run = text.Substring(from, length);
            sb.Append(open ? EmRx.Replace(run, m => "<b><color=" + hex + ">" + m.Value + "</color></b>") : run);
        }

        // ------------------------------------------------------------------ letter-by-letter reveal

        /// <summary>
        /// The line with its first <paramref name="visible"/> letters showing and the rest transparent: the same letters
        /// in the same places, so the lines never re-wrap while a talk line types itself out. Tags stay whole.
        /// </summary>
        public static string Reveal(string text, int visible)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (visible >= VisibleLength(text) || !Balanced(text)) return text;
            if (visible < 0) visible = 0;
            var sb = new StringBuilder(text.Length + 40);
            var open = new List<string>(4); // the opening tags in force, as written
            int pos = 0, shown = 0;
            bool cut = false;
            var tags = TagRx.Matches(text);
            for (int i = 0; i <= tags.Count; i++)
            {
                int end = i < tags.Count ? tags[i].Index : text.Length;
                if (end > pos)
                {
                    int len = end - pos;
                    if (!cut && shown + len > visible)
                    {
                        int take = visible - shown;
                        if (take > 0 && take < len && char.IsHighSurrogate(text[pos + take - 1])) take++; // never half of a pair
                        sb.Append(text, pos, take);
                        for (int k = open.Count - 1; k >= 0; k--) sb.Append("</").Append(TagName(open[k])).Append('>');
                        sb.Append("<color=#00000000>");
                        foreach (var t in open) if (TagName(t) != "color") sb.Append(t);
                        sb.Append(text, pos + take, len - take);
                        cut = true;
                    }
                    else sb.Append(text, pos, len);
                    shown += len;
                }
                if (i == tags.Count) break;
                string tag = tags[i].Value;
                if (!cut)
                {
                    sb.Append(tag);
                    if (tag[1] == '/') { if (open.Count > 0) open.RemoveAt(open.Count - 1); }
                    else open.Add(tag);
                }
                else if (TagName(tag) != "color") sb.Append(tag); // a colour would show through the hidden part
                pos = tags[i].Index + tags[i].Length;
            }
            if (cut) sb.Append("</color>");
            return sb.ToString();
        }
    }
}
