using System;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// Counts down dying units once per turn, each on its own turn (audit finding C), and releases them when their death's
    /// turns are over (plan F10.5), or goes on to the death that follows (<see cref="Data.Definitions.DeathDefinition.Then"/>:
    /// the electrocuted), begun afloat when the body is in the water or wild (the soul). Units left lifeless while knocked off
    /// their feet die here once they have control back. Each turn a death may start an effect off land and drop the wood the
    /// body carried (the soul); at its end a wild soul may be born again (<see cref="WildRebirth"/>). The death event was
    /// raised when they died; their release raises <c>entity.destroyed</c>.
    /// </summary>
    public sealed class UnitDeathSystem : ISimSystem
    {
        /// <summary>System name.</summary>
        public const string SystemName = "units.death";

        private readonly World _world;

        /// <summary>The system of a world.</summary>
        public UnitDeathSystem(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <inheritdoc />
        public string Name => SystemName;

        /// <inheritdoc />
        public void Tick(SimContext context)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            EntityPool<UnitData> units = _world.Entities.Units;
            Pieces.PieceContent content = _world.Definitions.Content;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (!Behaviours.UnitTurn.IsTurnTick(context.Tick, unit.TurnSeed, ticksPerTurn) || units.IsDestroyRequested(units.IdAt(slot)))
                {
                    continue; // on its own turn only (finding C)
                }

                if (UnitHarm.IsDeathPending(in unit))
                {
                    // lifeless and back on its feet → state 3, where it is.
                    if (!unit.Movement.HasLostControl)
                    {
                        _world.Harm.KillPending(units.IdAt(slot));
                    }

                    continue;
                }

                if (unit.Life != UnitLife.Dying)
                {
                    continue;
                }

                int death = LifeMachine.DeathOf(in unit);
                int left = LifeMachine.CountDown(ref unit);
                if (death >= 0 && death < content.DeathTurns.Count)
                {
                    int delay = content.DeathPoseDelay[death];
                    if (delay > 0 && content.DeathTurns[death] - left == delay)
                    {
                        LifeMachine.StartDeathPose(ref unit, context.Tick); // ELECTRIC at sub-state 2, flying or not
                    }

                    Turn(units.IdAt(slot), ref unit, death, content);
                }

                if (left > 0)
                {
                    continue;
                }

                if (content.IsSoul(in unit))
                {
                    // The state-3 counter ran out → the soul, and a shaman's death counts.
                    _world.ShamanLife.OnBodyDone(units.IdAt(slot), unit.Owner);
                    unit = ref units.AtSlot(slot);
                }

                int then = death >= 0 && death < content.DeathThen.Count ? content.DeathThen[death] : -1;
                if (then >= 0)
                {
                    then = _world.Harm.Afloat(units.IdAt(slot), in unit, then);
                }

                if (then >= 0 && content.DeathTurns[then] > 0)
                {
                    bool wasSoul = content.IsSoul(in unit);
                    LifeMachine.Chain(ref unit, then, content.DeathTurns[then], context.Tick);
                    _world.Harm.BecameSoul(units.IdAt(slot), ref unit, !wasSoul);
                    if (content.DeathGround[then])
                    {
                        PutOnTheGround(units.IdAt(slot), ref unit);
                    }

                    continue;
                }

                if (death >= 0 && death < content.DeathReborn.Count && content.DeathReborn[death])
                {
                    WildRebirth.TryReborn(_world, in unit); // a wild soul comes back
                }

                _world.ShamanLife.OnBodyDone(units.IdAt(slot), unit.Owner);
                _world.Entities.RequestDestroy(units.IdAt(slot));
            }
        }

        // The corpse: y = the ground every turn, so a drowned body lies on the sea's surface.
        private void PutOnTheGround(Core.Identity.EntityId id, ref UnitData unit)
        {
            WorldCoord at = unit.Transform.Position;
            int ground = new Terrain.TerrainSampler(_world.Map).HeightAt(at);
            if (unit.Transform.Altitude != ground)
            {
                _world.Entities.MoveUnit(id, at, ground, unit.Transform.Heading, _world.Tick);
                unit = ref _world.Entities.Units.Get(id);
            }
        }

        // One turn of a death: its effect off land (the soul rising: SPLASH 0x41) and the wood the body carried, falling once risen
        // high enough (the soul: ground + 0x200, one pile a wood unit; the original's piles start at its height and fall).
        private void Turn(Core.Identity.EntityId id, ref UnitData unit, int death, Pieces.PieceContent content)
        {
            WorldCoord at = unit.Transform.Position;
            if (content.DeathGround[death])
            {
                PutOnTheGround(id, ref unit);
            }

            int effect = content.DeathWaterEffect[death];
            if (effect >= 0 && !Terrain.ShoreLand.IsLandAt(_world.Map, at))
            {
                _world.EffectServices.Spawner.Spawn(effect, new Effects.EffectSpawn { Owner = unit.Owner, Target = at });
            }

            int dropAt = content.DeathDropWood[death];
            int risen = content.DeathTurns[death] - unit.DyingTurns;
            if (dropAt > 0 && unit.CarriedWood > 0 && _world.Definitions.Source.Deaths[death].Rise * risen >= dropAt)
            {
                for (int i = 0; i < unit.CarriedWood; i++)
                {
                    Resources.Wood.DropPile(_world, at);
                }

                unit.CarriedWood = 0;
            }
        }
    }
}
