using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>Arrival numbers, original values.</summary>
    public sealed class ArrivalRules : IEquatable<ArrivalRules>
    {
        private readonly int[] _ringRadius;

        /// <summary>The rules.</summary>
        /// <exception cref="ArgumentException">A negative value or a ring list that does not match <paramref name="maxPerCell"/>.</exception>
        public ArrivalRules(int maxPerCell, IReadOnlyList<int> ringRadiusByCount, int searchRadiusCells, int relayoutTurns, int stopNearUnits,
            int ownCellSearchRadiusCells, bool faceCellCentre, int stopAtGoalUnits)
        {
            if (maxPerCell < 1 || ringRadiusByCount == null || ringRadiusByCount.Count != maxPerCell)
            {
                throw new ArgumentException("arrival: ringRadius needs one radius per count up to maxPerCell");
            }

            MaxPerCell = maxPerCell;
            _ringRadius = new int[maxPerCell];
            for (int i = 0; i < maxPerCell; i++)
            {
                _ringRadius[i] = DefinitionId.NotNegative(ringRadiusByCount[i], "arrival", "ringRadius");
            }

            SearchRadiusCells = DefinitionId.NotNegative(searchRadiusCells, "arrival", "searchRadiusCells");
            RelayoutTurns = DefinitionId.NotNegative(relayoutTurns, "arrival", "relayoutTurns");
            StopNearUnits = DefinitionId.NotNegative(stopNearUnits, "arrival", "stopNear");
            OwnCellSearchRadiusCells = DefinitionId.NotNegative(ownCellSearchRadiusCells, "arrival", "ownCellSearchRadiusCells");
            FaceCellCentre = faceCellCentre;
            StopAtGoalUnits = DefinitionId.NotNegative(stopAtGoalUnits, "arrival", "stopAtGoal");
        }

        /// <summary>The original's values: 6 per cell at 0 / 80 / 100 / 120 / 130 / 140, 16-cell search, 10 turns, shaman 568.</summary>
        public static ArrivalRules Original { get; } = new ArrivalRules(6, new[] { 0, 80, 100, 120, 130, 140 }, 16, 10, 568, 16, true, 128);

        /// <summary>People per cell.</summary>
        public int MaxPerCell { get; }

        /// <summary>Ring radius (world units) by the number of people in the cell (index = count − 1).</summary>
        public IReadOnlyList<int> RingRadiusByCount => _ringRadius;

        /// <summary>Cells searched around the goal for a free waiting space.</summary>
        public int SearchRadiusCells { get; }

        /// <summary>Turns before a changed cell lays its people out again.</summary>
        public int RelayoutTurns { get; }

        /// <summary>Radius within which the shaman stops.</summary>
        public int StopNearUnits { get; }

        /// <summary>Cells searched for a preacher's own cell.</summary>
        public int OwnCellSearchRadiusCells { get; }

        /// <summary>Whether grouped people face the cell centre.</summary>
        public bool FaceCellCentre { get; }

        /// <summary>Distance at which vessels and flyers count as arrived.</summary>
        public int StopAtGoalUnits { get; }

        /// <inheritdoc />
        public bool Equals(ArrivalRules other)
        {
            if (other == null || MaxPerCell != other.MaxPerCell || SearchRadiusCells != other.SearchRadiusCells || RelayoutTurns != other.RelayoutTurns
                || StopNearUnits != other.StopNearUnits || OwnCellSearchRadiusCells != other.OwnCellSearchRadiusCells
                || FaceCellCentre != other.FaceCellCentre || StopAtGoalUnits != other.StopAtGoalUnits)
            {
                return false;
            }

            for (int i = 0; i < _ringRadius.Length; i++)
            {
                if (_ringRadius[i] != other._ringRadius[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as ArrivalRules);

        /// <inheritdoc />
        public override int GetHashCode() => MaxPerCell ^ (StopNearUnits << 4);
    }
}
