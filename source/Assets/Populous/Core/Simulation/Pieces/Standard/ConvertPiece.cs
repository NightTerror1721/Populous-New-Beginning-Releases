using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Standard
{
    /// <summary>
    /// <c>convert</c>: the selected units join the acting tribe for good; with <c>becomes</c> each one of another type is
    /// replaced by a new unit of that type where it stood (in the original: a wild person becomes a brave), and with
    /// <c>goHome</c> the converted walk to their tribe's guard tower or site once they have waited
    /// (<c>behaviour.homecoming</c>).
    /// </summary>
    internal sealed class ConvertPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("convert", PieceFamily.Action, "The selected units join the tribe; with tribeCap only while it is below its maximum population, and below maxPeople when given.", 0,
            PieceParam.Selector("targets"), PieceParam.Choice("tribe", StandardPieces.Tribes), PieceParam.Int("maxPeople", 0, 0, 100000),
            PieceParam.Bool("renew"), PieceParam.Cue("cue", false), PieceParam.Definition("becomes", "units", false),
            PieceParam.Bool("goHome"), PieceParam.Bool("tribeCap"));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            TribeId tribe = StandardPieces.Tribe(ref c, c.Arg(1));
            World world = c.Services.World;
            c.Tribe = tribe;
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                if (!tribe.IsNeutral && !HasRoom(world, tribe, c.Arg(2), c.Arg(7) != 0))
                {
                    break;
                }

                EntityId unit = c.Services.Selection[i];
                if (unit.Kind != EntityKind.Unit)
                {
                    continue;
                }

                WorldCoord at = world.Entities.Units.Get(unit).Transform.Position;
                if (c.Services.Ownership.Convert(unit, tribe, c.Arg(5), c.Arg(6) != 0, out _))
                {
                    any = true;
                    c.Services.Cue(c.Effect, c.Arg(4), at);
                }
            }

            if (any && c.Arg(3) != 0 && world.Entities.Effects.IsAlive(c.Effect))
            {
                // A conversion renews the effect's life, so it goes on converting while wild people remain.
                world.Entities.Effects.Get(c.Effect).AgeTurns = 0;
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }

        // The tribe's own maximum when the piece keeps to it, as a preacher does: the spell of the 1.5 (the original's was a
        // fixed 200), not the site's wave (no maximum). And the piece's own when it has one.
        private static bool HasRoom(World world, TribeId tribe, int maxPeople, bool tribeCap) =>
            (!tribeCap || Combat.Preaching.HasRoom(world, tribe)) && (maxPeople <= 0 || world.Tribes[tribe].People < maxPeople);
    }
}
