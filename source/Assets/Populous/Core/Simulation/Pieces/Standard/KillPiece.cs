using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>kill</c>: kills the selected units with a death (at most <c>max</c> a run; 0 = all), playing <c>cue</c> where each
    /// one was (<c>shamanCue</c> for a shaman when set: the swamp's 0x10 / 0xf). With <c>endAfter</c> above 0 the effect ends
    /// once this step has killed that many over its life (the swamp's SWAMP_NUM_PEOPLE 10); it counts in the step's state, so
    /// it is refused in an action list (whose state is fresh each run). With <c>ghostsUncounted</c> a ghost among them goes in
    /// its place in the order, silently: no cue, not counted for <c>max</c> or <c>endAfter</c>, not a hit (the swamp). State:
    /// kills so far.
    /// </summary>
    internal sealed class KillPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("kill", PieceFamily.Action, "Kills the selected units.", 1,
            PieceParam.Selector("targets"), PieceParam.Definition("death", "deaths", false), PieceParam.Int("max", 0, 0, int.MaxValue),
            PieceParam.Cue("cue", false), PieceParam.Cue("shamanCue", false), PieceParam.Int("endAfter", 0, 0, int.MaxValue).StepOnly(),
            PieceParam.Bool("ghostsUncounted", false));

        /// <summary>Kills the selected units; ends the effect at <c>endAfter</c> kills.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            int count = c.Services.Select(c.Arg(0), ref c);
            var source = new DamageSource(c.Owner, c.Effect, c.Arg(1));
            World world = c.Services.World;
            int killed = 0;
            for (int i = 0; i < count && (c.Arg(2) == 0 || killed < c.Arg(2)); i++)
            {
                EntityId unit = c.Services.Selection[i];
                if (unit.Kind != EntityKind.Unit)
                {
                    continue;
                }

                if (c.Arg(6) != 0 && world.Entities.Units.Get(unit).Statuses.Has(StatusModifierKind.Ghost))
                {
                    c.Services.Harm.Kill(unit, in source); // a ghost goes at once, uncounted
                    continue;
                }

                bool shaman = world.Definitions.Unit(world.Entities.Units.Get(unit).Definition).Role == UnitRole.Shaman;
                WorldCoord at = world.Entities.Units.Get(unit).Transform.Position;
                if (!c.Services.Harm.Kill(unit, in source))
                {
                    continue;
                }

                killed++;
                c.Services.Cue(c.Effect, shaman && c.Arg(4) >= 0 ? c.Arg(4) : c.Arg(3), at);
                if (c.Arg(5) > 0 && ++c.State[0] >= c.Arg(5))
                {
                    return StepOutcome.EndEffect;
                }
            }

            return killed > 0 ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
