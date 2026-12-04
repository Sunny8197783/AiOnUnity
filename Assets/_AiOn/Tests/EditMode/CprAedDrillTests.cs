// The AED by hand: the pure rules of the unit's controls (Game/HandsOn/AedDrill.cs): the pads' places on the chest, the
// ray onto the chest's curve, the order (power, the optional wipe, the pads, the connector only on a separate unit), the
// pads that slide back, the helper's fallback, and the words of the controls.
using System;
using System.Linq;
using System.Text.RegularExpressions;
using AiOn.Game;
using AiOn.Game.HandsOn;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class CprAedDrillTests
    {
        // ------------------------------------------------------------------ the places

        [Test]
        public void ThePadPlaces_AreBelowTheRightCollarbone_AndOnTheLeftFlank()
        {
            Assert.That(AedZones.Pad1.Across, Is.LessThan(0), "pad 1 on the patient's right (across is + toward his left)");
            Assert.That(AedZones.Pad1.Down, Is.GreaterThan(0).And.LessThan(15), "below the collarbone, high on the chest");
            Assert.That(AedZones.Pad2.Across, Is.GreaterThan(10), "pad 2 out on his left side");
            Assert.That(AedZones.Pad2.Down, Is.GreaterThan(AedZones.Pad1.Down), "lower than pad 1 (below the armpit)");
            // they never overlap: a drop is on one place or the other
            Assert.That(AedZones.Pad1.Distance(AedZones.Pad2.Across, AedZones.Pad2.Down), Is.GreaterThan(AedZones.Pad1.Radius + AedZones.Pad2.Radius));
            Assert.That(AedZones.ZoneAt(AedZones.Pad1.Across, AedZones.Pad1.Down), Is.EqualTo(1));
            Assert.That(AedZones.ZoneAt(AedZones.Pad2.Across, AedZones.Pad2.Down), Is.EqualTo(2));
            Assert.That(AedZones.ZoneAt(0, 15), Is.EqualTo(0), "the middle of the chest (where the hands press) is neither");
            Assert.That(AedZones.Of(1).Across, Is.EqualTo(AedZones.Pad1.Across));
            Assert.That(AedZones.Of(2).Across, Is.EqualTo(AedZones.Pad2.Across));
        }

        [Test]
        public void ThePlaces_MatchThePadsTheCprPictureHasAlwaysDrawn()
        {
            // CprStudio: pad A at notch + toFeet * 0.075 + right * 0.07, pad B at notch + toFeet * 0.17 - right * 0.16
            Assert.That(AedZones.Pad1.Contains(-7, 7.5), Is.True);
            Assert.That(AedZones.Pad2.Contains(16, 17), Is.True);
        }

        [Test]
        public void ARay_FindsThePlaceOnTheChestsCurve()
        {
            double r = AedZones.TorsoRadius / 100;
            // straight down onto the top of the breastbone
            Assert.That(AedZones.TorsoHit(0, 1, 0, 0, -1, 0, r, out var a, out var d), Is.True);
            Assert.That(a, Is.EqualTo(0).Within(1e-6)); Assert.That(d, Is.EqualTo(0).Within(1e-6));
            // down onto a point 10 cm to his left and 12 cm toward the feet
            Assert.That(AedZones.TorsoHit(0.1, 1, 0.12, 0, -1, 0, r, out a, out d), Is.True);
            Assert.That(a, Is.EqualTo(10).Within(1e-6)); Assert.That(d, Is.EqualTo(12).Within(1e-6));
            // a slanted ray hits the point it was aimed at
            AedZones.OnTorso(16, 17, r, out var x, out var y, out var z);
            double ox = x + 0.5, oy = y + 0.6, oz = z - 0.2;
            Assert.That(AedZones.TorsoHit(ox, oy, oz, x - ox, y - oy, z - oz, r, out a, out d), Is.True);
            Assert.That(a, Is.EqualTo(16).Within(1e-4)); Assert.That(d, Is.EqualTo(17).Within(1e-4));
            // past the side, and a ray along the body, miss
            Assert.That(AedZones.TorsoHit(0.5, 1, 0, 0, -1, 0, r, out _, out _), Is.False);
            Assert.That(AedZones.TorsoHit(0, 1, 0, 0, 0, 1, r, out _, out _), Is.False);
        }

        [Test]
        public void OnTorso_LiesOnTheCurve_AndStopsAtTheFlank()
        {
            double r = 0.19;
            AedZones.OnTorso(0, 5, r, out var x, out var y, out var z);
            Assert.That(x, Is.EqualTo(0)); Assert.That(y, Is.EqualTo(0).Within(1e-9)); Assert.That(z, Is.EqualTo(0.05).Within(1e-9));
            AedZones.OnTorso(16, 0, r, out x, out y, out _);
            Assert.That(x * x + (y + r) * (y + r), Is.EqualTo(r * r).Within(1e-9), "on the circle");
            AedZones.OnTorso(80, 0, r, out x, out y, out _);
            Assert.That(x, Is.EqualTo(r).Within(1e-9)); Assert.That(y, Is.EqualTo(-r).Within(1e-9), "never past the widest line");
        }

        [Test]
        public void TheShock_IsOnlyOkWithNobodyTouching()
        {
            Assert.That(AedZones.ShockOk(false, false), Is.True);
            Assert.That(AedZones.ShockOk(true, false), Is.False);
            Assert.That(AedZones.ShockOk(false, true), Is.False);
        }

        // ------------------------------------------------------------------ the order

        [Test]
        public void ThePowerComesFirst_NothingElseCanBeDoneBefore()
        {
            var d = new AedDrill();
            Assert.That(d.Next, Is.EqualTo(AedDrill.Power));
            Assert.That(d.Controls(), Is.EqualTo(new[] { AedDrill.Power }));
            Assert.That(d.Place(1), Is.EqualTo(AedDrop.NotYet));
            Assert.That(d.Plug(), Is.False);
            Assert.That(d.PressPower(), Is.True);
            Assert.That(d.PressPower(), Is.False, "once");
            Assert.That(d.Next, Is.EqualTo(AedDrill.PadOne));
            Assert.That(d.Plugged, Is.True, "a unit with the connector in: no connect step");
            Assert.That(d.Controls(), Does.Not.Contain(AedDrill.Connect).And.Not.Contain(AedDrill.Wipe));
        }

        [Test]
        public void APad_StickOnlyOnItsOwnPlace_ElseItSlidesBack()
        {
            var d = new AedDrill();
            d.PressPower();
            Assert.That(d.Drop(1, 0, 30), Is.EqualTo(AedDrop.Off));
            Assert.That(d.PadRetries, Is.EqualTo(1));
            Assert.That(d.Drop(1, AedZones.Pad2.Across, AedZones.Pad2.Down), Is.EqualTo(AedDrop.Swapped), "the other pad's place");
            Assert.That(d.PadSwaps, Is.EqualTo(1));
            Assert.That(d.Pad1, Is.False);
            // either pad may go first
            Assert.That(d.Drop(2, AedZones.Pad2.Across + 3, AedZones.Pad2.Down - 2), Is.EqualTo(AedDrop.Placed));
            Assert.That(d.Next, Is.EqualTo(AedDrill.PadOne));
            Assert.That(d.Drop(2, AedZones.Pad2.Across, AedZones.Pad2.Down), Is.EqualTo(AedDrop.Already));
            Assert.That(d.Place(1), Is.EqualTo(AedDrop.Placed));
            Assert.That(d.PadsReady, Is.True);
            Assert.That(d.Next, Is.EqualTo(AedDrill.Done));
        }

        [Test]
        public void ASeparateUnit_NeedsItsConnector_BeforeItIsReady()
        {
            var d = new AedDrill(separate: true);
            d.PressPower();
            Assert.That(d.Plugged, Is.False);
            d.Place(1); d.Place(2);
            Assert.That(d.PadsReady, Is.False);
            Assert.That(d.Next, Is.EqualTo(AedDrill.Connect));
            Assert.That(d.Plug(), Is.True);
            Assert.That(d.Plug(), Is.False, "once");
            Assert.That(d.PadsReady, Is.True);
        }

        [Test]
        public void ADampChest_OffersTheWipe_ButDoesNotForceIt()
        {
            var d = new AedDrill(damp: true);
            d.PressPower();
            Assert.That(d.Next, Is.EqualTo(AedDrill.Wipe));
            Assert.That(d.Controls()[0], Is.EqualTo(AedDrill.Wipe));
            Assert.That(d.Controls(), Does.Contain(AedDrill.PadOne), "the pads can still be taken");
            Assert.That(d.DoWipe(0.4), Is.False);
            Assert.That(d.Wiped, Is.False);
            Assert.That(d.DoWipe(0.7), Is.True, "the stroke that dried it");
            Assert.That(d.Wiped, Is.True);
            Assert.That(d.DoWipe(1), Is.False, "nothing more to wipe");
            Assert.That(d.Place(1), Is.EqualTo(AedDrop.Placed));
            Assert.That(d.PlacedWet, Is.False);

            var wet = new AedDrill(damp: true);
            wet.PressPower();
            Assert.That(wet.Place(1), Is.EqualTo(AedDrop.Placed), "a pad on a damp chest still sticks");
            Assert.That(wet.PlacedWet, Is.True, "and that is noted");
            Assert.That(wet.Next, Is.EqualTo(AedDrill.PadTwo), "once a pad is on, the wipe is no longer next");
        }

        [Test]
        public void TheHelper_FinishesWhatIsLeft()
        {
            var d = new AedDrill(damp: true, separate: true);
            d.HelperPowerOn();
            Assert.That(d.Powered && d.HelperPower, Is.True);
            d.Place(1);
            d.HelperFinish();
            Assert.That(d.PadsReady, Is.True);
            Assert.That(d.HelperPads, Is.True);
            var done = new AedDrill();
            done.PressPower(); done.Place(1); done.Place(2);
            done.HelperFinish();
            Assert.That(done.HelperPads, Is.False, "nothing was left to do");
        }

        // ------------------------------------------------------------------ the words

        [Test]
        public void TheControlsWords_ArePlain_AndCarryNoRuleOrNumber()
        {
            foreach (var s in AedText.All())
            {
                Assert.That(s, Is.Not.Empty);
                Assert.That(s, Does.Not.Contain("2분").And.Not.Contain("분마다"), s);
                Assert.That(Regex.IsMatch(s, @"\d\s*(초|m|미터|cm)"), Is.False, s + ": no seconds or distances");
                Assert.That(s.Count(c => c == '!'), Is.LessThanOrEqualTo(1), s);
                Assert.That(s, Does.Not.Contain("빨간").And.Not.Contain("초록").And.Not.Contain("주황"), s + ": no button colours");
                // the only Latin letters are key names
                var latin = Regex.Replace(s, "(Tab|Enter|Space|RB|LB|Y|F)", "");
                Assert.That(Regex.IsMatch(latin, "[A-Za-z]"), Is.False, s);
            }
            foreach (var c in new[] { AedDrill.Power, AedDrill.Wipe, AedDrill.PadOne, AedDrill.PadTwo, AedDrill.Connect, AedText.Clear, AedText.Shock })
            {
                Assert.That(AedText.Label(c), Is.Not.Empty, c);
                Assert.That(AedText.Action(c), Is.Not.Empty, c);
            }
            Assert.That(AedText.PadPlace(1), Does.Contain("오른쪽"));
            Assert.That(AedText.PadPlace(2), Does.Contain("왼쪽").And.Contain("젖꼭지 아래"), "ho_aed_pads' landmark, not 'below the armpit'");
            Assert.That(AedText.PadPlace(2), Does.Not.Contain("겨드랑이 아래"));
        }

        [Test]
        public void TheSpokenFocus_NamesTheControl_InKoreanKeyNames()
        {
            var s = AedText.Spoken(AedDrill.Power, false);
            Assert.That(s, Does.StartWith(AedText.Label(AedDrill.Power)).And.Contain(AedText.Action(AedDrill.Power)).And.Contain("엔터 키"));
            Assert.That(s, Does.Not.Contain("Enter"), "read aloud to a Korean listener");
            Assert.That(AedText.Spoken(AedDrill.PadOne, true), Does.Contain("스페이스 키"));
            Assert.That(AedText.Spoken(AedText.Clear, false), Does.Contain("F 키"));
            Assert.That(AedText.Spoken("nothing", false), Is.Empty);
        }
    }
}
