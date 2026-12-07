using AiOn.Game;
using AiOn.UI;
using NUnit.Framework;

namespace AiOn.Tests
{
    public class SweepFix7Tests
    {
        [Test]
        public void Entrance_badge_particle_follows_the_noun()
        {
            // 계단 ends in a final consonant: 으로, not 로
            Assert.AreEqual("A 계단으로 들어감", RoutemapLogic.EntranceBadge(new RouteOption { Entrance = "stairs" }));
            Assert.AreEqual("B 진출입로로 들어감", RoutemapLogic.EntranceBadge(new RouteOption { Entrance = "ramp" }));
            Assert.AreEqual("C 경사로로 들어감", RoutemapLogic.EntranceBadge(new RouteOption { Entrance = "access" }));
            Assert.AreEqual("동쪽 출입구로 들어감", RoutemapLogic.EntranceBadge(new RouteOption { Entrance = "east" }));
            Assert.IsNull(RoutemapLogic.EntranceBadge(new RouteOption()));
        }
    }
}
