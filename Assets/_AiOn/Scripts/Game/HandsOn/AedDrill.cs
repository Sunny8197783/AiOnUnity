// The AED by hand (hands-on stream "aed"): the pure rules of operating the unit's real controls. Used by the CPR minigame
// (CprLogic's AED phases, when the 3D studio is there: CprLogic.UseAedHands) and by the free-look gallery bench
// (AedBenchLogic). No UnityEngine, so EditMode tests drive it.
//
// What the player does (the order of the KACPR / E-GEN pages, facts ho_aed_*): press the power button first
// (ho_aed_power); if the chest is damp, wipe it (ho_aed_wipe, offered, not forced); stick pad 1 below the right
// collarbone and pad 2 on the left side below the armpit, as the picture on each pad shows (ho_aed_pads); plug the pad
// connector in only when this unit ships with it unplugged (ho_aed_connect: the official wording is conditional). The
// clear call and the shock are CprLogic's (they share the CPR clock); the gallery bench keeps its own copy of that rule
// through ShockOk below.
//
// Pad places are zones on the chest in centimetres from the top of the breastbone (the notch between the collarbones):
// across is + toward the patient's LEFT, down is + toward the feet. They match the pads CprStudio has always drawn
// (pad 1 7 cm to his right and 7.5 cm down, pad 2 16 cm to his left and 17 cm down on the flank). A pad let go outside its
// zone slides back (not a documented mistake: it is counted, never scored as a slip); one let go on the other pad's
// zone is told to look at the picture.
using System;
using System.Collections.Generic;

namespace AiOn.Game.HandsOn
{
    /// <summary>What a pad let go on the chest did.</summary>
    public enum AedDrop
    {
        /// <summary>On its own place: it sticks.</summary>
        Placed,
        /// <summary>On the other pad's place: it slides back (the pictures show which goes where).</summary>
        Swapped,
        /// <summary>Anywhere else: it slides back.</summary>
        Off,
        /// <summary>Not now (the power is off, or the pads are not the step).</summary>
        NotYet,
        /// <summary>That pad is on already.</summary>
        Already,
    }

    /// <summary>A round place on the chest (centimetres from the top of the breastbone).</summary>
    public readonly struct AedZone
    {
        public readonly double Across, Down, Radius;

        public AedZone(double across, double down, double radius) { Across = across; Down = down; Radius = radius; }

        public double Distance(double across, double down)
        {
            double a = across - Across, d = down - Down;
            return Math.Sqrt(a * a + d * d);
        }

        public bool Contains(double across, double down) => Distance(across, down) <= Radius;
    }

    public static class AedZones
    {
        /// <summary>Pad 1: below the right collarbone (across is negative: the patient's right).</summary>
        public static readonly AedZone Pad1 = new(-7.5, 7.5, 6.5);
        /// <summary>Pad 2: the left side below the armpit, on the line down from the middle of the armpit.</summary>
        public static readonly AedZone Pad2 = new(16, 17, 7.5);
        /// <summary>The chest's curve used to turn a pointer ray into a place on it (cm): an adult torso seen across.</summary>
        public const double TorsoRadius = 19;
        /// <summary>The farthest across the torso reaches on either side (cm): the projection never goes past the flank.</summary>
        public const double TorsoHalfWidth = 19;
        /// <summary>From the top of the breastbone to below the ribs (cm): the length a pad can be held over.</summary>
        public const double TorsoLength = 34;

        public static AedZone Of(int pad) => pad == 2 ? Pad2 : Pad1;

        /// <summary>The pad whose place this is (1 or 2), or 0.</summary>
        public static int ZoneAt(double across, double down) => Pad1.Contains(across, down) ? 1 : Pad2.Contains(across, down) ? 2 : 0;

        /// <summary>
        /// Where a ray meets the chest, in the chest's own frame (metres; x across toward the patient's left, y up out of
        /// the chest, z down toward the feet, origin on the skin at the top of the breastbone). The chest is a cylinder
        /// of <paramref name="radius"/> metres along z whose top line passes through the origin. Returns false when the
        /// ray misses it or hits it below its widest line; across and down come back in centimetres.
        /// </summary>
        public static bool TorsoHit(double ox, double oy, double oz, double dx, double dy, double dz, double radius, out double across, out double down)
        {
            across = down = 0;
            // the circle in x-y: centre (0, -radius)
            double cy = oy + radius;
            double a = dx * dx + dy * dy;
            if (a < 1e-12) return false;
            double b = 2 * (ox * dx + cy * dy);
            double c = ox * ox + cy * cy - radius * radius;
            double disc = b * b - 4 * a * c;
            if (disc < 0) return false;
            double sq = Math.Sqrt(disc);
            double t = (-b - sq) / (2 * a);
            if (t < 0) t = (-b + sq) / (2 * a);
            if (t < 0) return false;
            double x = ox + dx * t, y = oy + dy * t, z = oz + dz * t;
            if (y < -radius) return false; // under the widest line: the floor side
            across = x * 100; down = z * 100;
            return true;
        }

        /// <summary>The same point back in the chest's frame (metres): the inverse of TorsoHit's across and down.</summary>
        public static void OnTorso(double across, double down, double radius, out double x, out double y, out double z)
        {
            double ax = Math.Max(-radius, Math.Min(radius, across / 100));
            x = ax;
            y = -radius + Math.Sqrt(Math.Max(0, radius * radius - ax * ax));
            z = down / 100;
        }

