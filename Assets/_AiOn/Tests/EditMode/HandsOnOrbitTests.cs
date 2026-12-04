// 손으로 익히기: the orbit camera's rules (Game/HandsOn/OrbitState.cs). A drag turns the view the way the hand goes, a
// release coasts and settles, the wheel zooms towards a clamped target, the view buttons ease the short way round, and
// with reduce motion every change is a cut.
using System;
using AiOn.Game.HandsOn;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class HandsOnOrbitTests
    {
        const double Dt = 1 / 60.0;

        static void Run(OrbitState o, double seconds) { for (double t = 0; t < seconds; t += Dt) o.Tick(Dt); }

        [Test]
        public void Wrap_KeepsDegreesInOneTurn()
        {
            Assert.That(OrbitState.Wrap(190), Is.EqualTo(-170).Within(1e-9));
            Assert.That(OrbitState.Wrap(-190), Is.EqualTo(170).Within(1e-9));
            Assert.That(OrbitState.Wrap(-180), Is.EqualTo(180).Within(1e-9));
            Assert.That(OrbitState.Wrap(720 + 15), Is.EqualTo(15).Within(1e-9));
        }

        [Test]
        public void ADrag_TurnsTheObjectWithTheHand_AndPitchStopsAtItsLimits()
        {
            var o = new OrbitState(0, 8, 1.4);
            o.Grab();
            o.Drag(100, 0, Dt);
            Assert.That(o.Yaw, Is.EqualTo(100 * OrbitState.DegPerPixel).Within(1e-9), "the object follows the hand: seen from the camera +x is on the left, so the yaw grows");
            Assert.That(o.Dragging, Is.True);
            o.Drag(0, -5000, Dt);
            Assert.That(o.Pitch, Is.EqualTo(o.MaxPitch), "never over the top");
            o.Drag(0, 5000, Dt);
            Assert.That(o.Pitch, Is.EqualTo(o.MinPitch), "never under the floor");
        }

        [Test]
        public void ARelease_Coasts_ThenSettles()
        {
            var o = new OrbitState();
            o.Grab();
            for (int i = 0; i < 6; i++) o.Drag(10, 0, Dt);
            double at = o.Yaw;
            o.Release();
            Assert.That(o.Dragging, Is.False);
            Assert.That(o.Moving, Is.True, "a fling keeps turning");
            o.Tick(Dt);
            Assert.That(o.Yaw, Is.GreaterThan(at), "the same way the drag went");
            Run(o, 3);
            Assert.That(o.Moving, Is.False, "friction stops it");
            double coast = Math.Abs(OrbitState.Wrap(o.Yaw - at));
            Assert.That(coast, Is.InRange(8, 45), "a short glide, not a spin");
            double rest = o.Yaw;
            Run(o, 0.5);
            Assert.That(o.Yaw, Is.EqualTo(rest), "and it stays where it stopped");
        }

        [Test]
        public void ACarefulPlacement_StaysPut_AndReduceMotionNeverCoasts()
        {
            var o = new OrbitState();
            o.Grab();
            o.Drag(0.5, 0, Dt);
            o.Release();
            Assert.That(o.Moving, Is.False, "a slow drag is a placement, not a fling");

            var r = new OrbitState { ReduceMotion = true };
            r.Grab();
            for (int i = 0; i < 6; i++) r.Drag(20, 5, Dt);
            double yaw = r.Yaw, pitch = r.Pitch;
            r.Release();
            Assert.That(r.Moving, Is.False);
            Run(r, 1);
            Assert.That(r.Yaw, Is.EqualTo(yaw));
            Assert.That(r.Pitch, Is.EqualTo(pitch));
        }

        [Test]
        public void TheFling_HasATopSpeed_AndStopsAtThePitchLimit()
        {
            var o = new OrbitState();
            o.Grab();
            for (int i = 0; i < 6; i++) o.Drag(900, -900, Dt);
            double at = o.Yaw;
            o.Release();
            o.Tick(Dt);
            Assert.That(Math.Abs(OrbitState.Wrap(o.Yaw - at)), Is.LessThanOrEqualTo(OrbitState.MaxFling * Dt + 1e-6));
            Run(o, 3);
            Assert.That(o.Pitch, Is.EqualTo(o.MaxPitch), "it stops at the limit, it does not bounce");
            Assert.That(o.Moving, Is.False);
        }

        [Test]
        public void TheWheel_ZoomsTowardsATarget_InsideTheLimits()
        {
            var o = new OrbitState(0, 8, 1.4) { MinDistance = 0.3, MaxDistance = 2.6 };
            o.Zoom(1);
            Assert.That(o.ZoomTarget, Is.EqualTo(1.4 * OrbitState.ZoomStep).Within(1e-9));
            Assert.That(o.Distance, Is.EqualTo(1.4), "it eases, it does not jump");
            Assert.That(o.Moving, Is.True);
            Run(o, 1);
            Assert.That(o.Distance, Is.EqualTo(o.ZoomTarget).Within(1e-6));
            Assert.That(o.Moving, Is.False);
            o.Zoom(100);
            Assert.That(o.ZoomTarget, Is.EqualTo(0.3), "never through the object");
            o.Zoom(-100);
            Assert.That(o.ZoomTarget, Is.EqualTo(2.6), "never out of the studio");

            var r = new OrbitState(0, 8, 1.4) { ReduceMotion = true };
            r.Zoom(1);
            Assert.That(r.Distance, Is.EqualTo(1.4 * OrbitState.ZoomStep).Within(1e-9), "reduce motion: a cut");
        }

        [Test]
        public void AViewButton_EasesTheShortWayRound_AndAGrabTakesOver()
        {
            var o = new OrbitState(170, 8, 1.4);
            o.Go(-170, 8, 1.4, 0, 0.3, 0, 0.5);
            Assert.That(o.Going, Is.True);
            Run(o, 0.25);
            Assert.That(Math.Abs(o.Yaw), Is.GreaterThan(170), "through 180, not back through 0");
            Run(o, 0.4);
            Assert.That(o.Going, Is.False);
            Assert.That(o.Yaw, Is.EqualTo(-170).Within(1e-6));
            Assert.That(o.CenterY, Is.EqualTo(0.3).Within(1e-9));

            o.Go(OrbitState.Preset(OrbitState.Side, 1.4), 0.5);
            Run(o, 0.1);
            o.Grab();
            Assert.That(o.Going, Is.False, "the hand takes over at once");
            double yaw = o.Yaw;
            o.Release();
            Run(o, 0.5);
            Assert.That(o.Yaw, Is.EqualTo(yaw), "and the ease does not come back");

            var r = new OrbitState(0, 8, 1.4) { ReduceMotion = true };
            r.Go(OrbitState.Preset(OrbitState.Back, 1.2), 0.5);
            Assert.That(r.Going, Is.False, "reduce motion: a cut");
            Assert.That(r.Yaw, Is.EqualTo(180).Within(1e-9));
            Assert.That(r.Distance, Is.EqualTo(1.2).Within(1e-9));
        }

        [Test]
        public void ThePresets_AndTheViewTheCameraIsAt()
        {
            Assert.That(OrbitState.Preset(OrbitState.Front, 1).Yaw, Is.EqualTo(0));
            Assert.That(OrbitState.Preset(OrbitState.Side, 1).Yaw, Is.EqualTo(90));
            Assert.That(OrbitState.Preset(OrbitState.Back, 1).Yaw, Is.EqualTo(180));
            Assert.That(OrbitState.Preset(OrbitState.Top, 1).Pitch, Is.EqualTo(OrbitState.TopPitch));
            Assert.That(OrbitState.Preset("anything else", 1).Id, Is.EqualTo(OrbitState.Front));

            var o = new OrbitState();
            foreach (var id in new[] { OrbitState.Front, OrbitState.Side, OrbitState.Back, OrbitState.Top })
            {
                o.Cut(OrbitState.Preset(id, 1.4));
                Assert.That(o.Nearest(), Is.EqualTo(id));
            }
            o.Cut(45, 8, 1.4, 0, 0, 0);
            Assert.That(o.Nearest(), Is.EqualTo(OrbitState.Free));
            o.Cut(-90, 8, 1.4, 0, 0, 0);
            Assert.That(o.Nearest(), Is.EqualTo(OrbitState.Side), "either side is a side view");
            o.Cut(0, 45, 1.4, 0, 0, 0);
            Assert.That(o.Nearest(), Is.EqualTo(OrbitState.Free));
        }

        [Test]
        public void TheEye_SitsOnTheSphere_AndFacingTellsWhatLooksAtTheCamera()
        {
            var o = new OrbitState();
            o.Cut(0, 0, 2, 0, 1, 0);
            o.Eye(out var x, out var y, out var z);
            Assert.That(new[] { x, y, z }, Is.EqualTo(new[] { 0, 1, 2.0 }).Within(1e-9), "yaw 0 looks at the front from +z");
            o.Cut(90, 0, 2, 0, 1, 0);
            o.Eye(out x, out y, out z);
            Assert.That(new[] { x, y, z }, Is.EqualTo(new[] { 2, 1, 0.0 }).Within(1e-9), "yaw 90 from +x");
            Assert.That(o.Facing(1, 0, 0), Is.EqualTo(1).Within(1e-9));
            Assert.That(o.Facing(-3, 0, 0), Is.EqualTo(-1).Within(1e-9), "turned away");
            Assert.That(o.Facing(0, 0, 1), Is.EqualTo(0).Within(1e-9), "edge on");
            Assert.That(o.Facing(0, 0, 0), Is.EqualTo(0));

            o.Toward(1, 0, 0, out var yaw, out var pitch);
            Assert.That(yaw, Is.EqualTo(90).Within(1e-9));
            Assert.That(pitch, Is.EqualTo(0).Within(1e-9));
            o.Toward(0, 1, 0, out yaw, out pitch);
            Assert.That(yaw, Is.EqualTo(o.Yaw), "straight up has no side: the yaw stays");
            Assert.That(pitch, Is.EqualTo(o.MaxPitch), "inside the limits");
        }

        [Test]
        public void TheArrowKeys_Nudge_AndNothingMovesWithoutTime()
        {
            var o = new OrbitState(0, 8, 1.4);
            o.Go(90, 8, 1.4, 0, 0, 0, 1);
            o.Nudge(5, 200);
            Assert.That(o.Going, Is.False);
            Assert.That(o.Yaw, Is.EqualTo(5).Within(1e-9));
            Assert.That(o.Pitch, Is.EqualTo(o.MaxPitch));
            Assert.That(o.Tick(0), Is.False);
            Assert.That(OrbitState.Smoother(0), Is.EqualTo(0));
            Assert.That(OrbitState.Smoother(1), Is.EqualTo(1));
            Assert.That(OrbitState.Smoother(0.5), Is.EqualTo(0.5).Within(1e-9));
        }
    }
}
