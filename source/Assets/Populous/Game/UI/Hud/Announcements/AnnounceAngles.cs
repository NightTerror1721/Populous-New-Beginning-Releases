using Populous.Core.Mathematics;
using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>
    /// Screen geometry of the announcements in the original's units: headings of 2,048 steps (sin along x, cos along y down
    /// the screen), speeds in virtual pixels per step.
    /// </summary>
    public static class AnnounceAngles
    {
        /// <summary>Heading from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static int Towards(Vector2Int from, Vector2Int to) => Angle.Atan2(to.x - from.x, to.y - from.y).Steps;

        /// <summary>Unsigned difference of two headings, 0 … 1,024.</summary>
        public static int Difference(int a, int b)
        {
            int d = (a - b) & Angle.StepMask;
            return d > Angle.HalfTurn ? Angle.StepsPerTurn - d : d;
        }

        /// <summary>
        /// Turns <paramref name="heading"/> towards <paramref name="to"/> by at most <paramref name="rate"/> (with its quirk: a
        /// gap past half a turn always turns the negative way, by the unwrapped gap).
        /// </summary>
        public static int TurnTowards(Vector2Int position, Vector2Int to, int heading, int rate)
        {
            int delta = Towards(position, to) - heading;
            int size = delta < 0 ? -delta : delta;
            if (size > Angle.HalfTurn)
            {
                delta = -size;
            }

            int sign = delta > 0 ? 1 : delta < 0 ? -1 : 0;
            return ((sign * Mathf.Min(size, rate)) + heading) & Angle.StepMask;
        }

        /// <summary>Moves <paramref name="position"/> along <paramref name="heading"/> by <paramref name="speed"/>.</summary>
        public static Vector2Int Move(Vector2Int position, int heading, int speed)
        {
            if (speed == 0)
            {
                return position;
            }

            Angle a = Angle.FromSteps(heading);
            return new Vector2Int(position.x + (int)(((long)a.Sin().Raw * speed) >> 16), position.y + (int)(((long)a.Cos().Raw * speed) >> 16));
        }

        /// <summary>Sine of a heading as a float.</summary>
        public static float Sin(int heading) => Angle.FromSteps(heading).Sin().Raw / 65536f;

        /// <summary>Cosine of a heading as a float.</summary>
        public static float Cos(int heading) => Angle.FromSteps(heading).Cos().Raw / 65536f;

        /// <summary>Squared distance.</summary>
        public static int DistanceSquared(Vector2Int a, Vector2Int b)
        {
            int dx = b.x - a.x, dy = b.y - a.y;
            return (dx * dx) + (dy * dy);
        }

        /// <summary>Distance, rounded down.</summary>
        public static int Distance(Vector2Int a, Vector2Int b) => (int)System.Math.Sqrt(DistanceSquared(a, b));
    }
}
