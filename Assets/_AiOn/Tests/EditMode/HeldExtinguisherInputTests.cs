// 3D 소화기, the build bug and the hand-held polish: the pure rules around the input (gamepad guard, gate watch, the
// how-to panel's lines and fit), the gauge needle, the hose curve, the synthesized sounds, and the story's fallback to
// the 2D screen when the hand-held view cannot be built (the build once threw there and every key went dead).
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Story;
using AiOn.Story.Testing;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    public class HeldExtinguisherInputTests
    {
        // ---------------------------------------------------------------- input guards

        [Test]
        public void PadGuard_ATriggerRestingHigh_NeverCounts_UntilItHasBeenReleased()
        {
            var g = new PadGuard();
            for (int i = 0; i < 30; i++) Assert.That(g.Update(1f), Is.False, "a wheel or stick whose axis rests at full is not a squeeze");
            Assert.That(g.Armed, Is.False);
            Assert.That(g.Update(0.1f), Is.False);
            Assert.That(g.Armed, Is.True);
            Assert.That(g.Update(0.9f), Is.True, "after a release, a real press counts");
            Assert.That(g.Pressed, Is.True);
            Assert.That(g.Update(0.9f), Is.True);
            Assert.That(g.Pressed, Is.False, "pressed only on the first frame");
            Assert.That(g.Update(0.35f), Is.False, "between rest and press: not held");
            Assert.That(g.Update(float.NaN), Is.False, "a missing reading is rest");
            g.Reset();
            Assert.That(g.Update(1f), Is.False, "another device has to show it is at rest again");
        }

        [Test]
        public void GateWatch_WarnsOnce_AfterTheGateIsHeldFarTooLong_AndForgetsAtTheLetGo()
        {
            var w = new GateWatch();
            int warns = 0;
            for (int i = 0; i < 60 * 30; i++) if (w.Tick(1 / 30f, true)) warns++;
            Assert.That(warns, Is.EqualTo(1));
            Assert.That(w.HeldFor, Is.GreaterThan(GateWatch.WarnAfter));
            Assert.That(w.Tick(0.1f, false), Is.False);
            Assert.That(w.HeldFor, Is.Zero);
            for (int i = 0; i < 20 * 30; i++) Assert.That(w.Tick(1 / 30f, true), Is.False, "a card or the menu for 20 s is normal");
        }

        // ---------------------------------------------------------------- the how-to panel

        [Test]
        public void Guide_ListsEveryControl_MarksTheStep_AndAlwaysEndsWithTheWayOut()
        {
            foreach (var toggle in new[] { false, true })
                foreach (var practice in new[] { false, true })
                    foreach (var pinOut in new[] { false, true })
                    {
                        var lines = HeldControls.Guide(toggle, pinOut, practice, hintMode: true, ended: false);
                        Assert.That(lines.Last(), Is.EqualTo(HeldControls.ExitLine(practice)), "the way out is last");
                        Assert.That(lines.Last(), Does.Contain("Q 두 번"));
                        Assert.That(lines, Has.Some.Contains("Esc"), "the menu is always listed");
                        Assert.That(lines, Has.Some.Contains("안전핀"));
                        Assert.That(lines, Has.Some.Contains("Space"));
                        Assert.That(lines.Single(x => x.StartsWith("▶")), Does.Contain(pinOut ? "손잡이" : "안전핀"), "the current step is marked");
                        Assert.That(lines.Any(x => x.Contains("T:")), Is.EqualTo(!practice), "no alarm in practice");
                        Assert.That(lines.Any(x => x.Contains("길게")), Is.EqualTo(!toggle) , "hold inputs say 길게, toggles 누르기");
                    }
            Assert.That(HeldControls.Guide(false, false, false, false, false), Has.None.Contains("Y:"), "the hint key only in the hint mode");
            Assert.That(HeldControls.ExitLine(true), Does.Contain("연습"));
            Assert.That(HeldControls.Nudge(false, false), Does.Contain("안전핀"));
            Assert.That(HeldControls.Nudge(true, true), Does.Contain("Space"));
        }

        [Test]
        public void FitScale_ShrinksAPanelThatDoesNotFit_NeverBelowAboutHalf()
        {
            Assert.That(HeldControls.FitScale(1000, 800, 460, 380), Is.EqualTo(1f), "room to spare: full size");
            Assert.That(HeldControls.FitScale(1000, 300, 460, 400), Is.EqualTo(0.75f).Within(1e-5f), "a short screen: scaled to the height");
            Assert.That(HeldControls.FitScale(300, 800, 460, 400), Is.EqualTo(300f / 460f).Within(1e-5f), "a narrow one: to the width");
            Assert.That(HeldControls.FitScale(50, 50, 460, 400), Is.EqualTo(0.55f), "never unreadably small");
            Assert.That(HeldControls.FitScale(-5, 0, 460, 400), Is.EqualTo(0.55f));
        }

        // ---------------------------------------------------------------- the gauge

        [Test]
        public void Needle_StartsInTheGreen_OrWhereTheCheckFoundIt_AndFallsAsThePowderRunsOut()
        {
            double full = HeldControls.Needle(false, false, HeldExtinguisherLogic.FullCharge, HeldExtinguisherLogic.FullCharge);
            Assert.That(ExtinguisherCheck.Zone(full), Is.EqualTo("ok"));
            double low = HeldControls.Needle(true, false, HeldExtinguisherLogic.LowCharge, HeldExtinguisherLogic.LowCharge);
            Assert.That(low, Is.EqualTo(ExtinguisherCheck.CorridorNeedle).Within(1e-9), "the needle 1장 showed");
            double prev = full;
            for (double p = HeldExtinguisherLogic.FullCharge; p >= 0; p -= 0.5)
            {
                double n = HeldControls.Needle(false, false, p, HeldExtinguisherLogic.FullCharge);
                Assert.That(n, Is.LessThanOrEqualTo(prev + 1e-12));
                prev = n;
            }
            Assert.That(HeldControls.Needle(false, false, 0, HeldExtinguisherLogic.FullCharge), Is.EqualTo(0.03).Within(1e-9), "empty: at the stop");
            Assert.That(HeldControls.Needle(false, true, 0, 10), Is.EqualTo(full), "practice: nothing really discharges");
        }

        // ---------------------------------------------------------------- the hose

        [Test]
        public void Hose_RunsFromFittingToNozzle_LeavingEachAlongItsWay_AndSags()
        {
            var p0 = new Vector3(0.3f, -0.2f, 0.6f); var p3 = new Vector3(0f, -0.25f, 0.6f);
            var (p1, p2) = HoseMesh.Controls(p0, Vector3.right, p3, Vector3.back, 0.1f);
            Assert.That(Vector3.Distance(HoseMesh.Bezier(p0, p1, p2, p3, 0), p0), Is.LessThan(1e-6f));
            Assert.That(Vector3.Distance(HoseMesh.Bezier(p0, p1, p2, p3, 1), p3), Is.LessThan(1e-6f));
            Assert.That(Vector3.Dot((p1 - p0).normalized, Vector3.right), Is.GreaterThan(0.3f), "out of the fitting along it");
            Assert.That(HoseMesh.Bezier(p0, p1, p2, p3, 0.5f).y, Is.LessThan(Mathf.Min(p0.y, p3.y)), "it hangs under its own weight");
        }

        // ---------------------------------------------------------------- the sounds

        [Test]
        public void Sounds_AreFinite_WithinRange_AndTheRoarLoopsWithoutAClick()
        {
            foreach (var n in ExtinguisherAudio.Names)
            {
                var s = ExtinguisherAudio.Samples(n);
                Assert.That(s, Is.Not.Null.And.Not.Empty, n);
                Assert.That(s.All(x => !float.IsNaN(x) && !float.IsInfinity(x) && Mathf.Abs(x) <= 1f), n);
                Assert.That(s.Max(x => Mathf.Abs(x)), Is.GreaterThan(0.1f), n + " is audible");
            }
            var roar = ExtinguisherAudio.Samples("roar");
            Assert.That(roar.Length, Is.EqualTo(2 * ExtinguisherAudio.Rate));
            float jump = Mathf.Abs(roar[0] - roar[roar.Length - 1]);
            float typical = Enumerable.Range(1, roar.Length - 1).Average(i => Mathf.Abs(roar[i] - roar[i - 1]));
            Assert.That(jump, Is.LessThan(typical * 8 + 0.05f), "the loop's seam is no bigger than its own sample steps");
            Assert.That(ExtinguisherAudio.Samples("nothing"), Is.Null);
        }

        [Test]
        public void Roar_AttacksFast_TailsOffSlowly_AndSmokeMufflesTheWorld()
        {
            float e = 0;
            for (int i = 0; i < 6; i++) e = ExtinguisherAudio.Envelope(e, true, 1 / 60f);
            Assert.That(e, Is.GreaterThan(0.85f), "a tenth of a second to full");
            float tail = e;
            for (int i = 0; i < 12; i++) tail = ExtinguisherAudio.Envelope(tail, false, 1 / 60f);
            Assert.That(tail, Is.GreaterThan(0.5f), "the discharge does not stop dead");
            for (int i = 0; i < 180; i++) tail = ExtinguisherAudio.Envelope(tail, false, 1 / 60f);
            Assert.That(tail, Is.LessThan(0.01f), "and is gone in a few seconds");
            Assert.That(ExtinguisherAudio.Muffle(0.2f), Is.Zero);
            Assert.That(ExtinguisherAudio.Muffle(0.9f), Is.EqualTo(1f));
            Assert.That(ExtinguisherAudio.Cutoff(0), Is.EqualTo(22000f).Within(1f));
            Assert.That(ExtinguisherAudio.Cutoff(1), Is.EqualTo(1600f).Within(1f));
            Assert.That(ExtinguisherAudio.Cutoff(0.5f), Is.LessThan(22000f).And.GreaterThan(1600f));
        }

        // ---------------------------------------------------------------- the story's fallback

        sealed class OutroView : IDisposable, IExtinguisherOutro
        {
            public double OutroSeconds { get; set; }
            public void Dispose() { }
        }

        [Test]
        public void Hold_WaitsForTheViewsOutMoment_OnlyWhenTheFireIsOut()
        {
            var l = new HeldExtinguisherLogic(new ExtinguisherSetup());
            Assert.That(ExtinguisherScene.Hold(l, new OutroView { OutroSeconds = 3.4 }), Is.EqualTo(ExtinguisherScene.EndHold), "not ended");
            l.Retreat();
            Assert.That(ExtinguisherScene.Hold(l, new OutroView { OutroSeconds = 3.4 }), Is.EqualTo(ExtinguisherScene.EndHold), "a retreat moves on");
            var o = new HeldExtinguisherLogic(new ExtinguisherSetup());
            o.Input = new AimSample { Seen = true, Distance = 2.5, OnBase = true, ExitBehind = true };
            o.Tick(1 / 30.0);
            o.PullPin(1);
            for (double t = 0; t < 30 && !o.Ended; t += 1 / 30.0)
            {
                o.Input = new AimSample { Seen = true, Distance = 2.5, OnBase = true, ExitBehind = true, Squeeze = t > 0.5, Lateral = 0.4 * Math.Sin(t * 6) };
                o.Tick(1 / 30.0);
            }
            Assert.That(o.EndKind, Is.EqualTo("out"));
            Assert.That(ExtinguisherScene.Hold(o, new OutroView { OutroSeconds = 3.4 }), Is.EqualTo(3.4));
            Assert.That(ExtinguisherScene.Hold(o, new OutroView { OutroSeconds = 60 }), Is.EqualTo(6), "never a long stall");
            Assert.That(ExtinguisherScene.Hold(o, null), Is.EqualTo(ExtinguisherScene.EndHold), "a view without an ending");
        }

        Func<StoryContext, HeldExtinguisherLogic, ExtinguisherScene.Place, IDisposable> _view;
        Func<StoryContext, bool> _available;

        [SetUp] public void Keep() { _view = ExtinguisherScene.View; _available = ExtinguisherScene.Available; }
        [TearDown] public void PutBack() { ExtinguisherScene.View = _view; ExtinguisherScene.Available = _available; }

        [Test]
        public void Run3D_InsideAChaptersRoam_LeavesItRoaming_SoEscAndTheMenuKeysStillAnswer()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.G.Chapter = "prep";
            ExtinguisherScene.Available = _ => true;
            bool seenRoaming = false;
            ExtinguisherScene.View = (c, l, p) =>
            {
                // the player stops practising at once (Q twice)
                Action<double> f = dt => { seenRoaming |= ctx.Roaming; l.Input = new AimSample { Seen = true, Distance = 20 }; l.Retreat(); };
                host.Frame += f;
                return new Disposer(() => host.Frame -= f);
            };
            var outer = ctx.Roam(new RoamOptions { Doors = false }); // 1장's prep roam is running around the practice (the point's handler started it)
            var setup = ExtinguisherScene.Setup(ctx, "guided", "small", ExtinguisherScene.Practice, practice: true);
            var res = host.Run(() => ExtinguisherScene.Run3D(ctx, setup, ExtinguisherScene.Practice));
            Assert.That((string)res["result"], Is.EqualTo("stopped"));
            Assert.That(seenRoaming, Is.True);
            Assert.That(ctx.Roaming, Is.True, "the chapter's roam goes on: the Director must still open the menu on Esc");
            Assert.That(outer.IsCompleted, Is.False);
        }

        sealed class Disposer : IDisposable
        {
            readonly Action _a;
            public Disposer(Action a) { _a = a; }
            public void Dispose() => _a();
        }

        [Test]
        public void Run3D_WhenTheViewCannotBeBuilt_RunsThe2DScreen_AndLeavesNothingTurnedOff()
        {
            var host = new FakeStoryHost();
            var ctx = host.CreateContext(TestSupport.Rules, TestSupport.Rules.CreateGame(7));
            host.G.Chapter = "endure";
            ExtinguisherScene.Available = _ => true;
            ExtinguisherScene.View = (c, l, p) => throw new ArgumentNullException("shader", "stripped from the build");
            host.AnswerOpen("extinguisher", new JObject { ["sequence"] = new JArray("fight", "pin", "aim", "squeeze", "sweep"), ["result"] = "out" });
            host.SetControls(false);
            host.SetView("third");
            JObject res = null;
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("3D view failed"));
            res = host.Run(() => ExtinguisherScene.Run3D(ctx, ExtinguisherScene.Setup(ctx, "hint", "small", ExtinguisherScene.Corridor, low: true), ExtinguisherScene.Corridor));
            Assert.That((string)res["result"], Is.EqualTo("out"), "the 2D screen's own result, scored as before");
            var opts = host.Opens.Single(o => o.screen == "extinguisher").options;
            Assert.That((string)opts["mode"], Is.EqualTo("hint"));
            Assert.That((bool)opts["low"], Is.True, "the same extinguisher");
            Assert.That(ctx.HandsFull, Is.False, "the keys are not left waiting for hands that never held it");
            Assert.That(host.ControlsEnabled, Is.False, "controls as they were");
            Assert.That(host.View, Is.EqualTo("third"), "the view as it was");
        }
    }
}
