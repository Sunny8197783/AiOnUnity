// The vitals of whoever the player is in another point of view (StoryDirector.SetPlayer): 서연 in her relay, 304호 어르신
// on her stairs. Final playtest: "서연 화면으로 되니까 체력바, 기력바 없음" - the plate was hidden because 정민's numbers
// are not hers. Now she has her own: the HUD plate is labelled with her name and fed these values, and the controller's
// stamina gets her own ceiling and drain for the POV (정민's is saved and put back when he is the player again).
// Pure table: no Unity state, no statics to reset.
namespace AiOn.Game
{
    public static class PovVitals
    {
        /// <summary>True for a preset that is not 정민 (someone else's point of view).</summary>
        public static bool IsOther(string preset) => !string.IsNullOrEmpty(preset) && preset != "jeongmin";

        /// <summary>The name on her meters ("서연 체력"), or null for 정민 / an unknown preset.</summary>
        public static string Name(string preset) => preset switch
        {
            "seoyeon" => "서연",
            "elder" => "어르신",
            _ => null,
        };

        /// <summary>The label the plate uses: her name, or the preset itself for a POV the table does not know.</summary>
        public static string Label(string preset) => Name(preset) ?? preset;

        /// <summary>Her health (0..100) at the start of the POV: 서연 is well; 어르신 is frail and shaken by the siren.</summary>
        public static double StartHealth(string preset) => preset switch
        {
            "seoyeon" => 100,
            "elder" => 80,
            _ => 100,
        };

        /// <summary>The top of her stamina bar (0..1): 어르신 tires much sooner than 정민 or 서연.</summary>
        public static double StaminaCap(string preset) => preset switch
        {
            "elder" => 0.6,
            _ => 1.0,
        };

        /// <summary>Stamina drain multiplier: no 정민's bag on 서연's back (1); 어르신 tires faster (1.6).</summary>
        public static double StaminaUse(string preset) => preset switch
        {
            "elder" => 1.6,
            _ => 1.0,
        };
    }
}
