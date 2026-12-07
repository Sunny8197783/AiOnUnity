using AiOn.UI;
using NUnit.Framework;

namespace AiOn.Tests
{
    /// <summary>Bug-sweep fixes: the bag screen's object particle and its window fit.</summary>
    public class SweepFix1Tests
    {
        [TestCase("생수 2L", "생수 2L를")]          // 리터
        [TestCase("생수 500mL", "생수 500mL를")]    // 밀리리터
        [TestCase("접이식 물통 10L", "접이식 물통 10L를")]
        [TestCase("라디오", "라디오를")]
        [TestCase("손전등", "손전등을")]
        [TestCase("구급함 (작은 것)", "구급함을")]
        [TestCase("건전지 1", "건전지 1을")]       // 일
        [TestCase("건전지 2", "건전지 2를")]       // 이
        [TestCase("건전지 3", "건전지 3을")]       // 삼
        [TestCase("건전지 4", "건전지 4를")]       // 사
        [TestCase("건전지 5", "건전지 5를")]       // 오
        [TestCase("건전지 9", "건전지 9를")]       // 구
        [TestCase("건전지 10", "건전지 10을")]     // 영 (십: also 을)
        [TestCase("AM", "AM을")]                   // 엠
        public void BagObjParticleFollowsTheReading(string name, string expected)
        {
            Assert.AreEqual(expected, BagScreen.Obj(name));
        }

        [Test]
        public void BagWindowFitsTheCanvas()
        {
            Assert.AreEqual(1f, BagScreen.WinFitScale(1920, 1080), 1e-4);
            Assert.AreEqual(1f, BagScreen.WinFitScale(2000, 1100), 1e-4);  // room to spare: never scaled up
            Assert.Less(BagScreen.WinFitScale(1663, 1247), 1f);           // 4:3: narrower than the window
            Assert.AreEqual(1663f / 1840f, BagScreen.WinFitScale(1663, 1247), 1e-4);
            Assert.AreEqual(935f / 1000f, BagScreen.WinFitScale(2217, 935), 1e-4); // 21:9: shorter than the window
            Assert.AreEqual(1f, BagScreen.WinFitScale(0, 0));
        }
    }
}
