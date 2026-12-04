// 손으로 익히기, the radio bench's rules (Game/HandsOn/RadioBenchLogic.cs, RadioBenchDial.cs): the steps of learn and
// recall, the look-round before handling, the cells that seat only the right way round (the second slot runs the other
// way), power, band and antenna in any order, the dial that locks only when turned slowly onto the station and coasts
// past it when flicked, the flat cells that light the lamp dimly and die and the crank that charges instead, the result
// and what it carries to the listening screen.
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Game.HandsOn;
using AiOn.UI;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using L = AiOn.Game.HandsOn.RadioBenchLogic;

namespace AiOn.Tests
{
    public class HandsOnRadioTests
    {
        const double Dt = 1 / 30.0;

        static void Run(L l, double seconds) { for (double t = 0; t < seconds; t += Dt) l.Tick(Dt); }

        static List<string> Said(L l) => l.TakeSaid() ?? new List<string>();

        /// <summary>The learn bench with the look-round behind it.</summary>
        static L Looked(string battery = L.BatteryOk)
        {
            var l = new L(BenchLogic.Learn, null, battery);
            foreach (var p in L.LookParts) l.See(p);
            l.TakeNotes();
            return l;
        }

        /// <summary>The learn bench with both cells seated (the second turned to its slot's mark).</summary>
        static L Celled(string battery = L.BatteryOk)
        {
            var l = Looked(battery);
            Assert.That(l.OpenDoor(), Is.True);
            Assert.That(l.Insert(0), Is.EqualTo(CellTry.Seated));
            Assert.That(l.FlipCell(1), Is.True);
            Assert.That(l.Insert(1), Is.EqualTo(CellTry.Seated));
            l.TakeNotes();
            return l;
        }

        /// <summary>Switched on, on FM, the antenna out: ready to tune.</summary>
        static L ReadyToTune()
        {
            var l = Celled();
            l.SetWheel(L.WheelOn);
            l.SetBand(L.BandFm);
            l.SetAntenna(1);
            l.TakeNotes();
            return l;
        }

        // ------------------------------------------------------------------ steps

        [Test]
        public void LearnHasEveryStepRecallOnlyPowerAntennaTune()
        {
            var learn = new L(BenchLogic.Learn);
            CollectionAssert.AreEqual(new[] { L.StepLook, L.StepBatteries, L.StepPower, L.StepBand, L.StepAntenna, L.StepTune, L.StepListen }, learn.Steps.Select(s => s.Id).ToArray());
            var recall = new L(BenchLogic.Recall);
            CollectionAssert.AreEqual(new[] { L.StepPower, L.StepAntenna, L.StepTune }, recall.Steps.Select(s => s.Id).ToArray());
            foreach (var s in learn.Steps.Concat(recall.Steps))
            {
                Assert.That(s.Title.Length, Is.LessThanOrEqualTo(BenchStep.MaxTitle), s.Id);
                Assert.That(s.Hint, Is.Not.Empty, s.Id);
                Assert.That(s.Hint, Does.Not.Contain("!"), s.Id);
            }
            Assert.That(recall.CellsIn, Is.True, "in an emergency the story has the cells in");
            Assert.That(recall.Band, Is.EqualTo(L.BandFm));
            Assert.That(learn.Band, Is.EqualTo(L.BandAm), "the radio is found set to AM: the band step has something to do");
        }

        [Test]
        public void EveryFactTheBenchShowsIsAVerifiedHandsOnFact()
        {
            foreach (var mode in new[] { BenchLogic.Learn, BenchLogic.Recall })
                foreach (var shelter in new[] { false, true })
                    foreach (var f in new L(mode, null, L.BatteryOk, shelter).FactIds)
                        Assert.That(FactsHandsOn.All, Does.Contain(f), f);
            Assert.That(new L(BenchLogic.Learn).Step(L.StepListen).FactId, Is.EqualTo(FactsHandsOn.RadioListen));
            Assert.That(new L(BenchLogic.Learn, null, L.BatteryOk, true).Step(L.StepListen).FactId, Is.EqualTo(FactsHandsOn.RadioShelter), "in a shelter: keep listening");
            Assert.That(new L(BenchLogic.Learn).Step(L.StepBand).FactId, Is.EqualTo(FactsHandsOn.RadioFm));
            Assert.That(new L(BenchLogic.Learn).Step(L.StepBatteries).FactId, Is.EqualTo(FactsHandsOn.RadioBatteries));
            Assert.That(new L(BenchLogic.Learn).Step(L.StepAntenna).FactId, Is.Null, "pulling the antenna out is device handling, not an official rule");
            Assert.That(new L(BenchLogic.Learn).Step(L.StepPower).FactId, Is.Null, "the radio's operating order is never shown as official");
        }

