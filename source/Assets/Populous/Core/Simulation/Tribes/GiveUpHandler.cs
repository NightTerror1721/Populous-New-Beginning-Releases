using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Statuses;
using Populous.Simulation.Units;

namespace Populous.Simulation.Tribes
{
    /// <summary>Handles <see cref="GiveUpCommand"/>.</summary>
    public sealed class GiveUpHandler : CommandHandler<GiveUpCommand>
    {
        /// <summary>Command name.</summary>
        public const string CommandName = "tribe.giveup";

        /// <summary>A tribe gave up (A = tribe raw).</summary>
        public static readonly SimEventKind GaveUp = new SimEventKind(652);

        /// <inheritdoc />
        public override string Name => CommandName;

        /// <inheritdoc />
        protected override CommandRejectReason Validate(in GiveUpCommand command, in CommandContext context)
        {
            if (!SelectionCommandFields.TryActingTribe(context, out TribeId tribe))
            {
                return CommandRejectReason.NotAllowed;
            }

            ref readonly TribeEconomyState state = ref context.World.Tribes[tribe];
            return state.Defeated || !state.InPlay ? CommandRejectReason.NotAllowed : CommandRejectReason.None;
        }

        /// <inheritdoc />
        protected override void Apply(in GiveUpCommand command, in CommandContext context)
        {
            TribeId tribe = context.Origin.Tribe;
            World world = context.World;
            world.Sites.SetEnabled(tribe, false); // no soul, no rebirth
            world.ShamanLife.DropRebirth(tribe);
            if (world.Tribes[tribe].GaveUp)
            {
                return; // once, for good
            }

            world.Tribes[tribe].GaveUp = true;
            LetGo(world, tribe, context.Tick);
            world.Events?.Emit(new SimEvent(context.Tick, GaveUp, tribe.Raw, 0, 0, 0));
        }

        // Every person of the tribe: out of its vehicle at once (not the shaman), ghosts gone, spies seen, people held by
        // hypnotism nearly free, an angel with little life left.
        private static void LetGo(World world, TribeId tribe, long tick)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            int last = units.HighWater;
            for (int slot = 0; slot < last; slot++)
            {
                if (!units.IsAliveSlot(slot) || units.AtSlot(slot).Owner != tribe || units.AtSlot(slot).Life != UnitLife.Alive)
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                UnitRole role = world.Definitions.Unit(units.AtSlot(slot).Definition).Role;
                if (role != UnitRole.Shaman)
                {
                    world.Crew.ThrowOut(world, id, tick, world.Events);
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Statuses.Has(StatusModifierKind.Ghost))
                {
                    world.Harm.Kill(id, new DamageSource(TribeId.Neutral, EntityId.None, -1));
                    continue;
                }

                if (role == UnitRole.AngelOfDeath)
                {
                    unit.Health = System.Math.Min(unit.Health, AngelHealthLeft + world.Rng.NextInt(RandomLeft));
                }

                world.Statuses.EndOverrideWithin(id, (HypnotisedCountLeft + world.Rng.NextInt(RandomLeft)) * TurnsPerCount);
                Combat.Disguise.Unmask(world, id);
            }
        }

        // rand & 63 more than 32 health for an angel and than 8 counts (of 8 turns) for a hypnotised person.
        private const int RandomLeft = 64;
        private const int AngelHealthLeft = 32;
        private const int HypnotisedCountLeft = 8;
        private const int TurnsPerCount = 8;
    }
}
