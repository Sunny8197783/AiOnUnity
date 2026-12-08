// Draws a card's body as blocks instead of a wall of same-sized paragraphs: the lead a size larger, bullets with their
// mark in a column and a hanging indent, "label: value" lines as a two-column table, "A → B → C" as step chips, a
// "▸" lead-in as a tinted callout, and the source lines that end the card gathered into one dim strip at its foot (a
// source with more of the card after it stays where the story put it). The words are the story's own
// (ReadableText.Classify only decides the layout); numbers and units get the skin's accent.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Readable
{
    static class CardBody
    {
        /// <summary>
        /// Exact px on the 1920 x 1080 reference (Readability roles, drawn with UiKit.LabelPx): the lead a step above the
        /// body (primary reading text 24-26), fact values as body, keys / chips / callout heads as secondary text, notes as
        /// small text and the source strip as meta.
        /// </summary>
        public const int LeadSize = 26, BodySize = Readability.Read - 1, ValueSize = Readability.Read - 1, NoteSize = Readability.Small,
            KeySize = Readability.Body, HeadSize = Readability.Read - 1, CiteSize = Readability.Meta, ChipSize = Readability.Body;
        /// <summary>Between blocks (about 0.75 em of the body); between the bullets of one list.</summary>
        public const float BlockGap = 18, BulletGap = 10;
        /// <summary>A table with more rows than this is a reference list (the key table): tighter rows, so it fits one screen.</summary>
        public const int DenseRows = 10, DenseSize = Readability.Body;

        struct Ctx
        {
            public CardSkin Skin;
            public float Width, Scale;
            /// <summary>The card scaled its own size tags to the 글자 크기 setting (루머 해부).</summary>
            public bool Prescaled;
        }

        /// <summary>
        /// Adds the blocks to the content column (a vertical layout, width px wide). Every top-level object made is added
        /// to items, in reading order, for the staggered reveal.
        /// </summary>
        public static void Build(RectTransform content, IReadOnlyList<Block> blocks, CardSkin skin, float width, bool prescaled, List<GameObject> items)
        {
            var c = new Ctx { Skin = skin, Width = width, Scale = TextScaler.Scale, Prescaled = prescaled };
            var cites = new List<Block>();
            int footer = ReadableText.FooterStart(blocks);
            for (int i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                int j = i;
                switch (b.Kind)
                {
                    case BlockKind.Citation:
                        if (i >= footer) { cites.Add(b); break; }
                        // a source in the middle of the card: a strip of its own right there, so it reads as the source
                        // of what is above it and not of what comes after
                        var here = new List<Block> { b };
                        while (j + 1 < footer && blocks[j + 1].Kind == BlockKind.Citation) here.Add(blocks[++j]);
                        items.Add(Footer(content, here, c));
                        i = j;
                        break;
                    case BlockKind.Bullet:
                        while (j + 1 < blocks.Count && blocks[j + 1].Kind == BlockKind.Bullet) j++;
                        items.Add(Bullets(content, blocks, i, j, c));
                        i = j;
                        break;
                    case BlockKind.KeyValue:
                        while (j + 1 < blocks.Count && blocks[j + 1].Kind == BlockKind.KeyValue) j++;
                        items.Add(Table(content, blocks, i, j, c));
                        i = j;
                        break;
                    case BlockKind.Chain: items.Add(Chain(content, b, c)); break;
                    case BlockKind.Callout: items.Add(Callout(content, b, c)); break;
                    case BlockKind.Lead: items.Add(Lead(content, b, c)); break;
                    default: items.Add(Para(content, "Body", b, BodySize, c)); break;
                }
            }
            if (cites.Count > 0) items.Add(Footer(content, cites, c));
        }

        /// <summary>The words as drawn: the skin's ink on paper, size tags at the text scale, numbers accented.</summary>
        static string Prep(string text, Ctx c, bool emphasize)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (c.Skin.Paper) text = ReadableText.StripColor(text);
            if (!c.Prescaled) text = ReadableText.ScaleSizes(text, c.Scale);
            return emphasize ? ReadableText.Emphasize(text, c.Skin.EmphasisHex) : text;
        }

        /// <summary>A paragraph; with small print of its own, the two in one block (the note under the text).</summary>
        static GameObject Para(Transform parent, string name, Block b, int size, Ctx c, float lineSpacing = Readability.LineSpacing)
        {
            string text = Prep(b.Text, c, true);
            if (string.IsNullOrEmpty(b.Note))
            {
                var t = ReadableUi.RawPx(name, parent, text, size, c.Skin.Ink);
                t.lineSpacing = lineSpacing;
                return t.gameObject;
            }
            var box = UiKit.Rect(name, parent);
            ReadableUi.Col(box, 0, 0, 0, 0, 6);
            ReadableUi.RawPx("Text", box, text, size, c.Skin.Ink).lineSpacing = lineSpacing;
            ReadableUi.RawPx("Note", box, Prep(b.Note, c, false), NoteSize, c.Skin.Dim).lineSpacing = Readability.LineSpacing;
            return box.gameObject;
        }

        static GameObject Lead(Transform parent, Block b, Ctx c)
        {
            if (!c.Skin.FrameLead) return Para(parent, "Lead", b, LeadSize, c);
            // the post on the evidence board: a framed sheet with the accent down its edge
            var frame = ReadableUi.Rounded("Lead", parent, c.Skin.ChipBg);
            ReadableUi.Col(frame, 26, 22, 16, 18, 0);
            ReadableUi.Bar(frame.transform, c.Skin.Accent, 4, 10);
            Para(frame.transform, "Text", b, LeadSize, c);
            return frame.gameObject;
        }

        static Color MarkColor(Block b, CardSkin skin)
        {
            if (!skin.Paper && b.MarkColor != null) return ReadableUi.Rgb(b.MarkColor, skin.Dim);
            switch (b.Mark)
            {
                case "✓": case "✔": case "☑": return skin.MarkOk;
                case "○": case "◯": case "◇": case "△": case "☐": case "□": return skin.MarkOpen;
                case "✕": case "✗": case "×": return skin.MarkNo;
            }
            return b.Mark != null && b.Mark.Length > 0 && char.IsDigit(b.Mark[0]) ? skin.Accent : skin.Dim;
        }

        static GameObject Bullets(Transform parent, IReadOnlyList<Block> blocks, int from, int to, Ctx c)
        {
            var group = UiKit.Rect("Bullets", parent);
            ReadableUi.Col(group, 0, 0, 0, 0, BulletGap);
            float markW = Mathf.Ceil(32 * ReadableUi.Grow);
            for (int k = from; k <= to; k++)
            {
                var b = blocks[k];
                var row = UiKit.Rect("Bullet", group);
                ReadableUi.Row(row, 2, 0, 0, 0, 10, TextAnchor.UpperLeft);
                var mark = ReadableUi.RawPx("Mark", row, b.Mark, BodySize, MarkColor(b, c.Skin), TextAnchor.UpperCenter, FontStyle.Bold);
                mark.horizontalOverflow = HorizontalWrapMode.Overflow; // a wide glyph never wraps under itself
                ReadableUi.Fixed(mark, markW, -1);
                ReadableUi.Flex(Para(row, "Text", b, BodySize, c).transform);
            }
            return group.gameObject;
        }

        static GameObject Table(Transform parent, IReadOnlyList<Block> blocks, int from, int to, Ctx c)
        {
            var box = ReadableUi.Rounded("Table", parent, c.Skin.ChipBg);
            ReadableUi.Col(box, 20, 20, 6, 6, 0);
            var keys = new List<Text>(to - from + 1);
            float keyW = 0;
            // a long reference list (the 19 keys of 조작법): tighter rows a size smaller, so the whole list is on one screen
            // at 글자 크기 100 % and the first card of the game does not open with rows below the fold
            bool dense = to - from + 1 > DenseRows;
            int padY = dense ? 5 : 11, valueSize = dense ? DenseSize : ValueSize, keySize = dense ? Readability.Small : KeySize;
            float lineSpacing = Readability.LineSpacing;
            for (int k = from; k <= to; k++)
            {
                var b = blocks[k];
                if (k > from) ReadableUi.Rule(box.transform, c.Skin.Rule);
                var row = UiKit.Rect("Row", box.transform);
                ReadableUi.Row(row, 0, 0, padY, padY, 20, TextAnchor.UpperLeft);
                var key = ReadableUi.RawPx("Key", row, Prep(b.Head, c, false), keySize, c.Skin.KeyInk, TextAnchor.UpperLeft, FontStyle.Bold);
                key.lineSpacing = lineSpacing;
                keyW = Mathf.Max(keyW, key.preferredWidth);
                keys.Add(key);
                ReadableUi.Flex(Para(row, "Value", b, valueSize, c, lineSpacing).transform);
            }
            // one key column for the whole table: as wide as its longest key, at most 42 % of the row (longer keys wrap)
            keyW = Mathf.Clamp(Mathf.Ceil(keyW) + 4, 96, (c.Width - 40) * 0.42f);
            foreach (var key in keys) ReadableUi.Fixed(key, keyW, -1);
            return box.gameObject;
        }

        static GameObject Chain(Transform parent, Block b, Ctx c)
        {
            var box = UiKit.Rect("Chain", parent);
            ReadableUi.Col(box, 0, 0, 0, 0, 10);
            if (!string.IsNullOrEmpty(b.Head)) ReadableUi.RawPx("Label", box, b.Head, HeadSize, c.Skin.KeyInk, TextAnchor.UpperLeft, FontStyle.Bold);
            const float gap = 10, padX = 16;
            RectTransform row = null;
            float used = 0;
            for (int i = 0; i < b.Steps.Count; i++)
            {
                if (!row) { row = UiKit.Rect("Steps", box); ReadableUi.Row(row, 0, 0, 0, 0, gap, TextAnchor.MiddleLeft); used = 0; }
                Text arrow = i > 0 ? ReadableUi.RawPx("Arrow", row, "→", ChipSize, c.Skin.Dim, TextAnchor.MiddleCenter) : null;
                var chip = ReadableUi.Rounded("Step", row, c.Skin.ChipBg);
                ReadableUi.Row(chip, (int)padX, (int)padX, 9, 9, 0, TextAnchor.MiddleLeft);
                var label = ReadableUi.RawPx("Text", chip.transform, Prep(b.Steps[i], c, true), ChipSize, c.Skin.Ink, TextAnchor.MiddleLeft);
                float need = label.preferredWidth + padX * 2 + (arrow ? arrow.preferredWidth + gap : 0) + gap;
                if (used > 0 && used + need > c.Width)
                {
                    // the row is full: this step (with the arrow that leads to it) starts the next line
                    row = UiKit.Rect("Steps", box);
                    ReadableUi.Row(row, 0, 0, 0, 0, gap, TextAnchor.MiddleLeft);
                    if (arrow) arrow.transform.SetParent(row, false);
                    chip.transform.SetParent(row, false);
                    used = 0;
                }
                used += need;
            }
            return box.gameObject;
        }

        static GameObject Callout(Transform parent, Block b, Ctx c)
        {
            var box = ReadableUi.Rounded("Callout", parent, c.Skin.CalloutBg);
            ReadableUi.Col(box, 26, 22, 16, 18, 8);
            ReadableUi.Bar(box.transform, c.Skin.Accent, 4, 10);
            ReadableUi.RawPx("Head", box.transform, Prep(b.Head, c, false), HeadSize, c.Skin.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            if (!string.IsNullOrEmpty(b.Text)) Para(box.transform, "Text", b, ValueSize, c);
            return box.gameObject;
        }

        /// <summary>Source lines in one dim strip: the ones that end the card at its foot, one mid-card where it stands.</summary>
        static GameObject Footer(Transform parent, List<Block> cites, Ctx c)
        {
            var box = ReadableUi.Rounded("Sources", parent, c.Skin.FooterBg);
            ReadableUi.Col(box, 18, 18, 12, 14, 8);
            foreach (var b in cites)
                ReadableUi.RawPx("Source", box.transform, Prep(b.Text, c, false), CiteSize, c.Skin.Dim).lineSpacing = Readability.LineSpacing;
            return box.gameObject;
        }
    }
}
