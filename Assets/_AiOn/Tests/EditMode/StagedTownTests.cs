// The staged town stretches (Scripts/Story/TownStaging.cs, called from Evac, Endure and Neighbors):
//   1. every shot is catalogued, and against its level's data it stands over a floor at a person's eye height, clear of
//      the walls, with nothing solid between the eye and what it looks at;
//   2. a chapter played with a host that draws stages (StagingRig's recording fx) records exactly the host calls the same
//      chapter records plain (talks, cards, captions, toasts, events, opens, objectives, in the same order), and the
//      stage was really asked for its shots; for 저시력 only the two staged lines play; played seated (휠체어) no standing
//      stand-in of 정민 is spawned;
//   3. the store visit waits for 102동 주민 to arrive before she poses, and steps out of its held shot for the radio and
//      the rumour anatomy, then comes back on her.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AiOn.Game;
using AiOn.Story;
using AiOn.Story.Testing;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class StagedTownTests : StagingRig
    {
        Func<StoryContext, System.Threading.Tasks.Task> _shelterLife;

        [SetUp]
        public void Quiet()
        {
            _shelterLife = Evac.ShelterLifePart; Evac.ShelterLifePart = null; // its own stream and tests
            PrebunkScene.Enabled = false;
        }

        [TearDown]
        public void PutBack()
        {
            Evac.ShelterLifePart = _shelterLife;
            PrebunkScene.Enabled = true;
        }

        static List<StageShot> TownShots() =>
            typeof(TownStaging).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(StageShot)).Select(f => (StageShot)f.GetValue(null)).ToList();

        // ------------------------------------------------------------------ 1. the shots

        [Test]
        public void EveryTownShot_IsCatalogued_UnderItsChapterAndLevel()
        {
            var shots = TownShots();
            Assert.That(shots.Count, Is.GreaterThanOrEqualTo(20));
            Assert.That(shots.Select(s => s.Id).Distinct().Count(), Is.EqualTo(shots.Count), "one id per shot");
            StageShots.ResetRuntime();
            StageShots.Discover(typeof(Stage).Assembly);
            foreach (var s in shots)
            {
                Assert.That(StageShots.Find(s.Id), Is.SameAs(s), s.Id + ": found by StageShots.Discover (and so by StageQa)");
                Assert.That(s.Id.StartsWith("evac.", StringComparison.Ordinal) || s.Id.StartsWith("endure.", StringComparison.Ordinal), Is.True, s.Id);
                Assert.That(Array.IndexOf(new[] { "apartment", "store", "shelter" }, s.Level) >= 0, Is.True, s.Id + ": level " + s.Level);
                Assert.That(s.Note, Is.Not.Null.And.Not.Empty, s.Id + ": says what it shows");
                Assert.That(StageShots.Clashes, Does.Not.Contain(s.Id));
            }
        }

        sealed class Layout
        {
            public readonly List<(double x0, double x1, double z0, double z1, double y)> Floors = new List<(double, double, double, double, double)>();
            public readonly List<(StageCheck.Box box, bool moving)> Solids = new List<(StageCheck.Box, bool)>();
        }

        static double D(JToken t) => t == null || t.Type == JTokenType.Null ? 0 : (double)t;

        /// <summary>The walkable floors (ramps left out) and the solid boxes of a level; doors ("off" either way) move.</summary>
        static Layout Load(string level)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(FakeStoryHost.ResolveDataDir(), level + "-level.json")));
            var l = new Layout();
            foreach (JObject w in (j["walk"] as JArray) ?? new JArray())
                if (w["ramp"] == null) l.Floors.Add((D(w["x0"]), D(w["x1"]), D(w["z0"]), D(w["z1"]), D(w["y"])));
            foreach (JObject s in (j["solids"] as JArray) ?? new JArray())
                l.Solids.Add((new StageCheck.Box(D(s["x0"]), D(s["x1"]), D(s["y0"]), D(s["y1"]), D(s["z0"]), D(s["z1"])), s["off"] != null));
            return l;
        }

        static double Across(double[] p, StageCheck.Box b)
        {
            double dx = Math.Max(Math.Max(b.X0 - p[0], 0), p[0] - b.X1), dz = Math.Max(Math.Max(b.Z0 - p[2], 0), p[2] - b.Z1);
            return Math.Sqrt(dx * dx + dz * dz);
        }

        [Test]
        public void EveryTownShot_StandsOverAFloor_AtEyeHeight_ClearOfWalls_AndSeesItsTarget()
        {
            var problems = new List<string>();
            foreach (var group in TownShots().GroupBy(s => s.Level))
            {
                var host = new FakeStoryHost();
                var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
                host.Run(() => ctx.Goto(group.Key, null));
                Assert.That(host.Current.FromJson, Is.True, group.Key + ": level data");
                var lay = Load(group.Key);
                foreach (var s in group)
                {
                    if (!StageMath.TryPose(s, id => StageMath.Find(host, id), out var pose, out var why)) { problems.Add($"{s.Id}: {why}"); continue; }
                    double[] e = pose.Eye, t = pose.Target;
                    double d = StageMath.Distance(e, t);
                    if (StageCheck.OddLens(pose.Fov, d)) problems.Add($"{s.Id}: fov {pose.Fov} at {d:0.00} m");
                    double? floor = null;
                    foreach (var f in lay.Floors)
                        if (e[0] >= f.x0 && e[0] <= f.x1 && e[2] >= f.z0 && e[2] <= f.z1 && f.y <= e[1] && (floor == null || f.y > floor)) floor = f.y;
                    if (floor == null) problems.Add($"{s.Id}: the eye {P(e)} is over no floor");
                    else if (e[1] - floor.Value < 1.0 || e[1] - floor.Value > 2.0) problems.Add($"{s.Id}: the eye is {e[1] - floor.Value:0.00} m above its floor (1.0 .. 2.0)");
                    foreach (var (box, moving) in lay.Solids)
                    {
                        if (moving) continue; // doors: open or shut by state
                        if (StageCheck.Inside(e, box)) { problems.Add($"{s.Id}: the eye {P(e)} is inside a solid"); continue; }
                        bool wall = box.Y1 - box.Y0 >= 2.0 && e[1] >= box.Y0 && e[1] <= box.Y1;
                        if (wall && Across(e, box) < 0.4) problems.Add($"{s.Id}: the eye is {Across(e, box):0.00} m from a wall (0.4)");
                        if (StageCheck.Inside(t, box)) continue; // what the target stands in or on
                        if (StageCheck.Blocks(StageCheck.Enters(e, t, box), d)) problems.Add($"{s.Id}: a solid ({box.X0:0.##}..{box.X1:0.##}, {box.Z0:0.##}..{box.Z1:0.##}) hides the target");
                    }
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void ThePlacesBodiesStand_AreOnTheFloorsTheShotsLookAt()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.Run(() => ctx.Goto("apartment", null));
            double[] At(StageRef r) { Assert.That(StageMath.TryResolve(r, id => StageMath.Find(host, id), out var p), Is.True, r.ToString()); return p; }
            var cross = At(TownStaging.CrossingAt);
            Assert.That(cross[1], Is.EqualTo(5.6).Within(1e-9), "on the 3F corridor floor");
            Assert.That(cross[2] >= -1.4 && cross[2] <= -0.5, Is.True, "inside the corridor, clear of both walls: z " + cross[2]);
            var home = At(TownStaging.HomeWay); var stairs = At(TownStaging.OutWay);
            Assert.That(home[0], Is.LessThan(cross[0]), "home is west of the crossing");
            Assert.That(stairs[0], Is.GreaterThan(cross[0]), "the stairs are east of it");
            host.Run(() => ctx.Goto("store", null));
            var nb = At(TownStaging.NeighbourAt);
            Assert.That(nb[1], Is.EqualTo(0).Within(1e-9));
            Assert.That(nb[0] >= -4.6 && nb[0] <= 4.6, Is.True, "inside the shop: x " + nb[0]);
            Assert.That(nb[2] >= -2.2 && nb[2] <= -0.6, Is.True, "between the counter and the shop front: z " + nb[2]);
        }

        // ------------------------------------------------------------------ 2. the same chapter, staged and plain

        static string Detail(object data) => data switch
        {
            TalkOptions o => " | " + o.Role + " | " + string.Join(" / ", o.Lines ?? new List<string>()) + " | "
                + string.Join(",", (o.Choices ?? new List<TalkChoice>()).Select(c => c.Id + (c.Disabled ? "-" : "") + (c.Taken ? "*" : ""))),
            CardOptions o => " | " + o.Kind + " | " + o.Meta + " | " + string.Join(" / ", o.Body ?? new List<string>()) + " | "
                + string.Join(",", (o.Actions ?? new List<CardAction>()).Select(a => a.Id)),
            JToken j => " | " + j.ToString(Formatting.None),
            null => "",
            _ => " | " + data.GetType().Name,
        };

        static List<string> Record(FakeStoryHost h) => h.Log.Select(c => c + Detail(c.Data)).ToList();

        static void Same(List<string> plain, List<string> staged, string what)
        {
            for (int i = 0; i < Math.Min(plain.Count, staged.Count); i++)
                Assert.That(staged[i], Is.EqualTo(plain[i]), $"{what}: host call {i}");
            Assert.That(staged.Count, Is.EqualTo(plain.Count), what + ": host call count");
        }

        static void Fresh(GameState g)
        {
            g.Chapter = "endure"; g.Day = 3; g.Minute = 18 * 60;
            g.Items["water_2l"] = new ItemEntry(6);
            g.Items["canned"] = new ItemEntry(4);
            g.Items["rice_instant"] = new ItemEntry(2);
        }

        static bool IsLabels(TalkOptions o) => o.Choices != null && o.Choices.Any(c => c.Id == "neighbor") && o.Choices.Any(c => c.Id == "official");

        List<string> Crossroads(bool staged, out RecFx fx, string labels, Dictionary<string, string[]> speakers, string[] cards,
            Dictionary<string, JToken[]> opens = null, StorySettings settings = null)
        {
            Stage.ResetStatics();
            fx = null;
            Stage.Provider = null;
            if (staged) { fx = Attach(); fx.LevelNpcs.Add("shelterManager"); }
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7), null, settings);
            Fresh(host.G);
            var queues = speakers.ToDictionary(kv => kv.Key, kv => new Queue<string>(kv.Value));
            host.TalkPolicy = o =>
            {
                if (IsLabels(o)) return labels;
                if (queues.TryGetValue(o.Speaker, out var q) && q.Count > 0) return q.Dequeue();
                return o.Choices.FirstOrDefault(c => !c.Disabled)?.Id;
            };
            host.AnswerCard(cards);
            if (opens != null) foreach (var kv in opens) foreach (var r in kv.Value) host.AnswerOpen(kv.Key, r);
            try { host.Run(() => Evac.Crossroads(ctx)); }
            catch (StoryFail) { /* the fight ending: the log up to it is compared */ }
            return Record(host);
        }

        static bool Asked(RecFx fx, string shot) => fx.Calls.Any(c => c.StartsWith("camera " + shot + " ", StringComparison.Ordinal));

        static readonly Dictionary<string, string[]> StaySpeakers = new Dictionary<string, string[]>
        {
            ["정민"] = new[] { "go" }, ["판단"] = new[] { "handle", "stay" }, ["윤 팀장"] = new[] { "yes" }, ["박영수 소장"] = new[] { "go" },
        };

        [Test]
        public void Crossroads_Stay_RecordsTheSameStaged_AndStagesTheLedgerTheBoardTheCrossingAndTheSmokeNight()
        {
            var plain = Crossroads(false, out _, "rumor", StaySpeakers, new[] { "add", "stay" });
            var staged = Crossroads(true, out var fx, "rumor", StaySpeakers, new[] { "add", "stay" });
            Same(plain, staged, "crossroads stay");
            foreach (var shot in new[] { "evac.cross.ledger", "evac.cross.phone", "evac.cross.board", "evac.cross.manager", "evac.cross.seoyeon", "evac.cross.choice", "evac.smoke.door", "evac.smoke.handle", "evac.smoke.window", "evac.smoke.rounds" })
                Assert.That(Asked(fx, shot), Is.True, shot + "\n" + string.Join("\n", fx.Calls));
            Assert.That(fx.Calls, Has.Some.EqualTo("state seoyeonDoor=open"), "서연's door opens for her shot");
            Assert.That(fx.Calls, Has.Some.StartsWith("spawn jeongmin "), "정민 stands in the corridor with his backpack");
            Assert.That(fx.Calls, Has.Some.EqualTo("jeongmin.prop backpack True"));
            Assert.That(fx.Calls, Has.Some.StartsWith("jeongmin.walk "), "the pick is answered by walking that way");
            Assert.That(fx.Calls.Count(c => c == "end"), Is.GreaterThanOrEqualTo(6), "every moment ends");
            Assert.That(fx.Calls.Last(c => c.StartsWith("state seoyeonDoor", StringComparison.Ordinal)), Does.StartWith("state seoyeonDoor=(back)"), "the door goes back to the story's record");
            Assert.That(Problems(), Is.Empty, string.Join("\n", Problems()));
        }

        [Test]
        public void Crossroads_Move_RecordsTheSameStaged_AndStagesTheShelterReport()
        {
            var speakers = new Dictionary<string, string[]> { ["정민"] = new[] { "go" }, ["대피소 관리자"] = new[] { "precise", "help" } };
            var opens = new Dictionary<string, JToken[]> { ["extinguisher"] = new JToken[] { JObject.Parse("{ sequence: ['shout', 'retreat'] }") } };
            var plain = Crossroads(false, out _, "neighbor", speakers, new[] { "add", "move" }, opens);
            var staged = Crossroads(true, out var fx, "neighbor", speakers, new[] { "add", "move" }, opens);
            Same(plain, staged, "crossroads move");
            Assert.That(Asked(fx, "evac.cross.choice"), Is.True);
            Assert.That(Asked(fx, "evac.shelter.report"), Is.True, string.Join("\n", fx.Calls));
            Assert.That(fx.Calls, Has.Some.EqualTo("npc shelterManager"));
            Assert.That(Problems(), Is.Empty, string.Join("\n", Problems()));
        }

        [Test]
        public void Crossroads_Fight_FailsTheSameWayStaged()
        {
            var speakers = new Dictionary<string, string[]> { ["정민"] = new[] { "go" }, ["판단"] = new[] { "fight" } };
            var plain = Crossroads(false, out _, "rumor", speakers, new[] { "read", "stay" });
            var staged = Crossroads(true, out var fx, "rumor", speakers, new[] { "read", "stay" });
            Same(plain, staged, "crossroads fight");
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"), "the failed moment still ends");
        }

        [Test]
        public void Crossroads_LowVision_RecordsTheSame_AndOnlyTheTwoVoicesPlay()
        {
            var lv = new StorySettings { Profile = "lowvision" };
            var plain = Crossroads(false, out _, "rumor", StaySpeakers, new[] { "add", "stay" }, null, lv);
            var staged = Crossroads(true, out var fx, "rumor", StaySpeakers, new[] { "add", "stay" }, null, lv);
            Same(plain, staged, "crossroads low vision");
            Assert.That(fx.Calls.Where(c => c.StartsWith("camera ", StringComparison.Ordinal)), Is.Empty, "no camera work for 저시력");
            var lines = fx.Calls.Where(c => c.StartsWith("line ", StringComparison.Ordinal) && c != "line off").ToList();
            Assert.That(lines.Count, Is.EqualTo(2), string.Join("\n", lines));
            Assert.That(lines[0], Does.StartWith("line 박영수 소장: 저는 남아서 건물 봐야죠."));
            Assert.That(lines[1], Does.StartWith("line 오서연: 저는 주민센터에 이동 지원을 신청해 뒀어요."));
        }

        [Test]
        public void Crossroads_Seated_RecordsTheSame_WithNoStandingStandInOfJeongmin()
        {
            var seated = new StorySettings { Profile = "wheelchair" };
            var plain = Crossroads(false, out _, "rumor", StaySpeakers, new[] { "add", "stay" }, null, seated);
            var staged = Crossroads(true, out var fx, "rumor", StaySpeakers, new[] { "add", "stay" }, null, seated);
            Same(plain, staged, "crossroads seated");
            Assert.That(Asked(fx, "evac.cross.choice"), Is.True, "the corridor is still shown");
            Assert.That(fx.Calls.Where(c => c.StartsWith("spawn jeongmin ", StringComparison.Ordinal)), Is.Empty, "no standing 정민");
            Assert.That(fx.Calls.Where(c => c.StartsWith("jeongmin.", StringComparison.Ordinal)), Is.Empty);
            Assert.That(Problems(), Is.Empty, string.Join("\n", Problems()));
        }

        [Test]
        public void Crossroads_TheTwoVoices_MoveTheirMouths_AndTheChipsHangBetweenTheTwoWays()
        {
            Crossroads(true, out var fx, "rumor", StaySpeakers, new[] { "add", "stay" });
            int managerLine = fx.Calls.FindIndex(c => c.StartsWith("line 박영수 소장: ", StringComparison.Ordinal));
            int seoyeonLine = fx.Calls.FindIndex(c => c.StartsWith("line 오서연: ", StringComparison.Ordinal));
            Assert.That(managerLine, Is.GreaterThan(0));
            Assert.That(fx.Calls.Take(managerLine).Last(c => c.EndsWith(".anim talk", StringComparison.Ordinal) || c.Contains(".speak ")), Does.StartWith("manager.speak "));
            Assert.That(fx.Calls.Take(seoyeonLine).Last(c => c.Contains(".speak ")), Does.StartWith("seoyeon.speak "));
            Assert.That(fx.Calls, Has.Some.EqualTo("seoyeon.place (9.475, 5.6, -0.4)"), "서연 in her doorway, on the corridor side");
            var chips = _presented.Where(p => p.StartsWith("on - ", StringComparison.Ordinal) && p.EndsWith(" -", StringComparison.Ordinal)).ToList();
            Assert.That(chips, Has.Some.EqualTo("on - (1.825, 7.05, -1) -"), string.Join("\n", _presented));
        }

        [Test]
        public void PhoneMoment_PackedWearsTheBackpack_AndWithoutAPhoneTheWordComesThroughTheFrontDoor()
        {
            var fx = Attach();
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.Run(() => ctx.Goto("apartment", "home"));
            using (TownStaging.PhoneMoment(ctx, true, packed: true)) { }
            Assert.That(Asked(fx, "evac.cross.phone"), Is.True);
            Assert.That(fx.Calls, Has.Some.EqualTo("jeongmin.anim phone"));
            Assert.That(fx.Calls, Has.Some.EqualTo("jeongmin.prop backpack True"), "the pack he has just put on");
            int before = fx.Calls.Count;
            using (TownStaging.PhoneMoment(ctx, false)) { }
            var after = fx.Calls.Skip(before).ToList();
            Assert.That(after, Has.Some.StartsWith("camera evac.cross.memo "), "a voice from the corridor: the front door");
            Assert.That(after.Where(c => c.StartsWith("spawn ", StringComparison.Ordinal)), Is.Empty);
            Assert.That(_presented.Last(p => p.StartsWith("on ", StringComparison.Ordinal)), Does.StartWith("on - "), "the plain plate, not the phone");
            Assert.That(Problems(), Is.Empty, string.Join("\n", Problems()));
        }

        [Test]
        public void TheShelterPlaces_FollowTheFire()
        {
            double[] At(StageRef r) { Assert.That(StageMath.TryResolve(r, _ => null, out var p), Is.True, r.ToString()); return p; }
            var guide = At(TownStaging.GuideAt); var from = At(TownStaging.ReportFrom);
            double fx = Cutscenes.ShelterFire.x, fz = Cutscenes.ShelterFire.z;
            double Dist(double[] a) => Math.Sqrt((a[0] - fx) * (a[0] - fx) + (a[2] - fz) * (a[2] - fz));
            Assert.That(Dist(guide), Is.LessThan(Dist(from)), "the guide stands between 정민 and the burnt corner");
            // the corner is behind the guide as 정민 sees him: the fire, the guide and 정민 nearly in a line
            double ux = guide[0] - from[0], uz = guide[2] - from[2], vx = fx - from[0], vz = fz - from[2];
            double cos = (ux * vx + uz * vz) / Math.Sqrt((ux * ux + uz * uz) * (vx * vx + vz * vz));
            Assert.That(cos, Is.GreaterThan(0.95));
        }

        [Test]
        public void TheTwoStagedLines_AreTheDecisionCardsOwnQuotes()
        {
            var plain = Crossroads(false, out _, "rumor", StaySpeakers, new[] { "add", "stay" });
            var card = plain.Single(c => c.Contains("card: 지금 내 상황"));
            Assert.That(card, Does.Contain("박 소장: \"저는 남아서 건물 봐야죠.\""));
            Assert.That(card, Does.Contain("서연: \"저는 주민센터에 이동 지원을 신청해 뒀어요.\""));
        }

        // ---- the store and the knock

        List<string> Store(bool staged, out RecFx fx, Action<GameState> setup, params string[] answers) => Store(staged, out fx, setup, null, answers);

        List<string> Store(bool staged, out RecFx fx, Action<GameState> setup, Action<FakeStoryHost> opens, params string[] answers)
        {
            Stage.ResetStatics();
            fx = null;
            Stage.Provider = null;
            if (staged) fx = Attach();
            var g = TestSupport.Rules.CreateGame(9);
            g.Chapter = "endure";
            setup?.Invoke(g);
            var host = new FakeStoryHost { Strict = true };
            var ctx = host.CreateContext(TestSupport.Rules, g);
            host.Answer(answers);
            opens?.Invoke(host);
            host.Run(() => ctx.Goto("store", "entry"));
            host.Run(async () =>
            {
                using (var visit = TownStaging.Store(ctx))
                {
                    await visit.Meet();
                    await Neighbors.StoreRumor(ctx, visit);
                    await Neighbors.Barter(ctx, visit);
                    TownStaging.StoreExit(ctx, visit);
                }
            });
            Assert.That(host.PendingTalkAnswers, Is.EqualTo(0), "every scripted answer was asked for");
            return Record(host);
        }

        static void Kit(GameState g)
        {
            g.Items["bars"] = new ItemEntry { Home = 3, Bought = 3 };
            g.Items["flashlight"] = new ItemEntry { Home = 1, Checked = true };
        }

        [Test]
        public void Store_CheckAndTest_RecordsTheSameStaged_WithTheNeighbourAsABody()
        {
            var plain = Store(false, out _, Kit, "rumor", "check", "tell", "test", "small");
            var staged = Store(true, out var fx, Kit, "rumor", "check", "tell", "test", "small");
            Same(plain, staged, "store check + test");
            foreach (var shot in new[] { "endure.store.counter", "endure.store.neighbour", "endure.store.close", "endure.store.test", "endure.store.exit" })
                Assert.That(Asked(fx, shot), Is.True, shot + "\n" + string.Join("\n", fx.Calls));
            Assert.That(fx.Calls, Has.Some.StartsWith("spawn crowd2 "), "102동 주민 has a body");
            Assert.That(fx.Calls, Has.Some.EqualTo("crowd2.anim phone"), "she shows the post on her phone");
            Assert.That(fx.Calls, Has.Some.EqualTo("crowd2.anim point"), "she points at the pack");
            Assert.That(fx.Calls, Has.Some.EqualTo("jeongmin.clip pickup"), "정민 takes the pack into his flashlight");
            var beam = fx.Calls.Where(c => c.StartsWith("light1 ", StringComparison.Ordinal)).ToList();
            Assert.That(beam.Count, Is.EqualTo(2), "the beam comes on, then yellows");
            Assert.That(beam[0], Does.Contain("#ffe7b0"));
            Assert.That(beam[1], Does.Contain("#d9a650"));
            Assert.That(_presented, Has.Some.StartsWith("on phone "), "the post and the board photo are drawn as her phone");
            Assert.That(_presented.Last(), Is.EqualTo("off"));
            Assert.That(Problems(), Is.Empty, string.Join("\n", Problems()));
        }

        [Test]
        public void Store_TheNeighbourArrives_BeforeShePosesWithHerPhone()
        {
            Store(true, out var fx, Kit, "rumor", "check", "tell", "test", "small");
            int walk = fx.Calls.FindIndex(c => c.StartsWith("crowd2.walk ", StringComparison.Ordinal));
            int phone = fx.Calls.IndexOf("crowd2.anim phone");
            Assert.That(walk, Is.GreaterThanOrEqualTo(0), "she walks in from the door");
            Assert.That(phone, Is.GreaterThan(walk), "the phone comes up after the walk (a walk's end sets her idle)");
            Assert.That(fx.Calls.Skip(walk).Take(phone - walk), Has.Some.EqualTo("wait 1.8"), "the walk is waited for, at most 1.8 s");
        }

        [Test]
        public void Store_StepsOutOfTheHeldShot_ForTheRadioAndTheAnatomy_ThenComesBackOnHer()
        {
            void Radio(GameState g) { Kit(g); g.Items["radio"] = new ItemEntry { Home = 1, Checked = true, Charge = 80 }; }
            void Opens(FakeStoryHost h) => h.AnswerOpen("radio", new JObject { ["official"] = true, ["noted"] = new JArray() });
            var plain = Store(false, out _, Radio, Opens, "rumor", "check", "tell", "test", "small");
            var staged = Store(true, out var fx, Radio, Opens, "rumor", "check", "tell", "test", "small");
            Same(plain, staged, "store with a radio");
            Assert.That(plain.Any(c => c.Contains("재난방송")), Is.True, "the official line came from the radio");
            // the note and the rumour, out for the radio, back on her; out for the anatomy, back for the barter and the exit
            Assert.That(fx.Calls.Count(c => c.StartsWith("begin ", StringComparison.Ordinal)), Is.EqualTo(3), string.Join("\n", fx.Calls));
            Assert.That(fx.Calls.Count(c => c == "end"), Is.EqualTo(3));
            Assert.That(fx.Calls.Count(c => c.StartsWith("spawn crowd2 ", StringComparison.Ordinal)), Is.EqualTo(3), "she stands at the counter again each time");
            Assert.That(fx.Calls.Count(c => c.StartsWith("crowd2.walk ", StringComparison.Ordinal)), Is.EqualTo(1), "she walks in once");
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"));
            Assert.That(Problems(), Is.Empty, string.Join("\n", Problems()));
        }

        [Test]
        public void Store_SpreadAndTake_RecordsTheSameStaged()
        {
            var plain = Store(false, out _, Kit, "official", "spread", "fix", "take");
            var staged = Store(true, out var fx, Kit, "official", "spread", "fix", "take");
            Same(plain, staged, "store spread + take");
            Assert.That(Asked(fx, "endure.store.test"), Is.False, "no test, no test shot");
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"));
        }

        [Test]
        public void Neighbors_PlayPlain_WithoutABody()
        {
            // called on their own (as the original tests do), the scenes stage nothing and still run
            var fx = Attach();
            var g = TestSupport.Rules.CreateGame(9); g.Chapter = "endure"; Kit(g);
            var host = new FakeStoryHost { Strict = true };
            var ctx = host.CreateContext(TestSupport.Rules, g);
            host.Answer("rumor", "check", "tell", "test", "small");
            host.Run(() => ctx.Goto("store", "entry"));
            host.Run(async () => { await Neighbors.StoreRumor(ctx); await Neighbors.Barter(ctx); });
            Assert.That(fx.Calls.Where(c => c.StartsWith("camera ", StringComparison.Ordinal)), Is.Empty, "no hold of their own: no camera");
            Assert.That(fx.Calls.Where(c => c.StartsWith("spawn ", StringComparison.Ordinal)), Is.Empty);
            Assert.That(host.PendingTalkAnswers, Is.EqualTo(0));
        }

        [Test]
        public void Knock_RecordsTheSameStaged_OnTheFrontDoor()
        {
            List<string> Run(bool staged, out RecFx fx)
            {
                Stage.ResetStatics();
                fx = null;
                Stage.Provider = null;
                if (staged) fx = Attach();
                var g = TestSupport.Rules.CreateGame(9); g.Items["water_500"] = new ItemEntry(2);
                var host = new FakeStoryHost { Strict = true };
                var ctx = host.CreateContext(TestSupport.Rules, g);
                host.Answer("give");
                host.Run(() => ctx.Goto("apartment", "home"));
                host.Run(() => Neighbors.Knock(ctx));
                return Record(host);
            }
            var plain = Run(false, out _);
            var staged = Run(true, out var rec);
            Same(plain, staged, "knock");
            Assert.That(Asked(rec, "evac.smoke.door"), Is.True);
            Assert.That(Asked(rec, "evac.smoke.handle"), Is.True, "the door opens a little for the water");
            Assert.That(rec.Calls.Last(), Is.EqualTo("end"));
        }
    }
}
