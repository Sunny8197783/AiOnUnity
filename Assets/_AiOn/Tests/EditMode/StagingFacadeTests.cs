// Staging, the facade scene code calls (Scripts/Story/Staging/Stage.cs, StageActor.cs).
//   1. Under FakeStoryHost every Stage call is a no-op: a story that stages its choice records exactly what the same
//      story records without the staging (the rule the golden tests of every chapter rely on).
//   2. With a host that draws stages (a recording IStageFx here, the Unity host in the game) the facade asks it for the
//      right things in the right order, puts everything back, and still never touches a recorded host member.
// StagingRig is the shared rig (the recording host, the test shots); StagingMomentTests.cs holds the tests of bodies,
// lines, the presentation, reactions and failures.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AiOn.Story;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    /// <summary>The rig of the staging tests: a host that draws stages and only writes down what it is asked, and a few shots of the apartment.</summary>
    public abstract class StagingRig
    {
        protected static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        protected static string P(double x, double y, double z) => $"({N(x)}, {N(y)}, {N(z)})";
        protected static string P(double[] p) => p == null ? "-" : P(p[0], p[1], p[2]);

        protected sealed class RecActor : IStageActorFx
        {
            readonly RecFx _fx;
            public readonly string Name;
            public bool Removed;
            public StageFrame Where;
            public RecActor(RecFx fx, string name, StageFrame at) { _fx = fx; Name = name; Where = at; }
            void Say(string what) => _fx.Calls.Add(Name + "." + what);
            public IStoryPerson Person => null;
            public bool Alive => !Removed;
            public StageFrame Frame => Where;
            public void Anim(string anim, double? speed) => Say("anim " + anim + (speed.HasValue ? " " + N(speed.Value) : ""));
            public void Clip(string clip) => Say("clip " + clip);
            public void LookAt(double[] at) => Say(at == null ? "look ahead" : "look " + P(at));
            public void Face(double yaw, double seconds) { Where = new StageFrame(Where.X, Where.Y, Where.Z, yaw); Say("face over " + N(seconds)); }
            public void Place(double x, double y, double z, double yaw) { Where = new StageFrame(x, y, z, yaw); Say("place " + P(x, y, z)); }
            public void Show(bool visible) => Say("show " + visible);
            public void Prop(string prop, bool on) => Say("prop " + prop + " " + on);
            public void Speak(double seconds) => Say("speak " + N(seconds));
            public void Nod() => Say("nod");
            public Task Walk(IReadOnlyList<(double x, double z)> path, double speed)
            {
                Say("walk " + string.Join(" > ", path.Select(p => $"({N(p.x)}, {N(p.z)})")) + " at " + N(speed));
                Where = new StageFrame(path[path.Count - 1].x, Where.Y, path[path.Count - 1].z, Where.Yaw);
                return Task.CompletedTask;
            }
            public void Remove() { Removed = true; Say("remove"); }
        }

        /// <summary>A host that draws stages: it only writes down what it is asked.</summary>
        protected sealed class RecFx : IStageFx
        {
            public readonly List<string> Calls = new List<string>();
            public bool Ready { get; set; } = true;
            public int Epoch { get; set; }
            public readonly Dictionary<string, StageFrame> Places = new Dictionary<string, StageFrame>();
            public readonly HashSet<string> LevelNpcs = new HashSet<string> { "seoyeon", "manager" };
            public readonly List<RecActor> Bodies = new List<RecActor>();
            public readonly List<double> Waits = new List<double>();
            /// <summary>The member that throws (a broken host must never stop the story).</summary>
            public string ThrowOn;
            public StageCam Cam;
            public double Blend;
            public StageBegin Began;

            void Hit(string member) { if (ThrowOn == member) throw new InvalidOperationException(member + " failed"); }

            public bool TryResolve(string id, out StageFrame frame) { Hit("TryResolve"); return Places.TryGetValue(id, out frame); }
            public void Begin(StageBegin options) { Hit("Begin"); Began = options; Calls.Add("begin hide=" + options.HidePlayer); }
            public void End() { Calls.Add("end"); Cam = null; }
            public void Camera(StageCam cam, double blendSeconds, string ease)
            {
                Hit("Camera");
                Cam = cam; Blend = blendSeconds;
                Calls.Add("camera " + cam.Id + " blend=" + N(blendSeconds) + (cam.Settled ? " settled" : ""));
            }
            public StagePose Now => Cam == null ? null : StageMath.PoseAt(Cam, 0, true);
            public void HidePlayer(bool hidden) => Calls.Add("hidePlayer " + hidden);
            public void PlacePlayer(double x, double y, double z, double yaw) => Calls.Add("placePlayer " + P(x, y, z) + " yaw " + N(yaw));
            public IStageActorFx Spawn(string preset, double x, double y, double z, double yaw)
            {
                Hit("Spawn");
                var a = new RecActor(this, preset, new StageFrame(x, y, z, yaw));
                Bodies.Add(a);
                Calls.Add("spawn " + preset + " " + P(x, y, z) + " yaw " + N(yaw));
                return a;
            }
            public IStageActorFx Npc(string name)
            {
                if (!LevelNpcs.Contains(name)) return null;
                var a = new RecActor(this, name, new StageFrame(9.475, 5.6, 0.62, 0));
                Bodies.Add(a);
                Calls.Add("npc " + name);
                return a;
            }
            public void Light(int slot, double x, double y, double z, double intensity, string color, double range, double seconds) =>
                Calls.Add("light" + slot + " " + P(x, y, z) + " i=" + N(intensity) + " " + (color ?? "-") + " r=" + N(range) + " t=" + N(seconds));
            public void Line(string speaker, string text, double seconds) =>
                Calls.Add(text == null ? "line off" : "line " + (speaker ?? "-") + ": " + text + " (" + N(seconds) + "s)");
            public void Focus(Func<double[]> at, double aperture, double seconds) =>
                Calls.Add(at == null ? "focus off" : "focus " + P(at()) + " f" + N(aperture) + " t=" + N(seconds));
            public void State(string key, JToken value) => Calls.Add("state " + key + "=" + (value == null ? "(back)" : value.ToString()));
            public void StateBack(string key, JToken truth) => Calls.Add("state " + key + "=(back)" + (truth == null ? "" : " to " + truth));
            public Task Wait(double seconds) { Hit("Wait"); Waits.Add(seconds); Calls.Add("wait " + N(seconds)); return Task.CompletedTask; }
            /// <summary>Line waits are written down as waits too (and kept apart in LineWaits).</summary>
            public readonly List<double> LineWaits = new List<double>();
            /// <summary>When set, a line wait stays pending (as on the real host) until the test completes it.</summary>
            public TaskCompletionSource<bool> PendingLine;
            public bool HoldLines;
            public Task WaitLine(double seconds)
            {
                Hit("Wait"); Waits.Add(seconds); LineWaits.Add(seconds); Calls.Add("wait " + N(seconds));
                if (!HoldLines) return Task.CompletedTask;
                PendingLine = new TaskCompletionSource<bool>();
                return PendingLine.Task;
            }
        }

        // ------------------------------------------------------------------ rig

        Func<StoryContext, IStageFx> _provider;
        Action<bool, string, double[], string> _sink;
        Action<string, Exception> _log;
        protected readonly List<string> _presented = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _provider = Stage.Provider; _sink = Stage.PresentSink; _log = Stage.Log;
            Stage.ResetStatics();
            Stage.Provider = null;
            Stage.Log = null;
            _presented.Clear();
            Stage.PresentSink = (on, skin, at, side) => _presented.Add(on ? "on " + (skin ?? "-") + " " + P(at) + " " + (side ?? "-") : "off");
        }

        [TearDown]
        public void TearDown()
        {
            Stage.ResetStatics();
            Stage.Provider = _provider; Stage.PresentSink = _sink; Stage.Log = _log;
            foreach (var s in StageShots.All) if (s.Id.StartsWith("test.", StringComparison.Ordinal)) StageShots.Remove(s.Id);
        }

        protected static (FakeStoryHost host, StoryContext ctx) Rig(StorySettings settings = null)
        {
            var host = new FakeStoryHost();
            var rules = TestSupport.Rules;
            var ctx = host.CreateContext(rules, rules.CreateGame(7), null, settings);
            host.Run(() => ctx.Goto("apartment", "corridor3F"));
            return (host, ctx);
        }

        protected static RecFx Attach()
        {
            var fx = new RecFx();
            Stage.Provider = _ => fx;
            return fx;
        }

        protected static List<string> Lines(FakeStoryHost h) => h.Log.Select(c => c.ToString()).ToList();
        protected static List<string> Problems() { lock (Stage.Problems) return Stage.Problems.ToList(); }
        protected static int Count(RecFx fx, string call) => fx.Calls.Count(c => c == call);

        protected static StageShot Door() => new StageShot("test.door", "apartment").From(StageRef.Of("seoyeonDoor").World(-2, 1.5, -0.8)).Look(StageRef.Of("seoyeonDoor").Up(1.4)).Lens(34);
        protected static StageShot DoorOpen() => new StageShot("test.door.open", "apartment").From(StageRef.Of("seoyeonDoor").World(-2, 1.5, -0.8)).Look(StageRef.Of("seoyeonDoor").Up(1.4)).Need("seoyeonDoor", "open");
        protected static StageShot Bed() => new StageShot("test.bed", "apartment").From(StageRef.At(-3.2, 7.0, 4.6)).Look("homeBed").Lens(40).Pushed(dolly: 0.4);
        protected static StageShot Store() => new StageShot("test.store", "store").From(StageRef.At(0, 1.6, 0)).Look("storeCounter");
        protected static StageRef ByDoor => StageRef.Of("seoyeonDoor").World(-1, 0, 0.4);

        protected static List<TalkChoice> Choices => new List<TalkChoice> { new TalkChoice("help", "손전등을 건넨다"), new TalkChoice("leave", "그냥 지나간다") };
    }

    public class StagingFacadeTests : StagingRig
    {
        // ------------------------------------------------------------------ 1. the same story, staged and plain

        /// <summary>Every Stage member that takes the context: each is called in Scene below.</summary>
        static readonly string[] Exercised =
        {
            "Mode", "Available", "Staged", "Active", "Hold", "Cut", "Nudge", "Actor", "ActorFacing", "Npc", "Double", "StandAt", "Line", "ClearLine",
            "Light", "LightOff", "Focus", "Present", "Presenting", "EndPresent", "Presentation", "PresentationAnchor", "Beat", "Moment", "React", "Clear",
        };

        /// <summary>A choice at 303's door. staged adds every Stage call there is; the story's own calls are the same lines.</summary>
        static async Task<string> Scene(StoryContext ctx, bool staged)
        {
            ctx.Objective("3층 복도", "303호 문이 조금 열려 있다");
            IDisposable moment = null, inner = null, presenting = null;
            StageActor seoyeon = StageActor.None, neighbour = StageActor.None, self = StageActor.None, manager = StageActor.None;
            if (staged)
            {
                _ = Stage.Mode(ctx); _ = Stage.Available(ctx); _ = Stage.Staged(ctx); _ = Stage.Active(ctx);
                neighbour = Stage.Actor(ctx, "crowd2", ByDoor, Math.PI / 2, "talk", "neighbour");
                moment = Stage.Moment(ctx, DoorOpen(), new StagePresent("night", "seoyeonDoor", "right"), 0.5);
                seoyeon = Stage.Npc(ctx, "seoyeon").Show().Anim("talk").Prop("flashlight").LookAt("player").Speak(1.5).Turn(0.3).MoveTo("seoyeonDoor", 0);
                manager = Stage.ActorFacing(ctx, "manager", "stairs3F", "seoyeonDoor");
                self = Stage.Double(ctx);
                _ = seoyeon.Real; _ = seoyeon.Person; _ = seoyeon.Head; _ = seoyeon.At(0.3, 1.5, 1);
                neighbour.Face("seoyeonDoor").Nod().Clip("pickup").Keep();
                Stage.StandAt(ctx, "corridor3F", 0);
                Stage.Light(ctx, StageRef.Of("seoyeonDoor").Up(2), 3, "#ffd27a", 5);
                Stage.Focus(ctx, seoyeon.Ref ?? StageRef.Of("seoyeonDoor"));
                await Stage.Line(ctx, "오서연", "잠깐만요.");
                _ = Stage.Line(ctx, null, "복도 끝에서 발소리가 난다.", 1200);
                await Stage.Beat(ctx, 0.4);
                _ = Stage.Presentation(ctx); _ = Stage.PresentationAnchor(ctx);
            }
            try
            {
                ctx.Toast("복도가 어둡다.", "site");
                await ctx.Caption("문이 조금 열린다.");
                string pick = await ctx.Say("오서연", new[] { "혹시 손전등 있어요?", "저희 집은 다 꺼졌어요." }, Choices, "303호");
                if (staged)
                {
                    await Stage.React(ctx, pick, new StageReactions
                    {
                        ["help"] = b => b.Nod(seoyeon).Light(StageRef.Of("seoyeonDoor").Up(1.2), 4, "#ffe2a8", 4, 1).Line("오서연", "고마워요.").For(1.2),
                        ["*"] = b => b.Cut(Bed()).Push(),
                    });
                    await Stage.React(ctx, b => b.Anim(seoyeon, "idle").Clip(neighbour, "pickup").Face(seoyeon, "player").LookAt(seoyeon, null).Speak(seoyeon)
                        .LightOff(1).Focus(null).Do(() => { }).For(0.7));
                    Stage.Cut(ctx, Bed(), 0.6);
                    Stage.Nudge(ctx);
                    inner = Stage.Hold(ctx, Door());
                    presenting = Stage.Presenting(ctx, "phone", "homeBed", "left");
                    Stage.Present(ctx, "paper");
                    Stage.EndPresent(ctx);
                    await neighbour.WalkTo(1.4, "stairs3F", StageRef.At(5, 5.6, 0.9));
                    await neighbour.WalkTo("seoyeonDoor");
                    Stage.LightOff(ctx);
                    Stage.ClearLine(ctx);
                }
                string card = await ctx.Card(new CardOptions
                {
                    Kind = "decision", Title = "남을까, 옮길까", Body = { "밤이 길다." },
                    Actions = new List<CardAction> { new CardAction("stay", "남는다", true), new CardAction("move", "옮긴다") },
                });
                ctx.Event("staging_test", new JObject { ["pick"] = pick, ["card"] = card });
                return pick + "/" + card;
            }
            finally
            {
                if (staged)
                {
                    presenting?.Dispose(); inner?.Dispose(); self.Remove(); manager.Dispose(); moment?.Dispose(); neighbour.Remove();
                    Stage.Clear(ctx);
                }
            }
        }

        static string Play(FakeStoryHost host, StoryContext ctx, bool staged)
        {
            host.Answer("help").AnswerCard("move");
            return host.Run(() => Scene(ctx, staged));
        }

        [Test]
        public void TheSceneCallsEveryStageMemberThereIs()
        {
            var members = typeof(Stage).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(StoryContext))
                .Select(m => m.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
            Assert.That(members, Is.EquivalentTo(Exercised),
                "a Stage member was added or removed: call it in Scene (so the no-op rule covers it) and list it in Exercised");
        }

        [Test]
        public void UnderFakeStoryHost_AStagedSceneRecordsExactlyWhatThePlainOneDoes()
        {
            var (plainHost, plainCtx) = Rig();
            var (stagedHost, stagedCtx) = Rig();
            string plain = Play(plainHost, plainCtx, false);
            string staged = Play(stagedHost, stagedCtx, true);

            Assert.That(staged, Is.EqualTo(plain));
            Assert.That(plain, Is.EqualTo("help/move"));
            Assert.That(Lines(stagedHost), Is.EqualTo(Lines(plainHost)), "every recorded host call, in order");
            Assert.That(stagedHost.FrameCount, Is.EqualTo(plainHost.FrameCount), "no frame is waited");
            Assert.That(stagedHost.Seconds, Is.EqualTo(plainHost.Seconds));
            Assert.That(stagedHost.EventTypes(), Is.EqualTo(plainHost.EventTypes()));
            Assert.That(stagedHost.Warnings, Is.EqualTo(plainHost.Warnings));
            Assert.That((stagedHost.PlayerX, stagedHost.PlayerY, stagedHost.PlayerZ, stagedHost.PlayerYaw), Is.EqualTo((plainHost.PlayerX, plainHost.PlayerY, plainHost.PlayerZ, plainHost.PlayerYaw)));
            Assert.That(stagedHost.Current.Spawned, Is.Empty, "no body is spawned on the engine");
            Assert.That(stagedHost.State("seoyeonDoor"), Is.Null, "a shot's Needs never reach the story's level states");
            // the snippet really is a story: a talk with choices, a card, a toast, a caption, an objective
            Assert.That(plainHost.Talks.Count, Is.EqualTo(1));
            Assert.That(plainHost.Cards.Count, Is.EqualTo(1));
            Assert.That(plainHost.Toasts, Is.EqualTo(new[] { "복도가 어둡다." }));
            Assert.That(plainHost.Captions, Is.EqualTo(new[] { "문이 조금 열린다." }));
            // and nothing leaked out of the facade either
            Assert.That(Problems(), Is.Empty);
            Assert.That(_presented, Is.Empty);
            Assert.That(StageShots.All.Where(s => s.Id.StartsWith("test.")), Is.Empty, "not even the catalogue changes");
        }

        [Test]
        public void UnderFakeStoryHost_EveryResultIsAHarmlessDummy()
        {
            var (host, ctx) = Rig();
            int before = host.Log.Count;
            Assert.That(Stage.Mode(ctx), Is.EqualTo(StageMode.Off));
            Assert.That(Stage.Available(ctx), Is.False);
            Assert.That(Stage.Staged(ctx), Is.False);
            var hold = Stage.Hold(ctx, Door(), 0.5);
            Assert.That(hold, Is.Not.Null, "a using must work");
            Assert.That(Stage.Active(ctx), Is.False);
            var moment = Stage.Moment(ctx, Door(), new StagePresent("night", "seoyeonDoor"));
            Assert.That(moment, Is.Not.Null);
            Assert.That(Stage.Presenting(ctx, "phone"), Is.Not.Null);
            var actor = Stage.Actor(ctx, "crowd2", ByDoor);
            Assert.That(actor, Is.SameAs(StageActor.None));
            Assert.That(Stage.Npc(ctx, "seoyeon"), Is.SameAs(StageActor.None));
            Assert.That(Stage.Double(ctx), Is.SameAs(StageActor.None));
            Assert.That(Stage.ActorFacing(ctx, "manager", "stairs3F", "seoyeonDoor"), Is.SameAs(StageActor.None));
            Assert.That((actor.Real, actor.Person, actor.Ref, actor.Head, actor.Key), Is.EqualTo((false, (IStoryPerson)null, (StageRef)null, (StageRef)null, (string)null)));
            Assert.That(actor.Anim("talk").Nod().Show().Keep().LookAt("player").Face("player").Turn(1).Prop("phone").Speak().Clip("pickup").MoveTo("homeBed", 0), Is.SameAs(actor), "chains go nowhere");
            Assert.That(actor.WalkTo("stairs3F").IsCompleted, Is.True);
            actor.Remove(); actor.Dispose();
            Assert.That(Stage.Line(ctx, "오서연", "잠깐만요.").IsCompleted, Is.True);
            Assert.That(Stage.Beat(ctx, 5).IsCompleted, Is.True);
            bool ran = false;
            Assert.That(Stage.React(ctx, "help", new StageReactions { ["help"] = _ => ran = true }).IsCompleted, Is.True);
            Assert.That(Stage.React(ctx, _ => ran = true).IsCompleted, Is.True);
            Assert.That(ran, Is.False, "a reaction's lambda is not even called");
            Assert.That(Stage.Presentation(ctx), Is.Null);
            Assert.That(Stage.PresentationAnchor(ctx), Is.Null);
            hold.Dispose(); moment.Dispose(); Stage.Clear(ctx); Stage.EndPresent(ctx); Stage.ClearLine(ctx);
            Assert.That(host.Log.Count, Is.EqualTo(before));
            // null contexts and null shots are dummies too
            Assert.That(Stage.Mode(null), Is.EqualTo(StageMode.Off));
            Assert.That(Stage.Hold(null, Door()), Is.Not.Null);
            Assert.That(Stage.Hold(ctx, null), Is.Not.Null);
            Assert.That(Stage.Active(null), Is.False);
            Assert.That(Stage.React(null, "x", null).IsCompleted, Is.True);
            Stage.Clear(null); Stage.EndPresent(null);
            Assert.That(Problems(), Is.Empty);
        }

        [Test]
        public void AHostThatIsNotReady_OrAProviderThatFails_IsOff()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            Assert.That(Stage.Mode(ctx), Is.EqualTo(StageMode.Full));
            fx.Ready = false; // loading, at the title, left behind by a title return
            Assert.That(Stage.Mode(ctx), Is.EqualTo(StageMode.Off));
            Stage.Hold(ctx, Door()).Dispose();
            Assert.That(fx.Calls, Is.Empty);
            Stage.Provider = _ => throw new InvalidOperationException("no host");
            Assert.That(Stage.Mode(ctx), Is.EqualTo(StageMode.Off));
            Stage.Provider = _ => null;
            Assert.That(Stage.Available(ctx), Is.False);
        }

        [Test]
        public void WithAHostThatDrawsStages_TheStoryStillRecordsExactlyThePlainLog()
        {
            var (plainHost, plainCtx) = Rig();
            var (stagedHost, stagedCtx) = Rig();
            string plain = Play(plainHost, plainCtx, false);
            var fx = Attach();
            string staged = Play(stagedHost, stagedCtx, true);

            Assert.That(staged, Is.EqualTo(plain));
            Assert.That(Lines(stagedHost), Is.EqualTo(Lines(plainHost)), "the facade talks to the stage effects only, never to a recorded host member");
            Assert.That(stagedHost.FrameCount, Is.EqualTo(plainHost.FrameCount));
            Assert.That(stagedHost.Current.Spawned, Is.Empty);
            Assert.That(stagedHost.State("seoyeonDoor"), Is.Null);
            // and the stage really played
            Assert.That(Count(fx, "begin hide=True"), Is.EqualTo(1));
            Assert.That(fx.Calls, Has.Some.EqualTo("state seoyeonDoor=open"));
            Assert.That(fx.Calls, Has.Some.EqualTo("state seoyeonDoor=(back)"));
            Assert.That(fx.Calls, Has.Some.EqualTo("line 오서연: 잠깐만요. (1.6s)"));
            Assert.That(fx.Calls, Has.Some.EqualTo("seoyeon.nod"), "the reaction for the pick");
            Assert.That(fx.Calls.Any(c => c.StartsWith("camera test.bed")), Is.True);
            Assert.That(fx.Waits, Has.Some.EqualTo(1.2), "the reaction's length");
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"));
            Assert.That(fx.Bodies.Count, Is.EqualTo(4));
            Assert.That(fx.Bodies.All(b => b.Removed), Is.True, "every body is gone again: " + string.Join(", ", fx.Bodies.Where(b => !b.Removed).Select(b => b.Name)));
            Assert.That(Stage.Active(stagedCtx), Is.False);
            Assert.That(_presented.First(), Does.StartWith("on night"));
            Assert.That(_presented.Last(), Is.EqualTo("off"));
            Assert.That(Problems(), Is.Empty, string.Join("\n", Problems()));
        }

        // ------------------------------------------------------------------ 2. holds

        [Test]
        public void Hold_CutsToTheShot_AndDisposePutsEverythingBack_Once()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            var door = host.Point("seoyeonDoor");
            int logged = host.Log.Count;

            var hold = Stage.Hold(ctx, Door());
            Assert.That(fx.Calls, Is.EqualTo(new[] { "begin hide=True", "hidePlayer True", "camera test.door blend=0" }));
            Assert.That(fx.Cam.Base.Eye, Is.EqualTo(new[] { door.X - 2, door.Y + 1.5, door.Z - 0.8 }).Within(1e-9));
            Assert.That(fx.Cam.Base.Target, Is.EqualTo(new[] { door.X, door.Y + 1.4, door.Z }).Within(1e-9));
            Assert.That(fx.Cam.Base.Fov, Is.EqualTo(34));
            Assert.That(fx.Cam.Hand, Is.GreaterThan(0), "the shot's own drift is passed on");
            Assert.That(fx.Began.Busy(), Is.False, "no cutscene is playing");
            Assert.That(fx.Began.Held(), Is.False, "and none holds its last frame");
            Assert.That(Stage.Active(ctx), Is.True);
            Assert.That(Stage.Staged(ctx), Is.True);
            Assert.That(StageShots.Find("test.door"), Is.Not.Null, "a shot made on the fly is catalogued for QA");

            hold.Dispose();
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"));
            Assert.That(Stage.Active(ctx), Is.False);
            int calls = fx.Calls.Count;
            hold.Dispose();
            Assert.That(fx.Calls.Count, Is.EqualTo(calls), "a second Dispose does nothing");
            Assert.That(host.Log.Count, Is.EqualTo(logged), "nothing reached the recorded host");
        }

        [Test]
        public void Hold_BlendsWhenAsked_ShowsThePlayerWhenTheShotSaysSo_AndDrawsItsNeeds()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            using (Stage.Hold(ctx, Door(), 0.6)) Assert.That(fx.Blend, Is.EqualTo(0.6));
            fx.Calls.Clear();
            var seen = Door(); seen.Id = "test.seen"; seen.ShowPlayer = true;
            using (Stage.Hold(ctx, seen)) Assert.That(fx.Calls.Take(2), Is.EqualTo(new[] { "begin hide=False", "hidePlayer False" }));
            fx.Calls.Clear();
            using (Stage.Hold(ctx, DoorOpen()))
                Assert.That(fx.Calls, Is.EqualTo(new[] { "begin hide=True", "state seoyeonDoor=open", "hidePlayer True", "camera test.door.open blend=0" }));
            Assert.That(fx.Calls.Skip(4), Is.EqualTo(new[] { "state seoyeonDoor=(back)", "end" }));
        }

        [Test]
        public void Holds_Nest_TheInnerOnesEndPutsTheOuterShotBack()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var outer = Stage.Hold(ctx, Door());
            var inner = Stage.Hold(ctx, Bed());
            Assert.That(Count(fx, "begin hide=True"), Is.EqualTo(1), "one begin for the whole stack");
            Assert.That(fx.Calls.Last(), Is.EqualTo("camera test.bed blend=0"));
            inner.Dispose();
            Assert.That(fx.Calls.Last(), Is.EqualTo("camera test.door blend=0 settled"), "back on the outer shot's last framing");
            Assert.That(Count(fx, "end"), Is.EqualTo(0));
            Assert.That(Stage.Active(ctx), Is.True);
            outer.Dispose();
            Assert.That(Count(fx, "end"), Is.EqualTo(1));
        }

        [Test]
        public void Holds_DisposedOutOfOrder_StillEndOnce()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var outer = Stage.Hold(ctx, Door());
            var inner = Stage.Hold(ctx, Bed());
            var a = Stage.Actor(ctx, "crowd2", ByDoor);
            outer.Dispose(); // an exception unwound past the inner using
            Assert.That(Count(fx, "end"), Is.EqualTo(1));
            Assert.That(a.Real, Is.False, "the inner hold's body went with it");
            Assert.That(Stage.Active(ctx), Is.False);
            int calls = fx.Calls.Count;
            inner.Dispose();
            Assert.That(fx.Calls.Count, Is.EqualTo(calls));
        }

        [Test]
        public void Cut_MovesTheHeldShot_AndDoesNothingWithoutAHoldOrInAnotherLevel()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            Stage.Cut(ctx, Bed());
            Assert.That(fx.Calls, Is.Empty, "no hold, no cut");
            using (Stage.Hold(ctx, Door()))
            {
                Stage.Cut(ctx, Bed(), 0.8);
                Assert.That(fx.Calls.Skip(3), Is.EqualTo(new[] { "hidePlayer True", "camera test.bed blend=0.8" }));
                int calls = fx.Calls.Count;
                Stage.Cut(ctx, Store());
                Stage.Cut(ctx, null);
                Assert.That(fx.Calls.Count, Is.EqualTo(calls), "a shot of another level is not cut to");
                Assert.That(Problems().Any(p => p.Contains("is for 'store'")), Is.True);
                Stage.Nudge(ctx, 0.5, 2);
                Assert.That(fx.Cam.Push.Dolly, Is.EqualTo(0.5));
                Assert.That(fx.Cam.Push.Seconds, Is.EqualTo(2));
            }
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"));
        }

        [Test]
        public void ReduceMotion_MeansPlainCuts_NoPush_NoTurns_ShortReactions()
        {
            var (host, ctx) = Rig(new StorySettings { ReduceMotion = true });
            var fx = Attach();
            Assert.That(Stage.Mode(ctx), Is.EqualTo(StageMode.Cuts));
            Assert.That(Stage.Available(ctx), Is.True);
            using (Stage.Hold(ctx, Door(), 0.8))
            {
                Assert.That(fx.Blend, Is.EqualTo(0), "a blend becomes a cut");
                Stage.Cut(ctx, Bed(), 1.5);
                Assert.That(fx.Blend, Is.EqualTo(0));
                int calls = fx.Calls.Count;
                Stage.Nudge(ctx);
                Assert.That(fx.Calls.Count, Is.EqualTo(calls), "no push");
                var a = Stage.Actor(ctx, "crowd2", ByDoor).Face("seoyeonDoor", 0.6).Turn(1, 0.6);
                Assert.That(fx.Calls.Count(c => c == "crowd2.face over 0"), Is.EqualTo(2), "bodies turn at once");
                Stage.Focus(ctx, StageRef.At(1, 2, 3));
                Assert.That(fx.Calls.Last(), Is.EqualTo("focus (1, 2, 3) f2.8 t=0"), "no focus rack");
                Stage.React(ctx, b => b.For(1.4));
                Assert.That(fx.Waits.Last(), Is.EqualTo(0.6));
                Assert.That(a.Real, Is.True);
            }
            // the engine's own flag counts too
            var (host2, ctx2) = Rig();
            host2.ReduceMotion = true;
            Assert.That(Stage.Mode(ctx2), Is.EqualTo(StageMode.Cuts));
            Assert.That(host.ReduceMotion, Is.False);
        }

        [Test]
        public void LowVision_GetsTheLinesOnly_NoCameraNoBodiesNoWorldAnchoredChoices()
        {
            var (_, ctx) = Rig(new StorySettings { Profile = "lowvision" });
            var fx = Attach();
            Assert.That(Stage.Mode(ctx), Is.EqualTo(StageMode.Lines));
            Assert.That(Stage.Available(ctx), Is.False);
            using (Stage.Moment(ctx, Door(), new StagePresent("night", "seoyeonDoor")))
            {
                Assert.That(Stage.Actor(ctx, "crowd2", ByDoor), Is.SameAs(StageActor.None));
                Stage.Light(ctx, ByDoor);
                Assert.That(Stage.Beat(ctx, 1).IsCompleted, Is.True);
                Assert.That(fx.Calls, Is.Empty);
                Stage.Line(ctx, "오서연", "잠깐만요.");
                Assert.That(fx.Calls, Is.EqualTo(new[] { "line 오서연: 잠깐만요. (2.34s)", "wait 2.34" }),
                    "the host shows the line and reads it aloud, and holds it for as long as reading it takes (0.8 + 0.22 x 7 letters)");
            }
            Assert.That(_presented, Is.Empty);
            Assert.That(Count(fx, "end"), Is.EqualTo(0));
        }
    }
}
