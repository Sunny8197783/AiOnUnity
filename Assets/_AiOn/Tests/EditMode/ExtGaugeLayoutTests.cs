using AiOn.UI;
using NUnit.Framework;
using L = AiOn.UI.ExtGaugeScreen.Layout;

namespace AiOn.Tests
{
    /// <summary>
    /// 1장 소화기 압력계 점검 (ExtGaugeScreen): every block sits inside its window with the readability margins, so no
    /// heading, choice or fact plate runs off the panel (the final readability pass widened the right column to 780 but
    /// left the window at 1400: the column ended at 1460, 60 px past the panel).
    /// </summary>
    public class ExtGaugeLayoutTests
    {
        [Test]
        public void RightColumn_StaysInsideTheWindow_WithMargins()
        {
            Assert.That(L.ColX + L.ColW, Is.LessThanOrEqualTo(L.WinW - Readability.PadMin));
            Assert.That(L.ColY + L.ColH, Is.LessThanOrEqualTo(L.WinH - Readability.PadMin));
            Assert.That(L.ColW, Is.GreaterThan(0));
            Assert.That(L.ColH, Is.GreaterThan(0));
        }

        [Test]
        public void RightColumn_KeepsItsReadableWidth()
        {
            // 780 px holds about 31 Hangul a line at 25 px (Readability.LineCharsMin = 30)
            Assert.That(L.ColW, Is.GreaterThanOrEqualTo(780f));
        }

        [Test]
        public void Dial_AndColumn_DoNotOverlap()
        {
            Assert.That(L.DialX, Is.GreaterThanOrEqualTo(Readability.PadMin));
            Assert.That(L.DialX + L.DialW, Is.LessThanOrEqualTo(L.ColX - Readability.PadMin));
            Assert.That(L.DialY + L.DialH, Is.LessThanOrEqualTo(L.WinH - Readability.PadMin));
        }

        [Test]
        public void Heading_StaysInsideTheWindow()
        {
            Assert.That(L.Margin + L.HeadW, Is.LessThanOrEqualTo(L.WinW - Readability.PadMin));
        }

        [Test]
        public void Window_FitsTheReferenceCanvas()
        {
            Assert.That(L.WinW, Is.LessThanOrEqualTo(1920f - 2 * Readability.PadMin));
            Assert.That(L.WinH, Is.LessThanOrEqualTo(1080f - 2 * Readability.PadMin));
        }
    }
}
