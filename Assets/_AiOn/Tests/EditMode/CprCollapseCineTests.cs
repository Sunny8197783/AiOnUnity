// The grandfather's collapse as a cutscene (Story/CprCollapseCine.cs, final playtest "할아버지 쓰러지는것도 컷씬으로"):
// the shots (length, the hand-over onto the CPR framing, still framings under reduced motion), the captions (never the
// story's own collapse line again), and the scene on a host that draws cutscenes, played out and skipped: either way
// the grandfather lies where the CPR screen expects him, the camera is on its framing and the extras are gone.
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Story;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class CprCollapseCineTests
    {
        sealed class Fx : ICineFx
        {
            public readonly List<string> Log = new();
            public void Overlay(bool on) => Log.Add("overlay " + (on ? "on" : "off"));
            public void Title(IReadOnlyList<string> lines) { }
            public void TitleOut() { }
            public void Fill(double x, double y, double z, double intensity, string color) { }
            public IDisposable Missile(double[] from, double[] to, double seconds) => null;
        }

        // the shelter's "spot" spawn (shelter-level.json)
        static readonly CprCollapseCine.Spot Shelter = new(-0.6, 0, 5.3, 0.45);

        static (FakeStoryHost host, StoryContext ctx, Fx fx) Live()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(11));
            host.G.Chapter = "dday";
            host.G.Minute = DDay.Alert + 20;
            var fx = new Fx();
            ctx.Cine = new StoryCine(ctx, fx);
            return (host, ctx, fx);
        }

        static void Near(double a, double b, string what) => Assert.That(a, Is.EqualTo(b).Within(1e-6), what);

        static FakePerson Grandfather(FakeStoryHost host) =>
            (FakePerson)host.Calls("spawnPerson").Single(c => c.Text == CprScene.Model).Data;

        // ------------------------------------------------------------------ shots

        [Test]
        public void ElderCompanion_StandsClearOfTheGrandfather()
        {
            // 박 소장 by 304호 어르신 on day 0 (UnityStoryHost.ElderCompanion): never over the body in the CPR framing
            double cx = UnityStoryHost.CompanionX, cz = UnityStoryHost.CompanionZ;
            double Dist(double x, double z) => Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
            Assert.That(Dist(Shelter.FeetX, Shelter.FeetZ), Is.GreaterThan(1.2), "from his feet");
            Assert.That(Dist(Shelter.Mx, Shelter.Mz), Is.GreaterThan(1.2), "from his middle");
        }

        [Test]
        public void FourShots_SixToTwelveSeconds_EndingOnTheCprFraming()
        {
            var shots = CprCollapseCine.Shots(Shelter, null, null, rm: false);
            Assert.That(shots, Has.Count.EqualTo(4));
            Assert.That(CprCollapseCine.Duration(shots), Is.InRange(6.0, 12.0));
            var last = shots[^1];
            var end = StoryCine.Pose(last, 1, last.Dur);
            var h = CprCollapseCine.Handover(Shelter);
            Near(end.P[0], h.X, "eye x"); Near(end.P[1], h.Y, "eye y"); Near(end.P[2], h.Z, "eye z");
            Near(end.T[0], h.TargetX, "target x"); Near(end.T[1], h.TargetY, "target y"); Near(end.T[2], h.TargetZ, "target z");
            Near(end.Fov.Value, h.Fov, "fov");
            Assert.That(last.Cam.Hand, Is.EqualTo(0), "no sway on the hand-over: the CPR framing takes the same pose");
            var start = StoryCine.Pose(last, 0, 0);
            double d0 = Math.Sqrt(Math.Pow(start.P[0] - Shelter.Mx, 2) + Math.Pow(start.P[2] - Shelter.Mz, 2));
            double d1 = Math.Sqrt(Math.Pow(end.P[0] - Shelter.Mx, 2) + Math.Pow(end.P[2] - Shelter.Mz, 2));
            Assert.That(d1, Is.LessThan(d0), "a push in, not a pull out");
        }

        [Test]
        public void TheHandover_IsTheFramingCprSceneAlwaysUsed()
        {
            var e = Shelter;
            double fx = -Math.Sin(e.Yaw), fz = -Math.Cos(e.Yaw);
            double mx = e.X + fx * CprScene.ManAhead, mz = e.Z + fz * CprScene.ManAhead;
            var h = CprCollapseCine.Handover(e);
            Near(h.X, e.X - fx * 0.4, "x"); Near(h.Y, e.Y + 1.6, "y"); Near(h.Z, e.Z - fz * 0.4, "z");
            Near(h.TargetX, mx, "tx"); Near(h.TargetY, e.Y + 0.25, "ty"); Near(h.TargetZ, mz, "tz");
            Assert.That(h.Fov, Is.EqualTo(55));
            double yaw = e.Yaw + Math.PI * 0.5;
            Near(e.FeetX, mx - Math.Sin(yaw) * CprScene.HalfBody, "feet x");
            Near(e.FeetZ, mz - Math.Cos(yaw) * CprScene.HalfBody, "feet z");
        }

        [Test]
        public void ReducedMotion_StillFramings_NoSway_NoTip()
        {
            var moving = CprCollapseCine.Shots(Shelter, null, null, rm: false);
            var still = CprCollapseCine.StillShots(CprCollapseCine.Shots(Shelter, null, null, rm: true));
            Assert.That(still, Has.Count.EqualTo(moving.Count));
            for (int i = 0; i < still.Count; i++)
            {
                var c = still[i].Cam;
                Assert.That(c.P, Has.Count.EqualTo(1), $"shot {i}");
                Assert.That(c.T, Has.Count.EqualTo(1), $"shot {i}");
                Assert.That(c.Hand, Is.EqualTo(0), $"shot {i}");
                Assert.That(c.Fov[0], Is.EqualTo(c.Fov[1]), $"shot {i}");
            }
            var end = StoryCine.Pose(still[^1], 1, still[^1].Dur);
            Near(end.P[1], CprCollapseCine.Handover(Shelter).Y, "the still ending is the CPR framing too");
            // the tip before the cut is left out (one cue fewer in the close shot)
            Assert.That(still[1].At.Count, Is.EqualTo(moving[1].At.Count - 1));
        }

        [Test]
        public void LowVision_EachShotRunsLonger_TheMovingVersionStaysInTheSixToTwelveRange()
        {
            var (_, ctx, _) = Live();
            double plain = CprCollapseCine.Duration(CprCollapseCine.For(ctx, Shelter, null));
            ctx.Settings.Profile = "lowvision";
            double low = CprCollapseCine.Duration(CprCollapseCine.For(ctx, Shelter, null));
            Assert.That(low, Is.EqualTo(plain * CprCollapseCine.LowVisionScale).Within(1e-9));
            Assert.That(low, Is.LessThanOrEqualTo(12.0));
        }

        [Test]
        public void TheCaptions_NeverRepeatTheStorysCollapseLine()
        {
            foreach (var s in new[] { CprText.CineChat, CprText.CineClutch, CprText.CineJeongmin })
            {
                Assert.That(s, Is.Not.Empty);
                foreach (var other in new[] { CprText.CollapseLine, CprText.CheckBody })
                {
                    Assert.That(s, Is.Not.EqualTo(other));
                    Assert.That(other, Does.Not.Contain(s), s);
                    Assert.That(s, Does.Not.Contain(other), s);
                }
            }
            Assert.That(CprText.AllLines(), Is.SupersetOf(new[] { CprText.CineChat, CprText.CineClutch, CprText.CineJeongmin }), "checked with the other words");
            var lines = CprCollapseCine.Shots(Shelter, null, null, false).SelectMany(s => s.Lines).Select(l => l.Text).ToList();
            Assert.That(lines, Is.EquivalentTo(new[] { CprText.CineChat, CprText.CineClutch, CprText.CineJeongmin }));
        }

        [Test]
        public void WithoutCutsceneEffects_ItDoesNotPlay()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(11));
            Assert.That(CprCollapseCine.Can(ctx), Is.False, "no StoryCine");
            ctx.Cine = new StoryCine(ctx);
            Assert.That(CprCollapseCine.Can(ctx), Is.False, "FakeStoryHost draws no cutscene effects");
            ctx.Cine = new StoryCine(ctx, new Fx());
            Assert.That(CprCollapseCine.Can(ctx), Is.True);
        }

        // ------------------------------------------------------------------ the scene, played and skipped

        static void Run(FakeStoryHost host, StoryContext ctx) => host.Run(async () =>
        {
            await ctx.Goto("shelter", "spot");
            await CprScene.Run(ctx);
        });

        static void AssertHandedOver(FakeStoryHost host, StoryContext ctx)
        {
            var spot = new CprCollapseCine.Spot(-0.6, 0, 5.3, 0.45);
            var man = Grandfather(host);
            Assert.That(man.Anim, Is.EqualTo("lie"), "he lies on his back for the CPR screen");
            Near(man.X, spot.FeetX, "feet x"); Near(man.Z, spot.FeetZ, "feet z"); Near(man.Yaw, spot.LieYaw, "lying across the view");
            // the camera as the screen opens is its framing
            var log = host.Log.ToList();
            int open = log.FindIndex(c => c.Kind == "open" && c.Text == CprScene.Screen);
            var cam = (CameraShot)log.Take(open).Last(c => c.Kind == "camera" && c.Text == "set").Data;
            var h = CprCollapseCine.Handover(spot);
            Near(cam.X, h.X, "cam x"); Near(cam.Y, h.Y, "cam y"); Near(cam.Z, h.Z, "cam z"); Near(cam.TargetX, h.TargetX, "tx"); Assert.That(cam.Fov, Is.EqualTo(55));
            // the cutscene came before the story's line and the screen, and handed back
            int talk = log.FindIndex(c => c.Kind == "talk");
            int cineOff = log.FindLastIndex(c => c.Kind == "cinematic" && c.Text == "off");
            Assert.That(cineOff, Is.GreaterThan(0).And.LessThan(talk), "the cutscene ends before 정민's line");
            Assert.That(host.Talks.First().Lines[0], Is.EqualTo(CprText.CollapseLine), "the story's line is unchanged");
            Assert.That(host.Level("shelter").Spawned, Is.Empty, "the extras and (after the paramedics) the grandfather are gone");
            Assert.That(ctx.Cine.Errors, Is.Empty, () => string.Join("\n", ctx.Cine.Errors));
            Assert.That(ctx.Cine.Busy, Is.False);
            Assert.That(host.Camera, Is.Null, "the camera is the player's again after the screen");
        }

        [Test]
        public void Played_TheCollapseIsShown_ThenTheScreen()
        {
            var (host, ctx, fx) = Live();
            Run(host, ctx);
            AssertHandedOver(host, ctx);
            Assert.That(fx.Log, Is.EqualTo(new[] { "overlay on", "overlay off" }));
            Assert.That(host.Captions, Is.SupersetOf(new[] { CprText.CineChat, CprText.CineClutch, CprText.CineJeongmin }));
            var spawned = host.Calls("spawnPerson").Select(c => c.Text).ToList();
            Assert.That(spawned.Count(p => p == "crowd"), Is.EqualTo(2), "two neighbours turn to him");
            Assert.That(spawned, Does.Contain("jeongmin"), "정민's double (the player model is hidden while it plays)");
            Assert.That(host.Calls("removePerson").Count(), Is.EqualTo(spawned.Count), "everyone spawned is removed");
        }

        [Test]
        public void Skipped_HeStillLiesWhereTheScreenExpectsHim()
        {
            var (host, ctx, _) = Live();
            host.Queue(h => h.PressKey("Space"), () => host.Cinematic && host.Seconds > 1, "skip");
            Run(host, ctx);
            AssertHandedOver(host, ctx);
            Assert.That(host.Captions, Has.None.EqualTo(CprText.CineJeongmin), "skipped before the cut");
        }

        [Test]
        public void ReducedMotion_PlaysTheStillVersion_AndEndsTheSameWay()
        {
            var (host, ctx, _) = Live();
            ctx.Settings.ReduceMotion = true;
            host.ReduceMotion = true;
            Run(host, ctx);
            AssertHandedOver(host, ctx);
            Assert.That(Grandfather(host).Anim, Is.EqualTo("lie"));
        }
    }
}
