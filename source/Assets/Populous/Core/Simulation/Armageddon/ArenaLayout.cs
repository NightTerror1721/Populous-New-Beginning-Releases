using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;

namespace Populous.Simulation.Armageddon
{
    /// <summary>
    /// Where everyone stands in the arena: the k-th tribe in takes heading <c>slotOrder[k] × slotStep</c> from the centre; its
    /// shaman stands <c>shamanRing</c> out, <c>slotOffset</c> before that heading, and paces about spots <c>paceRing</c> out up
    /// to <c>paceSpread</c> further; its ranks fill rows of max(<c>minRowWidth</c>, people / <c>rowWidthDivisor</c>) across an
    /// arc of <c>arc</c> centred on the heading, the first row <c>rankRadius</c> out and each next one <c>rowStep</c> farther.
    /// Pure and shared by the start, the line-up and the views. Direction of a heading: x = sin, z = cos (the
    /// <see cref="Angle.Direction"/> convention).
    /// </summary>
    public static class ArenaLayout
    {
        /// <summary>The heading of the slot of the <paramref name="k"/>-th tribe in, 2,048ths of a turn.</summary>
        public static int Heading(ArmageddonRules rules, int k)
        {
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            int order = k < rules.SlotOrder.Count ? rules.SlotOrder[k] : k; // past the list: the next orders in turn
            return (order * rules.SlotStep) & Angle.StepMask;
        }

        /// <summary>The shaman's place of the slot with <paramref name="heading"/>.</summary>
        public static WorldCoord ShamanPoint(MapMetrics metrics, WorldCoord centre, int heading, ArmageddonRules rules) =>
            Polar(metrics, centre, heading - rules.SlotOffset, rules.ShamanRing);

        /// <summary>A pacing spot of that shaman; <paramref name="draw"/> in 0 … <c>paceSpread</c> − 1.</summary>
        public static WorldCoord PacePoint(MapMetrics metrics, WorldCoord centre, int heading, int draw, ArmageddonRules rules) =>
            Polar(metrics, centre, heading - rules.SlotOffset - draw, rules.PaceRing);

        /// <summary>People in a row of a tribe of <paramref name="population"/>.</summary>
        public static int RowWidth(int population, ArmageddonRules rules) => Math.Max(rules.MinRowWidth, population / rules.RowWidthDivisor);

        /// <summary>The place of rank <paramref name="rank"/> (1 = first) of the slot with <paramref name="heading"/>.</summary>
        public static WorldCoord RankPoint(MapMetrics metrics, WorldCoord centre, int heading, int rank, int population, ArmageddonRules rules)
        {
            int width = RowWidth(population, rules);
            int column = (Math.Max(1, rank) - 1) % width;
            int row = (Math.Max(1, rank) - 1) / width;
            WorldCoord front = Polar(metrics, centre, heading + (column * (rules.Arc / width)) - (rules.Arc / 2), rules.RankRadius);
            return Polar(metrics, front, heading, row * rules.RowStep);
        }

        /// <summary>The heading that faces the centre from the slot with <paramref name="heading"/>.</summary>
        public static Angle FacingCentre(int heading) => Angle.FromSteps((heading + Angle.HalfTurn) & Angle.StepMask);

        /// <summary><paramref name="from"/> moved <paramref name="distance"/> along <paramref name="heading"/>, wrapped.</summary>
        public static WorldCoord Polar(MapMetrics metrics, WorldCoord from, int heading, int distance)
        {
            Angle a = Angle.FromSteps(heading & Angle.StepMask);
            return metrics.Wrap(WorldCoord.FromUnits(from.UnitsX + (int)(((long)a.Sin().Raw * distance) >> 16),
                from.UnitsZ + (int)(((long)a.Cos().Raw * distance) >> 16)));
        }
    }
}
