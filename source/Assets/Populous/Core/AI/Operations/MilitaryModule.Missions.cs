using Populous.AI.Claims;
using Populous.AI.Roster;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The Military manager's missions (plan F15.8b, design module <c>military</c>, tasks Sabotage, Preach and SendAllTo):
    /// started on request (tactics F15.11b, scripts F15.18+), never on their own. Each takes free idle own units of its kind
    /// and gives them to a new task.
    /// </summary>
    public sealed partial class MilitaryModule
    {
        /// <summary>The task of the last mission started (for a tactic's Mission step), or none.</summary>
        public AiTaskId LastMission { get; private set; }

        /// <summary>
        /// Up to <paramref name="spies"/> free spies at home disguise as the owner of <paramref name="building"/> and sabotage it
        /// (<see cref="SabotageTaskHandler"/>). False when the building is not a standing enemy one, no spy is free or no task
        /// can start.
        /// </summary>
        public bool Sabotage(in AiContext context, EntityId building, int spies)
        {
            IWorldView view = context.View;
            if (building.Kind != EntityKind.Building || !view.Entities.Buildings.TryRead(building, out int slot))
            {
                return false;
            }

            ref readonly BuildingData data = ref view.Entities.Buildings.Read(slot);
            if (data.Owner == context.Tribe || data.Owner.IsNeutral || view.Relations.IsAllied(data.Owner, context.Tribe))
            {
                return false;
            }

            int count = CollectRole(context, UnitRole.Spy, spies, true);
            return count > 0 && StartMission(context, AiTaskKind.Sabotage, data.Owner, data.Transform.Position, building, false, count);
        }

        /// <summary>
        /// Up to <paramref name="preachers"/> free preachers at home preach at <paramref name="at"/> to the people of
        /// <paramref name="enemy"/> (<see cref="PreachTaskHandler"/>). False when none is free or no task can start.
        /// </summary>
        public bool Preach(in AiContext context, TribeId enemy, WorldCoord at, int preachers)
        {
            if (!context.View.Relations.AreEnemies(context.Tribe, enemy))
            {
                return false;
            }

            int count = CollectRole(context, UnitRole.Preacher, preachers, true);
            return count > 0 && StartMission(context, AiTaskKind.Preach, enemy, at, EntityId.None, false, count);
        }

        /// <summary>
        /// Every free own person but the shaman, wherever it is, goes to <paramref name="at"/> and attacks there
        /// (<paramref name="attack"/>) or just walks there (<see cref="SendAllToTaskHandler"/>): the last stand or a script's
        /// call. False when nobody is free or no task can start.
        /// </summary>
        public bool SendAllTo(in AiContext context, WorldCoord at, bool attack)
        {
            int count = CollectRole(context, UnitRole.Creature, _picked.Length, false);
            return count > 0 && StartMission(context, AiTaskKind.SendAllTo, TribeId.Neutral, at, EntityId.None, attack, count);
        }

        // Free idle own people outside into _picked: of `role` within the defence radius + pursueCells when `atHome`, else
        // (role Creature) every fighting kind and braves anywhere.
        private int CollectRole(in AiContext context, UnitRole role, int wanted, bool atHome)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            BaseLayout layout = _ai.Base;
            int reach = layout.DefenceRadius + context.Parameters.Get(_ai.OperationsParameters.PursueCells);
            wanted = System.Math.Min(wanted, _picked.Length);
            UnitRoleMask roles = UnitRoles.Of(role);
            if (role == UnitRole.Creature)
            {
                roles = UnitRoleMask.Fighters | UnitRoleMask.Brave | UnitRoleMask.Spy;
            }

            // Away from home the units' work does not matter (a mission by script); hut keepers always stay.
            UnitQuery query = new UnitQuery { Roles = roles, Resting = true, Busy = !atHome, WoodCarriers = true };
            OwnUnits own = context.Units;
            int count = 0;
            for (int i = 0; i < own.Count && count < wanted; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (own.Matches(i, in query, context.Claims) && (!atHome || layout.IsWithin(metrics, unit.Position, reach)))
                {
                    _picked[count++] = unit.Id;
                }
            }

            return count;
        }

        private bool StartMission(in AiContext context, AiTaskKind kind, TribeId enemy, WorldCoord at, EntityId target, bool engage, int count)
        {
            if (!context.Ai.TryCreateTask(kind, AiPriorityClass.Tactic, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask created = ref context.Tasks.Get(task);
            created.TargetTribe = enemy;
            created.EngageAround = engage;
            created.TargetPoint = at;
            created.TargetEntity = target;
            created.Timer = context.Tick;
            int claimed = 0;
            for (int i = 0; i < count; i++)
            {
                if (context.Claims.TryClaim(_picked[i], ClaimOwner.ForTask(task)))
                {
                    claimed++;
                }
            }

            if (claimed == 0)
            {
                context.Ai.CancelTask(task);
                return false;
            }

            LastMission = task;
            return true;
        }
    }
}
