// 손으로 익히기, the flashlight bench's rules (Game/HandsOn/FlashlightBenchLogic.cs) and the shared polarity rule
// (Game/HandsOn/Polarity.cs, worded with the radio bench's verbs): the cap unscrewed in turns, cells taken, turned and put in with the +
// end the way the body's mark points (a wrong one comes back, a plain line), the head-end slot first, the cap screwed
// home, the switch lighting the lamp with the blackout fact, and the result.
using System.Linq;
using AiOn.Game;
using AiOn.Game.HandsOn;
using NUnit.Framework;
using L = AiOn.Game.HandsOn.FlashlightBenchLogic;

namespace AiOn.Tests
{
    public class HandsOnUtilitiesFlashlightTests
    {
        static L AtCells()
        {
            var l = new L();
            Assert.That(l.TurnCap(L.TurnsToFree), Is.True);
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepCells));
            return l;
        }

        static L AtClose()
        {
            var l = AtCells();
            foreach (var c in L.Cells)
            {
                Assert.That(l.TakeCell(c), Is.True);
                if (!l.PlusToHead(c)) l.FlipCell();
                Assert.That(l.InsertCell(), Is.EqualTo(CellInsert.Seated));
            }
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepClose));
            return l;
        }

        [Test]
        public void Polarity_fits_only_with_plus_toward_the_mark_and_flips()
        {
            Assert.That(Polarity.Fits(true), Is.True);
            Assert.That(Polarity.Fits(false), Is.False);
            Assert.That(Polarity.Flip(false), Is.True);
            Assert.That(Polarity.Line(true), Is.EqualTo(Polarity.Right));
            Assert.That(Polarity.Line(false), Is.EqualTo(Polarity.Wrong));
            foreach (var s in new[] { Polarity.Hint, Polarity.Right, Polarity.Wrong, Polarity.Turned, Polarity.FlipLabel })
            {
                Assert.That(s, Does.Not.Contain("!"), s);
                Assert.That(s.Any(ch => ch >= 'A' && ch <= 'z' && char.IsLetter(ch)), Is.False, "no English: " + s);
            }
        }

        [Test]
        public void Steps_and_the_cells_as_they_lie_on_the_table()
        {
            var l = new L();
            Assert.That(l.Id, Is.EqualTo("flashlight"));
            Assert.That(l.Steps.Select(s => s.Id), Is.EqualTo(new[] { L.StepCap, L.StepCells, L.StepClose, L.StepSwitch }));
            Assert.That(l.Steps.All(s => s.Title.Length <= BenchStep.MaxTitle), Is.True);
            Assert.That(l.Step(L.StepCells).Hint, Is.EqualTo(Polarity.Hint), "the shared polarity hint");
            Assert.That(l.PlusToHead(L.PartCellA), Is.False, "the first cell lies the wrong way round");
            Assert.That(l.PlusToHead(L.PartCellB), Is.True);
            Assert.That(new L(firstReversed: false).PlusToHead(L.PartCellA), Is.True);
        }

        [Test]
        public void The_cap_unscrews_in_turns_and_a_turn_the_other_way_says_so()
        {
            var l = new L();
            Assert.That(l.TurnCap(-0.3), Is.False);
            Assert.That(l.CapTurns, Is.EqualTo(0));
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(L.LoosenWayLine));
            Assert.That(l.TurnCap(0.5), Is.False);
            Assert.That(l.CapTurns, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(l.CapOff, Is.False);
            Assert.That(l.TurnCap(L.TurnsToFree), Is.True);
            Assert.That(l.CapOff, Is.True);
            Assert.That(l.CapTurns, Is.EqualTo(L.TurnsToFree));
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(L.CapOffLine));
        }

        [Test]
        public void A_cell_the_wrong_way_round_comes_back_and_turned_it_goes_in_head_end_first()
        {
            var l = AtCells();
            Assert.That(l.InsertCell(), Is.EqualTo(CellInsert.None), "nothing in the hand");
            Assert.That(l.TakeCell(L.PartCellA), Is.True);
            Assert.That(l.Held, Is.EqualTo(L.PartCellA));
            Assert.That(l.InsertCell(), Is.EqualTo(CellInsert.Refused));
            Assert.That(l.Held, Is.EqualTo(L.PartCellA), "it is still in the hand");
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Is.EqualTo(Polarity.Wrong));
            Assert.That(n.Warn, Is.False, "not a slip: no source names it");
            Assert.That(l.Mistakes, Is.Empty);
            Assert.That(l.Reversed, Is.EqualTo(1));
            Assert.That(l.FlipCell(), Is.True);
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(Polarity.Turned));
            Assert.That(l.InsertCell(), Is.EqualTo(CellInsert.Seated));
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(Polarity.Right));
            Assert.That(l.PlaceOf(L.PartCellA), Is.EqualTo(CellPlace.Seated));
            Assert.That(l.SlotOf(L.PartCellA), Is.EqualTo(0), "the slot next to the head first");
            Assert.That(l.TakeCell(L.PartCellB), Is.True);
            Assert.That(l.InsertCell(), Is.EqualTo(CellInsert.Seated));
            Assert.That(l.SlotOf(L.PartCellB), Is.EqualTo(1));
            Assert.That(l.IsDone(L.StepCells), Is.True);
        }

        [Test]
        public void Taking_another_cell_puts_the_first_back_and_a_seated_cell_cannot_be_taken()
        {
            var l = AtCells();
            l.TakeCell(L.PartCellA);
            Assert.That(l.TakeCell(L.PartCellB), Is.True);
            Assert.That(l.PlaceOf(L.PartCellA), Is.EqualTo(CellPlace.Table));
            Assert.That(l.Held, Is.EqualTo(L.PartCellB));
            l.InsertCell();
            Assert.That(l.TakeCell(L.PartCellB), Is.False);
        }

        [Test]
        public void Cells_cannot_be_taken_with_the_cap_on()
        {
            var l = new L();
            Assert.That(l.TakeCell(L.PartCellB), Is.False);
            Assert.That(l.Held, Is.Null);
        }

        [Test]
        public void The_cap_screws_back_down_to_zero()
        {
            var l = AtClose();
            Assert.That(l.TurnCap(0.3), Is.False);
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(L.TightenWayLine));
            Assert.That(l.CapOff, Is.False, "it is back on the thread");
            Assert.That(l.TurnCap(-1.0), Is.False);
            Assert.That(l.CapTurns, Is.EqualTo(L.TurnsToFree - 1.0).Within(1e-9));
            Assert.That(l.TurnCap(-1.0), Is.True);
            Assert.That(l.CapTurns, Is.EqualTo(0));
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(L.CapOnLine));
        }

        [Test]
        public void The_switch_says_why_nothing_lights_before_the_end()
        {
            var l = new L();
            Assert.That(l.PressSwitch(), Is.False);
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(L.NoCellsLine));
            var one = AtCells();
            one.TakeCell(L.PartCellB);
            Assert.That(one.InsertCell(), Is.EqualTo(CellInsert.Seated));
            one.TakeNotes();
            Assert.That(one.PressSwitch(), Is.False);
            Assert.That(one.TakeNotes().Single().Text, Is.EqualTo(L.OneCellLine), "one cell in: one more is needed");
            var c = AtClose();
            Assert.That(c.PressSwitch(), Is.False);
            Assert.That(c.TakeNotes().Single().Text, Is.EqualTo(L.CapOpenLine));
            Assert.That(c.Lit, Is.False);
        }

        [Test]
        public void The_switch_lights_the_lamp_with_the_blackout_fact_then_toggles()
        {
            var l = AtClose();
            l.TurnCap(-L.TurnsToFree);
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepSwitch));
            Assert.That(l.PressSwitch(), Is.True);
            Assert.That(l.Lit, Is.True);
            Assert.That(l.Done, Is.True);
            var n = l.TakeNotes().Single();
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.LightBlackout));
            Assert.That(n.Warn, Is.False, "the reason a torch is in the kit, said softly");
            Assert.That(l.PressSwitch(), Is.True);
            Assert.That(l.Lit, Is.False);
            var r = l.Result();
            Assert.That((bool)r["done"], Is.True);
            Assert.That((int)r["cells"], Is.EqualTo(2));
            Assert.That((int)r["reversed"], Is.EqualTo(0));
            Assert.That(l.FactIds, Is.EqualTo(new[] { FactsHandsOn.LightBlackout }));
        }
    }
}
