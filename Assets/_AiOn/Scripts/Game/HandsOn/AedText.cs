// The AED by hand: the words of its controls (labels, hover hints, key lines). Pure, so the tests read them. Plain short
// Korean; no rule here (the rules are the ho_aed_* facts shown beside them), no button colours, no numbers.
using System.Collections.Generic;

namespace AiOn.Game.HandsOn
{
    public static class AedText
    {
        /// <summary>Control ids beyond AedDrill's: the clear call and the shock button.</summary>
        public const string Clear = "clear", Shock = "shock";

        /// <summary>The part's name (the callout on the unit, the focus ring's label).</summary>
        public static string Label(string control) => control switch
        {
            AedDrill.Power => "전원 버튼",
            AedDrill.Wipe => "가슴 닦기",
            AedDrill.PadOne => "패드 1",
            AedDrill.PadTwo => "패드 2",
            AedDrill.Connect => "패드 커넥터",
            Clear => "모두 물러나게 하기",
            Shock => "충격 버튼",
            _ => "",
        };

        /// <summary>What Enter (or the side button) does to the control now.</summary>
        public static string Action(string control) => control switch
        {
            AedDrill.Power => "전원 켜기",
            AedDrill.Wipe => "땀 닦기",
            AedDrill.PadOne => "패드 1 붙이기",
            AedDrill.PadTwo => "패드 2 붙이기",
            AedDrill.Connect => "커넥터 꽂기",
            Clear => "\"모두 물러나세요\" 외치기",
            Shock => "충격 버튼 누르기",
            _ => "",
        };

        /// <summary>The pointer's hint over the control. toggle: the no-drag profiles (a click does it).</summary>
        public static string Hover(string control, bool toggle) => control switch
        {
            AedDrill.Power => "눌러서 전원 켜기",
            AedDrill.Wipe => toggle ? "눌러서 닦기" : "가슴을 문질러 닦기",
            AedDrill.PadOne or AedDrill.PadTwo => toggle ? "눌러서 그림 자리에 붙이기" : "끌어서 그림 자리에 붙이기",
            AedDrill.Connect => toggle ? "눌러서 꽂기" : "끌어서 꽂기",
            Shock => "눌러서 충격",
            _ => null,
        };

        /// <summary>
        /// Where each pad goes, as the picture printed on it shows (the words under the ghost outline): the landmarks of
        /// ho_aed_pads in short ("왼쪽 젖꼭지 아래의 중간겨드랑선" becomes the side of the chest below the left nipple).
        /// </summary>
        public static string PadPlace(int pad) => pad == 2 ? "왼쪽 젖꼭지 아래 옆구리" : "오른쪽 빗장뼈 아래";

        /// <summary>
        /// What low vision hears for the control in focus: its name, what it does and the key, in Korean key names (the
        /// screen reads it after the step's line, as one utterance). toggle: Space works too.
        /// </summary>
        public static string Spoken(string control, bool toggle)
        {
            if (string.IsNullOrEmpty(Label(control))) return "";
            string keys = control == Clear ? (toggle ? "F 키, 엔터 키나 스페이스 키" : "F 키나 엔터 키") : toggle ? "엔터 키나 스페이스 키" : "엔터 키";
            return Label(control) + ". " + Action(control) + ": " + keys;
        }

        /// <summary>The key line while the AED is worked by hand.</summary>
        public static string Keys(bool toggle, bool gamepad)
        {
            var s = toggle
                ? "Tab: 다음 조작   Enter · Space: 조작   F: \"모두 물러나세요\"   클릭: 조작"
                : "Tab: 다음 조작   Enter: 조작   F: \"모두 물러나세요\"   끌기: 패드 붙이기";
            if (gamepad) s += "\n게임패드 RB: 조작   LB: 다음 조작   Y: \"모두 물러나세요\"";
            return s;
        }

        /// <summary>The side button for the clear call.</summary>
        public const string ClearButton = "\"모두 물러나세요\" (F)";
        /// <summary>The status while the helper's hands are on the patient, and once everyone is clear.</summary>
        public const string HelperPressing = "자원봉사자가 아직 누르고 있다", HelperTouching = "자원봉사자 손이 환자에게 닿아 있다", AllClear = "모두 환자에게서 떨어져 있다";
        /// <summary>The line under the unit while the helper waits for the player (the fallback).</summary>
        public const string HelperWaits = "가만히 있으면 자원봉사자가 대신 합니다.";

        public static IEnumerable<string> All()
        {
            foreach (var c in new[] { AedDrill.Power, AedDrill.Wipe, AedDrill.PadOne, AedDrill.PadTwo, AedDrill.Connect, Clear, Shock })
            {
                yield return Label(c); yield return Action(c);
                var h = Hover(c, false); if (h != null) yield return h;
                h = Hover(c, true); if (h != null) yield return h;
            }
            yield return PadPlace(1); yield return PadPlace(2);
            foreach (var c in new[] { AedDrill.Power, AedDrill.Wipe, AedDrill.PadOne, AedDrill.PadTwo, AedDrill.Connect, Clear, Shock })
            { yield return Spoken(c, false); yield return Spoken(c, true); }
            yield return Keys(false, false); yield return Keys(true, true);
            yield return ClearButton; yield return HelperPressing; yield return HelperTouching; yield return AllClear; yield return HelperWaits;
        }
    }
}
