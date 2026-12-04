// Staging, the rules at the edges of a hold (Scripts/Story/Staging/StageRules.cs, StageCheck.BarRows) and the facade
// behaviour that follows them: the story wins over what the end of a hold puts back, a moment the host dropped plays
// plain to its end, nested holds keep a shared level state, 저시력 hears the lines of a reaction, a bare "player" is
// looked at in the eyes, and how long a staged line holds and when it may be skipped.
using System.Linq;
using System.Threading.Tasks;
using AiOn.Story;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class StagingRulesTests : StagingRig
    {
        // ------------------------------------------------------------------ pure rules

        [Test]
        public void StateToPutBack_TheStoryWins()
        {
            JToken open = "open", closed = "closed", ajar = "ajar";
            Assert.That(StageMath.StateToPutBack(closed, open, open, null)?.ToString(), Is.EqualTo("closed"), "untouched: back to what was there");
            Assert.That(StageMath.StateToPutBack(closed, open, ajar, null), Is.Null, "changed since the stage drew it: left alone");
            Assert.That(StageMath.StateToPutBack(closed, open, open, open), Is.Null, "the story recorded the same value: it stays");
            Assert.That(StageMath.StateToPutBack(closed, open, open, ajar)?.ToString(), Is.EqualTo("ajar"), "the story's record is what the level shows");
            Assert.That(StageMath.StateToPutBack(null, open, open, null), Is.Null, "nothing to put back");
            Assert.That(StageMath.StateToPutBack(closed, open, closed, null), Is.Null, "already showing it");
            Assert.That(StageMath.StateToPutBack(closed, open, null, null), Is.Null, "the level shows nothing for it now: not the stage's to undo");
            var deep = StageMath.StateToPutBack(new JObject { ["a"] = 1 }, new JObject { ["b"] = 2 }, new JObject { ["b"] = 2 }, null);
            Assert.That((int)deep["a"], Is.EqualTo(1), "compared deeply");
        }

        [Test]
        public void StillWhereLeft_HalfAMetreOnTheFloor()
        {
            Assert.That(StageMath.StillWhereLeft(0, 0, 0), Is.True);
            Assert.That(StageMath.StillWhereLeft(0.3, 0.4, 0.3), Is.True, "a snap to the floor is not a move");
            Assert.That(StageMath.StillWhereLeft(0.4, 0, 0.4), Is.False, "0.57 m away: the story moved it");
            Assert.That(StageMath.StillWhereLeft(0, 2, 0), Is.False, "another floor");
            Assert.That(StageMath.LeftTolerance, Is.EqualTo(0.5));
        }

        [Test]
        public void ExitCuts_FromFarAwayOrBehindAWall()
        {
            Assert.That(StageMath.ExitCuts(1.2, false), Is.False, "close and clear: the rig eases back");
            Assert.That(StageMath.ExitCuts(2.5, false), Is.False);
            Assert.That(StageMath.ExitCuts(2.6, false), Is.True);
            Assert.That(StageMath.ExitCuts(0.8, true), Is.True, "a wall between");
            Assert.That(StageMath.ExitCuts(double.NaN, false), Is.True);
        }

        [Test]
        public void LineTimes_ReadingOrListening()
        {
            Assert.That(StageMath.SpokenSeconds("오서연", "잠깐만요."), Is.EqualTo(0.8 + 0.22 * 7).Within(1e-9), "letters only, the name included");
            Assert.That(StageMath.SpokenSeconds(null, new string('가', 200)), Is.EqualTo(12), "capped");
            Assert.That(StageMath.LineWaitSeconds("오서연", "잠깐만요.", null, false), Is.EqualTo(1.6), "reading time");
            Assert.That(StageMath.LineWaitSeconds("오서연", "잠깐만요.", null, true), Is.EqualTo(StageMath.SpokenSeconds("오서연", "잠깐만요.")), "read aloud: as long as the reading");
            Assert.That(StageMath.LineWaitSeconds(null, "가", 4000, true), Is.EqualTo(4), "a longer ms is kept");
            string twenty = "지금 계단으로 내려가면 늦지 않아요 어서요";
            Assert.That(StageMath.LineWaitSeconds("오서연", twenty, null, true), Is.GreaterThan(StageMath.LineWaitSeconds("오서연", twenty, null, false)));
        }

        [Test]
        public void LineSkips_OnlyWhenSafe()
        {
            Assert.That(StageMath.LineSkips(true, 0.5, true, 1), Is.True);
            Assert.That(StageMath.LineSkips(false, 0.5, true, 1), Is.False, "no line waiting");
            Assert.That(StageMath.LineSkips(true, 0.1, true, 1), Is.False, "the key that opened it may still be down");
            Assert.That(StageMath.LineSkips(true, 0.5, false, 1), Is.False, "controls free: Space is the player's own key");
            Assert.That(StageMath.LineSkips(true, 0.5, true, 0.1), Is.False, "the press that closed a talk");
            Assert.That(StageMath.LineSkipAfter, Is.EqualTo(0.22));
        }

        [Test]
        public void BarRows_TheLetterboxOnAPicture()
        {
            Assert.That(StageCheck.BarRows(1080), Is.EqualTo(110));
            Assert.That(StageCheck.BarRows(720), Is.EqualTo(73));
            Assert.That(StageCheck.BarRows(0), Is.EqualTo(0));
            Assert.That(StageCheck.BarRows(100, 2000), Is.EqualTo(50), "never more than half");
            Assert.That(StageCheck.BarRows(1080, UnityStageFx.Bar), Is.EqualTo(110));
        }

        // ------------------------------------------------------------------ the facade

        [Test]
        public void AfterTheHostDropsAMoment_TheRestOfItPlaysPlain()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var moment = Stage.Moment(ctx, Door(), new StagePresent("night"));
            fx.Epoch++; // ctx.Goto inside the using: the host ended the hold itself
            int calls = fx.Calls.Count;
            Assert.That(Stage.Actor(ctx, "crowd2", ByDoor), Is.SameAs(StageActor.None), "no body without its camera");
            Stage.Present(ctx, "phone");
            Stage.Light(ctx, ByDoor);
            Assert.That(Stage.Line(ctx, "오서연", "잠깐만요.").IsCompleted, Is.True);
            Assert.That(Stage.Staged(ctx), Is.False);
            Assert.That(fx.Calls.Count, Is.EqualTo(calls), "nothing asked of the host for the rest of the moment");
            Assert.That(_presented.Last(), Is.EqualTo("off"), "the moment's presentation went with the drop and is not set again");
            moment.Dispose();
            Assert.That(Stage.Staged(ctx), Is.True, "the next moment is staged again");
            using (Stage.Hold(ctx, Door())) Assert.That(Stage.Active(ctx), Is.True);
        }

        [Test]
        public void NestedHoldsSharingANeed_KeepItUntilTheOuterEnds()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var outer = Stage.Hold(ctx, DoorOpen());
            var inner = new StageShot("test.door.closed", "apartment").From(StageRef.Of("seoyeonDoor").World(-2, 1.5, -0.8)).Look("seoyeonDoor").Need("seoyeonDoor", "closed");
            var h = Stage.Hold(ctx, inner);
            Assert.That(fx.Calls.Last(c => c.StartsWith("state")), Is.EqualTo("state seoyeonDoor=closed"));
            fx.Calls.Clear();
            h.Dispose();
            Assert.That(fx.Calls.Any(c => c.StartsWith("state seoyeonDoor=(back)")), Is.False, "the outer shot still needs the door");
            Assert.That(fx.Calls, Has.Some.EqualTo("state seoyeonDoor=open"), "and gets its own value back");
            fx.Calls.Clear();
            outer.Dispose();
            Assert.That(fx.Calls, Is.EqualTo(new[] { "state seoyeonDoor=(back)", "end" }));
        }

        [Test]
        public void ANeedTheStoryRecorded_GoesBackToTheStorysRecord()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            using (Stage.Hold(ctx, DoorOpen()))
                ctx.SetLevelState("apartment", "seoyeonDoor", "ajar"); // the story opens it a little, for real
            Assert.That(fx.Calls, Has.Some.EqualTo("state seoyeonDoor=(back) to ajar"));
        }

        [Test]
        public void LowVision_HearsTheLinesOfAReaction_AndNothingElse()
        {
            var (_, ctx) = Rig(new StorySettings { Profile = "lowvision" });
            var fx = Attach();
            fx.HoldLines = true;
            bool did = false;
            var t = Stage.React(ctx, "help", new StageReactions
            {
                ["help"] = b => b.Nod(StageActor.None).Push(0.3).Line("오서연", "고마워요.").Do(() => did = true).For(1.0),
            });
            Assert.That(fx.Calls.First(), Does.StartWith("line 오서연: 고마워요."));
            Assert.That(did, Is.False, "Do is staging only");
            Assert.That(t.IsCompleted, Is.False, "the reaction lasts as long as its line");
            fx.PendingLine.SetResult(true);
            Assert.That(t.IsCompleted, Is.True);
            Assert.That(fx.Calls.Count(c => c.StartsWith("camera") || c.StartsWith("begin")), Is.EqualTo(0));

            // a reaction without a line is over at once
            Assert.That(Stage.React(ctx, b => b.Push(0.3).For(1.2)).IsCompleted, Is.True);
        }

        [Test]
        public void LookAtABarePlayer_LooksAtTheirEyes()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            using (Stage.Hold(ctx, Door()))
            {
                var a = Stage.Actor(ctx, "crowd2", ByDoor);
                a.LookAt("player");
                Assert.That(fx.Calls.Last(), Is.EqualTo("crowd2.look " + P(host.PlayerX, host.PlayerY + StageActor.PlayerEyes, host.PlayerZ)));
                a.LookAt(StageRef.Of("player").Up(1.2));
                Assert.That(fx.Calls.Last(), Is.EqualTo("crowd2.look " + P(host.PlayerX, host.PlayerY + 1.2, host.PlayerZ)), "an explicit height is kept");
            }
        }
    }
}
