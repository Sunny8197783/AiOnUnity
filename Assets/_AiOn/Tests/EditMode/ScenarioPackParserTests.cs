// Scenario packs (Game/Packs, contract docs: Docs/SCENARIO_PACKS.md): the parser reads one JSON object of format
// "aion-scenario-pack" version 1 into the POCOs, ignores unknown fields, reads a single string where lines are expected,
// and throws PackException (an English reason) for anything else.
using System.Linq;
using AiOn.Game.Packs;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class ScenarioPackParserTests
    {
        public const string FixtureName = "packs/pk_test_full.json";

        public static string FixtureText => TestSupport.Fixture(FixtureName);
        public static ScenarioPack Fixture => ScenarioPackParser.Parse(FixtureText);

        [Test]
        public void TheFixture_ParsesEveryField()
        {
            var p = Fixture;
            Assert.That(p.Format, Is.EqualTo("aion-scenario-pack"));
            Assert.That(p.Version, Is.EqualTo(1));
            Assert.That(p.Id, Is.EqualTo("pk_test_full"));
            Assert.That(p.CreatedAt, Is.EqualTo("2026-12-07"), "dates stay strings");
            Assert.That(p.IsPrepAction, Is.True);
            Assert.That(p.Hook.Cost, Is.EqualTo(1));
            Assert.That(p.Hook.Icon, Is.EqualTo("🧯"));
            Assert.That(p.Deeds.Select(d => d.Id), Is.EqualTo(new[] { "pk_test_full_good", "pk_test_full_ready" }));
            Assert.That(p.Deeds[0].W["town"], Is.EqualTo(2));
            Assert.That(p.Deeds[1].Cue, Is.Null);
            Assert.That(p.Beats.Select(b => b.Kind), Is.EqualTo(new[] { "card", "talk", "facts", "minigame", "minigame", "minigame", "minigame", "minigame", "minigame" }));
            Assert.That(p.Beats.Where(b => b.Kind == "minigame").Select(b => b.Template), Is.EqualTo(PackBeat.Templates), "all six templates");
            var talk = p.Beats[1];
            Assert.That(talk.Choices[0].Know["met"].Type, Is.EqualTo(JTokenType.Boolean));
            Assert.That(talk.Choices[1].Feedback, Is.EqualTo(new[] { "위치는 미리 봐 두는 것이 좋습니다." }), "one string reads as one line");
            Assert.That(p.Beats[8].Actions[1].Feedback, Has.Count.EqualTo(1));
            Assert.That(p.Beats[8].Actions[3].Feedback, Is.Empty, "a missing list is empty");
            Assert.That(p.Beats[6].Hotspots.Count(h => h.Hazard), Is.EqualTo(2));
            Assert.That(p.Endings.Select(e => e.Id), Is.EqualTo(new[] { "pk_test_full_end", "pk_test_full_leave" }));
            Assert.That(p.Endings[0].Lines[1].If, Is.EqualTo("pk_test_full_ready"));
            Assert.That(p.Endings[0].Need[0].Min, Is.EqualTo(4));
            Assert.That(p.Endings[1].Epilogue.Card, Has.Count.EqualTo(2));
            Assert.That(p.EndingAddons.Single().Ending, Is.EqualTo("commons"));
            Assert.That(p.Plain, Has.Count.EqualTo(1));
        }

        [Test]
        public void MissingListsAreEmpty_AndNullsAreDropped()
        {
            var o = JObject.Parse(FixtureText);
            o.Remove("deeds"); o["endings"] = null; o.Remove("endingAddons"); o.Remove("plain");
            ((JArray)o["beats"]).Add(JValue.CreateNull());
            var p = ScenarioPackParser.Parse(o.ToString());
            Assert.That(p.Deeds, Is.Empty);
            Assert.That(p.Endings, Is.Empty);
            Assert.That(p.EndingAddons, Is.Empty);
            Assert.That(p.Plain, Is.Empty);
            Assert.That(p.Beats, Has.Count.EqualTo(9));
        }

        static void Throws(string json, string reason)
        {
            var e = Assert.Throws<PackException>(() => ScenarioPackParser.Parse(json));
            StringAssert.Contains(reason, e.Message);
        }

        [Test]
        public void NotAPack_Throws_WithAnEnglishReason()
        {
            Throws("", "empty");
            Throws("{ \"format\": ", "not valid JSON");
            Throws("[1, 2]", "JSON object");
            Throws("{} {}", "trailing");
            var o = JObject.Parse(FixtureText);
            o["format"] = "aion-pack"; Throws(o.ToString(), "format");
            o = JObject.Parse(FixtureText);
            o["version"] = 2; Throws(o.ToString(), "version");
            o = JObject.Parse(FixtureText);
            o["version"] = "1"; Throws(o.ToString(), "version");
        }

        [Test]
        public void WrongJsonTypes_Throw()
        {
            var o = JObject.Parse(FixtureText);
            o["beats"] = "card"; Throws(o.ToString(), "wrong type");
            o = JObject.Parse(FixtureText);
            o["deeds"][0]["w"]["town"] = "lots"; Throws(o.ToString(), "wrong type");
            o = JObject.Parse(FixtureText);
            o["beats"][0]["body"] = new JArray(1, 2); Throws(o.ToString(), "wrong type");
            o = JObject.Parse(FixtureText);
            o["hook"] = new JArray(); Throws(o.ToString(), "wrong type");
        }

        [Test]
        public void DuplicateKeys_AreNotJson()
        {
            Throws("{\"format\":\"aion-scenario-pack\",\"version\":1,\"id\":\"pk_a\",\"id\":\"pk_b\"}", "not valid JSON");
        }
    }
}
