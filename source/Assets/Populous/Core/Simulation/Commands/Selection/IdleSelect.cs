using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Selection;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// The "select idle braves" key (plan F13.8, roadmap F13.5b): every brave of the tribe in the census's
    /// <see cref="FollowerBucket.Idle"/> bucket (no order, not housed or inside, preachers count as idle), replacing the
    /// selection or added to it (Shift).
    /// </summary>
    public static class IdleSelect
    {
        /// <summary>The query for <paramref name="definitions"/>' braves (the first unit of role Brave; any type when none).</summary>
        public static SelectByQueryCommand Braves(MatchDefinitions definitions, bool add)
        {
            int type = SelectByQueryCommand.AnyType;
            for (int i = 0; definitions != null && i < definitions.UnitCount; i++)
            {
                if (definitions.Unit(DefinitionIndex.FromInt(i)).Role == UnitRole.Brave)
                {
                    type = i;
                    break;
                }
            }

            return new SelectByQueryCommand(type, (int)FollowerBucket.Idle, 0, add ? SelectionMode.Add : SelectionMode.Replace);
        }
    }
}
