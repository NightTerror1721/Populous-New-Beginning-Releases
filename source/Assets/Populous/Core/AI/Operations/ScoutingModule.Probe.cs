using System;
using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.Roster;
using Populous.AI.Strategy;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The probe: with no hostile base known after <c>firstAttackAfter</c>, and the strategist not holding at home, a band of
    /// soldiers tours the home land mass in force, whatever the danger, until it finds one or nothing is left to see.
    /// </summary>
    public sealed partial class ScoutingModule
    {
        /// <summary>Soldiers in a probe band.</summary>
        public const int ProbeBand = 4;

        /// <summary>Fewest free soldiers a probe band leaves with.</summary>
        public const int ProbeMin = 2;

        /// <summary>After a probe that failed the next waits this long, in ticks (1 min).</summary>
        public const int ProbeRetryTicks = 2880;

        private const int AnyDanger = int.MaxValue;

        private readonly EntityId[] _band = new EntityId[ProbeBand];
        private AiTaskId _probe;
        private long _probeFailedTick; // -ProbeRetryTicks at the match rate (constructor)

        private void Probe(in AiContext context, BaseLayout layout)
        {
            if (context.Tasks.IsLive(_probe) || context.Tick - _probeFailedTick < context.Clock.Ticks(ProbeRetryTicks)
                || context.Tick < context.Parameters.Get(_ai.MilitaryParameters.FirstAttackAfter)
                || KnowsABase(context) || HoldsAtHome())
            {
                return;
            }

            int count = 0;
            while (count < ProbeBand && TryIdleSoldier(context, layout, count, out EntityId soldier))
            {
                _band[count++] = soldier;
            }

            if (count >= ProbeMin
                && ExplorationTargets.TryOnLand(
                    context, _explored, HomeLand.Mass(context, layout), layout.Centre, AnyDanger, OtherTargets(context, default), out WorldCoord target)
                && TryTour(context, target, TribeId.Neutral, EntityId.None, _band.AsSpan(0, count), out AiTaskId task))
            {
                _probe = task;
            }
        }

        private bool HoldsAtHome()
        {
            StrategyState strategy = _ai.StrategyState;
            return strategy.Active && (strategy.Posture == Posture.Defend || strategy.Posture == Posture.Turtle);
        }

        // A free warrior or firewarrior at home, outside or resting in an own hut, not yet in _band.
        private bool TryIdleSoldier(in AiContext context, BaseLayout layout, int picked, out EntityId found)
        {
            MapMetrics metrics = context.View.Map.Metrics;
            // Outside ones must be idle; resting ones come out whatever they had queued.
            UnitQuery query = new UnitQuery { Roles = UnitRoleMask.Soldiers, Resting = true, Busy = true, WoodCarriers = true };
            OwnUnits own = context.Units;
            for (int i = 0; i < own.Count; i++)
            {
                ref readonly OwnUnit unit = ref own.At(i);
                if (own.Matches(i, in query, context.Claims) && (unit.Place == OwnUnitPlace.Resting || !unit.HasOrders) && !InBand(unit.Id, picked) && layout.IsWithin(metrics, unit.Position, layout.DefenceRadius))
                {
                    found = unit.Id;
                    return true;
                }
            }

            found = EntityId.None;
            return false;
        }

        private bool InBand(EntityId id, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_band[i] == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
