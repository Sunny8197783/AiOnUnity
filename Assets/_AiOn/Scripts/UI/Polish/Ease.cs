// The minigame screens' motion curves (competition polish, minigames-b): pure functions over 0..1, so the tests hold
// them to their shape and every screen moves the same way. A drop overshoots a little and settles (things landing in a
// bag), a press squashes and springs back, a weight sags the bag by a set amount per level.
using UnityEngine;

namespace AiOn.UI.Polish
{
    public static class Ease
    {
        public static float Clamp01(float t) => t < 0 ? 0 : t > 1 ? 1 : t;

        public static float OutCubic(float t) { t = 1 - Clamp01(t); return 1 - t * t * t; }

        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * Clamp01(t)) - 1) / 2;

        /// <summary>Overshoots by about 10 % and comes back to 1 (a piece settling into place).</summary>
        public static float OutBack(float t, float s = 1.70158f)
        {
            t = Clamp01(t) - 1;
            return t * t * ((s + 1) * t + s) + 1;
        }

        /// <summary>
        /// A dropped thing's height above where it lands (1 at the start, 0 at the end): falls with gravity, then one
        /// small bounce of <paramref name="bounce"/> of the drop and rests. Never below 0.
        /// </summary>
        public static float Drop(float t, float bounce = 0.12f)
        {
            t = Clamp01(t);
            const float fall = 0.62f;
            if (t < fall) { float k = t / fall; return 1 - k * k; }
            float b = (t - fall) / (1 - fall); // 0..1 over the bounce
            return bounce * 4 * b * (1 - b);
        }

        /// <summary>The squash a landing gives: 0 at rest, up to <paramref name="amount"/> just after impact, damped back.</summary>
        public static float Squash(float t, float amount = 0.12f)
        {
            t = Clamp01(t);
            return amount * Mathf.Exp(-6f * t) * Mathf.Cos(t * Mathf.PI * 3f) * (1 - t);
        }

        /// <summary>A short decaying shake (a phone buzzing in the hand): ±1 at full strength, 0 after <paramref name="length"/>.</summary>
        public static float Buzz(float t, float length, float hz = 28f)
        {
            if (t < 0 || t > length) return 0;
            float env = 1 - t / length;
            return Mathf.Sin(t * hz * 2 * Mathf.PI) * env;
        }

        /// <summary>
        /// The backpack picture for a load (0 empty .. 3 full, 4 over the limit): what the side view shows as it fills.
        /// Weight decides it when heavier than volume does; anything over the weight limit is level 4.
        /// </summary>
        public static int PackLevel(double kg, double limitKg, double litres, double limitL, int pieces)
        {
            if (pieces <= 0) return 0;
            if (limitKg > 0 && kg > limitKg) return 4;
            double f = System.Math.Max(limitKg > 0 ? kg / limitKg : 0, limitL > 0 ? litres / limitL : 0);
            return f < 0.3 ? 1 : f < 0.7 ? 2 : 3;
        }

        /// <summary>How far (UI px) the backpack sits lower for its weight: a heavier bag hangs lower on its straps.</summary>
        public static float Sag(double kg, double limitKg)
        {
            if (limitKg <= 0) return 0;
            float f = (float)(kg / limitKg);
            return Mathf.Clamp(f, 0, 1.4f) * 10f;
        }
    }
}
