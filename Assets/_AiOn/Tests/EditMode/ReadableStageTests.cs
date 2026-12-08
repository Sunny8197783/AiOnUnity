using System.Linq;
using AiOn.UI;
using AiOn.UI.Readable;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>
    /// Staged mode (StagePresentation) and the looks: where the choice chips sit beside a point of the scene, the card
    /// skin of each kind, the palette of each stage skin.
    /// </summary>
    public class ReadableStageTests
    {
        static readonly Vector2 Canvas = new(1920, 1080);
        static readonly Rect Full = new(-960, -540, 1920, 1080);

        [TearDown]
        public void Clear() { StagePresentation.Clear(); StagePresentation.DebugOff(); }

        // ------------------------------------------------------------------ the switch

        [Test]
        public void Staged_mode_is_off_until_someone_sets_it_and_clear_puts_everything_back()
        {
            StagePresentation.Clear();
            Assert.That(StagePresentation.Active, Is.False);
            StagePresentation.Active = true; StagePresentation.Skin = "phone"; StagePresentation.Anchor = new Vector3(1, 2, 3); StagePresentation.Side = "left";
            StagePresentation.Clear();
            Assert.That(StagePresentation.Active, Is.False);
            Assert.That(StagePresentation.Skin, Is.Null);
            Assert.That(StagePresentation.Anchor.HasValue, Is.False);
            Assert.That(StagePresentation.Side, Is.Null);
        }

        [Test]
        public void The_preview_toggle_walks_every_skin_and_comes_back_to_off()
        {
            StagePresentation.DebugOff(); // wherever a play session left the toggle (domain reload is off)
            Assert.That(StagePresentation.Shown, Is.False);
            var seen = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 12; i++)
            {
                string now = StagePresentation.DebugCycle();
                if (now == "off") break;
                Assert.That(StagePresentation.Shown, Is.True, now);
                Assert.That(StagePresentation.ShownSkin, Is.EqualTo(now == "default" ? null : now), now);
                Assert.That(StagePresentation.Active, Is.False, "the preview never writes the story's own switch");
                seen.Add(now);
            }
            Assert.That(string.Join(" ", seen), Is.EqualTo("default phone intercom desk night paper"));
            Assert.That(StagePresentation.Shown, Is.False);
            Assert.That(StagePresentation.ShownSkin, Is.Null);
        }

        [Test]
        public void The_preview_never_changes_or_ends_a_staged_shot_of_the_story()
        {
            StagePresentation.DebugOff();
            StagePresentation.Active = true; StagePresentation.Skin = "night"; StagePresentation.Anchor = new Vector3(1, 2, 3); StagePresentation.Side = "right";
            // cycling through every preview state, off included, leaves the shot as the story set it
            for (int i = 0; i < 8; i++)
            {
                StagePresentation.DebugCycle();
                Assert.That(StagePresentation.Shown, Is.True);
                Assert.That(StagePresentation.ShownSkin, Is.EqualTo("night"), "the story's skin wins while its shot is on");
                Assert.That((StagePresentation.Active, StagePresentation.Skin, StagePresentation.Side), Is.EqualTo((true, "night", "right")));
                Assert.That(StagePresentation.Anchor, Is.EqualTo((Vector3?)new Vector3(1, 2, 3)));
            }
            StagePresentation.DebugOff();
            Assert.That(StagePresentation.Active, Is.True, "ending the preview does not end the shot");

            // a preview left on shows again when the shot ends, and goes with DebugOff (the overlay's OnDestroy)
            Assert.That(StagePresentation.DebugCycle(), Is.EqualTo("default"));
            Assert.That(StagePresentation.DebugCycle(), Is.EqualTo("phone"));
            StagePresentation.Clear();
            Assert.That(StagePresentation.Shown, Is.True);
            Assert.That(StagePresentation.ShownSkin, Is.EqualTo("phone"));
            StagePresentation.DebugOff();
            Assert.That(StagePresentation.Shown, Is.False);
        }

        [Test]
        public void The_preview_notice_is_in_korean()
        {
            foreach (var state in new[] { "off", "default", "phone", "intercom", "desk", "night", "paper" })
            {
                string label = StagePresentation.DebugLabel(state);
                Assert.That(label, Is.Not.Empty, state);
                Assert.That(label.Any(c => c >= 'A' && c <= 'z'), Is.False, state + " reads as " + label);
            }
        }

        // ------------------------------------------------------------------ placement

        [Test]
        public void A_viewport_point_maps_onto_the_canvas_from_its_centre()
        {
            Assert.That(StagePlacement.ToCanvas(new Vector2(0.5f, 0.5f), Canvas), Is.EqualTo(Vector2.zero));
            Assert.That(StagePlacement.ToCanvas(new Vector2(0f, 1f), Canvas), Is.EqualTo(new Vector2(-960, 540)));
            Assert.That(StagePlacement.ToCanvas(new Vector2(0.75f, 0.25f), Canvas), Is.EqualTo(new Vector2(480, -270)));
        }

        [Test]
        public void The_safe_area_becomes_canvas_bounds()
        {
            var whole = StagePlacement.SafeBounds(new Rect(0, 0, 2560, 1440), new Vector2(2560, 1440), Canvas);
            Assert.That(whole, Is.EqualTo(Full));
            var notch = StagePlacement.SafeBounds(new Rect(128, 0, 2304, 1440), new Vector2(2560, 1440), Canvas);
            Assert.That(notch.xMin, Is.EqualTo(-864f).Within(0.01f));
            Assert.That(notch.xMax, Is.EqualTo(864f).Within(0.01f));
            Assert.That(StagePlacement.SafeBounds(default, Vector2.zero, Canvas), Is.EqualTo(Full), "no screen yet: the whole canvas");
        }

        [Test]
        public void An_anchor_counts_only_while_it_is_on_screen()
        {
            Assert.That(StagePlacement.InView(Vector2.zero, Full), Is.True);
            Assert.That(StagePlacement.InView(new Vector2(959, 0), Full), Is.False, "inside the margin of the edge");
            Assert.That(StagePlacement.InView(new Vector2(-2000, 0), Full), Is.False);
            Assert.That(StagePlacement.InView(new Vector2(0, 540 - StagePlacement.Margin), Full), Is.True);
        }

        [Test]
        public void The_chips_take_the_side_with_more_room_unless_told()
        {
            Assert.That(StagePlacement.Left(new Vector2(300, 0), Full, null), Is.True, "anchor on the right: chips to its left");
            Assert.That(StagePlacement.Left(new Vector2(-300, 0), Full, null), Is.False);
            Assert.That(StagePlacement.Left(new Vector2(300, 0), Full, "right"), Is.False);
            Assert.That(StagePlacement.Left(new Vector2(-300, 0), Full, "left"), Is.True);
        }

        [Test]
        public void The_chips_sit_beside_the_anchor_a_gap_away()
        {
            var size = new Vector2(400, 200);
            var at = StagePlacement.Place(new Vector2(300, 100), size, Full, null);
            Assert.That(at, Is.EqualTo(new Vector2(300 - StagePlacement.Gap - 200, 100)));
            at = StagePlacement.Place(new Vector2(-300, 100), size, Full, null);
            Assert.That(at, Is.EqualTo(new Vector2(-300 + StagePlacement.Gap + 200, 100)));
        }

        [Test]
        public void The_chips_never_leave_the_bounds()
        {
            var size = new Vector2(600, 300);
            foreach (var anchor in new[] { new Vector2(-900, 500), new Vector2(900, -500), new Vector2(0, 520), new Vector2(-880, -520) })
                foreach (var side in new[] { null, "left", "right" })
                {
                    var c = StagePlacement.Place(anchor, size, Full, side);
                    Assert.That(c.x - size.x / 2, Is.GreaterThanOrEqualTo(Full.xMin + StagePlacement.Margin - 0.01f), anchor + " " + side);
                    Assert.That(c.x + size.x / 2, Is.LessThanOrEqualTo(Full.xMax - StagePlacement.Margin + 0.01f), anchor + " " + side);
                    Assert.That(c.y - size.y / 2, Is.GreaterThanOrEqualTo(Full.yMin + StagePlacement.Margin - 0.01f), anchor + " " + side);
                    Assert.That(c.y + size.y / 2, Is.LessThanOrEqualTo(Full.yMax - StagePlacement.Margin + 0.01f), anchor + " " + side);
                }
            Assert.That(StagePlacement.Clamp(new Vector2(500, 500), new Vector2(4000, 4000), Full), Is.EqualTo(Vector2.zero), "larger than the screen: centred");
        }

        [Test]
        public void Without_an_anchor_the_chips_sit_in_the_lower_third()
        {
            var size = new Vector2(600, 240);
            var c = StagePlacement.LowerThird(size, Full, 220);
            Assert.That(c.x, Is.EqualTo(0f));
            Assert.That(c.y - size.y / 2, Is.EqualTo(-540f + 220f).Within(0.01f), "the bottom edge sits the asked distance above the screen's");
            Assert.That(c.y, Is.LessThan(0f), "in the lower half");
        }

        [Test]
        public void The_chips_stay_above_the_subtitle_plate()
        {
            float floor = -540 + 64 + 120 + 12; // the plate's top (bottom 64, height 120) and a gap
            var room = StagePlacement.Above(Full, floor);
            Assert.That(room.yMax, Is.EqualTo(Full.yMax));
            Assert.That(room.xMin, Is.EqualTo(Full.xMin));
            var size = new Vector2(400, 200);
            var c = StagePlacement.Place(new Vector2(300, -500), size, room, null);
            Assert.That(c.y - size.y / 2, Is.EqualTo(floor).Within(0.01f), "an anchor low on the screen: the chips rest on the floor");
            Assert.That(StagePlacement.Above(Full, -9999).yMin, Is.EqualTo(Full.yMin), "a floor under the screen changes nothing");
            Assert.That(StagePlacement.Above(Full, 9999).height, Is.EqualTo(0f), "never inside out");
        }

        [Test]
        public void The_leader_runs_from_the_anchor_to_the_edge_of_the_list_facing_it()
        {
            var size = new Vector2(400, 200);
            var centre = new Vector2(-100, 0);
            var end = StagePlacement.LeaderEnd(new Vector2(300, 50), centre, size);
            Assert.That(end, Is.EqualTo(new Vector2(100, 50)), "the right edge, at the anchor's height");
            end = StagePlacement.LeaderEnd(new Vector2(-700, 400), centre, size);
            Assert.That(end.x, Is.EqualTo(-300f));
            Assert.That(end.y, Is.EqualTo(88f), "kept off the list's corner");
            var (length, angle) = StagePlacement.Leader(new Vector2(0, 0), new Vector2(0, 50));
            Assert.That(length, Is.EqualTo(50f).Within(1e-3f));
            Assert.That(angle, Is.EqualTo(90f).Within(1e-3f));
            (length, angle) = StagePlacement.Leader(new Vector2(10, 10), new Vector2(-30, 10));
            Assert.That(length, Is.EqualTo(40f).Within(1e-3f));
            Assert.That(Mathf.Abs(angle), Is.EqualTo(180f).Within(1e-3f));
        }

        // ------------------------------------------------------------------ looks

        [Test]
        public void Every_card_kind_has_a_skin_with_an_icon()
        {
            foreach (var kind in new[] { "sms", "alert", "news", "notice", "record", "info", "anatomy", "decision", "story", null, "something-new" })
            {
                var s = CardSkins.Of(kind);
                Assert.That(s, Is.Not.Null, kind);
                Assert.That(IconGlyphs.Has(s.Icon), Is.True, (kind ?? "null") + " icon " + s.Icon);
                Assert.That(s.EmphasisHex, Does.StartWith("#"));
                Assert.That(s.Bg.a, Is.GreaterThan(0.9f), "a card is never see-through");
            }
        }

        [Test]
        public void Each_kind_reads_as_what_it_is()
        {
            Assert.That(CardSkins.Of("sms").Bubble, Is.True, "a text message sits in a bubble");
            Assert.That(CardSkins.Of("sms").MetaInHeader, Is.True, "with its time beside the sender");
            Assert.That(CardSkins.Of("news").RedTag, Is.True);
            Assert.That(CardSkins.Of("news").LowerThird, Is.True);
            Assert.That(CardSkins.Of("notice").Paper, Is.True);
            Assert.That(CardSkins.Of("notice").Pin, Is.True);
            Assert.That(CardSkins.Of("record").Stamp, Is.True);
            Assert.That(CardSkins.Of("anatomy").FrameLead, Is.True);
            Assert.That(CardSkins.Of("decision").TitleSize, Is.EqualTo(42), "the decision keeps its large title");
            Assert.That(CardSkins.Of("info").TitleSize, Is.EqualTo(36), "a card's heading at the readability spec's screen-title size (36-44)");
            Assert.That(CardSkins.Of("unknown").Icon, Is.EqualTo(CardSkins.Of("info").Icon), "anything else reads as 알아 둘 것");
        }

        [Test]
        public void Ink_stands_out_from_its_card()
        {
            foreach (var kind in new[] { "sms", "alert", "news", "notice", "record", "info", "anatomy", "decision" })
            {
                var s = CardSkins.Of(kind);
                Assert.That(Contrast(s.Ink, s.Bg), Is.GreaterThan(7f), kind + ": body text");
                Assert.That(Contrast(s.Dim, s.FooterBg), Is.GreaterThan(3f), kind + ": small print on the source strip");
                Assert.That(Contrast(s.Accent, s.HeaderBg), Is.GreaterThan(3f), kind + ": the kind label on its band");
                Assert.That(ColorUtility.TryParseHtmlString(s.EmphasisHex, out var em), Is.True, kind);
                Assert.That(Contrast(em, s.Bg), Is.GreaterThan(4.5f), kind + ": accented numbers");
            }
        }

        [Test]
        public void Every_stage_skin_has_readable_plates()
        {
            foreach (var skin in new[] { null, "phone", "intercom", "desk", "night", "paper", "no-such-skin" })
            {
                var look = StageLook.Of(skin);
                Assert.That(look, Is.Not.Null, skin);
                Assert.That(Contrast(look.Ink, look.Plate), Is.GreaterThan(7f), (skin ?? "default") + ": subtitle text");
                Assert.That(Contrast(look.Ink, look.Chip), Is.GreaterThan(7f), (skin ?? "default") + ": choice text");
                Assert.That(look.Chip.a, Is.GreaterThanOrEqualTo(0.9f), "chips hold over any scene");
            }
            Assert.That(StageLook.Of("no-such-skin").Skin, Is.Null, "unknown names read as the default");
            Assert.That(StageLook.Of("paper").Ink.grayscale, Is.LessThan(0.3f), "paper: dark ink");
        }

        /// <summary>WCAG contrast ratio of two opaque sRGB colours.</summary>
        static float Contrast(Color a, Color b)
        {
            float L(Color c)
            {
                float f(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
                return 0.2126f * f(c.r) + 0.7152f * f(c.g) + 0.0722f * f(c.b);
            }
            float la = L(a), lb = L(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }
    }
}
