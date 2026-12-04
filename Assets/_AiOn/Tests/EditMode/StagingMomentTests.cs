// Staging, the moment itself (Scripts/Story/Staging/Stage.cs, StageActor.cs) on a host that draws stages (StagingRig's
// recording IStageFx): bodies, spoken lines, lights and focus, how the choice is presented, reactions and beats, and what
// happens when a moment cannot be staged, the host drops everything, or the host is broken.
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
    public class StagingMomentTests : StagingRig
    {
        // ------------------------------------------------------------------ bodies

        [Test]
        public void Actor_StandsWhereAsked_AndGoesWithItsHold()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            var door = host.Point("seoyeonDoor");
            StageActor a;
            using (Stage.Hold(ctx, Door()))
            {
                a = Stage.Actor(ctx, "crowd2", ByDoor, 1.2, "talk", "neighbour");
                Assert.That(a.Real, Is.True);
                Assert.That(a.Key, Is.EqualTo("neighbour"));
                Assert.That(fx.Calls.Skip(3), Is.EqualTo(new[] { "spawn crowd2 " + P(door.X - 1, door.Y, door.Z + 0.4) + " yaw 1.2", "crowd2.anim talk" }));

                a.Face("seoyeonDoor");
                Assert.That(fx.Calls.Last(), Is.EqualTo("crowd2.face over 0.4"));
                Assert.That(fx.Bodies[0].Where.Yaw, Is.EqualTo(StageMath.YawToward(door.X - 1, door.Z + 0.4, door.X, door.Z)).Within(1e-9), "turned to the door");
                a.LookAt(StageRef.Of("player").Up(1.6));
                Assert.That(fx.Calls.Last(), Is.EqualTo("crowd2.look " + P(host.PlayerX, host.PlayerY + 1.6, host.PlayerZ)));
                a.LookAt(null);
                Assert.That(fx.Calls.Last(), Is.EqualTo("crowd2.look ahead"));
                a.LookAt("nowhere");
                Assert.That(fx.Calls.Last(), Is.EqualTo("crowd2.look ahead"), "a place that is not there looks ahead");

                // a shot on the actor itself: by key, and by a point taken in its own frame
                var on = new StageShot("test.on.actor", "apartment").From(a.At(0, 1.5, 2)).Look(a.Ref.Up(1.5)).Tracking();
                Stage.Cut(ctx, on);
                Assert.That(fx.Cam.Base.Target, Is.EqualTo(new[] { door.X - 1, door.Y + 1.5, door.Z + 0.4 }).Within(1e-9));
                Assert.That(StageMath.Distance(fx.Cam.Base.Eye, fx.Cam.Base.Target), Is.EqualTo(2).Within(1e-9), "two metres in front of them");
                Assert.That(a.WalkTo(1.2, "stairs3F").IsCompleted, Is.True);
                Assert.That(fx.Calls.Last(), Is.EqualTo("crowd2.walk (5, -0.7) at 1.2"));
                Assert.That(fx.Cam.LiveTarget()[0], Is.EqualTo(5).Within(1e-9), "the tracking shot follows them");
                Assert.That(Stage.Actor(ctx, "crowd3", "nowhere"), Is.SameAs(StageActor.None));
                Assert.That(Problems().Any(p => p.Contains("place not found")), Is.True);
            }
            Assert.That(fx.Calls.Skip(fx.Calls.Count - 2), Is.EqualTo(new[] { "crowd2.remove", "end" }));
            Assert.That(a.Real, Is.False);
            int calls = fx.Calls.Count;
            a.Remove(); a.Anim("talk"); a.Dispose();
            Assert.That(fx.Calls.Count, Is.EqualTo(calls), "a removed actor is a dummy");
        }

        [Test]
        public void Actor_Kept_OutlivesItsHold_AndOnePlacedBeforeAHold_JoinsIt()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var before = Stage.Actor(ctx, "crowd2", ByDoor); // placed for the hold about to begin
            StageActor kept;
            using (Stage.Hold(ctx, Door())) kept = Stage.Actor(ctx, "manager", "stairs3F").Keep();
            Assert.That(before.Real, Is.False, "joined the hold and went with it");
            Assert.That(kept.Real, Is.True, "walks off after the cut");
            using (Stage.Hold(ctx, Bed())) { }
            Assert.That(kept.Real, Is.True, "a later hold does not take a kept body");
            Stage.Clear(ctx);
            Assert.That(kept.Real, Is.False, "Clear takes everything");

            using (var loose = Stage.Actor(ctx, "crowd4", ByDoor)) Assert.That(loose.Real, Is.True, "no hold at all: the player's own view");
            Assert.That(fx.Bodies.All(b => b.Removed), Is.True);
        }

        [Test]
        public void Npc_IsBorrowed_AndGivenBack()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            using (Stage.Hold(ctx, Door()))
            {
                var seoyeon = Stage.Npc(ctx, "seoyeon").Show().Anim("talk").Speak(1.5).Nod();
                Assert.That(seoyeon.Real, Is.True);
                Assert.That(fx.Calls.Skip(3), Is.EqualTo(new[] { "npc seoyeon", "seoyeon.show True", "seoyeon.anim talk", "seoyeon.speak 1.5", "seoyeon.nod" }));
                Assert.That(Stage.Npc(ctx, "seoyeon"), Is.SameAs(seoyeon), "asked twice: the same handle");
                Assert.That(Stage.Npc(ctx, "nobody"), Is.SameAs(StageActor.None));
                Assert.That(Problems().Any(p => p.Contains("npc nobody")), Is.True);
            }
            Assert.That(fx.Calls.Skip(fx.Calls.Count - 2), Is.EqualTo(new[] { "seoyeon.remove", "end" }), "the host puts her back as she was");
        }

        [Test]
        public void Double_IsJeongminWhereThePlayerStands_AndStandAtMovesThePlayerForTheHoldOnly()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            Stage.StandAt(ctx, "stairs3F", 0);
            Assert.That(fx.Calls, Is.Empty, "only inside a hold (the hold's end puts the player back)");
            using (Stage.Hold(ctx, Door()))
            {
                var self = Stage.Double(ctx, "phone");
                Assert.That(fx.Calls.Skip(3), Is.EqualTo(new[] { "spawn jeongmin " + P(host.PlayerX, host.PlayerY, host.PlayerZ) + " yaw " + N(host.PlayerYaw), "jeongmin.anim phone" }));
                Assert.That(self.Key, Is.EqualTo("self"));
                Stage.StandAt(ctx, "stairs3F", 0.5);
                Assert.That(fx.Calls.Last(), Is.EqualTo("placePlayer (5, 5.6, -0.7) yaw 0.5"));
            }
        }

        // ------------------------------------------------------------------ lines, lights, focus

        [Test]
        public void Line_IsDrawnByTheStageNotTheHud_WhateverTheCaptionsSetting()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            int captions = host.Captions.Count;
            Assert.That(Stage.Line(ctx, "오서연", "잠깐만요.").IsCompleted, Is.True);
            Assert.That(fx.Calls, Is.EqualTo(new[] { "line 오서연: 잠깐만요. (1.6s)", "wait 1.6" }));
            Stage.Line(ctx, null, "발소리가 난다.", 900);
            Assert.That(fx.Calls.Skip(2), Is.EqualTo(new[] { "line -: 발소리가 난다. (0.9s)", "wait 0.9" }));
            Stage.Line(ctx, "오서연", "");
            Stage.Line(ctx, "오서연", null);
            Assert.That(fx.Calls.Count, Is.EqualTo(4), "nothing to say");
            Stage.ClearLine(ctx);
            Assert.That(fx.Calls.Last(), Is.EqualTo("line off"));
            Assert.That(host.Captions.Count, Is.EqualTo(captions), "never ctx.Caption");

            var (_, quiet) = Rig(new StorySettings { Captions = false });
            fx = Attach();
            Stage.Line(quiet, "오서연", "잠깐만요.");
            Assert.That(fx.Calls, Is.EqualTo(new[] { "line 오서연: 잠깐만요. (1.6s)", "wait 1.6" }),
                "captions off: still drawn (a staged line is dialogue with no sound behind it, not a caption of a sound)");
            Assert.That(fx.LineWaits, Is.EqualTo(new[] { 1.6 }), "a line waits through the host's skippable line wait");

            var (_, deaf) = Rig(new StorySettings { Captions = false, Profile = "deaf" });
            fx = Attach();
            Stage.Line(deaf, "오서연", "잠깐만요.");
            Assert.That(fx.Calls.First(), Is.EqualTo("line 오서연: 잠깐만요. (1.6s)"), "청각 장애: always drawn");
        }

        [Test]
        public void LightAndFocus_GoToThePlaceAsked()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            var door = host.Point("seoyeonDoor");
            using (Stage.Hold(ctx, Door()))
            {
                fx.Calls.Clear();
                Stage.Light(ctx, StageRef.Of("seoyeonDoor").Up(2), 3, "#ffd27a", 5, 1, 0.2);
                Stage.LightOff(ctx, 1);
                Stage.Light(ctx, "nowhere");
                Stage.Focus(ctx, StageRef.Of("seoyeonDoor").Up(1.4), 4);
                Stage.Focus(ctx, null);
                Assert.That(fx.Calls, Is.EqualTo(new[]
                {
                    "light1 " + P(door.X, door.Y + 2, door.Z) + " i=3 #ffd27a r=5 t=0.2",
                    "light1 (0, -500, 0) i=0 - r=1 t=0.3",
                    "focus " + P(door.X, door.Y + 1.4, door.Z) + " f4 t=0.6",
                    "focus off",
                }));
            }
        }

        // ------------------------------------------------------------------ the presentation

        [Test]
        public void Moment_SetsHowTheChoiceIsDrawn_AndItsEndClearsIt()
        {
            var (host, ctx) = Rig();
            Attach();
            var door = host.Point("seoyeonDoor");
            string atDoor = P(door.X, door.Y, door.Z);
            using (Stage.Moment(ctx, Door(), new StagePresent("night", "seoyeonDoor", "right")))
            {
                Assert.That(_presented, Is.EqualTo(new[] { "on night " + atDoor + " right" }));
                Assert.That(Stage.Presentation(ctx).Skin, Is.EqualTo("night"));
                Assert.That(Stage.PresentationAnchor(ctx), Is.EqualTo(new[] { door.X, door.Y, door.Z }));
                using (Stage.Presenting(ctx, null, StageRef.Of("seoyeonDoor").Up(1), "left"))
                    Assert.That(_presented.Last(), Is.EqualTo("on - " + P(door.X, door.Y + 1, door.Z) + " left"), "no skin is the plain slate, still staged");
                Assert.That(_presented.Last(), Is.EqualTo("on night " + atDoor + " right"), "the moment's own is back");
                Stage.Present(ctx, "phone", "nowhere");
                Assert.That(_presented.Last(), Is.EqualTo("on phone - -"), "an anchor that is not there: the skin's own place");
                Assert.That(Problems().Any(p => p.Contains("anchor not found")), Is.True);
            }
            Assert.That(_presented.Last(), Is.EqualTo("off"));
            Assert.That(Stage.Presentation(ctx), Is.Null);
        }

        [Test]
        public void Present_OutsideAMoment_StaysUntilEndPresent_AndAnInnerMomentsEndsWithIt()
        {
            var (_, ctx) = Rig();
            Attach();
            Stage.Present(ctx, "desk");
            Assert.That(_presented, Is.EqualTo(new[] { "on desk - -" }));
            Stage.EndPresent(ctx);
            Stage.EndPresent(ctx);
            Assert.That(_presented, Is.EqualTo(new[] { "on desk - -", "off" }), "cleared once");

            using (Stage.Presenting(ctx, "phone")) Assert.That(_presented.Last(), Is.EqualTo("on phone - -"));
            Assert.That(_presented.Last(), Is.EqualTo("off"));

            using (Stage.Hold(ctx, Door()))
            {
                using (Stage.Moment(ctx, Bed(), new StagePresent("paper"))) Assert.That(_presented.Last(), Is.EqualTo("on paper - -"));
                Assert.That(_presented.Last(), Is.EqualTo("off"), "the inner moment took its presentation with it");
                Assert.That(Stage.Active(ctx), Is.True);
                Stage.Present(ctx, "intercom");
            }
            Assert.That(_presented.Last(), Is.EqualTo("off"), "the last hold's end clears whatever is set");
        }

        // ------------------------------------------------------------------ reactions and beats

        [Test]
        public void React_PlaysTheEntryForThePick_ThenWaitsAShortBeat()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            using (Stage.Hold(ctx, Door()))
            {
                var seoyeon = Stage.Npc(ctx, "seoyeon");
                string ran = null;
                var reactions = new StageReactions
                {
                    ["help"] = b => { ran = "help"; b.Nod(seoyeon).Cut(Bed()).For(1.2); },
                    ["*"] = b => ran = "*",
                };
                Assert.That(Stage.React(ctx, "help", reactions).IsCompleted, Is.True);
                Assert.That(ran, Is.EqualTo("help"));
                Assert.That(fx.Calls.Skip(fx.Calls.Count - 4), Is.EqualTo(new[] { "seoyeon.nod", "hidePlayer True", "camera test.bed blend=0", "wait 1.2" }));
                Stage.React(ctx, "leave", reactions);
                Assert.That(ran, Is.EqualTo("*"), "any other pick");
                Assert.That(fx.Waits.Last(), Is.EqualTo(StageMath.ReactDefault));
                Stage.React(ctx, (string)null, reactions);
                Assert.That(fx.Waits.Count, Is.EqualTo(3), "no pick is any other pick");

                int waits = fx.Waits.Count;
                Stage.React(ctx, "leave", new StageReactions { ["help"] = b => ran = "wrong" });
                Stage.React(ctx, "leave", null);
                Stage.React(ctx, (Action<StageBeat>)null);
                Assert.That(fx.Waits.Count, Is.EqualTo(waits), "nothing to play: no wait");
                Assert.That(ran, Is.EqualTo("*"));

                Stage.React(ctx, b => b.For(5));
                Assert.That(fx.Waits.Last(), Is.EqualTo(1.5), "never longer than a beat");
                Stage.React(ctx, b => b.For(0.1));
                Assert.That(fx.Waits.Last(), Is.EqualTo(0.6));
                Stage.React(ctx, b => throw new InvalidOperationException("oops"));
                Assert.That(fx.Waits.Last(), Is.EqualTo(StageMath.ReactDefault), "a reaction that throws still gives the beat");
                Assert.That(Problems().Any(p => p.StartsWith("react")), Is.True);
            }
        }

        [Test]
        public void Beat_WaitsRealSecondsOnTheStage_NeverOnTheStory()
        {
            var (host, ctx) = Rig();
            var fx = Attach();
            int frames = host.FrameCount;
            Stage.Beat(ctx, 0.4); Stage.Beat(ctx, 0); Stage.Beat(ctx, -1); Stage.Beat(ctx, double.NaN); Stage.Beat(ctx, 500);
            Assert.That(fx.Waits, Is.EqualTo(new[] { 0.4, StageMath.BeatMax }), "an unskippable beat is at most five seconds");
            Assert.That(StageMath.BeatMax, Is.EqualTo(5));
            Assert.That(host.FrameCount, Is.EqualTo(frames));
        }

        // ------------------------------------------------------------------ all or nothing, drops, failures

        [Test]
        public void AMomentThatCannotBeStaged_PlaysPlain_UntilItIsDisposed()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var placed = Stage.Actor(ctx, "crowd2", ByDoor); // for the moment about to begin
            var moment = Stage.Moment(ctx, Store(), new StagePresent("night", "seoyeonDoor")); // a shot of another level
            Assert.That(moment, Is.Not.Null);
            Assert.That(Count(fx, "begin hide=True"), Is.EqualTo(0));
            Assert.That(placed.Real, Is.False, "the body placed for it does not stand there without its shot");
            Assert.That(Problems().Any(p => p.Contains("is for 'store'")), Is.True);
            Assert.That(Stage.Available(ctx), Is.True);
            Assert.That(Stage.Staged(ctx), Is.False);
            Assert.That(Stage.Active(ctx), Is.False);

            int calls = fx.Calls.Count;
            bool ran = false;
            Assert.That(Stage.Actor(ctx, "crowd3", ByDoor), Is.SameAs(StageActor.None));
            Assert.That(Stage.Npc(ctx, "seoyeon"), Is.SameAs(StageActor.None));
            Assert.That(Stage.Double(ctx), Is.SameAs(StageActor.None));
            Stage.Light(ctx, ByDoor); Stage.Focus(ctx, ByDoor); Stage.StandAt(ctx, ByDoor, 0); Stage.Present(ctx, "phone"); Stage.Cut(ctx, Door()); Stage.Nudge(ctx);
            Assert.That(Stage.Line(ctx, "오서연", "잠깐만요.").IsCompleted, Is.True);
            Assert.That(Stage.Beat(ctx, 1).IsCompleted, Is.True);
            Assert.That(Stage.React(ctx, _ => ran = true).IsCompleted, Is.True);
            using (Stage.Hold(ctx, Door())) Assert.That(Stage.Active(ctx), Is.False, "a hold inside it is not staged either");
            using (Stage.Presenting(ctx, "paper")) { }
            Assert.That(fx.Calls.Count, Is.EqualTo(calls), "nothing at all is asked of the host");
            Assert.That(ran, Is.False);
            Assert.That(_presented, Is.Empty);

            moment.Dispose();
            moment.Dispose();
            Assert.That(Stage.Staged(ctx), Is.True, "the next moment is staged again");
            using (Stage.Hold(ctx, Door())) Assert.That(Stage.Active(ctx), Is.True);

            // a ref that is not in the level does the same
            var lost = Stage.Hold(ctx, new StageShot("test.lost", "apartment").From("nowhere").Look("homeBed"));
            Assert.That(Stage.Staged(ctx), Is.False);
            Assert.That(Problems().Any(p => p.Contains("eye not found: nowhere")), Is.True);
            lost.Dispose();
            Assert.That(Stage.Staged(ctx), Is.True);
        }

        [Test]
        public void WhenTheHostDropsEverything_OldHandlesAreDead_AndANewHoldBeginsAfresh()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var hold = Stage.Moment(ctx, Door(), new StagePresent("night"));
            var actor = Stage.Actor(ctx, "crowd2", ByDoor);
            fx.Epoch++; // a level change or a teardown: the host ended the hold and removed the bodies itself
            Assert.That(Stage.Active(ctx), Is.False);
            int calls = fx.Calls.Count;
            hold.Dispose();
            actor.Remove();
            Assert.That(fx.Calls.Count, Is.EqualTo(calls), "nothing is asked of a host that already let go");
            Assert.That(actor.Real, Is.False);
            Assert.That(_presented.Last(), Is.EqualTo("off"));
            using (Stage.Hold(ctx, Door())) Assert.That(Count(fx, "begin hide=True"), Is.EqualTo(2));
        }

        [Test]
        public void ABrokenHost_NeverStopsTheStory()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            Stage.Log = (what, e) => throw new InvalidOperationException("the log is broken too");

            fx.ThrowOn = "Begin";
            var hold = Stage.Hold(ctx, Door());
            Assert.That(hold, Is.Not.Null);
            Assert.That(fx.Calls, Is.EqualTo(new[] { "end" }), "what Begin may have half done is undone");
            Assert.That(Stage.Staged(ctx), Is.False, "and the moment plays plain");
            hold.Dispose();
            Assert.That(Problems().Any(p => p.StartsWith("begin")), Is.True);

            fx.ThrowOn = "Camera"; fx.Calls.Clear();
            using (Stage.Hold(ctx, Door())) Assert.That(Stage.Active(ctx), Is.True);
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"));
            Assert.That(Problems().Any(p => p.StartsWith("camera")), Is.True);

            fx.ThrowOn = "Spawn";
            Assert.That(Stage.Actor(ctx, "crowd2", ByDoor), Is.SameAs(StageActor.None));
            fx.ThrowOn = "Wait";
            Assert.That(Stage.Beat(ctx, 1).IsCompleted, Is.True);
            Assert.That(Stage.Line(ctx, "오서연", "잠깐만요.").IsCompleted, Is.True);
            Assert.That(Stage.React(ctx, b => b.For(1)).IsCompleted, Is.True);
            fx.ThrowOn = "TryResolve"; fx.Calls.Clear();
            using (Stage.Hold(ctx, Door())) Assert.That(Stage.Active(ctx), Is.True, "the engine's own data still answers");
        }

        [Test]
        public void Clear_EndsEverythingStagedForTheContext()
        {
            var (_, ctx) = Rig();
            var fx = Attach();
            var outer = Stage.Moment(ctx, Door(), new StagePresent("night"));
            var inner = Stage.Hold(ctx, Bed());
            var kept = Stage.Actor(ctx, "crowd2", ByDoor).Keep();
            Stage.Clear(ctx);
            Assert.That(Stage.Active(ctx), Is.False);
            Assert.That(kept.Real, Is.False);
            Assert.That(fx.Calls.Last(), Is.EqualTo("end"));
            Assert.That(_presented.Last(), Is.EqualTo("off"));
            int calls = fx.Calls.Count;
            inner.Dispose(); outer.Dispose();
            Assert.That(fx.Calls.Count, Is.EqualTo(calls), "the handles left over do nothing");
        }
    }
}