        /// <summary>The shock may be given: nobody (no helper, not the rescuer) is touching the patient.</summary>
        public static bool ShockOk(bool helperTouching, bool rescuerTouching) => !helperTouching && !rescuerTouching;
    }

    /// <summary>The unit's controls before the analysis: power, the optional wipe, the two pads, the connector if separate.</summary>
    public sealed class AedDrill
    {
        public const string Power = "power", Wipe = "wipe", PadOne = "pad1", PadTwo = "pad2", Connect = "connect", Done = "done";
        /// <summary>How much wiping (in strokes' worth: one firm stroke across the chest is about 0.35) makes the chest dry.</summary>
        public const double WipeNeed = 1.0;

        /// <summary>The chest is marked damp (sweat): a wipe is offered before the pads.</summary>
        public readonly bool Damp;
        /// <summary>This unit ships with the pad connector unplugged (the connect step exists).</summary>
        public readonly bool Separate;

        public bool Powered { get; private set; }
        public bool Pad1 { get; private set; }
        public bool Pad2 { get; private set; }
        public bool Plugged { get; private set; }
        public double Wiped01 { get; private set; }
        /// <summary>Pads let go off any place (they slid back) and pads let go on the other one's place.</summary>
        public int PadRetries { get; private set; }
        public int PadSwaps { get; private set; }
        /// <summary>A pad went on while the damp chest was not yet wiped.</summary>
        public bool PlacedWet { get; private set; }
        /// <summary>The helper did these for the player (the auto step after a long wait).</summary>
        public bool HelperPower { get; private set; }
        public bool HelperPads { get; private set; }

        public AedDrill(bool damp = false, bool separate = false)
        {
            Damp = damp; Separate = separate; Plugged = !separate;
        }

        public bool Wiped => !Damp || Wiped01 >= WipeNeed;
        public bool AnyPad => Pad1 || Pad2;
        /// <summary>Both pads on and the connector in: the unit can analyse.</summary>
        public bool PadsReady => Powered && Pad1 && Pad2 && Plugged;
        public bool HasPad(int pad) => pad == 2 ? Pad2 : Pad1;

        /// <summary>What to do next: power | wipe | pad1 | pad2 | connect | done. The wipe is next only before any pad is on.</summary>
        public string Next =>
            !Powered ? Power
            : Damp && !Wiped && !AnyPad ? Wipe
            : !Pad1 ? PadOne
            : !Pad2 ? PadTwo
            : !Plugged ? Connect
            : Done;

        /// <summary>The controls that can be operated now, in Tab order (the next one first).</summary>
        public List<string> Controls()
        {
            var l = new List<string>();
            if (!Powered) { l.Add(Power); return l; }
            var next = Next;
            if (next != Done) l.Add(next);
            if (Damp && !Wiped && !(Pad1 && Pad2) && !l.Contains(Wipe)) l.Add(Wipe);
            if (!Pad1 && !l.Contains(PadOne)) l.Add(PadOne);
            if (!Pad2 && !l.Contains(PadTwo)) l.Add(PadTwo);
            if (!Plugged && !l.Contains(Connect)) l.Add(Connect);
            return l;
        }

        public bool Can(string control) => Controls().Contains(control);

        /// <summary>The power button: true when this press switched it on.</summary>
        public bool PressPower()
        {
            if (Powered) return false;
            Powered = true;
            return true;
        }

        /// <summary>Wiping strokes (amount in WipeNeed units). True on the stroke that made the chest dry.</summary>
        public bool DoWipe(double amount)
        {
            if (!Powered || !Damp || Wiped || (Pad1 && Pad2) || amount <= 0) return false;
            Wiped01 = Math.Min(WipeNeed, Wiped01 + amount);
            return Wiped;
        }

        /// <summary>A pad let go at a place on the chest (cm from the top of the breastbone).</summary>
        public AedDrop Drop(int pad, double across, double down)
        {
            pad = pad == 2 ? 2 : 1;
            if (!Powered) return AedDrop.NotYet;
            if (HasPad(pad)) return AedDrop.Already;
            int zone = AedZones.ZoneAt(across, down);
            if (zone == pad)
            {
                if (Damp && !Wiped) PlacedWet = true;
                if (pad == 1) Pad1 = true; else Pad2 = true;
                return AedDrop.Placed;
            }
            if (zone != 0) { PadSwaps++; return AedDrop.Swapped; }
            PadRetries++;
            return AedDrop.Off;
        }

        /// <summary>The no-drag way (Enter, a click for the toggle profiles): the pad goes onto the middle of its own place.</summary>
        public AedDrop Place(int pad)
        {
            var z = AedZones.Of(pad);
            return Drop(pad, z.Across, z.Down);
        }

        /// <summary>The connector into its socket (only a separate unit has the step). True when it went in now.</summary>
        public bool Plug()
        {
            if (!Powered || Plugged) return false;
            Plugged = true;
            return true;
        }

        /// <summary>The helper switches it on (the player waited too long).</summary>
        public void HelperPowerOn()
        {
            if (Powered) return;
            Powered = true; HelperPower = true;
        }

        /// <summary>The helper does what is left of the pads step: wipes, sticks the pads, plugs the connector in.</summary>
        public void HelperFinish()
        {
            if (!Powered) HelperPowerOn();
            if (!(Pad1 && Pad2 && Plugged && Wiped)) HelperPads = true;
            if (Damp && !Wiped && !AnyPad) Wiped01 = WipeNeed;
            Pad1 = true; Pad2 = true; Plugged = true;
        }
    }
}
