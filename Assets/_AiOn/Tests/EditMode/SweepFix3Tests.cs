// The hands-on screen shows the notes of one frame together: a step that ends with two lines (the gas window and the
// switches line, the AED's second pad and the connector prompt) keeps both on screen instead of the last replacing the first.
using System.Collections.Generic;
using AiOn.Game.HandsOn;
using AiOn.UI.HandsOn;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class SweepFix3Tests
    {
        [Test]
        public void MergeOfNothingIsNull()
        {
            Assert.That(HandsOnScreen.Merge(null), Is.Null);
            Assert.That(HandsOnScreen.Merge(new List<BenchNote>()), Is.Null);
        }

        [Test]
        public void MergeOfOneNoteIsThatNote()
        {
            var n = new BenchNote { Text = "a", FactId = "f", Warn = true };
            Assert.That(HandsOnScreen.Merge(new List<BenchNote> { n }), Is.SameAs(n));
        }

        [Test]
        public void MergeJoinsLinesKeepsFirstFactAndAnyWarn()
        {
            var m = HandsOnScreen.Merge(new List<BenchNote>
            {
                new() { Text = "창문을 열었다.", FactId = "close" },
                new() { Text = "스위치는 그대로 뒀다.", FactId = "electric" },
                new() { Text = "주의.", Warn = true },
            });
            Assert.That(m.Text, Is.EqualTo("창문을 열었다. 스위치는 그대로 뒀다. 주의."));
            Assert.That(m.FactId, Is.EqualTo("close"));
            Assert.That(m.Warn, Is.True);
        }

        [Test]
        public void MergeSkipsEmptyAndRepeatedLinesAndTakesFactFromALaterNote()
        {
            var m = HandsOnScreen.Merge(new List<BenchNote>
            {
                new() { Text = "같은 말." },
                null,
                new() { Text = "", FactId = "fact" },
                new() { Text = "같은 말." },
            });
            Assert.That(m.Text, Is.EqualTo("같은 말."));
            Assert.That(m.FactId, Is.EqualTo("fact"));
            Assert.That(m.Warn, Is.False);
        }
    }
}
