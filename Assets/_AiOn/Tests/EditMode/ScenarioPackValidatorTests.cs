// Scenario packs (Game/Packs): the contract's §5 rules. The fixture passes; each rule rejects a pack crafted to break it.
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Game.Packs;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class ScenarioPackValidatorTests
    {
        static readonly Facts Merged = FakeStoryHost.LoadFacts();

        static List<string> Problems(ScenarioPack p, IEnumerable<string> deeds = null, IEnumerable<string> endings = null) =>
            PackValidator.Problems(p, Merged, deeds, endings);

        /// <summary>The fixture with one change; the problems it gets.</summary>
        static List<string> Broken(Action<JObject> change)
        {
            var o = JObject.Parse(ScenarioPackParserTests.FixtureText);
            change(o);
            return Problems(ScenarioPackParser.Parse(o.ToString()));
        }

        static void Rejects(string expect, Action<JObject> change)
        {
            var list = Broken(change);
            Assert.That(list.Any(x => x.Contains(expect)), Is.True, $"expected a problem with '{expect}', got: {string.Join(" | ", list)}");
        }

        static JObject Beat(JObject o, string id) => (JObject)o["beats"].First(b => (string)b["id"] == id);

        [Test]
        public void TheFixture_IsValid_AndUsesRealFacts()
        {
            var p = ScenarioPackParserTests.Fixture;
            CollectionAssert.IsEmpty(Problems(p));
            // warnings never reject: classify, judgement and timed rows have no fact field, so these three cite none
            Assert.That(PackValidator.Warnings(p), Is.EqualTo(new[] { "beats[sort]: the minigame cites no fact", "beats[judge]: the minigame cites no fact", "beats[rush]: the minigame cites no fact" }));
            foreach (var id in p.Deeds.SelectMany(d => d.Facts).Concat(p.Endings.SelectMany(e => e.Facts)))
                Assert.That(Merged.Fact(id), Is.Not.Null, id);
            Assert.That(PackValidator.VisibleStrings(p), Does.Contain("소방 점검 함께하기").And.Contain("미리 함께 본 자리가,"));
            Assert.That(PackValidator.VisibleStrings(p), Does.Not.Contain(p.Summary), "the summary is shown in tools, not in the game");
        }

        [Test]
        public void AMinigameLevelFactsList_CitesFacts_ForTemplatesWhoseRowsHaveNone()
        {
            var real = ScenarioPackParserTests.Fixture.Deeds.SelectMany(d => d.Facts).First();
            var o = JObject.Parse(ScenarioPackParserTests.FixtureText);
            Beat(o, "judge")["facts"] = new JArray(real);
            var p = ScenarioPackParser.Parse(o.ToString());
            CollectionAssert.IsEmpty(Problems(p));
            Assert.That(PackValidator.Warnings(p), Is.EqualTo(new[] { "beats[sort]: the minigame cites no fact", "beats[rush]: the minigame cites no fact" }));
            Rejects("unknown fact id: no_such_fact", x => Beat(x, "judge")["facts"] = new JArray("no_such_fact"));
            Rejects("beats[7].facts", x => Beat(x, "judge")["facts"] = new JArray(real, real, real, real));
        }

        [Test]
        public void Totals_FollowTheContract()
        {
            var p = ScenarioPackParserTests.Fixture;
            var totals = p.Beats.Where(b => b.Kind == "minigame").Select(PackValidator.Total).ToArray();
            Assert.That(totals, Is.EqualTo(new[] { 2, 1, 3, 2, 2, 2 }), "classify items, quiz items, steps, need, rounds, good actions that fit");
            Assert.That(PackValidator.TimedTotal(6, p.Beats[8].Actions), Is.EqualTo(1), "4 + 3 no longer fit in 6 minutes");
        }

        [Test]
        public void Ids_AndRequiredFields()
        {
            Rejects("id", o => o["id"] = "fire_check");
            Rejects("id", o => o["id"] = "pk_A");
            Rejects("title", o => o["title"] = new string('가', 31));
            Rejects("summary", o => o["summary"] = "");
            Rejects("createdAt", o => o["createdAt"] = "2026-12-7");
            Rejects("hook: required", o => o.Remove("hook"));
            Rejects("hook.kind", o => o["hook"]["kind"] = "mid_alarm");
            Rejects("hook.label", o => o["hook"]["label"] = "소방 점검을 처음부터 끝까지 함께하기");
            Rejects("hook.cost", o => o["hook"]["cost"] = 3);
            Rejects("hook.icon", o => o["hook"]["icon"] = "fire");
            Rejects("beats", o => o["beats"] = new JArray());
            Rejects("duplicate beat id", o => Beat(o, "meet")["id"] = "intro");
            Rejects("beats[0].id", o => Beat(o, "intro")["id"] = "Intro!");
            Rejects("beats[0].kind", o => Beat(o, "intro")["kind"] = "video");
            Rejects("beats[0].body", o => Beat(o, "intro")["body"] = new JArray("하나.", "둘.", "셋.", "넷.", "다섯."));
            Rejects("beats[0].button", o => Beat(o, "intro")["button"] = "아주 길게 쓴 버튼 이름입니다");
        }

        [Test]
        public void Deeds_AreUniqueKnownAndInRange()
        {
            Rejects("duplicate deed id", o => o["deeds"][0]["id"] = "pk_test_full_ready");
            Rejects("deeds[0].id", o => o["deeds"][0]["id"] = "mart_share");
            Rejects("unknown axis: money", o => o["deeds"][0]["w"]["money"] = 1);
            Rejects("must be -3..4", o => o["deeds"][0]["w"]["town"] = 5);
            Rejects("unknown fact id: no_such_fact", o => ((JArray)o["deeds"][0]["facts"]).Add("no_such_fact"));
            Rejects("deeds[0].short", o => o["deeds"][0]["short"] = new string('가', 41));
            // another pack already took the id
            var list = Problems(ScenarioPackParserTests.Fixture, deeds: new[] { "pk_test_full_good" });
            Assert.That(list.Any(x => x.Contains("duplicate deed id")), Is.True, string.Join(" | ", list));
            // a deed of a pack accepted earlier is taken, but never a reference: addon if / line if name the game's or this pack's
            var o = JObject.Parse(ScenarioPackParserTests.FixtureText);
            o["endingAddons"][0]["if"] = "pk_other_pack_deed";
            var refs = Problems(ScenarioPackParser.Parse(o.ToString()), deeds: new[] { "pk_other_pack_deed" });
            Assert.That(refs.Any(x => x.Contains("endingAddons[0].if") && x.Contains("unknown deed: pk_other_pack_deed")), Is.True, string.Join(" | ", refs));
        }

        [Test]
        public void Choices_AndOutcomes_UseOnlyThisPacksDeeds()
        {
            Rejects("deed must be a pk_ deed of this pack: mart_share", o => Beat(o, "meet")["choices"][0]["deed"] = "mart_share");
            Rejects("deed must be a pk_ deed of this pack: pk_other", o => Beat(o, "rush")["outcomes"]["good"]["deed"] = "pk_other");
            Rejects("kind must be good, ok or rethink", o => Beat(o, "meet")["choices"][0]["kind"] = "great");
            Rejects("stat must be tension or fatigue", o => Beat(o, "quiz")["outcomes"]["good"]["stat"] = new JObject { ["health"] = 5 });
            Rejects("must be -20..20", o => Beat(o, "quiz")["outcomes"]["good"]["stat"]["tension"] = -30);
            Rejects("know value", o => Beat(o, "meet")["choices"][0]["know"]["met"] = new JObject());
            Rejects("toast", o => Beat(o, "rush")["outcomes"]["good"]["toast"] = new string('가', 41));
            Rejects("duplicate id: join", o => Beat(o, "meet")["choices"][1]["id"] = "join");
            Rejects("feedback", o => Beat(o, "meet")["choices"][0]["feedback"] = new JArray("하나.", "둘.", "셋."));
        }

        [Test]
        public void Minigames_KeepTheirTemplatesShape()
        {
            Rejects("template", o => Beat(o, "sort")["template"] = "memory");
            Rejects("must be a label id", o => Beat(o, "sort")["items"][0]["answer"] = "guess");
            Rejects("labels", o => ((JArray)Beat(o, "sort")["labels"]).RemoveAt(1));
            Rejects("must be an option id", o => Beat(o, "quiz")["items"][0]["correct"] = "fire");
            Rejects("options", o => ((JArray)Beat(o, "quiz")["items"][0]["options"]).Add(new JObject { ["id"] = "x", ["text"] = new string('가', 25) }));
            Rejects("steps", o => ((JArray)Beat(o, "order")["steps"]).RemoveAt(2));
            Rejects("prompt", o => Beat(o, "order")["prompt"] = new string('가', 41));
            Rejects("need", o => Beat(o, "spot")["need"] = 3);
            Rejects("kind must be good, ok or rethink", o => ((JObject)Beat(o, "judge")["rounds"][1]["choices"][0]).Remove("kind"));
            Rejects("rounds", o => Beat(o, "judge")["rounds"] = new JArray());
            Rejects("minutes", o => Beat(o, "rush")["minutes"] = 40);
            Rejects("must be 1..15", o => Beat(o, "rush")["actions"][0]["minutes"] = 16);
            Rejects("pass", o => Beat(o, "sort")["pass"] = 3);
            Rejects("pass", o => Beat(o, "quiz")["pass"] = 0);
            Rejects("title", o => Beat(o, "sort")["title"] = new string('가', 21));
            Rejects("unknown fact id: ext_9", o => Beat(o, "order")["steps"][0]["fact"] = "ext_9");
            Rejects("unknown fact id: nope", o => Beat(o, "facts1")["ids"][0] = "nope");
        }

        [Test]
        public void TextRules_ApplyToEveryVisibleString()
        {
            Rejects("sentence over 64", o => Beat(o, "intro")["body"][0] = new string('가', 65) + ".");
            Rejects("hard word without a gloss: 즉시", o => Beat(o, "meet")["lines"][0] = "즉시 소화기를 확인합니다.");
            CollectionAssert.IsEmpty(Broken(o => Beat(o, "meet")["lines"][0] = "즉시(바로) 소화기를 확인합니다."), "a glossed hard word is fine");
            Rejects("hard word without a gloss: 착용", o => Beat(o, "judge")["rounds"][0]["choices"][0]["feedback"][0] = "마스크를 착용했다.");
            Rejects("banned wording: 터널", o => o["endings"][0]["lines"][0]["text"] = "터널로 피했다.");
            Rejects("banned wording: 사망", o => Beat(o, "sort")["items"][1]["why"] = "사망자가 있다는 말입니다.");
            Rejects("Latin letters", o => Beat(o, "spot")["hotspots"][0]["label"] = "OK 표지");
            CollectionAssert.IsEmpty(Broken(o => Beat(o, "spot")["hotspots"][0]["label"] = "B 출입구 앞 자전거"), "map labels are the game's notation");
            CollectionAssert.IsEmpty(Broken(o => Beat(o, "intro")["meta"] = "D+3 오후"), "day counters too");
            Rejects("unverified number: 1337", o => o["deeds"][0]["line"] = "1337에 물었다.");
            Rejects("unverified number: 113", o => Beat(o, "quiz")["items"][0]["why"] = "113에 신고합니다.");
            CollectionAssert.IsEmpty(Broken(o => Beat(o, "quiz")["items"][0]["why"] = "1338이나 119에 알립니다."), "1338 and 119 are verified numbers");
            Rejects("\"2분\"", o => Beat(o, "rush")["actions"][0]["feedback"][0] = "2분마다 바꿔 든다.");
            Rejects("plain", o => o["plain"]["오늘 소화기랑 소화전을 같이 볼래요?"] = "지체 없이 보러 가요.");
            Assert.That(PackValidator.TextProblems("명부(이름 적는 종이)를 봅니다. 명부(이름 적는 종이)에 적습니다."), Is.Empty, "every use glossed");
            Assert.That(PackValidator.TextProblems("명부(이름 적는 종이)와 명부를 봤다."), Has.Some.Contains("명부"), "contract §5 and the studio: every use, not only the first");
            Assert.That(PackValidator.TextProblems("명부를 봅니다. 명부(이름 적는 종이)에 적습니다."), Has.Some.Contains("명부"));
        }

        [Test]
        public void Endings_AndAddons_ReferToRealThings()
        {
            Rejects("needs at least one pk_ deed of this pack", o => o["endings"][0]["requires"] = new JArray("mart_share"));
            Rejects("unknown deed: pk_nope", o => ((JArray)o["endings"][0]["requires"]).Add("pk_nope"));
            Rejects("unknown path: home", o => ((JArray)o["endings"][0]["paths"]).Add("home"));
            Rejects("paths: required", o => o["endings"][0]["paths"] = new JArray());
            Rejects("unknown axis: luck", o => ((JArray)o["endings"][0]["need"]).Add(new JObject { ["axis"] = "luck", ["min"] = 2 }));
            Rejects("min must be 1..20", o => o["endings"][0]["need"][0]["min"] = 21);
            CollectionAssert.IsEmpty(Broken(o => o["endings"][0]["need"][0]["axis"] = "care"), "the port's axes count");
            Rejects("exactly 2 lines", o => ((JArray)o["endings"][0]["epilogue"]["card"]).Add("셋째 줄"));
            Rejects("epilogue: required", o => ((JObject)o["endings"][1]).Remove("epilogue"));
            Rejects("endings[0].id", o => o["endings"][0]["id"] = "commons"); // a built-in id never matches the pk_ pattern
            Rejects("duplicate ending id: pk_test_full_end", o => o["endings"][1]["id"] = "pk_test_full_end");
            Rejects("at most 2 sentences", o => o["endings"][0]["lines"][0]["text"] = "하나. 둘. 셋.");
            Rejects("lines", o => ((JArray)o["endings"][1]["lines"]).RemoveAt(1));
            Rejects("endings[0].title", o => o["endings"][0]["title"] = new string('가', 21));
            Rejects("endingAddons[0].ending", o => o["endingAddons"][0]["ending"] = "nowhere");
            Rejects("endingAddons[0].if", o => o["endingAddons"][0]["if"] = "pk_nope");
            Rejects("at most 2 sentences", o => o["endingAddons"][0]["text"] = "하나. 둘. 셋.");
            CollectionAssert.IsEmpty(Broken(o => o["endingAddons"][0]["ending"] = "pk_test_full_end"), "an addon may extend this pack's own ending");
            CollectionAssert.IsEmpty(Broken(o => o["endingAddons"][0]["if"] = "mart_share"), "or read a game deed");
            var list = Problems(ScenarioPackParserTests.Fixture, endings: new[] { "pk_test_full_end" });
            Assert.That(list.Any(x => x.Contains("duplicate ending id")), Is.True, string.Join(" | ", list));
        }

        [Test]
        public void AnEveningInterlude_NeedsNoPlannerFields()
        {
            CollectionAssert.IsEmpty(Broken(o => o["hook"] = new JObject { ["kind"] = "eve_interlude" }));
        }

        [Test]
        public void LoadAll_SkipsBadPacks_WithOneWarningEach_AndRegistersTheRest()
        {
            try
            {
                var good = ScenarioPackParserTests.FixtureText;
                var o = JObject.Parse(good);
                o["id"] = "pk_test_bad"; o["title"] = "";
                var warnings = new List<string>();
                var ids = ScenarioPacks.LoadAll(new[] { ("pk_test_full", good), ("pk_test_bad", o.ToString()), ("broken", "{ nope"), ("pk_test_twin", good) }, Merged, warnings.Add);
                Assert.That(ids, Is.EqualTo(new[] { "pk_test_full" }));
                Assert.That(warnings, Has.Count.EqualTo(3), string.Join(" | ", warnings));
                Assert.That(warnings.All(w => w.StartsWith("[packs] ", StringComparison.Ordinal)), Is.True);
                Assert.That(warnings.Any(w => w.StartsWith("[packs] broken: not valid JSON", StringComparison.Ordinal)), Is.True);
                Assert.That(warnings.Any(w => w.StartsWith("[packs] pk_test_bad: title", StringComparison.Ordinal)), Is.True, string.Join(" | ", warnings));
                Assert.That(ScenarioPacks.Registered.Select(p => p.Id), Is.EqualTo(new[] { "pk_test_full" }));
            }
            finally { ScenarioPacks.Reset(); }
        }
    }
}
