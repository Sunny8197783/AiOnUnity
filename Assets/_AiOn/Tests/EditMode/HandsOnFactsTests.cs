using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AiOn.Game;
using NUnit.Framework;
using static AiOn.Tests.TestSupport;

namespace AiOn.Tests
{
    /// <summary>
    /// The hands-on facts (ids ho_*, Data/Source/facts-ext.json; Game/FactsHandsOn.cs): the checked sentences behind the
    /// objects the player operates by hand (extinguisher, radio, AED, gas valves, breaker panel, blackout light). Every id
    /// the benches were given resolves with its text, source link and the day it was checked; the wording keeps the sourced
    /// conditions; and what official sources do not say (Docs/HANDSON_FACTS.md) has not crept in.
    /// </summary>
    public class HandsOnFactsTests
    {
        const string BaseFile = "../../../Data/Source/facts.json";
        const string ExtFile = "../../../Data/Source/facts-ext.json";

        /// <summary>The day the research and an independent check both opened the source pages.</summary>
        public const string CheckedOn = "2026-12-03";

        // Read again on every run of the fixture: the editor keeps statics between runs until a script compiles, and
        // facts-ext.json is the file people keep editing. A cached copy would judge the old data.
        static Facts Merged, Ext;

        [OneTimeSetUp]
        public void Load()
        {
            Merged = Facts.Load(Fixture(BaseFile), Fixture(ExtFile));
            Ext = Facts.Load(Fixture(ExtFile));
        }

        [TearDown]
        public void Off() { EasyKorean.On = false; }

        /// <summary>The ids as the bench streams were given them, written out (a typo in FactsHandsOn must fail here).</summary>
        static readonly string[] Given =
        {
            "ho_ext_pin_lever", "ho_ext_pin_free", "ho_ext_pin_body", "ho_ext_seal", "ho_ext_pin_force", "ho_ext_stand",
            "ho_ext_sweep", "ho_ext_release", "ho_ext_gauge", "ho_ext_life", "ho_ext_small",
            "ho_radio_listen", "ho_radio_batteries", "ho_radio_shelter", "ho_radio_blackout", "ho_radio_signals", "ho_radio_fm",
            "ho_radio_am", "ho_radio_reach", "ho_radio_kbs", "ho_radio_tunnel",
            "ho_aed_power", "ho_aed_pads", "ho_aed_wipe", "ho_aed_connect", "ho_aed_analyze", "ho_aed_shock", "ho_aed_resume",
            "ho_aed_repeat",
            "ho_gas_close", "ho_gas_no_electric", "ho_gas_main", "ho_elec_test", "ho_elec_flood", "ho_light_blackout",
        };

        static IEnumerable<string> Sentences(string text) => EasyKorean.Sentences(text).Select(s => s.Trim());

        /// <summary>The checked text and its plain wording: both are shown, so both keep the rules.</summary>
        static IEnumerable<string> Shown(string id)
        {
            yield return Merged.Text(id);
            if (Merged.Plain(id) is string p) yield return p;
        }

        [Test]
        public void The_id_list_is_the_one_the_benches_were_given_and_the_file_has_no_other_ho_id()
        {
            Assert.AreEqual(35, Given.Length);
            CollectionAssert.AreEquivalent(Given, FactsHandsOn.All);
            Assert.AreEqual(Given.Length, FactsHandsOn.All.Distinct().Count(), "no id twice");
            CollectionAssert.AreEquivalent(Given, Ext.All.Select(f => f.Id).Where(FactsHandsOn.IsHandsOn), "facts-ext.json");
            Assert.AreEqual(11, FactsHandsOn.Extinguisher.Count);
            Assert.AreEqual(10, FactsHandsOn.Radio.Count);
            Assert.AreEqual(8, FactsHandsOn.Aed.Count);
            Assert.AreEqual(6, FactsHandsOn.Utilities.Count);
            Assert.That(FactsHandsOn.Extinguisher, Is.All.StartWith("ho_ext_"));
            Assert.That(FactsHandsOn.Radio, Is.All.StartWith("ho_radio_"));
            Assert.That(FactsHandsOn.Aed, Is.All.StartWith("ho_aed_"));
            Assert.IsFalse(FactsHandsOn.IsHandsOn(null));
            Assert.IsFalse(FactsHandsOn.IsHandsOn("ext_gauge"), "an older extinguisher fact is not a hands-on id");
        }

