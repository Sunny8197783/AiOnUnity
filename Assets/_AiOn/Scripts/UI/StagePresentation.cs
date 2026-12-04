using UnityEngine;

namespace AiOn.UI
{
    /// <summary>
    /// Staged mode for the story's text surfaces: while a choice scene plays as a staged shot (a phone in the hand, the
    /// intercom by the door, a desk at night), the overlay stops covering it. Talk draws as a slim subtitle plate with no
    /// dimming, Choose draws its choices as chips beside <see cref="Anchor"/> with a thin leader line and no shade, and
    /// Card draws as a lower-third plate without the full-screen shade (a decision card keeps its moment).
    /// The staging code sets these before it opens a talk or a card and calls <see cref="Clear"/> when the shot ends;
    /// StoryOverlay only reads them (through <see cref="Shown"/> and <see cref="ShownSkin"/>, which also carry the
    /// editor's preview). The story's host calls, texts and ids are the same in either mode.
    /// </summary>
    public static class StagePresentation
    {
        /// <summary>Staged mode is on.</summary>
        public static bool Active;
        /// <summary>The plate's look: null (the HUD's slate), "phone", "intercom", "desk", "night", "paper".</summary>
        public static string Skin;
        /// <summary>
        /// The world point the choices sit beside (projected with the current camera and kept inside the safe area);
        /// null, behind the camera or off screen: the choices sit in the lower third.
        /// </summary>
        public static Vector3? Anchor;
        /// <summary>The side of the anchor the choices take: "left", "right", or null for the side with more room.</summary>
        public static string Side;

        /// <summary>Back to the plain overlay.</summary>
        public static void Clear() { Active = false; Skin = null; Anchor = null; Side = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Clear(); _debug = 0; }

        // ---------- the editor's preview: kept apart from the fields above, so it can never change or end a real shot ----------

        static readonly string[] DebugSkins = { null, "phone", "intercom", "desk", "night", "paper" };
        static int _debug;

        /// <summary>What the overlay draws by: a staged shot of the story is on, or (editor only) the preview is.</summary>
        public static bool Shown => Active || _debug != 0;
        /// <summary>The skin the overlay draws with: the story's while its shot is on, else the preview's.</summary>
        public static string ShownSkin => Active ? Skin : _debug != 0 ? DebugSkins[_debug - 1] : null;

        /// <summary>
        /// The preview toggle (editor only; Ctrl+Shift+F9 in StoryOverlay): off, then each skin in turn. Returns what the
        /// preview is now ("off", "default", a skin name). It does not write Active, Skin, Anchor or Side: a staged shot
        /// of the story keeps its own look while it is on, and the preview shows again when that shot ends.
        /// </summary>
        public static string DebugCycle()
        {
            _debug = (_debug + 1) % (DebugSkins.Length + 1);
            return _debug == 0 ? "off" : DebugSkins[_debug - 1] ?? "default";
        }

        /// <summary>Ends a preview left on (the overlay is going away).</summary>
        public static void DebugOff() => _debug = 0;

        /// <summary>What DebugCycle returned, as the notice line says it.</summary>
        public static string DebugLabel(string state) => state switch
        {
            "off" => "끔", "default" => "기본", "phone" => "휴대폰", "intercom" => "인터폰", "desk" => "책상", "night" => "밤", "paper" => "종이",
            _ => state ?? "",
        };
    }
}