        [Test]
        public void TheTuneHintNamesTheStorysOfficialStation()
        {
            var st = new[] { new RadioStation { Freq = 95.1, Kind = "music" }, new RadioStation { Freq = 99.3, Kind = "rumor" }, new RadioStation { Freq = 102.1, Kind = "official" } };
            var l = new L(BenchLogic.Recall, st);
            Assert.That(l.Target.Freq, Is.EqualTo(102.1));
            Assert.That(l.Step(L.StepTune).Hint, Does.Contain("102.1MHz"));
            Assert.That(new L(BenchLogic.Recall).Target.Freq, Is.EqualTo(L.DefaultTarget), "no list: the game's own fictional broadcaster");
        }

        [Test]
        public void ConstantsMatchTheStoryAndTheListeningScreen()
        {
            Assert.That(L.DefaultTarget, Is.EqualTo(AiOn.Story.StoryCommon.RadioFreq));
            Assert.That(L.Lock, Is.EqualTo(RadioLogic.Lock));
            Assert.That(L.BenchId, Is.EqualTo("radio"));
        }

        // ------------------------------------------------------------------ look, cells

        [Test]
        public void NothingIsHandledBeforeTheLookRound()
        {
            var l = new L(BenchLogic.Learn);
            Assert.That(l.OpenDoor(), Is.False);
            l.SetWheel(1); l.SetAntenna(1); l.SetBand(L.BandFm);
            Assert.That(l.Wheel, Is.EqualTo(0)); Assert.That(l.Antenna, Is.EqualTo(0)); Assert.That(l.Band, Is.EqualTo(L.BandAm));
            Assert.That(l.See("grille"), Is.False, "only the four parts count");
            foreach (var p in L.LookParts) Assert.That(l.See(p), Is.True);
            Assert.That(l.IsDone(L.StepLook), Is.True);
            Assert.That(l.Ready, Is.True);
        }

        [Test]
        public void ACellSeatsOnlyWithItsPlusOnTheMouldedMark()
        {
            var l = Looked();
            Assert.That(l.Insert(0), Is.EqualTo(CellTry.DoorShut), "the door first");
            Assert.That(l.CellSeated(0), Is.False);
            l.OpenDoor(); l.TakeNotes();
            Assert.That(l.Fits(0), Is.True, "a cell as it lies fits the first slot");
            Assert.That(l.Insert(0), Is.EqualTo(CellTry.Seated));
            Assert.That(l.SlotOf(0), Is.EqualTo(0));
            l.TakeNotes();
            Assert.That(l.Fits(1), Is.False, "the second slot runs the other way");
            Assert.That(l.TakeCell(1), Is.True);
            Assert.That(l.Insert(1), Is.EqualTo(CellTry.Reversed));
            Assert.That(l.CellSeated(1), Is.False, "the wrong way round it does not seat");
            var n = l.TakeNotes().Single();
            Assert.That(n.Warn, Is.True);
            Assert.That(n.Text, Is.EqualTo(L.ReversedLine));
            Assert.That(n.Text, Does.Contain("+").And.Contain("-"));
            CollectionAssert.AreEqual(new[] { L.SlipReversed }, l.Mistakes);
            Assert.That(l.Insert(1), Is.EqualTo(CellTry.Reversed));
            Assert.That(l.Mistakes.Count, Is.EqualTo(1), "a slip is recorded once");
            Assert.That(l.Reversals, Is.EqualTo(2));
            Assert.That(l.FlipCell(1), Is.True);
            Assert.That(l.Insert(1), Is.EqualTo(CellTry.Seated));
            Assert.That(l.CellsIn && l.IsDone(L.StepBatteries), Is.True);
            Assert.That(l.TakeNotes().Last().FactId, Is.EqualTo(FactsHandsOn.RadioBatteries));
            Assert.That(l.FlipCell(1), Is.False, "a seated cell is not turned");
        }