        [Test]
        public void Every_hands_on_id_written_in_the_game_code_is_one_of_the_checked_facts()
        {
            // A bench that spells an id as a string literal (Game/HandsOn/ExtinguisherBenchLogic.cs does) gets a null
            // citation for a typo and the screen then shows no fact line at all, silently. So every "ho_..." literal in
            // the scripts must be an id of this set.
            var known = new HashSet<string>(FactsHandsOn.All);
            var literal = new Regex("\"(ho_[a-z0-9_]+)\"");
            var used = new HashSet<string>();
            foreach (var file in Directory.GetFiles(Path.Combine("Assets", "_AiOn", "Scripts"), "*.cs", SearchOption.AllDirectories))
                foreach (Match hit in literal.Matches(File.ReadAllText(file)))
                {
                    string id = hit.Groups[1].Value;
                    Assert.IsTrue(known.Contains(id), Path.GetFileName(file) + " names \"" + id + "\", which is not a fact in facts-ext.json");
                    if (Path.GetFileName(file) != "FactsHandsOn.cs") used.Add(id);
                }
            CollectionAssert.IsSubsetOf(Given, known);
            // every id a bench uses resolves to a sentence the player can read
            foreach (var id in used) Assert.IsFalse(string.IsNullOrWhiteSpace(Merged.Cite(id)?.Text), id);
        }

        [Test]
        public void A_page_the_game_already_lists_reads_as_a_second_citation_and_no_row_is_repeated()
        {
            var m = Merged;
            // the 출처 screen lists every source under its publisher: two rows of one publisher never share a title
            foreach (var g in m.Sources.GroupBy(s => s.Publisher + " · " + s.Title))
                Assert.AreEqual(1, g.Count(), g.Key + ": " + string.Join(", ", g.Select(s => s.Id)));
            // (checked again for this set, the row the game already had): same publisher, the same page name first, then
            // the part or edition checked this time in brackets, and the later date
            var again = new (string id, string older)[]
            {
                ("ext_ho_ps_prepare", "ps_prepare"), ("ext_ho_ps_power", "ps_power"),
                ("ext_ho_kdca_aed", "ext_kdca_healthinfo_cpr"), ("ext_ho_nfa_apt", "ext_nfa_apt"),
            };
            foreach (var (id, older) in again)
            {
                var now = m.Source(id);
                var was = m.Source(older);
                Assert.IsNotNull(now, id);
                Assert.IsNotNull(was, older);
                Assert.AreEqual(was.Publisher, now.Publisher, id);
                string page = was.Title.Split('(')[0];
                Assert.That(now.Title, Does.StartWith(page + "(").And.EndWith(")"), id + ": the page name, then what was checked");
                Assert.That(now.Title.Length, Is.GreaterThan(was.Title.Length), id);
                Assert.That(string.CompareOrdinal(now.CheckedAt, was.CheckedAt), Is.GreaterThan(0), id);
            }
            // the sentence that names its page uses the page's name as the source row has it
            Assert.AreEqual("호우 행동요령", m.Source(m.SourceId(FactsHandsOn.LightBlackout)).Title);
        }

