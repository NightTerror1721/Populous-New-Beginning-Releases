using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Buildings;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces.Hazards
{
    /// <summary>
    /// <c>visit-building</c> (the insect plague at a building, sub-states 0 … 9): the effect goes to its target building
    /// (chosen by <c>seek-building</c>) with its swarm (<c>spawn-swarm</c>). The turn a new target appears it only takes note;
    /// then one turn, then the door; it flies there at <c>speed</c> (<c>height</c> over the ground) until within <c>arrive</c>
    /// of it on both axes; then every fly goes to the door and in to the building's inside point (<c>move-swarm</c> flies them)
    /// and the effect holds still; once all flies are in, the <c>arrived</c> actions run with the building as target entity
    /// (the plague's <c>eject-occupants</c>: 6 run out with 100 damage); <c>holdTurns</c> later the flies come out (new dots
    /// within ±<c>spread</c>); once all are out they take new velocities (0 … <c>flyVelocity</c> − 1) and the effect drops the
    /// target and roams again. Its move: none while held (sub-states 3 … 8); along its heading on sub-state 0; towards the door
    /// after. State: sub-state, counter, the target seen (2 words), door x z.
    /// </summary>
    internal sealed class VisitBuildingPiece : IActionPiece
    {
        private const int Sub = 0;
        private const int Counter = 1;
        private const int SeenLow = 2;
        private const int SeenHigh = 3;
        private const int DoorX = 4;
        private const int DoorZ = 5;

        /// <summary>The piece's declaration.</summary>
        public PieceSchema Schema { get; } = new PieceSchema("visit-building", PieceFamily.Action, "Takes the effect and its swarm into its target building.",
            DoorZ + 1, PieceParam.Int("speed", 80, 0, 8192), PieceParam.Int("height", 200, 0, 8192), PieceParam.Int("arrive", 0x70, 0, 65536),
            PieceParam.Int("holdTurns", 4, 0, 10000), PieceParam.Int("spread", 0x100, 0, 65536), PieceParam.Int("flyVelocity", 0x80, 1, 4096),
            PieceParam.Actions("arrived", false));

        /// <summary>One turn of the visit; a hit the turn the <c>arrived</c> actions run.</summary>
        public StepOutcome Run(ref PieceContext c)
        {
            World world = c.Services.World;
            if (!world.Entities.Effects.IsAlive(c.Effect))
            {
                return StepOutcome.Continue;
            }

            EntityId building = c.TargetEntity;
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building))
            {
                Forget(ref c);
                return StepOutcome.Continue;
            }

            if (Seen(ref c) != building.Raw)
            {
                // Chosen this turn (sub-state 0): the visit starts next turn.
                Forget(ref c);
                c.State[SeenLow] = unchecked((int)(uint)building.Raw);
                c.State[SeenHigh] = (int)(building.Raw >> 32);
                return StepOutcome.Continue;
            }

            InsectSwarm swarm = world.Swarms.Of(c.Effect);
            return Visit(world, swarm, building, ref c);
        }

        private static ulong Seen(ref PieceContext c) => (uint)c.State[SeenLow] | ((ulong)(uint)c.State[SeenHigh] << 32);

        private static void Forget(ref PieceContext c)
        {
            c.State[Sub] = 0;
            c.State[SeenLow] = 0;
            c.State[SeenHigh] = 0;
        }

        private StepOutcome Visit(World world, InsectSwarm swarm, EntityId building, ref PieceContext c)
        {
            StepOutcome outcome = StepOutcome.Continue;
            ref EffectData effect = ref world.Entities.Effects.Get(c.Effect);
            int sub = c.State[Sub];
            switch (sub)
            {
                case 0:
                    c.State[Sub] = 1;
                    break;
                case 1:
                {
                    ref BuildingData data = ref world.Entities.Buildings.Get(building);
                    WorldCoord door = BuildingPoints.Door(world.Definitions, world.Map.Metrics, in data);
                    c.State[DoorX] = door.UnitsX;
                    c.State[DoorZ] = door.UnitsZ;
                    if (swarm != null)
                    {
                        swarm.DoorX = door.UnitsX;
                        swarm.DoorZ = door.UnitsZ;
                    }

                    c.State[Sub] = 2;
                    break;
                }

                case 2:
                {
                    WorldOffset to = world.Map.Metrics.Offset(effect.Transform.Position, WorldCoord.FromUnits(c.State[DoorX], c.State[DoorZ]));
                    if (Math.Abs(to.RawX >> WorldCoord.SubUnitBits) < c.Arg(2) && Math.Abs(to.RawZ >> WorldCoord.SubUnitBits) < c.Arg(2))
                    {
                        c.State[Sub] = 3;
                    }

                    break;
                }

                case 3:
                {
                    ref BuildingData data = ref world.Entities.Buildings.Get(building);
                    WorldCoord inside = BuildingPoints.Spawn(world.Definitions, world.Map.Metrics, in data);
                    if (swarm != null)
                    {
                        swarm.InsideX = inside.UnitsX;
                        swarm.InsideZ = inside.UnitsZ;
                        swarm.SendAll(InsectSwarm.GoingIn);
                    }

                    c.State[Sub] = 4;
                    break;
                }

                case 4:
                    if (swarm == null || swarm.AllInside())
                    {
                        c.State[Sub] = 5;
                    }

                    break;
                case 5:
                    if (c.Arg(6) >= 0)
                    {
                        PieceContext inner = c;
                        inner.TargetEntity = building;
                        c.Services.RunActions(c.Arg(6), ref inner);
                        c.Rng = inner.Rng;
                    }

                    c.State[Sub] = 6;
                    c.State[Counter] = c.Arg(3);
                    outcome = StepOutcome.Hit;
                    break;
                case 6:
                    if (--c.State[Counter] < 1)
                    {
                        c.State[Sub] = 7;
                    }

                    break;
                case 7:
                    if (swarm != null)
                    {
                        swarm.SendAll(InsectSwarm.Leaving);
                        for (int f = 0; f < swarm.Count; f++)
                        {
                            SwarmRolls.Dots(swarm, f, c.Arg(4), ref c);
                        }
                    }

                    c.State[Sub] = 8;
                    break;
                case 8:
                    if (swarm == null || swarm.NoneInside())
                    {
                        c.State[Sub] = 9;
                    }

                    break;
                default:
                    if (swarm != null)
                    {
                        for (int f = 0; f < swarm.Count; f++)
                        {
                            SwarmRolls.Velocity(swarm, f, c.Arg(5), ref c);
                        }
                    }

                    effect = ref world.Entities.Effects.Get(c.Effect);
                    effect.TargetEntity = EntityId.None;
                    Forget(ref c);
                    break;
            }

            if ((sub >= 3 && sub <= 8) || !world.Entities.Effects.IsAlive(c.Effect))
            {
                return outcome;
            }

            effect = ref world.Entities.Effects.Get(c.Effect);
            MapMetrics metrics = world.Map.Metrics;
            Angle heading = sub == 0
                ? effect.Transform.Heading
                : Angle.Atan2(metrics.Offset(effect.Transform.Position, WorldCoord.FromUnits(c.State[DoorX], c.State[DoorZ])));
            WorldCoord at = PieceMotion.Step(metrics, effect.Transform.Position, heading, c.Arg(0));
            int altitude = new TerrainSampler(world.Map).HeightAt(at) + c.Arg(1);
            world.Entities.MoveEffect(c.Effect, at, altitude, heading, world.Tick);
            return outcome;
        }
    }
}
