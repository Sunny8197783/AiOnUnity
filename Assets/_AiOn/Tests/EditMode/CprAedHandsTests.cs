// The AED by hand inside the CPR minigame (Game/HandsOn/AedCprHands.cs on CprLogic): off by default (every older rule
// and result as before); with it the power button, the pads dropped on the chest, the connector of a separate unit, the
// helper's clock that waits while a pad is in the hand, the analysis that waits for the clear call, the shock pressed
// while someone touches him (the recorded mistake) or after the clear call, Enter walking every control, the result's
// added fields and the debrief row. Driven on a fake clock like CprLogicTests.
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Game.HandsOn;
using AiOn.UI.HandsOn;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class CprAedHandsTests
    {
        const double Start = 3, Frame = 1 / 60.0;

        /// <summary>A demo run (the AED comes at 25 s) with the AED by hand, compressing until the AED arrives.</summary>
        static CprLogic ToAed(out double t, bool damp = false, bool separate = false, bool hands = true)
        {
            var L = new CprLogic(stage: "free", demo: true);
            if (hands) Assert.That(L.UseAedHands(damp, separate), Is.True);
            L.Check("tap"); L.Call("named", 1); L.Breath("none", Start);
            t = Start;
            while (L.Phase != CprPhase.AedPower && t < 400) { t += Frame; L.Tick(t); }
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPower));
            return L;
        }

        static double Run(CprLogic L, double t, double seconds)
        {
            double end = t + seconds;
            while (t < end) { t += Frame; L.Tick(t); }
            return t;
        }

        static CprLogic ToAnalyze(out double t, bool damp = false, bool separate = false)
        {
            var L = ToAed(out t, damp, separate);
            t += CprLogic.StepLock + 0.05;
            Assert.That(L.AedPowerOn(t), Is.True);
            t += CprLogic.StepLock + 0.05;
            if (damp) L.AedWipe(t, AedDrill.WipeNeed);
            L.AedPlacePad(t, 1); L.AedPlacePad(t, 2);
            if (separate) L.AedPlug(t);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedAnalyze));
            return L;
        }

        static CprLogic ToShock(out double t)
        {
            var L = ToAnalyze(out t);
            Assert.That(L.AedClear(t + 0.5), Is.True);
            t = Run(L, t + 0.5, CprLogic.AnalyzeSeconds + 0.1);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedShock));
            return L;
        }

        // ------------------------------------------------------------------ off by default

        [Test]
        public void ItIsOffByDefault_AndOnlyBeforeTheAedArrives()
        {
            var L = ToAed(out var t, hands: false);
            Assert.That(L.AedHands, Is.False);
            Assert.That(L.Drill, Is.Null);
            Assert.That(L.UseAedHands(), Is.False, "too late once the AED is here");
            Assert.That(L.AedPowerOn(t + 2), Is.False, "no hands path without it");
            Assert.That(L.AedButton(t + 2), Is.True, "the old one-button path is unchanged");
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPads));
            Assert.That(L.Result().ToJson().ContainsKey("aedView"), Is.False, "the story's event is as before");
        }

        // ------------------------------------------------------------------ power, pads, connector

        [Test]
        public void ThePowerButton_SwitchesItOn_AfterTheShortLock()
        {
            var L = ToAed(out var t);
            Assert.That(L.Drill.Powered, Is.False);
            Assert.That(L.AedPowerOn(t + 0.3), Is.False, "the unit is still being put down");
            Assert.That(L.AedPowerOn(t + CprLogic.StepLock + 0.05), Is.True);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPads));
            Assert.That(L.Drill.Powered, Is.True);
            Assert.That(L.Feedback, Is.EqualTo("aed_pads"));
            Assert.That(L.AedAuto, Is.EqualTo(0));
        }

        [Test]
        public void TheCompressionButton_NeverDoesAnAedStep_ByHand()
        {
            var L = ToAed(out var t);
            t += 3;
            L.Press(t); L.Release(t + 0.1);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPower), "the controls are on the unit");
            Assert.That(L.Feedback, Is.EqualTo("step_wait"));
        }

        [Test]
        public void ThePads_StickOnlyOnTheirPlaces_ThenItAnalyses_WithTheHelperStillPressing()
        {
            var L = ToAed(out var t);
            t += CprLogic.StepLock + 0.05; L.AedPowerOn(t);
            t += 0.3;
            Assert.That(L.AedDropPad(t, 1, 0, 30), Is.EqualTo(AedDrop.Off));
            Assert.That(L.Feedback, Is.EqualTo("aed_pad_off"));
            Assert.That(L.AedDropPad(t, 1, AedZones.Pad2.Across, AedZones.Pad2.Down), Is.EqualTo(AedDrop.Swapped));
            Assert.That(L.Feedback, Is.EqualTo("aed_pad_swap"));
            Assert.That(L.AedDropPad(t, 1, AedZones.Pad1.Across, AedZones.Pad1.Down), Is.EqualTo(AedDrop.Placed));
            Assert.That(L.Feedback, Is.EqualTo("aed_pad_on"));
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPads));
            t += CprLogic.StepLock;
            Assert.That(L.AedPlacePad(t, 2), Is.EqualTo(AedDrop.Placed));
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedAnalyze));
            Assert.That(L.VolunteerHands, Is.True);
            Assert.That(L.Compressor, Is.EqualTo("volunteer"), "he presses until someone calls clear");
            var r = L.Result();
            Assert.That(r.AedPadRetries, Is.EqualTo(1)); Assert.That(r.AedPadSwaps, Is.EqualTo(1));
        }

        [Test]
        public void APadLetGoOffTheChest_IsTheWrongPlace_WithThePrompt()
        {
            var L = ToAed(out var t);
            t += CprLogic.StepLock + 0.05; L.AedPowerOn(t);
            Assert.That(L.AedDropPad(t + 0.2, 2, 999, 999), Is.EqualTo(AedDrop.Off), "in the air, on the floor or the unit");
            Assert.That(L.Feedback, Is.EqualTo("aed_pad_off"));
            Assert.That(L.Result().AedPadRetries, Is.EqualTo(1));
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPads));
        }

        [Test]
        public void ASeparateUnit_WaitsForItsConnector()
        {
            var L = ToAed(out var t, separate: true);
            t += CprLogic.StepLock + 0.05; L.AedPowerOn(t);
            t += CprLogic.StepLock + 0.05;
            L.AedPlacePad(t, 1); L.AedPlacePad(t, 2);
            Assert.That(L.Feedback, Is.EqualTo("aed_plug_need"));
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPads));
            Assert.That(L.AedPlug(t + 0.2), Is.True);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedAnalyze));
            var j = L.Result().ToJson();
            Assert.That((bool)j["aedSeparate"], Is.True); Assert.That((bool)j["aedPlugged"], Is.True);
        }

        [Test]
        public void ADampChest_WipedOrNot_IsInTheResult()
        {
            var L = ToAed(out var t, damp: true);
            t += CprLogic.StepLock + 0.05; L.AedPowerOn(t);
            t += 0.2;
            Assert.That(L.AedWipe(t, 0.5), Is.False);
            Assert.That(L.AedWipe(t + 0.1, 0.6), Is.True);
            Assert.That(L.Feedback, Is.EqualTo("aed_wiped"));
            Assert.That(L.Result().AedWiped, Is.True);

            var wet = ToAed(out t, damp: true);
            t += CprLogic.StepLock + 0.05; wet.AedPowerOn(t);
            t += 0.2;
            wet.AedPlacePad(t, 1);
            Assert.That(wet.Feedback, Is.EqualTo("aed_pad_wet"));
            Assert.That(wet.Result().AedWiped, Is.False);
            Assert.That((bool)wet.Result().ToJson()["aedDamp"], Is.True);
        }

        // ------------------------------------------------------------------ the helper's clock

        [Test]
        public void TheHelpersClock_WaitsWhileAPadIsInTheHand_ThenHeFinishes()
        {
            var L = ToAed(out var t);
            t += CprLogic.StepLock + 0.05; L.AedPowerOn(t);
            double stepAt = t;
            L.AedBusy(stepAt + 8);
            t = Run(L, t, 14);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedPads), "the pad was still in the hand at 8 s");
            Assert.That(L.AutoLeft, Is.GreaterThan(0));
            t = Run(L, t, 7);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedAnalyze), "nobody moved for the whole wait: the helper stuck them on");
            Assert.That(L.AedAuto, Is.EqualTo(1));
            Assert.That(L.Drill.HelperPads, Is.True);
            Assert.That(L.Drill.PadsReady, Is.True);
            Assert.That(L.Feedback, Is.EqualTo("aed_auto_pads"));
        }

        [Test]
        public void ThePlayerWhoDoesNothing_StillGetsThroughByTheHelper()
        {
            var L = ToAed(out var t, damp: true, separate: true);
            t = Run(L, t, 80);
            Assert.That(L.AedDone, Is.True, "power, pads, the clear and the shock all done by the helper");
            Assert.That(L.AedUnclear, Is.EqualTo(0));
            Assert.That(L.AedAuto, Is.GreaterThanOrEqualTo(4));
            var r = L.Result();
            Assert.That(r.AedPlugged, Is.False, "the helper plugged it, not the player");
            Assert.That(r.AedWiped, Is.False);
        }

        // ------------------------------------------------------------------ the clear call and the shock

        [Test]
        public void TheAnalysis_WaitsForTheClearCall()
        {
            var L = ToAnalyze(out var t);
            t = Run(L, t, 4);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedAnalyze));
            Assert.That(L.AnalyzeLeft, Is.EqualTo(CprLogic.AnalyzeSeconds).Within(0.05), "his hands are still on: it waits");
            Assert.That(L.AedClear(t), Is.True);
            Assert.That(L.VolunteerHands, Is.False);
            Assert.That(L.Feedback, Is.EqualTo("aed_clear"));
            Assert.That(L.AedClears, Is.EqualTo(1));
            Assert.That(L.Compressor, Is.EqualTo("none"));
            t = Run(L, t, CprLogic.AnalyzeSeconds + 0.1);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedShock));
            Assert.That(L.VolunteerHands, Is.True, "his hands are back on the patient's chest");
            Assert.That(L.Feedback, Is.EqualTo("aed_shock_check"));
        }

        [Test]
        public void WithoutTheCall_TheHelperLetsGoByHimself()
        {
            var L = ToAnalyze(out var t);
            int auto = L.AedAuto;
            t = Run(L, t, CprLogic.ClearAuto + 0.1);
            Assert.That(L.VolunteerHands, Is.False);
            Assert.That(L.Feedback, Is.EqualTo("aed_auto_clear"));
            Assert.That(L.AedAuto, Is.EqualTo(auto + 1));
            Assert.That(L.AedClearAuto, Is.EqualTo(1));
            int clears = L.AedClears;
            Assert.That(L.AedClear(t), Is.False, "nobody touches him: nothing to call");
            Assert.That(L.Feedback, Is.EqualTo("aed_all_clear"));
            Assert.That(L.AedClears, Is.EqualTo(clears), "not counted as a call");
        }

        [Test]
        public void NeverCallingClear_FailsTheAedRow_AndTheDebriefSaysSo()
        {
            var L = ToAnalyze(out var t);
            t = Run(L, t, CprLogic.ClearAuto + CprLogic.AnalyzeSeconds + 0.3);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedShock));
            Assert.That(L.AedClear(t), Is.True, "his hands are back on him at the shock: this call counts");
            Assert.That(L.PressShock(t + CprLogic.StepLock + 0.05), Is.True);
            double bt = L.BeatTime(L.BeatIndexAt(t + CprLogic.StepLock + 0.4) + 1);
            L.Press(bt); L.Release(bt + 0.17);
            var r = L.Result();
            Assert.That(r.AedClearAuto, Is.EqualTo(1));
            Assert.That(r.AedUnclear, Is.EqualTo(0));
            var row = CprLogic.Evaluate(r).Rows.Single(x => x.Id == "cprAed");
            Assert.That(row.Ok, Is.False, "the analysis started with his hands still on");
            Assert.That(row.Label, Does.Contain("모두 떨어지게"));
            Assert.That(row.Fact, Is.EqualTo("cpr_aed_clear"));
            Assert.That(CprLogic.DebriefLines(r).Any(s => s.Contains("스스로 손을 뗐습니다")), Is.True);
            var j = r.ToJson();
            Assert.That((int)j["aedClearAuto"], Is.EqualTo(1));
            Assert.That(CprResult.Read(j).AedClearAuto, Is.EqualTo(1));
        }

        [Test]
        public void APressWhileTheHelperStillPresses_IsATouch_ButRestartsNothing()
        {
            var L = ToAnalyze(out var t);
            t += 0.5;
            L.Press(t);
            Assert.That(L.AedTouches, Is.EqualTo(1));
            Assert.That(L.Feedback, Is.EqualTo("aed_hands_off"), "not the helper's 'hands off' while his own hands are on");
            L.Release(t + 0.1);
            for (int i = 0; i < CprLogic.MaxRestarts + 2; i++) { t += 0.3; L.Press(t); L.Release(t + 0.1); }
            Assert.That(L.Feedback, Is.Not.EqualTo("aed_pulled"));
            Assert.That(L.AedTouches, Is.EqualTo(CprLogic.MaxRestarts + 3));
            Assert.That(CprText.AedFactFor("aed_hands_off", CprPhase.AedAnalyze), Is.EqualTo(FactsHandsOn.AedAnalyze));
            Assert.That(CprText.AedFactFor("aed_hands_off", CprPhase.AedShock), Is.EqualTo(FactsHandsOn.AedShock));
        }

        [Test]
        public void TheShock_WhileHisHandIsOn_IsTheMistake_AndGivesNoShock()
        {
            var L = ToShock(out var t);
            Assert.That(L.PressShock(t + 0.2), Is.False);
            Assert.That(L.Feedback, Is.EqualTo("aed_charging"));
            Assert.That(L.AedUnclear, Is.EqualTo(0), "not lit yet: not a mistake");
            t += CprLogic.StepLock + 0.05;
            L.Tick(t); // ShockReady reads the logic's clock: a frame at the new time first
            Assert.That(L.ShockReady, Is.True);
            Assert.That(L.PressShock(t), Is.False);
            Assert.That(L.AedUnclear, Is.EqualTo(1));
            Assert.That(L.Feedback, Is.EqualTo("aed_shock_unclear"));
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedShock));
            Assert.That(L.AedClear(t + 0.2), Is.True);
            Assert.That(L.PressShock(t + 0.4), Is.True);
            Assert.That(L.Phase, Is.EqualTo(CprPhase.Compress));
            Assert.That(L.AedDone, Is.True);
            Assert.That(L.Feedback, Is.EqualTo("aed_resume"));
            var ev = CprLogic.Evaluate(L.Result());
            var row = ev.Rows.Single(r => r.Id == "cprAed");
            Assert.That(row.Ok, Is.False);
            Assert.That(row.Label, Does.Contain("충격 버튼"));
            Assert.That(CprLogic.DebriefLines(L.Result()).Any(s => s.Contains("충격 버튼")), Is.True);
        }

        [Test]
        public void TheRescuersOwnHandsOnHim_AreAMistakeToo()
        {
            var L = ToShock(out var t);
            L.AedClear(t);
            t += CprLogic.StepLock + 0.05;
            L.Press(t);
            Assert.That(L.Feedback, Is.EqualTo("aed_hands_off"));
            Assert.That(L.Phase, Is.EqualTo(CprPhase.AedShock), "a press is never the shock by hand");
            Assert.That(L.PressShock(t + 0.1), Is.False);
            Assert.That(L.AedUnclear, Is.EqualTo(1));
            L.Release(t + 0.2);
            Assert.That(L.PressShock(t + 0.3), Is.True);
        }

        [Test]
        public void TheShockAfterTheClearCall_IsRight_AndCompressingStartsAgain()
        {
            var L = ToShock(out var t);
            t += CprLogic.StepLock + 0.05;
            L.AedClear(t);
            Assert.That(L.PressShock(t + 0.2), Is.True);
            Assert.That(L.AedUnclear, Is.EqualTo(0));
            double bt = L.BeatTime(L.BeatIndexAt(t + 0.6) + 1);
            L.Press(bt); L.Release(bt + 0.17);
            var r = L.Result();
            Assert.That(r.ResumeDelay, Is.GreaterThanOrEqualTo(0).And.LessThan(CprLogic.ResumeGood));
            Assert.That(CprLogic.Evaluate(r).Rows.Single(x => x.Id == "cprAed").Ok, Is.True);
        }

        // ------------------------------------------------------------------ Enter, the one switch

        [Test]
        public void Enter_WalksEveryControl_InTheRightOrder()
        {
            var L = ToAed(out var t, damp: true, separate: true);
            var said = new List<string>();
            int seq = L.FeedbackSeq;
            void Note() { if (L.FeedbackSeq != seq) { seq = L.FeedbackSeq; said.Add(L.Feedback); } }
            for (int i = 0; i < 400 && !L.AedDone; i++)
            {
                t += 0.6;
                L.Tick(t); Note(); // what the unit said by itself (the analysis ending), then the press
                L.AedButton(t); Note(); // by hand, the on-screen button and Enter both run AedNext
            }
            Assert.That(L.AedDone, Is.True);
            Assert.That(L.AedAuto, Is.EqualTo(0), "the helper did nothing");
            Assert.That(L.AedUnclear, Is.EqualTo(0), "Enter calls clear before it shocks");
            Assert.That(L.AedClears, Is.GreaterThanOrEqualTo(2));
            var order = new[] { "aed_pads", "aed_wiped", "aed_pad_on", "aed_plug_need", "aed_analyze", "aed_clear", "aed_shock_check", "aed_clear", "aed_resume" };
            int k = 0;
            foreach (var s in said) if (k < order.Length && s == order[k]) k++;
            Assert.That(k, Is.EqualTo(order.Length), string.Join(", ", said));
            var r = L.Result();
            Assert.That(r.AedWiped && r.AedPlugged, Is.True);
        }

        [Test]
        public void TheControlsInReach_FollowThePhase()
        {
            var list = new List<string>();
            var L = ToAed(out var t, separate: true);
            AedCprControls.ControlsFor(L, list);
            Assert.That(list, Is.EqualTo(new[] { AedDrill.Power }));
            Assert.That(AedCprControls.OwnsPointer(L.Phase), Is.True);
            Assert.That(AedCprControls.TakesSpace(L), Is.True);
            t += CprLogic.StepLock + 0.05; L.AedPowerOn(t);
            AedCprControls.ControlsFor(L, list);
            Assert.That(list[0], Is.EqualTo(AedDrill.PadOne));
            Assert.That(list, Does.Contain(AedDrill.PadTwo).And.Contain(AedDrill.Connect));
            var S = ToShock(out t);
            AedCprControls.ControlsFor(S, list);
            Assert.That(list, Is.EqualTo(new[] { AedText.Clear, AedText.Shock }), "the call first while his hand is on");
            Assert.That(AedCprControls.HelperLine(S), Is.EqualTo(AedText.HelperTouching));
            S.AedClear(t);
            AedCprControls.ControlsFor(S, list);
            Assert.That(list, Is.EqualTo(new[] { AedText.Shock }));
            Assert.That(AedCprControls.HelperLine(S), Is.EqualTo(AedText.AllClear));
            var A = ToAnalyze(out _);
            Assert.That(AedCprControls.OwnsPointer(A.Phase), Is.False, "a press while it analyses is a touch, as before");
            Assert.That(AedCprControls.TakesSpace(A), Is.True, "but the one switch makes the call while his hands are on");
            AedCprControls.ControlsFor(new CprLogic(), list);
            Assert.That(list, Is.Empty);
        }

        // ------------------------------------------------------------------ result, words, facts

        [Test]
        public void TheResult_AddsTheHandsFields_AndReadsThemBack()
        {
            var L = ToShock(out var t);
            t += CprLogic.StepLock + 0.05;
            L.PressShock(t); L.AedClear(t + 0.1); L.PressShock(t + 0.2);
            var j = L.Result().ToJson();
            Assert.That((string)j["aedView"], Is.EqualTo("3d"));
            Assert.That((int)j["aedUnclear"], Is.EqualTo(1));
            Assert.That((int)j["aedClears"], Is.EqualTo(2));
            Assert.That(j.ContainsKey("aedDamp"), Is.False, "only for a damp chest");
            Assert.That(j.ContainsKey("aedSeparate"), Is.False, "only for a separate unit");
            foreach (var key in new[] { "played", "stage", "aedTouches", "aedAuto", "resumeDelay", "seconds" }) Assert.That(j.ContainsKey(key), Is.True, key + " is kept");
            var back = CprResult.Read(j);
            Assert.That(back.AedView, Is.EqualTo("3d"));
            Assert.That(back.AedUnclear, Is.EqualTo(1));
            Assert.That(back.AedClears, Is.EqualTo(2));
        }

        [Test]
        public void EveryHandsLine_HasWords_AndAFactFromTheAedList()
        {
            foreach (var id in CprText.AedHandsIds)
            {
                Assert.That(CprText.Feedback(id), Is.Not.Empty, id);
                if (id != "aed_clear") Assert.That(CprText.AedFactFor(id, CprPhase.AedPads), Is.Not.Null, id + " has its fact");
            }
            foreach (var id in CprText.AedHandsIds.Where(x => x != "aed_clear").Concat(new[] { "aed_arrive", "aed_pads", "aed_analyze", "aed_shock_ready", "aed_resume", "aed_auto_shock" }))
            {
                var f = CprText.AedFactFor(id, CprPhase.AedAnalyze);
                Assert.That(f, Is.Not.Null, id);
                Assert.That(FactsHandsOn.Aed, Does.Contain(f), id);
            }
            // the shout is 소방청 material: no KACPR-sourced fact is shown under it, in either phase
            Assert.That(CprText.AedFactFor("aed_clear", CprPhase.AedAnalyze), Is.Null);
            Assert.That(CprText.AedFactFor("aed_clear", CprPhase.AedShock), Is.Null);
            Assert.That(CprText.Feedback("aed_shock_check"), Does.Contain("가슴").And.Not.Contain("어깨"), "the words match the picture: his hands on the chest");
            Assert.That(CprText.AedFactFor("good", CprPhase.Compress), Is.Null);
            Assert.That(CprText.AllLines(), Is.SupersetOf(CprText.AedHandsIds.Select(CprText.Feedback)), "checked with the other words");
        }
    }
}
