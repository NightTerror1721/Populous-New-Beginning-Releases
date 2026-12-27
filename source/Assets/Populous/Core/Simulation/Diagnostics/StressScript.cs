using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Debug;
using Populous.Simulation.Commands.Orders;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// The orders of a benchmark match (plan F18.1 P0), as ordinary commands so the run is a replay: the same scenario,
    /// timeline and seed always submit the same commands at the same ticks. At the start of each phase every tribe orders
    /// its living people in groups of <see cref="GroupSize"/>: March sends them half-way to the next allied village,
    /// Terrain brings them home while the land changes under the villages every tick, Effects drops an insect plague on
    /// every village and volcanoes in the no-man's land, Battle sends everyone against the facing enemy village.
    /// </summary>
    public sealed class StressScript
    {
        /// <summary>People per order (a group shares its route).</summary>
        public const int GroupSize = 100;

        /// <summary>Land changes per tick during <see cref="StressPhase.Terrain"/>.</summary>
        public const int LandChangesPerTick = 4;

        /// <summary>Volcanoes during <see cref="StressPhase.Effects"/>.</summary>
        public const int Volcanoes = 2;

        /// <summary>Id of the swarm effect.</summary>
        public const string PlagueEffect = "insect-plague";

        /// <summary>Id of the volcano effect.</summary>
        public const string VolcanoEffect = "volcano";

        private readonly StressScenario _scenario;
        private readonly StressTimeline _timeline;
        private readonly int _plague;
        private readonly int _volcano;
        private readonly EntityId[] _group = new EntityId[GroupSize];
        private EntityId[] _people = new EntityId[256];

        /// <summary>
        /// The script of <paramref name="scenario"/> on <paramref name="timeline"/>; <paramref name="plagueEffect"/> and
        /// <paramref name="volcanoEffect"/> are the content's indexes of <see cref="PlagueEffect"/> and
        /// <see cref="VolcanoEffect"/> (−1 leaves that effect out).
        /// </summary>
        public StressScript(StressScenario scenario, StressTimeline timeline, int plagueEffect, int volcanoEffect)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
            _plague = plagueEffect;
            _volcano = volcanoEffect;
        }

        /// <summary>Commands submitted so far.</summary>
        public int Submitted { get; private set; }

        /// <summary>Commands the sink refused so far.</summary>
        public int Refused { get; private set; }

        /// <summary>Submits the commands of <paramref name="tick"/> (call once per tick, before stepping it).</summary>
        public void SubmitFor(long tick, CommandSink sink, IWorldView view)
        {
            if (sink == null)
            {
                throw new ArgumentNullException(nameof(sink));
            }

            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            if (tick == _timeline.StartOf(StressPhase.March))
            {
                MoveAll(sink, view, tick, true);
            }
            else if (tick == _timeline.StartOf(StressPhase.Terrain))
            {
                MoveAll(sink, view, tick, false);
            }
            else if (tick == _timeline.StartOf(StressPhase.Effects))
            {
                Effects(sink, view, tick);
            }
            else if (tick == _timeline.StartOf(StressPhase.Battle))
            {
                AttackAll(sink, view, tick);
            }

            if (_timeline.PhaseAt(tick) == StressPhase.Terrain && tick < _timeline.EndOf(StressPhase.Terrain))
            {
                ChangeLand(sink, tick);
            }
        }

        // March: half-way to the next village of the same side (plus a spread per group); back home otherwise.
        private void MoveAll(CommandSink sink, IWorldView view, long tick, bool outwards)
        {
            StressSpec spec = _scenario.Spec;
            int side = (int)spec.Size;
            int west = (spec.Tribes + 1) / 2;
            for (int i = 0; i < spec.Tribes; i++)
            {
                CellCoord home = _scenario.VillageOf(i);
                int count = _scenario.IsWest(i) ? west : spec.Tribes - west;
                int shift = outwards ? side / (2 * count) : 0;
                int people = Collect(view, StressScenario.TribeAt(i));
                var origin = new CommandOrigin(StressScenario.TribeAt(i), CommandSource.Computer);
                for (int first = 0, g = 0; first < people; first += GroupSize, g++)
                {
                    int n = Math.Min(GroupSize, people - first);
                    Array.Copy(_people, first, _group, 0, n);
                    int spread = (g % 5) - 2;
                    var goal = new CellCoord(Wrap(home.X + spread, side), Wrap(home.Z + shift + ((g / 5) % 5) - 2, side));
                    Count(sink.SubmitAt(MoveCommand.ForUnits(StressScenario.CentreOf(goal), _group, n), origin, tick));
                }
            }
        }

        private void AttackAll(CommandSink sink, IWorldView view, long tick)
        {
            int radius = Math.Min(AttackHandler.MaxRadiusCells, _scenario.VillageHalfWidth + 4);
            for (int i = 0; i < _scenario.Spec.Tribes; i++)
            {
                WorldCoord target = StressScenario.CentreOf(_scenario.VillageOf(_scenario.EnemyOf(i)));
                int people = Collect(view, StressScenario.TribeAt(i));
                var origin = new CommandOrigin(StressScenario.TribeAt(i), CommandSource.Computer);
                for (int first = 0; first < people; first += GroupSize)
                {
                    int n = Math.Min(GroupSize, people - first);
                    Array.Copy(_people, first, _group, 0, n);
                    Count(sink.SubmitAt(AttackCommand.ForUnits(EntityId.None, target, radius, _group, n), origin, tick));
                }
            }
        }

        // A plague from each tribe on its enemy's village; volcanoes on the middle line between the fronts.
        private void Effects(CommandSink sink, IWorldView view, long tick)
        {
            StressSpec spec = _scenario.Spec;
            int side = (int)spec.Size;
            for (int i = 0; i < spec.Tribes && _plague >= 0; i++)
            {
                var origin = new CommandOrigin(StressScenario.TribeAt(i), CommandSource.Computer);
                WorldCoord at = StressScenario.CentreOf(_scenario.VillageOf(_scenario.EnemyOf(i)));
                Count(sink.SubmitAt(new DebugEffectCommand(_plague, false, at), origin, tick));
            }

            for (int v = 0; v < Volcanoes && _volcano >= 0; v++)
            {
                var origin = new CommandOrigin(StressScenario.TribeAt(v % spec.Tribes), CommandSource.Computer);
                var cell = new CellCoord(side / 2, ((2 * v) + 1) * side / (2 * Volcanoes));
                Count(sink.SubmitAt(new DebugEffectCommand(_volcano, false, StressScenario.CentreOf(cell)), origin, tick));
            }
        }

        // LandChangesPerTick cells inside random villages go up or down by 16 … 128.
        private void ChangeLand(CommandSink sink, long tick)
        {
            StressSpec spec = _scenario.Spec;
            int side = (int)spec.Size;
            int width = (2 * _scenario.VillageHalfWidth) + 1;
            for (int c = 0; c < LandChangesPerTick; c++)
            {
                ulong roll = StressScenario.Mix(spec.Seed ^ StressScenario.Mix(((ulong)tick << 8) | (uint)c));
                int tribe = (int)(roll % (ulong)spec.Tribes);
                CellCoord home = _scenario.VillageOf(tribe);
                int x = Wrap(home.X - _scenario.VillageHalfWidth + (int)((roll >> 8) % (ulong)width), side);
                int z = Wrap(home.Z - _scenario.VillageHalfWidth + (int)((roll >> 24) % (ulong)width), side);
                int amount = 16 + (int)((roll >> 40) % 113);
                amount = ((tick + c) & 1) == 0 ? amount : -amount;
                var origin = new CommandOrigin(StressScenario.TribeAt(tribe), CommandSource.Computer);
                Count(sink.SubmitAt(new DebugRaiseLandCommand(x, z, amount), origin, tick));
            }
        }

        // The living people of `tribe`, in slot order, into _people; returns how many.
        private int Collect(IWorldView view, TribeId tribe)
        {
            EntityPoolView<UnitData> units = view.Entities.Units;
            if (_people.Length < units.HighWater)
            {
                _people = new EntityId[units.HighWater];
            }

            int count = 0;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner == tribe && unit.Life == UnitLife.Alive && unit.Inside.IsNone)
                {
                    _people[count++] = units.IdAt(slot);
                }
            }

            return count;
        }

        private void Count(bool submitted)
        {
            if (submitted)
            {
                Submitted++;
            }
            else
            {
                Refused++;
            }
        }

        private static int Wrap(int value, int side) => ((value % side) + side) % side;
    }
}
