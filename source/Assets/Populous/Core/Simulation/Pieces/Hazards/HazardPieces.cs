using Populous.Core.Identity;
using Populous.Simulation.Behaviours.Activities;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>The pieces of the moving hazards and traps (plan F10.15): Whirlwind, Insect plague, Swamp.</summary>
    internal static class HazardPieces
    {
        public static void Register(PieceRegistry registry)
        {
            registry.Add(new DriftMover());
            registry.Add(new WanderMover());
            registry.Add(new LiftPiece());
            registry.Add(new LiftPilesPiece());
            registry.Add(new ShedWoodPiece());
            registry.Add(new EjectOccupantsPiece());
            registry.Add(new SpawnAtEachPiece());
            registry.Add(new LiftFliesPiece());
            registry.Add(new SpawnSwarmPiece());
            registry.Add(new SeekBuildingPiece());
            registry.Add(new VisitBuildingPiece());
            registry.Add(new MoveSwarmPiece());
            registry.Add(new ScatterPiece());
            registry.Add(new TreeDamagePiece());
            registry.Add(new RemoveSceneryPiece());
            registry.Add(new EndOnFailedGroundPiece());
            registry.Add(new MaybePiece());
            registry.Add(new LimitEffectsPiece());
            registry.Add(new DisturbFlyersPiece());
            registry.Add(new BreakFacesPiece());
            registry.Add(new ShakeHeadingPiece());
            registry.Add(new ReleaseUnitsPiece());
        }

        /// <summary>
        /// Sends a unit on the map into the original's RUN_AWAY state 26 (not away from the hazard; speed 110, 64 turns,
        /// deselected) through <see cref="FleeActivity"/>, with the <paramref name="cue"/> where it starts. Nothing for a unit
        /// inside or not harmable. Which units may run is the caller's choice (a selector: <c>scatter</c>'s <c>fleeing</c>
        /// keeps a whirlwind's people on its spiral).
        /// </summary>
        internal static void Flee(World world, EntityId unit, int cue, ref PieceContext c)
        {
            if (!world.Entities.Units.IsAlive(unit) || !world.Harm.IsHarmable(unit) || !world.Entities.Units.Get(unit).Inside.IsNone)
            {
                return;
            }

            FleeActivity.Begin(world, unit);
            if (world.Entities.Units.IsAlive(unit))
            {
                c.Services.Cue(c.Effect, cue, world.Entities.Units.Get(unit).Transform.Position);
            }
        }
    }
}
