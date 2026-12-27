using System;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary><c>limit-effects</c>: at most <c>max</c> live effects of this kind per owner; the oldest end (the swamp's 30).</summary>
    internal sealed class LimitEffectsPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("limit-effects", PieceFamily.Action, "Ends the owner's oldest effects of this kind over a cap.", 0,
            PieceParam.Int("max", 30, 1, 100000));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            EntityPool<EffectData> effects = world.Entities.Effects;
            if (!effects.IsAlive(c.Effect))
            {
                return StepOutcome.Continue;
            }

            DefinitionIndex kind = effects.Get(c.Effect).Definition;
            bool any = false;
            while (true)
            {
                int live = 0;
                int oldest = -1;
                int oldestAge = -1;
                for (int slot = 0; slot < effects.HighWater; slot++)
                {
                    if (!effects.IsAliveSlot(slot) || effects.IsDestroyRequested(effects.IdAt(slot)))
                    {
                        continue;
                    }

                    ref EffectData data = ref effects.AtSlot(slot);
                    if (data.Definition != kind || data.Owner != c.Owner || (data.Flags & EffectFlags.Ending) != 0)
                    {
                        continue;
                    }

                    live++;
                    if (effects.IdAt(slot) != c.Effect && data.AgeTurns > oldestAge)
                    {
                        oldestAge = data.AgeTurns;
                        oldest = slot;
                    }
                }

                if (live <= c.Arg(0) || oldest < 0)
                {
                    return any ? StepOutcome.Hit : StepOutcome.Continue;
                }

                c.Services.End(effects.IdAt(oldest));
                any = true;
            }
        }
    }
}
