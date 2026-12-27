using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>shake-heading</c> (the statue shaking the angel it holds): turns the selected units each run. Mode <c>grow</c> (phase
    /// 1): an amplitude from <c>start</c>, <c>grow</c> more on the turns the effect's age is a multiple of <c>growEvery</c>, at
    /// most <c>max</c>; heading = the heading of the first scenery of definition <c>scenery</c> in the target's cell +
    /// <c>offset</c> + rand % amplitude − amplitude / 2 (nothing without that scenery). A flying hunter turns its body
    /// (<c>FlyingHunters.SetHeading</c>). A hit when a unit turned. State: amplitude, started.
    /// </summary>
    internal sealed class ShakeHeadingPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("shake-heading", PieceFamily.Action,
            "Shakes the heading of the selected units.", 2,
            PieceParam.Selector("targets"), PieceParam.Choice("mode", "grow", "swing"), PieceParam.Definition("scenery", "scenery", false),
            PieceParam.Int("offset", 1024, 0, 2047), PieceParam.Int("start", 5, 1, 2048), PieceParam.Int("grow", 3, 0, 2048),
            PieceParam.Int("growEvery", 2, 1, 1000), PieceParam.Int("max", 170, 1, 2048), PieceParam.Int("swing", 22, 0, 1024));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            int heading;
            if (c.Arg(1) == 1)
            {
                heading = (c.Age & 1) == 0 ? -c.Arg(8) : c.Arg(8);
            }
            else
            {
                if (c.State[1] == 0)
                {
                    c.State[1] = 1;
                    c.State[0] = c.Arg(4);
                }

                if (c.Age % c.Arg(6) == 0)
                {
                    c.State[0] += c.Arg(5);
                }

                c.State[0] = System.Math.Max(1, System.Math.Min(c.Arg(7), c.State[0]));
                EntityId scenery = c.Arg(2) < 0 ? EntityId.None : SceneryQuery.FirstInCell(world.Entities, DefinitionIndex.FromInt(c.Arg(2)), c.Target);
                if (scenery.IsNone)
                {
                    return StepOutcome.Continue;
                }

                heading = world.Entities.Scenery.Get(scenery).Transform.Heading.Steps + c.Arg(3) + c.NextInt(c.State[0]) - (c.State[0] / 2);
            }

            heading &= Angle.StepMask;
            int count = c.Services.Select(c.Arg(0), ref c);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                EntityId unit = c.Services.Selection[i];
                if (unit.Kind != EntityKind.Unit || !world.Entities.Units.IsAlive(unit))
                {
                    continue;
                }

                if (!world.Hunters.SetHeading(unit, heading))
                {
                    ref UnitData data = ref world.Entities.Units.Get(unit);
                    world.Entities.MoveUnit(unit, data.Transform.Position, data.Transform.Altitude, Angle.FromSteps(heading), world.Tick);
                }

                any = true;
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
