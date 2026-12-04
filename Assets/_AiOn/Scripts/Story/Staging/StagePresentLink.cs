// The one place staging writes the readable UI's hint (AiOn.UI.StagePresentation: Active, Skin, Anchor, Side, Clear()).
// Stage.Present resolves the anchor to a point of the story frame; here it becomes a Unity world position (z flips) so
// the overlay can put the choice beside it with Camera.WorldToScreenPoint. Installed as Stage.PresentSink by UnityStageFx
// when play mode starts; in EditMode tests the sink is null and nothing is written.
using AiOn.Levels;
using AiOn.UI;
using UnityEngine;

namespace AiOn.Story
{
    public static class StagePresentLink
    {
        /// <summary>A staged presentation is set (the stage's own record, whatever the UI did with the hint).</summary>
        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = false; }

        /// <summary>
        /// on false clears. skin null is the plain slate (StagePresentation.Skin is null while Active); at is the anchor in
        /// the story frame (x east, y up, z south) or null.
        /// </summary>
        public static void Apply(bool on, string skin, double[] at, string side)
        {
            if (!on)
            {
                Active = false;
                StagePresentation.Clear();
                return;
            }
            Active = true;
            StagePresentation.Skin = skin;
            StagePresentation.Anchor = at != null && at.Length >= 3 ? ToUnity(at) : (Vector3?)null;
            StagePresentation.Side = side;
            StagePresentation.Active = true;
        }

        /// <summary>A story-frame point as a Unity world position.</summary>
        public static Vector3 ToUnity(double[] p) => LevelLayout.ToUnity((float)p[0], (float)p[1], (float)p[2]);
    }
}
