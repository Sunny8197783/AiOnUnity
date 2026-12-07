// Scenario packs (Game/Packs): new endings and addon lines. The fixture is registered for each test and reset after it.
// A pack ending is chosen only when the run holds its required deeds (one of them the pack's own) and meets its needs, so
// every original golden run reaches exactly the ending, lines, trace and near misses it reached before.
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Game.Packs;
using AiOn.Story.Epilogue;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class ScenarioPackEndingsTests
    {
        [SetUp] public void Register() => ScenarioPacks.Register(new[] { ScenarioPackParserTests.Fixture });
        [TearDown] public void Restore() => ScenarioPacks.Reset();

        static Fate Pick(GameState g) => Endings.PickEnding(g, GoldenRuns.FactSource);

        static GameState Run(string path, params string[] ids) => GoldenRuns.Run(path, ids);

        [Test]
        public void PackEndings_AreNumberedAfterThe13_AndResetRestoresTheGame()
        {
            Assert.That(Endings.All.Select(e => e.Id).Take(13), Is.EqualTo(Endings.BuiltIn.Select(e => e.Id)));
            Assert.That(Endings.All.Skip(13).Select(e => (e.No, e.Id, e.Kind)), Is.EqualTo(new[] { (14, "pk_test_full_end", "world"), (15, "pk_test_full_leave", "leave") }));
            Assert.That(Endings.GalleryView(new Gallery()).Select(c => c.No), Is.EqualTo(Enumerable.Range(1, 15)));
            Assert.That(Deeds.Table.Count, Is.EqualTo(Deeds.Table.Select(d => d.Id).Distinct().Count()));
            Assert.That(Deeds.Table.Any(d => d.Id.StartsWith("pk_")), Is.False, "Deeds.Table stays the original rows");
            Assert.That(Deeds.NewIds.Any(id => id.StartsWith("pk_")), Is.False);
            Assert.That(Deeds.Get("pk_test_full_good").Src, Is.EqualTo("new"));
            Assert.That(Deeds.Custom.Select(d => d.No), Is.EqualTo(new[] { Deeds.Table.Count + 1, Deeds.Table.Count + 2 }));
            Assert.That(Deeds.CueText("pk_test_full_good"), Is.EqualTo("박 소장은 이 일을 기억할 것이다."));

            ScenarioPacks.Reset();
            Assert.That(Endings.All.Count, Is.EqualTo(13));
            Assert.That(Endings.GalleryView(new Gallery()).Count, Is.EqualTo(13));
            Assert.That(Endings.ById("pk_test_full_end"), Is.Null);
            Assert.That(Deeds.Get("pk_test_full_good"), Is.Null);
            Assert.That(Deeds.Custom, Is.Empty);
            Assert.That(ScenarioPacks.Registered, Is.Empty);
        }

        [Test]
        public void APackEnding_IsChosen_WhenItsDeedsAndNeedsAreMet_BeforeTheWorldEndings()
        {
            var f = Pick(Run("stay", GoldenRuns.Commons.Append("pk_test_full_good").ToArray()));
            Assert.That(f.Id, Is.EqualTo("pk_test_full_end"), "a commons run that also holds the pack's deed (step 2 comes before the original rule)");
            Assert.That(f.No, Is.EqualTo(14));
            Assert.That(f.Kind, Is.EqualTo("world"));
            Assert.That(f.Lines, Does.Contain("단지 입구 소화전 옆에 이웃들이 그린 지도가 붙었다.").And.Contain("불이 났다는 말이 돌 때마다, 사람들은 먼저 지도를 봤다."));
            Assert.That(f.Lines.Any(l => l.StartsWith("소화기 앞은 늘 비어")), Is.False, "a line with if shows only with its deed");
            Assert.That(f.Trace.Select(t => t.Id), Does.Contain("pk_test_full_good"));
            Assert.That(f.SourceIds, Is.Not.Empty, "fire_small has a source");

            var g = Run("volunteer", GoldenRuns.Commons.Concat(new[] { "pk_test_full_good", "pk_test_full_ready" }).ToArray());
            var f2 = Pick(g);
            Assert.That(f2.Id, Is.EqualTo("pk_test_full_end"));
            Assert.That(f2.Lines, Does.Contain("소화기 앞은 늘 비어 있었다. 누구든 바로 꺼낼 수 있었다."));

            var leave = Pick(Run("bus", "pk_test_full_ready"));
            Assert.That((leave.Id, leave.No, leave.Kind), Is.EqualTo(("pk_test_full_leave", 15, "leave")));
            Assert.That(leave.Lines[0], Does.StartWith("버스는 남쪽의"), "the path's opening line stays first");
        }

        [Test]
        public void APackEnding_IsNotChosen_WithoutItsDeeds_ItsNeeds_OrItsPath()
        {
            Assert.That(Pick(GoldenRuns.Build("commons")).Id, Is.EqualTo("commons"), "requires not held");
            var weak = Run("stay", "pk_test_full_good");
            Assert.That(Pick(weak).Id, Is.EqualTo("stay"), "town 2 of 4");
            var miss = Endings.NearMisses(weak, "stay");
            Assert.That(miss.Select(m => m.Id), Does.Contain("pk_test_full_end"), "a near miss for a run that holds its deeds");
            Assert.That(miss.Single(m => m.Id == "pk_test_full_end").Tip, Is.Not.Empty);
            Assert.That(Pick(Run("walk", "pk_test_full_ready")).Id, Is.EqualTo("walk"), "not its path");
            Assert.That(Endings.NearMisses(GoldenRuns.Build("stay"), "stay").Select(m => m.Id), Has.None.StartsWith("pk_"), "never for a run without them");
            // shut comes first, whatever the pack holds
            var shut = GoldenRuns.Run("stay", new[] { "hoard", "pk_test_full_good" }, new[] { ("violence", "{how:'punch',ko:true}") });
            Assert.That(Pick(shut).Id, Is.EqualTo("shut"));
        }

        [Test]
        public void EveryGoldenRun_ReachesTheSameEnding_WithTheSameText_WithThePackRegistered()
        {
            var with = GoldenRuns.Fix.Select(f => (f.id, fate: JToken.FromObject(Pick(GoldenRuns.Build(f.id))))).ToList();
            var extra = new[] { GoldenRuns.Run("bus", Deeds.NewIds), GoldenRuns.Run("stay", Deeds.NewIds), GoldenRuns.Run("volunteer", Deeds.NewIds) };
            var withExtra = extra.Select(g => JToken.FromObject(Pick(g))).ToList();
            foreach (var (id, fate) in with) Assert.That((string)fate["id"], Is.EqualTo(id));
            ScenarioPacks.Reset();
            for (int i = 0; i < with.Count; i++)
                TestSupport.AssertSameJson(with[i].fate, JToken.FromObject(Pick(GoldenRuns.Build(with[i].id))), with[i].id);
            for (int i = 0; i < extra.Length; i++)
                TestSupport.AssertSameJson(withExtra[i], JToken.FromObject(Pick(extra[i])), "every new-choice deed, run " + i);
        }

        [Test]
        public void AnAddon_AppearsOnlyWithItsDeed()
        {
            const string addon = "공동 부엌 옆 소화기 앞은 언제나 비어 있었다.";
            var with = Pick(Run("stay", GoldenRuns.Commons.Append("pk_test_full_ready").ToArray()));
            Assert.That(with.Id, Is.EqualTo("commons"));
            Assert.That(with.Lines, Does.Contain(addon));
            var own = Pick(GoldenRuns.Build("commons")).Lines;
            Assert.That(own, Does.Not.Contain(addon));
            Assert.That(with.Lines.IndexOf(addon), Is.EqualTo(3), "after the opening and the ending's own two lines, before the ledger line");
            Assert.That(with.Lines.Where(l => l != addon), Is.EqualTo(own), "nothing else changes");
            Assert.That(Pick(Run("stay", "pk_test_full_ready")).Lines, Does.Not.Contain(addon), "only on its ending");
        }

        [Test]
        public void TheEpilogue_TheEndingRecord_AndTheGallery_HandleAPackEnding()
        {
            var g = Run("stay", GoldenRuns.Commons.Append("pk_test_full_good").ToArray());
            var plan = EpiloguePlan.For(g);
            Assert.That(plan.Ending, Is.EqualTo("pk_test_full_end"));
            Assert.That(plan.Card, Is.EqualTo(new[] { "미리 함께 본 자리가,", "그날 모두의 길이 되었다." }));
            Assert.That(plan.Footer, Is.EqualTo("엔딩 14 · 소화전 앞의 이웃들"));
            Assert.That(plan.World, Is.True, "a world ending on a town path: its beat falls back to none (EpilogueReels.WorldBeat)");
            var leave = EpiloguePlan.For(Run("bus", "pk_test_full_ready"));
            Assert.That(leave.Card, Is.EqualTo(new[] { "멀리 와서도,", "먼저 할 일은 같았다." }));
            Assert.That(leave.World, Is.False);

            var record = Debrief.EndingRecord(TestSupport.Rules, g, GoldenRuns.Fact, GoldenRuns.FactSource);
            Assert.That(record.Fate.Id, Is.EqualTo("pk_test_full_end"));

            var fate = Pick(g);
            var gal = Endings.AddToGallery((Gallery)null, fate.Id, fate.Trace.Select(t => t.Id), "2026-12-07");
            Assert.That(gal.Seen.Keys, Does.Contain("pk_test_full_end"));
            var card = Endings.GalleryView(gal).Single(c => c.Id == "pk_test_full_end");
            Assert.That((card.No, card.Seen, card.Title), Is.EqualTo((14, true, "소화전 앞의 이웃들")));
            Assert.That(gal.Seen["pk_test_full_end"].Trace, Does.Contain("pk_test_full_good"), "a pack deed is a known deed in the stored trace");
            Assert.That(card.Shorts, Has.None.Null);
            var unseen = Endings.GalleryView(new Gallery()).Single(c => c.Id == "pk_test_full_leave");
            Assert.That((unseen.Seen, unseen.Title, unseen.Hint), Is.EqualTo((false, (string)null, "할 일을 먼저 고르고 버스로 떠났다면.")));
            var finished = Challenges.FinishRun(g, (string)null, (string)null, "2026-12-07", GoldenRuns.FactSource);
            Assert.That(finished.Gal.Seen.Keys, Does.Contain("pk_test_full_end"));
        }

        [Test]
        public void PackDeeds_WeighOnTheAxes_OnlyWhenHeld()
        {
            var g = Run("stay");
            var before = Deeds.AllAxes(g, true);
            Deeds.Remember(g, "pk_test_full_good");
            var after = Deeds.AllAxes(g, true);
            Assert.That(after["town"] - before["town"], Is.EqualTo(2));
            Assert.That(after["info"] - before["info"], Is.EqualTo(1));
            Assert.That(after["report"], Is.EqualTo(before["report"]), "pack deeds weigh on the original axes only");
            Assert.That(Deeds.Weight("pk_test_full_good", "town"), Is.EqualTo(2));
            Assert.That(Deeds.Remember(g, "pk_test_full_good"), Is.Null, "once");
        }

        [Test]
        public void NearMisses_ListOnlyPackWorldEndings_ThisRunCouldReach()
        {
            var o = JObject.Parse(ScenarioPackParserTests.FixtureText);
            o["endings"][0]["paths"] = new JArray("volunteer");
            o["endings"][1]["need"] = new JArray(new JObject { ["axis"] = "town", ["min"] = 20 });
            ScenarioPacks.Register(new[] { ScenarioPackParser.Parse(o.ToString()) });
            Assert.That(Endings.NearMisses(Run("stay", "pk_test_full_good"), "stay").Select(m => m.Id), Has.None.EqualTo("pk_test_full_end"), "not this town run's path");
            Assert.That(Endings.NearMisses(Run("volunteer", "pk_test_full_good"), "volunteer").Select(m => m.Id), Does.Contain("pk_test_full_end"));
            Assert.That(Endings.NearMisses(Run("bus", "pk_test_full_good"), "bus").Select(m => m.Id), Does.Contain("pk_test_full_end"), "a leave run: 연무동에 남았다면");
            Assert.That(Endings.NearMisses(Run("bus", "pk_test_full_ready"), "bus").Select(m => m.Id), Has.None.EqualTo("pk_test_full_leave"), "a leave ending is never a near miss");
        }
    }
}
