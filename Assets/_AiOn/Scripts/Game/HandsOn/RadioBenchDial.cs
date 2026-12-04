// 손으로 익히기, the radio bench ("radio"): the tuning dial's rules (pure; RadioBenchLogic owns one). The dial is a knob
// with a little weight behind it: turned by the hand it follows at once, and let go while it is still spinning it coasts
// on and slows down, so a fast flick runs past a station and a slow turn stops where it is. The needle is the dial's
// share of the scale (0 at the left end, 1 at the right), the same share on the FM scale (88..108 MHz) and on the AM
// scale (526.5..1606.5 kHz), as on the model's printed scale.
//
// None of this is official guidance: how a portable radio's dial behaves is generic device handling.
using System;

namespace AiOn.Game.HandsOn
{
    public sealed class RadioBenchDial
    {
        /// <summary>The FM scale (MHz) and the AM scale (kHz) the needle runs over (the model's printed scale).</summary>
        public const double FmMin = 88, FmMax = 108, AmMin = 526.5, AmMax = 1606.5;
        /// <summary>One full turn of the knob moves the needle this far on the FM scale.</summary>
        public const double MhzPerTurn = 6;
        /// <summary>How fast a coasting dial slows (per second, exponential), and the speed under which it has stopped (MHz/s).</summary>
        public const double Friction = 5, StopSpeed = 0.04;
        /// <summary>How quickly the measured speed follows the hand (seconds): short enough that a stop reads as a stop.</summary>
        public const double SpeedLag = 0.08;

        /// <summary>The needle's share of the scale, 0..1.</summary>
        public double T { get; private set; }
        /// <summary>The needle's speed on the FM scale (MHz per second, signed: + to the right, higher).</summary>
        public double Velocity { get; private set; }
        /// <summary>The hand is on the knob (no coasting while it is).</summary>
        public bool Holding { get; private set; }
        /// <summary>The knob's angle in degrees, clockwise seen from the front (what the view writes to the Dial node).</summary>
        public double Degrees => T * (FmMax - FmMin) / MhzPerTurn * 360.0;

        double _frame; // MHz the hand moved the needle since the last tick

        public RadioBenchDial(double startMhz = 89.5) { T = ShareOf(startMhz); }

        /// <summary>The share of the scale for an FM frequency (clamped).</summary>
        public static double ShareOf(double mhz) => double.IsNaN(mhz) ? 0 : Math.Max(0, Math.Min(1, (mhz - FmMin) / (FmMax - FmMin)));

        /// <summary>Where the needle points on the FM scale (MHz).</summary>
        public double Mhz => FmMin + T * (FmMax - FmMin);
        /// <summary>Where the needle points on the AM scale (kHz).</summary>
        public double Kilohertz => AmMin + T * (AmMax - AmMin);
        public double Speed => Math.Abs(Velocity);

        /// <summary>The hand takes the knob: a coasting dial stops under it.</summary>
        public void Grab() { Holding = true; Velocity = 0; _frame = 0; }

        /// <summary>The hand turns the knob by degrees (clockwise seen from the front is positive: the needle goes right).</summary>
        public void Turn(double degrees)
        {
            if (double.IsNaN(degrees) || double.IsInfinity(degrees)) return;
            double mhz = degrees / 360.0 * MhzPerTurn;
            double before = T;
            T = Math.Max(0, Math.Min(1, T + mhz / (FmMax - FmMin)));
            _frame += (T - before) * (FmMax - FmMin);
        }

        /// <summary>The hand lets go: whatever speed the knob had, it keeps, and coasts down from there.</summary>
        public void Release() { Holding = false; }

        /// <summary>A small, still step (the keys and the clicks of the no-drag path): no speed, no coasting.</summary>
        public void Nudge(double mhz)
        {
            if (double.IsNaN(mhz)) return;
            T = Math.Max(0, Math.Min(1, T + mhz / (FmMax - FmMin)));
            Velocity = 0;
        }

        /// <summary>Puts the needle on an FM frequency at rest (a start, a test).</summary>
        public void Set(double mhz) { T = ShareOf(mhz); Velocity = 0; _frame = 0; }

        /// <summary>One frame: under the hand the speed is measured from the turn; let go, the knob coasts and slows.</summary>
        public void Tick(double dt)
        {
            if (dt <= 0) return;
            if (Holding)
            {
                double now = _frame / dt;
                double k = 1 - Math.Exp(-dt / SpeedLag);
                Velocity += (now - Velocity) * k;
                _frame = 0;
                return;
            }
            _frame = 0;
            if (Velocity == 0) return;
            double before = T;
            T = Math.Max(0, Math.Min(1, T + Velocity * dt / (FmMax - FmMin)));
            if (T == before || T <= 0 || T >= 1) { Velocity = 0; return; } // against the end stop
            Velocity *= Math.Exp(-Friction * dt);
            if (Math.Abs(Velocity) < StopSpeed) Velocity = 0;
        }

        /// <summary>How far a dial let go at this speed coasts on (MHz): what a flick overshoots by (pure; tested).</summary>
        public static double CoastDistance(double speedMhz) => Math.Max(0, Math.Abs(speedMhz) - StopSpeed) / Friction;
    }
}
