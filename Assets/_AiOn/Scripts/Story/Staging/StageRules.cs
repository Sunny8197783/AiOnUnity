// Staging, pure rules the Unity side follows at the edges of a hold (EditMode-tested in StagingRulesTests): what is put
// back when a hold ends and what the story did meanwhile, how long a staged line stays for a reader and for a listener,
// when a line may be skipped, and when the end of a hold cuts instead of easing back to the player's view.
using System;
using Newtonsoft.Json.Linq;

namespace AiOn.Story
{
    public static partial class StageMath
    {
        // ------------------------------------------------------------------ the end of a hold

        /// <summary>The held eye this far (metres) or further from the player's eye ends the hold on a cut, not an ease.</summary>
        public const double ExitCutMetres = 2.5;

        /// <summary>The end of a hold cuts back to the player's view (far away, or a wall between) instead of easing through the set.</summary>
        public static bool ExitCuts(double eyeToPlayerEye, bool blocked) => blocked || double.IsNaN(eyeToPlayerEye) || eyeToPlayerEye > ExitCutMetres;

        /// <summary>How far (metres, flat) a body or the player may be from where the stage left them and still count as untouched.</summary>
        public const double LeftTolerance = 0.5;

        /// <summary>
        /// The player (or a body) is still where the stage put them: within LeftTolerance on the floor and 1.5 m up or down
        /// (a teleport snaps to the ground). Anything further was the story's own move, and the story's move wins.
        /// </summary>
        public static bool StillWhereLeft(double dx, double dy, double dz) =>
            dx * dx + dz * dz <= LeftTolerance * LeftTolerance && Math.Abs(dy) <= 1.5;

        /// <summary>
        /// What a level state drawn for a hold goes back to (null = leave it as it is):
        /// the story's own record when it has one (it may have changed the key inside the hold), unless the level shows that
        /// already; else what was there before the hold, but only while the level still shows what the stage drew.
        /// </summary>
        public static JToken StateToPutBack(JToken before, JToken drawn, JToken now, JToken truth)
        {
            if (truth != null && truth.Type != JTokenType.Null) return Same(now, truth) ? null : truth;
            if (before == null || before.Type == JTokenType.Null) return null;
            if (drawn != null && !Same(now, drawn)) return null; // changed since the stage drew it: not the stage's to undo
            return Same(now, before) ? null : before;
        }

        static bool Same(JToken a, JToken b)
        {
            if (a == null || a.Type == JTokenType.Null) return b == null || b.Type == JTokenType.Null;
            return b != null && JToken.DeepEquals(a, b);
        }

        // ------------------------------------------------------------------ lines and beats

        /// <summary>A Stage.Beat never holds the player longer than this; a longer pause is a StoryCine.Play (which has skip).</summary>
        public const double BeatMax = 5;

        /// <summary>The line cannot be skipped in its first moments (the key that opened it may still be down).</summary>
        public const double LineSkipAfter = 0.22;

        /// <summary>
        /// Rough speaking time of a line read aloud (저시력): 0.8 s + 0.22 s a spoken character (Korean syllables read at
        /// about four a second, the speaker's name included), up to 12 s. An estimate: the TTS rate was not measured.
        /// </summary>
        public static double SpokenSeconds(string speaker, string text)
        {
            int n = Count(speaker) + Count(text);
            return Math.Min(12, 0.8 + 0.22 * n);
        }

        static int Count(string s)
        {
            int n = 0;
            if (s != null) foreach (var ch in s) if (char.IsLetterOrDigit(ch)) n++;
            return n;
        }

        /// <summary>How long a staged line holds: reading time (LineSeconds), or at least its speaking time when it is read aloud.</summary>
        public static double LineWaitSeconds(string speaker, string text, int? ms, bool readAloud)
        {
            double read = LineSeconds(text, ms);
            return readAloud ? Math.Max(read, SpokenSeconds(speaker, text)) : read;
        }

        /// <summary>
        /// A press (Space, Enter, a click) finishes the staged line now: a line is waiting, it has been up for LineSkipAfter,
        /// the controls are held (so the press does nothing else), and no talk, screen or cutscene has had the keys in the
        /// last LineSkipAfter seconds (the press that closed a talk must not also skip the line after it).
        /// </summary>
        public static bool LineSkips(bool waiting, double shownFor, bool controlsHeld, double sinceOtherKeys) =>
            waiting && controlsHeld && shownFor >= LineSkipAfter && sinceOtherKeys >= LineSkipAfter;
    }
}
