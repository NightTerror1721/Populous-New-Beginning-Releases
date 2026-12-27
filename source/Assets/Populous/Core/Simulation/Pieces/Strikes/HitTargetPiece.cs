using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>
    /// <c>hit-target</c>: the effect's target unit takes <c>amount</c> × its type's <c>blastPercent256</c> / 256 (in the
    /// original: the shot's own target, <c>SW_BLAST_DAMAGE_*</c>: 256, warrior 12, angel 25), when it stands in the cell of the
    /// effect's target point (<c>sameCell</c>). Its killer's tribe gets the type's kill credit. With <c>answer</c> a ranged
    /// unit hit this way marks the effect's source to shoot back at when it lands (<see cref="Combat.ReturnFire"/>). A flying
    /// hunter (the Angel of Death) takes the hit its own way (<c>FlyingHunters.OnShot</c>, and it may turn on the shooter). A
    /// rider of a type with <c>blastInVehicleOfMax256</c> takes that share of its max health instead (a shaman in a vehicle:
    /// half).
    /// </summary>
    internal sealed class HitTargetPiece : IActionPiece
    {
        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("hit-target", PieceFamily.Action,
            "Damages the effect's target unit by its type's blast share.", 0,
            PieceParam.Int("amount", 0, 0, int.MaxValue, true), PieceParam.Bool("sameCell", true), PieceParam.Definition("death", "deaths", false),
            PieceParam.Bool("answer", true));

        /// <inheritdoc />
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            EntityId target = c.TargetEntity;
            if (target.Kind != EntityKind.Unit || !c.Services.Harm.IsHarmable(target))
            {
                return StepOutcome.Continue;
            }

            ref UnitData unit = ref world.Entities.Units.Get(target);
            if (unit.Life != UnitLife.Alive || unit.Health <= 0
                || (c.Arg(1) != 0 && !world.Map.Metrics.CellOf(unit.Transform.Position).Equals(world.Map.Metrics.CellOf(c.Target))))
            {
                return StepOutcome.Continue;
            }

            EntityId by = c.Source.IsNone ? c.Effect : c.Source;
            if (world.Hunters.OnShot(target, by, c.Arg(0)))
            {
                return StepOutcome.Hit; // a flying hunter takes its own share and may turn on the shooter
            }

            UnitCombat combat = world.Definitions.Unit(unit.Definition).Combat;
            // A rider whose type says so takes a share of its max health instead (in the original: a shaman in a vehicle,
            // SH_IN_V% 128).
            int amount = unit.InVehicle && combat.BlastInVehicleOfMax256 > 0
                ? (int)(((long)unit.MaxHealth * combat.BlastInVehicleOfMax256) >> 8)
                : (int)(((long)c.Arg(0) * combat.BlastPercent256) >> 8);
            bool hit = c.Services.Harm.Damage(target, amount, new DamageSource(c.Owner, by, c.Arg(2)));
            ref UnitData after = ref world.Entities.Units.Get(target);
            bool dead = !c.Services.Harm.IsHarmable(target) || after.Life != UnitLife.Alive || after.Health <= 0;
            if (hit && dead && !c.Owner.IsNeutral)
            {
                world.CombatStats.Killed(c.Owner, combat.KillCredit);
            }
            else if (hit && c.Arg(3) != 0 && !c.Source.IsNone)
            {
                Combat.ReturnFire.Mark(world, target, c.Source);
            }

            return hit ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }
}