        [Test]
        public void TheSlotsFollowTheModelsMarkers()
        {
            var l = Looked();
            l.SlotSign = new[] { -1, 1 }; // a model whose markers run the other way
            l.OpenDoor();
            Assert.That(l.Insert(0), Is.EqualTo(CellTry.Reversed));
            l.FlipCell(0);
            Assert.That(l.Insert(0), Is.EqualTo(CellTry.Seated));
            Assert.That(l.Insert(1), Is.EqualTo(CellTry.Seated));
        }

        [Test]
        public void TheDoorFallsOpenPastHalfAndShutsShortOfIt()
        {
            var l = Looked();
            l.PullDoor(0.3); l.ReleaseDoor();
            Assert.That(l.DoorOpen, Is.False); Assert.That(l.DoorProgress, Is.EqualTo(0));
            l.PullDoor(0.6); l.ReleaseDoor();
            Assert.That(l.DoorOpen, Is.True);
            var m = Looked();
            m.PullDoor(1.2);
            Assert.That(m.DoorOpen, Is.True, "pulled all the way it is open before the hand lets go");
        }

        // ------------------------------------------------------------------ power, order

        [Test]
        public void NoCellsNoPower()
        {
            var l = Looked();
            l.SetWheel(L.WheelOn);
            Assert.That(l.SwitchOn, Is.True);
            Assert.That(l.Powered, Is.False);
            Assert.That(Said(l), Does.Contain(L.NoCellsLine));
            Assert.That(l.PowerLamp, Is.EqualTo(0));
        }

        [Test]
        public void ThePowerWheelSwitchesPastItsClick()
        {
            var l = Celled();
            l.SetWheel(L.WheelClick * 0.8);
            Assert.That(l.Powered, Is.False, "short of the click it is still off");
            l.SetWheel(L.WheelClick + 0.01);
            Assert.That(l.Powered, Is.True);
            Assert.That(l.PowerLamp, Is.EqualTo(1));
            Assert.That(l.IsDone(L.StepPower), Is.True);
            l.ToggleWheel();
            Assert.That(l.Powered, Is.False);
            l.ToggleWheel();
            Assert.That(l.Wheel, Is.EqualTo(L.WheelOn));
        }

        [Test]
        public void CellsPutInWithTheWheelLeftOnPowerTheRadio()
        {
            var l = Looked();
            l.SetWheel(L.WheelOn);
            l.OpenDoor(); l.Insert(0); l.FlipCell(1); l.Insert(1);
            Assert.That(l.Powered, Is.True);
            Assert.That(l.IsDone(L.StepPower), Is.True);
        }

        [Test]
        public void AntennaAndBandMayComeBeforeOrAfterPower()
        {
            var l = Looked();
            l.SetAntenna(1);
            l.SetBand(L.BandFm);
            Assert.That(l.IsDone(L.StepAntenna) && l.IsDone(L.StepBand), Is.True, "done ahead of the rail");
            Assert.That(l.Current.Id, Is.EqualTo(L.StepBatteries), "the rail still points at the first step not done");
            l.OpenDoor(); l.Insert(0); l.FlipCell(1); l.Insert(1);
            l.SetWheel(L.WheelOn);
            Assert.That(l.Current.Id, Is.EqualTo(L.StepTune), "power done: band and antenna were already behind us");

            var r = Celled();
            r.SetWheel(L.WheelOn);
            r.SetAntenna(1);
            Assert.That(r.IsDone(L.StepAntenna), Is.True);
            Assert.That(r.Current.Id, Is.EqualTo(L.StepBand));
        }

        [Test]
        public void TheAntennaRisesFirstThenTelescopes()
        {
            var l = Looked();
            l.SetAntenna(L.AntennaRaise);
            Assert.That(l.Raise, Is.EqualTo(1).Within(1e-9));
            Assert.That(l.Extend, Is.EqualTo(0).Within(1e-9));
            Assert.That(l.AntennaFactor, Is.LessThan(1));
            l.SetAntenna(1);
            Assert.That(l.Extend, Is.EqualTo(1).Within(1e-9));
            Assert.That(l.AntennaFactor, Is.EqualTo(1).Within(1e-9));
            l.SetAntenna(0);
            Assert.That(l.AntennaFactor, Is.EqualTo(L.AntennaFolded).Within(1e-9));
        }

