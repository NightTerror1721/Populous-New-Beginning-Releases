using Populous.Core.Identity;
using Populous.Simulation.Events;

namespace Populous.Simulation.Behaviours
{
    /// <summary>What a handler may use during one unit turn (plan F8.2). Built on the stack, no allocation.</summary>
    public readonly ref struct ActivityContext
    {
        /// <summary>The match state.</summary>
        public readonly World World;

        /// <summary>The unit.</summary>
        public readonly EntityId Id;

        /// <summary>The unit's slot in the units pool.</summary>
        public readonly int Slot;

        /// <summary>The tick being run.</summary>
        public readonly long Tick;

        /// <summary>Ticks per original turn.</summary>
        public readonly int TicksPerTurn;

        /// <summary>The unit's own turn number.</summary>
        public readonly long TurnIndex;

        /// <summary>Where events go (never null).</summary>
        public readonly ISimEventWriter Events;

        /// <summary>The tick's search budget.</summary>
        public readonly SearchBudget Budget;

        /// <summary>A context for the unit <paramref name="id"/> in <paramref name="slot"/>; a null writer drops events.</summary>
        public ActivityContext(World world, EntityId id, int slot, long tick, int ticksPerTurn, long turnIndex, ISimEventWriter events,
            SearchBudget budget)
        {
            World = world;
            Id = id;
            Slot = slot;
            Tick = tick;
            TicksPerTurn = ticksPerTurn;
            TurnIndex = turnIndex;
            Events = events ?? NullEventWriter.Instance;
            Budget = budget;
        }

        /// <summary>True every <paramref name="period"/> turns of this unit (a power of two), staggered by its seed.</summary>
        public bool Every(int period) => UnitTurn.Every(TurnIndex, period);

        /// <summary>The context of the live unit <paramref name="id"/> at <paramref name="tick"/>, outside its own turn (orders, release).</summary>
        public static ActivityContext For(World world, EntityId id, long tick, ISimEventWriter events)
        {
            int ticksPerTurn = world.ActivityTicksPerTurn;
            byte seed = world.Entities.Units.Get(id).TurnSeed;
            return new ActivityContext(world, id, id.Index, tick, ticksPerTurn, UnitTurn.TurnIndex(tick, seed, ticksPerTurn), events,
                world.SearchBudget);
        }
    }
}
