// The AED gallery bench's rules (Game/HandsOn/AedBenchLogic.cs, id "aed"): the rail's order (look, power, wipe, the two
// pads in either order, the connector, the clear call, the shock), the pads' places shared with the CPR minigame, the
// partner's hand that makes the shock button a slip until everyone is clear, Enter walking it all, and the result.
using System.Linq;
using AiOn.Game;
using AiOn.Game.HandsOn;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class CprAedBenchTests
    {
        static AedBenchLogic AtPads()
        {
            var l = new AedBenchLogic();
            l.See(AedBenchLogic.PartPower); l.See(AedBenchLogic.PartShock);
            Assert.That(l.PressPower(), Is.True);
            Assert.That(l.Wipe(AedDrill.WipeNeed), Is.True);
            return l;
        }

        static AedBenchLogic AtShock()
        {
            var l = AtPads();
            l.PlacePad(1); l.PlacePad(2);
            Assert.That(l.Plug(), Is.True);
            Assert.That(l.Clear(), Is.True);
            l.Tick(AedBenchLogic.AnalyzeSeconds + 0.1);
            Assert.That(l.ShockReady, Is.True);
            return l;
        }

        [Test]
        public void TheRail_IsTheOfficialOrder_WithShortTitlesAndAedFacts()
        {
            var l = new AedBenchLogic();
            Assert.That(l.Id, Is.EqualTo("aed"));
            Assert.That(l.Mode, Is.EqualTo(BenchLogic.FreeMode));
            Assert.That(l.Steps.Select(s => s.Id), Is.EqualTo(new[] { "look", "power", "wipe", "pad1", "pad2", "connect", "clear", "shock" }));
            foreach (var s in l.Steps)
            {
                Assert.That(s.Title.Length, Is.LessThanOrEqualTo(BenchStep.MaxTitle), s.Id);
                Assert.That(s.Hint, Is.Not.Empty, s.Id);
                if (s.FactId != null) Assert.That(FactsHandsOn.Aed, Does.Contain(s.FactId), s.Id);
            }
            Assert.That(l.FactIds, Is.SubsetOf(FactsHandsOn.Aed));
            Assert.That(l.FactIds, Does.Contain(FactsHandsOn.AedResume).And.Contain(FactsHandsOn.AedRepeat));
        }

        [Test]
        public void Looking_FindsBothButtons_OrThePowerButtonEndsIt()
        {
            var l = new AedBenchLogic();
            Assert.That(l.See(AedBenchLogic.PartPower), Is.True);
            Assert.That(l.See(AedBenchLogic.PartPower), Is.False, "once");
            Assert.That(l.IsDone("look"), Is.False);
            Assert.That(l.See(AedBenchLogic.PartShock), Is.True);
            Assert.That(l.IsDone("look"), Is.True);
            var quick = new AedBenchLogic();
            Assert.That(quick.PressPower(), Is.True, "pressing power while looking round is fine");
            Assert.That(quick.IsDone("look") && quick.IsDone("power"), Is.True);
        }

        [Test]
        public void ThePads_WaitForTheWipe_GoOnEitherOrder_AndSlideBackOffTheirPlace()
        {
            var l = new AedBenchLogic();
            l.PressPower();
            Assert.That(l.PlacePad(1), Is.EqualTo(AedDrop.NotYet), "the wipe is the step");
            Assert.That(l.TakeNotes().Last().FactId, Is.EqualTo(FactsHandsOn.AedWipe));
            l.Wipe(0.5); l.Wipe(0.6);
            Assert.That(l.IsDone("wipe"), Is.True);
            Assert.That(l.DropPad(2, 0, 25), Is.EqualTo(AedDrop.Off));
            Assert.That(l.DropPad(2, AedZones.Pad1.Across, AedZones.Pad1.Down), Is.EqualTo(AedDrop.Swapped));
            Assert.That(l.DropPad(2, AedZones.Pad2.Across, AedZones.Pad2.Down), Is.EqualTo(AedDrop.Placed));
            Assert.That(l.IsDone("pad2"), Is.True); Assert.That(l.IsDone("pad1"), Is.False);
            Assert.That(l.PlacePad(1), Is.EqualTo(AedDrop.Placed));
            Assert.That(l.IsCurrent("connect"), Is.True);
            Assert.That(l.Mistakes, Is.Empty, "a pad that slides back is not a slip");
        }

        [Test]
        public void TheShockWhileThePartnersHandIsOn_IsTheSlip()
        {
            var l = AtShock();
            Assert.That(l.HelperHands, Is.True, "the hand is back on the chest when the button lights");
            Assert.That(l.PressShock(), Is.False);
            Assert.That(l.Mistakes, Is.EqualTo(new[] { AedBenchLogic.SlipShockTouch }));
            Assert.That(l.Unclear, Is.EqualTo(1));
            Assert.That(l.Clear(), Is.True);
            Assert.That(l.HelperHands, Is.False);
            Assert.That(l.PressShock(), Is.True);
            Assert.That(l.Done, Is.True);
            Assert.That(l.Shocked, Is.True);
            var notes = l.TakeNotes();
            Assert.That(notes.Select(n => n.FactId), Does.Contain(FactsHandsOn.AedResume).And.Contain(FactsHandsOn.AedRepeat));
            var r = l.Result();
            Assert.That((int)r["unclear"], Is.EqualTo(1));
            Assert.That((bool)r["shocked"], Is.True);
            Assert.That((bool)r["done"], Is.True);
        }

        [Test]
        public void TheAnalysis_WaitsForTheClearCall_ThenRunsItsShortCourse()
        {
            var l = AtPads();
            l.PlacePad(1); l.PlacePad(2); l.Plug();
            Assert.That(l.HelperHands, Is.True);
            Assert.That(l.PressShock(), Is.False, "nothing to press yet");
            l.Tick(10);
            Assert.That(l.IsCurrent("clear"), Is.True, "it waits for the call");
            l.Clear();
            Assert.That(l.Analyzing, Is.True);
            l.Tick(1);
            Assert.That(l.ShockReady, Is.False);
            l.Tick(AedBenchLogic.AnalyzeSeconds);
            Assert.That(l.ShockReady, Is.True);
        }

        [Test]
        public void Enter_WalksTheWholeBench_WithoutASlip()
        {
            var l = new AedBenchLogic();
            for (int i = 0; i < 40 && !l.Done; i++)
            {
                l.Next();
                l.Tick(AedBenchLogic.AnalyzeSeconds + 0.1);
            }
            Assert.That(l.Done, Is.True);
            Assert.That(l.Mistakes, Is.Empty);
            Assert.That(l.Clears, Is.EqualTo(2));
            Assert.That(l.Drill.PadsReady, Is.True);
        }
    }
}
