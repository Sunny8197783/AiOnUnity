// 손으로 익히기, the story's side (Story/HandsOn.cs) and its place in the extinguisher scene (Story/ExtinguisherScene.cs).
// Without a Stage (the FakeStoryHost) nothing is shown and nothing is touched, which is what keeps every recorded story
// as it was; with one, the bench is shown the first time a save meets the object, with the controls off, and leaves
// its know flag and its event behind.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Story;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class HandsOnStoryTests
    {
        Func<StoryContext, string, JObject, Task<JObject>> _stage;
        bool _enabled;
        Func<StoryContext, HeldExtinguisherLogic, ExtinguisherScene.Place, IDisposable> _view;
        Func<StoryContext, bool> _available;

        [SetUp]
        public void Keep()
        {
            _stage = HandsOn.Stage; _enabled = HandsOn.Enabled; _view = ExtinguisherScene.View; _available = ExtinguisherScene.Available;
            HandsOn.Stage = null; HandsOn.Enabled = true;
        }

        [TearDown]
        public void PutBack()
        {
            HandsOn.Stage = _stage; HandsOn.Enabled = _enabled; ExtinguisherScene.View = _view; ExtinguisherScene.Available = _available;
        }

        static (FakeStoryHost host, StoryContext ctx) Rig()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.G.Chapter = "endure";
            return (host, ctx);
        }

        static JObject Result(string id, string mode, bool done = true, bool skipped = false) => new JObject
        {
            ["id"] = id, ["mode"] = mode, ["done"] = done, ["skipped"] = skipped, ["seconds"] = 12.5,
            ["mistakes"] = new JArray("pin_lever"), ["steps"] = new JArray(),
        };

        sealed class Shown
        {
            public readonly List<(string id, JObject options, bool controls)> Calls = new();
            public Func<string, JObject, JObject> Answer = (id, o) => Result(id, (string)o["mode"]);

            public void Install(FakeStoryHost host) =>
                HandsOn.Stage = (ctx, id, o) => { Calls.Add((id, o, host.ControlsEnabled)); return Task.FromResult(Answer(id, o)); };
        }

        static IEnumerable<GameEvent> Events(FakeStoryHost host) => host.G.Events.Where(e => e.Type == HandsOn.Event);

        // ------------------------------------------------------------------ HandsOn.Run

        [Test]
        public void WithoutAStage_NothingIsShown_AndNothingIsTouched()
        {
            var (host, ctx) = Rig();
            int calls = host.Log.Count, events = host.G.Events.Count;
            var task = HandsOn.Run(ctx, "extinguisher", new JObject { ["mode"] = HandsOn.Recall });
            Assert.That(task.IsCompleted, Is.True, "at once: the story's order of calls does not change");
            Assert.That(task.Result, Is.Null);
            Assert.That(host.Log.Count, Is.EqualTo(calls), "no host call");
            Assert.That(host.G.Events.Count, Is.EqualTo(events));
            Assert.That(HandsOn.Met(host.G, "extinguisher"), Is.False);
            Assert.That(host.G.Know.ContainsKey(HandsOn.KnowKey("extinguisher")), Is.False);
        }

        [Test]
        public void TheFirstMeeting_ShowsTheBench_WithTheControlsOff_AndRemembersIt()
        {
            var (host, ctx) = Rig();
            ctx.Settings.Profile = "lowvision"; ctx.Settings.ReduceMotion = true;
            var shown = new Shown();
            shown.Install(host);
            Assert.That(host.ControlsEnabled, Is.True);
            var extra = new JObject { ["mode"] = HandsOn.Learn, ["low"] = true };
            var r = host.Run(() => HandsOn.Run(ctx, "extinguisher", extra));

            var (id, o, controls) = shown.Calls.Single();
            Assert.That(id, Is.EqualTo("extinguisher"));
            Assert.That((string)o["mode"], Is.EqualTo("learn"));
            Assert.That((string)o["profile"], Is.EqualTo("lowvision"), "the bench gets the player's accessibility settings");
            Assert.That((bool)o["reduceMotion"], Is.True);
            Assert.That((bool)o["low"], Is.True, "and the caller's own extras");
            Assert.That(extra.ContainsKey("profile"), Is.False, "the caller's object is not written to");
            Assert.That(controls, Is.False, "the controls are off while it is open");
            Assert.That(host.ControlsEnabled, Is.True, "and back as they were");

            Assert.That((bool)r["done"], Is.True);
            Assert.That(HandsOn.Met(host.G, "extinguisher"), Is.True);
            Assert.That((string)host.G.Know[HandsOn.KnowKey("extinguisher")], Is.EqualTo(HandsOn.Done));
            var ev = Events(host).Single();
            Assert.That((string)ev.Details["object"], Is.EqualTo("extinguisher"));
            Assert.That((string)ev.Details["mode"], Is.EqualTo("learn"));
            Assert.That((double)ev.Details["seconds"], Is.EqualTo(12.5));
            Assert.That(ev.Details["mistakes"].Select(m => (string)m), Is.EqualTo(new[] { "pin_lever" }));
            Assert.That((bool)ev.Details["skipped"], Is.False);
            Assert.That((bool)ev.Details["done"], Is.True);

            // met: not again, unless forced
            Assert.That(host.Run(() => HandsOn.Run(ctx, "extinguisher", extra)), Is.Null);
            Assert.That(shown.Calls.Count, Is.EqualTo(1));
            Assert.That(host.Run(() => HandsOn.Run(ctx, "extinguisher", extra, force: true)), Is.Not.Null);
            Assert.That(shown.Calls.Count, Is.EqualTo(2));
            Assert.That(Events(host).Count(), Is.EqualTo(2));
            // another object is its own first meeting
            Assert.That(host.Run(() => HandsOn.Run(ctx, "radio")), Is.Not.Null);
            Assert.That((string)shown.Calls.Last().options["mode"], Is.EqualTo(HandsOn.Learn), "learn when the caller names no mode");
        }

        [Test]
        public void TheControls_ComeBackAsTheyWere_AlsoWhenTheyWereOff()
        {
            var (host, ctx) = Rig();
            new Shown().Install(host);
            host.SetControls(false); // inside a roam handler the story already holds them
            host.Run(() => HandsOn.Run(ctx, "extinguisher"));
            Assert.That(host.ControlsEnabled, Is.False);
        }

        [Test]
        public void ASkippedBench_IsRememberedAsSkipped()
        {
            var (host, ctx) = Rig();
            var shown = new Shown { Answer = (id, o) => Result(id, (string)o["mode"], done: false, skipped: true) };
            shown.Install(host);
            var r = host.Run(() => HandsOn.Run(ctx, "extinguisher", new JObject { ["mode"] = HandsOn.Recall }));
            Assert.That((bool)r["skipped"], Is.True);
            Assert.That((string)host.G.Know[HandsOn.KnowKey("extinguisher")], Is.EqualTo(HandsOn.Skipped));
            var ev = Events(host).Single();
            Assert.That((bool)ev.Details["skipped"], Is.True);
            Assert.That((bool)ev.Details["done"], Is.False);
            Assert.That((string)ev.Details["mode"], Is.EqualTo("recall"));
            Assert.That(host.Run(() => HandsOn.Run(ctx, "extinguisher")), Is.Null, "the player chose to leave it: not pushed again");
        }

        [Test]
        public void NoSuchBench_ABrokenOne_OrAThrow_LeavesNoTrace()
        {
            var (host, ctx) = Rig();
            var shown = new Shown { Answer = (id, o) => null };
            shown.Install(host);
            Assert.That(host.Run(() => HandsOn.Run(ctx, "nothing")), Is.Null);
            Assert.That(HandsOn.Met(host.G, "nothing"), Is.False);

            shown.Answer = (id, o) => new JObject { ["id"] = id, ["done"] = false, ["skipped"] = true, ["error"] = true };
            var r = host.Run(() => HandsOn.Run(ctx, "extinguisher"));
            Assert.That((bool)r["error"], Is.True);
            Assert.That(HandsOn.Met(host.G, "extinguisher"), Is.False, "a bench that could not be built was not met");

            HandsOn.Stage = (c, id, o) => throw new InvalidOperationException("boom");
            host.SetControls(false);
            Assert.That(host.Run(() => HandsOn.Run(ctx, "extinguisher")), Is.Null, "the story goes on without it");
            Assert.That(host.ControlsEnabled, Is.False);
            Assert.That(Events(host), Is.Empty);
        }

        [Test]
        public void SwitchedOff_NothingIsShown()
        {
            var (host, ctx) = Rig();
            var shown = new Shown();
            shown.Install(host);
            HandsOn.Enabled = false;
            Assert.That(HandsOn.Run(ctx, "extinguisher").Result, Is.Null);
            Assert.That(shown.Calls, Is.Empty);
            Assert.That(HandsOn.Run(null, "extinguisher").Result, Is.Null);
            HandsOn.Enabled = true;
            Assert.That(HandsOn.Run(ctx, "").Result, Is.Null);
            Assert.That(shown.Calls, Is.Empty);
        }

        [Test]
        public void Before_IsTheSameMeeting_ForAScreenWithoutAStoryContext()
        {
            var (host, ctx) = Rig();
            var g = host.G;
            var settings = new StorySettings { Profile = "mobility" };
            var opened = new List<JObject>();
            Func<string, JObject, Task<JObject>> open = (id, o) => { opened.Add(o); return Task.FromResult(Result(id, (string)o["mode"])); };
            var r = host.Run(() => HandsOn.Before(g, settings, "extinguisher", new JObject { ["mode"] = HandsOn.Recall }, open));
            Assert.That((string)r["mode"], Is.EqualTo("recall"));
            Assert.That((string)opened.Single()["profile"], Is.EqualTo("mobility"));
            Assert.That(HandsOn.Met(g, "extinguisher"), Is.True);
            Assert.That(Events(host).Count(), Is.EqualTo(1));
            Assert.That(host.Run(() => HandsOn.Before(g, settings, "extinguisher", null, open)), Is.Null, "met");
            Assert.That(host.Run(() => HandsOn.Before(g, settings, "extinguisher", null, null, force: true)), Is.Null, "no way to open it");
            Assert.That(host.Run(() => HandsOn.Before(null, settings, "extinguisher", null, open, force: true)), Is.Null);
            Assert.That(opened.Count, Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ the extinguisher scene

        [Test]
        public void TheExtinguisher_LearnsInPractice_RecallsAtAFire_AndCarriesTheLowGauge()
        {
            Assert.That(ExtinguisherScene.BenchId, Is.EqualTo(AiOn.Game.HandsOn.ExtinguisherBenchLogic.BenchId));
            var practice = ExtinguisherScene.BenchExtra(practice: true, low: false);
            Assert.That((string)practice["mode"], Is.EqualTo(HandsOn.Learn));
            Assert.That(practice.ContainsKey("low"), Is.False);
            var fire = ExtinguisherScene.BenchExtra(practice: false, low: true);
            Assert.That((string)fire["mode"], Is.EqualTo(HandsOn.Recall));
            Assert.That((bool)fire["low"], Is.True);
            Assert.That(HandsOn.Learn, Is.EqualTo(AiOn.Game.HandsOn.BenchLogic.Learn));
            Assert.That(HandsOn.Recall, Is.EqualTo(AiOn.Game.HandsOn.BenchLogic.Recall));
            Assert.That(HandsOn.Free, Is.EqualTo(AiOn.Game.HandsOn.BenchLogic.FreeMode));
        }

        [Test]
        public void NoBenchInFrontOfALargeFire_AndTheGaugeJustReadIsNotAskedAgain()
        {
            Assert.That(ExtinguisherScene.BenchFor(practice: true, fire: "small"), Is.True);
            Assert.That(ExtinguisherScene.BenchFor(practice: true, fire: "large"), Is.True, "the practice is never at a real fire");
            Assert.That(ExtinguisherScene.BenchFor(practice: false, fire: "small"), Is.True);
            Assert.That(ExtinguisherScene.BenchFor(practice: false, fire: "large"), Is.False, "a fire to walk away from (ho_ext_small)");
            Assert.That(ExtinguisherScene.BenchFor(practice: false, fire: null), Is.True);

            var seen = ExtinguisherScene.BenchExtra(practice: true, low: false, gaugeChecked: true);
            Assert.That((bool)seen["gaugeChecked"], Is.True);
            Assert.That((double)seen["needle"], Is.EqualTo(AiOn.Game.ExtinguisherCheck.CorridorNeedle));
            var fire = ExtinguisherScene.BenchExtra(practice: false, low: false, gaugeChecked: true);
            Assert.That(fire.ContainsKey("gaugeChecked"), Is.False, "only the practice follows the 1장 check");
            Assert.That(ExtinguisherScene.GaugeSeen(null, practice: false), Is.False);
        }

        [Test]
        public void TheScreenPlayers_StillMeetTheBench()
        {
            Assert.That(ExtinguisherScene.Bench2D(null), Is.False);
            foreach (var p in new[] { "lowvision", "mobility" }) Assert.That(ExtinguisherScene.Bench2D(new StorySettings { Profile = p }), Is.True, p);
            foreach (var p in new[] { "", "none", "deaf", "wheelchair", "guardian" }) Assert.That(ExtinguisherScene.Bench2D(new StorySettings { Profile = p }), Is.False, p + ": the first-person view shows it");
            Assert.That(ExtinguisherScene.Bench2D(new StorySettings { ReduceMotion = true }), Is.True, "reduce motion: the bench cuts, it does not swing");
        }

        sealed class Disposer : IDisposable
        {
            readonly Action _a;
            public Disposer(Action a) { _a = a; }
            public void Dispose() => _a();
        }

        static AimSample At(double lateral = 0, bool squeeze = false) =>
            new AimSample { Seen = true, Distance = 2.5, OnBase = true, Lateral = lateral, ExitBehind = true, Squeeze = squeeze };

        /// <summary>
        /// A stand-in for the first-person view (as HeldExtinguisherTests): pulls the pin, aims, then sweeps the base; or
        /// (retreat) steps back at once, which ends the try whatever the extinguisher is like.
        /// </summary>
        static void StandIn(FakeStoryHost host, List<string> order, bool retreat = false)
        {
            ExtinguisherScene.Available = _ => true;
            ExtinguisherScene.View = (ctx, logic, place) =>
            {
                order.Add("view");
                double t = 0;
                logic.PullPin(1);
                Action<double> f = dt =>
                {
                    t += dt;
                    if (retreat) logic.Retreat();
                    else logic.Input = t < 0.5 ? At() : At(0.4 * Math.Sin(t * 6), true);
                };
                host.Frame += f;
                return new Disposer(() => host.Frame -= f);
            };
        }

        [Test]
        public void Run3D_PutsTheBenchBeforeTheViewIsBuilt_AndTheTryGoesOnAsEver()
        {
            var (host, ctx) = Rig();
            var order = new List<string>();
            StandIn(host, order);
            var shown = new Shown();
            bool? handsFull = null;
            HandsOn.Stage = (c, id, o) =>
            {
                order.Add("bench");
                handsFull = c.HandsFull;
                shown.Calls.Add((id, o, host.ControlsEnabled));
                return Task.FromResult(Result(id, (string)o["mode"]));
            };
            host.SetControls(false);
            var setup = ExtinguisherScene.Setup(ctx, "guided", "small", ExtinguisherScene.Corridor);
            var res = host.Run(() => ExtinguisherScene.Run3D(ctx, setup, ExtinguisherScene.Corridor));

            Assert.That(order, Is.EqualTo(new[] { "bench", "view" }));
            Assert.That(handsFull, Is.False, "nothing is in the hands yet");
            var (benchId, o2, controls) = shown.Calls.Single();
            Assert.That(benchId, Is.EqualTo(ExtinguisherScene.BenchId));
            Assert.That((string)o2["mode"], Is.EqualTo(HandsOn.Recall), "a real fire: the short one");
            Assert.That(o2.ContainsKey("low"), Is.False);
            Assert.That(controls, Is.False);
            Assert.That((string)res["result"], Is.Not.Null, "the first-person try still runs to its end");
            Assert.That(((JArray)res["sequence"]).Select(s => (string)s), Does.Contain("pin"), "the pin is pulled in the first-person view, as before");
            Assert.That(host.ControlsEnabled, Is.False, "controls as they were");
            Assert.That(host.G.Events.Count(e => e.Type == ExtinguisherScene.UseEvent), Is.EqualTo(1));
            Assert.That(Events(host).Count(), Is.EqualTo(1));

            // the second time this save takes an extinguisher down: straight to the view
            order.Clear();
            host.Run(() => ExtinguisherScene.Run3D(ctx, ExtinguisherScene.Setup(ctx, "guided", "small", ExtinguisherScene.Corridor), ExtinguisherScene.Corridor));
            Assert.That(order, Is.EqualTo(new[] { "view" }));
        }

        [Test]
        public void Run3D_InPractice_IsTheUnhurriedFirstMeeting()
        {
            var (host, ctx) = Rig();
            var order = new List<string>();
            StandIn(host, order);
            var shown = new Shown();
            shown.Install(host);
            host.Run(() => ExtinguisherScene.Run3D(ctx, ExtinguisherScene.Setup(ctx, "guided", "small", ExtinguisherScene.Practice, practice: true), ExtinguisherScene.Practice));
            Assert.That((string)shown.Calls.Single().options["mode"], Is.EqualTo(HandsOn.Learn));
            Assert.That(shown.Calls.Single().options.ContainsKey("low"), Is.False);
            Assert.That(order, Is.EqualTo(new[] { "view" }), "the fake stage does not record itself: only the view was built, after it");
        }

        [Test]
        public void Run3D_TellsTheBenchAboutTheLowGauge()
        {
            var (host, ctx) = Rig();
            StandIn(host, new List<string>(), retreat: true);
            var shown = new Shown();
            shown.Install(host);
            var res = host.Run(() => ExtinguisherScene.Run3D(ctx, ExtinguisherScene.Setup(ctx, "guided", "small", ExtinguisherScene.Corridor, low: true), ExtinguisherScene.Corridor));
            Assert.That((bool)shown.Calls.Single().options["low"], Is.True);
            Assert.That((string)shown.Calls.Single().options["mode"], Is.EqualTo(HandsOn.Recall));
            Assert.That((string)res["end"], Is.EqualTo("retreat"));
        }

        [Test]
        public void Run3D_WithoutAStage_MakesNoExtraHostCall()
        {
            var (host, ctx) = Rig();
            var order = new List<string>();
            StandIn(host, order);
            host.Run(() => ExtinguisherScene.Run3D(ctx, ExtinguisherScene.Setup(ctx, "guided", "small", ExtinguisherScene.Corridor), ExtinguisherScene.Corridor));
            Assert.That(host.Opens.Select(o => o.screen), Has.No.Member(HandsOn.Screen));
            Assert.That(Events(host), Is.Empty);
            Assert.That(HandsOn.Met(host.G, ExtinguisherScene.BenchId), Is.False);
        }
    }
}
