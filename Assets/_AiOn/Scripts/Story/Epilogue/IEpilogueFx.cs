// What the ending epilogue draws and plays beyond StoryCine's contract (competition upgrade): the 2.39:1 letterbox that
// eases in, the shallow depth of field that racks onto a face, warm practical lights, the score, the quiet title card,
// the soft dissolve between still frames and the "hold to skip" ring. The Unity host implements it (UnityEpilogueFx,
// reached through UnityCineFx); without it the epilogue still plays (camera, people, captions, sound cues) and the title
// card falls back to a caption, so FakeStoryHost runs it unchanged.
using System;
using System.Collections.Generic;

namespace AiOn.Story.Epilogue
{
    public interface IEpilogueFx
    {
        /// <summary>Bars to this aspect ratio (2.39 for scope), eased over seconds; 0 lifts them.</summary>
        void Letterbox(double aspect, double seconds);

        /// <summary>
        /// Depth of field on the point at() returns (original frame, read every frame), at this f-stop, racking there over
        /// seconds; at = null turns it off. The focal length follows the camera's field of view.
        /// </summary>
        void Focus(Func<double[]> at, double aperture, double seconds);

        /// <summary>A warm practical light (a lamp, a window) in slot 0..2, original frame; intensity 0 turns the slot off.</summary>
        void Practical(int slot, double x, double y, double z, double intensity, string color, double range);

        /// <summary>The score: Resources EpilogueMusic/&lt;name&gt;, faded in over fadeSeconds; name null fades it out.</summary>
        void Music(string name, double volume, double fadeSeconds);

        /// <summary>The title card over black: lines, then a dim footer; null lines fade it out over fadeSeconds.</summary>
        void Card(IReadOnlyList<string> lines, string footer, double fadeSeconds);

        /// <summary>Soft dissolve: the frame on screen now fades out over the next shot's first seconds.</summary>
        void Dissolve(double seconds);

        /// <summary>True while a skip key (Space, Esc, Enter, a pad's B / Start) is held down.</summary>
        bool SkipHeld { get; }

        /// <summary>The "hold to skip" ring: 0 hides it, up to 1 when the skip happens.</summary>
        void SkipProgress(double k);

        /// <summary>Everything off at once (focus, lights, card, ring; the bars and the score fade quickly): the fail-safe.</summary>
        void End();
    }
}
