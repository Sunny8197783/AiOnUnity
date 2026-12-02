// The ending epilogue (competition upgrade, Story/Epilogue): which film a run gets (path, world ending, the people the
// player helped), that every path plays to its title card on FakeStoryHost without a warning, that holding a skip key
// (and only holding) skips it, that still frames replace motion for reduce motion and low vision, that a failure never
// stands between the player and the ending document, and the six previews of 「엔딩 시네마틱 미리보기」.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AiOn.Game;
using AiOn.Story;
using AiOn.Story.Epilogue;
using AiOn.Story.Testing;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class EpilogueTests
    {
        /// <summary>The cutscene overlay and the epilogue's extras the Unity host would draw, recorded.</summary>
        sealed class Fx : ICineFx, IEpilogueFx
        {
            public readonly List<string> Log = new();
            public readonly List<IReadOnlyList<string>> Cards = new();
            public string Footer;
            public bool Hold, HoldHint;
            public int Dissolves;
            public double MaxSkip;
            public readonly List<double> Apertures = new();
            public void Overlay(bool on) { }
            public void Title(IReadOnlyList<string> lines) { if (lines != null) Log.Add("title " + string.Join("|", lines)); }
            public void TitleOut() { }
            public void Fill(double x, double y, double z, double i, string c) { }
            public IDisposable Missile(double[] f, double[] t, double s) => null;
            public void HoldSkip(bool on) => HoldHint = on;
            public void Letterbox(double a, double s) => Log.Add($"bars {a}");
            public void Focus(Func<double[]> at, double ap, double s) { if (at != null) { Apertures.Add(ap); Assert.That(at(), Has.Length.EqualTo(3)); } }
            public void Practical(int slot, double x, double y, double z, double i, string c, double r) { if (i > 0) Log.Add($"lamp {slot}"); }
            public void Music(string n, double v, double f) => Log.Add("music " + (n ?? "-"));
            public void Card(IReadOnlyList<string> lines, string footer, double f) { if (lines != null) { Cards.Add(lines); Footer = footer; } Log.Add(lines == null ? "card off" : "card on"); }
            public void Dissolve(double s) => Dissolves++;
            public bool SkipHeld => Hold;
            public void SkipProgress(double k) => MaxSkip = Math.Max(MaxSkip, k);
            public void End() => Log.Add("end");
        }

        static (FakeStoryHost host, StoryContext ctx, Fx fx) Rig(bool reduceMotion = false, string profile = "")
        {
            var host = new FakeStoryHost { ReduceMotion = reduceMotion };
            var rules = TestSupport.Rules;
            var ctx = host.CreateContext(rules, rules.CreateGame(7), settings: new StorySettings { Profile = profile, ReduceMotion = reduceMotion });
            var fx = new Fx();
            ctx.Cine = new StoryCine(ctx, fx);
            return (host, ctx, fx);
        }

        static HashSet<string> Did(params string[] ids) => new(ids);

        // ================================================================== the plan

        [Test]
        public void Plan_EveryPathHasItsOwnScoreCardAndReels()
        {
            foreach (var path in EpiloguePlan.Paths)
            {
                var plan = EpiloguePlan.Make(path, path, Did());
                Assert.That(plan.Path, Is.EqualTo(path));
                Assert.That(plan.Music, Is.EqualTo("epi_" + path));
                Assert.That(plan.Card, Has.Length.EqualTo(2), path);
                Assert.That(plan.Footer, Does.StartWith("엔딩 " + Endings.ById(path).No + " · "));
                Assert.That(plan.World, Is.False, $"{path}: its own ending is not a world one");
                var (_, ctx, fx) = Rig();
                var reels = EpilogueReels.For(new EpilogueSet { Ctx = ctx, Plan = plan, Fx = fx, Lens = fx });
                Assert.That(reels, Is.Not.Empty);
                Assert.That(reels[0].Name, Does.StartWith(path), "the path picks its own reels");
            }
            Assert.That(EpiloguePlan.Make("nowhere", null, Did()).Path, Is.EqualTo("bus"), "an unknown path is the bus, like Fates.PathOf");
        }

        [Test]
        public void Plan_ReadsThePathAndTheEndingFromTheRun()
        {
            var rules = TestSupport.Rules;
            foreach (var path in EpiloguePlan.Paths)
            {
                var g = rules.CreateGame(7);
                g.SetKnow("path", path);
                GameRules.RecordEvent(g, "path", new JObject { ["path"] = path });
                var plan = EpiloguePlan.For(g);
                Assert.That(plan.Path, Is.EqualTo(path));
                Assert.That(plan.Ending, Is.EqualTo(Endings.PickEnding(g, null).Id));
            }
        }

        [Test]
        public void Plan_WorldEndingsChangeTheFilmOnlyOnTownPaths()
        {
            foreach (var world in new[] { "commons", "reopen", "relief", "board", "report", "care", "shut" })
            {
                var town = EpiloguePlan.Make("stay", world, Did());
                Assert.That(town.World, Is.True, world);
                Assert.That(town.Card, Is.Not.EqualTo(EpiloguePlan.Make("stay", "stay", Did()).Card), $"{world}: its own card");
                var (_, ctx, fx) = Rig();
                var set = new EpilogueSet { Ctx = ctx, Plan = town, Fx = fx, Lens = fx };
                host(ctx).Run(async () => { await ctx.Goto("town", "home"); set.Cast = new EpilogueCast(ctx); Assert.That(EpilogueReels.WorldBeat(set, world), Is.Not.Null.And.Not.Empty, world); });
            }
            Assert.That(EpiloguePlan.Make("bus", "commons", Did()).World, Is.False, "a path that left town cannot hold a world ending");
            static FakeStoryHost host(StoryContext c) => (FakeStoryHost)c.Engine;
        }

        [Test]
        public void Callbacks_WhomThePlayerHelped_ComeBack_AtMostTwo_InPersonInTown_AsMessagesAway()
        {
            var has = Did("cpr_helped", "elder_alert_knock", "rumor_corrected", "shelter_child_care");
            var stay = EpiloguePlan.Make("stay", "stay", has);
            Assert.That(stay.Callbacks.Select(c => c.Key), Is.EqualTo(new[] { "cpr", "rumor" }), "the elder is already in the stay film; at most two");
            Assert.That(stay.Callbacks.All(c => c.InPerson), Is.True);
            var volunteer = EpiloguePlan.Make("volunteer", "volunteer", Did("elder_alert_knock", "mart_share"));
            Assert.That(volunteer.Callbacks.Select(c => c.Key), Is.EqualTo(new[] { "mart" }), "the volunteer film ends at 304 already");
            var missed = EpiloguePlan.Make("missed", "missed", Did("elder_alert_knock"));
            Assert.That(missed.Callbacks.Single().Line, Does.Contain("계단에서 정말 고마웠어요"));
            Assert.That(missed.Callbacks.Single().Gesture, Is.EqualTo("wave"));

            var bus = EpiloguePlan.Make("bus", "bus", has);
            Assert.That(bus.Callbacks.All(c => !c.InPerson && c.Gesture == "text"), Is.True, "far from 연무동: a message, not a visit");
            var walk = EpiloguePlan.Make("walk", "walk", Did("stairs_asked", "water_for_seoyeon"));
            Assert.That(walk.Callbacks.Single().Line, Does.StartWith("서연에게서 문자가 왔다."));
            Assert.That(EpiloguePlan.Make("seoyeon", "seoyeon", Did("stairs_asked")).Callbacks, Is.Empty, "서연 is in her own film");
            Assert.That(EpiloguePlan.Make("stay", "stay", Did()).Callbacks, Is.Empty, "nobody comes back for nothing done");
            foreach (var key in EpiloguePlan.CallbackKeys) Assert.That(EpiloguePlan.DeedsOf(key).All(d => Deeds.Get(d) != null), Is.True, $"{key}: real deed ids");
        }

        [Test]
        public void Bus_LettersComeFromTheNeighboursWhoCouldReachHim()
        {
            var axes = new Dictionary<string, int> { ["seoyeon"] = 3, ["manager"] = 5, ["clerk"] = 1, ["elder"] = 3 };
            var plan = EpiloguePlan.Make("bus", "bus", Did("seoyeon_contact", "manager_contact", "clerk_contact"), axes);
            Assert.That(plan.Letters.Select(l => l.who), Is.EqualTo(new[] { Deeds.Neighbours["seoyeon"].Name, Deeds.Neighbours["manager"].Name }),
                "bond 3+ and a way to reach him (the elder had no contact, 수아's bond is 1)");
            Assert.That(plan.Letters[0].text, Is.EqualTo(Fates.LetterOf("seoyeon", axes, id => id == "seoyeon_contact")));
            var none = EpiloguePlan.Make("bus", "bus", Did(), axes);
            Assert.That(none.Letters, Is.Empty);
            Assert.That(none.Card[1], Does.Contain("연락처 한 줄"));
        }

        [Test]
        public void Missed_WhoWaitedFollowsTheMissedEndingsOwnOrder()
        {
            Assert.That(EpiloguePlan.WaitedBy(Did("door_note"), new Dictionary<string, int> { ["manager"] = 4 }), Is.EqualTo("manager"));
            Assert.That(EpiloguePlan.WaitedBy(Did("door_note", "card_meet"), new Dictionary<string, int> { ["manager"] = 1 }), Is.EqualTo("guide"));
            Assert.That(EpiloguePlan.WaitedBy(Did("card_meet"), new Dictionary<string, int> { ["manager"] = 1 }), Is.EqualTo("card"));
            Assert.That(EpiloguePlan.WaitedBy(Did(), new Dictionary<string, int> { ["manager"] = 1 }), Is.Null);
            Assert.That(EpiloguePlan.Make("missed", "missed", Did(), new Dictionary<string, int> { ["manager"] = 0 }).Card[1], Does.Contain("이름을 남겨"));
        }

        // ================================================================== playing it

        static IEnumerable<(string path, string ending, string[] deeds)> Cases() => new[]
        {
            ("bus", "bus", new[] { "bus_helped", "card_family", "cpr_helped" }), ("stay", "stay", new[] { "elder_alert_knock", "rumor_corrected" }),
            ("stay", "commons", new[] { "stock_to_manager" }), ("seoyeon", "seoyeon", new[] { "stairs_asked", "cpr_relay" }),
            ("volunteer", "volunteer", new[] { "mart_share" }), ("volunteer", "care", new[] { "cpr_relay" }), ("walk", "walk", new[] { "driver_text", "card_family" }),
            ("missed", "missed", new[] { "door_note", "knock_helped" }), ("missed", "board", new string[0]), ("missed", "report", new string[0]),
            ("stay", "reopen", new[] { "store_shuttered" }), ("stay", "relief", new string[0]), ("volunteer", "shut", new string[0]),
        };

        [Test]
        public void EveryPath_PlaysToItsTitleCard_InBudget_WithoutAWarning()
        {
            foreach (var (path, ending, deeds) in Cases())
            {
                var (host, ctx, fx) = Rig();
                var plan = EpiloguePlan.Make(path, ending, new HashSet<string>(deeds));
                var report = new EpilogueRun.Report();
                int events = host.G.Events.Count;
                var res = host.Run(async () => { await ctx.Goto("apartment", "home"); return await EpilogueRun.Play(ctx, plan, null, report); });
                string tag = $"{path}/{ending}";
                Assert.That(res, Is.EqualTo("done"), tag);
                Assert.That(report.Card, Is.True, tag);
                Assert.That(fx.Cards.Single(), Is.EqualTo(plan.Card), tag);
                Assert.That(fx.Footer, Is.EqualTo(plan.Footer), tag);
                Assert.That(fx.Log, Does.Contain("music epi_" + path).And.Contain("bars 2.39").And.Contain("bars 0").And.Contain("music -"), tag);
                Assert.That(fx.HoldHint, Is.False, $"{tag}: the hold hint goes with the cutscene");
                Assert.That(fx.Apertures, Is.Not.Empty, $"{tag}: depth of field racks onto someone");
                Assert.That(ctx.Cine.Errors, Is.Empty, tag + ": " + string.Join("; ", ctx.Cine.Errors.Select(e => e.Message)));
                Assert.That(host.Warnings, Is.Empty, tag + ": " + string.Join("; ", host.Warnings));
                double film = report.Seconds - EpilogueRun.CardSeconds - EpilogueRun.CardFade;
                Assert.That(film, Is.InRange(EpiloguePlan.MinSeconds, EpiloguePlan.MaxSeconds), $"{tag}: {film:0.0} s of film");
                Assert.That(host.Captions, Is.Not.Empty, tag);
                Assert.That(host.Calls("spawnPerson").Select(c => c.Text), Does.Contain("jeongmin"), $"{tag}: 정민 is in it");
                Assert.That(host.Calls("spawnPerson").Select(c => c.Text), Has.None.EqualTo("crowd"), $"{tag}: every extra has a face of their own (crowd1..6)");
                Assert.That(ctx.Cine.Held, Is.True, $"{tag}: the card's black is held for the ending document");
                ctx.Cine.Release();
                Assert.That(host.Calls("camera").Last().Text, Is.EqualTo("clear"));
                Assert.That(host.G.Events.Count, Is.EqualTo(events), $"{tag}: presentation only, nothing recorded");
            }
        }

        [Test]
        public void Callbacks_WalkUpToHim_AndDeedsVaryTheLines()
        {
            var (host, ctx, _) = Rig();
            var plan = EpiloguePlan.Make("stay", "stay", Did("cpr_helped", "rumor_corrected"));
            var report = new EpilogueRun.Report();
            host.Run(async () => { await ctx.Goto("town", "home"); await EpilogueRun.Play(ctx, plan, null, report); });
            Assert.That(report.CastLog, Does.Contain("spawn cb_cpr crowd8").And.Contain("spawn cb_rumor crowd11"), "faces of their own, not the residents' crowd2 / crowd5");
            Assert.That(report.CastLog, Does.Contain("hide cb_cpr"), "one visitor at a time");
            Assert.That(host.Captions, Does.Contain(plan.Callbacks[0].Line).And.Contain(plan.Callbacks[1].Line));

            var (h2, c2, _) = Rig();
            var walk = EpiloguePlan.Make("walk", "walk", Did("driver_text"));
            h2.Run(async () => { await c2.Goto("town", "home"); await EpilogueRun.Play(c2, walk); });
            Assert.That(h2.Captions.Any(c => c.Contains("김 기사님")), Is.True, "the truck that stops: the driver he texted");
            var (h3, c3, _) = Rig();
            h3.Run(async () => { await c3.Goto("town", "home"); await EpilogueRun.Play(c3, EpiloguePlan.Make("walk", "walk", Did())); });
            Assert.That(h3.Captions.Any(c => c.Contains("김 기사님")), Is.False);
        }

        [Test]
        public void Message_IsFramedWhereHeStands_WhenTheShotPlays()
        {
            // built while he sits on the pavilion, played after he has walked to the lamp: the camera finds him at the lamp
            var (host, ctx, fx) = Rig();
            var plan = EpiloguePlan.Make("bus", "bus", Did("rumor_corrected"));
            host.Run(async () =>
            {
                await ctx.Goto("town", "home");
                var set = new EpilogueSet { Ctx = ctx, Plan = plan, Fx = fx, Lens = fx, Cast = new EpilogueCast(ctx) };
                var jm = EpilogueReels.JM;
                set.Cast.Spawn(jm, "jeongmin", EpilogueReels.BusSeat.x, EpilogueReels.BusSeat.z, 0, "sitChair");
                var shot = EpilogueReels.Message(set, jm, plan.Callbacks.Single(), 0.7, 0.9);
                set.Cast.Place(jm, EpilogueReels.BusCall.x, EpilogueReels.BusCall.z, null, 1.0);
                shot.Setup?.Invoke();
                var head = set.Cast.Head(jm);
                foreach (var k in new[] { 0.0, 0.5, 1.0 })
                {
                    var pose = StoryCine.Pose(shot, k, k * shot.Dur);
                    double dt = Math.Sqrt(Math.Pow(pose.T[0] - head[0], 2) + Math.Pow(pose.T[2] - head[2], 2));
                    double dp = Math.Sqrt(Math.Pow(pose.P[0] - head[0], 2) + Math.Pow(pose.P[2] - head[2], 2));
                    Assert.That(dt, Is.LessThan(1.0), $"k {k}: the camera looks at him where he stands now");
                    Assert.That(dp, Is.InRange(1.0, 2.0), $"k {k}: at arm's length");
                }
                var glow = shot.Fill.At();
                Assert.That(Math.Abs(glow[0] - head[0]) + Math.Abs(glow[2] - head[2]), Is.LessThan(1.0), "the phone's glow is on him too");
                Assert.That(set.Cast.Log, Does.Contain("anim jm phone"));
                set.Cast.Dispose();
            });
        }

        [Test]
        public void Bus_EveryLetterAndMessageIsShown()
        {
            var axes = new Dictionary<string, int> { ["seoyeon"] = 3, ["manager"] = 5, ["clerk"] = 3, ["elder"] = 3 };
            var plan = EpiloguePlan.Make("bus", "bus", Did("seoyeon_contact", "manager_contact", "clerk_contact", "elder_alert_knock", "rumor_corrected"), axes);
            Assert.That(plan.Letters, Has.Count.EqualTo(3));
            Assert.That(plan.Callbacks.Select(c => c.Key), Is.EqualTo(new[] { "elder", "rumor" }));
            var (host, ctx, _) = Rig();
            var report = new EpilogueRun.Report();
            Assert.That(host.Run(async () => { await ctx.Goto("town", "home"); return await EpilogueRun.Play(ctx, plan, null, report); }), Is.EqualTo("done"));
            foreach (var cb in plan.Callbacks) Assert.That(host.Captions, Does.Contain(cb.Line), $"{cb.Key}: never dropped");
            Assert.That(host.Captions, Does.Contain(plan.Letters[0].text).And.Contain(plan.Letters[1].text));
            Assert.That(host.Captions.Any(c => c.Contains(plan.Letters[2].who + "의 편지도")), Is.True, "the third letter's writer is named");
            double film = report.Seconds - EpilogueRun.CardSeconds - EpilogueRun.CardFade;
            Assert.That(film, Is.InRange(EpiloguePlan.MinSeconds, EpiloguePlan.MaxSeconds));
            ctx.Cine.Release();
        }

        [Test]
        public void Walk_ThePhoneIsAHalt_AndTheTruckTakesHimOn()
        {
            // the phone pose is a standing one: every time he takes it on the road, his walk was stopped first
            var (host, ctx, _) = Rig();
            var plan = EpiloguePlan.Make("walk", "walk", Did("card_family", "stairs_asked"));
            Assert.That(plan.Callbacks, Is.Not.Empty);
            var report = new EpilogueRun.Report();
            host.Run(async () => { await ctx.Goto("town", "home"); await EpilogueRun.Play(ctx, plan, null, report); });
            ctx.Cine.Release();
            var log = report.CastLog;
            var phones = Enumerable.Range(0, log.Count).Where(i => log[i] == "anim jm phone").ToList();
            Assert.That(phones, Has.Count.EqualTo(2), "the message and the call home");
            foreach (var i in phones) Assert.That(log[i - 1], Is.EqualTo("stop jm"), "stopped before the phone");
            Assert.That(log.Count(l => l == "move jm 1"), Is.GreaterThanOrEqualTo(3), "and walks on after each");

            // 김 기사님's truck: he stops, waves toward it (off screen) and leaves the line; the crane goes on without him
            var (h2, c2, _) = Rig();
            var truck = EpiloguePlan.Make("walk", "walk", Did("driver_text"));
            var r2 = new EpilogueRun.Report();
            h2.Run(async () => { await c2.Goto("town", "home"); await EpilogueRun.Play(c2, truck, null, r2); });
            c2.Cine.Release();
            Assert.That(r2.CastLog, Does.Contain("anim jm wave").And.Contain("hide jm"));
            Assert.That(h2.Captions, Does.Contain("국도에서 낯익은 화물차가 섰다. 문자를 받았던 김 기사님이었다.").And.Contain("남은 길은 조수석에서 갔다."));
        }

        [Test]
        public void Faces_NeverRepeatInAReel()
        {
            foreach (var (path, ending, deeds) in new[]
            {
                ("walk", "walk", new[] { "card_family" }), ("volunteer", "shut", new[] { "mart_share" }), ("stay", "commons", new[] { "cpr_helped", "rumor_corrected" }),
                ("volunteer", "report", new[] { "cpr_helped" }), ("volunteer", "board", new string[0]),
            })
            {
                var (host, ctx, _) = Rig();
                var report = new EpilogueRun.Report();
                host.Run(async () => { await ctx.Goto("town", "home"); await EpilogueRun.Play(ctx, EpiloguePlan.Make(path, ending, new HashSet<string>(deeds)), null, report); });
                ctx.Cine.Release();
                // per reel: every reel spawns its 정민 ("spawn jm") first, so the faces are counted from one to the next
                var crowd = new List<string>();
                foreach (var l in report.CastLog)
                {
                    if (l.StartsWith("spawn jm ", StringComparison.Ordinal)) { Assert.That(crowd, Is.Unique, $"{path}/{ending}"); crowd.Clear(); }
                    var parts = l.Split(' ');
                    if (parts[0] == "spawn" && AiOn.People.RocketboxCast.ForPreset(parts[2])?.Tier == AiOn.People.RocketboxCast.Tier.Crowd) crowd.Add(parts[2]);
                }
                Assert.That(crowd, Is.Unique, $"{path}/{ending}");
            }
            // the safety net: a second extra in the same face gets another face of the same sex
            var (h, c, _) = Rig();
            h.Run(async () =>
            {
                await c.Goto("town", "home");
                var cast = new EpilogueCast(c);
                cast.Spawn("a", "crowd3", 0, 0, 0);
                var b = cast.Spawn("b", "crowd3", 2, 0, 0);
                Assert.That(b.Preset, Is.Not.EqualTo("crowd3"));
                Assert.That(AiOn.People.RocketboxCast.ForPreset(b.Preset).Female, Is.False);
                Assert.That(cast.Spawn("e", "elder", 4, 0, 0).Preset, Is.EqualTo("elder"), "named people keep theirs");
                cast.Dispose();
            });
        }

        [Test]
        public void AWorldBeat_WaitsHiddenUntilItsShot_AndItsTwinStandsIn()
        {
            // the shut beat at the water queue: its people (and its own 정민) are not in the queue shots before it
            var (host, ctx, _) = Rig();
            var report = new EpilogueRun.Report();
            host.Run(async () => { await ctx.Goto("town", "home"); await EpilogueRun.Play(ctx, EpiloguePlan.Make("volunteer", "shut", Did()), null, report); });
            ctx.Cine.Release();
            var log = report.CastLog;
            int spawnKj = log.IndexOf("spawn kj jeongmin"), hideKj = log.IndexOf("hide kj"), showKj = log.IndexOf("show kj");
            Assert.That(spawnKj, Is.GreaterThanOrEqualTo(0));
            Assert.That(hideKj, Is.GreaterThan(spawnKj), "hidden while the reel's own shots play");
            Assert.That(showKj, Is.GreaterThan(hideKj), "shown on the beat's first shot");
            Assert.That(log.IndexOf("hide q2"), Is.GreaterThan(hideKj), "weeks later the queue is other people: it leaves at the beat, not before");
            Assert.That(log.Skip(showKj).Take(12), Does.Contain("hide jm"), "one 정민 on screen at a time");
        }

        [Test]
        public void TheDissolve_SitsUnderTheCaptions()
        {
            Assert.That(UnityEpilogueFx.DissolveOrder, Is.LessThan(150), "StoryOverlay (captions, fade) draws at 150");
        }

        [Test]
        public void HoldingASkipKey_SkipsTheRest_APressDoesNot()
        {
            // a press of Space / Esc: the epilogue plays on
            var (host, ctx, fx) = Rig();
            var plan = EpiloguePlan.Make("walk", "walk", Did());
            host.Queue(h => h.PressKey("Space"), () => h0(host) > 3, "press space").Queue(h => h.PressKey("Escape"), () => h0(host) > 6, "press esc");
            var res = host.Run(async () => { await ctx.Goto("town", "home"); return await EpilogueRun.Play(ctx, plan); });
            Assert.That(res, Is.EqualTo("done"));
            Assert.That(fx.Cards, Has.Count.EqualTo(1));

            // held for a second: skipped, no title card, effects off, the ending can go on
            var (h2, c2, f2) = Rig();
            h2.Queue(h => f2.Hold = true, () => h0(h2) > 5, "hold");
            var report = new EpilogueRun.Report();
            var r2 = h2.Run(async () => { await c2.Goto("town", "home"); return await EpilogueRun.Play(c2, plan, null, report); });
            Assert.That(r2, Is.EqualTo("skipped"));
            Assert.That(f2.Cards, Is.Empty);
            Assert.That(f2.MaxSkip, Is.EqualTo(1).Within(0.05), "the ring filled before the skip");
            Assert.That(report.Seconds, Is.LessThan(5 + EpilogueRun.HoldSeconds + 1.5));
            Assert.That(f2.Log, Does.Contain("bars 0").And.Contain("music -"));
            Assert.That(c2.Cine.HoldToSkip, Is.False);
            Assert.That(c2.Cine.Busy, Is.False);

            // let go before the second is up: the ring drains, nothing skipped
            var (h3, c3, f3) = Rig();
            h3.Queue(h => f3.Hold = true, () => h0(h3) > 4, "hold").Queue(h => f3.Hold = false, () => h0(h3) > 4.5, "let go");
            Assert.That(h3.Run(async () => { await c3.Goto("town", "home"); return await EpilogueRun.Play(c3, plan); }), Is.EqualTo("done"));
            static double h0(FakeStoryHost h) => h.Seconds;
        }

        [Test]
        public void StillFrames_ForReduceMotionAndLowVision_DissolveAndHoldOneFraming()
        {
            // the profile id the settings really store (the menu's list): a typo here once left low vision on full motion
            Assert.That(AiOn.UI.SettingsForm.Profiles, Does.Contain(EpilogueRun.LowVisionProfile));
            foreach (var (rm, profile) in new[] { (true, ""), (false, "lowvision") })
            {
                var (host, ctx, fx) = Rig(rm, profile);
                var plan = EpiloguePlan.Make("bus", "bus", Did("bus_helped"));
                var res = host.Run(async () => { await ctx.Goto("town", "home"); return await EpilogueRun.Play(ctx, plan); });
                Assert.That(res, Is.EqualTo("done"));
                Assert.That(fx.Dissolves, Is.GreaterThan(3), "a slow dissolve between the stills");
                Assert.That(fx.Apertures, Is.Empty, "no rack focus on still frames (low vision has its own blur)");
                // a still holds one framing: within a shot the camera does not travel
                var cams = host.Calls("camera").Where(c => c.Data is CameraShot).Select(c => (CameraShot)c.Data).ToList();
                int moves = 0;
                for (int i = 1; i < cams.Count; i++) if (Math.Abs(cams[i].X - cams[i - 1].X) > 1e-6 && Math.Abs(cams[i].X - cams[i - 1].X) < 0.05) moves++;
                Assert.That(moves, Is.EqualTo(0), "no dolly between frames");
            }
        }

        [Test]
        public void WithoutTheEffects_TheCardIsACaption_AndTheFilmStillPlays()
        {
            var host = new FakeStoryHost();
            var rules = TestSupport.Rules;
            var ctx = host.CreateContext(rules, rules.CreateGame(7));
            ctx.Cine = new StoryCine(ctx);
            var plan = EpiloguePlan.Make("seoyeon", "seoyeon", Did());
            Assert.That(host.Run(async () => { await ctx.Goto("town", "home"); return await EpilogueRun.Play(ctx, plan); }), Is.EqualTo("done"));
            Assert.That(host.Captions.Last(), Is.EqualTo(string.Join("\n", plan.Card)));
            ctx.Cine.Release();
        }

        // ================================================================== never in the way of the ending

        sealed class ThrowingCine : StoryCine
        {
            public ThrowingCine(StoryContext ctx) : base(ctx) { }
            public override Task<string> Play(IReadOnlyList<CineShot> shots, IReadOnlyList<string> title = null) => throw new InvalidOperationException("broken cutscene");
        }

        [Test]
        public void AFailingEpilogue_NeverBlocksTheEndingDocument()
        {
            var host = new FakeStoryHost();
            var rules = TestSupport.Rules;
            var ctx = host.CreateContext(rules, rules.CreateGame(7));
            ctx.Cine = new ThrowingCine(ctx);
            host.G.SetKnow("path", "stay");
            host.AnswerOpen("ending", "menu");
            var picked = host.Run(() => Evac.Ending(ctx));
            Assert.That((string)picked, Is.EqualTo("menu"));
            Assert.That(host.Opens.Select(o => o.screen), Does.Contain("ending"));
            Assert.That(ctx.Cine.HoldToSkip, Is.False);

            Assert.That(host.Run(() => Evac.EndingEpilogue(ctx)), Is.EqualTo("failed"));
            ctx.Cine = null;
            Assert.That(host.Run(() => Evac.EndingEpilogue(ctx)), Is.EqualTo("none"), "no cutscene player: nothing to play");
        }

        [Test]
        public void TheEnding_PlaysTheEpilogueThenTheDocument()
        {
            var (host, ctx, fx) = Rig();
            host.G.SetKnow("path", "volunteer");
            GameRules.RecordEvent(host.G, "path", new JObject { ["path"] = "volunteer" });
            host.AnswerOpen("ending", "menu");
            host.Run(() => Evac.Ending(ctx));
            Assert.That(fx.Log, Does.Contain("music epi_volunteer"));
            Assert.That(fx.Cards, Has.Count.EqualTo(1));
            int card = host.Log.FindIndex(c => c.Kind == "open" && c.Text == "ending");
            Assert.That(card, Is.GreaterThan(0));
            Assert.That(ctx.Cine.Held, Is.False, "released before the document");
            Assert.That(ctx.Cine.Busy, Is.False);
        }

        [Test]
        public void Seam_NullEpiloguePart_GoesStraightToTheDocument()
        {
            var keep = Evac.EpiloguePart;
            try
            {
                Evac.EpiloguePart = null;
                var (host, ctx, fx) = Rig();
                host.AnswerOpen("ending", "menu");
                host.Run(() => Evac.Ending(ctx));
                Assert.That(fx.Cards, Is.Empty);
                Assert.That(host.Opens.Select(o => o.screen), Does.Contain("ending"));
            }
            finally { Evac.EpiloguePart = keep; }
        }

        // ================================================================== the previews (장면 바로가기 → 엔딩 시네마틱 미리보기)

        static string PreviewDir => Path.Combine(UnityEngine.Application.dataPath, "_AiOn", "Scripts", "Story", "Epilogue", "Resources", SceneSelect.ResourceFolder);
        static List<string> ChapterIds => DirectorParts.Default().Chapters.Select(c => c.Id).ToList();

        [Test]
        public void Previews_OnePerPath_StartTheEndingChapter()
        {
            Assert.That(SceneSelect.Epilogues.Select(m => SceneSelect.EpiloguePath(m.Id)), Is.EquivalentTo(EpiloguePlan.Paths));
            Assert.That(SceneSelect.Epilogues.Select(m => m.Id).Concat(SceneSelect.Moments.Select(m => m.Id)), Is.Unique);
            foreach (var m in SceneSelect.Epilogues)
            {
                Assert.That(SceneSelect.Get(m.Id), Is.SameAs(m));
                Assert.That(m.Chapter, Is.EqualTo("ending"));
                Assert.That(m.Key, Is.EqualTo(SceneSelect.EpilogueKey));
            }
            var opts = SceneSelect.ScreenOptions(id => id != "epilogue_walk");
            Assert.That(opts["moments"].Count(), Is.EqualTo(SceneSelect.Moments.Count), "the 12 moments as they were");
            var epis = (JArray)opts["epilogues"];
            Assert.That(epis.Count, Is.EqualTo(6));
            Assert.That(epis.Single(e => (string)e["id"] == "epilogue_walk")["ready"].Value<bool>(), Is.False, "no prepared save: not startable");
        }

        [Test]
        public void Previews_ShipAStateThatLoadsAtTheEnding_WithTheirPath()
        {
            foreach (var m in SceneSelect.Epilogues)
            {
                var file = Path.Combine(PreviewDir, m.Id + ".json");
                Assert.That(File.Exists(file), Is.True, file);
                var p = SceneSelect.Prepare(m, File.ReadAllText(file), ChapterIds, TestSupport.Db);
                Assert.That(ChapterIds[p.Index], Is.EqualTo("ending"));
                Assert.That(p.Resume, Is.Null, "the ending chapter from its start: the epilogue, then the document");
                var g = SaveCodec.Load(p.Saved["G"].ToString(Formatting.None), TestSupport.Db);
                SaveCodec.Restore(g);
                Assert.That(Fates.PathOf(g), Is.EqualTo(SceneSelect.EpiloguePath(m.Id)));
            }
        }

        [Test, Explicit("Writes Scripts/Story/Epilogue/Resources/Demo/epilogue_*.json from the shipped evac state")]
        public void EpilogueSaves_Write()
        {
            var flag = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "Temp", "aion-write-demo"));
            if (!File.Exists(flag)) Assert.Ignore($"left as they are: create {flag} to rewrite them on purpose");
            var evac = JObject.Parse(File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "_AiOn", "Resources", SceneSelect.ResourceFolder, "evac.json")));
            var ids = ChapterIds;
            Directory.CreateDirectory(PreviewDir);
            foreach (var m in SceneSelect.Epilogues)
            {
                string path = SceneSelect.EpiloguePath(m.Id);
                var g = SaveCodec.Load(evac["G"].ToString(Formatting.None), TestSupport.Db);
                var drop = PreviewDrops.TryGetValue(path, out var d) ? d : new HashSet<string>();
                g.Events.RemoveAll(e => e.Type == "deed" && drop.Contains((string)e.Details?["id"]));
                g.Chapter = "evac"; g.Day = 12; g.Minute = 14 * 60 + 5;
                g.SetKnow("path", path); g.SetKnow("bagOn", true);
                GameRules.RecordEvent(g, "path", new JObject { ["path"] = path });
                if (path == "bus") { GameRules.RecordEvent(g, "arrived_assembly", new JObject { ["minute"] = g.Minute }); Deeds.Remember(g, "bus_helped"); }
                SaveCodec.MakeCheckpoint(g, SceneSelect.EpilogueKey);
                var saved = new JObject { ["index"] = ids.IndexOf("ending"), ["G"] = JObject.Parse(SaveCodec.Save(g)), ["snap"] = evac["snap"] };
                File.WriteAllText(Path.Combine(PreviewDir, m.Id + ".json"), saved.ToString(Formatting.None));
            }
        }

        /// <summary>
        /// The default run reaches the commons world ending on every town path: the volunteer and missed previews leave out
        /// the deeds that open it, so the six previews show six different films (the same as Tools' make_previews.py did).
        /// </summary>
        static readonly Dictionary<string, HashSet<string>> PreviewDrops = new()
        {
            ["volunteer"] = new() { "rounds_with_manager", "manager_detour" },
            ["missed"] = new() { "elder_visit", "queue_carry_elder", "store_iou", "store_shuttered", "promise_store" },
        };

        // ================================================================== the Unity side's arithmetic and assets

        [Test]
        public void Letterbox_FocalLength_AndTheScore()
        {
            Assert.That(UnityEpilogueFx.BarFraction(16f / 9f, 2.39f), Is.EqualTo(0.128f).Within(0.002f), "2.39:1 on 16:9: 138 px of 1080 each");
            Assert.That(UnityEpilogueFx.BarFraction(2.6f, 2.39f), Is.EqualTo(0), "a wider screen needs no bars");
            Assert.That(UnityEpilogueFx.FocalLength(40), Is.EqualTo(33f).Within(0.5f));
            Assert.That(UnityEpilogueFx.FocalLength(28), Is.GreaterThan(UnityEpilogueFx.FocalLength(46)), "a close-up is a longer lens");
            foreach (var path in EpiloguePlan.Paths)
            {
                var ogg = Path.Combine(UnityEngine.Application.dataPath, "_AiOn", "Audio", "Music", "Resources", UnityEpilogueFx.MusicFolder, EpiloguePlan.MusicOf(path) + ".ogg");
                Assert.That(File.Exists(ogg), Is.True, ogg);
            }
        }

        [Test]
        public void HoldToSkip_IgnoresPresses_ButSkipStillWorks()
        {
            var (host, ctx, _) = Rig();
            ctx.Cine.HoldToSkip = true;
            var shots = new List<CineShot> { new CineShot { Dur = 5, Cam = new CineCam { P = { new double[] { 0, 2, 0 } }, T = { new double[] { 0, 1, -5 } } } } };
            double t = host.Seconds;
            host.Queue(h => h.PressKey("Space"), () => host.Seconds > t + 1, "space");
            Assert.That(host.Run(async () => { await ctx.Goto("town", "home"); return await ctx.Cine.Play(shots); }), Is.EqualTo("done"));
            t = host.Seconds;
            host.Queue(h => ctx.Cine.Skip(), () => host.Seconds > t + 1, "skip");
            Assert.That(host.Run(() => ctx.Cine.Play(shots)), Is.EqualTo("skipped"));
            ctx.Cine.HoldToSkip = false;
            t = host.Seconds;
            host.Queue(h => h.PressKey("Space"), () => host.Seconds > t + 1, "space");
            Assert.That(host.Run(() => ctx.Cine.Play(shots)), Is.EqualTo("skipped"), "outside the epilogue a press skips as before");
        }
    }
}
