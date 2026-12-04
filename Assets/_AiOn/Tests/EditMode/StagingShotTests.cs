// Staging, the pure rules (Scripts/Story/Staging/StageShot.cs): places (StageRef), named shots and their catalogue
// (StageShots), and the camera maths (StageMath): frames, resolving a ref against the level, the pose over time (push,
// drift, reduce motion), blends, reaction and line lengths. The last tests are guards for the scene streams: every shot
// the game catalogues must be well formed and must resolve against its level's data.
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Story;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class StagingShotTests
    {
        const double Eps = 1e-9;

        // found by StageShots.Discover: static fields of this assembly
        static readonly StageShot FieldShot = new StageShot("test.field", "apartment").From(StageRef.At(0, 1, 0)).Look(StageRef.At(0, 1, -3)).Lens(35);
        static readonly StageShot[] FieldShots =
        {
            new StageShot("test.list.a").From(StageRef.At(1, 1, 1)).Look(StageRef.At(2, 1, 1)),
            new StageShot("test.list.b").From(StageRef.At(1, 1, 1)).Look(StageRef.At(3, 1, 1)),
        };

        [TearDown]
        public void RemoveTestShots()
        {
            foreach (var s in StageShots.All) if (s.Id.StartsWith("test.", StringComparison.Ordinal)) StageShots.Remove(s.Id);
        }

        static void Near(double[] got, double x, double y, double z, string why = null)
        {
            Assert.That(got, Is.Not.Null, why);
            Assert.That(got[0], Is.EqualTo(x).Within(1e-6), (why ?? "") + " x");
            Assert.That(got[1], Is.EqualTo(y).Within(1e-6), (why ?? "") + " y");
            Assert.That(got[2], Is.EqualTo(z).Within(1e-6), (why ?? "") + " z");
        }

        static Func<string, StageFrame?> Places(params (string id, StageFrame f)[] known) => id =>
        {
            foreach (var (k, f) in known) if (k == id) return f;
            return null;
        };

        static (FakeStoryHost host, StoryContext ctx) Rig(string level = "apartment", string spawn = "home")
        {
            var host = new FakeStoryHost();
            var rules = TestSupport.Rules;
            var ctx = host.CreateContext(rules, rules.CreateGame(7));
            host.Run(() => ctx.Goto(level, spawn));
            return (host, ctx);
        }

        // ------------------------------------------------------------------ the frame

        [Test]
        public void Frame_YawZeroFacesNorth_PositiveYawTurnsLeft()
        {
            var (fx, fz) = StageMath.Forward(0);
            Assert.That(fx, Is.EqualTo(0).Within(Eps));
            Assert.That(fz, Is.EqualTo(-1).Within(Eps), "north is -z");
            var (rx, rz) = StageMath.Right(0);
            Assert.That(rx, Is.EqualTo(1).Within(Eps), "facing north, right is east");
            Assert.That(rz, Is.EqualTo(0).Within(Eps));
            (fx, fz) = StageMath.Forward(Math.PI / 2);
            Assert.That(fx, Is.EqualTo(-1).Within(Eps), "a quarter turn left faces west");
            Assert.That(fz, Is.EqualTo(0).Within(Eps));
            (rx, rz) = StageMath.Right(Math.PI / 2);
            Assert.That(rx, Is.EqualTo(0).Within(Eps));
            Assert.That(rz, Is.EqualTo(-1).Within(Eps), "facing west, right is north");
        }

        [Test]
        public void YawToward_IsTheYawThatFacesThePoint()
        {
            Assert.That(StageMath.YawToward(0, 0, 0, -5), Is.EqualTo(0).Within(Eps), "north");
            Assert.That(StageMath.YawToward(0, 0, -5, 0), Is.EqualTo(Math.PI / 2).Within(Eps), "west is a left turn");
            Assert.That(StageMath.YawToward(0, 0, 5, 0), Is.EqualTo(-Math.PI / 2).Within(Eps), "east");
            Assert.That(Math.Abs(StageMath.YawToward(0, 0, 0, 5)), Is.EqualTo(Math.PI).Within(Eps), "south");
            // and Forward of that yaw points at the target
            double yaw = StageMath.YawToward(2, 3, 5, -1);
            var (fx, fz) = StageMath.Forward(yaw);
            double len = Math.Sqrt(3 * 3 + 4 * 4);
            Assert.That(fx, Is.EqualTo(3 / len).Within(1e-9));
            Assert.That(fz, Is.EqualTo(-4 / len).Within(1e-9));
        }

        [Test]
        public void Offset_MovesRightUpForwardInTheFrameOfAYaw()
        {
            Near(StageMath.Offset(new[] { 1.0, 2, 3 }, 0, 0.5, 1.5, 2), 1.5, 3.5, 1, "facing north");
            Near(StageMath.Offset(new[] { 1.0, 2, 3 }, Math.PI, 0.5, 1.5, 2), 0.5, 3.5, 5, "facing south: right is west, forward is +z");
            Near(StageMath.Offset(new[] { 0.0, 0, 0 }, Math.PI / 2, 1, 0, 2), -2, 0, -1, "facing west");
        }

        // ------------------------------------------------------------------ StageRef

        [Test]
        public void StageRef_BuildsFixedAndRelativePlaces_AndNeverMutates()
        {
            var fixedPoint = StageRef.At(1, 2, 3);
            Assert.That(fixedPoint.Id, Is.Null);
            Assert.That(fixedPoint.Space, Is.EqualTo(StageSpace.Absolute));
            var moved = fixedPoint.World(1, 1, 1);
            Assert.That((moved.A, moved.B, moved.C), Is.EqualTo((2.0, 3.0, 4.0)));
            Assert.That((fixedPoint.A, fixedPoint.B, fixedPoint.C), Is.EqualTo((1.0, 2.0, 3.0)), "the first ref is untouched");
            var up = fixedPoint.Up(0.5);
            Assert.That(up.B, Is.EqualTo(2.5));
            var local = fixedPoint.Faced(Math.PI).Local(1, 0, 2);
            Assert.That(local.Space, Is.EqualTo(StageSpace.Absolute), "a fixed point's local offset is worked out at once");
            Assert.That(local.A, Is.EqualTo(0).Within(1e-9));
            Assert.That(local.C, Is.EqualTo(5).Within(1e-9));

            var of = StageRef.Of("homeRadio");
            Assert.That(of.Id, Is.EqualTo("homeRadio"));
            Assert.That(of.Space, Is.EqualTo(StageSpace.World));
            var ofLocal = of.Local(0.4, 1.5, 1.8);
            Assert.That(ofLocal.Space, Is.EqualTo(StageSpace.Local));
            Assert.That((ofLocal.A, ofLocal.B, ofLocal.C), Is.EqualTo((0.4, 1.5, 1.8)));
            Assert.That(of.Space, Is.EqualTo(StageSpace.World), "the first ref is untouched");
            Assert.That(of.Up(1.1).B, Is.EqualTo(1.1));
            Assert.That(ofLocal.Up(0.2).B, Is.EqualTo(1.7).Within(1e-9), "Up keeps the space");
            Assert.That(ofLocal.Up(0.2).Space, Is.EqualTo(StageSpace.Local));
            Assert.That(of.Faced(1.2).Facing, Is.EqualTo(1.2));

            Assert.That(StageRef.Of(null), Is.Null);
            Assert.That(StageRef.Of(""), Is.Null);
            Assert.That(StageRef.At((double[])null), Is.Null);
            Assert.That(StageRef.At(new[] { 1.0, 2 }), Is.Null);
        }

        [Test]
        public void StageRef_ConvertsFromAStringAndATuple_AndPrintsWhatItIs()
        {
            StageRef a = "npc:seoyeon";
            Assert.That(a.Id, Is.EqualTo("npc:seoyeon"));
            StageRef b = (1.0, 2.0, 3.5);
            Assert.That((b.Id, b.A, b.B, b.C), Is.EqualTo(((string)null, 1.0, 2.0, 3.5)));
            Assert.That(b.ToString(), Is.EqualTo("(1, 2, 3.5)"));
            Assert.That(a.ToString(), Is.EqualTo("npc:seoyeon"));
            Assert.That(a.Local(0.4, 1.5, 1.8).ToString(), Is.EqualTo("npc:seoyeon local(0.4, 1.5, 1.8)"));
            Assert.That(a.World(0, 1, 0).ToString(), Is.EqualTo("npc:seoyeon world(0, 1, 0)"));
        }

        // ------------------------------------------------------------------ resolving

        [Test]
        public void TryResolve_FixedPoints_NeedNoLevel()
        {
            Assert.That(StageMath.TryResolve(StageRef.At(1, 2, 3), null, out var p), Is.True);
            Near(p, 1, 2, 3);
            Assert.That(StageMath.TryResolve(null, Places(), out p), Is.False);
            Assert.That(p, Is.Null);
        }

        [Test]
        public void TryResolve_RelativePlaces_UseTheObjectsPlaceAndFacing()
        {
            var find = Places(("door", new StageFrame(10, 5, -1, Math.PI / 2)));
            Assert.That(StageMath.TryResolve(StageRef.Of("door"), find, out var p), Is.True);
            Near(p, 10, 5, -1);
            Assert.That(StageMath.TryResolve(StageRef.Of("door").World(1, 2, 3), find, out p), Is.True);
            Near(p, 11, 7, 2, "world offsets ignore the facing");
            Assert.That(StageMath.TryResolve(StageRef.Of("door").Local(1, 1.5, 2), find, out p), Is.True);
            Near(p, 8, 6.5, -2, "facing west: forward is -x, right is -z");
            Assert.That(StageMath.TryResolve(StageRef.Of("door").Faced(0).Local(1, 1.5, 2), find, out p), Is.True);
            Near(p, 11, 6.5, -3, "Faced replaces the object's own yaw");
        }

        [Test]
        public void TryResolve_UnknownThrowingOrBrokenPlaces_AreNotFound()
        {
            Assert.That(StageMath.TryResolve(StageRef.Of("nobody"), Places(), out var p), Is.False);
            Assert.That(p, Is.Null);
            Assert.That(StageMath.TryResolve(StageRef.Of("x"), null, out p), Is.False, "no level to ask");
            Assert.That(StageMath.TryResolve(StageRef.Of("x"), _ => throw new InvalidOperationException("gone"), out p), Is.False, "a finder that throws is a miss");
            Assert.That(StageMath.TryResolve(StageRef.Of("x"), Places(("x", new StageFrame(double.NaN, 0, 0))), out p), Is.False, "NaN is not a place");
            Assert.That(p, Is.Null);
        }

        [Test]
        public void TryPose_ResolvesEyeTargetAndLens_OrSaysWhy()
        {
            var find = Places(("desk", new StageFrame(-1.6, 0, -3.3)));
            var shot = new StageShot("test.pose").From(StageRef.Of("desk").World(0, 1.5, 2)).Look(StageRef.Of("desk").Up(1.1)).Lens(38);
            Assert.That(StageMath.TryPose(shot, find, out var pose, out var why), Is.True, why);
            Near(pose.Eye, -1.6, 1.5, -1.3);
            Near(pose.Target, -1.6, 1.1, -3.3);
            Assert.That(pose.Fov, Is.EqualTo(38));

            Assert.That(StageMath.TryPose(null, find, out pose, out why), Is.False);
            Assert.That(why, Is.EqualTo("no shot"));
            Assert.That(StageMath.TryPose(new StageShot("test.a").From("nowhere").Look("desk"), find, out pose, out why), Is.False);
            StringAssert.StartsWith("eye not found: nowhere", why);
            Assert.That(pose, Is.Null);
            Assert.That(StageMath.TryPose(new StageShot("test.b").From(StageRef.At(0, 0, 0)).Look("nowhere"), find, out pose, out why), Is.False);
            StringAssert.StartsWith("target not found: nowhere", why);
            Assert.That(StageMath.TryPose(new StageShot("test.c").From(StageRef.At(0, 0, 0)), find, out pose, out why), Is.False);
            StringAssert.StartsWith("target not found", why);
            Assert.That(StageMath.TryPose(new StageShot("test.d").From("desk").Look("desk"), find, out pose, out why), Is.False);
            Assert.That(why, Is.EqualTo("the eye sits on its target"));
        }

        [Test]
        public void ClampFov_KeepsALensUsable()
        {
            Assert.That(StageMath.ClampFov(40), Is.EqualTo(40));
            Assert.That(StageMath.ClampFov(2), Is.EqualTo(8));
            Assert.That(StageMath.ClampFov(140), Is.EqualTo(90));
            Assert.That(StageMath.ClampFov(0), Is.EqualTo(40), "unset");
            Assert.That(StageMath.ClampFov(-5), Is.EqualTo(40));
            Assert.That(StageMath.ClampFov(double.NaN), Is.EqualTo(40));
        }

        [Test]
        public void Find_AnswersFromTheEngine_PlayerPointsNpcsSpawns()
        {
            var (host, _) = Rig();
            var player = StageMath.Find(host, "player");
            Assert.That(player.HasValue, Is.True);
            Assert.That((player.Value.X, player.Value.Y, player.Value.Z, player.Value.Yaw), Is.EqualTo((host.PlayerX, host.PlayerY, host.PlayerZ, host.PlayerYaw)));

            var radio = host.Point("homeRadio");
            var f = StageMath.Find(host, "homeRadio");
            Assert.That((f.Value.X, f.Value.Y, f.Value.Z), Is.EqualTo((radio.X, radio.Y, radio.Z)));
            Assert.That(StageMath.Find(host, "point:homeRadio").Value.X, Is.EqualTo(radio.X));
            Assert.That(StageMath.Find(host, "npc:homeRadio"), Is.Null, "a prefix asks for that kind only");

            var seoyeon = host.Person("seoyeon");
            f = StageMath.Find(host, "npc:seoyeon");
            Assert.That((f.Value.X, f.Value.Z), Is.EqualTo((seoyeon.X, seoyeon.Z)));
            Assert.That(f.Value.Y, Is.EqualTo(host.PlayerY), "IStoryPerson has no height: the player's floor");
            Assert.That(StageMath.Find(host, "seoyeon").HasValue, Is.True, "bare ids search points, then NPCs, then spawns");

            Assert.That(host.TryGetSpawn("lobby", out var sx, out var sy, out var sz, out var syaw), Is.True);
            f = StageMath.Find(host, "spawn:lobby");
            Assert.That((f.Value.X, f.Value.Y, f.Value.Z, f.Value.Yaw), Is.EqualTo((sx, sy, sz, syaw)));
            Assert.That(StageMath.Find(host, "lobby").HasValue, Is.True);

            Assert.That(StageMath.Find(host, "nobody"), Is.Null);
            Assert.That(StageMath.Find(host, ""), Is.Null);
            Assert.That(StageMath.Find(host, null), Is.Null);
            Assert.That(StageMath.Find(null, "player"), Is.Null);
        }

        [Test]
        public void AShotRelativeToALevelPoint_ResolvesAgainstTheRealLevelData()
        {
            var (host, _) = Rig();
            var radio = host.Point("homeRadio");
            // from 1.5 m south of the radio and half a metre to the west of it, at eye height, onto the radio
            var shot = new StageShot("test.radio", "apartment")
                .From(StageRef.Of("homeRadio").Faced(Math.PI).Local(0.5, 1.2, 1.5))
                .Look(StageRef.Of("homeRadio").Up(0.9)).Lens(32);
            Assert.That(StageMath.TryPose(shot, id => StageMath.Find(host, id), out var pose, out var why), Is.True, why);
            Near(pose.Eye, radio.X - 0.5, radio.Y + 1.2, radio.Z + 1.5, "eye");
            Near(pose.Target, radio.X, radio.Y + 0.9, radio.Z, "target");
            var cam = pose.ToCameraShot();
            Assert.That((cam.X, cam.Y, cam.Z, cam.TargetX, cam.TargetY, cam.TargetZ, cam.Fov),
                Is.EqualTo((pose.Eye[0], pose.Eye[1], pose.Eye[2], pose.Target[0], pose.Target[1], pose.Target[2], 32.0)));
        }

        // ------------------------------------------------------------------ the pose over time

        static StageCam Cam(StagePush push = null, double hand = 0) =>
            new StageCam { Id = "test", Base = new StagePose(new[] { 0.0, 1.5, 0 }, new[] { 0.0, 1.5, -4 }, 40), Push = push, Hand = hand };

        [Test]
        public void PoseAt_WithoutAPushOrDrift_IsTheShotItself_AndNeverSharesItsArrays()
        {
            var cam = Cam();
            var pose = StageMath.PoseAt(cam, 3.3, false);
            Near(pose.Eye, 0, 1.5, 0);
            Near(pose.Target, 0, 1.5, -4);
            Assert.That(pose.Fov, Is.EqualTo(40));
            pose.Eye[0] = 99; pose.Target[0] = 99;
            Assert.That(cam.Base.Eye[0], Is.EqualTo(0), "the base pose is not handed out");
            Assert.That(cam.Base.Target[0], Is.EqualTo(0));
        }

        [Test]
        public void PoseAt_ADolly_MovesTheEyeTowardTheTarget_EasedOut_AndHoldsItsEnd()
        {
            var cam = Cam(new StagePush { Dolly = 1, Seconds = 4 });
            Near(StageMath.PoseAt(cam, 0, false).Eye, 0, 1.5, 0, "starts on the shot");
            var half = StageMath.PoseAt(cam, 2, false);
            Assert.That(half.Eye[2], Is.EqualTo(-0.75).Within(1e-9), "ease-out: three quarters of the way at half time");
            Near(half.Target, 0, 1.5, -4, "a dolly leaves the target alone");
            Near(StageMath.PoseAt(cam, 4, false).Eye, 0, 1.5, -1, "the end");
            Near(StageMath.PoseAt(cam, 400, false).Eye, 0, 1.5, -1, "and it stays there");
            var linear = Cam(new StagePush { Dolly = 1, Seconds = 4, Ease = "linear" });
            Assert.That(StageMath.PoseAt(linear, 2, false).Eye[2], Is.EqualTo(-0.5).Within(1e-9));
        }

        [Test]
        public void PoseAt_ADolly_NeverPutsTheLensOnTheSubject()
        {
            var cam = Cam(new StagePush { Dolly = 50, Seconds = 1 });
            var end = StageMath.PoseAt(cam, 1, false);
            Assert.That(StageMath.Distance(end.Eye, end.Target), Is.EqualTo(StageMath.MinLensGap).Within(1e-9));
            var back = StageMath.PoseAt(Cam(new StagePush { Dolly = -2, Seconds = 1 }), 1, false);
            Assert.That(back.Eye[2], Is.EqualTo(2).Within(1e-9), "a negative dolly pulls back");
        }

        [Test]
        public void PoseAt_TruckAndRise_MoveEyeAndTargetTogether_AndTheLensCanZoom()
        {
            var cam = Cam(new StagePush { Truck = 0.5, Rise = 0.2, FovTo = 30, Seconds = 2 });
            var end = StageMath.PoseAt(cam, 2, false);
            Near(end.Eye, 0.5, 1.7, 0, "looking north, right is east");
            Near(end.Target, 0.5, 1.7, -4);
            Assert.That(end.Fov, Is.EqualTo(30).Within(1e-9));
            Assert.That(StageMath.PoseAt(cam, 0, false).Fov, Is.EqualTo(40).Within(1e-9));
            // a shot straight down has no flat right: it falls back to east and does not blow up
            var down = new StageCam { Base = new StagePose(new[] { 0.0, 5, 0 }, new[] { 0.0, 0, 0 }, 40), Push = new StagePush { Truck = 1, Seconds = 1 } };
            Near(StageMath.PoseAt(down, 1, false).Eye, 1, 5, 0);
        }

        [Test]
        public void PoseAt_Still_IsTheEndOfThePush_WithNoDrift_AtOnce()
        {
            var cam = Cam(new StagePush { Dolly = 1, Seconds = 6 }, hand: 0.05);
            var still = StageMath.PoseAt(cam, 0, true);
            Near(still.Eye, 0, 1.5, -1, "reduce motion: the last framing from the first frame");
            Near(still.Target, 0, 1.5, -4, "and no handheld drift");
            var later = StageMath.PoseAt(cam, 3.7, true);
            Near(later.Eye, 0, 1.5, -1);
            Near(later.Target, 0, 1.5, -4, "nothing moves over time");

            var settled = Cam(new StagePush { Dolly = 1, Seconds = 6 });
            settled.Settled = true;
            Near(StageMath.PoseAt(settled, 0, false).Eye, 0, 1.5, -1, "an outer shot put back sits on its end");
        }

        [Test]
        public void PoseAt_HandheldDrift_IsSmallAndOnlyOnTheTarget()
        {
            var cam = Cam(hand: 0.02);
            double worst = 0;
            for (double t = 0; t < 30; t += 0.05)
            {
                var pose = StageMath.PoseAt(cam, t, false);
                Near(pose.Eye, 0, 1.5, 0, "the eye stays put");
                worst = Math.Max(worst, StageMath.Distance(pose.Target, cam.Base.Target));
            }
            Assert.That(worst, Is.GreaterThan(0.005), "it does drift");
            Assert.That(worst, Is.LessThan(0.02 * 2.2), "by about its amount, never a swing");
        }

        [Test]
        public void PoseAt_ATrackingShot_ReadsItsTargetEveryFrame_UnlessStillOrBroken()
        {
            double x = 0;
            var cam = Cam();
            cam.LiveTarget = () => new[] { x, 1.5, -4.0 };
            x = 2;
            Assert.That(StageMath.PoseAt(cam, 1, false).Target[0], Is.EqualTo(2));
            x = 3;
            Assert.That(StageMath.PoseAt(cam, 1.1, false).Target[0], Is.EqualTo(3));
            Assert.That(StageMath.PoseAt(cam, 1.2, true).Target[0], Is.EqualTo(0), "reduce motion: the shot does not follow");
            cam.LiveTarget = () => throw new InvalidOperationException("gone");
            Assert.That(StageMath.PoseAt(cam, 1, false).Target[0], Is.EqualTo(0), "falls back to the shot's own target");
            cam.LiveTarget = () => new[] { double.NaN, 0, 0 };
            Assert.That(StageMath.PoseAt(cam, 1, false).Target[0], Is.EqualTo(0));
            cam.LiveTarget = () => null;
            Assert.That(StageMath.PoseAt(cam, 1, false).Target[0], Is.EqualTo(0));
        }

        [Test]
        public void Blend_EasesFromOnePoseToAnother()
        {
            var a = new StagePose(new[] { 0.0, 0, 0 }, new[] { 0.0, 0, -1 }, 30);
            var b = new StagePose(new[] { 4.0, 2, 0 }, new[] { 4.0, 2, -3 }, 50);
            Near(StageMath.Blend(a, b, 0).Eye, 0, 0, 0);
            Near(StageMath.Blend(a, b, 1).Eye, 4, 2, 0);
            var mid = StageMath.Blend(a, b, 0.5);
            Near(mid.Eye, 2, 1, 0, "in-out is half way at half time");
            Near(mid.Target, 2, 1, -2);
            Assert.That(mid.Fov, Is.EqualTo(40).Within(1e-9));
            Assert.That(StageMath.Blend(a, b, 0.25).Eye[0], Is.LessThan(1), "slow out of the first pose");
            Assert.That(StageMath.Blend(a, b, 0.25, "linear").Eye[0], Is.EqualTo(1).Within(1e-9));
            Assert.That(StageMath.Blend(a, b, 7).Fov, Is.EqualTo(50).Within(1e-9), "k is clamped");
            Assert.That(StageMath.Blend(null, b, 0.3), Is.SameAs(b), "nothing to blend from");
            Assert.That(StageMath.Ease("no such ease", 0.5), Is.EqualTo(0.5).Within(1e-9), "unknown names ease in-out");
        }

        [Test]
        public void ReactSeconds_StaysBetweenSixTenthsAndOneAndAHalfSeconds()
        {
            Assert.That(StageMath.ReactSeconds(0.9, false), Is.EqualTo(0.9));
            Assert.That(StageMath.ReactSeconds(0.1, false), Is.EqualTo(StageMath.ReactMin));
            Assert.That(StageMath.ReactSeconds(9, false), Is.EqualTo(StageMath.ReactMax));
            Assert.That(StageMath.ReactSeconds(0, false), Is.EqualTo(StageMath.ReactDefault));
            Assert.That(StageMath.ReactSeconds(double.NaN, false), Is.EqualTo(StageMath.ReactDefault));
            Assert.That(StageMath.ReactSeconds(1.4, true), Is.EqualTo(StageMath.ReactMin), "reduce motion: a cut needs no settling time");
            Assert.That((StageMath.ReactMin, StageMath.ReactMax), Is.EqualTo((0.6, 1.5)));
        }

        [Test]
        public void LineSeconds_IsTheGivenTimeOrReadingTime()
        {
            Assert.That(StageMath.LineSeconds("잠깐만요.", 2500), Is.EqualTo(2.5));
            Assert.That(StageMath.LineSeconds("잠깐만요.", 10), Is.EqualTo(0.3), "never a flash");
            Assert.That(StageMath.LineSeconds("네.", null), Is.EqualTo(1.6), "short lines still get read");
            Assert.That(StageMath.LineSeconds("정전인가 봐요. 나는 초 하나 켜 놨어요.", null), Is.EqualTo(1.2 + 17 * 0.07).Within(1e-9), "spaces are not read");
            Assert.That(StageMath.LineSeconds(new string('가', 400), null), Is.EqualTo(6), "and long ones do not hold the scene");
            Assert.That(StageMath.LineSeconds(null, null), Is.EqualTo(1.6));
        }

        // ------------------------------------------------------------------ StageShot and the catalogue

        [Test]
        public void StageShot_IsBuiltFluently()
        {
            var shot = new StageShot("test.fluent", "store")
                .From(StageRef.Of("storeCounter").World(-2, 1.6, 1)).Look(StageRef.Of("npc:clerk").Up(1.5)).Lens(36)
                .Pushed(dolly: 0.4, seconds: 5).Tripod().Tracking().Need("power", "off").Shows("the clerk behind the dark counter");
            Assert.That((shot.Id, shot.Level, shot.Fov, shot.Hand, shot.Track), Is.EqualTo(("test.fluent", "store", 36.0, 0.0, true)));
            Assert.That((shot.Push.Dolly, shot.Push.Seconds, shot.Push.Ease), Is.EqualTo((0.4, 5.0, "out")));
            Assert.That((string)shot.Needs["power"], Is.EqualTo("off"));
            Assert.That(shot.Note, Is.EqualTo("the clerk behind the dark counter"));
            Assert.That(shot.ShowPlayer, Is.False, "the player's own body is out of a held frame unless asked");
            Assert.That(new StageShot("test.default").Hand, Is.GreaterThan(0), "a held shot breathes a little by default");
            StringAssert.StartsWith("test.fluent @store: storeCounter world(-2, 1.6, 1) -> npc:clerk world(0, 1.5, 0) fov 36", shot.ToString());
        }

        [Test]
        public void Catalogue_RegistersFindsReplacesAndRemoves()
        {
            int before = StageShots.Count;
            var a = new StageShot("test.cat.a", "apartment");
            Assert.That(StageShots.Register(a), Is.SameAs(a), "Register hands the shot back (static readonly fields)");
            Assert.That(StageShots.Find("test.cat.a"), Is.SameAs(a));
            Assert.That(StageShots.Count, Is.EqualTo(before + 1));
            StageShots.Register(a);
            Assert.That(StageShots.Count, Is.EqualTo(before + 1), "the same shot again changes nothing");
            Assert.That(StageShots.Clashes, Has.None.EqualTo("test.cat.a"));

            var again = new StageShot("test.cat.a", "office");
            StageShots.Register(again);
            Assert.That(StageShots.Find("test.cat.a"), Is.SameAs(again), "a second shot under the id replaces the first");
            Assert.That(StageShots.Clashes, Has.Some.EqualTo("test.cat.a"), "and the slip is remembered");

            Assert.That(StageShots.Remove("test.cat.a"), Is.True);
            Assert.That(StageShots.Find("test.cat.a"), Is.Null);
            Assert.That(StageShots.Clashes, Has.None.EqualTo("test.cat.a"));
            Assert.That(StageShots.Remove("test.cat.a"), Is.False);
            Assert.That(StageShots.Count, Is.EqualTo(before));

            Assert.That(StageShots.Register((StageShot)null), Is.Null);
            Assert.Throws<ArgumentException>(() => StageShots.Register(new StageShot()));
            Assert.That(StageShots.Find(null), Is.Null);
            Assert.That(StageShots.Remove(null), Is.False);
        }

        [Test]
        public void Catalogue_ListsByLevel_InIdOrder_WithTheShotsForAnyLevel()
        {
            StageShots.Register(new StageShot("test.z", "apartment"), new StageShot("test.a", "apartment"), new StageShot("test.m", "store"), new StageShot("test.any"));
            var apartment = StageShots.ForLevel("apartment").Where(s => s.Id.StartsWith("test.")).Select(s => s.Id).ToList();
            Assert.That(apartment, Is.EqualTo(new[] { "test.a", "test.any", "test.z" }));
            var store = StageShots.ForLevel("store").Where(s => s.Id.StartsWith("test.")).Select(s => s.Id).ToList();
            Assert.That(store, Is.EqualTo(new[] { "test.any", "test.m" }));
            var all = StageShots.All.Select(s => s.Id).ToList();
            Assert.That(all, Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal));
        }

        [Test]
        public void Discover_RegistersShotsHeldInStaticFields_OncePerAssembly()
        {
            StageShots.ResetRuntime();
            int fields = StageShots.Discover(typeof(StagingShotTests).Assembly);
            Assert.That(fields, Is.GreaterThanOrEqualTo(2), "the single field and the array");
            Assert.That(StageShots.Find("test.field"), Is.SameAs(FieldShot));
            Assert.That(StageShots.Find("test.list.a"), Is.SameAs(FieldShots[0]));
            Assert.That(StageShots.Find("test.list.b"), Is.SameAs(FieldShots[1]));
            Assert.That(StageShots.Discover(typeof(StagingShotTests).Assembly), Is.EqualTo(0), "walked already");
            StageShots.ResetRuntime();
            Assert.That(StageShots.Discover(typeof(StagingShotTests).Assembly), Is.EqualTo(fields), "play mode started: it walks again");
            Assert.That(StageShots.Clashes.Where(id => id.StartsWith("test.")), Is.Empty, "the same fields again are not a clash");
        }

        // ------------------------------------------------------------------ guards for the scene streams

        /// <summary>The game's own catalogue: every static StageShot field of the runtime assembly.</summary>
        static List<StageShot> GameShots()
        {
            StageShots.ResetRuntime();
            StageShots.Discover(typeof(Stage).Assembly);
            return StageShots.All.Where(s => !s.Id.StartsWith("test.", StringComparison.Ordinal)).ToList();
        }

        static bool NeedsARun(StageRef r) =>
            r != null && r.Id != null && (r.Id == "player" || r.Id.StartsWith("actor:", StringComparison.Ordinal) || r.Id.StartsWith("obj:", StringComparison.Ordinal));

        [Test]
        public void EveryCataloguedShot_IsWellFormed()
        {
            var problems = new List<string>();
            foreach (var s in GameShots())
            {
                if (s.Eye == null) problems.Add($"{s.Id}: no eye (From)");
                if (s.Target == null) problems.Add($"{s.Id}: no target (Look)");
                if (s.Level != null && Array.IndexOf(StageShots.Levels, s.Level) < 0) problems.Add($"{s.Id}: unknown level '{s.Level}'");
                if (s.Fov < 15 || s.Fov > 75) problems.Add($"{s.Id}: fov {s.Fov} (15..75)");
                if (s.Hand < 0 || s.Hand > 0.06) problems.Add($"{s.Id}: handheld drift {s.Hand} m (0..0.06)");
                if (s.Push != null && (s.Push.Seconds <= 0 || s.Push.Seconds > 30)) problems.Add($"{s.Id}: push over {s.Push.Seconds} s");
                if (s.Push != null && s.Push.Ease != null && !StoryCine.Eases.ContainsKey(s.Push.Ease)) problems.Add($"{s.Id}: unknown ease '{s.Push.Ease}'");
                if (s.Id.Any(char.IsWhiteSpace) || s.Id.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) problems.Add($"{s.Id}: the id is also the screenshot's file name");
            }
            foreach (var id in StageShots.Clashes.Where(id => !id.StartsWith("test.", StringComparison.Ordinal))) problems.Add($"{id}: two different shots share this id");
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void EveryCataloguedShot_ResolvesAgainstItsLevelData()
        {
            var problems = new List<string>();
            foreach (var group in GameShots().Where(s => s.Level != null && Array.IndexOf(StageShots.Levels, s.Level) >= 0).GroupBy(s => s.Level))
            {
                var (host, _) = Rig(group.Key, null);
                if (!host.Current.FromJson) continue; // no level data here
                foreach (var s in group)
                {
                    if (NeedsARun(s.Eye) || NeedsARun(s.Target)) continue; // the player, an actor or a scene object: StageQa checks those in play mode
                    if (!StageMath.TryPose(s, id => StageMath.Find(host, id), out var pose, out var why)) { problems.Add($"{s.Id} @{s.Level}: {why}"); continue; }
                    double d = StageMath.Distance(pose.Eye, pose.Target);
                    if (StageCheck.OddLens(pose.Fov, d)) problems.Add($"{s.Id} @{s.Level}: fov {pose.Fov}, {d:0.00} m from eye to target");
                    if (s.Needs != null)
                        foreach (var key in s.Needs.Keys)
                            if (!host.Current.Accepts.ContainsKey(key)) problems.Add($"{s.Id} @{s.Level}: the level has no state '{key}'");
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
