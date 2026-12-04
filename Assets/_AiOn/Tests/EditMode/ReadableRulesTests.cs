using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.UI.Readable;
using NUnit.Framework;

namespace AiOn.Tests
{
    /// <summary>
    /// The small rules of the readable story surfaces: the talk line's typewriter, a toast's reading time, the stagger
    /// of card paragraphs, the icon a choice gets from its words, whose voice a talk box speaks in, focus in a choice
    /// list, and the line icons' path data.
    /// </summary>
    public class ReadableRulesTests
    {
        // ------------------------------------------------------------------ talk typewriter

        [Test]
        public void The_typewriter_is_off_for_reduced_motion_and_low_vision()
        {
            Assert.That(TalkReveal.Enabled(false, false), Is.True);
            Assert.That(TalkReveal.Enabled(true, false), Is.False, "움직임 줄이기");
            Assert.That(TalkReveal.Enabled(false, true), Is.False, "low vision: the voice reads the whole line");
            Assert.That(TalkReveal.Enabled(true, true), Is.False);
        }

        [Test]
        public void Letters_come_at_about_45_a_second()
        {
            string line = new string('가', 45);
            Assert.That(TalkReveal.Count(line, 0f), Is.EqualTo(0));
            Assert.That(TalkReveal.Count(line, 0.5f), Is.InRange(21, 23));
            Assert.That(TalkReveal.Count(line, 1.01f), Is.EqualTo(45));
            Assert.That(TalkReveal.Count(line, 60f), Is.EqualTo(45));
            Assert.That(TalkReveal.Duration(line), Is.EqualTo(1f).Within(0.001f));
            Assert.That(TalkReveal.Count("", 1f), Is.EqualTo(0));
            Assert.That(TalkReveal.Count(null, 1f), Is.EqualTo(0));
            Assert.That(TalkReveal.Duration(null), Is.EqualTo(0f));
            Assert.That(TalkReveal.Count("가나다", 0.01f, 0f), Is.EqualTo(3), "no speed: all at once");
        }

        [Test]
        public void A_sentence_end_takes_a_breath_and_the_count_never_goes_back()
        {
            Assert.That(TalkReveal.Duration("가. 나"), Is.GreaterThan(TalkReveal.Duration("가나 다")), "the full stop pauses");
            Assert.That(TalkReveal.Duration("가. 나") - TalkReveal.Duration("가나 다"), Is.EqualTo(TalkReveal.SentencePause).Within(0.001f));
            Assert.That(TalkReveal.Duration("가나다."), Is.EqualTo(TalkReveal.Duration("가나다라")).Within(0.001f), "no pause after the last letter");
            string line = "안녕하세요. 정민입니다, 반가워요. 지금 119에 전화할게요…";
            int last = 0;
            for (float t = 0; t < 4f; t += 0.01f)
            {
                int n = TalkReveal.Count(line, t);
                Assert.That(n, Is.GreaterThanOrEqualTo(last));
                last = n;
            }
            Assert.That(last, Is.EqualTo(line.Length));
            Assert.That(TalkReveal.Count(line, TalkReveal.Duration(line) + 0.001f), Is.EqualTo(line.Length), "all there once the duration has passed");
            Assert.That(TalkReveal.Count(line, TalkReveal.Duration(line) - 0.03f), Is.LessThan(line.Length));
        }

        // ------------------------------------------------------------------ toasts

        [Test]
        public void A_toast_stays_long_enough_to_read()
        {
            Assert.That(ReadTime.ToastMs(1000, "가나다라마"), Is.EqualTo(1400 + 55 * 5), "the floor: 1.4 s and 55 ms a letter");
            Assert.That(ReadTime.ToastMs(6000, "가나다라마"), Is.EqualTo(6000), "the caller's longer time stays");
            Assert.That(ReadTime.ToastMs(0, new string('가', 400)), Is.EqualTo(9000), "the floor stops at 9 s");
            Assert.That(ReadTime.ToastMs(12000, new string('가', 400)), Is.EqualTo(12000), "the cap is on the floor, not on the caller");
            Assert.That(ReadTime.ToastMs(0, "<b>가나</b>"), Is.EqualTo(1400 + 55 * 2), "tags are not read");
            Assert.That(ReadTime.ToastMs(0, null), Is.EqualTo(1400));
        }

        // ------------------------------------------------------------------ card stagger

