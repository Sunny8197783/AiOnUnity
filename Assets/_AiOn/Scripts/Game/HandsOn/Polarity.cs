// 손으로 익히기 (hands-on benches): putting a cell in the right way round, for the benches that take AA cells. One rule
// and one set of words: a cell fits when its + end points the way the + mark printed on the device points. The words
// use the radio bench's verbs ("+ 표시에 맞춰 넣는다", "+, - 표시에 맞춰 뒤집는다", RadioBenchLogic), so the two benches
// say the same thing; the radio's step hint is "덮개를 열고 " + Hint word for word. The radio bench keeps its own
// constants for now (owned by the radio stream); these are here for it to take. The device's own print is the reference;
// this is device handling, not an official safety rule, so no fact id goes with these lines.
//
// Pure (no UnityEngine); tested in HandsOnUtilitiesFlashlightTests.
namespace AiOn.Game.HandsOn
{
    public static class Polarity
    {
        /// <summary>The "지금" line while the cells are to go in.</summary>
        public const string Hint = "건전지 두 개를 + 표시에 맞춰 넣는다.";
        /// <summary>The line when a cell went in the right way round.</summary>
        public const string Right = "+ 표시에 맞게 들어갔다.";
        /// <summary>The line when a cell was offered the wrong way round (it comes back out into the hand).</summary>
        public const string Wrong = "들어가지 않는다. +, - 표시에 맞춰 뒤집는다.";
        /// <summary>The line when the cell in the hand is turned end for end.</summary>
        public const string Turned = "건전지를 뒤집어 잡았다.";
        /// <summary>The key or button that turns the cell in the hand.</summary>
        public const string FlipLabel = "건전지 뒤집기";

        /// <summary>A cell fits when its + end points the same way as the device's + mark.</summary>
        public static bool Fits(bool plusTowardMark) => plusTowardMark;

        /// <summary>The line for an offered cell: Right or Wrong.</summary>
        public static string Line(bool plusTowardMark) => Fits(plusTowardMark) ? Right : Wrong;

        /// <summary>The cell turned end for end.</summary>
        public static bool Flip(bool plusTowardMark) => !plusTowardMark;
    }
}
