// The AED by hand inside the CPR minigame (hands-on stream "aed"): CprLogic's AED phases when the player operates the
// unit's real controls in the 3D studio instead of one on-screen button per step. Off unless the screen calls
// UseAedHands before the AED arrives, so every older rule, test and result stays exactly as it was.
//
// With it on: AedPower ends when the power button is pressed (AedPowerOn); AedPads ends by itself once AedDrill says
// both pads are on and the connector is in (wipe, drop or place the pads, plug in). The helper keeps compressing while
// the player works the unit, and still does a step the player leaves for AutoStepAfter seconds (the fallback for the
// one-switch players and for anyone who does nothing); a pad being dragged holds that clock (AedBusy). At "분석 중"
// the helper's hands stay on the chest, so the analysis waits, until the player calls everyone clear (AedClear) or,
// after ClearAuto seconds, the helper lets go by himself. When the shock is ready the helper's hands are back on the
// patient's chest: pressing the flashing button (PressShock) while anyone still touches the patient is the recorded
// mistake (AedUnclear) and gives no shock; after a clear call it gives the shock and compressions start again at once.
// The shout and the touch are scenario, not rules: the rules shown with them are the facts ho_aed_analyze and
// ho_aed_shock (the "모두 물러나세요" call itself is from 소방청 material and is not cited to KACPR).
using System;
using AiOn.Game.HandsOn;

namespace AiOn.Game
{
    public sealed partial class CprLogic
    {
        /// <summary>The AED by hand: seconds the helper waits for the clear call at "분석 중" before letting go himself.</summary>
        public const double ClearAuto = 6;

        /// <summary>The unit's controls before the analysis (null unless UseAedHands was called).</summary>
        public AedDrill Drill { get; private set; }
        /// <summary>The player operates the AED's real controls (the 3D studio is there).</summary>
        public bool AedHands => Drill != null;
        /// <summary>The helper's hands are on the patient: compressing at "분석 중", resting on the chest again when the shock is ready.</summary>
        public bool VolunteerHands { get; private set; }
        /// <summary>Clear calls made, and shock presses while someone still touched the patient (the recorded mistake).</summary>
        public int AedClears, AedUnclear;
        /// <summary>Times the helper let go by himself at "분석 중" because nobody called everyone clear (judged with the AED row).</summary>
        public int AedClearAuto;

        double _busyAt = -1, _clearFrom;

        /// <summary>
        /// Turns the AED by hand on (before the AED arrives; false afterwards). damp: the chest needs a wipe; separate: the
        /// unit ships with the pad connector unplugged.
        /// </summary>
        public bool UseAedHands(bool damp = false, bool separate = false)
        {
            if (AedArrived) return false;
            Drill = new AedDrill(damp, separate);
            return true;
        }

        /// <summary>The player is in the middle of something on the unit (a pad held in the air): the helper's clock waits.</summary>
        public void AedBusy(double t) { if (t > _busyAt) _busyAt = t; }

        /// <summary>The shock button is lit and can be pressed (the charge's short lock is over).</summary>
        public bool ShockReady => AedHands && Phase == CprPhase.AedShock && Now - _stepAt >= StepLock;

        /// <summary>Seconds the helper will still wait before doing the current AED step himself (0 when none is due).</summary>
        public double AutoLeft => Phase is CprPhase.AedPower or CprPhase.AedPads or CprPhase.AedShock
            ? Math.Max(0, AutoStepAfter - (Now - Math.Max(_stepAt, _busyAt))) : 0;

        /// <summary>The power button on the unit. True when it switched the unit on.</summary>
        public bool AedPowerOn(double t)
        {
            Tick(t);
            if (!AedHands || Phase != CprPhase.AedPower || t - _stepAt < StepLock) return false;
            AedStep(t, false);
            return true;
        }

        /// <summary>Wiping the damp chest (amount in AedDrill.WipeNeed units). True on the stroke that made it dry.</summary>
        public bool AedWipe(double t, double amount)
        {
            Tick(t);
            if (!AedHands || Phase != CprPhase.AedPads) return false;
            AedBusy(t);
            if (!Drill.DoWipe(amount)) return false;
            Say("aed_wiped");
            return true;
        }

        /// <summary>A pad let go on the chest (cm from the top of the breastbone; across + toward his left).</summary>
        public AedDrop AedDropPad(double t, int pad, double across, double down)
        {
            Tick(t);
            if (!AedHands || Phase != CprPhase.AedPads) return AedDrop.NotYet;
            AedBusy(t);
            bool wet = Drill.Damp && !Drill.Wiped;
            var r = Drill.Drop(pad, across, down);
            switch (r)
            {
                case AedDrop.Placed:
                    Say(wet ? "aed_pad_wet" : !(Drill.Pad1 && Drill.Pad2) ? "aed_pad_on" : Drill.Plugged ? "aed_pads_on" : "aed_plug_need");
                    break;
                case AedDrop.Swapped: Say("aed_pad_swap"); break;
                case AedDrop.Off: Say("aed_pad_off"); break;
            }
            TryAnalyze(t);
            return r;
        }

