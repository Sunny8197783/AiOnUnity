// 손으로 익히기, the extinguisher bench's rules (Game/HandsOn/BenchLogic.cs, ExtinguisherBenchLogic.cs): the steps and
// their order, the pin binding while the lever is gripped (the documented slip), the stiff pin that springs back from
// a half pull and never fails for being pulled "too hard", the seal before the pin, powder only with the pin out and
// the nozzle in hand, stopping the moment the lever is let go, and the result the story records.
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Game.HandsOn;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using L = AiOn.Game.HandsOn.ExtinguisherBenchLogic;

namespace AiOn.Tests
{
    public class HandsOnExtinguisherTests
    {
        const double Dt = 1 / 30.0;

        static void Run(L l, double seconds) { for (double t = 0; t < seconds; t += Dt) l.Tick(Dt); }

        /// <summary>The bench with the look-round, the gauge and the seal behind it: the pin step, the hand still on the lever.</summary>
        static L AtPin(string mode = BenchLogic.Learn, bool low = false)
        {
            var l = new L(mode, low);
            foreach (var p in L.LookParts) l.See(p);
            l.ReadGauge();
            Assert.That(l.RemoveSeal(), Is.True);
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepPin));
            return l;
        }

        /// <summary>Everything done up to the squeeze: pin out (hand on the body), nozzle in hand.</summary>
        static L AtSqueeze(string mode = BenchLogic.Learn)
        {
            var l = AtPin(mode);
            l.GripBody();
            Assert.That(l.PullPin(50), Is.EqualTo(PinPull.Out));
            Assert.That(l.TakeNozzle(), Is.True);
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepSqueeze));
            return l;
        }

        static void Sweep(L l)
        {
            l.Squeeze(true);
            foreach (var aim in new[] { -0.8, 0.0, 0.8 }) { l.SetAim(aim); Run(l, L.CoverNeed + 0.2); }
        }

        // ------------------------------------------------------------------ steps

        [Test]
        public void TheSteps_LearnHasAllSix_RecallOnlyTheHandling_AndTheRailStaysShort()
        {
            var learn = new L();
            Assert.That(learn.Steps.Select(s => s.Id), Is.EqualTo(new[] { L.StepLook, L.StepGauge, L.StepSeal, L.StepPin, L.StepNozzle, L.StepSqueeze }));
            Assert.That(learn.Steps.Select(s => s.Title), Is.EqualTo(new[] { "둘러보기", "압력계 확인", "봉인줄 떼기", "안전핀 뽑기", "노즐 잡기", "손잡이 움켜쥐기" }));
            var recall = new L(BenchLogic.Recall);
            Assert.That(recall.Steps.Select(s => s.Id), Is.EqualTo(new[] { L.StepSeal, L.StepPin, L.StepNozzle, L.StepSqueeze }), "an emergency is running: the handling only");
            Assert.That(new L(BenchLogic.FreeMode).Steps.Count, Is.EqualTo(6), "the gallery plays the whole bench");
            Assert.That(new L("nonsense").Mode, Is.EqualTo(BenchLogic.Learn));
            foreach (var s in learn.Steps.Concat(recall.Steps))
            {
                Assert.That(s.Title.Length, Is.LessThanOrEqualTo(BenchStep.MaxTitle), s.Title);
                Assert.That(s.Hint, Does.Not.Contain("\n"), "one line");
                Assert.That(s.Hint.Length, Is.LessThanOrEqualTo(34), s.Hint);
                Assert.That(s.Hint, Does.Not.Contain("!"));
                Assert.That(s.Icon, Is.EqualTo(s.Id), "the rail's icon is the step's own");
            }
            Assert.That(learn.Current.Id, Is.EqualTo(L.StepLook));
            Assert.That(learn.Done, Is.False);
            Assert.That(learn.Hand, Is.EqualTo(L.HandLever), "it is carried by the handle");
        }

        [Test]
        public void EveryFact_IsOneOfTheVerifiedExtinguisherFacts()
        {
            var l = new L();
            foreach (var id in l.FactIds) Assert.That(FactsHandsOn.Extinguisher, Does.Contain(id), id);
            foreach (var s in l.Steps.Where(s => s.FactId != null)) Assert.That(l.FactIds, Does.Contain(s.FactId));
            Assert.That(L.FactPinLever, Is.EqualTo(FactsHandsOn.ExtPinLever));
            Assert.That(L.FactPinForce, Is.EqualTo(FactsHandsOn.ExtPinForce));
            Assert.That(L.PinInLine, Is.EqualTo("안전핀이 꽂혀 있어 손잡이가 눌리지 않는다."), "the first-person view's own line, word for word");
        }

        [Test]
        public void StepsAreDoneInOrder_ALaterPartDoesNothingEarly()
        {
            var l = new L();
            Assert.That(l.RemoveSeal(), Is.False);
            Assert.That(l.PullSeal(1), Is.False);
            Assert.That(l.PullPin(1), Is.EqualTo(PinPull.None));
            Assert.That(l.GripBody(), Is.False);
            l.Squeeze(true);
            Assert.That(l.Squeezing, Is.False, "nothing is in the hands yet");
            Assert.That(l.ReadGauge(), Is.False, "the look-round comes first");
            Assert.That(l.TakeNozzle(), Is.False);
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo("지금은 '둘러보기' 차례다."), "one quiet line naming the step that is due");
            Assert.That(l.CurrentIndex, Is.EqualTo(0));
            Assert.That(l.Mistakes, Is.Empty);
        }

        // ------------------------------------------------------------------ 둘러보기, 압력계

        [Test]
        public void TheLookRound_WantsTheThreeParts_EachOnce()
        {
            var l = new L();
            Assert.That(l.See(L.PartLever), Is.False, "not one of the three");
            Assert.That(l.See(L.PartGauge), Is.True);
            Assert.That(l.See(L.PartGauge), Is.False, "once");
            Assert.That(l.HasSeen(L.PartGauge), Is.True);
            Assert.That(l.See(L.PartPin), Is.True);
            Assert.That(l.IsDone(L.StepLook), Is.False);
            Assert.That(l.See(L.PartNozzle), Is.True);
            Assert.That(l.IsDone(L.StepLook), Is.True);
            Assert.That(l.Current.Id, Is.EqualTo(L.StepGauge));
            Assert.That(l.TakeSaid().Single(), Is.EqualTo("압력계, 안전핀, 노즐을 모두 찾았다."));
            Assert.That(l.See(L.PartPin), Is.False, "the look-round is over");
        }

        [Test]
        public void TheGauge_ReadsGreen_OrLeftOfGreenOnTheLowOne_AndTheLabelIsNeverAStep()
        {
            var l = new L();
            foreach (var p in L.LookParts) l.See(p);
            l.TakeNotes();
            Assert.That(ExtinguisherCheck.Zone(l.Needle), Is.EqualTo("ok"));
            Assert.That(l.ReadGauge(), Is.True);
            Assert.That(l.ReadGauge(), Is.False);
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("바늘이 녹색 구간 안에 있다."));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtGauge));
            Assert.That(note.Warn, Is.False);
            Assert.That(l.Current.Id, Is.EqualTo(L.StepSeal));

            var low = new L(BenchLogic.Learn, low: true);
            foreach (var p in L.LookParts) low.See(p);
            low.TakeNotes();
            Assert.That(ExtinguisherCheck.Zone(low.Needle), Is.EqualTo("low"));
            low.ReadGauge();
            note = low.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("바늘이 녹색 구간보다 왼쪽에 있다."));
            Assert.That(note.Warn, Is.True);

            int at = low.CurrentIndex;
            Assert.That(low.ReadLabel(), Is.True);
            Assert.That(low.ReadLabel(), Is.False);
            Assert.That(low.TakeNotes().Single().FactId, Is.EqualTo(FactsHandsOn.ExtLife));
            Assert.That(low.CurrentIndex, Is.EqualTo(at), "worth knowing, never a step");
        }

        // ------------------------------------------------------------------ 봉인줄

        [Test]
        public void TheSeal_ComesOffByADragOrAClick_AndAHalfDragGoesBack()
        {
            var l = new L(BenchLogic.Recall);
            Assert.That(l.PullSeal(0.6), Is.False);
            Assert.That(l.SealProgress, Is.EqualTo(0.6).Within(1e-9));
            l.ReleaseSeal();
            Assert.That(l.SealProgress, Is.EqualTo(0));
            Assert.That(l.PullSeal(0.5), Is.False);
            Assert.That(l.PullSeal(0.6), Is.True);
            Assert.That(l.SealOff, Is.True);
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("봉인줄을 뗐다."));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtSeal));
            Assert.That(l.Current.Id, Is.EqualTo(L.StepPin));
            Assert.That(l.RemoveSeal(), Is.False);

            var click = new L(BenchLogic.Recall);
            Assert.That(click.RemoveSeal(), Is.True, "the no-drag path");
            Assert.That(click.SealProgress, Is.EqualTo(1));
        }

        [Test]
        public void ThePin_UnderTheSeal_OnlyStrains_AndTheBenchSaysWhy()
        {
            var l = new L(BenchLogic.Recall);
            l.GripBody();
            l.TakeNotes();
            Assert.That(l.PullPin(0.2), Is.EqualTo(PinPull.BoundBySeal));
            Assert.That(l.PinProgress, Is.LessThanOrEqualTo(L.SealBind));
            Assert.That(l.TakeNotes(), Is.Null, "a first tug says nothing yet");
            Assert.That(l.PullPin(0.2), Is.EqualTo(PinPull.BoundBySeal));
            var note = l.TakeNotes().Single();
            Assert.That(note.Warn, Is.True);
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtSeal));
            Assert.That(l.Mistakes, Is.EqualTo(new[] { L.SlipPinSeal }));
            Assert.That(l.PullPin(0.5), Is.EqualTo(PinPull.BoundBySeal));
            Assert.That(l.TakeNotes(), Is.Null, "once per grab");
            Assert.That(l.ReleasePin(), Is.False, "a bind is not a half pull");
            Assert.That(l.PinProgress, Is.EqualTo(0));
            Assert.That(l.PinOut, Is.False);
        }

        // ------------------------------------------------------------------ 안전핀

        [Test]
        public void GrippingTheLever_ThePinMovesALittleAndBinds_UntilTheHandGoesToTheBody()
        {
            var l = AtPin();
            Assert.That(l.Hand, Is.EqualTo(L.HandLever));
            Assert.That(l.PullPin(0.2), Is.EqualTo(PinPull.BoundByLever));
            Assert.That(l.PullPin(0.2), Is.EqualTo(PinPull.BoundByLever));
            Assert.That(l.PinProgress, Is.GreaterThan(0).And.LessThanOrEqualTo(L.LeverBind), "it moves a little");
            Assert.That(l.LastPull, Is.EqualTo(PinPull.BoundByLever));
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("손잡이를 쥐고 있어 핀이 잘 빠지지 않는다. 몸통을 잡고 당긴다."), "as strong as the source and no stronger: hard to pull, not never");
            Assert.That(note.Text, Is.EqualTo(L.LeverBindLine));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtPinLever), "the documented slip, with its source");
            Assert.That(note.Warn, Is.True);
            Assert.That(l.Mistakes, Is.EqualTo(new[] { L.SlipPinLever }));
            Assert.That(l.LastSlip, Is.EqualTo(L.SlipPinLever));
            Assert.That(l.PullPin(5), Is.EqualTo(PinPull.BoundByLever), "however hard: the lever holds it");
            Assert.That(l.PinOut, Is.False);
            Assert.That(l.ReleasePin(), Is.False);
            Assert.That(l.PinProgress, Is.EqualTo(0));

            // the same slip again: told again, counted once
            l.PullPin(0.4);
            Assert.That(l.TakeNotes().Single().Warn, Is.True);
            Assert.That(l.Mistakes.Count, Is.EqualTo(1));
            Assert.That(l.Slips, Is.EqualTo(2));
            l.ReleasePin();

            Assert.That(l.GripBody(), Is.True);
            Assert.That(l.GripBody(), Is.False);
            Assert.That(l.Hand, Is.EqualTo(L.HandBody));
            note = l.TakeNotes().Single();
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtPinBody));
            Assert.That(note.Warn, Is.False);
            Assert.That(l.PullPin(0.2), Is.EqualTo(PinPull.Moving), "now it comes");
        }

        [Test]
        public void HoldingTheSqueezeKey_BindsThePinToo_AndPutsTheHandBackOnTheLever()
        {
            var l = AtPin();
            l.GripBody();
            l.Squeeze(true);
            Assert.That(l.Hand, Is.EqualTo(L.HandLever), "squeezing is gripping the lever");
            Assert.That(l.PullPin(1), Is.EqualTo(PinPull.BoundByLever));
            Assert.That(l.PinOut, Is.False);
            l.Squeeze(false);
            Assert.That(l.Hand, Is.EqualTo(L.HandLever), "letting the lever up does not move the hand");
            l.ReleasePin();
            l.GripBody();
            Assert.That(l.PullPin(50), Is.EqualTo(PinPull.Out));
        }

        [Test]
        public void ThePinIsStiff_AHalfPullSpringsBack_AndItTakesOneWholeMotion()
        {
            var l = AtPin();
            l.GripBody();
            l.TakeNotes();
            Assert.That(L.PinGain(0), Is.EqualTo(0.55).Within(1e-9), "stiff until it breaks free");
            Assert.That(L.PinGain(0.45), Is.InRange(0.56, 0.99));
            Assert.That(L.PinGain(0.6), Is.EqualTo(1));
            Assert.That(L.PinGain(0.9), Is.EqualTo(1));

            // a tug: nothing to say
            Assert.That(l.PullPin(0.1), Is.EqualTo(PinPull.Moving));
            Assert.That(l.ReleasePin(), Is.False);
            Assert.That(l.TakeNotes(), Is.Null);
            Assert.That(l.PinTries, Is.EqualTo(0));

            // a real pull that stops short
            for (int i = 0; i < 8; i++) l.PullPin(0.08);
            Assert.That(l.PinProgress, Is.InRange(L.HalfPull, 0.95));
            Assert.That(l.ReleasePin(), Is.True, "it springs back");
            Assert.That(l.PinProgress, Is.EqualTo(0));
            Assert.That(l.PinTries, Is.EqualTo(1));
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("핀이 덜 빠져 제자리로 돌아갔다. 끝까지 한 번에 당긴다."));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtPinForce), "why it is stiff: the product standard");
            Assert.That(note.Warn, Is.False, "amber is for slips; the standard is the reason, not a rule that was broken");
            Assert.That(l.Mistakes, Is.Empty, "a short pull is a try, not a slip");

            // the whole travel in one motion
            int pulls = 0;
            PinPull r = PinPull.None;
            while (pulls < 100 && (r = l.PullPin(0.08)) != PinPull.Out) pulls++;
            Assert.That(r, Is.EqualTo(PinPull.Out));
            Assert.That(pulls, Is.GreaterThan(12), "more drag than the bare travel: the first third is stiff");
            Assert.That(l.PinOut, Is.True);
            Assert.That(l.PinTries, Is.EqualTo(2));
            note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("안전핀이 빠졌다."));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtPinFree));
            Assert.That(l.Current.Id, Is.EqualTo(L.StepNozzle));
            Assert.That(l.PullPin(1), Is.EqualTo(PinPull.None), "it is out");
            Assert.That(l.ReleasePin(), Is.False);
        }

        [Test]
        public void ThereIsNoPullingTooHard_AndEasingBackIsAllowed()
        {
            var l = AtPin();
            l.GripBody();
            l.TakeNotes();
            l.PullPin(0.3);
            double at = l.PinProgress;
            Assert.That(l.PullPin(-0.1), Is.EqualTo(PinPull.Moving));
            Assert.That(l.PinProgress, Is.LessThan(at));
            l.PullPin(-5);
            Assert.That(l.PinProgress, Is.EqualTo(0));
            Assert.That(l.PullPin(1000), Is.EqualTo(PinPull.Out), "a hard pull is a good pull");
            Assert.That(l.Mistakes, Is.Empty);
            Assert.That(l.TakeNotes().All(n => !n.Warn), Is.True);
        }

        [Test]
        public void TheKeyPull_MeetsTheSameBinds()
        {
            var l = AtPin();
            Assert.That(l.PullPinFully(), Is.EqualTo(PinPull.BoundByLever));
            Assert.That(l.TakeNotes().Single().FactId, Is.EqualTo(FactsHandsOn.ExtPinLever), "said at once: there is no drag to feel");
            Assert.That(l.PinOut, Is.False);
            l.ReleasePin();
            l.GripBody();
            Assert.That(l.PullPinFully(), Is.EqualTo(PinPull.Out));

            var sealed_ = new L(BenchLogic.Recall);
            Assert.That(sealed_.PullPinFully(), Is.EqualTo(PinPull.BoundBySeal));
            Assert.That(sealed_.Mistakes, Is.EqualTo(new[] { L.SlipPinSeal }));
        }

        // ------------------------------------------------------------------ 노즐, 손잡이

        [Test]
        public void TheNozzle_ComesOutOfItsClip_OnlyWhenItIsItsTurn()
        {
            var l = AtPin();
            Assert.That(l.LiftNozzle(0.5), Is.False);
            Assert.That(l.NozzleProgress, Is.EqualTo(0));
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo("지금은 '안전핀 뽑기' 차례다."));
            l.GripBody(); l.PullPin(50); l.TakeNotes();
            Assert.That(l.LiftNozzle(0.6), Is.False);
            l.ReleaseNozzle();
            Assert.That(l.NozzleProgress, Is.EqualTo(0), "let go early: back in the clip");
            Assert.That(l.LiftNozzle(0.6), Is.False);
            Assert.That(l.LiftNozzle(0.6), Is.True);
            Assert.That(l.NozzleOut, Is.True);
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("노즐을 빼서 앞쪽으로 향했다."));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtSweep));
            Assert.That(l.Current.Id, Is.EqualTo(L.StepSqueeze));
        }

        [Test]
        public void WithThePinIn_SqueezingDoesNothing_AndSaysTheKnownLine()
        {
            var l = AtPin();
            l.Squeeze(true);
            Run(l, 1);
            Assert.That(l.Spraying, Is.False);
            Assert.That(l.SprayTime, Is.EqualTo(0));
            Assert.That(l.Powder, Is.EqualTo(L.Capacity));
            var notes = l.TakeNotes();
            Assert.That(notes.Count, Is.EqualTo(1), "not every frame");
            Assert.That(notes[0].Text, Is.EqualTo(L.PinInLine));
            Assert.That(notes[0].Warn, Is.True);
            Assert.That(l.Mistakes, Is.EqualTo(new[] { L.SlipSqueezePin }));
            Run(l, L.SayEvery);
            Assert.That(l.TakeNotes().Count, Is.EqualTo(1), "again after a while, while it is still held");
            l.Squeeze(false);
            Run(l, L.SayEvery + 1);
            Assert.That(l.TakeNotes(), Is.Null);
        }

        [Test]
        public void PinOutButNozzleInItsClip_ThePowderComesAnyway_AndIsWastedThere()
        {
            var l = AtPin();
            l.GripBody(); l.PullPin(50); l.TakeNotes();
            l.Squeeze(true);
            Run(l, 0.5);
            Assert.That(l.Spraying, Is.True, "with the pin out the lever discharges at once, nozzle in its clip or not");
            Assert.That(l.FromClip, Is.True);
            Assert.That(l.Powder, Is.LessThan(L.Capacity), "it is used up");
            Assert.That(l.SprayTime, Is.EqualTo(0), "none of it reaches the boards");
            Assert.That(l.ClipTime, Is.GreaterThan(0.4));
            for (int z = 0; z < 3; z++) Assert.That(l.Cover(z), Is.EqualTo(0));
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo(L.ClipLine));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtSweep));
            Assert.That(note.Warn, Is.False, "advice, not a slip: no source names it");
            Assert.That(l.Mistakes, Is.Empty);
            l.Squeeze(false);
            Assert.That(l.Spraying, Is.False);
            Assert.That(l.IsCurrent(L.StepNozzle), Is.True, "the nozzle is still due");
            Assert.That(l.Result()["clipSpray"], Is.Not.Null);
        }

        [Test]
        public void ARecallBenchThatRanDryFromTheClip_IsFilledAgain_AndCanStillBeFinished()
        {
            var l = new L(BenchLogic.Recall);
            l.RemoveSeal(); l.GripBody(); l.PullPin(50); l.TakeNotes();
            l.Squeeze(true);
            Run(l, L.Capacity + 1);
            Assert.That(l.Empty, Is.True);
            l.Squeeze(false);
            Assert.That(l.Powder, Is.EqualTo(L.Capacity), "refilled in every mode");
            l.TakeNozzle();
            l.Squeeze(true); Run(l, L.RecallSpray + 0.1); l.Squeeze(false);
            Assert.That(l.Done, Is.True);
        }

        [Test]
        public void ALowPressureOne_HasAShortWeakDischarge_AndSaysSo()
        {
            var l = new L(BenchLogic.Recall, low: true);
            Assert.That(l.Charge, Is.EqualTo(L.LowCapacity));
            Assert.That(l.Powder, Is.EqualTo(L.LowCapacity));
            Assert.That(ExtinguisherCheck.Zone(l.Needle), Is.EqualTo("low"), "the needle left of green, as 1장 found it");
            l.RemoveSeal(); l.GripBody(); l.PullPin(50); l.TakeNozzle(); l.TakeNotes();
            l.Squeeze(true);
            l.Tick(Dt);
            Assert.That(l.Spraying, Is.True);
            Assert.That(l.Pressure, Is.LessThanOrEqualTo(L.LowStrength + 1e-9), "a weak jet");
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo(L.LowLine));
            Assert.That(note.Text, Is.EqualTo("손잡이를 움켜쥐었다. 분말이 힘없이 나온다."), "the first-person view's own line, word for word");
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtGauge));
            Assert.That(note.Warn, Is.True);
            Run(l, L.RecallSpray);
            l.Squeeze(false);
            Assert.That(l.Done, Is.True, "letting go after a real squeeze finishes the recall");
            Assert.That((bool)l.Result()["low"], Is.True);

            // it does not sweep the boards in one charge, and in the learn mode a short squeeze is enough too
            var learn = new L(BenchLogic.Learn, low: true);
            foreach (var p in L.LookParts) learn.See(p);
            learn.ReadGauge(); learn.RemoveSeal(); learn.GripBody(); learn.PullPin(50); learn.TakeNozzle();
            learn.Squeeze(true);
            foreach (var aim in new[] { -0.8, 0.0, 0.8 }) { learn.SetAim(aim); Run(learn, L.CoverNeed + 0.2); }
            Assert.That(learn.Swept, Is.False, "weak powder covers less");
            learn.Squeeze(false);
            Assert.That(learn.Done, Is.True);

            var full = new L(BenchLogic.Recall);
            Assert.That(full.Charge, Is.EqualTo(L.Capacity));
            Assert.That(full.Strength, Is.EqualTo(1.0));
        }

        [Test]
        public void TheGaugeReadJustBefore_IsNotAskedAgain_AndTheNeedleIsWhereItWasSeen()
        {
            var l = new L(BenchLogic.Learn, gaugeChecked: true, needle: ExtinguisherCheck.CorridorNeedle);
            Assert.That(l.Has(L.StepGauge), Is.False, "no second gauge check of the same extinguisher");
            Assert.That(l.Steps.Count, Is.EqualTo(5));
            Assert.That(l.GaugeRead, Is.True);
            Assert.That(l.GaugeChecked, Is.True);
            Assert.That(ExtinguisherCheck.Zone(l.Needle), Is.EqualTo("low"), "the needle where the check showed it");
            Assert.That(l.TakeSaid().Single(), Is.EqualTo(L.GaugeSeenLine));
            foreach (var p in L.LookParts) l.See(p);
            Assert.That(l.Current.Id, Is.EqualTo(L.StepSeal));
            Assert.That(l.ReadGauge(), Is.False);
            Assert.That(l.Low, Is.False, "the practice is a virtual one: the powder is the practice amount");

            var plain = new L();
            Assert.That(plain.Has(L.StepGauge), Is.True);
            Assert.That(plain.TakeNotes(), Is.Null);
            var recall = new L(BenchLogic.Recall, gaugeChecked: true);
            Assert.That(recall.Has(L.StepGauge), Is.False);
            Assert.That(recall.TakeNotes(), Is.Null, "the recall has no gauge step to replace");

            var seen = new L(BenchLogic.Learn, needle: ExtinguisherCheck.CorridorNeedle);
            foreach (var p in L.LookParts) seen.See(p);
            seen.TakeNotes();
            seen.ReadGauge();
            var note = seen.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("바늘이 녹색 구간보다 왼쪽에 있다."));
            Assert.That(note.Warn, Is.True);
        }

        [Test]
        public void TheLabel_ReadsADate()
        {
            var l = new L();
            Assert.That(l.ReadLabel(), Is.True);
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Does.Contain(L.LabelDate));
            Assert.That(L.LabelDate, Does.Match("^제조 [0-9]{4}년 [0-9]{1,2}월$"));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtLife));
        }

        [Test]
        public void Squeezing_Discharges_LettingGoStopsAtOnce_AndTheNeedleFalls()
        {
            var l = AtSqueeze();
            double needle = l.Needle;
            l.Squeeze(true);
            l.Tick(Dt);
            Assert.That(l.Spraying, Is.True, "the powder comes at once");
            Assert.That(l.Hand, Is.EqualTo(L.HandLever));
            Run(l, 1);
            Assert.That(l.Powder, Is.LessThan(L.Capacity));
            Assert.That(l.SprayTime, Is.GreaterThan(0.9));
            Assert.That(l.Needle, Is.LessThan(needle), "the gauge falls as it empties");
            l.Squeeze(false);
            Assert.That(l.Spraying, Is.False, "the moment the lever is let go");
            double left = l.Powder;
            Run(l, 1);
            Assert.That(l.Powder, Is.EqualTo(left));
            Assert.That(l.Done, Is.False, "one spot is not a sweep");
            Assert.That(l.TakeNotes(), Is.Null);
        }

        [Test]
        public void Sweeping_CoversTheThreeBoards_ThenLettingGoFinishes()
        {
            var l = AtSqueeze();
            Assert.That(L.Zone(-0.8), Is.EqualTo(0));
            Assert.That(L.Zone(0), Is.EqualTo(1));
            Assert.That(L.Zone(0.8), Is.EqualTo(2));
            l.Squeeze(true);
            l.SetAim(-5);
            Assert.That(l.Aim, Is.EqualTo(-1), "the aim stays on the target");
            Run(l, L.CoverNeed + 0.2);
            Assert.That(l.Cover(0), Is.EqualTo(1));
            Assert.That(l.Cover(1), Is.EqualTo(0));
            Assert.That(l.Cover(7), Is.EqualTo(0));
            Assert.That(l.Swept, Is.False);
            l.SetAim(0); Run(l, L.CoverNeed + 0.2);
            l.SetAim(0.8); Run(l, L.CoverNeed + 0.2);
            Assert.That(l.Swept, Is.True);
            var note = l.TakeNotes().Single();
            Assert.That(note.Text, Does.Contain("쓸듯이"));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtSweep));
            Assert.That(l.Done, Is.False, "still squeezing");
            l.Squeeze(false);
            Assert.That(l.Done, Is.True);
            note = l.TakeNotes().Single();
            Assert.That(note.Text, Is.EqualTo("손잡이를 놓자 분말이 멈췄다."));
            Assert.That(note.FactId, Is.EqualTo(FactsHandsOn.ExtRelease));
            Assert.That(l.Current, Is.Null);
            Assert.That(l.CurrentIndex, Is.EqualTo(l.Steps.Count));
        }

        [Test]
        public void InAnEmergency_AShortSqueezeAndLettingGoIsEnough()
        {
            var l = new L(BenchLogic.Recall);
            l.RemoveSeal(); l.GripBody(); l.PullPin(50); l.TakeNozzle();
            l.Squeeze(true); Run(l, 0.2); l.Squeeze(false);
            Assert.That(l.Done, Is.False, "barely a puff");
            l.Squeeze(true); Run(l, L.RecallSpray); l.Squeeze(false);
            Assert.That(l.Done, Is.True);
            Assert.That(l.Swept, Is.False, "no sweep asked for");
            Assert.That(l.Seconds, Is.LessThan(20));
        }

        [Test]
        public void ThePowderRunsOut_AndThePracticeOneIsFilledAgain()
        {
            var l = AtSqueeze();
            l.Squeeze(true);
            Run(l, L.Capacity + 1);
            Assert.That(l.Powder, Is.EqualTo(0));
            Assert.That(l.Empty, Is.True);
            Assert.That(l.Spraying, Is.False);
            Assert.That(l.Needle, Is.LessThan(ExtinguisherCheck.GreenFrom));
            Assert.That(l.Done, Is.False, "all on one board");
            l.TakeNotes();
            l.Squeeze(false);
            Assert.That(l.Powder, Is.EqualTo(L.Capacity));
            Assert.That(l.Empty, Is.False);
            Assert.That(l.TakeSaid().Single(), Is.EqualTo("분말을 다 썼다. 연습용이라 다시 채웠다."));
            Sweep(l);
            l.Squeeze(false);
            Assert.That(l.Done, Is.True);
        }

        // ------------------------------------------------------------------ result

        [Test]
        public void TheResult_SaysWhatWasDone_HowLong_AndWhichSlips()
        {
            var l = new L();
            Run(l, 2);
            foreach (var p in L.LookParts) l.See(p);
            l.ReadGauge();
            l.RemoveSeal();
            l.PullPin(0.4); l.ReleasePin();        // the slip: hand on the lever
            l.GripBody();
            l.PullPin(0.6); l.ReleasePin();        // a short pull
            l.PullPin(50);
            l.TakeNozzle();
            Sweep(l);
            l.Squeeze(false);
            Assert.That(l.Done, Is.True);
            double seconds = l.Seconds;
            Run(l, 5);
            Assert.That(l.Seconds, Is.EqualTo(seconds), "the clock stops when it is done");

            var r = l.Result();
            Assert.That((string)r["id"], Is.EqualTo("extinguisher"));
            Assert.That((string)r["mode"], Is.EqualTo("learn"));
            Assert.That((bool)r["done"], Is.True);
            Assert.That((bool)r["skipped"], Is.False);
            Assert.That((double)r["seconds"], Is.EqualTo(seconds).Within(0.06));
            Assert.That(r["mistakes"].Select(m => (string)m), Is.EqualTo(new[] { L.SlipPinLever }));
            Assert.That(((JArray)r["steps"]).Select(s => (string)s["id"]), Is.EqualTo(l.Steps.Select(s => s.Id)));
            Assert.That(((JArray)r["steps"]).All(s => (bool)s["done"]), Is.True);
            Assert.That((int)r["pinTries"], Is.EqualTo(2));
            Assert.That((bool)r["sprayed"], Is.True);
            Assert.That((bool)r["swept"], Is.True);
            l.Skip();
            Assert.That((bool)l.Result()["skipped"], Is.False, "leaving a finished bench is not skipping it");
        }

        [Test]
        public void Skipping_LeavesTheBenchAsItIs()
        {
            var l = new L(BenchLogic.Recall);
            l.RemoveSeal();
            Run(l, 1);
            l.Skip();
            Run(l, 3);
            var r = l.Result();
            Assert.That((bool)r["skipped"], Is.True);
            Assert.That((bool)r["done"], Is.False);
            Assert.That((double)r["seconds"], Is.EqualTo(1).Within(0.06), "the clock stops when the player leaves");
            Assert.That(((JArray)r["steps"]).Select(s => (bool)s["done"]), Is.EqualTo(new[] { true, false, false, false }));
            Assert.That((string)r["mode"], Is.EqualTo("recall"));
        }

        [Test]
        public void TheBaseRules_ReachedPastAndNotes()
        {
            var l = new L(BenchLogic.Recall);
            Assert.That(l.Has(L.StepLook), Is.False);
            Assert.That(l.Past(L.StepLook), Is.True, "a step this mode leaves out waits on nothing");
            Assert.That(l.Reached(L.StepLook), Is.False);
            Assert.That(l.Reached(L.StepSeal), Is.True);
            Assert.That(l.Reached(L.StepPin), Is.False);
            Assert.That(l.IsCurrent(L.StepSeal), Is.True);
            Assert.That(l.TakeNotes(), Is.Null);
            Assert.That(l.TakeSaid(), Is.Null);
            l.RemoveSeal();
            Assert.That(l.Past(L.StepSeal), Is.True);
            Assert.That(l.Reached(L.StepPin), Is.True);
            var said = l.TakeSaid();
            Assert.That(said, Is.EqualTo(new List<string> { "봉인줄을 뗐다." }));
            Assert.That(l.TakeSaid(), Is.Null, "taken once");
        }
    }
}
