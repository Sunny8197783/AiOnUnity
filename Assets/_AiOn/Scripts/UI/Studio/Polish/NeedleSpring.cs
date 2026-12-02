// A gauge needle's motion: a damped spring around the reading (a real Bourdon-tube needle overshoots a little and
// settles when the case is knocked). The reading itself (Target) is never changed by the motion: a tap only gives the
// needle a push, and it comes back to the same place. Stepped at a fixed small step so a hitch never makes it explode.
namespace AiOn.UI.Studio.Polish
{
    public sealed class NeedleSpring
    {
        /// <summary>Where it rests (0..1 over the dial, as GaugeStudio.Set).</summary>
        public float Target;
        public float Value, Velocity;
        /// <summary>Spring (1/s²) and damping (1/s): under-damped, a couple of visible wobbles over about a second.</summary>
        public float Stiffness = 210f, Damping = 8.5f;

        const float Step = 1f / 240f;

        public NeedleSpring(float target) { Target = Value = target; }

        /// <summary>Advances by <paramref name="dt"/> seconds (clamped to a quarter second).</summary>
        public void Advance(float dt)
        {
            if (dt <= 0) return;
            if (dt > 0.25f) dt = 0.25f;
            while (dt > 0)
            {
                float h = dt < Step ? dt : Step;
                float a = Stiffness * (Target - Value) - Damping * Velocity;
                Velocity += a * h; // semi-implicit Euler: stable for these constants at this step
                Value += Velocity * h;
                dt -= h;
            }
        }

        /// <summary>A knock on the case: a push of <paramref name="impulse"/> (dial units per second).</summary>
        public void Tap(float impulse) => Velocity += impulse;

        /// <summary>At rest at the reading (to the eye).</summary>
        public bool Settled => System.Math.Abs(Target - Value) < 0.0005f && System.Math.Abs(Velocity) < 0.002f;

        /// <summary>Snaps to the reading (reduce motion).</summary>
        public void Rest() { Value = Target; Velocity = 0; }
    }
}
