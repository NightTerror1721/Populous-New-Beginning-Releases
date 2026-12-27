using Populous.Simulation.Entities;
using UnityEngine;

namespace Populous.Presentation.Entities
{
    /// <summary>
    /// Where to draw an entity between two ticks (plan F5.10). The simulation runs at a fixed rate and keeps each moved
    /// entity's transform of the tick before (<see cref="EntityTransform.PreviousPosition"/>); a view blends from it to
    /// the current one by the runner's alpha. Only an entity that moved in the last completed tick is blended: the
    /// previous transform of one that stopped is stale. Positions are in cells, on the map copy nearest the camera.
    /// </summary>
    public static class EntityInterpolation
    {
        /// <summary>A jump longer than this (cells) in one tick is a teleport or a wrap: drawn at once, not slid.</summary>
        public const float SnapDistanceCells = 1f;

        /// <summary>
        /// True when <paramref name="transform"/> moved in the last completed tick (the world's tick count − 1, the
        /// number of the tick that ran last), so it is drawn blended.
        /// </summary>
        public static bool IsMoving(in EntityTransform transform, long lastCompletedTick) =>
            transform.MovedTick == lastCompletedTick && lastCompletedTick >= 0;

        /// <summary>
        /// For a thing whose last move stands for <see cref="EntityTransform.MoveSpan"/> ticks (a walker's turn step, plan
        /// F18.1 P0.5; 1 for a one-tick move): true while that span lasts, <paramref name="slide"/> = how far from its previous
        /// transform to draw it. A one-tick move gives the plain blend (moved in the last completed tick, slide = alpha); a turn
        /// step is slid over the turn after the tick it moved on (one turn behind, as the flying hunters).
        /// </summary>
        public static bool IsMovingSpan(in EntityTransform transform, long lastCompletedTick, float alpha, out float slide)
        {
            int n = transform.MoveSpan < 1 ? 1 : transform.MoveSpan;
            long since = lastCompletedTick - transform.MovedTick;
            if (transform.MovedTick < 0 || lastCompletedTick < 0 || since < 0 || since >= n)
            {
                slide = 1f;
                return false;
            }

            slide = n == 1 ? alpha : Mathf.Clamp01((since + Mathf.Clamp01(alpha)) / n);
            return true;
        }

        /// <summary>
        /// For a thing moved once a turn (a flying hunter on its own turn, its victim in its hand, a statue's shake): true when
        /// <paramref name="transform"/> moved within the last <paramref name="ticksPerTurn"/> ticks, <paramref name="slide"/> = how far
        /// from its previous transform to draw it, the whole turn after the tick it moved on (one turn behind), else 1.
        /// </summary>
        public static bool IsMovingThisTurn(in EntityTransform transform, long lastCompletedTick, int ticksPerTurn, float alpha, out float slide)
        {
            int n = ticksPerTurn < 1 ? 1 : ticksPerTurn;
            long since = lastCompletedTick - transform.MovedTick;
            if (transform.MovedTick < 0 || since < 0 || since >= n)
            {
                slide = 1f;
                return false;
            }

            slide = Mathf.Clamp01((since + Mathf.Clamp01(alpha)) / n);
            return true;
        }

        /// <summary>
        /// The position to draw, in cells: previous → current by <paramref name="alpha"/> when the entity moved in the
        /// last completed tick and the step is short, else the current one. <paramref name="previous"/> and
        /// <paramref name="current"/> are already on the same map copy.
        /// </summary>
        public static Vector2 Cells(Vector2 previous, Vector2 current, bool moving, float alpha)
        {
            if (!moving || (current - previous).sqrMagnitude > SnapDistanceCells * SnapDistanceCells)
            {
                return current;
            }

            return Vector2.LerpUnclamped(previous, current, alpha);
        }

        /// <summary>The altitude to draw (height units), blended like <see cref="Cells"/>.</summary>
        public static float Altitude(in EntityTransform transform, bool moving, float alpha) =>
            moving ? Mathf.LerpUnclamped(transform.PreviousAltitude, transform.Altitude, alpha) : transform.Altitude;

        /// <summary>
        /// The heading to draw in the original's 2,048 steps: the shorter turn from the previous heading when moving, the
        /// current one otherwise. Rounded to a whole step.
        /// </summary>
        public static int HeadingSteps(in EntityTransform transform, bool moving, float alpha)
        {
            int current = transform.Heading.Steps;
            if (!moving)
            {
                return current;
            }

            int previous = transform.PreviousHeading.Steps;
            int turn = ((current - previous + 1024) & 2047) - 1024; // −1,024 … 1,023: the shorter way
            return (previous + Mathf.RoundToInt(turn * alpha)) & 2047;
        }
    }
}