        // ------------------------------------------------------------------ tuning

        [Test]
        public void HeldStillOnTheStationItLocksAfterTheHoldTime()
        {
            var l = ReadyToTune();
            l.Dial.Set(l.Target.Freq + 0.05);
            Run(l, L.LockHold * 0.5);
            Assert.That(l.Tuned, Is.False, "not yet: it must stay on it");
            Run(l, L.LockHold * 0.8);
            Assert.That(l.Tuned, Is.True);
            Assert.That(l.IsDone(L.StepTune), Is.True);
            Assert.That(Said(l), Has.Some.Contains("102.1MHz"));
        }

        [Test]
        public void ASlowDragLocksIn()
        {
            var l = ReadyToTune();
            l.Dial.Set(l.Target.Freq - 0.6);
            l.GrabDial();
            double perTick = 0.5 * Dt / RadioBenchDial.MhzPerTurn * 360; // 0.5 MHz per second
            for (int i = 0; i < 90 && !l.Tuned; i++)
            {
                if (l.Dial.Mhz < l.Target.Freq) l.TurnDial(perTick);
                l.Tick(Dt);
            }
            Assert.That(l.Tuned, Is.True);
            Assert.That(l.Overshoots, Is.EqualTo(0));
        }

        [Test]
        public void SpinningFastOvershootsAndNeverLocks()
        {
            var l = ReadyToTune();
            l.Dial.Set(l.Target.Freq - 1.5);
            l.GrabDial();
            double perTick = 3.0 * Dt / RadioBenchDial.MhzPerTurn * 360; // 3 MHz per second
            for (int i = 0; i < 30; i++) { l.TurnDial(perTick); l.Tick(Dt); }
            Assert.That(l.Dial.Mhz, Is.GreaterThan(l.Target.Freq + L.Window), "it ran past the station");
            Assert.That(l.Tuned, Is.False);
            Assert.That(l.Overshoots, Is.GreaterThanOrEqualTo(1));
            Assert.That(Said(l), Does.Contain(L.OvershootLine));
            Assert.That(l.Mistakes, Is.Empty, "running past a station is not a documented mistake: a plain line");
        }

        [Test]
        public void AFastTurnSmearsTheSignal()
        {
            Assert.That(L.SpeedFactor(0.5), Is.EqualTo(1));
            Assert.That(L.SpeedFactor(L.LockSpeed), Is.EqualTo(1));
            Assert.That(L.SpeedFactor(3), Is.LessThan(1));
            Assert.That(L.SpeedFactor(100), Is.EqualTo(0.4).Within(1e-9));
        }

        [Test]
        public void ADialLetGoWhileSpinningCoastsOnAndStops()
        {
            var d = new RadioBenchDial(90);
            d.Grab();
            double perTick = 5.0 * Dt / RadioBenchDial.MhzPerTurn * 360;
            for (int i = 0; i < 15; i++) { d.Turn(perTick); d.Tick(Dt); }
            Assert.That(d.Speed, Is.EqualTo(5).Within(0.3));
            double v = d.Velocity, at = d.Mhz;
            d.Release();
            for (int i = 0; i < 120; i++) d.Tick(Dt);
            Assert.That(d.Speed, Is.EqualTo(0), "it has stopped");
            Assert.That(d.Mhz - at, Is.EqualTo(RadioBenchDial.CoastDistance(v)).Within(0.2), "a flick runs on by about this much");
            Assert.That(RadioBenchDial.CoastDistance(0.3), Is.LessThan(0.1), "a slow turn barely moves on");
        }

        [Test]
        public void TheDialStaysOnTheScale()
        {
            var d = new RadioBenchDial(107.9);
            d.Turn(3600);
            Assert.That(d.Mhz, Is.EqualTo(RadioBenchDial.FmMax));
            Assert.That(d.T, Is.EqualTo(1));
            d.Nudge(-200);
            Assert.That(d.Mhz, Is.EqualTo(RadioBenchDial.FmMin));
            Assert.That(d.Kilohertz, Is.EqualTo(RadioBenchDial.AmMin), "the needle's share reads the AM scale too");
            Assert.That(new RadioBenchDial(98).Degrees, Is.EqualTo(10.0 / RadioBenchDial.MhzPerTurn * 360).Within(1e-9));
        }