        /// <summary>The no-drag way: the pad goes onto the middle of its own place.</summary>
        public AedDrop AedPlacePad(double t, int pad)
        {
            var z = AedZones.Of(pad);
            return AedDropPad(t, pad, z.Across, z.Down);
        }

        /// <summary>The pad connector into the unit (only a separate unit). True when it went in now.</summary>
        public bool AedPlug(double t)
        {
            Tick(t);
            if (!AedHands || Phase != CprPhase.AedPads) return false;
            AedBusy(t);
            if (!Drill.Plug()) return false;
            Say(Drill.Pad1 && Drill.Pad2 ? "aed_pads_on" : "aed_plugged");
            TryAnalyze(t);
            return true;
        }

        /// <summary>"모두 물러나세요": the helper takes his hands off. Only while it analyses or the shock is ready.</summary>
        public bool AedClear(double t)
        {
            Tick(t);
            if (!AedHands || !(Phase is CprPhase.AedAnalyze or CprPhase.AedShock)) return false;
            // nobody touches him (the call was made already, or the helper let go himself): nothing to call, not counted
            if (!VolunteerHands) { Say("aed_all_clear"); return false; }
            AedClears++;
            VolunteerHands = false;
            if (Phase == CprPhase.AedAnalyze) _analyzeFrom = t;
            Say("aed_clear");
            return true;
        }

        /// <summary>
        /// A hand on the patient at "분석 중" while the helper is still pressing (the analysis is waiting for the clear call
        /// anyway): it is a touch, but the analysis has nothing to restart and the helper does not pull anyone away.
        /// </summary>
        bool HandsTouch()
        {
            if (!AedHands || !VolunteerHands) return false;
            AedTouches++;
            Say("aed_hands_off");
            return true;
        }

        /// <summary>
        /// The flashing shock button. Pressed while the helper or the player still touches the patient: the recorded
        /// mistake (AedUnclear), no shock. Pressed after the clear call: the shock, and compressing again at once.
        /// </summary>
        public bool PressShock(double t)
        {
            Tick(t);
            if (!AedHands || Phase != CprPhase.AedShock) return false;
            if (t - _stepAt < StepLock) { Say("aed_charging"); return false; }
            if (!AedZones.ShockOk(VolunteerHands, _down)) { AedUnclear++; Say("aed_shock_unclear"); return false; }
            AedStep(t, false);
            return true;
        }

        /// <summary>
        /// Enter (and the one-switch press): the next control. Power; the wipe, pad 1, pad 2 and the connector in that
        /// order; at "분석 중" the clear call; when the shock is ready the clear call while anyone touches, then the shock.
        /// </summary>
        public bool AedNext(double t)
        {
            Tick(t);
            if (!AedHands) return false;
            switch (Phase)
            {
                case CprPhase.AedPower: return AedPowerOn(t);
                case CprPhase.AedPads:
                    switch (Drill.Next)
                    {
                        case AedDrill.Wipe: return AedWipe(t, AedDrill.WipeNeed);
                        case AedDrill.PadOne: return AedPlacePad(t, 1) == AedDrop.Placed;
                        case AedDrill.PadTwo: return AedPlacePad(t, 2) == AedDrop.Placed;
                        case AedDrill.Connect: return AedPlug(t);
                        default: return false;
                    }
                case CprPhase.AedAnalyze: return VolunteerHands && AedClear(t);
                case CprPhase.AedShock: return VolunteerHands ? AedClear(t) : PressShock(t);
                default: return false;
            }
        }

        // ---------------------------------------------------------------- hooks from CprLogic.cs (no-ops without the hands)

        void TryAnalyze(double t)
        {
            if (AedHands && Phase == CprPhase.AedPads && Drill.PadsReady && t - _stepAt >= StepLock) AedStep(t, false);
        }

        /// <summary>AedStep is about to leave the current phase: the controls follow (the power is on, the pads are on).</summary>
        void HandsStep(bool auto)
        {
            if (!AedHands) return;
            switch (Phase)
            {
                case CprPhase.AedPower: if (auto) Drill.HelperPowerOn(); else Drill.PressPower(); break;
                case CprPhase.AedPads: if (!Drill.PadsReady) Drill.HelperFinish(); break;
                case CprPhase.AedShock: VolunteerHands = false; break; // the helper lets go and presses it himself (auto)
            }
        }

        /// <summary>"분석 중" starts: the helper is still pressing until someone calls clear.</summary>
        void HandsAnalyze(double t)
        {
            if (!AedHands) return;
            VolunteerHands = true; _clearFrom = t;
        }

        /// <summary>The shock is ready: the helper's hands rest on the patient's chest again until the clear call.</summary>
        void HandsShockReady()
        {
            if (!AedHands) return;
            VolunteerHands = true;
        }

        void HandsTick(double t)
        {
            if (!AedHands) return;
            if (Phase == CprPhase.AedPads && Drill.PadsReady && t - _stepAt >= StepLock) AedStep(t, false);
            if (Phase == CprPhase.AedAnalyze && VolunteerHands)
            {
                _analyzeFrom = t; // the analysis waits for still hands
                if (t - _clearFrom >= ClearAuto)
                {
                    VolunteerHands = false; AedAuto++; AedClearAuto++;
                    Say("aed_auto_clear");
                }
            }
        }
    }
}