        [Test]
        public void Paragraphs_stagger_in_within_a_few_hundred_milliseconds()
        {
            Assert.That(StaggerMath.Delay(0), Is.EqualTo(0f));
            Assert.That(StaggerMath.Delay(1), Is.EqualTo(StaggerMath.Step).Within(1e-5f));
            Assert.That(StaggerMath.Delay(50), Is.EqualTo(StaggerMath.MaxDelay), "a long card does not keep the reader waiting");
            Assert.That(StaggerMath.Alpha(0f, 0), Is.EqualTo(0f));
            Assert.That(StaggerMath.Alpha(StaggerMath.Fade, 0), Is.EqualTo(1f));
            Assert.That(StaggerMath.Alpha(StaggerMath.Step, 1), Is.EqualTo(0f), "the second waits its turn");
            Assert.That(StaggerMath.Alpha(StaggerMath.Fade * 0.5f, 0), Is.GreaterThan(0.5f), "ease-out: most of it early");
            Assert.That(StaggerMath.Total(0), Is.EqualTo(0f));
            Assert.That(StaggerMath.Total(1), Is.EqualTo(StaggerMath.Fade).Within(1e-5f));
            Assert.That(StaggerMath.Total(40), Is.LessThanOrEqualTo(0.7f));
            for (int i = 0; i < 12; i++) Assert.That(StaggerMath.Alpha(StaggerMath.Total(12), i), Is.EqualTo(1f), "all shown at the total, block " + i);
        }

        // ------------------------------------------------------------------ choice icons

        [Test]
        public void A_choice_gets_an_icon_from_its_words()
        {
            var want = new (string label, string icon)[]
            {
                ("119에 전화한다", "phone"), ("서연에게 문자를 보낸다", "message"), ("라디오를 켠다", "radio"), ("가방을 챙긴다", "bag"),
                ("계단으로 내려간다", "stairs"), ("엘리베이터를 탄다", "lift"), ("소화기를 든다", "fire"), ("손전등을 켠다", "light"),
                ("물을 마신다", "water"), ("차단기를 내린다", "power"), ("가스 밸브를 잠근다", "valve"), ("문을 두드린다", "door"),
                ("함께 내려간다", "people"), ("기다린다", "wait"), ("안내문을 읽는다", "look"), ("밖으로 대피한다", "go"),
            };
            foreach (var (label, icon) in want) Assert.That(ChoiceIcons.For(label), Is.EqualTo(icon), label);
        }

        [Test]
        public void No_icon_when_no_word_matches()
        {
            foreach (var label in new[] { "네", "아니요", "지금은 어렵습니다", "", null }) Assert.That(ChoiceIcons.For(label), Is.Null, label ?? "null");
        }

        [Test]
        public void A_word_start_key_does_not_match_inside_another_word()
        {
            Assert.That(ChoiceIcons.For("문을 연다"), Is.EqualTo("door"));
            Assert.That(ChoiceIcons.For("현관 쪽 문을 연다"), Is.EqualTo("door"));
            Assert.That(ChoiceIcons.For("안내문을 붙인다"), Is.Null, "안내문 is not a door");
            Assert.That(ChoiceIcons.For("촛불을 끈다"), Is.EqualTo("light"), "a candle is a light, not a fire to put out");
            Assert.That(ChoiceIcons.For("불을 끈다"), Is.EqualTo("fire"));
            Assert.That(ChoiceIcons.For("<b>119</b>에 신고한다"), Is.EqualTo("phone"), "tags do not hide the words");
        }

        [Test]
        public void Every_icon_the_rules_name_is_drawn()
        {
            foreach (var icon in ChoiceIcons.Icons) Assert.That(IconGlyphs.Has(icon), Is.True, "choice icon " + icon);
            foreach (var label in new[] { "official", "site", "neighbor", "rumor", "self", null, "other" })
                Assert.That(IconGlyphs.Has(ToastLook.Icon(label)), Is.True, "toast icon for " + (label ?? "null"));
            foreach (var mark in new[] { "check", "lock", "more" }) Assert.That(IconGlyphs.Has(mark), Is.True, mark);
            Assert.That(ChoiceIcons.Icons.Distinct().Count(), Is.EqualTo(ChoiceIcons.Icons.Count()), "one row an icon");
        }

        [Test]
        public void A_list_keeps_one_icon_column_and_marks_a_shut_choice_once()
        {
            // a mixed list: the rows without an icon get an empty cell (null here), so the labels line up
            var icons = ChoiceIcons.ForList(new[] { "119에 전화한다", "지금은 어렵습니다", "라디오를 켠다", "계단으로 내려간다" }, new[] { false, false, true, false });
            Assert.That(icons, Is.EqualTo(new[] { "phone", null, null, "stairs" }), "the shut choice keeps its text mark and gets no second one");
            Assert.That(ChoiceIcons.ForList(new[] { "네", "아니요" }, new[] { false, false }).All(i => i == null), Is.True, "no row matches: no column");
            Assert.That(ChoiceIcons.ForList(new[] { "문을 연다" }, null), Is.EqualTo(new[] { "door" }));
            Assert.That(ChoiceIcons.ForList(null, null).Length, Is.EqualTo(0));
        }