        [Test]
        public void Every_hands_on_fact_resolves_with_its_text_source_link_and_the_day_it_was_checked()
        {
            var m = Merged;
            foreach (var id in Given)
            {
                var f = m.Fact(id);
                Assert.IsNotNull(f, id + " is missing from facts-ext.json");
                Assert.IsFalse(string.IsNullOrWhiteSpace(f.Text), id);
                Assert.IsTrue(m.IsExtension(id), id);
                var s = m.Source(f.SourceId);
                Assert.IsNotNull(s, id + " -> " + f.SourceId);
                Assert.That(s.Id, Does.StartWith("ext_ho_"), id + ": a source checked for this set, with its own date");
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Publisher), s.Id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Title), s.Id);
                Assert.That(s.Publisher, Does.Not.Contain("보조 자료"), s.Id + ": these are Korean official pages");
                Assert.That(s.Url, Does.StartWith(FactsExtTests.HttpOnlySources.Contains(s.Id) ? FactsExtTests.HttpOnlyHost : "https://"), s.Id);
                Assert.That(s.Url, Does.Not.Contain(" "), s.Id);
                Assert.AreEqual(CheckedOn, s.CheckedAt, s.Id);
                var cite = m.Cite(id);
                Assert.AreEqual(f.Text, cite.Text);
                Assert.AreEqual($"{s.Publisher} · {s.Title}", cite.Source);
                Assert.AreEqual(s.Url, cite.Url);
            }
            // the dated sources belong to this set alone, so the date says what was checked that day
            foreach (var s in Ext.Sources.Where(s => s.Id.StartsWith("ext_ho_")))
                Assert.That(Ext.All.Where(f => f.SourceId == s.Id).Select(f => f.Id), Is.All.StartWith(FactsHandsOn.Prefix), s.Id);
            Assert.AreEqual(1, FactsExtTests.HttpOnlySources.Length, "one page without https, and no more");
        }

        [Test]
        public void Every_hands_on_fact_has_a_plain_wording_that_keeps_its_numbers_and_stays_short()
        {
            var m = Merged;
            foreach (var id in Given)
            {
                var plain = m.Plain(id);
                Assert.IsNotNull(plain, id + " needs a 쉬운 한국어 sentence (facts-ext.json \"plain\")");
                CollectionAssert.IsEmpty(EasyKorean.Problems(m.Text(id), plain), id);
                EasyKorean.On = true;
                Assert.AreEqual(plain, EasyKorean.FactText(m, id), id);
                EasyKorean.On = false;
                Assert.AreEqual(m.Text(id), EasyKorean.FactText(m, id), id);
            }
        }

        [Test]
        public void Every_sentence_is_one_plain_statement_and_no_two_facts_share_a_text()
        {
            var m = Merged;
            foreach (var id in Given)
            {
                foreach (var text in Shown(id))
                {
                    foreach (var s in Sentences(text)) Assert.That(s, Does.EndWith("니다."), id + ": " + s);
                    Assert.That(text, Does.Not.Contain("!").And.Not.Contain("?"), id);
                    Assert.IsFalse(text.Any(char.IsSurrogate), id + ": no emoji");
                    Assert.AreEqual(text.Trim(), text, id);
                }
                // EasyKorean finds a fact's plain wording by its text: a sentence two facts share would show the wrong one
                Assert.AreEqual(1, m.All.Count(f => f.Text == m.Text(id)), id + " repeats another fact's sentence word for word");
            }
        }

        [Test]
        public void The_new_facts_keep_to_the_topics_the_game_already_has()
        {
            var m = Merged;
            var known = new HashSet<string>(m.All.Where(f => !FactsHandsOn.IsHandsOn(f.Id)).Select(f => f.Topic));
            foreach (var id in Given) Assert.IsTrue(known.Contains(m.Fact(id).Topic), id + ": a topic the game already has");
            Assert.That(FactsHandsOn.Extinguisher.Select(id => m.Fact(id).Topic), Is.All.EqualTo("fire"));
            Assert.That(FactsHandsOn.Radio.Select(id => m.Fact(id).Topic), Is.All.EqualTo("comms"));
            Assert.That(FactsHandsOn.Aed.Select(id => m.Fact(id).Topic), Is.All.EqualTo("cpr"));
            // the 생존 가이드 cards have fixed lines: adding facts to a topic does not change a card
            foreach (var card in GuideLogic.Cards(m))
                Assert.IsFalse(card.Lines.Any(l => FactsHandsOn.IsHandsOn(l.FactId)), card.Id);
        }

        // ---- what official sources do NOT say (research not_supported; Docs/HANDSON_FACTS.md) ----

        static void Never(IEnumerable<string> ids, params string[] words)
        {
            foreach (var id in ids)
                foreach (var text in Shown(id))
                    foreach (var w in words) Assert.That(text, Does.Not.Contain(w), id + " must not say '" + w + "'");
        }

        [Test]
        public void Extinguisher_facts_give_no_gentle_pull_no_distance_no_seconds_and_no_twist()
        {
            // No source says to pull the pin gently: the standard is 20 N to 70 N in one motion. The documented mistake is
            // pulling while gripping the lever.
            Never(FactsHandsOn.Extinguisher, "세게", "살살", "약하게", "천천히", "힘 조절");
            // no way of breaking the seal, no twisting or turning the pin, no standing the unit on the floor, no carrying rule
            Never(FactsHandsOn.Extinguisher, "비틀", "돌려", "돌립", "끊", "바닥에 세", "바닥에 놓");
            // "잘 빠지지 않는다", never "절대 안 빠진다"; refilling is not banned anywhere
            Never(FactsHandsOn.Extinguisher, "절대", "재사용", "한 번만 쓸", "밑동");
            foreach (var id in FactsHandsOn.Extinguisher)
                foreach (var text in Shown(id))
                {
                    Assert.IsFalse(Regex.IsMatch(text, @"\d\s*(m|미터)(?![A-Za-z])"), id + ": no distance in metres");
                    Assert.IsFalse(Regex.IsMatch(text, @"\d\s*초"), id + ": no seconds of discharge");
                    Assert.IsFalse(Regex.IsMatch(text, @"\d\s*kg"), id + ": no model weight");
                }
            Assert.That(Merged.Text(FactsHandsOn.ExtPinLever), Does.Contain("손잡이").And.Contain("잘 빠지지 않습니다"));
            Assert.That(Merged.Text(FactsHandsOn.ExtPinFree), Does.Contain("손잡이를 잡지 않은 상태"));
            Assert.That(Merged.Text(FactsHandsOn.ExtPinBody), Does.Contain("몸통을 단단히 잡고"));
        }

        [Test]
        public void Radio_facts_name_no_frequency_of_a_station_no_antenna_rule_and_no_operating_order()
        {
            // AM 711 is unconfirmed; antenna handling, cranks, earphones, phones, "move to the exit" and battery sizes are
            // not in any official page; the law names the corporation (KBS), not a channel
            Never(FactsHandsOn.Radio, "711", "97.3", "안테나", "크랭크", "자가발전", "이어폰", "스마트폰", "제1라디오", "출입구", "전원 스위치", "AA");
            var m = Merged;
            Assert.That(m.Text(FactsHandsOn.RadioFm), Does.Contain("88~108MHz"));
            Assert.That(m.Text(FactsHandsOn.RadioAm), Does.Contain("526.5~1,606.5kHz").And.Contain("9kHz"));
            Assert.That(m.Text(FactsHandsOn.RadioKbs), Does.Contain("한국방송공사(KBS)").And.Contain("민방위경보방송"));
            Assert.That(m.Text(FactsHandsOn.RadioSignals), Does.Contain("경계경보는 음성방송").And.Contain("공습경보는 사이렌과 음성방송"));
            Assert.That(m.Text(FactsHandsOn.RadioBatteries), Does.Contain("여분을 충분히"), "no count or size of batteries");
            Assert.IsFalse(Regex.IsMatch(m.Text(FactsHandsOn.RadioBatteries), @"\d"));
            Assert.That(m.Text(FactsHandsOn.RadioTunnel), Does.Contain("설치해야 합니다"), "a duty of the operator, not a promise of reception");
        }

        [Test]
        public void Aed_facts_name_no_button_colour_no_energy_and_keep_the_conditional_step_conditional()
        {
            Never(FactsHandsOn.Aed, "빨간", "빨강", "초록", "녹색", "노란", "주황", "줄(J)", "2020", "교대");
            // "모두 물러나세요" is only in 소방청 material, not on the pages these facts cite
            Never(FactsHandsOn.Aed, "물러나");
            var m = Merged;
            Assert.That(m.Text(FactsHandsOn.AedConnect), Does.Contain("떨어져 있는"), "only when the pads come unplugged");
            Assert.That(m.Text(FactsHandsOn.AedShock), Does.Contain("필요할 때만").And.Contain("떨어졌는지 확인"));
            Assert.That(m.Text(FactsHandsOn.AedPads), Does.Contain("오른쪽 빗장뼈 아래").And.Contain("왼쪽 젖꼭지 아래의 중간겨드랑선"));
            // the plain wording says where that line is and keeps the term in brackets
            Assert.That(m.Plain(FactsHandsOn.AedPads), Does.Contain("오른쪽 빗장뼈 아래").And.Contain("왼쪽 젖꼭지 아래").And.Contain("(중간겨드랑선)"));
            // the page says 심폐소생술, not only 가슴압박: a rescuer giving breaths stops too
            Assert.That(m.Text(FactsHandsOn.AedAnalyze), Does.Contain("심폐소생술을 멈추고").And.Contain("손을 뗍니다").And.Not.Contain("가슴압박"));
            Assert.That(m.Plain(FactsHandsOn.AedAnalyze), Does.Contain("심폐소생술을 멈춥니다").And.Contain("손을 뗍니다"));
            Assert.That(m.Text(FactsHandsOn.AedRepeat), Does.Contain("2분마다").And.Contain("분석").And.Contain("119 구급대"));
            foreach (var id in FactsHandsOn.Aed.Where(id => id != FactsHandsOn.AedRepeat))
                foreach (var text in Shown(id)) Assert.IsFalse(Regex.IsMatch(text, @"\d"), id + ": no seconds, joules or counts");
        }

        [Test]
        public void Gas_breaker_and_light_facts_give_no_handle_direction_and_keep_their_situations()
        {
            var gas = new[] { FactsHandsOn.GasClose, FactsHandsOn.GasNoElectric, FactsHandsOn.GasMain };
            // no handle direction, no "콘센트", no "go outside to report"
            Never(gas, "직각", "수직", "나란", "가로", "세로", "콘센트", "플러그", "밖으로 나가", "밖에서");
            Never(new[] { FactsHandsOn.ElecTest, FactsHandsOn.ElecFlood }, "빨간", "빨강", "초록", "녹색", "한 달");
            var m = Merged;
            var close = m.Text(FactsHandsOn.GasClose);
            Assert.That(close.IndexOf("잠그고", System.StringComparison.Ordinal), Is.GreaterThan(0).And.LessThan(close.IndexOf("환기", System.StringComparison.Ordinal)), "valves first, then air");
            Assert.That(m.Text(FactsHandsOn.GasNoElectric), Does.Contain("전기기구").And.Contain("절대 조작하지 않습니다"));
            Assert.That(m.Text(FactsHandsOn.GasMain), Does.Contain("재난").And.Contain("계량기").And.Contain("LPG").And.Contain("용기밸브"));
            // the lever goes down for flooding (and shock, storm evacuation), never for a plain blackout
            Assert.That(m.Text(FactsHandsOn.ElecFlood), Does.Contain("물에 잠기").And.Contain("젖은 손").And.Not.Contain("정전"));
            Assert.That(m.Text(FactsHandsOn.ElecTest), Does.Contain("시험 버튼").And.Contain("정상").And.Not.Contain("정전"));
            // official pages disagree on candles, so the sentence names its page and does not say "never"
            Assert.That(m.Text(FactsHandsOn.LightBlackout), Does.StartWith("국민안전24 호우 행동요령:").And.Not.Contain("절대"));
        }

        [Test]
        public void Where_official_wording_differs_the_sentence_names_its_source_and_a_standard_reads_as_a_standard()
        {
            var m = Merged;
            // aim height is not unified (아래쪽 / 위쪽부터 / 불 쪽): the 대구소방 sentence says whose it is
            Assert.That(m.Text(FactsHandsOn.ExtRelease), Does.StartWith("대구소방안전본부 안내:").And.Contain("손잡이를 놓으면").And.Contain("멈춥니다"));
            Assert.That(m.Plain(FactsHandsOn.ExtRelease), Does.StartWith("대구소방안전본부 안내:"));
            Assert.That(m.Plain(FactsHandsOn.LightBlackout), Does.StartWith("국민안전24 호우 행동요령:"));
            // the force is a product standard (소방청 고시), not an instruction to the user
            Assert.That(m.Text(FactsHandsOn.ExtPinForce), Does.StartWith("기술기준상").And.Contain("하나의 동작").And.Contain("20 N 이상 70 N 이하"));
            Assert.That(m.Source(m.SourceId(FactsHandsOn.ExtPinForce)).Url, Does.StartWith("https://www.law.go.kr/"));
            // its plain wording still reads as a rule for the maker (never "the safety comes loose by itself") and names the unit
            Assert.That(m.Plain(FactsHandsOn.ExtPinForce), Does.StartWith("기술기준에서").And.Contain("만들어야 합니다").And.Contain("20 N(뉴턴) 이상 70 N 이하").And.Not.Contain("저절로"));
            // a small fire is put out; a growing one means leaving (no "only when", no "ceiling means run")
            Assert.That(m.Text(FactsHandsOn.ExtSmall), Does.Contain("작은 불이라면").And.Contain("불길이 커져서").And.Contain("대피합니다"));
            Assert.That(m.Text(FactsHandsOn.ExtLife), Does.Contain("10년").And.Contain("1회에 한하여 3년"));
            // older official material is dated in its title
            Assert.That(m.Source(m.SourceId(FactsHandsOn.ElecTest)).Title, Does.Contain("2007"));
            Assert.That(m.Source(m.SourceId(FactsHandsOn.ElecFlood)).Title, Does.Contain("2017"));
        }

        [Test]
        public void A_fact_that_repeats_an_older_one_uses_the_same_words()
        {
            var m = Merged;
            // (new id, the older fact that says the same from an official source, the words they share)
            var pairs = new (string id, string older, string shared)[]
            {
                (FactsHandsOn.ExtGauge, "ext_gauge", "압력계 바늘이 녹색 구간에 있어야 정상"),
                (FactsHandsOn.ExtStand, "ext_2", "바람을 등지고"),
                (FactsHandsOn.ExtStand, "ext_door", "문을 등지고"),
                (FactsHandsOn.ExtSweep, "ext_3", "손잡이를 힘껏 움켜쥐고 빗자루로"),
                (FactsHandsOn.ExtSmall, "fire_small", "불길이 천장까지 닿지 않은 작은 불이"),
                (FactsHandsOn.RadioBatteries, "radio_batt", "라디오 건전지는 여분을 충분히 준비해 둡니다"),
                (FactsHandsOn.RadioShelter, "shelter_rumor", "SNS로 퍼지는 유언비어에 주의합니다"),
                (FactsHandsOn.RadioBlackout, "power_prep", "손전등, 비상 식음료, 휴대용 라디오를"),
                (FactsHandsOn.RadioKbs, "radio_kbs", "주관방송사로 지정되어 있습니다"),
                (FactsHandsOn.RadioSignals, "alert_levels", "음성방송"),
                (FactsHandsOn.AedPower, "cpr_aed_steps", "자동심장충격기(AED)"),
                (FactsHandsOn.AedResume, "cpr_aed_clear", "바로 가슴압박을 다시 시작합니다"),
                (FactsHandsOn.LightBlackout, "candle_no", "정전 때 양초를 쓰지 말고 손전등이나 휴대폰을 사용합니다"),
            };
            foreach (var (id, older, shared) in pairs)
            {
                Assert.IsNotNull(m.Text(older), older);
                Assert.That(m.Text(older), Does.Contain(shared), older);
                Assert.That(m.Text(id), Does.Contain(shared), id + " ~ " + older);
            }
            // and the plain wordings of a pair use the same plain words
            Assert.That(m.Plain(FactsHandsOn.ExtGauge), Does.Contain("초록색 칸에 있어야 정상입니다"));
            Assert.That(m.Plain("ext_gauge"), Does.Contain("초록색 칸에 있어야 정상입니다"));
            Assert.That(m.Plain(FactsHandsOn.RadioShelter), Does.Contain("헛소문(유언비어)을 조심합니다"));
            Assert.That(m.Plain("shelter_rumor"), Does.Contain("헛소문(유언비어)을 조심합니다"));
            Assert.That(m.Plain(FactsHandsOn.LightBlackout), Does.Contain("양초를 쓰지 않습니다. 손전등이나 휴대폰을 씁니다."));
            Assert.That(m.Plain("candle_no"), Does.Contain("양초를 쓰지 않습니다. 손전등이나 휴대폰을 씁니다."));
            Assert.That(m.Plain(FactsHandsOn.AedResume), Does.Contain("바로 가슴 누르기를 다시 시작합니다"));
            Assert.That(m.Plain("cpr_aed_clear"), Does.Contain("바로 가슴 누르기를 다시 시작합니다"));
        }
    }
}
