using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// <c>buildings.damage</c>: on each building's own turn, the damage meter falls and costs a unit of wood at the limit
    /// (<c>building.damaged</c>; no wood left → collapse), the repair delay counts down while above 1, and a collapsing
    /// building counts down to its removal (<see cref="BuildingDamage.Destroy"/>). Dismantling is the braves' work
    /// (<see cref="Behaviours.Activities.DismantleActivity"/>), not this system's. Runs before the entity release.
    /// </summary>
    public sealed class BuildingDamageSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "buildings.damage";

        /// <summary>The cue of the smoke a damaged building gives off (effect model 76).</summary>
        public const string DamageSmokeCue = "bldg-damaged-smoke";

        /// <summary>A building under attack may creak on every this many of its own turns (in the original: own turn &amp; 3 ==
        /// 0).</summary>
        public const int CreakEveryTurns = 4;

        /// <summary>… one time in this many (in the original: rand &amp; 3 == 0).</summary>
        public const int CreakOneIn = 4;


        private readonly World _world;

        /// <summary>
        /// <paramref name="tribe"/> was defeated: each of its buildings' meter starts at its limit − (index &amp; 15) ×
        /// <c>economy.damage.defeatedSpread</c>; from then on the meter climbs every turn until the buildings lose all their
        /// wood.
        /// </summary>
        public static void StartDefeatDecay(World world, TribeId tribe)
        {
            int spread = world.Definitions.Source.Economy.Damage.DefeatedSpread;
            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref BuildingData building = ref buildings.AtSlot(slot);
                if (building.Owner == tribe && (building.Phase == BuildingPhase.Active || building.Phase == BuildingPhase.Construction))
                {
                    int limit = world.Definitions.Building(building.Definition).Definition.DamageLimit;
                    building.DamageMeter = Math.Max(0, limit - ((slot & 0xf) * spread));
                }
            }
        }

        /// <summary>The system for <paramref name="world"/>.</summary>
        public BuildingDamageSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            DamageRules rules = _world.Definitions.Source.Economy.Damage;
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = buildings.IdAt(slot);
                if (buildings.IsDestroyRequested(id))
                {
                    continue;
                }

                ref BuildingData building = ref buildings.AtSlot(slot);
                if (!BuildingTurn.IsTurnTick(context.Tick, building.TurnSeed, ticksPerTurn))
                {
                    continue;
                }

                if (building.RepairDelay > 1 && building.Phase != BuildingPhase.Collapsing)
                {
                    building.RepairDelay--;
                }

                if (building.DoorBusyTurns > 0)
                {
                    building.DoorBusyTurns--;
                }

                if (building.AttackedTurns > 0)
                {
                    Creak(id, in building, BuildingTurn.Own(context.Tick, building.TurnSeed, ticksPerTurn), context);
                    building.AttackedTurns--;
                }

                switch (building.Phase)
                {
                    case BuildingPhase.Collapsing:
                        if (--building.CollapseTurns <= 0)
                        {
                            BuildingDamage.Destroy(_world, id, context.Tick, context.Events);
                        }

                        break;
                    case BuildingPhase.Active:
                    case BuildingPhase.Construction:
                        Meter(id, ref building, rules, BuildingTurn.Own(context.Tick, building.TurnSeed, ticksPerTurn), context);
                        break;
                }
            }
        }

        private static void Creak(EntityId id, in BuildingData building, long own, SimContext context)
        {
            if ((own & (CreakEveryTurns - 1)) != 0 || context.Events == null)
            {
                return;
            }

            ulong mix = unchecked(((ulong)own * 0x24a1UL) + ((ulong)id.Raw * 0x9e3779b1UL) + 0x24dfUL);
            mix ^= mix >> 13;
            if (((mix >> 7) & (CreakOneIn - 1)) == 0)
            {
                context.Events.Emit(BuildingEvents.Create(context.Tick, SimEventKinds.BuildingStressed, id, in building));
            }
        }

        private void Meter(EntityId id, ref BuildingData building, DamageRules rules, long own, SimContext context)
        {
            if (building.Doomed || _world.Tribes[building.Owner].Defeated)
            {
                building.DamageMeter += rules.DefeatedStep + _world.Rng.NextInt(rules.DefeatedRandom);
            }

            if (building.DamageMeter <= 0)
            {
                return;
            }

            if (own % Math.Max(1, rules.DecayEveryTurns) == 0)
            {
                building.DamageMeter--;
            }

            int limit = _world.Definitions.Building(building.Definition).Definition.DamageLimit;
            if (limit <= 0 || building.DamageMeter < limit)
            {
                return;
            }

            building.DamageMeter = 0;
            BuildingDamage.LoseWoodUnit(_world, id, own, context.Tick, context.Events);
        }
    }
}
