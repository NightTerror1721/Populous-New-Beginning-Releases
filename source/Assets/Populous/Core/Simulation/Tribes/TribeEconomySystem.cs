using System;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// <c>tribes.economy</c> (plan F9.3): right after the tick's commands, recounts every tribe's people, housing, plans and
    /// buildings from the entities (one pass, no allocation), once a turn runs the end check (<see cref="MatchEnd"/>: defeat, audit
    /// 2026-11-28 #15, and victory), and every economy.mana.everyTurns turns adds mana (F9.10, <see cref="ManaRates"/>).
    /// </summary>
    public sealed class TribeEconomySystem : ISimSystem
    {
        /// <summary>The system's name.</summary>
        public const string SystemName = "tribes.economy";

        private readonly World _world;
        private readonly ManaRates _mana;
        private readonly long[] _sums = new long[Populous.Core.Identity.TribeId.MaxTribes + 1];

        /// <summary>The economy system of <paramref name="world"/>.</summary>
        public TribeEconomySystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _mana = new ManaRates(world.Definitions, world.Definitions.Source.Economy.Mana);
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            bool turn = context.Tick % _world.ActivityTicksPerTurn == 0;
            if (turn)
            {
                _world.Tribes.DeliverMana(context.Tick / _world.ActivityTicksPerTurn);
            }

            _world.Tribes.Recount(_world.Entities);
            if (turn)
            {
                MatchEnd.Check(_world, context.Tick, context.Events);
            }

            // Mana every economy.mana.everyTurns game turns (the original's turn & 3, plan F9.10).
            long period = (long)_mana.Rules.EveryTurns * _world.ActivityTicksPerTurn;
            if (context.Tick % period == 0)
            {
                _mana.Update(_world.Tribes, _world.Entities, _world.OrderQueues, _sums);
            }
        }
    }
}
