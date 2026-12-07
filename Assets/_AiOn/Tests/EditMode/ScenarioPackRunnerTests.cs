// Scenario packs (Story/Packs/PackRunner): the fixture played on FakeStoryHost with scripted answers, all good and all
// wrong: the pack_minigame / pack_choice events, grades, deeds and pk.<packId>.* know keys; and the Prep planner rows.
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Game.Packs;
using AiOn.Story;
using AiOn.Story.Packs;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class ScenarioPackRunnerTests
    {
        ScenarioPack _pack;

        [SetUp]
        public void Register()
        {
            _pack = ScenarioPackParserTests.Fixture;
            ScenarioPacks.Register(new[] { _pack });
            PackRunner.OnError = null; // a pack that throws fails the test
        }

        [TearDown]
        public void Restore() { ScenarioPacks.Reset(); PackRunner.OnError = null; }

        // talk answers in the order the fixture asks them
        static readonly string[] AllGood = { "join", "fact", "rumor", "ext", "pin", "aim", "squeeze", "bike", "boxes", "show", "check", "clear", "gauge", "tidy" };
        // sequence: the last step is the only one left, so it is right whatever was picked before; timed: 6 + 3 leaves 1 minute
        static readonly string[] AllWrong = { "skip", "rumor", "fact", "water", "aim", "squeeze", "squeeze", "plant", "sign", "later", "forward", "phone", "tidy" };

        static (FakeStoryHost host, StoryContext ctx) Play(string[] answers)
        {
            var host = new FakeStoryHost();
            // talks are strict (too few scripted answers fail instead of falling back to the first choice); cards keep the
            // default primary action, as the pack's cards only ever offer one
            host.TalkPolicy = o => throw new FakeHostException($"unscripted talk: {o.Speaker} / {o.Lines.FirstOrDefault()}");
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            ctx.G.Chapter = "prep"; ctx.G.Day = -1; ctx.G.Minute = 9 * 60;
            host.Answer(answers);
            host.Run(() => PackRunner.Run(ctx, ScenarioPacks.Get("pk_test_full")));
            Assert.That(host.PendingTalkAnswers, Is.EqualTo(0), "every scripted answer was asked for:\n  " + host.LogText());
            return (host, ctx);
        }

        static List<JObject> Events(GameState g, string type) => g.Events.Where(e => e.Type == type).Select(e => e.Details).ToList();

        static JToken Know(GameState g, string key) => g.Know.TryGetValue(ScenarioPacks.KnowKey("pk_test_full", key), out var v) ? v : null;

        [Test]
        public void AllGood_GradesEveryMinigameGood_AwardsBothDeeds_AndSetsPrefixedKnowKeys()
        {
            var g0 = TestSupport.Rules.CreateGame(7);
            var (host, ctx) = Play(AllGood);
            var g = ctx.G;
            var mg = Events(g, PackRunner.MinigameEvent);
            Assert.That(mg.Select(e => (string)e["template"]), Is.EqualTo(PackBeat.Templates));
            Assert.That(mg.Select(e => (string)e["id"]), Is.EqualTo(new[] { "sort", "quiz", "order", "spot", "judge", "rush" }));
            Assert.That(mg.All(e => (string)e["pack"] == "pk_test_full"), Is.True);
            Assert.That(mg.Select(e => (int)e["score"]), Is.EqualTo(new[] { 2, 1, 3, 2, 2, 2 }));
            Assert.That(mg.Select(e => (int)e["total"]), Is.EqualTo(new[] { 2, 1, 3, 2, 2, 2 }));
            Assert.That(mg.Select(e => (string)e["grade"]), Is.All.EqualTo("good"));
            var ch = Events(g, PackRunner.ChoiceEvent).Single();
            TestSupport.AssertJson(ch, "{pack:'pk_test_full',beat:'meet',choice:'join',kind:'good'}");

            var deeds = Deeds.Of(g).Select(d => d.Id).ToList();
            Assert.That(deeds, Does.Contain("pk_test_full_good").And.Contain("pk_test_full_ready"));
            Assert.That(Deeds.Axes(g)["town"], Is.EqualTo(2));
            Assert.That(Deeds.Axes(g)["logistics"], Is.EqualTo(1));
            Assert.That((bool)Know(g, "met"), Is.True);
            Assert.That((bool)Know(g, "sorted"), Is.True);
            Assert.That((int)Know(g, "order"), Is.EqualTo(3));
            Assert.That((bool)Know(g, "calm"), Is.True);
            Assert.That(Know(g, "spot_missed"), Is.Null);
            Assert.That((bool)Know(g, "played"), Is.True);
            Assert.That(g.Know.Keys.Where(k => k.StartsWith("pk.", StringComparison.Ordinal)).All(k => k.StartsWith("pk.pk_test_full.", StringComparison.Ordinal)), Is.True);
            Assert.That(g.Stats.Tension, Is.EqualTo(Math.Max(0, g0.Stats.Tension - 5)), "the quiz's good outcome");
            Assert.That(g.Minute, Is.EqualTo(9 * 60), "the pack never moves the clock (the planner slot does)");

            // what the player saw: the card, the summary cards, a toast per outcome, no miss explanations
            var titles = host.Cards.Select(c => c.Title).ToList();
            Assert.That(titles, Does.Contain("소방 점검의 날").And.Contain("들은 말 나누기 — 2/2").And.Contain("점검 전 십 분 — 2/2"));
            Assert.That(host.Cards.Where(c => c.Title.Contains(" — ")).All(c => c.Body.Single() == "잘했습니다"), Is.True);
            Assert.That(host.Toasts, Does.Contain("들은 말을 차분히 나눴다.").And.Contain("먼저 할 일부터 끝냈다."));
            Assert.That(host.Toasts.Any(t => t.Contains("박 소장은 이 일을 기억할 것이다.")), Is.True, "the deed's cue");
            Assert.That(host.Toasts.Any(t => t.StartsWith("불이 나면 — ", StringComparison.Ordinal)), Is.True, "the facts beat");
            Assert.That(host.Talks.Where(t => t.Tone == "miss"), Is.Empty);
        }

        [Test]
        public void AllWrong_GradesRethink_AwardsNoDeed_AndExplainsEachMiss()
        {
            var (host, ctx) = Play(AllWrong);
            var g = ctx.G;
            var mg = Events(g, PackRunner.MinigameEvent);
            Assert.That(mg.Select(e => (int)e["score"]), Is.EqualTo(new[] { 0, 0, 1, 0, 0, 0 }));
            Assert.That(mg.Select(e => (string)e["grade"]), Is.All.EqualTo("rethink"));
            TestSupport.AssertJson(Events(g, PackRunner.ChoiceEvent).Single(), "{pack:'pk_test_full',beat:'meet',choice:'skip',kind:'rethink'}");
            Assert.That(Deeds.Of(g).Where(d => d.Id.StartsWith("pk_", StringComparison.Ordinal)), Is.Empty);
            Assert.That(Know(g, "met"), Is.Null);
            Assert.That((bool)Know(g, "spot_missed"), Is.True);
            Assert.That(host.Toasts, Does.Contain("출처를 먼저 확인해 보자."));
            var miss = host.Talks.Where(t => t.Tone == "miss").ToList();
            // feedback of skip; 2 classify; 1 quiz; 2 sequence; 2 spot; 2 judgement feedbacks; the phone's feedback
            Assert.That(miss, Has.Count.EqualTo(11), string.Join(" | ", miss.Select(t => t.Speaker)));
            Assert.That(miss.Any(t => t.Speaker == "먼저 할 일: 안전핀 뽑기"), Is.True);
            Assert.That(miss.Any(t => t.Speaker == "정답: 소화기로 끈다"), Is.True);
            Assert.That(host.Cards.Where(c => c.Title.Contains(" — ")).All(c => c.Body.Single() == "다시 생각해 볼 부분이 있습니다"), Is.True);
        }

        [Test]
        public void Grades_FollowTheContract()
        {
            Assert.That(PackRunner.Grade(2, 2, 2), Is.EqualTo("good"));
            Assert.That(PackRunner.Grade(1, 2, 2), Is.EqualTo("ok"));
            Assert.That(PackRunner.Grade(1, 3, 3), Is.EqualTo("rethink"));
            Assert.That(PackRunner.Grade(3, 6, 5), Is.EqualTo("ok"));
        }

        [Test]
        public void Sequence_ShowsTheRemainingStepsSortedByLabel_NotInAnswerOrder()
        {
            var (host, _) = Play(AllGood);
            var seq = host.Talks.Where(t => t.Speaker == "소화기 쓰는 순서" && t.Choices != null).ToList();
            Assert.That(seq.Select(t => t.Choices.Count), Is.EqualTo(new[] { 3, 2, 1 }));
            Assert.That(seq[0].Choices.Select(c => c.Id), Is.EqualTo(new[] { "squeeze", "pin", "aim" }), "손 < 안 < 호");
            Assert.That(seq[0].Progress, Is.EqualTo("1/3"));
            var spot = host.Talks.Where(t => t.Speaker == "복도 살피기" && t.Choices != null).ToList();
            Assert.That(spot[1].Choices.Single(c => c.Id == "bike").Taken, Is.True, "a picked hotspot stays picked");
            var timed = host.Talks.Where(t => t.Speaker == "점검 전 십 분" && t.Choices != null).ToList();
            Assert.That(timed.Select(t => t.Choices.Count(c => !c.Disabled)), Is.EqualTo(new[] { 4, 3, 1 }), "only what still fits the budget");
        }

        [Test]
        public void ThePlanner_ShowsThePackAfterTheBuiltInRows_AndMarksItDoneLikeThem()
        {
            var g = TestSupport.Rules.CreateGame(7);
            var rows = Prep.PlannerActions(g, 1);
            Assert.That(rows.Select(r => (string)r["id"]), Is.EqualTo(Prep.Actions.Select(a => a.Id).Append("pk_test_full")));
            var row = (JObject)rows.Last();
            TestSupport.AssertJson(row, "{id:'pk_test_full',label:'소방 점검 함께하기',cost:1,icon:'🧯',desc:'관리사무소 박 소장과 함께 단지의 소화기와 소화전을 살펴본다.',done:false,disabled:false,reason:''}");
            GameRules.SpendSlot(g, "pk_test_full", 1);
            row = (JObject)Prep.PlannerActions(g, 2).Last();
            Assert.That((bool)row["done"] && (bool)row["disabled"], Is.True);
            Assert.That((string)row["reason"], Is.EqualTo("이미 했습니다."));
            ScenarioPacks.Reset();
            Assert.That(Prep.PlannerActions(TestSupport.Rules.CreateGame(7), 1).Select(r => (string)r["id"]), Is.EqualTo(Prep.Actions.Select(a => a.Id)), "no pack, no row");
            Assert.That(Prep.AllActions(), Is.SameAs(Prep.Actions));
        }

        // ------------------------------------------------------------------ the Prep hooks, played through Prep.Run

        /// <summary>A prep week from D-2 18:30 without 「22분」: the planner answers in order, then sleep.</summary>
        static (FakeStoryHost host, StoryContext ctx) PrepWeek(Action<GameState> before, params string[] planner)
        {
            var host = new FakeStoryHost();
            var g = TestSupport.Rules.CreateGame(7);
            g.Day = -2; g.Minute = 18 * 60 + 30;
            g.SetKnow("toured", true);
            before?.Invoke(g);
            var ctx = host.CreateContext(TestSupport.Rules, g);
            foreach (var p in planner) host.AnswerOpen("planner", p);
            for (int i = 0; i < planner.Length - 1; i++) host.QueuePress("apartment:homePlanner");
            host.QueuePress("apartment:homeBed");
            host.AnswerSpeaker("침대", "sleep");
            var twentyTwo = Prep.TwentyTwoPart;
            Prep.TwentyTwoPart = null;
            try { host.Run(() => Prep.Run(ctx)); }
            finally { Prep.TwentyTwoPart = twentyTwo; }
            return (host, ctx);
        }

        static int FirstIndex(GameState g, string type) => g.Events.FindIndex(e => e.Type == type);
        static int LastIndex(GameState g, string type) => g.Events.FindLastIndex(e => e.Type == type);

        [Test]
        public void PickingThePackRow_PlaysThePack_AndSpendsItsSlot()
        {
            var (host, ctx) = PrepWeek(null, "pk_test_full", "rest", "rest", "rest", "rest", "rest");
            var g = ctx.G;
            TestSupport.AssertJson(g.Events.First(e => e.Type == "prep_action").Details, "{id:'pk_test_full',slot:0}");
            Assert.That(Events(g, PackRunner.MinigameEvent).Select(e => (string)e["id"]), Is.EqualTo(new[] { "sort", "quiz", "order", "spot", "judge", "rush" }));
            Assert.That(FirstIndex(g, PackRunner.MinigameEvent), Is.LessThan(g.Events.FindIndex(e => e.Type == "prep_action" && (int)e.Details["slot"] == 1)), "inside slot 0");
            Assert.That((bool)Know(g, "played"), Is.True);
            Assert.That(g.Slots.Done, Does.Contain("pk_test_full"));
            Assert.That(g.Slots.Done.Count, Is.EqualTo(6));
            var plans = host.Opens.Where(o => o.screen == "planner").Select(o => o.options).ToList();
            var row = (JObject)((JArray)plans[1]["actions"]).First(a => (string)a["id"] == "pk_test_full");
            Assert.That((bool)row["done"] && (bool)row["disabled"], Is.True, "done like a built-in row");
            Assert.That((g.Day, g.Minute), Is.EqualTo((0, 19 * 60 + 30)));
        }

        [Test]
        public void AnEveningInterlude_PlaysOnceAtTheStartOfTheEvening()
        {
            var o = JObject.Parse(ScenarioPackParserTests.FixtureText);
            o["hook"] = new JObject { ["kind"] = "eve_interlude" };
            ScenarioPacks.Register(new[] { ScenarioPackParser.Parse(o.ToString()) });
            var rests = Enumerable.Repeat("rest", 6).ToArray();

            var (host, ctx) = PrepWeek(null, rests);
            var g = ctx.G;
            Assert.That(Events(g, PackRunner.MinigameEvent), Has.Count.EqualTo(6));
            Assert.That(FirstIndex(g, PackRunner.MinigameEvent), Is.GreaterThan(LastIndex(g, "prep_action")), "after the last planner slot");
            var cards = host.Cards.Select(c => c.Title).ToList();
            Assert.That(cards.IndexOf("소방 점검의 날"), Is.GreaterThanOrEqualTo(0).And.LessThan(cards.IndexOf("저녁 뉴스 (가상)")), "before the evening news");
            Assert.That((bool)Know(g, "played"), Is.True);

            // a run that already played it (pk.<id>.played) does not play it again
            var (host2, ctx2) = PrepWeek(g2 => g2.SetKnow(ScenarioPacks.KnowKey("pk_test_full", "played"), true), rests);
            Assert.That(Events(ctx2.G, PackRunner.MinigameEvent), Is.Empty);
            Assert.That(host2.Cards.Select(c => c.Title), Has.None.EqualTo("소방 점검의 날"));
            Assert.That(host2.Cards.Select(c => c.Title), Does.Contain("저녁 뉴스 (가상)"));
        }

        [Test]
        public void AnEveningInterlude_IsNotAPlannerRow()
        {
            var o = JObject.Parse(ScenarioPackParserTests.FixtureText);
            o["hook"] = new JObject { ["kind"] = "eve_interlude" };
            ScenarioPacks.Register(new[] { ScenarioPackParser.Parse(o.ToString()) });
            Assert.That(ScenarioPacks.EveInterludes.Select(p => p.Id), Is.EqualTo(new[] { "pk_test_full" }));
            Assert.That(Prep.AllActions(), Is.SameAs(Prep.Actions));
        }

        [Test]
        public void APackThatThrows_IsReported_WhenTheGameAsksForIt()
        {
            var o = JObject.Parse(ScenarioPackParserTests.FixtureText);
            o["beats"][1]["choices"][0]["stat"] = new JObject { ["luck"] = 5 }; // invalid (the validator rejects it): Adjust throws on an unknown stat
            var bad = ScenarioPackParser.Parse(o.ToString());
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.Answer("join");
            string reported = null;
            PackRunner.OnError = (id, e) => reported = id;
            host.Run(() => PackRunner.Run(ctx, bad));
            Assert.That(reported, Is.EqualTo("pk_test_full"));
            PackRunner.OnError = null;
            var h2 = new FakeStoryHost();
            var c2 = h2.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            h2.Answer("join");
            Assert.Catch(() => h2.Run(() => PackRunner.Run(c2, bad)), "without a handler (tests) it throws");
        }
    }
}
