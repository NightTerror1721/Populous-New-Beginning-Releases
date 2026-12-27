using System;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// People heal on their own (run before each person's state): once every <see cref="CombatRules.HealEveryTurns"/> turns, a
    /// living person on its feet below its full health gains its type's <see cref="UnitCombat.HealAmount"/> (not capped, as the
    /// original: it can end a little above), and is marked <see cref="UnitData.Weak"/> while its health is at or below full /
    /// <see cref="CombatRules.LowHealthDivisor"/>.
    /// </summary>
    public sealed class UnitHealingSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "units.healing";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public UnitHealingSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            CombatRules rules = _world.Definitions.Source.Behaviour.Combat;
            int every = rules.HealEveryTurns;
            int divisor = rules.LowHealthDivisor;
            if (context.Tick % ticksPerTurn != 0 || (context.Tick / ticksPerTurn) % every != 0)
            {
                return;
            }

            EntityPool<UnitData> units = _world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                // only on its feet and alive; then types with the heal flag.
                if (unit.Life != UnitLife.Alive || unit.Health <= 0 || unit.Movement.IsOffFeet)
                {
                    continue;
                }

                int heal = _world.Definitions.Unit(unit.Definition).Combat.HealAmount;
                if (heal <= 0)
                {
                    continue;
                }

                int max = unit.MaxHealth;
                if (unit.Health < max)
                {
                    unit.Health += heal;
                }

                bool weak = divisor > 0 && unit.Health <= max / divisor;
                if (weak != unit.Weak)
                {
                    unit.Weak = weak;
                    _world.Events?.Emit(Events.EffectEvents.WeakEvent(context.Tick, units.IdAt(slot), weak));
                }
            }
        }
    }
}