        // ------------------------------------------------------------------ a card with several buttons

        [Test]
        public void The_first_move_on_a_card_lands_on_its_primary_button()
        {
            // 「C로 갈게요」(primary) 「A로 갈게요」 「B로 갈게요」
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(-1, 3, 1, true, 0), Is.EqualTo(0), "Tab");
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(-1, 3, -1, false, 0), Is.EqualTo(0), "the left arrow too");
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(-1, 3, 0, false, 2), Is.EqualTo(2), "the pad's A with nothing focused");
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(0, 3, 1, true, 0), Is.EqualTo(1));
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(2, 3, 1, true, 0), Is.EqualTo(0), "Tab wraps");
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(2, 3, 1, false, 0), Is.EqualTo(2), "an arrow stops at the end");
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(0, 3, -1, true, 0), Is.EqualTo(2), "Shift+Tab wraps back");
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(-1, 0, 1, true, 0), Is.EqualTo(-1));
            Assert.That(AiOn.UI.CardFocus.StepFromPrimary(-1, 2, 1, true, 9), Is.EqualTo(1), "a primary out of range is kept inside");
        }

        [Test]
        public void Enter_takes_the_primary_until_the_focus_was_moved()
        {
            Assert.That(AiOn.UI.CardFocus.EnterTakes(-1, 3, 0), Is.EqualTo(0), "nothing focused: the primary, as before");
            Assert.That(AiOn.UI.CardFocus.EnterTakes(-1, 3, 2), Is.EqualTo(2));
            Assert.That(AiOn.UI.CardFocus.EnterTakes(1, 3, 0), Is.EqualTo(1), "the one in focus");
            Assert.That(AiOn.UI.CardFocus.EnterTakes(7, 3, 0), Is.EqualTo(0), "a focus out of range is not an action");
        }

        // ------------------------------------------------------------------ whose voice

        [Test]
        public void The_talk_box_knows_whose_voice_it_is()
        {
            Assert.That(TalkLook.Voice("서연", "303호 이웃", "normal"), Is.EqualTo(TalkVoice.Person));
            Assert.That(TalkLook.Voice("정민", "", "normal"), Is.EqualTo(TalkVoice.Self));
            Assert.That(TalkLook.Voice("판단", "", "normal"), Is.EqualTo(TalkVoice.Judgement));
            Assert.That(TalkLook.Voice("정민", "판단", "normal"), Is.EqualTo(TalkVoice.Judgement));
            Assert.That(TalkLook.Voice("윤 팀장", "문자", "normal"), Is.EqualTo(TalkVoice.Device));
            Assert.That(TalkLook.Voice("라디오", "", "normal"), Is.EqualTo(TalkVoice.Official));
            Assert.That(TalkLook.Voice("현관", "살펴보기", "normal"), Is.EqualTo(TalkVoice.Scene));
            Assert.That(TalkLook.Voice("서연", "303호 이웃", "miss"), Is.EqualTo(TalkVoice.Miss), "a miss is amber whoever speaks");
            Assert.That(TalkLook.Voice(null, null, null), Is.EqualTo(TalkVoice.Person));
        }

        [Test]
        public void Every_voice_has_a_colour()
        {
            foreach (TalkVoice v in Enum.GetValues(typeof(TalkVoice)))
            {
                string hex = TalkLook.Hex(v);
                Assert.That(hex.Length, Is.EqualTo(7), v.ToString());
                Assert.That(hex[0], Is.EqualTo('#'), v.ToString());
                Assert.That(hex.Substring(1).All(Uri.IsHexDigit), Is.True, v.ToString());
            }
            Assert.That(TalkLook.Hex(TalkVoice.Miss), Is.Not.EqualTo(TalkLook.Hex(TalkVoice.Person)));
        }

        [Test]
        public void The_line_counter_is_pips_for_short_talks()
        {
            Assert.That(TalkLook.Pips(1), Is.False, "one line needs no counter");
            Assert.That(TalkLook.Pips(2), Is.True);
            Assert.That(TalkLook.Pips(TalkLook.MaxPips), Is.True);
            Assert.That(TalkLook.Pips(TalkLook.MaxPips + 1), Is.False, "a long talk keeps the numbers");
        }

        // ------------------------------------------------------------------ choice focus

        [Test]
        public void Focus_steps_over_the_choices_that_cannot_be_picked()
        {
            var open = new[] { true, false, true, true };
            Assert.That(ChoiceFocus.Step(-1, open, 1), Is.EqualTo(0), "down from nothing: the first open one");
            Assert.That(ChoiceFocus.Step(-1, open, -1), Is.EqualTo(3), "up from nothing: the last open one");
            Assert.That(ChoiceFocus.Step(0, open, 1), Is.EqualTo(2), "over the locked one");
            Assert.That(ChoiceFocus.Step(2, open, -1), Is.EqualTo(0));
            Assert.That(ChoiceFocus.Step(3, open, 1), Is.EqualTo(0), "wraps");
            Assert.That(ChoiceFocus.Step(0, open, -1), Is.EqualTo(3), "wraps");
            Assert.That(ChoiceFocus.Step(2, open, 0), Is.EqualTo(2));
        }

        [Test]
        public void Focus_has_nowhere_to_go_when_nothing_is_open()
        {
            Assert.That(ChoiceFocus.Step(-1, new[] { false, false }, 1), Is.EqualTo(-1));
            Assert.That(ChoiceFocus.Step(-1, new bool[0], 1), Is.EqualTo(-1));
            Assert.That(ChoiceFocus.Step(-1, null, 1), Is.EqualTo(-1));
            Assert.That(ChoiceFocus.Step(0, new[] { true }, 1), Is.EqualTo(0), "the only one keeps the focus");
        }

        // ------------------------------------------------------------------ line icons

        [Test]
        public void Every_icon_parses_and_stays_on_its_grid()
        {
            int count = 0;
            foreach (var name in IconGlyphs.Names)
            {
                var shapes = IconGlyphs.Get(name);
                Assert.That(shapes, Is.Not.Null, name);
                Assert.That(shapes.Count, Is.GreaterThan(0), name);
                foreach (var s in shapes)
                {
                    Assert.That(s.Points.Length % 2, Is.EqualTo(0), name);
                    Assert.That(s.Points.Length, Is.GreaterThanOrEqualTo(4), name);
                    foreach (var v in s.Points)
                    {
                        Assert.That(v, Is.GreaterThanOrEqualTo(0.5f), name + ": a stroke off the grid's edge is cut");
                        Assert.That(v, Is.LessThanOrEqualTo(IconGlyphs.Grid - 0.5f), name);
                    }
                }
                count++;
            }
            Assert.That(count, Is.GreaterThanOrEqualTo(30));
            Assert.That(IconGlyphs.Get("no-such-icon"), Is.Null);
            Assert.That(IconGlyphs.Get(null), Is.Null);
            Assert.That(IconGlyphs.Has(null), Is.False);
        }

        [Test]
        public void The_path_language_reads_strokes_fills_and_arcs()
        {
            var shapes = IconGlyphs.Parse("M 1 2 3 4; Z 1 1 5 1 5 5; R 2 3 10 4; D 12 12 2; A 12 12 6 0 90");
            Assert.That(shapes.Length, Is.EqualTo(5));
            Assert.That((shapes[0].Fill, shapes[0].Closed, shapes[0].Points.Length), Is.EqualTo((false, false, 4)));
            Assert.That((shapes[1].Fill, shapes[1].Closed), Is.EqualTo((false, true)));
            Assert.That(string.Join(",", shapes[2].Points), Is.EqualTo("2,3,12,3,12,7,2,7"), "a rectangle is its four corners");
            Assert.That((shapes[3].Fill, shapes[3].Closed), Is.EqualTo((true, true)));
            var arc = shapes[4];
            Assert.That(arc.Closed, Is.False);
            Assert.That(arc.Points[0], Is.EqualTo(18f).Within(1e-3f), "starts at 0 degrees: to the right");
            Assert.That(arc.Points[1], Is.EqualTo(12f).Within(1e-3f));
            Assert.That(arc.Points[arc.Points.Length - 2], Is.EqualTo(12f).Within(1e-3f), "ends at 90 degrees: straight down");
            Assert.That(arc.Points[arc.Points.Length - 1], Is.EqualTo(18f).Within(1e-3f));
        }

        [Test]
        public void A_bad_path_is_refused()
        {
            Assert.Throws<FormatException>(() => IconGlyphs.Parse("Q 1 2 3 4"));
            Assert.Throws<FormatException>(() => IconGlyphs.Parse("M 1 2 3"));
            Assert.Throws<FormatException>(() => IconGlyphs.Parse("C 1 2"));
        }
    }
}
