// PovVitals: whoever the player is in another point of view has her own meters (final playtest: as 서연 the 체력 / 기력
// bars were gone). The table the HUD plate and the controller's stamina read.
using AiOn.Game;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class PovVitalsTests
    {
        [Test]
        public void OnlyOtherPeopleAreAnotherPov()
        {
            Assert.That(PovVitals.IsOther("seoyeon"), Is.True);
            Assert.That(PovVitals.IsOther("elder"), Is.True);
            Assert.That(PovVitals.IsOther("jeongmin"), Is.False);
            Assert.That(PovVitals.IsOther(null), Is.False);
            Assert.That(PovVitals.IsOther(""), Is.False);
        }

        [Test]
        public void HerMetersCarryHerName_NotJeongmins()
        {
            Assert.That(PovVitals.Name("seoyeon"), Is.EqualTo("서연"));
            Assert.That(PovVitals.Name("elder"), Is.EqualTo("어르신"));
            Assert.That(PovVitals.Name("jeongmin"), Is.Null);
            Assert.That(PovVitals.Label("guide"), Is.EqualTo("guide"), "an unknown POV still gets a label, never 정민's plain 체력");
        }

        [Test]
        public void SeoyeonStartsFullAndRunsWithoutJeongminsBag()
        {
            Assert.That(PovVitals.StartHealth("seoyeon"), Is.EqualTo(100));
            Assert.That(PovVitals.StaminaCap("seoyeon"), Is.EqualTo(1.0));
            Assert.That(PovVitals.StaminaUse("seoyeon"), Is.EqualTo(1.0));
        }

        [Test]
        public void TheElderIsFrailer_LowerCeilingAndFasterDrain()
        {
            Assert.That(PovVitals.StartHealth("elder"), Is.LessThan(PovVitals.StartHealth("seoyeon")));
            Assert.That(PovVitals.StaminaCap("elder"), Is.LessThan(PovVitals.StaminaCap("seoyeon")));
            Assert.That(PovVitals.StaminaCap("elder"), Is.GreaterThan(0.35), "above the winded-recovery line, so she can catch her breath");
            Assert.That(PovVitals.StaminaUse("elder"), Is.GreaterThan(1.0));
            foreach (var p in new[] { "seoyeon", "elder", "jeongmin" })
            {
                Assert.That(PovVitals.StartHealth(p), Is.InRange(1, 100), p);
                Assert.That(PovVitals.StaminaCap(p), Is.InRange(0.01, 1.0), p);
                Assert.That(PovVitals.StaminaUse(p), Is.InRange(0.5, 3.0), p + ": inside the host's clamp");
            }
        }
    }
}
