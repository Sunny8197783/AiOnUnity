// The look of a story card by its Kind: a text message as a phone notification, the evening news as a broadcast
// lower third, an 안내문 as a pinned paper sheet, a 기록 카드 as a file card with a stamp, 알아 둘 것 as a tip card, a rumour
// taken apart as an evidence board, a decision in the judgement's teal. One frame for all of them (header band with an
// icon, title, body, pinned actions); a skin only sets colours, the icon and a few decorations, all from the HUD palette.
// The kind's spoken label (StoryOverlay.KindLabel) is not decided here.
using UnityEngine;

namespace AiOn.UI.Readable
{
    public sealed class CardSkin
    {
        public string Kind, Icon;
        /// <summary>The card, its header band, and the opaque card colour that tints are mixed over.</summary>
        public Color Bg, HeaderBg, Flat;
        public Color Accent, Ink, Dim, KeyInk, Rule;
        /// <summary>Fills of the blocks inside: callout, chips and table, source footer, the bubble a message body sits in.</summary>
        public Color CalloutBg, ChipBg, FooterBg, BubbleBg;
        /// <summary>Secondary buttons.</summary>
        public Color Ghost, GhostInk;
        /// <summary>Bullet marks: done, open, wrong.</summary>
        public Color MarkOk, MarkOpen, MarkNo;
        /// <summary>The accent that numbers and units are set in (#rrggbb).</summary>
        public string EmphasisHex;
        /// <summary>The card's one heading (px, UiKit.LabelPx): a screen title's size, smaller for a message, larger for a decision.</summary>
        public int TitleSize = 36;
        /// <summary>Light sheet with dark ink: colours the story wrote for the dark card are dropped.</summary>
        public bool Paper;
        /// <summary>The body sits in a rounded bubble (a message).</summary>
        public bool Bubble;
        /// <summary>The lead paragraph sits in a framed box (the post on the evidence board).</summary>
        public bool FrameLead;
        /// <summary>Decorations: a pin at the top (paper), a stamp in the header (file card), the kind as a red tag (news).</summary>
        public bool Pin, Stamp, RedTag;
        /// <summary>A short Meta sits at the right of the header band (a message's time, the broadcast's clock).</summary>
        public bool MetaInHeader;
        /// <summary>The card sits in the lower third of the screen (a broadcast caption).</summary>
        public bool LowerThird;
    }

    public static class CardSkins
    {
        /// <summary>The stamp on a 기록 카드.</summary>
        public const string StampWord = "기록";
        /// <summary>A Meta up to this many letters fits in the header band.</summary>
        public const int HeaderMetaMax = 28;

        static readonly Color Card = new(0.07f, 0.1f, 0.11f, 0.98f);
        // paper ink and its dim line as the readability spec sets them (#1C2326, never lighter than #556068)
        static readonly Color Paper = Hex("#f4f0e7"), PaperInk = Readability.PaperInk, PaperDim = Readability.PaperDim, PaperHead = Hex("#8a4f00");
        static readonly Color Blue = Hex("#8cc2ff");

        static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }
        static Color Opaque(Color c) { c.a = 1; return c; }
        static Color Mix(Color under, Color tint, float a) { var c = Color.Lerp(under, tint, Mathf.Clamp01(a)); c.a = 1; return c; }

        static CardSkin Dark(string kind, string icon, Color accent, float headerTint)
        {
            var flat = Opaque(Card);
            return new CardSkin
            {
                Kind = kind, Icon = icon, Bg = Card, Flat = flat, HeaderBg = Mix(flat, accent, headerTint),
                Accent = accent, Ink = UiKit.Ink, Dim = UiKit.Dim, KeyInk = HudTheme.Muted, Rule = Mix(flat, Color.white, 0.09f),
                CalloutBg = Mix(flat, accent, 0.11f), ChipBg = Mix(flat, Color.white, 0.07f), FooterBg = Mix(flat, Color.black, 0.32f), BubbleBg = Mix(flat, Color.white, 0.07f),
                Ghost = Mix(flat, Color.white, 0.08f), GhostInk = UiKit.Ink,
                MarkOk = UiKit.Teal, MarkOpen = UiKit.Amber, MarkNo = HudTheme.Danger,
                EmphasisHex = "#f2b33d",
            };
        }

        /// <summary>The skin for a card kind (unknown kinds read as 알아 둘 것, as their label does).</summary>
        public static CardSkin Of(string kind)
        {
            switch (kind)
            {
                case "sms":
                {
                    var s = Dark(kind, "message", Blue, 0.10f);
                    s.Bg = new Color(0.035f, 0.05f, 0.06f, 0.98f); s.Flat = Opaque(s.Bg);
                    s.HeaderBg = Mix(s.Flat, Blue, 0.10f); s.BubbleBg = new Color(0.13f, 0.17f, 0.2f, 1f);
                    s.Bubble = true; s.MetaInHeader = true; s.TitleSize = 30;
                    return s;
                }
                case "alert":
                {
                    var s = Dark(kind, "alert", HudTheme.Danger, 0.20f);
                    s.Bubble = true; s.MetaInHeader = true;
                    return s;
                }
                case "news":
                {
                    var s = Dark(kind, "news", UiKit.Red, 0f);
                    s.HeaderBg = new Color(0.04f, 0.055f, 0.08f, 1f);
                    s.RedTag = true; s.MetaInHeader = true; s.LowerThird = true;
                    return s;
                }
                case "notice":
                {
                    return new CardSkin
                    {
                        Kind = kind, Icon = "pin", Bg = Paper, Flat = Paper, HeaderBg = Mix(Paper, PaperHead, 0.12f),
                        Accent = PaperHead, Ink = PaperInk, Dim = PaperDim, KeyInk = PaperDim, Rule = Mix(Paper, Color.black, 0.14f),
                        CalloutBg = Mix(Paper, PaperHead, 0.10f), ChipBg = Mix(Paper, Color.black, 0.06f), FooterBg = Mix(Paper, Color.black, 0.07f), BubbleBg = Paper,
                        Ghost = Mix(Paper, Color.black, 0.10f), GhostInk = PaperInk,
                        MarkOk = Hex("#0f766e"), MarkOpen = PaperHead, MarkNo = Hex("#b42318"),
                        EmphasisHex = "#8a4f00", Paper = true, Pin = true,
                    };
                }
                case "record":
                {
                    var s = Dark(kind, "file", UiKit.Amber, 0.12f);
                    s.Stamp = true;
                    return s;
                }
                case "anatomy":
                {
                    var s = Dark(kind, "search", UiKit.Amber, 0.10f);
                    s.FrameLead = true;
                    return s;
                }
                case "decision":
                {
                    var s = Dark(kind, "decision", UiKit.Teal, 0.16f);
                    s.TitleSize = 42;
                    return s;
                }
                default:
                    return Dark(kind, kind == "story" ? "story" : "info", UiKit.Teal, 0.14f);
            }
        }
    }
}
