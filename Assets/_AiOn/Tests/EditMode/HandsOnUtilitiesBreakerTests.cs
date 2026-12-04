// 손으로 익히기, the distribution board bench's rules (Game/HandsOn/BreakerBenchLogic.cs): the cover, the search for the
// earth-leakage breaker among the six (a wrong pick is named, never a slip), the test button dropping the lever to the
// middle (ho_elec_test), pushing it back up, the flood beat where wet hands on the board are the slip (ho_elec_flood),
// the main going down, springing back short of the end, and the result.
using System.Linq;
using AiOn.Game;
using AiOn.Game.HandsOn;
using NUnit.Framework;
using L = AiOn.Game.HandsOn.BreakerBenchLogic;

namespace AiOn.Tests
{
    public class HandsOnUtilitiesBreakerTests
    {
        static L AtTest()
        {
            var l = new L();
            Assert.That(l.SwingCover(1), Is.True);
            Assert.That(l.Pick(L.PartRcd), Is.True);
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepTest));
            return l;
        }

        static L AtDry()
        {
            var l = AtTest();
            Assert.That(l.PressTest(), Is.True);
            Assert.That(l.MoveLever(L.PartRcd, -L.Tripped), Is.True);
            l.TakeNotes();
            Assert.That(l.Current.Id, Is.EqualTo(L.StepDry));
            return l;
        }

        [Test]
        public void Steps_run_from_the_cover_to_the_main()
        {
            var l = new L();
            Assert.That(l.Id, Is.EqualTo("breaker"));
            Assert.That(l.Steps.Select(s => s.Id), Is.EqualTo(new[] { L.StepCover, L.StepFind, L.StepTest, L.StepReset, L.StepDry, L.StepMain }));
            Assert.That(l.Steps.All(s => s.Title.Length <= BenchStep.MaxTitle), Is.True);
            Assert.That(l.Power, Is.True);
            Assert.That(l.HandsWet, Is.False);
        }

        [Test]
        public void The_cover_swings_and_counts_as_open_past_the_share()
        {
            var l = new L();
            Assert.That(l.SwingCover(0.3), Is.False);
            Assert.That(l.Cover, Is.EqualTo(0.3).Within(1e-9));
            Assert.That(l.SwingCover(-0.5), Is.False);
            Assert.That(l.Cover, Is.EqualTo(0));
            Assert.That(l.SwingCover(L.CoverOpenAt), Is.True);
            Assert.That(l.Cover, Is.EqualTo(1));
            Assert.That(l.CoverOpen, Is.True);
        }

        [Test]
        public void A_wrong_pick_is_named_plainly_and_the_right_one_carries_the_test_fact()
        {
            var l = new L();
            l.SwingCover(1);
            Assert.That(l.Pick(L.PartMain), Is.False);
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Does.Contain("주차단기"));
            Assert.That(n.Warn, Is.False);
            Assert.That(l.Pick(L.PartBranch3), Is.False);
            Assert.That(l.TakeNotes().Single().Text, Does.Contain("주방"));
            Assert.That(l.WrongPicks, Is.EqualTo(2));
            Assert.That(l.Mistakes, Is.Empty);
            Assert.That(l.Pick(L.PartTest), Is.True, "the test button is on the earth-leakage breaker");
            var f = l.TakeNotes().Single();
            Assert.That(f.FactId, Is.EqualTo(FactsHandsOn.ElecTest));
        }

        [Test]
        public void Pressing_the_test_button_during_the_search_finds_the_breaker_and_trips_it_at_once()
        {
            var l = new L();
            l.SwingCover(1);
            Assert.That(l.PressTest(), Is.True, "one press: never a button that does nothing");
            Assert.That(l.IsDone(L.StepFind), Is.True);
            Assert.That(l.IsDone(L.StepTest), Is.True);
            Assert.That(l.RcdAngle, Is.EqualTo(L.Tripped));
            Assert.That(l.TakeSaid(), Is.EqualTo(new[] { L.FoundLine, L.TripLine }));
            Assert.That(l.Current.Id, Is.EqualTo(L.StepReset));
        }

        [Test]
        public void The_flood_beat_title_is_the_situation_not_the_answer()
        {
            var l = new L();
            Assert.That(l.Step(L.StepDry).Title, Is.EqualTo(L.FloodTitle));
            Assert.That(l.Step(L.StepDry).Title, Does.Not.Contain("닦"), "the rail must not give the answer away");
        }

        [Test]
        public void Nothing_is_picked_with_the_cover_shut()
        {
            var l = new L();
            Assert.That(l.Pick(L.PartRcd), Is.False);
            Assert.That(l.PressTest(), Is.False);
            Assert.That(l.IsDone(L.StepFind), Is.False);
        }

        [Test]
        public void The_test_button_drops_the_lever_to_the_middle_and_cuts_the_power()
        {
            var l = AtTest();
            Assert.That(l.PressTest(), Is.True);
            Assert.That(l.RcdAngle, Is.EqualTo(L.Tripped));
            Assert.That(l.Power, Is.False);
            Assert.That(l.Tested, Is.True);
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Is.EqualTo(L.TripLine));
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.ElecTest));
            Assert.That(l.PressTest(), Is.False, "a tripped breaker does not trip again");
        }

        [Test]
        public void The_lever_goes_back_up_snaps_near_the_top_and_springs_back_short_of_it()
        {
            var l = AtTest();
            l.PressTest();
            l.TakeNotes();
            Assert.That(l.MoveLever(L.PartRcd, -10), Is.False);
            Assert.That(l.RcdAngle, Is.EqualTo(L.Tripped - 10).Within(1e-9));
            l.Release(L.PartRcd);
            Assert.That(l.RcdAngle, Is.EqualTo(L.Tripped), "let go short: back to the middle");
            Assert.That(l.MoveLever(L.PartRcd, -(L.Tripped - L.SnapWithin)), Is.True);
            Assert.That(l.RcdAngle, Is.EqualTo(L.On));
            Assert.That(l.Power, Is.True);
            Assert.That(l.TakeNotes().Single().Text, Is.EqualTo(L.ResetLine));
        }

        [Test]
        public void The_flood_beat_starts_with_wet_hands_and_touching_the_board_is_the_slip()
        {
            var l = AtDry();
            Assert.That(l.Flooding, Is.True);
            Assert.That(l.HandsWet, Is.True);
            Assert.That(l.TouchMain(), Is.False);
            Assert.That(l.MoveLever(L.PartMain, L.Off), Is.False, "the hand comes away: the lever does not move");
            Assert.That(l.MainAngle, Is.EqualTo(L.On));
            var n = l.TakeNotes().Single();
            Assert.That(n.Warn, Is.True);
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.ElecFlood));
            Assert.That(l.Mistakes, Is.EqualTo(new[] { L.SlipWet }));
            Assert.That(l.WetTouches, Is.EqualTo(1));
        }

        [Test]
        public void Dry_hands_then_the_main_goes_down_and_the_bench_is_done()
        {
            var l = AtDry();
            Assert.That(l.Dry(), Is.True);
            Assert.That(l.HandsWet, Is.False);
            Assert.That(l.TakeNotes().Single().FactId, Is.EqualTo(FactsHandsOn.ElecFlood));
            Assert.That(l.TouchMain(), Is.True);
            Assert.That(l.MoveLever(L.PartMain, 20), Is.False);
            l.Release(L.PartMain);
            Assert.That(l.MainAngle, Is.EqualTo(L.On), "let go short: it springs back up");
            Assert.That(l.MoveLever(L.PartMain, L.Off - L.SnapWithin), Is.True);
            Assert.That(l.MainAngle, Is.EqualTo(L.Off));
            Assert.That(l.Power, Is.False);
            Assert.That(l.Done, Is.True);
            var n = l.TakeNotes().Single();
            Assert.That(n.Text, Is.EqualTo(L.MainLine));
            Assert.That(n.FactId, Is.EqualTo(FactsHandsOn.ElecFlood));
            var r = l.Result();
            Assert.That((bool)r["done"], Is.True);
            Assert.That((bool)r["tested"], Is.True);
            Assert.That((bool)r["mainOff"], Is.True);
            Assert.That((int)r["wetTouches"], Is.EqualTo(0));
        }

        [Test]
        public void The_main_cannot_be_lowered_before_the_flood_beat()
        {
            var l = AtTest();
            Assert.That(l.TouchMain(), Is.False);
            Assert.That(l.MoveLever(L.PartMain, L.Off), Is.False);
            Assert.That(l.MainAngle, Is.EqualTo(L.On));
            Assert.That(l.Mistakes, Is.Empty, "dry hands: no slip, only nothing to do yet");
        }

        [Test]
        public void No_line_teaches_lowering_the_breaker_in_a_plain_blackout_or_names_a_colour()
        {
            var l = new L();
            var lines = new[] { L.FoundLine, L.TripLine, L.ResetLine, L.DryLine, L.WetLine, L.MainLine, L.FloodHint }.Concat(l.Steps.Select(s => s.Hint));
            foreach (var s in lines)
            {
                Assert.That(s, Does.Not.Contain("정전"), s);
                Assert.That(s, Does.Not.Contain("빨강"), s);
                Assert.That(s, Does.Not.Contain("초록"), s);
                Assert.That(s, Does.Not.Contain("!"), s);
            }
            Assert.That(l.FactIds, Is.SubsetOf(FactsHandsOn.Utilities));
        }
    }
}
