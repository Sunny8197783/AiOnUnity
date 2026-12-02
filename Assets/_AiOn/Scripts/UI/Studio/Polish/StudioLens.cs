// A studio's lens (competition polish, minigames-a): a shallow bokeh focus on the set's own local post volume, that can
// be refocused as the camera moves between framings (MiniStudio.Focus adds the override once and cannot move it; adding
// a second DepthOfField to a profile throws). Only the studio's camera is inside that volume, so the game view never
// gets this blur.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AiOn.UI.Studio.Polish
{
    public static class StudioLens
    {
        static VolumeProfile Profile(MiniStudio s)
        {
            if (s == null) return null;
            var v = s.GetComponentInChildren<Volume>(true);
            return v ? v.sharedProfile : null;
        }

        /// <summary>Sharp at <paramref name="focus"/> m with this aperture (f-stop) and focal length (mm); refocuses if it is already set.</summary>
        public static void Focus(MiniStudio s, float focus, float aperture, float focalLength)
        {
            var p = Profile(s);
            if (!p) return;
            if (!p.TryGet<DepthOfField>(out var dof)) dof = p.Add<DepthOfField>(true);
            dof.active = true;
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(Mathf.Max(0.05f, focus));
            dof.aperture.Override(Mathf.Clamp(aperture, 1f, 32f));
            dof.focalLength.Override(Mathf.Clamp(focalLength, 1f, 300f));
        }

        /// <summary>Moves the focus to <paramref name="focus"/> m (nothing when no focus was set).</summary>
        public static void FocusOn(MiniStudio s, float focus)
        {
            var p = Profile(s);
            if (p && p.TryGet<DepthOfField>(out var dof)) dof.focusDistance.Override(Mathf.Max(0.05f, focus));
        }
    }
}
