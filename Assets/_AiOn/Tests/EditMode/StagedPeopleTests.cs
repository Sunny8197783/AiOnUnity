// The four read-and-choose stretches staged by stream "scenes-people" (Scripts/Story/StagedPeople/*): the prologue's five
// signals and 윤 팀장, 3장's group chat / intercom courier / object on the lawn, 304호 어르신 at her door, and meeting the
// three neighbours.
//   1. The same playthrough records exactly the same host log whether staging is off (FakeStoryHost alone) or drawn by
//      a host that stages (StagingRig's recording IStageFx): no talk, card, toast, caption, event, objective, open,
//      state or spawn moves, appears or disappears.
//   2. On a staging host every one of these shots really resolves against the level data and is held.
//   3. Every shot is registered, and its eye stands at human height, clear of walls, 1.5 to 4 m from what it looks at,
//      with no wall of the level between the eye and the target.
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
    public class StagedPeopleTests : StagingRig
    {
        Func<StoryContext, System.Threading.Tasks.Task> _twentyTwo;
        [SetUp] public void WithoutTheInterlude() { _twentyTwo = Prep.TwentyTwoPart; Prep.TwentyTwoPart = null; }
        [TearDown] public void PutTheInterludeBack() => Prep.TwentyTwoPart = _twentyTwo;

        static IEnumerable<StageShot> AllShots =>
            PrologueStaging.Shots.Concat(MountainStaging.Shots).Concat(ElderPovStaging.Shots).Concat(NeighbourStaging.Shots);

        /// <summary>A staging host that also lends the office, lobby and store NPCs. Starts with an empty problem log.</summary>
        static RecFx Stager()
        {
            var fx = Attach();
            foreach (var n in new[] { "coworker", "clerk", "elder" }) fx.LevelNpcs.Add(n);
            lock (Stage.Problems) Stage.Problems.Clear();
            return fx;
        }

        static void SameLog(List<string> plain, List<string> staged, string what)
        {
            for (int i = 0; i < Math.Min(plain.Count, staged.Count); i++)
                if (plain[i] != staged[i]) Assert.Fail($"{what}: host call {i} differs\n  plain  {plain[i]}\n  staged {staged[i]}");
            Assert.That(staged.Count, Is.EqualTo(plain.Count), what + ": number of host calls");
        }

        static void Held(RecFx fx, params string[] shots)
        {
            foreach (var id in shots)
                Assert.That(fx.Calls.Any(c => c.StartsWith("camera " + id + " ", StringComparison.Ordinal)), Is.True,
                    $"shot {id} was held (camera calls: {string.Join(" | ", fx.Calls.Where(c => c.StartsWith("camera ")).Distinct())})");
        }

        // What this stream stages: its shot ids, the level refs it places things by, and the NPCs it borrows. Problems from
        // other streams' staged code on the same chapter (TownStaging, RumorScene, ...) are theirs to answer for.
        static readonly string[] OurShots = { "prologue.", "mountain.", "elderpov.", "prep.meet." };
        static readonly string[] OurRefs =
            { "desk", "spawn:desk", "homeWindow", "homeExitDoor", "homeRadio", "seoyeonDoor", "managerWindow", "storeCounter", "npc:coworker", "npc:seoyeon", "npc:manager", "npc:clerk" };
        static readonly string[] OurNpcs = { "npc coworker:", "npc seoyeon:", "npc manager:", "npc clerk:" };

        /// <summary>A problem this stream caused: one of its shots, a place by one of its refs, or an NPC it borrows.</summary>
        static bool Ours(string p) =>
            OurShots.Any(s => p.StartsWith("shot " + s, StringComparison.Ordinal))
            || OurNpcs.Any(n => p.StartsWith(n, StringComparison.Ordinal))
            || OurRefs.Any(r => p.EndsWith("not found: " + r, StringComparison.Ordinal) || p.Contains("not found: " + r + " "));

        static void NoProblemWithOurShots()
        {
            var bad = Problems().Where(Ours).ToList();
            Assert.That(bad, Is.Empty, "staging problems: " + string.Join(" | ", bad));
        }

        [Test]
        public void OurProblemFilter_TakesOursAndLeavesOthers()
        {
            Assert.That(Ours("shot mountain.chat: the place homeWindow is not found"), Is.True);
            Assert.That(Ours("actor crowd4: place not found: desk world(-1.15, 0, 0.7)"), Is.True);
            Assert.That(Ours("present desk: anchor not found: npc:coworker world(0, 1.2, 0)"), Is.True);
            Assert.That(Ours("npc clerk: not in this level"), Is.True);
            Assert.That(Ours("actor jeongmin: place not found: homeDesk world(-0.4, 0, 0.25)"), Is.False, "another stream's ref");
            Assert.That(Ours("shot evac.cross.manager: not found"), Is.False, "another stream's shot");
            Assert.That(Ours("npc shelterManager: not in this level"), Is.False);
        }

        // ------------------------------------------------------------------ prologue (the PrepGolden script)

        static JObject _golden;
        static JObject Golden => _golden ??= JObject.Parse(TestSupport.Fixture("story-prep-golden.json"));

        /// <summary>One fixture case of PrepGoldenTests, played the same way.</summary>
        static FakeStoryHost PlayGolden(string name, StorySettings settings = null)
        {
            var c = (JObject)Golden[name]["script"];
            var host = new FakeStoryHost();
            var rules = TestSupport.Rules;
            var g = rules.CreateGame((long)c["seed"]);
            if (c["setup"] is JObject setup)
            {
                if (setup["toured"] != null && (bool)setup["toured"]) g.SetKnow("toured", true);
                if (setup["soldOutEarly"] is JArray se) g.Cond.SoldOut.Early = se.ToObject<List<string>>();
                if (setup["soldOutLate"] is JArray sl) g.Cond.SoldOut.Late = sl.ToObject<List<string>>();
                if (setup["clock"] is JArray ck) { g.Day = (int)ck[0]; g.Minute = (int)ck[1]; }
            }
            var ctx = host.CreateContext(rules, g, null, settings);
            foreach (JObject r in (c["talk"] as JArray) ?? new JArray())
            {
                string speaker = (string)r["speaker"], offers = (string)r["offers"], answer = (string)r["answer"];
                host.AnswerWhen(o => o.Speaker == speaker && (offers == null || o.Choices.Any(x => x.Id == offers)), answer);
            }
            foreach (var kv in (c["open"] as JObject ?? new JObject()).Properties())
                foreach (var a in (JArray)kv.Value) host.AnswerOpen(kv.Name, a.DeepClone());
            foreach (var s in ((JArray)c["steps"]).Select(x => (string)x))
            {
                if (s == "frame") host.Queue(h => h.RunFrame(), () => ctx.Roaming && host.ControlsEnabled, "frame");
                else host.QueuePress(s);
            }
            if ((string)c["chapter"] == "prologue") host.Run(() => Prologue.Run(ctx)); else host.Run(() => Prep.Run(ctx));
            Assert.That(host.PendingSteps, Is.EqualTo(0), "steps left");
            return host;
        }

        [TestCase("prologue_right")]
        [TestCase("prologue_facts")]
        public void Prologue_StagedSignals_RecordTheSameAsPlain(string name)
        {
            var plain = Lines(PlayGolden(name));
            var fx = Stager();
            var staged = Lines(PlayGolden(name));
            SameLog(plain, staged, name);
            Held(fx, "prologue.signal.cancel", "prologue.signal.partner", "prologue.signal.cause", "prologue.signal.water", "prologue.signal.embassy", "prologue.lead");
            Assert.That(fx.Calls, Has.Some.StartsWith("spawn crowd4 "), "the colleague by the desk");
            Assert.That(fx.Calls, Has.Some.StartsWith("spawn jeongmin "), "정민 on the call, and his shoulder in 윤 팀장's shot");
            Assert.That(fx.Calls, Has.Some.EqualTo("npc coworker"), "윤 팀장 borrowed for his moment");
            Assert.That(fx.Calls.Where(c => c.StartsWith("coworker.anim ", StringComparison.Ordinal)), Is.Empty, "윤 팀장 stays in his chair (no standing clip)");
            int gone = fx.Calls.IndexOf("crowd4.remove"), nextCut = fx.Calls.IndexOf(fx.Calls.First(c => c.StartsWith("camera prologue.signal.water ", StringComparison.Ordinal)));
            Assert.That(gone, Is.GreaterThan(nextCut), "the colleague is taken away after the camera has cut to the next signal, not in front of it");
            Assert.That(_presented.Count(p => p.StartsWith("on desk ")), Is.EqualTo(Prologue.Signals.Count), "five label chip sets with the desk skin");
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"), "everything put back");
            NoProblemWithOurShots();
        }

        [Test]
        public void Prologue_EverySignal_HasAShotAnAnchorAndASide()
        {
            foreach (var s in Prologue.Signals)
            {
                Assert.That(PrologueStaging.ShotOf(s.Id), Is.Not.Null, s.Id);
                Assert.That(PrologueStaging.AnchorOf(s.Id), Is.Not.Null, s.Id);
                Assert.That(PrologueStaging.SideOf(s.Id), Is.EqualTo("left").Or.EqualTo("right"), s.Id);
                Assert.That(PrologueStaging.ShotOf(s.Id).Id, Is.EqualTo("prologue.signal." + s.Id));
            }
            Assert.That(PrologueStaging.ShotOf("nope"), Is.Null);
        }

        // ------------------------------------------------------------------ the neighbours (prep_a meets all three)

        [Test]
        public void Neighbours_StagedMeetings_RecordTheSameAsPlain()
        {
            var plain = Lines(PlayGolden("prep_a"));
            var fx = Stager();
            var staged = Lines(PlayGolden("prep_a"));
            SameLog(plain, staged, "prep_a");
            Held(fx, "prep.meet.seoyeon", "prep.meet.manager", "prep.meet.clerk");
            Assert.That(fx.Calls, Has.Some.EqualTo("npc seoyeon").And.Some.EqualTo("npc manager").And.Some.EqualTo("npc clerk"));
            Assert.That(fx.Calls, Has.Some.EqualTo("seoyeon.anim wave").And.Some.EqualTo("manager.anim wave").And.Some.EqualTo("clerk.anim wave"), "each greets with a gesture");
            Assert.That(fx.Calls, Has.Some.EqualTo("manager.place (8.6, 0, -4.6)"), "박 소장 steps out to the lobby side of his window, where the lobby can see him");
            NoProblemWithOurShots();
        }

        // ------------------------------------------------------------------ 3장 at home

        static (FakeStoryHost host, StoryContext ctx) MountainRig(StorySettings settings = null)
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7), null, settings);
            host.G.Chapter = "endure";
            host.G.Day = 1; host.G.Minute = 9 * 60 + 25;
            return (host, ctx);
        }

        /// <summary>MountainSceneTests' day: the traces noted, then D+2 with the given answers.</summary>
        static FakeStoryHost PlayMountain(string[] answers, StorySettings settings = null, Action<GameState> setup = null)
        {
            var (host, ctx) = MountainRig(settings);
            setup?.Invoke(host.G);
            host.Answer("note");
            host.Run(() => MountainScene.Traces(ctx));
            host.Answer(answers);
            host.AnswerOpen(MountainScene.Screen, MountainSceneTests.Sighting(new JObject { ["noted"] = true, ["seenMinute"] = 9 * 60 + 25 }));
            host.QueuePresses(MountainSceneTests.DayPoints);
            host.Run(() => MountainScene.Run(ctx));
            return host;
        }

        static readonly string[] Careful = { "rumor", "check", "tell", "ask", "office", "shout", "1338" };
        static readonly string[] Hasty = { "official", "go", "silent", "open", "go", "photo", "shout", "office" };

        [Test]
        public void Mountain_Careful_StagedDay_RecordsTheSameAsPlain_AndSpawnsNobody()
        {
            var plain = PlayMountain(Careful);
            var fx = Stager();
            var host = PlayMountain(Careful);
            SameLog(Lines(plain), Lines(host), "careful day");
            Held(fx, "mountain.chat", "mountain.intercom", "mountain.window");
            Assert.That(host.Calls("spawnPerson"), Is.Empty, "nobody comes on screen: 정민's stand-in is the stage's own");
            Assert.That(_presented, Has.Some.StartsWith("on phone ").And.Some.StartsWith("on intercom "));
            bool radioSpoke = host.Talks.Any(t => t.Speaker == "재난방송");
            Assert.That(fx.Calls.Any(c => c.StartsWith("camera mountain.radio ", StringComparison.Ordinal)), Is.EqualTo(radioSpoke),
                "the radio is shown only when the word comes from it (otherwise it is the building's announcement)");
            Assert.That(fx.Calls, Has.None.StartsWith("spawn crowd17 "), "the door stayed shut: no courier at it");
            NoProblemWithOurShots();
        }

        [Test]
        public void Mountain_WithAWorkingRadio_TheOfficialWordCutsToTheRadio()
        {
            void Radio(GameState g) => g.Items["radio"] = new ItemEntry(1) { Checked = true, Charge = 100 };
            var plain = PlayMountain(Careful, null, Radio);
            var fx = Stager();
            var host = PlayMountain(Careful, null, Radio);
            SameLog(Lines(plain), Lines(host), "careful day, radio");
            Assert.That(host.Talks.Any(t => t.Speaker == "재난방송"), Is.True, "the radio speaks");
            Held(fx, "mountain.radio");
            NoProblemWithOurShots();
        }

        [Test]
        public void Mountain_RumourHold_FollowsThePhone_AndTheRadio()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            using (var m = MountainStaging.Rumour(ctx, false))
            using (MountainStaging.OfficialWord(ctx, true, m)) { }
            var cams = fx.Calls.Where(c => c.StartsWith("camera ", StringComparison.Ordinal)).Select(c => c.Split(' ')[1]).ToList();
            Assert.That(cams, Is.EqualTo(new[] { "mountain.door", "mountain.radio", "mountain.door" }), "the dead phone: a voice at the door; the radio, then back to the door");
            Assert.That(fx.Calls, Has.None.StartsWith("spawn jeongmin "), "no phone in hand when it is dead");

            fx.Calls.Clear();
            using (MountainStaging.Rumour(ctx, true))
            using (MountainStaging.OfficialWord(ctx, false)) { }
            cams = fx.Calls.Where(c => c.StartsWith("camera ", StringComparison.Ordinal)).Select(c => c.Split(' ')[1]).ToList();
            Assert.That(cams, Is.EqualTo(new[] { "mountain.chat" }), "no radio that does not work: the camera stays on 정민");
            Assert.That(fx.Calls, Has.Some.StartsWith("spawn jeongmin ").And.Some.EqualTo("jeongmin.prop phone True"));
            Assert.That(_presented.Where(x => x.StartsWith("on ", StringComparison.Ordinal)), Has.None.StartsWith("on phone "), "his judgement is not drawn as a chat message");
            Assert.That(Problems(), Is.Empty);
        }

        [Test]
        public void Mountain_Hasty_StagedDay_RecordsTheSameAsPlain()
        {
            var plain = PlayMountain(Hasty);
            var fx = Stager();
            var host = PlayMountain(Hasty);
            SameLog(Lines(plain), Lines(host), "hasty day");
            Held(fx, "mountain.chat", "mountain.door", "mountain.intercom", "mountain.courier", "mountain.window");
            Assert.That(host.Calls("spawnPerson"), Is.Empty, "the courier is the stage's own body, not the engine's");
            Assert.That(fx.Calls, Has.Some.StartsWith("spawn crowd17 ").And.Some.EqualTo("crowd17.prop backpack True"), "the courier at the open door");
            int door = fx.Calls.FindIndex(c => c.StartsWith("camera mountain.door ", StringComparison.Ordinal));
            Assert.That(fx.Calls.Skip(door + 1).TakeWhile(c => !c.StartsWith("end", StringComparison.Ordinal)).Any(c => c.StartsWith("camera mountain.chat ", StringComparison.Ordinal)), Is.False,
                "서연 at the door: the hold ends from the door, with no cut back to the living room first");
            NoProblemWithOurShots();
        }

        [Test]
        public void Mountain_ReduceMotionAndLowVision_RecordTheSameAsPlain()
        {
            foreach (var settings in new[] { new StorySettings { ReduceMotion = true }, new StorySettings { Profile = "lowvision" } })
            {
                Stage.Provider = null;
                var plain = PlayMountain(Careful, settings);
                var fx = Stager();
                var host = PlayMountain(Careful, settings);
                SameLog(Lines(plain), Lines(host), settings.Profile ?? "reduce motion");
                if (settings.ReduceMotion) Assert.That(fx.Calls.Where(c => c.StartsWith("camera ")).All(c => c.Split(' ')[2] == "blend=0"), Is.True, "reduce motion: cuts only");
                else Assert.That(fx.Calls.Any(c => c.StartsWith("camera ")), Is.False, "low vision: no held camera");
            }
        }

        // ------------------------------------------------------------------ 304호 어르신

        static readonly (double x, double z, double y)[] Descent =
            { (5.0, 0.8, 5.6), (4.15, 2.6, 4.92), (4.15, 4.2, 4.2), (5.85, 0.9, 2.8), (4.15, 4.2, 1.4), (5.85, 0.9, 0) };

        static FakeStoryHost PlayElder(string pick, Action<GameState> setup, Action<FakeStoryHost> answers, StorySettings settings = null)
        {
            var host = new FakeStoryHost();
            var g = TestSupport.Rules.CreateGame(11);
            g.Chapter = "dday"; g.Day = 0; g.Minute = DDay.Alert + 14;
            g.SetKnow("elderPick", pick);
            setup?.Invoke(g);
            var ctx = host.CreateContext(TestSupport.Rules, g, null, settings);
            ctx.SetPlayer = p => host.SetPlayerPreset(p);
            ctx.Power = false;
            ctx.SetLevelState("apartment", "power", "off");
            ctx.SetLevelState("apartment", "elder304", "shelter");
            answers?.Invoke(host);
            foreach (var (x, z, y) in Descent)
                host.Queue(h => { h.MoveTo(x, z, y); h.RunFrame(); }, () => ctx.Roaming && host.ControlsEnabled && host.LevelId == "apartment" && host.PlayerPreset == "elder", "descent");
            host.Run(async () =>
            {
                await ctx.Goto("shelter", "spot");
                await ElderPovScene.Run(ctx);
            });
            return host;
        }

        [Test]
        public void ElderPov_ManagerWaited_StagedDoor_RecordsTheSameAsPlain()
        {
            void Answers(FakeStoryHost h) => h.AnswerWhen(o => o.Speaker == ElderPovScene.Inner && o.Choices != null && o.Choices.Any(c => c.Id == "wait"), "wait");
            var plain = PlayElder("manager", g => g.SetKnow("elderTold", true), Answers);
            var fx = Stager();
            var host = PlayElder("manager", g => g.SetKnow("elderTold", true), Answers);
            SameLog(Lines(plain), Lines(host), "manager, waited");
            Held(fx, "elderpov.doorway", "elderpov.hands", "elderpov.her", "elderpov.jeongmin", "elderpov.corridor", "elderpov.manager");
            Assert.That(fx.Calls, Has.Some.EqualTo("hidePlayer False"), "she is the player: her body stays on screen");
            Assert.That(fx.Calls, Has.None.EqualTo("hidePlayer True"));
            Assert.That(_presented, Has.Some.StartsWith("on - (" + N(ElderPovScene.CandleAt.X) + ", " + N(ElderPovScene.CandleAt.Y) + ", "), "her candle choice sits beside the candle");
            Assert.That(_presented, Has.Some.EqualTo("on - " + P(ElderPovScene.Door.X - 2.6, ElderPovScene.Door.Y + 1.2, ElderPovScene.Door.Z - 0.15) + " right"), "wait or go sits beside the corridor to the stairs");
            NoProblemWithOurShots();
        }

        [TestCase("help", null)]
        [TestCase("go", null)]
        [TestCase("go", "lowvision")]
        [TestCase("help", "wheelchair")]
        public void ElderPov_OtherWays_RecordTheSameAsPlain(string pick, string profile)
        {
            void Answers(FakeStoryHost h) => h.AnswerWhen(o => o.Choices != null && o.Choices.Any(c => c.Id == "leave"), "leave");
            StorySettings S() => profile == null ? null : new StorySettings { Profile = profile };
            var plain = PlayElder(pick, null, Answers, S());
            Stager();
            var host = PlayElder(pick, null, Answers, S());
            SameLog(Lines(plain), Lines(host), pick + " " + (profile ?? ""));
        }

        // ------------------------------------------------------------------ the shots themselves

        [Test]
        public void EveryShot_IsRegistered_Unique_AndForItsScenesLevel()
        {
            StageShots.ResetRuntime();
            StageShots.Discover(typeof(PrologueStaging).Assembly);
            var ids = AllShots.Select(s => s.Id).ToList();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), "ids are unique");
            foreach (var s in AllShots)
            {
                Assert.That(StageShots.Find(s.Id), Is.SameAs(s), s.Id + " registered");
                Assert.That(StageShots.Levels, Does.Contain(s.Level), s.Id);
                Assert.That(string.IsNullOrEmpty(s.Note), Is.False, s.Id + " says what it shows");
            }
            Assert.That(StageShots.Clashes.Where(c => ids.Contains(c)), Is.Empty, "no other stream registered one of these ids");
            Assert.That(PrologueStaging.Shots.All(s => s.Level == "office"), Is.True);
            Assert.That(MountainStaging.Shots.Concat(ElderPovStaging.Shots).All(s => s.Level == "apartment"), Is.True);
            Assert.That(ElderPovStaging.Shots.All(s => s.ShowPlayer), Is.True, "her body stays on screen");
        }

        /// <summary>A level's points, NPCs, spawns, floors and solids, read from its json as the hosts read it.</summary>
        sealed class Geo
        {
            readonly Dictionary<string, StageFrame> _points = new(), _npcs = new(), _spawns = new();
            public readonly List<(double x0, double x1, double z0, double z1, double y)> Floors = new();
            public readonly List<(StageCheck.Box box, bool wall)> Solids = new();
            public readonly List<(string axis, double c, double a, double b, double y)> Doors = new();

            public static Geo Load(string level)
            {
                var j = JObject.Parse(File.ReadAllText(Path.Combine(FakeStoryHost.ResolveDataDir(), level + "-level.json")));
                var geo = new Geo();
                double N(JToken t) => t == null || t.Type == JTokenType.Null ? 0 : (double)t;
                foreach (JObject p in (JArray)j["points"]) if (!geo._points.ContainsKey((string)p["id"])) geo._points[(string)p["id"]] = new StageFrame(N(p["x"]), N(p["y"]), N(p["z"]));
                foreach (var kv in ((JObject)j["npcs"]).Properties()) geo._npcs[kv.Name] = new StageFrame(N(kv.Value["x"]), N(kv.Value["y"]), N(kv.Value["z"]), N(kv.Value["yaw"]));
                foreach (var kv in ((JObject)j["spawns"]).Properties()) geo._spawns[kv.Name] = new StageFrame(N(kv.Value["x"]), N(kv.Value["y"]), N(kv.Value["z"]), N(kv.Value["yaw"]));
                foreach (JObject w in (JArray)j["walk"]) if (w["y"] != null) geo.Floors.Add((N(w["x0"]), N(w["x1"]), N(w["z0"]), N(w["z1"]), N(w["y"])));
                if (j["doors"] is JArray doors)
                    foreach (JObject d in doors) geo.Doors.Add(((string)d["axis"], N(d["c"]), N(d["a"]), N(d["b"]), N(d["y"])));
                foreach (JObject s in (JArray)j["solids"])
                {
                    if (s["off"] != null && (bool)s["off"]) continue;
                    var b = new StageCheck.Box(N(s["x0"]), N(s["x1"]), N(s["y0"]), N(s["y1"]), N(s["z0"]), N(s["z1"]));
                    if (!b.IsEmpty) geo.Solids.Add((b, N(s["y1"]) - N(s["y0"]) >= 2.0));
                }
                return geo;
            }

            public StageFrame? Find(string id)
            {
                string kind = null, name = id;
                int i = id.IndexOf(':');
                if (i > 0) { kind = id.Substring(0, i); name = id.Substring(i + 1); }
                if ((kind == null || kind == "point") && _points.TryGetValue(name, out var p)) return p;
                if ((kind == null || kind == "npc") && _npcs.TryGetValue(name, out var n)) return n;
                if ((kind == null || kind == "spawn") && _spawns.TryGetValue(name, out var s)) return s;
                return null;
            }

            /// <summary>
            /// An invisible block standing in a doorway (the layout keeps one in a door that the player may not walk
            /// through, open or not): it has no picture, so a camera looking through the open door sees past it.
            /// </summary>
            public bool InDoorway(StageCheck.Box b)
            {
                foreach (var d in Doors)
                {
                    double lo = Math.Min(d.a, d.b) - 0.05, hi = Math.Max(d.a, d.b) + 0.05;
                    bool along = d.axis == "z" ? b.X0 >= lo && b.X1 <= hi && b.Z0 >= d.c - 0.45 && b.Z1 <= d.c + 0.45
                                               : b.Z0 >= lo && b.Z1 <= hi && b.X0 >= d.c - 0.45 && b.X1 <= d.c + 0.45;
                    if (along && b.Y0 >= d.y - 0.05) return true;
                }
                return false;
            }

            /// <summary>The floor under a point: the highest walkable floor at or below it.</summary>
            public double? FloorUnder(double[] p)
            {
                double? best = null;
                foreach (var f in Floors)
                    if (p[0] >= f.x0 && p[0] <= f.x1 && p[2] >= f.z0 && p[2] <= f.z1 && f.y <= p[1] + 0.01 && (best == null || f.y > best)) best = f.y;
                return best;
            }
        }

        /// <summary>
        /// Shots that look through a door the scene has open: 303's (the shot Needs seoyeonDoor=open) and 302's (the
        /// courier moment stands 정민 inside the front door's auto radius, so it swings open).
        /// </summary>
        static readonly HashSet<string> ThroughAnOpenDoor = new() { "prep.meet.seoyeon", "mountain.courier" };

        [Test]
        public void EveryShot_StandsAtHumanHeight_ClearOfWalls_AndAtTalkingDistance()
        {
            var geos = new Dictionary<string, Geo>();
            var faults = new List<string>();
            foreach (var shot in AllShots)
            {
                if (!geos.TryGetValue(shot.Level, out var geo)) geos[shot.Level] = geo = Geo.Load(shot.Level);
                if (!StageMath.TryPose(shot, geo.Find, out var pose, out var why)) { faults.Add($"{shot.Id}: {why}"); continue; }
                var eye = pose.Eye;
                var floor = geo.FloorUnder(eye);
                if (floor == null) { faults.Add($"{shot.Id}: no floor under the eye {P(eye)}"); continue; }
                double height = eye[1] - floor.Value;
                if (height < 1.2 || height > 1.9) faults.Add($"{shot.Id}: eye {N(height)} m above the floor");
                double far = StageMath.Distance(eye, pose.Target);
                if (far < 1.5 || far > 4.0) faults.Add($"{shot.Id}: target {N(far)} m away");
                if (StageCheck.OddLens(pose.Fov, far)) faults.Add($"{shot.Id}: odd lens {N(pose.Fov)}");
                foreach (var (box, wall) in geo.Solids)
                {
                    if (StageCheck.Inside(eye, box, wall ? 0.4 : StageCheck.LensRoom))
                        faults.Add($"{shot.Id}: eye {P(eye)} within {(wall ? "0.4 m of a wall" : "a solid")} ({N(box.X0)}..{N(box.X1)}, {N(box.Z0)}..{N(box.Z1)})");
                    // a wall between the eye and what it looks at hides it (low solids, desks and counters, are what
                    // the subject sits at or stands behind: a camera above them sees over them)
                    if (wall && !(ThroughAnOpenDoor.Contains(shot.Id) && geo.InDoorway(box)) && StageCheck.Blocks(StageCheck.Enters(eye, pose.Target, box), far))
                        faults.Add($"{shot.Id}: a wall ({N(box.X0)}..{N(box.X1)}, {N(box.Y0)}..{N(box.Y1)}, {N(box.Z0)}..{N(box.Z1)}) hides the target {P(pose.Target)}");
                }
            }
            Assert.That(faults, Is.Empty, string.Join("\n", faults));
        }

        [Test]
        public void UnderFakeStoryHost_TheHelpersAreHarmlessDummies()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(3));
            host.Run(() => ctx.Goto("office", "desk"));
            int before = host.Log.Count;
            using (var desk = PrologueStaging.Desk(ctx))
            {
                var beat = desk.Signal("cause");
                Assert.That(beat.IsCompleted, Is.True, "no frame is waited");
                Assert.That(beat.Result.React(true).IsCompleted && beat.Result.React(false).IsCompleted, Is.True);
                beat.Result.Dispose(); beat.Result.Dispose();
                PrologueStaging.Signal(ctx, "water").Result.Dispose();
            }
            using (var lead = PrologueStaging.Leader(ctx)) { Assert.That(lead.React("war").IsCompleted, Is.True); lead.Talk(); }
            using (var r = MountainStaging.Rumour(ctx, true)) using (MountainStaging.OfficialWord(ctx, true, r)) using (MountainStaging.OfficialWord(ctx, false)) using (MountainStaging.ChatReply(ctx)) using (MountainStaging.ThroughTheDoor(ctx)) { }
            using (MountainStaging.Courier(ctx)) { Assert.That(MountainStaging.CourierPick(ctx, "open").IsCompleted, Is.True); MountainStaging.CourierAtTheDoor(ctx); }
            using (MountainStaging.Lawn(ctx)) Assert.That(MountainStaging.LawnPick(ctx, "shout").IsCompleted, Is.True);
            using (ElderPovStaging.Begin(ctx))
            {
                foreach (var what in new[] { "candle", "bag", "stairs", "nothing" }) using (ElderPovStaging.Beside(ctx, what)) { }
                ElderPovStaging.To(ctx, ElderPovStaging.Hands); ElderPovStaging.ToSpeaker(ctx, "정민"); ElderPovStaging.CandleOut(ctx);
                Assert.That(ElderPovStaging.CandlePick(ctx, "out").IsCompleted && ElderPovStaging.TakePick(ctx, "bundle").IsCompleted && ElderPovStaging.WaitPick(ctx, "go").IsCompleted, Is.True);
            }
            foreach (var who in new[] { "seoyeon", "manager", "clerk", "nobody" })
                using (var m = NeighbourStaging.Meet(ctx, who)) { Assert.That(m.Talk().IsCompleted && m.React("bye").IsCompleted, Is.True); m.Point(); }
            Assert.That(host.Log.Count, Is.EqualTo(before), "not one host call recorded");
            Assert.That(Problems(), Is.Empty);
        }
    }
}
