using System.Collections.Generic;
using System.Linq;
using AiOn.UI.Readable;
using NUnit.Framework;

namespace AiOn.Tests
{
    /// <summary>
    /// The readable cards' text rules: what kind of block a paragraph is, which numbers get the accent, and how a talk
    /// line is revealed letter by letter. None of them may change a word the story wrote.
    /// </summary>
    public class ReadableTextTests
    {
        const string Hex = "#f2b33d";
        static string Em(string s) => "<b><color=" + Hex + ">" + s + "</color></b>";

        static string Kinds(params string[] body) => string.Join(" ", ReadableText.Classify(body).Select(b => b.Kind.ToString()));

        // ------------------------------------------------------------------ tags

        [Test]
        public void Strip_drops_rich_text_tags_only()
        {
            Assert.That(ReadableText.Strip("<b>119</b>에 <color=#ff0000>신고</color>"), Is.EqualTo("119에 신고"));
            Assert.That(ReadableText.Strip("<size=18><color=#94a3b8>[게임 수치]</color></size>"), Is.EqualTo("[게임 수치]"));
            Assert.That(ReadableText.Strip("3 < 5 이고 <안내>"), Is.EqualTo("3 < 5 이고 <안내>"), "other angle brackets are words");
            Assert.That(ReadableText.Strip(null), Is.EqualTo(""));
            Assert.That(ReadableText.VisibleLength("<b>119</b>"), Is.EqualTo(3));
        }

        [Test]
        public void Balanced_wants_every_tag_closed_in_order()
        {
            Assert.That(ReadableText.Balanced("<b><color=#fff>가</color></b>"), Is.True);
            Assert.That(ReadableText.Balanced("가나다"), Is.True);
            Assert.That(ReadableText.Balanced("<b><color=#fff>가</b></color>"), Is.False);
            Assert.That(ReadableText.Balanced("<b>가"), Is.False);
            Assert.That(ReadableText.Balanced("가</b>"), Is.False);
        }

        [Test]
        public void Size_tags_follow_the_text_scale()
        {
            Assert.That(ReadableText.ScaleSizes("<size=18>가</size>", 1.5f), Is.EqualTo("<size=27>가</size>"));
            Assert.That(ReadableText.ScaleSizes("<size=18>가</size>", 1f), Is.EqualTo("<size=18>가</size>"));
            Assert.That(ReadableText.ScaleSizes("<size=18>가</size> <size=16>나</size>", 0.8f), Is.EqualTo("<size=14>가</size> <size=13>나</size>"));
            Assert.That(ReadableText.ScaleSizes(null, 1.5f), Is.EqualTo(""));
        }

        [Test]
        public void Colour_tags_can_be_dropped_for_a_paper_card()
        {
            Assert.That(ReadableText.StripColor("<color=#3DC7B5>✓</color> <b>물</b>"), Is.EqualTo("✓ <b>물</b>"));
        }

        // ------------------------------------------------------------------ paragraphs

        [Test]
        public void The_first_plain_paragraph_of_a_longer_card_is_the_lead()
        {
            Assert.That(Kinds("첫 문장입니다.", "둘째 문장입니다."), Is.EqualTo("Lead Body"));
            Assert.That(Kinds("한 줄만 있는 카드입니다."), Is.EqualTo("Body"), "one paragraph is not set larger than itself");
            Assert.That(Kinds("첫 문장입니다.", "출처: 국민재난안전포털"), Is.EqualTo("Body Citation"), "a source line does not make it a lead");
            Assert.That(Kinds(new string('가', ReadableText.LeadMax + 1), "둘째"), Is.EqualTo("Body Body"), "a long opening stays body size");
            Assert.That(Kinds("· 첫째", "둘째 문장"), Is.EqualTo("Bullet Body"));
        }

        [Test]
        public void Empty_paragraphs_are_dropped_and_raw_text_is_kept()
        {
            var blocks = ReadableText.Classify(new[] { "", "  ", "· 물 2리터", null, "출처: 행정안전부" });
            Assert.That(blocks.Count, Is.EqualTo(2));
            Assert.That(blocks[0].Raw, Is.EqualTo("· 물 2리터"));
            Assert.That(blocks[1].Raw, Is.EqualTo("출처: 행정안전부"));
            Assert.That(ReadableText.Classify(null).Count, Is.EqualTo(0));
        }

