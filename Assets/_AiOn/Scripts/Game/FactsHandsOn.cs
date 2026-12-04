// The ids of the hands-on facts (competition wave 6): the checked sentences behind the objects the player now operates by
// hand (fire extinguisher, portable radio, AED, gas valves, breaker panel, blackout light). The sentences, their sources
// and the day they were checked live in Data/Source/facts-ext.json; nothing here is text. A bench shows a sentence with
//   facts.Cite(FactsHandsOn.ExtPinLever)            -> text + "publisher · title" + url
//   EasyKorean.FactText(facts, FactsHandsOn.ExtSeal) -> the plain wording when 쉬운 한국어 is on, else the checked text
// What official sources do NOT say (pull the pin "gently", a distance in metres, seconds of discharge, a valve handle
// direction, a radio operating order, button colours) is listed in Docs/HANDSON_FACTS.md and must not be shown as a rule.
using System.Collections.Generic;

namespace AiOn.Game
{
    /// <summary>Ids of the facts the hands-on benches show (facts-ext.json, all starting with <see cref="Prefix"/>).</summary>
    public static class FactsHandsOn
    {
        public const string Prefix = "ho_";

        // ---- fire extinguisher ----
        /// <summary>The documented mistake: with the lever squeezed the pin does not come out easily (대구소방안전본부).</summary>
        public const string ExtPinLever = "ho_ext_pin_lever";
        public const string ExtPinFree = "ho_ext_pin_free";
        public const string ExtPinBody = "ho_ext_pin_body";
        public const string ExtSeal = "ho_ext_seal";
        /// <summary>The product standard (20 N to 70 N, one motion): why the pin is stiff. Not a user instruction, and long:
        /// show it as an optional "why is the pin stiff" detail or in a summary, not as the line under a mistake.</summary>
        public const string ExtPinForce = "ho_ext_pin_force";
        public const string ExtStand = "ho_ext_stand";
        public const string ExtSweep = "ho_ext_sweep";
        /// <summary>Letting go of the lever stops the discharge. The sentence names its publisher: aim height differs by source.</summary>
        public const string ExtRelease = "ho_ext_release";
        public const string ExtGauge = "ho_ext_gauge";
        public const string ExtLife = "ho_ext_life";
        public const string ExtSmall = "ho_ext_small";

        // ---- portable radio ----
        public const string RadioListen = "ho_radio_listen";
        public const string RadioBatteries = "ho_radio_batteries";
        public const string RadioShelter = "ho_radio_shelter";
        public const string RadioBlackout = "ho_radio_blackout";
        public const string RadioSignals = "ho_radio_signals";
        public const string RadioFm = "ho_radio_fm";
        public const string RadioAm = "ho_radio_am";
        public const string RadioReach = "ho_radio_reach";
        public const string RadioKbs = "ho_radio_kbs";
        public const string RadioTunnel = "ho_radio_tunnel";

        // ---- AED ----
        public const string AedPower = "ho_aed_power";
        public const string AedPads = "ho_aed_pads";
        public const string AedWipe = "ho_aed_wipe";
        /// <summary>Conditional: only when the pads come unplugged from the unit.</summary>
        public const string AedConnect = "ho_aed_connect";
        /// <summary>On "분석 중" all of 심폐소생술 stops (the page's word: compressions and breaths), hands off.</summary>
        public const string AedAnalyze = "ho_aed_analyze";
        public const string AedShock = "ho_aed_shock";
        public const string AedResume = "ho_aed_resume";
        /// <summary>The unit re-analyses every 2 minutes (대한심폐소생협회): the one sourced "2분", and it is not "switch every 2 minutes".</summary>
        public const string AedRepeat = "ho_aed_repeat";

        // ---- gas, breaker panel, blackout light ----
        public const string GasClose = "ho_gas_close";
        public const string GasNoElectric = "ho_gas_no_electric";
        public const string GasMain = "ho_gas_main";
        public const string ElecTest = "ho_elec_test";
        public const string ElecFlood = "ho_elec_flood";
        /// <summary>Names its page (국민안전24 호우 행동요령): another official page lists candles as supplies (candle_prep).</summary>
        public const string LightBlackout = "ho_light_blackout";

        /// <summary>The extinguisher bench's facts, in the order of use (stand, seal and pin, aim and sweep, release, upkeep).</summary>
        public static readonly IReadOnlyList<string> Extinguisher = new[]
        {
            ExtSmall, ExtStand, ExtPinBody, ExtPinFree, ExtPinLever, ExtSeal, ExtPinForce, ExtSweep, ExtRelease, ExtGauge, ExtLife,
        };

        /// <summary>The radio bench's facts (why listen, what to pack, what it plays, the dials, reception).</summary>
        public static readonly IReadOnlyList<string> Radio = new[]
        {
            RadioListen, RadioShelter, RadioBatteries, RadioBlackout, RadioSignals, RadioKbs, RadioFm, RadioAm, RadioReach, RadioTunnel,
        };

        /// <summary>The AED bench's facts, in the order of use.</summary>
        public static readonly IReadOnlyList<string> Aed = new[]
        {
            AedPower, AedWipe, AedPads, AedConnect, AedAnalyze, AedShock, AedResume, AedRepeat,
        };

        /// <summary>Gas valves, the breaker panel and the blackout light.</summary>
        public static readonly IReadOnlyList<string> Utilities = new[]
        {
            GasClose, GasNoElectric, GasMain, ElecTest, ElecFlood, LightBlackout,
        };

        /// <summary>Every hands-on fact id: <see cref="Extinguisher"/>, <see cref="Radio"/>, <see cref="Aed"/>, <see cref="Utilities"/>.</summary>
        public static readonly IReadOnlyList<string> All = Join(Extinguisher, Radio, Aed, Utilities);

        /// <summary>True for an id of this set (by its prefix; null is false).</summary>
        public static bool IsHandsOn(string id) => id != null && id.StartsWith(Prefix, System.StringComparison.Ordinal);

        static IReadOnlyList<string> Join(params IReadOnlyList<string>[] groups)
        {
            var all = new List<string>();
            foreach (var g in groups) all.AddRange(g);
            return all;
        }
    }
}
