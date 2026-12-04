// 손으로 익히기, the gas bench's rules (Game/HandsOn/GasBenchLogic.cs): the order of the three handles (the range cock,
// the 중간밸브, the main valve), a handle out of order that only budges and names the one first, the smell-of-gas beat
// where a switch is the recorded slip and the window is the move, the facts behind each line, the result, and the
// drag-to-turn reading the three utility benches share.
using System.Linq;
using AiOn.Game;
using AiOn.Game.HandsOn;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using L = AiOn.Game.HandsOn.GasBenchLogic;

namespace AiOn.Tests
{
    public class HandsOnUtilitiesGasTests
    {
        static L AtAir()
        {
            var l = new L();
            foreach (var h in L.Handles) Assert.That(l.Turn(h, 1.0), Is.EqualTo(GasTurn.Closed), h);
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepAir));
            return l;
        }

        [Test]
        public void Steps_are_the_three_handles_in_order_then_the_beat()
        {
            var l = new L();
            Assert.That(l.Id, Is.EqualTo("gas"));
            Assert.That(l.Steps.Select(s => s.Id), Is.EqualTo(new[] { L.StepKnob, L.StepMid, L.StepMain, L.StepAir }));
            Assert.That(l.Steps.All(s => s.Title.Length <= BenchStep.MaxTitle), Is.True);
            Assert.That(L.Handles, Is.EqualTo(new[] { L.PartKnob, L.PartMid, L.PartMain }));
            Assert.That(l.Current.Id, Is.EqualTo(L.StepKnob));
        }

        [Test]
        public void A_handle_turns_in_steps_and_snaps_shut_near_the_end()
        {
            var l = new L();
            Assert.That(l.Turn(L.PartKnob, 0.4), Is.EqualTo(GasTurn.Moving));
            Assert.That(l.Shut(L.PartKnob), Is.EqualTo(0.4).Within(1e-9));
            Assert.That(l.Flame, Is.LessThan(1).And.GreaterThan(0));
            Assert.That(l.Turn(L.PartKnob, -0.6), Is.EqualTo(GasTurn.Moving));
            Assert.That(l.Shut(L.PartKnob), Is.EqualTo(0));
            Assert.That(l.Turn(L.PartKnob, L.CloseAt), Is.EqualTo(GasTurn.Closed));
            Assert.That(l.IsShut(L.PartKnob), Is.True);
            Assert.That(l.Flame, Is.EqualTo(0));
            Assert.That(l.IsDone(L.StepKnob), Is.True);
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Is.EqualTo(L.KnobDone));
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.GasClose));
            Assert.That(n.Warn, Is.False);
            Assert.That(l.Turn(L.PartKnob, 0.5), Is.EqualTo(GasTurn.None), "shut stays shut");
        }

        [Test]
        public void A_handle_out_of_order_only_budges_names_the_first_and_goes_back_on_release()
        {
            var l = new L();
            Assert.That(l.Turn(L.PartMain, 0.7), Is.EqualTo(GasTurn.Blocked));
            Assert.That(l.Shut(L.PartMain), Is.EqualTo(L.Wiggle).Within(1e-9));
            Assert.That(l.IsDone(L.StepMain), Is.False);
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Does.Contain("연소기 콕"));
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.GasMain));
            Assert.That(n.Warn, Is.False, "not a slip: the sources give the order, not a named mistake");
            Assert.That(l.Mistakes, Is.Empty);
            Assert.That(l.OutOfOrder, Is.EqualTo(1));
            // the same line is not repeated at once
            l.Turn(L.PartMain, 0.3);
            Assert.That(l.TakeNotes(), Is.Null);
            l.Release(L.PartMain);
            Assert.That(l.Shut(L.PartMain), Is.EqualTo(0));
            l.Tick(L.SayEvery + 0.1);
            l.Turn(L.PartMid, 0.2);
            Assert.That(l.TakeNotes().Single().Text, Does.Contain("연소기 콕"));
            Assert.That(l.OutOfOrder, Is.EqualTo(2));
        }

        [Test]
        public void The_main_valve_is_shut_last_with_its_own_fact()
        {
            var l = new L();
            l.Turn(L.PartKnob, 1); l.Turn(L.PartMid, 1);
            l.TakeNotes();
            Assert.That(l.Turn(L.PartMain, 1), Is.EqualTo(GasTurn.Closed));
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Is.EqualTo(L.MainDone));
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.GasMain));
        }

        [Test]
        public void In_the_beat_a_switch_is_the_recorded_slip_with_the_no_electric_fact()
        {
            var l = AtAir();
            Assert.That(l.TouchSwitch(L.PartLight), Is.True);
            var n = l.TakeNotes().Single();
            Assert.That(n.Warn, Is.True);
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.GasNoElectric));
            Assert.That(n.Text, Is.EqualTo(L.LightLine));
            Assert.That(l.TouchSwitch(L.PartHood), Is.True);
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(L.HoodLine));
            Assert.That(l.Mistakes, Is.EqualTo(new[] { L.SlipElectric }), "one slip id, however many presses");
            Assert.That(l.Slips, Is.EqualTo(2));
            Assert.That(l.LastSwitch, Is.EqualTo(L.PartHood));
            Assert.That(l.Done, Is.False, "a switch never finishes the beat");
        }

        [Test]
        public void Switches_and_window_do_nothing_before_the_beat()
        {
            var l = new L();
            Assert.That(l.TouchSwitch(L.PartLight), Is.False);
            Assert.That(l.SlideWindow(1), Is.False);
            Assert.That(l.Window, Is.EqualTo(0));
            Assert.That(l.Mistakes, Is.Empty);
        }

        [Test]
        public void Opening_the_window_finishes_with_the_ventilation_fact_and_the_result()
        {
            var l = AtAir();
            Assert.That(l.SlideWindow(0.5), Is.False);
            Assert.That(l.Window, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(l.SlideWindow(L.OpenAt), Is.True);
            Assert.That(l.Done, Is.True);
            Assert.That(l.Window, Is.EqualTo(1));
            var notes = l.TakeNotes();
            Assert.That(notes.Count, Is.EqualTo(2));
            Assert.That(notes[0].Text, Is.EqualTo(L.WindowDone));
            Assert.That(notes[0].FactId, Is.EqualTo(FactsHandsOn.GasClose));
            // the right path also says why the switches were left alone, softly, with its fact
            Assert.That(notes[1].Text, Is.EqualTo(L.SwitchesLeftLine));
            Assert.That(notes[1].FactId, Is.EqualTo(FactsHandsOn.GasNoElectric));
            Assert.That(notes[1].Warn, Is.False);
            var r = l.Result();
            Assert.That((string)r["id"], Is.EqualTo("gas"));
            Assert.That((bool)r["done"], Is.True);
            Assert.That((bool)r["electric"], Is.False);
            Assert.That((bool)r["window"], Is.True);
            Assert.That((int)r["outOfOrder"], Is.EqualTo(0));
            Assert.That(((JArray)r["switches"]).Count, Is.EqualTo(0));
        }

        [Test]
        public void After_a_switch_the_window_finishes_without_the_left_alone_line()
        {
            var l = AtAir();
            l.TouchSwitch(L.PartHood);
            l.TakeNotes();
            Assert.That(l.SlideWindow(1), Is.True);
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Is.EqualTo(L.WindowDone));
            Assert.That((bool)l.Result()["electric"], Is.True);
        }

        [Test]
        public void The_first_hint_sets_the_scene_and_the_beat_title_is_the_situation()
        {
            var l = new L();
            Assert.That(l.Step(L.StepKnob).Hint, Does.StartWith("가스가 샌다고 해 보자."));
            Assert.That(l.Step(L.StepAir).Title, Is.EqualTo(L.SmellTitle));
            Assert.That(l.Step(L.StepAir).Title, Does.Not.Contain("환기").And.Not.Contain("창문"), "the rail must not give the answer away");
            Assert.That(l.Step(L.StepMid).Hint, Does.Not.Contain("빨간"), "the fuse cock on the same pipe is red too");
        }

        [Test]
        public void Every_step_of_the_three_utility_benches_has_a_rail_drawing()
        {
            var benches = new BenchLogic[] { new L(), new BreakerBenchLogic(), new FlashlightBenchLogic() };
            foreach (var b in benches)
                foreach (var step in b.Steps)
                    Assert.That(AiOn.UI.HandsOn.HandsOnIcons.Keys, Does.Contain(step.Icon), b.Id + "/" + step.Id);
        }

        [Test]
        public void Every_fact_the_bench_shows_is_a_hands_on_utility_fact()
        {
            var l = new L();
            Assert.That(l.FactIds, Is.SubsetOf(FactsHandsOn.Utilities));
            Assert.That(l.FactIds, Does.Contain(FactsHandsOn.GasNoElectric));
        }

        [Test]
        public void No_line_says_which_way_a_handle_turns()
        {
            var lines = new[] { L.KnobDone, L.MidDone, L.MainDone, L.WindowDone, L.LightLine, L.HoodLine, L.SmellHint, L.SwitchesLeftLine, L.KnobHint }
                .Concat(new L().Steps.Select(s => s.Hint)).ToArray();
            foreach (var s in lines)
            {
                Assert.That(s, Does.Not.Contain("직각"), s);
                Assert.That(s, Does.Not.Contain("평행"), s);
                Assert.That(s, Does.Not.Contain("시계"), s);
                Assert.That(s, Does.Not.Contain("!"), s);
            }
        }

        [Test]
        public void Drag_turn_reads_the_movement_along_the_ends_path()
        {
            // the end moves 100 units right per radian: 50 units right is half a radian, 50 up is nothing
            Assert.That(L.DragTurn(50, 0, 100, 0), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(L.DragTurn(0, 50, 100, 0), Is.EqualTo(0).Within(1e-9));
            Assert.That(L.DragTurn(-50, 0, 100, 0), Is.EqualTo(-0.5).Within(1e-9));
            // an end seen edge on never turns faster than MinTangent allows
            Assert.That(L.DragTurn(10, 0, 5, 0), Is.EqualTo(10 * 5 / (L.MinTangent * L.MinTangent)).Within(1e-9));
            Assert.That(L.DragTurn(10, 10, 0, 0), Is.EqualTo(0));
        }

        [Test]
        public void Skipping_stops_the_handles()
        {
            var l = new L();
            l.Skip();
            Assert.That(l.Turn(L.PartKnob, 1), Is.EqualTo(GasTurn.None));
            Assert.That((bool)l.Result()["skipped"], Is.True);
        }
    }
}