        [Test]
        public void FoldedAntennaNeverLocksAndSaysWhy()
        {
            var l = ReadyToTune();
            l.SetAntenna(0);
            l.Dial.Set(l.Target.Freq);
            Run(l, 2);
            Assert.That(l.Tuned, Is.False);
            Assert.That(l.Clarity, Is.LessThan(L.Lock));
            Assert.That(Said(l), Has.Some.Contains("안테나"));
        }

        [Test]
        public void OnAmTheFmStationIsNotThere()
        {
            var l = ReadyToTune();
            l.SetBand(L.BandAm);
            l.Dial.Set(l.Target.Freq);
            Run(l, 1.5);
            Assert.That(l.Clarity, Is.EqualTo(0));
            Assert.That(l.Tuned, Is.False);
        }

        [Test]
        public void AnotherClearStationIsNamedAsNotTheOne()
        {
            var st = new[] { new RadioStation { Freq = 95.1, Kind = "music" }, new RadioStation { Freq = 102.1, Kind = "official" } };
            var l = new L(BenchLogic.Recall, st);
            l.SetWheel(L.WheelOn); l.SetAntenna(1); l.TakeNotes();
            l.Dial.Set(95.1);
            Run(l, 1);
            Assert.That(l.Tuned, Is.False);
            Assert.That(Said(l), Has.Some.Contains("찾는 방송이 아니다"));
        }

        [Test]
        public void ListeningFinishesTheLearnBench()
        {
            var l = ReadyToTune();
            l.Dial.Set(l.Target.Freq);
            Run(l, L.LockHold + 0.1);
            Assert.That(l.Tuned, Is.True);
            Assert.That(l.Done, Is.False);
            l.TakeNotes();
            Run(l, L.ListenSeconds + 0.2);
            Assert.That(l.Heard && l.Done, Is.True);
            Assert.That(l.TakeNotes().Last().FactId, Is.EqualTo(FactsHandsOn.RadioListen));

            var k = ReadyToTune();
            Assert.That(k.Listen(), Is.False, "nothing to listen to before it is tuned");
            k.Dial.Set(k.Target.Freq);
            Run(k, L.LockHold + 0.1);
            Assert.That(k.Listen(), Is.True);
            Assert.That(k.Done, Is.True);
        }

        [Test]
        public void RecallIsDoneOnceTuned()
        {
            var l = new L(BenchLogic.Recall);
            l.SetWheel(L.WheelOn);
            l.SetAntenna(1);
            l.Dial.Set(l.Target.Freq);
            Run(l, L.LockHold + 0.1);
            Assert.That(l.Done, Is.True);
            Assert.That(l.Mistakes, Is.Empty);
        }

        [Test]
        public void RecallCarriesWhyOnTheTuningItHasNoListenStep()
        {
            Assert.That(new L(BenchLogic.Recall).Step(L.StepTune).FactId, Is.EqualTo(FactsHandsOn.RadioListen));
            Assert.That(new L(BenchLogic.Recall, null, L.BatteryOk, true).Step(L.StepTune).FactId, Is.EqualTo(FactsHandsOn.RadioShelter), "in a shelter: keep listening");
            Assert.That(new L(BenchLogic.Learn).Step(L.StepTune).FactId, Is.Null, "learn says it on the listen step");

            var l = new L(BenchLogic.Recall, null, L.BatteryOk, true);
            l.SetWheel(L.WheelOn);
            l.SetAntenna(1);
            l.TakeNotes();
            l.Dial.Set(l.Target.Freq);
            Run(l, L.LockHold + 0.1);
            Assert.That(l.Tuned, Is.True);
            var notes = l.TakeNotes() ?? new List<BenchNote>();
            Assert.That(notes.Any(n => n.FactId == FactsHandsOn.RadioShelter && n.Text.Contains("MHz")), Is.True, "the tuned line shows the shelter fact");
        }

        // ------------------------------------------------------------------ flat cells, the crank