        [Test]
        public void A_leading_mark_makes_a_bullet()
        {
            var b = ReadableText.Classify(new[] { "· 약봉지와 신분증" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Bullet));
            Assert.That(b.Mark, Is.EqualTo("·"));
            Assert.That(b.MarkColor, Is.Null);
            Assert.That(b.Text, Is.EqualTo("약봉지와 신분증"));

            b = ReadableText.Classify(new[] { "<color=#3DC7B5>✓</color> 방송을 먼저 들었다" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Bullet));
            Assert.That(b.Mark, Is.EqualTo("✓"));
            Assert.That(b.MarkColor, Is.EqualTo("#3DC7B5"));
            Assert.That(b.Text, Is.EqualTo("방송을 먼저 들었다"));

            b = ReadableText.Classify(new[] { "2. 문을 닫는다" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Bullet));
            Assert.That(b.Mark, Is.EqualTo("2"));
            Assert.That(b.Text, Is.EqualTo("문을 닫는다"));

            Assert.That(Kinds("○ 가방을 늦게 챙겼다"), Is.EqualTo("Bullet"));
            Assert.That(Kinds("3층에서 1층까지 두 층."), Is.EqualTo("Body"), "a number that starts a sentence is not a list number");
        }

        [Test]
        public void A_bullets_trailing_small_print_becomes_its_note()
        {
            var b = ReadableText.Classify(new[] { "<color=#F2B33D>○</color> 가방을 늦게 챙겼다 <size=18><color=#94a3b8>생존배낭은 미리 준비해 둡니다.</color></size>" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Bullet));
            Assert.That(b.Text, Is.EqualTo("가방을 늦게 챙겼다"));
            Assert.That(b.Note, Is.EqualTo("생존배낭은 미리 준비해 둡니다."));
        }

        [Test]
        public void A_paragraphs_small_print_and_source_line_become_its_note()
        {
            var b = ReadableText.Classify(new[] { "약 7분이 걸렸습니다. <size=18><color=#94a3b8>[게임 수치]</color></size>" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Body));
            Assert.That(b.Text, Is.EqualTo("약 7분이 걸렸습니다."));
            Assert.That(b.Note, Is.EqualTo("[게임 수치]"));

            // StoryContext.FactLine: "text\n— Publisher · Title"
            b = ReadableText.Classify(new[] { "소화기는 바람을 등지고 씁니다.\n— 소방청 · 소화기 사용법" })[0];
            Assert.That(b.Text, Is.EqualTo("소화기는 바람을 등지고 씁니다."));
            Assert.That(b.Note, Is.EqualTo("— 소방청 · 소화기 사용법"));
        }

        [Test]
        public void Label_and_value_lines_are_table_rows()
        {
            var b = ReadableText.Classify(new[] { "전기 복구 시점: 아직 미정" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.KeyValue));
            Assert.That(b.Head, Is.EqualTo("전기 복구 시점"));
            Assert.That(b.Text, Is.EqualTo("아직 미정"));

            b = ReadableText.Classify(new[] { "Shift — 달리기 (기력이 줄어듭니다. 가방이 무거우면 더 빨리 지칩니다)" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.KeyValue));
            Assert.That(b.Head, Is.EqualTo("Shift"));
            Assert.That(b.Text, Is.EqualTo("달리기 (기력이 줄어듭니다. 가방이 무거우면 더 빨리 지칩니다)"));

            b = ReadableText.Classify(new[] { "C 경사로: 14:00 개방 · 유도블록 · 안내 요원 있음" })[0];
            Assert.That(b.Head, Is.EqualTo("C 경사로"), "the first colon splits; the clock time stays in the value");
            Assert.That(b.Text, Is.EqualTo("14:00 개방 · 유도블록 · 안내 요원 있음"));
        }

