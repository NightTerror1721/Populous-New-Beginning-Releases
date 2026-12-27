using System;

namespace Populous.Data.Definitions
{
    /// <summary>File names of <see cref="ArrivalRule"/> and the rule a unit gets from its role (plan F7.11).</summary>
    public static class ArrivalNames
    {
        private static readonly string[] Names = { "shared-cell", "stop-near", "own-cell-centre", "stop-at-goal", "moor" };

        /// <summary>File name of a rule.</summary>
        public static string NameOf(ArrivalRule rule) => Names[(int)rule];

        /// <summary>The rule of a file name.</summary>
        /// <exception cref="ArgumentException">An unknown name.</exception>
        public static ArrivalRule Parse(string name)
        {
            int index = Array.IndexOf(Names, name);
            if (index < 0)
            {
                throw new ArgumentException("unknown arrival rule \"" + name + "\"");
            }

            return (ArrivalRule)index;
        }

        /// <summary>The shaman stops near; preachers take their own cell; flyers stop at the goal; other people share cells.</summary>
        public static ArrivalRule ForRole(UnitRole role, string movement)
        {
            if (movement == MovementDefaults.Angel.Id || movement == MovementDefaults.Eagle.Id)
            {
                return ArrivalRule.StopAtGoal;
            }

            switch (role)
            {
                case UnitRole.Shaman:
                    return ArrivalRule.StopNear;
                case UnitRole.Preacher:
                    return ArrivalRule.OwnCellCentre;
                default:
                    return ArrivalRule.SharedCell;
            }
        }
    }
}