        [Test]
        public void FlatCellsLightTheLampDimlyAndDie()
        {
            var l = Celled(L.BatteryLow);
            l.SetWheel(L.WheelOn);
            Assert.That(l.Powered, Is.False);
            Assert.That(l.PowerLamp, Is.EqualTo(L.FlatGlowLevel).Within(1e-9), "a dim light at first");
            Run(l, L.FlatGlowSeconds * 0.5);
            Assert.That(l.PowerLamp, Is.GreaterThan(0).And.LessThan(L.FlatGlowLevel), "fading");
            Run(l, L.FlatGlowSeconds);
            Assert.That(l.CellsSpent, Is.True);
            Assert.That(l.PowerLamp, Is.EqualTo(0));
            Assert.That(Said(l), Does.Contain(L.FlatLine));
            Assert.That(l.Step(L.StepPower).Hint, Is.EqualTo(L.CrankHint), "the now line turns to the crank");
            Assert.That(l.IsDone(L.StepPower), Is.False);
        }

        [Test]
        public void TheCrankChargesOnlyUnfoldedAndThenRunsTheRadio()
        {
            var l = Celled(L.BatteryDead);
            l.SetWheel(L.WheelOn);
            Run(l, L.FlatGlowSeconds + 0.2);
            l.TakeNotes();
            l.TurnCrank(720); Run(l, 0.1);
            Assert.That(l.Charge, Is.EqualTo(0), "folded it does not turn");
            Assert.That(Said(l), Has.Some.Contains("손잡이를 먼저"));
            Assert.That(l.UnfoldCrank(true), Is.True);
            for (int i = 0; i < 30 * 7 && !l.ChargeFull; i++) { l.TurnCrank(1.5 * 360 * Dt); l.Tick(Dt); }
            Assert.That(l.ChargeFull, Is.True);
            Assert.That(l.Powered, Is.True, "the wheel was on: it plays on the crank's charge");
            Assert.That(l.IsDone(L.StepPower), Is.True);
            Assert.That(l.Result()["cranked"].Value<bool>(), Is.True);
        }

        [Test]
        public void TheCrankIsOnlyAPartWhenTheCellsAreGood()
        {
            var l = Celled();
            Assert.That(l.CrankWanted, Is.False);
            Assert.That(l.UnfoldCrank(true), Is.False);
            l.TurnCrank(3600); Run(l, 0.5);
            Assert.That(l.Charge, Is.EqualTo(0));
        }

        [Test]
        public void ARadioWithNoCellsGoesStraightToTheCrank()
        {
            var l = new L(BenchLogic.Recall, null, L.BatteryNone);
            Assert.That(l.Battery, Is.EqualTo(L.BatteryNone));
            Assert.That(l.CellsIn, Is.False, "the story found no cells to put in");
            Assert.That(l.NoCells && l.CrankWanted && l.CrankNow, Is.True, "the crank is what it needs from the start");
            Assert.That(l.Step(L.StepPower).Hint, Is.EqualTo(L.NoCellsCrankHint));
            l.SetWheel(L.WheelOn);
            Run(l, 0.2);
            Assert.That(l.Powered, Is.False);
            Assert.That(l.PowerLamp, Is.EqualTo(0), "no cells: not even a dim light");
            Assert.That(Said(l), Does.Contain(L.NoCellsLine));
            Assert.That(l.UnfoldCrank(true), Is.True);
            for (int i = 0; i < 30 * 7 && !l.ChargeFull; i++) { l.TurnCrank(1.5 * 360 * Dt); l.Tick(Dt); }
            Assert.That(l.ChargeFull && l.Powered, Is.True, "it plays on the crank's charge");
            Assert.That(l.CrankNow, Is.False);
            Assert.That(l.IsDone(L.StepPower), Is.True);
            var r = l.Result();
            Assert.That((string)r["battery"], Is.EqualTo(L.BatteryNone));
            Assert.That((bool)r["cranked"], Is.True);
        }

        [Test]
        public void LearnAlwaysHasItsCellsOnTheTable()
        {
            var l = new L(BenchLogic.Learn, null, L.BatteryNone);
            Assert.That(l.Battery, Is.EqualTo(L.BatteryDead), "learn: 'none' means cells that are flat");
            Assert.That(l.NoCells, Is.False);
            Assert.That(l.Step(L.StepBatteries).Hint, Does.Contain("닳은"), "the now line says these cells are nearly flat");
            Assert.That(new L(BenchLogic.Learn).Step(L.StepBatteries).Hint, Does.Not.Contain("닳은"));
            Assert.That(L.NormalBattery(L.BatteryNone), Is.EqualTo(L.BatteryNone));
        }

