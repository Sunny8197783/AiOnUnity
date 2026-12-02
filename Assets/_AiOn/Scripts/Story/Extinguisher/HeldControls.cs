// 3D 소화기: the pure input and HUD rules of the extinguisher in hand (no Unity types, so the EditMode tests read them).
//
// Why these exist (the build bug "소화기를 들었을 때 다른 버튼이 아무것도 먹히지 않는다"): the hand-held view used to be
// built with Shader.Find("Universal Render Pipeline/Unlit"), a shader no material in the build uses, so a player build
// strips it; new Material(null) threw inside HeldExtinguisher.Begin, the half-built view stayed on screen with the keys of
// G/Q/Space/the key strip turned off, and the chapter's roam died with it (Esc, E and the story stopped answering). The
// view no longer asks for shaders by name (SafeMaterials), Begin cleans up after itself if anything throws, and
// ExtinguisherScene falls back to the 2D screen. These rules are the belt and braces around the input itself:
//   - a gamepad trigger or shoulder counts only after it has been seen at rest (a racing wheel, a flight stick or a pad
//     whose trigger rests at full read as "held" for ever: the powder ran and the pin pulled itself);
//   - the control gate held far longer than any card or menu while the extinguisher is out is reported (development
//     builds), with what holds it;
//   - the how-to panel fits the safe area at any resolution and text size;
//   - the guide lines always end with the way out (Q twice).
using System;
using System.Collections.Generic;
using AiOn.Game;

namespace AiOn.Story
{
    /// <summary>A gamepad trigger or button that counts only once it has been seen released (pure; tested).</summary>
    public sealed class PadGuard
    {
        /// <summary>At or below this the control is at rest; above <see cref="Press"/> it is held.</summary>
        public const float Rest = 0.2f, Press = 0.5f;
        bool _armed, _prev;

        public bool Armed => _armed;
        /// <summary>Held as of the last <see cref="Update"/>.</summary>
        public bool Down { get; private set; }
        /// <summary>Held as of the last update and not the one before.</summary>
        public bool Pressed => Down && !_prev;

        /// <summary>Feeds this frame's value (0..1; a missing device is 0). Returns whether it is held now.</summary>
        public bool Update(float value)
        {
            if (float.IsNaN(value)) value = 0;
            if (value <= Rest) _armed = true;
            _prev = Down;
            Down = _armed && value > Press;
            return Down;
        }

        /// <summary>A different device took over: it has to show it is at rest again.</summary>
        public void Reset() { _armed = false; _prev = false; Down = false; }
    }

    /// <summary>Watches the control gate while the extinguisher is out (pure; tested).</summary>
    public sealed class GateWatch
    {
        /// <summary>Seconds of a held gate after which it is worth a warning (a card or the pause menu is read in less).</summary>
        public const float WarnAfter = 45f;
        float _held;
        bool _warned;

        public float HeldFor => _held;

        /// <summary>One frame: true once when the gate has been held for <see cref="WarnAfter"/> seconds without a let-go.</summary>
        public bool Tick(float dt, bool blocked)
        {
            if (!blocked) { _held = 0; _warned = false; return false; }
            _held += Math.Max(0, dt);
            if (_warned || _held < WarnAfter) return false;
            _warned = true;
            return true;
        }
    }

    public static class HeldControls
    {
        /// <summary>
        /// The scale (≤ 1) that fits a panel of panelW x panelH into the space left (availW x availH) after the margins: the
        /// panel shrinks on a small or oddly shaped screen instead of hanging off it.
        /// </summary>
        public static float FitScale(float availW, float availH, float panelW, float panelH, float min = 0.55f)
        {
            if (panelW <= 0 || panelH <= 0) return 1f;
            if (availW <= 0 || availH <= 0) return min;
            return Math.Max(min, Math.Min(1f, Math.Min(availW / panelW, availH / panelH)));
        }

        /// <summary>
        /// The gauge needle (0 the left stop, 1 the right stop) for what is left: a charged extinguisher sits in the
        /// middle of the green band, a pressure-lost one where 1장's check found it (ExtinguisherCheck.CorridorNeedle), and
        /// the needle falls towards the stop as the powder (and the gas that drives it) runs out. Practice keeps it still.
        /// </summary>
        public static double Needle(bool low, bool practice, double powder, double capacity)
        {
            double start = low ? ExtinguisherCheck.CorridorNeedle : (ExtinguisherCheck.GreenFrom + ExtinguisherCheck.GreenTo) / 2;
            if (practice || capacity <= 0) return start;
            double share = Math.Max(0, Math.Min(1, powder / capacity));
            // most of the drop comes at the end, as a gauge on a discharging cylinder does
            double k = 1 - Math.Pow(1 - share, 1.6);
            return 0.03 + (start - 0.03) * k;
        }

        /// <summary>The way out, always on the panel (practice: stop practising).</summary>
        public static string ExitLine(bool practice) => practice ? "Q 두 번: 연습 그만하기" : "Q 두 번: 물러나 알리기 (대피)";

        /// <summary>
        /// The how-to lines for the panel: each control with what it does now, the current step first marked with ▶, and
        /// the way out last. Hold inputs become "누르기" for the toggle profiles. Esc (the menu) is always listed.
        /// </summary>
        public static List<string> Guide(bool toggle, bool pinOut, bool practice, bool hintMode, bool ended)
        {
            var lines = new List<string>();
            if (ended) { lines.Add("잠시 기다리세요"); return lines; }
            string pin = toggle ? "R 또는 마우스 클릭: 안전핀 뽑기" : "마우스 왼쪽 누른 채 아래로 끌기 (또는 R 길게): 안전핀 뽑기";
            string squeeze = toggle ? "마우스 왼쪽 또는 Space 누르기: 손잡이 쥐기/놓기" : "마우스 왼쪽 또는 Space 길게: 손잡이 움켜쥐기";
            lines.Add((pinOut ? "✓ " : "▶ ") + pin);
            lines.Add((pinOut ? "▶ " : "· ") + squeeze);
            lines.Add("· 마우스로 좌우로 쓸기 · WASD 걷기");
            if (!practice) lines.Add("· T: \"불이야!\" 외치기");
            if (hintMode) lines.Add("· Y: 다음 순서 힌트");
            lines.Add("· Esc: 메뉴");
            lines.Add(ExitLine(practice));
            return lines;
        }

        /// <summary>A short what-to-press line for the centre of the screen when nothing has happened for a while.</summary>
        public static string Nudge(bool toggle, bool pinOut)
        {
            if (!pinOut) return toggle ? "R 키(또는 클릭)로 안전핀을 뽑으세요" : "마우스 왼쪽을 누른 채 아래로 끌어 안전핀을 뽑으세요 (R 길게도 됩니다)";
            return toggle ? "Space(또는 클릭)로 손잡이를 쥐세요" : "Space 또는 마우스 왼쪽을 누르고 있으면 분말이 나옵니다";
        }

        /// <summary>Seconds with no input before the nudge shows.</summary>
        public const float NudgeAfter = 6f;
    }
}