        [Test]
        public void Sentences_with_a_colon_or_a_dash_stay_sentences()
        {
            Assert.That(Kinds("휴대폰 62% · 몸 상태: 조금 지침"), Is.EqualTo("Body"), "two halves joined by a middle dot");
            Assert.That(Kinds("정민이 말했다. 그러니까: 지금 가자"), Is.EqualTo("Body"), "the part before the colon is a sentence");
            Assert.That(Kinds("그날 새벽 — 정확히는 6시 반 — 문자가 왔다"), Is.EqualTo("Body"), "dashes used as asides");
            Assert.That(Kinds(new string('가', ReadableText.KeyMax + 1) + ": 값"), Is.EqualTo("Body"), "too long to be a label");
            Assert.That(Kinds("14:00 개방"), Is.EqualTo("Body"), "a clock time is not a label");
        }

        [Test]
        public void Two_speakers_on_one_line_are_not_one_table_row()
        {
            // the stay-or-leave decision card (Evac): 서연's line must not sit inside 박 소장's row
            string line = "박 소장: \"저는 남아서 건물 봐야죠.\" · 서연: \"저는 주민센터에 이동 지원을 신청해 뒀어요.\"";
            var b = ReadableText.Classify(new[] { line })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Body));
            Assert.That(b.Text, Is.EqualTo(line), "drawn whole, as written");
            Assert.That(Kinds("A 계단: 폐쇄 · B 계단: 개방"), Is.EqualTo("Body"), "two labelled halves");
            // one label, and middle dots inside its value: still a row
            Assert.That(Kinds("C 경사로: 14:00 개방 · 유도블록 · 안내 요원 있음"), Is.EqualTo("KeyValue"));
            Assert.That(Kinds("마음에 걸리는 말: \"임시 거처 급식이 끊겼다\" (SNS 퍼온 글 · 확인하지 않음)"), Is.EqualTo("KeyValue"));
        }

        [Test]
        public void A_row_with_a_second_dash_joins_the_table_it_sits_in()
        {
            // the controls card (UiKeys.CardLines): every line is "key — text", and three of the texts hold a dash of their own
            var blocks = ReadableText.Classify(new[]
            {
                "W A S D · 방향키 — 이동",
                "마우스 — 둘러보기 — 화면을 한 번 클릭하면 마우스만 움직여도 시점이 돕니다 (Esc로 커서 되찾기)",
                "B — 분필로 바닥에 적기 — 다음 회차의 내가 보게 됩니다",
                "K — 재난 단말기 — 상황별 행동요령",
                "H — 이 조작법 다시 보기",
            });
            Assert.That(string.Join(" ", blocks.Select(b => b.Kind.ToString())), Is.EqualTo("KeyValue KeyValue KeyValue KeyValue KeyValue"));
            Assert.That(blocks[1].Head, Is.EqualTo("마우스"));
            Assert.That(blocks[1].Text, Is.EqualTo("둘러보기 — 화면을 한 번 클릭하면 마우스만 움직여도 시점이 돕니다 (Esc로 커서 되찾기)"));
            Assert.That(blocks[3].Head, Is.EqualTo("K"));
        }

        [Test]
        public void Every_line_of_the_key_table_is_a_row()
        {
            var blocks = ReadableText.Classify(AiOn.UI.UiKeys.CardLines());
            Assert.That(blocks.Count, Is.EqualTo(AiOn.UI.UiKeys.All.Length));
            foreach (var b in blocks) Assert.That(b.Kind, Is.EqualTo(BlockKind.KeyValue), b.Raw);
        }

        [Test]
        public void Arrows_make_a_chain_of_steps()
        {
            var b = ReadableText.Classify(new[] { "내 순서: 뉴스 확인 → 가방 → 어르신" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Chain));
            Assert.That(b.Head, Is.EqualTo("내 순서"));
            Assert.That(string.Join("|", b.Steps), Is.EqualTo("뉴스 확인|가방|어르신"));

            b = ReadableText.Classify(new[] { "문을 닫는다 → 계단으로 간다" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Chain));
            Assert.That(b.Head, Is.Null);
            Assert.That(b.Steps.Count, Is.EqualTo(2));

            Assert.That(Kinds("내 순서: 없음"), Is.EqualTo("KeyValue"), "no arrow: a plain row");
            Assert.That(Kinds("가 → " + new string('나', ReadableText.StepMax + 1)), Is.EqualTo("Body"), "a step too long for a chip");
        }

        [Test]
        public void A_lead_in_ending_with_the_mark_is_a_callout()
        {
            var b = ReadableText.Classify(new[] { "<color=#8fd9cf>퍼뜨리기 전에 ▸ 출처를 확인하고, 공식 안내와 견줘 봅니다</color>" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Callout));
            Assert.That(b.Head, Is.EqualTo("퍼뜨리기 전에"));
            Assert.That(b.Text, Is.EqualTo("출처를 확인하고, 공식 안내와 견줘 봅니다"));

            b = ReadableText.Classify(new[] { "<color=#8fd9cf>기억할 것 ▸</color> 물은 하루 2리터" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Callout));
            Assert.That(b.Head, Is.EqualTo("기억할 것"));
            Assert.That(b.Text, Is.EqualTo("물은 하루 2리터"));

            Assert.That(Kinds("문을 닫았다. 그리고 ▸ 갔다"), Is.EqualTo("Body"), "a sentence before the mark is not a lead-in");
        }

        [Test]
        public void Small_print_and_source_lines_are_citations()
        {
            Assert.That(Kinds("출처: 국민재난안전포털"), Is.EqualTo("Citation"));
            var b = ReadableText.Classify(new[] { "<size=18><color=#94a3b8>재난 때는 공식 발표를 확인합니다. — 행정안전부</color></size>" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Citation));
            Assert.That(b.Text, Is.EqualTo("<color=#94a3b8>재난 때는 공식 발표를 확인합니다. — 행정안전부</color>"), "the size tag goes: the footer sets its own size");
            // the review card's sourced footer: a tinted lead-in and the grey fact, all in small print
            b = ReadableText.Classify(new[] { "<size=18><color=#8fd9cf>그날 실제로는 ▸</color> <color=#94a3b8>06:41 위급재난문자가 발송됐다. — 서울시</color></size>" })[0];
            Assert.That(b.Kind, Is.EqualTo(BlockKind.Citation));
            Assert.That(Kinds("<size=30>큰 글씨 한 줄</size>"), Is.EqualTo("Body"), "only small print");
        }

        [Test]
        public void Only_the_sources_that_end_a_card_go_to_its_footer()
        {
            // 기록 카드 "그날, 시민들은" (MountainScene.RecordCard): three 1996 lines, their source, then today's guidance, which
            // has another source. The 1996 source must stay above the guidance, never under it.
            var record = ReadableText.Classify(new[]
            {
                "1996년 9월, 강릉 앞바다에 잠수함이 좌초했다.",
                "처음 알린 사람은 새벽길을 달리던 택시 기사였다.",
                "주민들의 신고가 이어졌다.",
                "<size=18><color=#94a3b8>출처: 서울신문 · 강릉 잠수함 침투 때 주민 신고(1996.9.20)</color></size>",
                "<color=#8fd9cf>오늘의 행동요령 ▸</color> 수상한 사람과 물건은 즉시 신고합니다. 신고는 경찰(112)에 합니다.",
            });
            Assert.That(string.Join(" ", record.Select(b => b.Kind.ToString())), Is.EqualTo("Lead Body Body Citation Callout"));
            Assert.That(ReadableText.FooterStart(record), Is.EqualTo(record.Count), "the source is not at the end: nothing is gathered, it is drawn in place");

            // a review card: the two sourced lines that end it share the footer
            var review = ReadableText.Classify(new[]
            {
                "22분 동안 무엇을 어떤 순서로 했는지 돌아봅니다.",
                "<color=#3DC7B5>✓</color> 방송을 먼저 들었다",
                "<size=18><color=#8fd9cf>그날 실제로는 ▸</color> <color=#94a3b8>06:41 위급재난문자가 발송됐다. — 서울시</color></size>",
                "<size=18><color=#94a3b8>재난 때는 공식 발표를 확인합니다. — 행정안전부</color></size>",
            });
            Assert.That(ReadableText.FooterStart(review), Is.EqualTo(2));

            // a source between paragraphs and another at the end: only the last one is the footer
            var mixed = ReadableText.Classify(new[] { "첫 문장입니다.", "출처: 가", "둘째 문장입니다.", "출처: 나" });
            Assert.That(ReadableText.FooterStart(mixed), Is.EqualTo(3));
            Assert.That(ReadableText.FooterStart(ReadableText.Classify(new[] { "출처: 가", "출처: 나" })), Is.EqualTo(0), "a card of sources only");
            Assert.That(ReadableText.FooterStart(ReadableText.Classify(new[] { "문장만 있다." })), Is.EqualTo(1));
            Assert.That(ReadableText.FooterStart(null), Is.EqualTo(0));
        }

        [Test]
        public void Small_print_is_judged_as_written_unless_the_card_scaled_it()
        {
            // every card but 루머 해부 hands its size tags unscaled: CardView classifies them at scale 1 whatever the
            // 글자 크기 setting, so an 18 px source stays a source at 80 % and a 30 px line stays body at 150 %
            Assert.That(ReadableText.Classify(new[] { "<size=18><color=#94a3b8>출처가 있는 한 줄 — 서울시</color></size>" }, 1f)[0].Kind, Is.EqualTo(BlockKind.Citation));
            Assert.That(ReadableText.Classify(new[] { "<size=30>큰 글씨 한 줄</size>" }, 1f)[0].Kind, Is.EqualTo(BlockKind.Body));
        }

        [Test]
        public void Small_print_scaled_by_the_card_is_still_small_print()
        {
            // 루머 해부 scales its own size tags (RumorAnatomy.Px): 18 px at 150 % is 27
            var blocks = ReadableText.Classify(new[] { "<size=27><color=#94a3b8>공식 발표를 확인합니다. — 행정안전부</color></size>" }, 1.5f);
            Assert.That(blocks[0].Kind, Is.EqualTo(BlockKind.Citation));
            Assert.That(ReadableText.Classify(new[] { "<size=27>본문</size>" }, 1f)[0].Kind, Is.EqualTo(BlockKind.Body));
        }

        [Test]
        public void No_block_loses_or_changes_a_visible_word()
        {
            var body = new[]
            {
                "경보가 진짜였는지가 아니라, 22분 동안 무엇을 어떤 순서로 했는지 돌아봅니다.",
                "내 순서: 뉴스 확인 → 가방 → 어르신",
                "<color=#3DC7B5>✓</color> 방송을 먼저 들었다",
                "<color=#F2B33D>○</color> 가방을 늦게 챙겼다 <size=18><color=#94a3b8>생존배낭은 미리 준비해 둡니다.</color></size>",
                "전기 복구 시점: 아직 미정",
                "<color=#8fd9cf>퍼뜨리기 전에 ▸ 출처를 확인합니다</color>",
                "소화기는 바람을 등지고 씁니다.\n— 소방청 · 소화기 사용법",
                "<size=18><color=#8fd9cf>그날 실제로는 ▸</color> <color=#94a3b8>06:41 문자가 발송됐다. — 서울시</color></size>",
            };
            foreach (var b in ReadableText.Classify(body))
            {
                // every visible letter of the paragraph is in one of the block's parts (only the layout marks may go)
                string drawn = ReadableText.Strip((b.Mark ?? "") + (b.Head ?? "") + (b.Steps != null ? string.Join("", b.Steps) : b.Text ?? "") + (b.Note ?? ""));
                string want = ReadableText.Strip(b.Raw);
                foreach (var gone in new[] { " ", "\n", ":", "—", "→", "▸" }) { drawn = drawn.Replace(gone, ""); want = want.Replace(gone, ""); }
                Assert.That(drawn, Is.EqualTo(want), b.Raw);
            }
        }

        // ------------------------------------------------------------------ emphasis

        [Test]
        public void Emergency_numbers_and_numbers_with_units_get_the_accent()
        {
            Assert.That(ReadableText.Emphasize("화재는 119, 범죄는 112에 신고합니다.", Hex), Is.EqualTo($"화재는 {Em("119")}, 범죄는 {Em("112")}에 신고합니다."));
            Assert.That(ReadableText.Emphasize("5cm 깊이로, 분당 100~120회", Hex), Is.EqualTo($"{Em("5cm")} 깊이로, 분당 {Em("100~120회")}"));
            Assert.That(ReadableText.Emphasize("30:2 비율로 14:00까지", Hex), Is.EqualTo($"{Em("30:2")} 비율로 {Em("14:00")}까지"));
            Assert.That(ReadableText.Emphasize("하루 2리터, 3일분", Hex), Is.EqualTo($"하루 {Em("2리터")}, {Em("3일분")}"), "3일분 is one amount");
            Assert.That(ReadableText.Emphasize("3일치 물, 2인분", Hex), Is.EqualTo($"{Em("3일치")} 물, {Em("2인분")}"));
            Assert.That(ReadableText.Emphasize("지금 62% 남았다", Hex), Is.EqualTo($"지금 {Em("62%")} 남았다"));
            Assert.That(ReadableText.Emphasize("전화 031-123-4567 또는 1588-1234", Hex), Is.EqualTo($"전화 {Em("031-123-4567")} 또는 {Em("1588-1234")}"));
            Assert.That(ReadableText.Emphasize("1.5 m, 3 kg, 36.5℃", Hex), Is.EqualTo($"{Em("1.5 m")}, {Em("3 kg")}, {Em("36.5℃")}"));
            Assert.That(ReadableText.Emphasize("FM 97.3MHz · 20~70N · 10년", Hex), Is.EqualTo($"FM {Em("97.3MHz")} · {Em("20~70N")} · {Em("10년")}"));
        }

        [Test]
        public void A_range_is_accented_whole()
        {
            Assert.That(ReadableText.Emphasize("평일 09:30~17:00 운영", Hex), Is.EqualTo($"평일 {Em("09:30~17:00")} 운영"), "opening hours: both ends");
            Assert.That(ReadableText.Emphasize("FM 방송은 88~108MHz 대역을 사용합니다.", Hex), Is.EqualTo($"FM 방송은 {Em("88~108MHz")} 대역을 사용합니다."));
            // the verified fact ho_radio_am: a thousands comma and a decimal point in one number
            Assert.That(ReadableText.Emphasize("AM(중파) 방송은 526.5~1,606.5kHz 대역을 9kHz 간격으로 사용합니다.", Hex),
                Is.EqualTo($"AM(중파) 방송은 {Em("526.5~1,606.5kHz")} 대역을 {Em("9kHz")} 간격으로 사용합니다."));
            Assert.That(ReadableText.Emphasize("성금 1,000원", Hex), Is.EqualTo($"성금 {Em("1,000원")}"));
        }

        [Test]
        public void An_emergency_number_inside_an_address_or_a_count_is_not_the_number()
        {
            Assert.That(ReadableText.Emphasize("119metaverse.nfa.go.kr", Hex), Is.EqualTo("119metaverse.nfa.go.kr"), "part of an address");
            Assert.That(ReadableText.Emphasize("약 120만 명이 대피했다", Hex), Is.EqualTo("약 120만 명이 대피했다"), "1.2 million people, not the 120 line");
            Assert.That(ReadableText.Emphasize("120여 명", Hex), Is.EqualTo("120여 명"));
            Assert.That(ReadableText.Emphasize("119만 누르면 됩니다", Hex), Is.EqualTo($"{Em("119")}만 누르면 됩니다"), "만 as 'only': still the number");
        }

        [Test]
        public void Plain_counts_and_room_numbers_are_left_alone()
        {
            foreach (var plain in new[] { "304호 문을 두드린다.", "2층 계단으로 3명이 왔다.", "112.5", "2023. 5. 31.", "A1 출구", "문장만 있다" })
                Assert.That(ReadableText.Emphasize(plain, Hex), Is.EqualTo(plain), plain);
            Assert.That(ReadableText.Emphasize("119호", Hex), Is.EqualTo("119호"), "a door number that looks like an emergency number");
        }

        [Test]
        public void Emphasis_stays_out_of_tags_and_of_text_the_story_already_styled()
        {
            Assert.That(ReadableText.Emphasize("<color=#8fd9cf>119 ▸</color> 지금 62% 남았다", Hex), Is.EqualTo($"<color=#8fd9cf>119 ▸</color> 지금 {Em("62%")} 남았다"));
            Assert.That(ReadableText.Emphasize("<size=18>약 7분</size> 뒤 119", Hex), Is.EqualTo($"<size=18>약 7분</size> 뒤 {Em("119")}"));
            Assert.That(ReadableText.Emphasize("<b>119</b>에 전화", Hex), Is.EqualTo($"<b>{Em("119")}</b>에 전화"), "bold alone is not a colour: the accent still applies");
            Assert.That(ReadableText.Emphasize("<color=#94a3b8>30:2</color>", Hex), Is.EqualTo("<color=#94a3b8>30:2</color>"));
        }

        [Test]
        public void Emphasis_keeps_every_letter_and_is_not_applied_twice()
        {
            foreach (var t in new[] { "화재는 119, 범죄는 112.", "약 7분이 걸렸습니다. 2번 쉬었습니다.", "<color=#3DC7B5>✓</color> 물 2리터 <size=18>(3일분)</size>" })
            {
                string once = ReadableText.Emphasize(t, Hex);
                Assert.That(ReadableText.Strip(once), Is.EqualTo(ReadableText.Strip(t)), t);
                Assert.That(ReadableText.Balanced(once), Is.True, t);
                Assert.That(ReadableText.Emphasize(once, Hex), Is.EqualTo(once), "already accented: " + t);
            }
            Assert.That(ReadableText.Emphasize(null, Hex), Is.EqualTo(""));
            Assert.That(ReadableText.Emphasize("119", null), Is.EqualTo("119"), "no accent colour: as written");
        }

        // ------------------------------------------------------------------ letter-by-letter reveal

        [Test]
        public void Reveal_hides_the_rest_without_moving_a_letter()
        {
            Assert.That(ReadableText.Reveal("가나다라", 2), Is.EqualTo("가나<color=#00000000>다라</color>"));
            Assert.That(ReadableText.Reveal("가나다라", 0), Is.EqualTo("<color=#00000000>가나다라</color>"));
            Assert.That(ReadableText.Reveal("가나다라", 4), Is.EqualTo("가나다라"));
            Assert.That(ReadableText.Reveal("가나다라", 99), Is.EqualTo("가나다라"));
            Assert.That(ReadableText.Reveal("가나다라", -3), Is.EqualTo("<color=#00000000>가나다라</color>"));
            Assert.That(ReadableText.Reveal(null, 3), Is.EqualTo(""));
        }

        [Test]
        public void Reveal_keeps_tags_whole_and_balanced_at_every_step()
        {
            string line = "화재는 <b>119</b>, <color=#ff0000>범죄</color>는 112. " + ReadableText.Emphasize("지금 62% 남았다", Hex);
            int n = ReadableText.VisibleLength(line);
            for (int i = 0; i <= n; i++)
            {
                string shown = ReadableText.Reveal(line, i);
                Assert.That(ReadableText.Balanced(shown), Is.True, "step " + i + ": " + shown);
                Assert.That(ReadableText.Strip(shown), Is.EqualTo(ReadableText.Strip(line)), "the same letters in the same places, step " + i);
            }
            Assert.That(ReadableText.Reveal(line, n), Is.EqualTo(line));
            Assert.That(ReadableText.Reveal("화재는 <b>119</b>", 6), Is.EqualTo("화재는 <b>11</b><color=#00000000><b>9</b></color>"), "a cut inside bold: closed, hidden, reopened");
        }

        [Test]
        public void Reveal_never_shows_a_colour_in_the_hidden_part()
        {
            string shown = ReadableText.Reveal("가 <color=#ff0000>나다</color> 라", 1);
            Assert.That(shown, Is.EqualTo("가<color=#00000000> 나다 라</color>"));
            Assert.That(ReadableText.Reveal("<b>가", 0), Is.EqualTo("<b>가"), "unbalanced tags: shown whole, never broken further");
        }

        [Test]
        public void Reveal_does_not_split_a_surrogate_pair()
        {
            string line = "가\U0001F526나"; // one emoji is two chars
            string shown = ReadableText.Reveal(line, 2);
            Assert.That(shown.StartsWith("가\U0001F526"), Is.True);
        }
    }
}