        [Test]
        public void TheGalleryAlternatesFreshAndFlatCells()
        {
            Assert.That(AiOn.UI.HandsOn.RadioBench.FreeBattery(0), Is.EqualTo(L.BatteryOk), "the first run is with good cells");
            Assert.That(AiOn.UI.HandsOn.RadioBench.FreeBattery(1), Is.EqualTo(L.BatteryLow), "after a finished run: flat cells and the crank");
            Assert.That(AiOn.UI.HandsOn.RadioBench.FreeBattery(2), Is.EqualTo(L.BatteryOk));
            var free = L.From(BenchLogic.FreeMode, new JObject { ["battery"] = AiOn.UI.HandsOn.RadioBench.FreeBattery(1) });
            Assert.That(free.FlatCells, Is.True);
            foreach (var p in L.LookParts) free.See(p);
            Assert.That(free.CrankWanted, Is.True, "free practice meets the crank on a flat run");
        }

        [Test]
        public void EveryStepHasAnIconTheRailCanDraw()
        {
            foreach (var mode in new[] { BenchLogic.Learn, BenchLogic.Recall })
                foreach (var s in new L(mode).Steps)
                    Assert.That(AiOn.UI.HandsOn.HandsOnIcons.Keys, Does.Contain(s.Icon), s.Id);
            Assert.That(new L(BenchLogic.Learn).Step(L.StepPower).Hint, Is.EqualTo(L.PowerHint));
        }

