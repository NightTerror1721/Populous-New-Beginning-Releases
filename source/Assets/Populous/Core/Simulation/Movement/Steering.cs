using System;
using Populous.Data.Definitions;

namespace Populous.Simulation.Movement
{
    /// <summary>
    /// Per-turn turn amounts (plan F7, D20, D23). Without a body turn: the whole remaining angle up to the turn rate.
    /// With one: max(diff × fraction / 32, minimum), never past the target nor above the turn rate (no rate cap for a
    /// leading body, the boat). The result is spread over the turn's ticks by the caller.
    /// </summary>
    public static class Steering
    {
        /// <summary>The move-direction turn of one turn toward a remaining <paramref name="diff"/> (signed steps).</summary>
        public static int TurnMove(int diff, MovementProfile profile)
        {
            BodyTurn body = profile.Body;
            return body == null ? Clamp(diff, profile.TurnRate) : Fraction(diff, body.MoveFraction, body.MinMove, Cap(profile));
        }

        /// <summary>The body turn of one turn toward the move direction (signed steps); 0 without a body turn.</summary>
        public static int TurnBody(int diff, MovementProfile profile)
        {
            BodyTurn body = profile.Body;
            return body == null ? 0 : Fraction(diff, body.BodyFraction, body.MinBody, Cap(profile));
        }

        /// <summary>
        /// The lean (roll, signed steps) of a body <paramref name="lead"/> steps ahead of the move direction, or
        /// <paramref name="roll"/> unchanged when the profile has none or the body is not turning (in the original: written
        /// only while the headings differ and the speed is not 0).
        /// </summary>
        public static short Lean(int lead, int speed, short roll, MovementProfile profile)
        {
            BodyTurn body = profile.Body;
            if (body == null || body.LeanCap == 0 || lead == 0 || speed == 0)
            {
                return roll;
            }

            return (short)(Math.Sign(lead) * Math.Min(Math.Abs(lead) / body.LeanDivisor, body.LeanCap));
        }

        private static int Cap(MovementProfile profile) => profile.Body.Leads ? int.MaxValue : profile.TurnRate;

        private static int Clamp(int diff, int rate) => Math.Sign(diff) * Math.Min(Math.Abs(diff), rate);

        private static int Fraction(int diff, int fraction, int minimum, int rate)
        {
            int abs = Math.Abs(diff);
            int amount = Math.Max(abs * fraction / 32, minimum);
            amount = Math.Min(amount, Math.Min(abs, rate));
            return Math.Sign(diff) * amount;
        }
    }
}
