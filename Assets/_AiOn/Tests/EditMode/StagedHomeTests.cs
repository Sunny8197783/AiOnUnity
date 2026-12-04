// The staged home scenes: 1장 「22분」 (Story/TwentyTwoScene.cs), 2장's blackout menu and the shelter's two texts
// (Story/DDay.cs), staged with the staging toolkit (Story/Staging).
//   1. With a host that draws stages (the recording IStageFx of StagingRig) each scene records exactly the host calls,
//      events and state it records without one, under every profile that changes the staging (full, reduce motion, low
//      vision): the goldens of these chapters cannot tell the staging is there.
//   2. The stage is really asked for the scenes' shots, and every shot a scene uses is in the catalogue.
//   3. The pure rules: the decision shot tightens and the morning light grows with the minutes; every pick has its shot.
//   4. Every shot stands where a person would: eye 1.4 to 1.62 m above the floor it stands over, 0.4 m clear of walls and
//      furniture, the subject 1.5 to 4 m away and in clear view (the level layout's own boxes).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiOn.Game;
using AiOn.Story;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class StagedHomeTests : StagingRig
    {
        // ------------------------------------------------------------------ what a run records

        /// <summary>A recorded call with what it carried (talk lines and choices, card text and buttons, json options).</summary>
        static string Sig(HostCall c)
        {
            string data = c.Data switch
            {
                null => "",
                string s => s,
                JToken j => j.ToString(Newtonsoft.Json.Formatting.None),
                TalkOptions t => $"{t.Speaker}/{t.Role}/{string.Join("¦", t.Lines)}/{string.Join(",", (t.Choices ?? new List<TalkChoice>()).Select(x => x.Id + (x.Disabled ? "!" : "")))}",
                CardOptions k => $"{k.Kind}/{k.Title}/{k.Meta}/{string.Join("¦", k.Body)}/{string.Join(",", (k.Actions ?? new List<CardAction>()).Select(x => x.Id))}",
                _ => c.Data.GetType().Name,
            };
            return $"{c.Kind}|{c.Text}|{data}";
        }

        static List<string> Log(FakeStoryHost h) => h.Log.Select(Sig).ToList();
        static string Events(GameState g) => new JArray(g.Events.Select(e => new JArray(e.Type, e.Day, e.Minute, e.Details))).ToString(Newtonsoft.Json.Formatting.None);
        static List<string> Shots(RecFx fx) => fx.Calls.Where(c => c.StartsWith("camera ", StringComparison.Ordinal)).Select(c => c.Split(' ')[1]).ToList();
        /// <summary>The staging problems of the last run (taken before the run's reset clears them).</summary>
        static List<string> _lastProblems = new List<string>();
        static List<string> BadProblems() => _lastProblems.Where(p => p.Contains("not found") || p.Contains(" is for ") || p.Contains("could not")).ToList();

        static void Profile(StoryContext ctx, string mode)
        {
            if (mode == "lowvision") ctx.Settings.Profile = "lowvision";
            if (mode == "reduce") ctx.Settings.ReduceMotion = true;
            if (mode == "deaf") ctx.Settings.Profile = "deaf";
        }

        // ------------------------------------------------------------------ 「22분」

        static (FakeStoryHost host, StoryContext ctx) Morning(string mode, bool bagPacked = false)
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            if (bagPacked) host.G.SetKnow("bagPacked", true); // "ready" then picks the bag up instead of going to the door
            host.G.Chapter = "prep";
            host.G.Day = -2; host.G.Minute = 21 * 60; // as Prep leaves it (TwentyTwoTests.Rig)
            Profile(ctx, mode);
            ctx.Speak = _ => { };
            return (host, ctx);
        }

        static (List<string> log, string events, string know) PlayMorning(string mode, string[] answers, RecFx fx, bool bagPacked = false)
        {
            Stage.Provider = fx == null ? null : (Func<StoryContext, IStageFx>)(_ => fx);
            try
            {
                var (host, ctx) = Morning(mode, bagPacked);
                host.Answer(answers);
                host.Run(() => TwentyTwoScene.Run(ctx));
                return (Log(host), Events(host.G), JObject.FromObject(host.G.Know).ToString(Newtonsoft.Json.Formatting.None));
            }
            finally { _lastProblems = Problems(); Stage.Provider = null; Stage.ResetStatics(); }
        }

        static readonly string[][] Mornings =
        {
            new[] { "official", "ready", "elder", "down", "check" },              // careful: the stairs with 304호 어르신
            new[] { "official", "ready", "elder", "listen", "check" },            // waits with her (AtHall keeps its own camera)
            new[] { "chat", "call", "redial", "sleep", "doubt" },                 // rushed: the phone, then the bed
            new[] { "app", "official", "call", "text", "ready", "down", "doubt" }, // alone down the stairs
        };

        [Test]
        public void TheMorning_RecordsTheSame_WithAStageHost_UnderEveryProfile()
        {
            foreach (var mode in new[] { "full", "reduce", "lowvision", "deaf" })
                foreach (var answers in Mornings)
                {
                    var plain = PlayMorning(mode, answers, null);
                    var fx = new RecFx();
                    var staged = PlayMorning(mode, answers, fx);
                    string what = mode + " " + string.Join(",", answers);
                    var bad = BadProblems();
                    Assert.That(staged.log, Is.EqualTo(plain.log), what + ": the host calls");
                    Assert.That(bad, Is.Empty, what + ": every place and shot resolved");
                    Assert.That(staged.events, Is.EqualTo(plain.events), what + ": the events");
                    Assert.That(staged.know, Is.EqualTo(plain.know), what + ": what 정민 knows");
                    if (mode == "lowvision") Assert.That(Shots(fx), Is.Empty, what + ": low vision gets no camera work");
                    else Assert.That(Shots(fx), Is.Not.Empty, what + ": the stage was asked");
                }
        }

        [Test]
        public void TheMorning_AsksForItsShots_AllCatalogued()
        {
            var fx = new RecFx();
            PlayMorning("full", Mornings[0], fx, bagPacked: true);
            Assert.That(BadProblems(), Is.Empty, "every place and shot resolved");
            var used = Shots(fx);
            Assert.That(used.First(), Is.EqualTo("22.bed"), "the alert arrives over the bed and the lit phone");
            Assert.That(used, Does.Contain("22.window").And.Contain("22.chat"), "the loudspeaker over the window, the chat on the phone");
            Assert.That(used, Does.Contain("22.ask"), "the first decision over the living room");
            Assert.That(used, Does.Contain("22.radio").And.Contain("22.bag").And.Contain("22.door").And.Contain("22.stairs"), "each pick cuts to its thing");
            Assert.That(used.Contains("22.ask.mid") || used.Contains("22.ask.late"), "the decision shot tightens as the minutes go");
            var all = new List<string>(used);
            foreach (var m in Mornings.Skip(1)) { var f = new RecFx(); PlayMorning("full", m, f); all.AddRange(Shots(f)); }
            Assert.That(all, Does.Contain("22.phone"), "the phone picks");
            foreach (var id in all.Distinct())
            {
                Assert.That(StageShots.Find(id), Is.Not.Null, id + " is catalogued");
                Assert.That(TwentyTwoScene.Shots.Select(s => s.Id), Does.Contain(id), id + " is one of the scene's shots");
            }
            Assert.That(fx.Calls.Count(c => c.StartsWith("begin", StringComparison.Ordinal)), Is.EqualTo(fx.Calls.Count(c => c == "end")), "every hold ended");
        }

        [Test]
        public void TheMorning_StagesNoOneThroughTheHost()
        {
            Stage.Provider = null;
            var fx = new RecFx();
            Stage.Provider = _ => fx;
            try
            {
                var (host, ctx) = Morning("full");
                host.Answer(Mornings[0]);
                host.Run(() => TwentyTwoScene.Run(ctx));
                Assert.That(host.Calls("spawnPerson"), Is.Empty, "TwentyTwoTests' rule: stand-ins only through the silent stage");
                Assert.That(fx.Calls.Any(c => c.StartsWith("spawn jeongmin", StringComparison.Ordinal)), "정민 stands in the held shots");
                Assert.That(fx.Calls.Any(c => c.StartsWith("spawn elder", StringComparison.Ordinal)), "304호 어르신 goes down the stairs with him");
            }
            finally { Stage.Provider = null; Stage.ResetStatics(); } // a provider left behind would stage every later FakeStoryHost test
        }

        [Test]
        public void TheDecisionShot_Tightens_AndTheMorningBrightens_WithTheMinutes()
        {
            Assert.That(TwentyTwoScene.AskStage(0), Is.EqualTo(0));
            Assert.That(TwentyTwoScene.AskStage(6), Is.EqualTo(0));
            Assert.That(TwentyTwoScene.AskStage(7), Is.EqualTo(1));
            Assert.That(TwentyTwoScene.AskStage(13), Is.EqualTo(1));
            Assert.That(TwentyTwoScene.AskStage(14), Is.EqualTo(2));
            Assert.That(TwentyTwoScene.AskStage(40), Is.EqualTo(2));
            Assert.That(TwentyTwoScene.AskShot(1).Id, Is.EqualTo("22.ask"));
            Assert.That(TwentyTwoScene.AskShot(10).Id, Is.EqualTo("22.ask.mid"));
            Assert.That(TwentyTwoScene.AskShot(20).Id, Is.EqualTo("22.ask.late"));
            Assert.That(TwentyTwoScene.AskShot(1).Fov, Is.GreaterThan(TwentyTwoScene.AskShot(10).Fov));
            Assert.That(TwentyTwoScene.AskShot(10).Fov, Is.GreaterThan(TwentyTwoScene.AskShot(20).Fov));
            var light = Enumerable.Range(0, TwentyTwoLogic.Span + 1).Select(TwentyTwoScene.Daylight).ToList();
            Assert.That(light, Is.Ordered.Ascending);
            Assert.That(light.First(), Is.LessThan(light.Last()));
            Assert.That(TwentyTwoScene.Daylight(-5), Is.EqualTo(TwentyTwoScene.Daylight(0)));
            Assert.That(TwentyTwoScene.Daylight(99), Is.EqualTo(TwentyTwoScene.Daylight(TwentyTwoLogic.Span)));
            Assert.That(TwentyTwoScene.Daylight(TwentyTwoLogic.Span), Is.LessThanOrEqualTo(3.0), "a soft fill, not a key light");
        }

        [Test]
        public void EveryPick_HasItsShot_AndOnlyTheSafeOnesKeepTheHold()
        {
            var ids = TwentyTwoLogic.Actions(false).Concat(TwentyTwoLogic.Actions(true)).Select(a => a.Id)
                .Concat(new[] { TwentyTwoLogic.Text.Id, TwentyTwoLogic.Redial(false).Id }).Distinct().ToList();
            foreach (var id in ids) Assert.That(TwentyTwoScene.ShotFor(id), Is.Not.Null, id);
            Assert.That(TwentyTwoScene.ShotFor("nothing"), Is.Null);
            Assert.That(TwentyTwoScene.ShotFor("official").Id, Is.EqualTo("22.radio"));
            Assert.That(TwentyTwoScene.ShotFor("ready").Id, Is.EqualTo("22.bag"));
            Assert.That(TwentyTwoScene.ShotFor("elder").Id, Is.EqualTo("22.door"));
            Assert.That(TwentyTwoScene.ShotFor("sleep").Id, Is.EqualTo("22.bed"));
            foreach (var id in new[] { "app", "call", "text", "redial", "chat" })
            {
                Assert.That(TwentyTwoScene.ShotFor(id).Id, Is.EqualTo("22.phone"), id);
                Assert.That(TwentyTwoScene.OnPhone(id), id);
            }
            Assert.That(TwentyTwoScene.OnPhone("official"), Is.False);
            // 304호 holds its own camera (AtHall), the walk down ends in a level jump: neither plays inside the decision's hold
            Assert.That(TwentyTwoScene.ActStaysStaged("elder", false), Is.False);
            Assert.That(TwentyTwoScene.ActStaysStaged("down", true), Is.False);
            Assert.That(TwentyTwoScene.ActStaysStaged("listen", true), Is.False);
            Assert.That(TwentyTwoScene.ActStaysStaged("listen", false), Is.True);
            Assert.That(TwentyTwoScene.ActStaysStaged("official", false), Is.True);
            Assert.That(TwentyTwoScene.ActStaysStaged("nothing", false), Is.False);
        }

        [Test]
        public void TheReactions_FitWhatTheActSays()
        {
            // with 어르신 the broadcast is at her place (AtHall says "어르신 댁 TV"): out of our front door, not our TV
            Assert.That(TwentyTwoScene.ShotFor("listen", withElder: true).Id, Is.EqualTo("22.door"));
            Assert.That(TwentyTwoScene.ShotFor("listen", withElder: false).Id, Is.EqualTo("22.radio"));
            // no packed bag: "물 한 병과 충전기만 챙겨 현관에 두었다" — the front door, and nobody picks up a bag
            Assert.That(TwentyTwoScene.ShotFor("ready", bagPacked: false).Id, Is.EqualTo("22.door"));
            Assert.That(TwentyTwoScene.ShotFor("ready", bagPacked: true).Id, Is.EqualTo("22.bag"));
            Assert.That(TwentyTwoScene.PicksUpBag("ready", true), Is.True);
            Assert.That(TwentyTwoScene.PicksUpBag("ready", false), Is.False);
            Assert.That(TwentyTwoScene.PicksUpBag("official", true), Is.False);
            // the clock line holds before every 판단 but the first
            Assert.That(TwentyTwoScene.ShowsClock(0), Is.False);
            Assert.That(TwentyTwoScene.ShowsClock(1), Is.True);
            Assert.That(TwentyTwoScene.ShowsClock(5), Is.True);
        }

        /// <summary>A staged morning: the host (at the apartment afterwards) and what the stage was asked.</summary>
        static (FakeStoryHost host, RecFx fx) StagedMorning(string mode, string[] answers)
        {
            var fx = new RecFx();
            Stage.Provider = _ => fx;
            try
            {
                var (host, ctx) = Morning(mode);
                host.Answer(answers);
                host.Run(() => TwentyTwoScene.Run(ctx));
                return (host, fx);
            }
            finally { Stage.Provider = null; Stage.ResetStatics(); }
        }

        static double[] At(FakeStoryHost host, StageRef r)
        {
            Assert.That(StageMath.TryResolve(r, id => StageMath.Find(host, id), out var p), Is.True, r + " resolves");
            return p;
        }

        [Test]
        public void TheClockLine_HoldsBeforeEachDecisionButTheFirst_AndSaysOnlyTheTalksOwnMeta()
        {
            foreach (var mode in new[] { "full", "reduce" })
            {
                var (host, fx) = StagedMorning(mode, Mornings[0]);
                var picks = TwentyTwoLogic.PicksOf(host.G);
                Assert.That(picks, Is.Not.Null.And.Not.Empty);
                var lines = fx.Calls.Where(c => c.StartsWith("line -: ", StringComparison.Ordinal)).ToList();
                Assert.That(lines.Count, Is.EqualTo(picks.Count - 1), mode + ": one clock line per 판단 after the first");
                var meta = host.Log.Where(c => c.Data is TalkOptions t && t.Speaker == "판단").Select(c => ((TalkOptions)c.Data).Role).ToList();
                foreach (var l in lines)
                    Assert.That(meta.Any(m => l.StartsWith("line -: " + m + " (", StringComparison.Ordinal)), mode + ": " + l + " is a talk's own meta");
            }
            var (_, plain) = StagedMorning("lowvision", Mornings[0]);
            Assert.That(plain.Calls.Count(c => c.StartsWith("camera ", StringComparison.Ordinal)), Is.Zero, "low vision: no camera work");
        }

        /// <summary>A flat walk area (not a ramp) holds the point at this floor height.</summary>
        static bool OnFlat(JObject layout, double x, double z, double floor)
        {
            bool flat = false;
            foreach (JObject w in (JArray)layout["walk"])
            {
                if (x < D(w["x0"]) || x > D(w["x1"]) || z < D(w["z0"]) || z > D(w["z1"])) continue;
                if (w["ramp"] != null && w["ramp"].Type == JTokenType.Object)
                {
                    var r = (JObject)w["ramp"];
                    if (Math.Abs(D(r["y0"]) - floor) < 1.5 || Math.Abs(D(r["y1"]) - floor) < 1.5) return false; // on the steps
                    continue;
                }
                if (w["y"] != null && Math.Abs(D(w["y"]) - floor) < 0.01) flat = true;
            }
            return flat;
        }

        static IEnumerable<(double x, double z)> WalkPoints(string call)
        {
            int i = call.IndexOf("walk ", StringComparison.Ordinal);
            var body = call.Substring(i + 5);
            body = body.Substring(0, body.LastIndexOf(" at ", StringComparison.Ordinal));
            foreach (var part in body.Split(new[] { " > " }, StringSplitOptions.None))
            {
                var xz = part.Trim('(', ')').Split(',');
                yield return (double.Parse(xz[0].Trim(), System.Globalization.CultureInfo.InvariantCulture), double.Parse(xz[1].Trim(), System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        [Test]
        public void TheWalkDown_StaysOnTheFlatLanding_AndShowsBothOfThem()
        {
            var (host, fx) = StagedMorning("full", Mornings[0]);
            int from = fx.Calls.IndexOf(fx.Calls.First(c => c.StartsWith("camera 22.stairs", StringComparison.Ordinal)));
            int to = fx.Calls.FindIndex(from, c => c == "end");
            var held = fx.Calls.Skip(from).Take(to - from).ToList();
            var walks = held.Where(c => c.StartsWith("jeongmin.walk ", StringComparison.Ordinal) || c.StartsWith("elder.walk ", StringComparison.Ordinal)).ToList();
            Assert.That(walks.Any(c => c.StartsWith("jeongmin.", StringComparison.Ordinal)) && walks.Any(c => c.StartsWith("elder.", StringComparison.Ordinal)), "정민 and 어르신 both walk");
            var layout = Layout("apartment");
            var stairs = At(host, StageRef.Of("spawn:stairs3F"));
            foreach (var w in walks)
                foreach (var (x, z) in WalkPoints(w))
                    Assert.That(OnFlat(layout, x, z, stairs[1]), $"{w}: ({x}, {z}) is on the flat 3F landing, not the steps (a staged walk keeps its height)");
            var shot = StageShots.Find("22.stairs");
            Assert.That(StageMath.TryPose(shot, id => StageMath.Find(host, id), out var pose, out var why), Is.True, why);
            foreach (var w in walks)
            {
                var (x, z) = WalkPoints(w).Last();
                var head = new[] { x, stairs[1] + 1.55, z };
                Assert.That(StageMath.Distance(pose.Eye, head), Is.InRange(1.5, 4.0), w + ": where they stop is 1.5 to 4 m from the lens");
                var (nx, ny) = Ndc(pose, head);
                Assert.That(Math.Abs(nx), Is.LessThan(0.95), w + ": in frame across");
                Assert.That(Math.Abs(ny), Is.LessThan(0.95), w + ": the head in frame");
                var (_, fy) = Ndc(pose, new[] { x, stairs[1] + 0.05, z });
                Assert.That(Math.Abs(fy), Is.LessThan(0.98), w + ": the feet in frame");
            }
        }

        /// <summary>Where a point falls in the picture: -1..1 across (16:9) and up.</summary>
        static (double x, double y) Ndc(StagePose pose, double[] p)
        {
            double fx = pose.Target[0] - pose.Eye[0], fy = pose.Target[1] - pose.Eye[1], fz = pose.Target[2] - pose.Eye[2];
            double fn = Math.Sqrt(fx * fx + fy * fy + fz * fz); fx /= fn; fy /= fn; fz /= fn;
            // right = forward x up(0,1,0); up' = right x forward
            double rx = -fz, ry = 0, rz = fx;
            double rn = Math.Sqrt(rx * rx + rz * rz); rx /= rn; rz /= rn;
            double ux = ry * fz - rz * fy, uy = rz * fx - rx * fz, uz = rx * fy - ry * fx;
            double dx = p[0] - pose.Eye[0], dy = p[1] - pose.Eye[1], dz = p[2] - pose.Eye[2];
            double depth = dx * fx + dy * fy + dz * fz;
            Assert.That(depth, Is.GreaterThan(0.1), "in front of the lens");
            double t = Math.Tan(pose.Fov * Math.PI / 360);
            return ((dx * rx + dy * ry + dz * rz) / depth / (t * 16.0 / 9.0), (dx * ux + dy * uy + dz * uz) / depth / t);
        }

        [Test]
        public void EveryDecisionShot_FramesJeongmin()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.Run(() => ctx.Goto("apartment", "home"));
            var spot = At(host, TwentyTwoScene.LivingSpot);
            foreach (var shot in new[] { TwentyTwoScene.Ask, TwentyTwoScene.AskMid, TwentyTwoScene.AskLate })
            {
                Assert.That(StageMath.TryPose(shot, id => StageMath.Find(host, id), out var pose, out var why), Is.True, why);
                var head = new[] { spot[0], spot[1] + 1.55, spot[2] };
                Assert.That(StageMath.Distance(pose.Eye, head), Is.GreaterThanOrEqualTo(1.75), shot.Id + ": not on top of him");
                var (x, y) = Ndc(pose, head);
                Assert.That(Math.Abs(x), Is.LessThan(0.9), shot.Id + ": 정민 in frame across");
                Assert.That(Math.Abs(y), Is.LessThan(0.9), shot.Id + ": his head in frame");
            }
        }

        [Test]
        public void BackToBed_PutsJeongminByTheBed_AndTheCarPark_HasNoPause()
        {
            var (host, fx) = StagedMorning("full", Mornings[2]); // ... sleep, then doubt at the window
            var bed = At(host, TwentyTwoScene.BedSide);
            string prefix = "jeongmin.place (" + N(bed[0]) + ", ";
            var placed = fx.Calls.Where(c => c.StartsWith(prefix, StringComparison.Ordinal) && c.EndsWith(", " + N(bed[2]) + ")", StringComparison.Ordinal)).ToList();
            Assert.That(placed.Count, Is.GreaterThanOrEqualTo(2), "the sleep pick and the doubt after the correction both put 정민 back by the bed");
            // down at the car park nothing is staged after the correction: no reaction waits outside a hold
            var (_, down) = StagedMorning("full", Mornings[3]);
            int last = down.Calls.LastIndexOf("end");
            Assert.That(last, Is.GreaterThan(0));
            Assert.That(down.Calls.Skip(last + 1).Where(c => c.StartsWith("wait", StringComparison.Ordinal)), Is.Empty, "no unexplained pause in the lobby");
        }

        [Test]
        public void TheCandleShot_DrawsTheCandleLit_AndSeoyeonTurnsToHerRamp()
        {
            Assert.That(DDay.BlackoutCandle.Needs, Is.Not.Null);
            Assert.That(DDay.BlackoutCandle.Needs.TryGetValue("candles", out var v) && (string)v == "lit", "the candle is lit at the cut, not after it");
            Assert.That(DDay.SeoyeonWayOut.Id, Is.EqualTo("fromAccess"), "출입구 C · 경사로: she came in by the ramp; the stairs do not suit her walker");
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.Run(() => ctx.Goto("shelter", "spot"));
            At(host, DDay.SeoyeonWayOut);
        }

        // ------------------------------------------------------------------ 2장: the blackout menu, the shelter's texts

        static (FakeStoryHost, StoryContext) Evening(Action<GameRules, GameState> setup, string mode)
        {
            var host = new FakeStoryHost();
            var rules = TestSupport.Rules;
            var g = rules.CreateGame(7);
            g.Chapter = "prep"; g.Day = -1;
            setup(rules, g);
            var ctx = host.CreateContext(rules, g);
            ctx.Cine = new StoryCine(ctx);
            Profile(ctx, mode);
            return (host, ctx);
        }

        static bool Ready(FakeStoryHost h, StoryContext c, string level) => c.Roaming && h.ControlsEnabled && h.LevelId == level;

        static void Steps(FakeStoryHost h, StoryContext c, params (string level, string id)[] presses)
        {
            foreach (var (level, id) in presses)
            {
                if (id == "@downstairs") h.Queue(x => { x.MoveTo(5, 0.9, 0); x.RunFrame(); }, () => Ready(h, c, "apartment") && h.PlayerY > 4, "downstairs");
                else if (id.StartsWith("@strike:")) h.Queue(x => x.Press(id.Substring(8)), () => Ready(h, c, "town") && h.G.Knows("strikeSeen"), id);
                else h.Queue(x => x.Press(id), () => Ready(h, c, level), $"press {level}:{id}");
            }
        }

        /// <summary>DDayGoldenTests' prepared script: the hall (304's candle), then the radio.</summary>
        static (FakeStoryHost, StoryContext) Prepared(string mode)
        {
            var (host, ctx) = Evening((rules, g) =>
            {
                g.Rel["seoyeon"].Contact = true; g.Rel["manager"].Contact = true;
                g.Items["flashlight"].Checked = true;
                g.Items["radio"] = new ItemEntry(1) { Checked = true, Charge = 100 };
                foreach (var k in new[] { "radioChecked", "routeChecked", "idTaken", "bagPacked" }) g.SetKnow(k, true);
                foreach (var (id, home, bag) in new[] { ("water_500", 3, 2), ("contact_card", 1, 1), ("blanket", 1, 1) }) { g.Items[id] = new ItemEntry(home); rules.Pack(g, id, bag); }
            }, mode);
            host.AnswerSpeaker("정전", "hall"); host.AnswerSpeaker("정전", "radio"); host.AnswerSpeaker("3층 복도", "tip");
            host.AnswerOpen("radio", JObject.Parse("{ official: true, noted: [] }"));
            host.AnswerSpeaker("접수대", "ask"); host.AnswerSpeaker("옆자리", "give"); host.AnswerSpeaker("오서연", "ask");
            host.Queue(_ => { }, () => ctx.Roaming && host.G.Events.Any(e => e.Type == "alert"), "alert");
            Steps(host, ctx, ("apartment", "homeExitDoor"), ("apartment", "@downstairs"), ("apartment", "managerWindow"), ("apartment", "lobbyExit"),
                ("town", "@strike:shelterA"), ("shelter", "reception"), ("shelter", "spot"));
            return (host, ctx);
        }

        /// <summary>DDayGoldenTests' unprepared script: the candle, then the phone.</summary>
        static (FakeStoryHost, StoryContext) Unprepared(string mode)
        {
            var (host, ctx) = Evening((rules, g) =>
            {
                g.Items["candles"] = new ItemEntry(1); g.Items["water_500"] = new ItemEntry(1); g.Items.Remove("radio");
            }, mode);
            host.AnswerSpeaker("정전", "candle"); host.AnswerSpeaker("정전", "phone"); host.AnswerSpeaker("현관", "pack");
            host.AnswerOpen("bag", JObject.Parse("{ bag: { water_500: 1, water_2l: 1, flashlight: 1 }, pocket: {} }"));
            host.AnswerSpeaker("거실", "leave"); host.AnswerSpeaker("접수대", "go"); host.AnswerSpeaker("옆자리", "keep"); host.AnswerSpeaker("오서연", "go");
            host.Queue(_ => { }, () => ctx.Roaming && host.G.Events.Any(e => e.Type == "alert"), "alert");
            Steps(host, ctx, ("apartment", "homeBag"), ("apartment", "homeExitDoor"), ("apartment", "@downstairs"), ("apartment", "elevator"), ("apartment", "managerWindow"),
                ("apartment", "lobbyExit"), ("town", "closure_yeonmuCenter"), ("town", "aptNotice"), ("town", "shelterEast"), ("town", "shelterC"),
                ("town", "@strike:shelterB"), ("shelter", "spot"), ("shelter", "reception"), ("shelter", "spot"));
            return (host, ctx);
        }

        static (List<string> log, string events, int minute) PlayEvening(Func<string, (FakeStoryHost, StoryContext)> script, string mode, RecFx fx)
        {
            var random = DDay.Random;
            Stage.Provider = fx == null ? null : (Func<StoryContext, IStageFx>)(_ => fx);
            try
            {
                var r = new System.Random(5);
                DDay.Random = r.NextDouble;
                var (host, ctx) = script(mode);
                DDayPlaythroughTests.Play(host, ctx);
                return (Log(host), Events(host.G), host.G.Minute);
            }
            finally { _lastProblems = Problems(); DDay.Random = random; Stage.Provider = null; Stage.ResetStatics(); }
        }

        [Test]
        public void TheBlackoutAndTheShelter_RecordTheSame_WithAStageHost()
        {
            foreach (var mode in new[] { "full", "reduce", "lowvision" })
                foreach (var (name, script) in new (string, Func<string, (FakeStoryHost, StoryContext)>)[] { ("prepared", Prepared), ("unprepared", Unprepared) })
                {
                    var plain = PlayEvening(script, mode, null);
                    var fx = new RecFx();
                    var staged = PlayEvening(script, mode, fx);
                    Assert.That(staged.log, Is.EqualTo(plain.log), $"{mode} {name}: the host calls");
                    Assert.That(staged.events, Is.EqualTo(plain.events), $"{mode} {name}: the events");
                    Assert.That(staged.minute, Is.EqualTo(plain.minute), $"{mode} {name}: the clock");
                    Assert.That(BadProblems(), Is.Empty, $"{mode} {name}: every place and shot resolved");
                    var used = Shots(fx);
                    if (mode == "lowvision") { Assert.That(used, Is.Empty, $"{name}: low vision gets no camera work"); continue; }
                    Assert.That(used, Does.Contain("dday.blackout.room"), $"{mode} {name}: the menu over the dark living room");
                    Assert.That(used, Does.Contain("dday.shelter.mat").And.Contain("dday.shelter.seoyeon"), $"{mode} {name}: the two texts over 서연 and 정민");
                    if (name == "prepared") Assert.That(used, Does.Contain("dday.blackout.door").And.Contain("dday.blackout.radio"), "the hall and the radio cut to their places");
                    else Assert.That(used, Does.Contain("dday.blackout.candle").And.Contain("dday.blackout.phone"), "the candle and the phone cut to their places");
                    foreach (var id in used.Where(i => i.StartsWith("dday.", StringComparison.Ordinal)).Distinct())
                    {
                        Assert.That(StageShots.Find(id), Is.Not.Null, id + " is catalogued");
                        Assert.That(DDay.StagedShots.Select(s => s.Id), Does.Contain(id), id + " is one of the chapter's shots");
                    }
                    Assert.That(fx.Calls.Count(c => c.StartsWith("begin", StringComparison.Ordinal)), Is.EqualTo(fx.Calls.Count(c => c == "end")), $"{mode} {name}: every hold ended");
                }
        }

        [Test]
        public void TheBlackoutPicks_HaveTheirPlaces_AndTheScreensTakeOverFromTheStage()
        {
            foreach (var id in new[] { "radio", "phone", "window", "hall", "candle" }) Assert.That(DDay.BlackoutShotFor(id), Is.Not.Null, id);
            Assert.That(DDay.BlackoutShotFor(null), Is.Null);
            Assert.That(DDay.BlackoutShotFor("hall").Id, Is.EqualTo("dday.blackout.door"));
            Assert.That(DDay.BlackoutStaysStaged("radio"), Is.False, "the radio's own screen or hands-on view");
            Assert.That(DDay.BlackoutStaysStaged("hall"), Is.False, "the corridor's own camera (HallLook)");
            Assert.That(DDay.BlackoutStaysStaged(null), Is.False);
            foreach (var id in new[] { "phone", "window", "candle" }) Assert.That(DDay.BlackoutStaysStaged(id), id);
        }

        // ------------------------------------------------------------------ where the shots stand

        static readonly Dictionary<string, JObject> Layouts = new Dictionary<string, JObject>();

        static JObject Layout(string level)
        {
            if (!Layouts.TryGetValue(level, out var j))
                Layouts[level] = j = JObject.Parse(File.ReadAllText(Path.Combine(FakeStoryHost.ResolveDataDir(), level + "-level.json")));
            return j;
        }

        static double D(JToken t) => t == null || t.Type == JTokenType.Null ? 0 : (double)t;

        /// <summary>The floor under a point: the highest flat walk area under it, at or below it.</summary>
        static double? Floor(JObject layout, double[] p)
        {
            double? best = null;
            foreach (JObject w in (JArray)layout["walk"])
            {
                if (w["y"] == null) continue;
                if (p[0] < D(w["x0"]) || p[0] > D(w["x1"]) || p[2] < D(w["z0"]) || p[2] > D(w["z1"])) continue;
                double y = D(w["y"]);
                if (y <= p[1] && (best == null || y > best)) best = y;
            }
            return best;
        }

        [Test]
        public void EveryShot_StandsWhereAPersonWould_AndSeesItsSubject()
        {
            var shots = TwentyTwoScene.Shots.Concat(DDay.StagedShots).ToList();
            Assert.That(shots.Select(s => s.Id), Is.Unique);
            foreach (var s in shots) Assert.That(StageShots.Find(s.Id), Is.SameAs(s), s.Id + " is the catalogued one");
            var hosts = new Dictionary<string, FakeStoryHost>();
            foreach (var shot in shots)
            {
                if (!hosts.TryGetValue(shot.Level, out var host))
                {
                    host = new FakeStoryHost();
                    var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
                    string spawn = shot.Level == "shelter" ? "spot" : "home";
                    host.Run(() => ctx.Goto(shot.Level, spawn));
                    hosts[shot.Level] = host;
                }
                var h = host;
                Assert.That(StageMath.TryPose(shot, id => StageMath.Find(h, id), out var pose, out var why), Is.True, shot.Id + ": " + why);
                var layout = Layout(shot.Level);
                double dist = StageMath.Distance(pose.Eye, pose.Target);
                Assert.That(dist, Is.InRange(1.5, 4.0), shot.Id + ": the subject 1.5 to 4 m away");
                Assert.That(StageCheck.OddLens(pose.Fov, dist), Is.False, shot.Id + ": the lens");
                var floor = Floor(layout, pose.Eye);
                Assert.That(floor, Is.Not.Null, shot.Id + ": over a floor");
                Assert.That(pose.Eye[1] - floor.Value, Is.InRange(1.4, 1.62), shot.Id + ": eyes at a person's height");
                foreach (JObject b in (JArray)layout["solids"])
                {
                    if (b["off"] != null && b["off"].Type == JTokenType.Boolean && (bool)b["off"]) continue; // an open door
                    var box = new StageCheck.Box(D(b["x0"]), D(b["x1"]), D(b["y0"]), D(b["y1"]), D(b["z0"]), D(b["z1"]));
                    Assert.That(StageCheck.Inside(pose.Eye, box, 0.4), Is.False, $"{shot.Id}: the eye 0.4 m clear of {b.ToString(Newtonsoft.Json.Formatting.None)}");
                    Assert.That(StageCheck.Blocks(StageCheck.Enters(pose.Eye, pose.Target, box), dist), Is.False, $"{shot.Id}: the subject hidden by {b.ToString(Newtonsoft.Json.Formatting.None)}");
                }
            }
        }
    }
}