        [Test]
        public void SteadyCrankingChargesBest()
        {
            Assert.That(L.Steadiness(0), Is.EqualTo(0));
            Assert.That(L.Steadiness(L.CrankSteadyMin / 2), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(L.Steadiness(1.5), Is.EqualTo(1));
            Assert.That(L.Steadiness(L.CrankSteadyMax * 2), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(L.Steadiness(1000), Is.EqualTo(0.3).Within(1e-9));
        }

        [Test]
        public void TheStorysChargeBecomesTheBenchsBattery()
        {
            Assert.That(L.BatteryFor(null, false), Is.EqualTo(L.BatteryOk));
            Assert.That(L.BatteryFor(80, false), Is.EqualTo(L.BatteryOk));
            Assert.That(L.BatteryFor(L.LowCharge, false), Is.EqualTo(L.BatteryLow));
            Assert.That(L.BatteryFor(0, false), Is.EqualTo(L.BatteryDead));
            Assert.That(L.BatteryFor(4, true), Is.EqualTo(L.BatteryOk), "fresh cells just put in are good");
            Assert.That(L.NormalBattery("??"), Is.EqualTo(L.BatteryOk));
        }

        // ------------------------------------------------------------------ result, options

        [Test]
        public void TheResultSaysWhereTheRadioWasLeft()
        {
            var l = ReadyToTune();
            l.Dial.Set(l.Target.Freq);
            Run(l, L.LockHold + L.ListenSeconds + 0.4);
            var r = l.Result();
            Assert.That((string)r["id"], Is.EqualTo("radio"));
            Assert.That((bool)r["done"], Is.True);
            Assert.That((bool)r["powered"], Is.True);
            Assert.That((bool)r["antenna"], Is.True);
            Assert.That((string)r["band"], Is.EqualTo(L.BandFm));
            Assert.That((double)r["freq"], Is.EqualTo(102.1).Within(1e-9));
            Assert.That((bool)r["tuned"], Is.True);
            Assert.That((string)r["battery"], Is.EqualTo(L.BatteryOk));
            Assert.That((int)r["overshoots"], Is.EqualTo(0));
            Assert.That((int)r["reversed"], Is.EqualTo(0));
            Assert.That(r["steps"].Count(), Is.EqualTo(7));
        }

        [Test]
        public void CarryAddsOnlyWhatTheBenchLeftTrue()
        {
            JObject Screen() => new() { ["mode"] = "guided", ["start"] = 89.5, ["battery"] = true, ["extraSeconds"] = 0, ["stations"] = new JArray() };
            var none = Screen();
            Assert.That(JToken.DeepEquals(L.Carry(none, null), Screen()), Is.True, "no bench: the screen opens exactly as before");
            Assert.That(JToken.DeepEquals(L.Carry(Screen(), new JObject { ["error"] = true, ["powered"] = true }), Screen()), Is.True);
            Assert.That(JToken.DeepEquals(L.Carry(Screen(), new JObject { ["powered"] = false, ["antenna"] = false, ["band"] = "FM", ["freq"] = 95.1 }), Screen()), Is.True, "left off: nothing changes");

            var on = L.Carry(Screen(), new JObject { ["powered"] = true, ["antenna"] = true, ["band"] = "FM", ["freq"] = 102.1 });
            Assert.That((bool)on["powered"], Is.True);
            Assert.That((bool)on["antenna"], Is.True);
            Assert.That((double)on["start"], Is.EqualTo(102.1));
            Assert.That(on.Properties().Select(p => p.Name).Take(5), Is.EqualTo(new[] { "mode", "start", "battery", "extraSeconds", "stations" }), "existing keys keep their place");

            var am = L.Carry(Screen(), new JObject { ["powered"] = true, ["band"] = "AM", ["freq"] = 102.1 });
            Assert.That((double)am["start"], Is.EqualTo(89.5), "an AM needle is no FM start");
            Assert.That(am["antenna"], Is.Null);
        }

        [Test]
        public void TheStorysOptionsReachTheBench()
        {
            var st = new JArray(new JObject { ["freq"] = 95.1, ["name"] = "음악 방송", ["kind"] = "music", ["lines"] = new JArray("x") },
                new JObject { ["freq"] = 102.1, ["name"] = "공식", ["kind"] = "official" });
            var o = L.Extra(BenchLogic.Recall, st, L.BatteryLow, true, 97.0);
            Assert.That((string)o["mode"], Is.EqualTo(BenchLogic.Recall));
            Assert.That(o["stations"], Is.Not.SameAs(st), "copied: the screen's list is not touched");
            o["mode"] = BenchLogic.Recall;
            var l = L.From((string)o["mode"], o);
            Assert.That(l.Stations.Count, Is.EqualTo(2));
            Assert.That(l.Target.Name, Is.EqualTo("공식"));
            Assert.That(l.Battery, Is.EqualTo(L.BatteryLow));
            Assert.That(l.Shelter, Is.True);
            Assert.That(l.Dial.Mhz, Is.EqualTo(97.0).Within(1e-9));
            Assert.That(L.From(BenchLogic.Learn, null).Target.Freq, Is.EqualTo(L.DefaultTarget));
        }

        // ------------------------------------------------------------------ the listening screen's additive options

        [Test]
        public void TheListeningScreenCanStartWhereTheBenchLeftIt()
        {
            var o = new JObject
            {
                ["mode"] = "guided", ["start"] = 102.1, ["battery"] = true, ["extraSeconds"] = 40, ["powered"] = true, ["antenna"] = true,
                ["stations"] = new JArray(new JObject { ["freq"] = 102.1, ["name"] = "공식", ["kind"] = "official", ["lines"] = new JArray("안내") }),
            };
            var t = new RadioTuner(RadioOptions.Parse(o));
            Assert.That(t.Begin(), Is.EqualTo(0), "no battery wait after the bench");
            Assert.That(t.Power && t.Antenna && t.CanPower, Is.True);
            Assert.That(t.Current, Is.Not.Null, "tuned where the bench left it");
            Assert.That((bool)t.Result()["powered"], Is.True);
        }

        [Test]
        public void WithoutTheBenchsOptionsTheListeningScreenStartsAsItAlwaysHas()
        {
            var o = new JObject { ["mode"] = "guided", ["start"] = 102.1, ["battery"] = true, ["extraSeconds"] = 0 };
            var opts = RadioOptions.Parse(o);
            Assert.That(opts.Powered || opts.AntennaUp, Is.False);
            var t = new RadioTuner(opts);
            t.Begin();
            Assert.That(t.Power, Is.False);
            Assert.That(t.Antenna, Is.False);
            Assert.That(RadioOptions.Parse(new JObject { ["powered"] = "yes", ["antenna"] = 1 }).Powered, Is.False, "only the boolean true counts");
        }
    }
}
