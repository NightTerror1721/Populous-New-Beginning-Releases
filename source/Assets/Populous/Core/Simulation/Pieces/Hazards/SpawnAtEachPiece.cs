using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary><c>spawn-at-each</c>: spawns <c>effect</c> at each selected thing, owned by the effect's owner (the whirlwind's
    /// simple blast on every vehicle in its cell).</summary>
    internal sealed class SpawnAtEachPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("spawn-at-each", PieceFamily.Action, "Spawns an effect at each selected thing.", 0,
            PieceParam.Selector("targets"), PieceParam.Effect("effect"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            List<EntityId> things = c.Services.Scratch;
            things.Clear();
            int count = c.Services.Select(c.Arg(0), ref c);
            for (int i = 0; i < count; i++)
            {
                things.Add(c.Services.Selection[i]);
            }

            int spawned = 0;
            foreach (EntityId thing in things)
            {
                WorldCoord at = c.Services.PositionOf(thing, c.Position);
                var spawn = new EffectSpawn { Owner = c.Owner, Target = at, Origin = c.Position, TargetEntity = thing, Source = c.Effect, Beneficiary = c.Beneficiary };
                spawned += c.Services.Spawner.Spawn(c.Arg(1), in spawn).IsNone ? 0 : 1;
            }

            things.Clear();
            return spawned > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
