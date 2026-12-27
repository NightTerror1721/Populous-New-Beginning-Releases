using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Combat;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Loop;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// <c>training</c>: the building turns its occupants into people of its <see cref="BuildingDefinition.Trains"/> type. Σ =
    /// the <c>trainCost</c> of the occupants of other types (shamans, other untrainable types and ghosts never count); it works
    /// while Σ ≥ the produced type's <c>trainCost</c>. Its cost, recomputed every <c>economy.training.everyTurns</c> of the
    /// building or when 0, is band × mana × n / 256 (n = Σ / trainCost(produced); the band by how many of the produced type the
    /// tribe has, as an 8.8 fraction; the same mana for every tribe). Mana comes from <see cref="TrainingMana"/>; once it holds
    /// the cost, n people of the produced type and Σ − n × trainCost leftover braves come out (born inside and walking out by
    /// the door, like a hut's), each with the first occupant's queued orders, and the occupants they came from are removed; no
    /// mana comes back (the original gave it back to its computer only). A building not working puts out, every
    /// <c>everyTurns</c>, occupants of the produced type and those that cannot train.
    /// </summary>
    public sealed class TrainingWork : IBuildingWork
    {
        // Per building definition: the unit its training makes, or -1.
        private readonly int[] _produced;
        private readonly int _brave;
        private readonly EntityId[] _born;

        /// <summary>Training for <paramref name="definitions"/>' buildings.</summary>
        public TrainingWork(MatchDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _produced = new int[definitions.BuildingCount];
            int most = 1;
            for (int i = 0; i < _produced.Length; i++)
            {
                BuildingStats stats = definitions.Building(DefinitionIndex.FromInt(i));
                string unit = stats.Definition.Trains;
                _produced[i] = unit != null && definitions.TryFindUnit(unit, out DefinitionIndex index) ? index.Value : -1;
                most = Math.Max(most, stats.Room);
            }

            _brave = -1;
            for (int u = 0; u < definitions.UnitCount && _brave < 0; u++)
            {
                if (definitions.Unit(DefinitionIndex.FromInt(u)).Role == UnitRole.Brave)
                {
                    _brave = u;
                }
            }

            // Σ trainCost of a full building of the costliest type: enough room for everyone who can come out.
            int maxCost = 1;
            for (int u = 0; u < definitions.UnitCount; u++)
            {
                maxCost = Math.Max(maxCost, definitions.Unit(DefinitionIndex.FromInt(u)).Combat.TrainCost);
            }

            _born = new EntityId[Math.Min(4096, most * maxCost)];
        }

        /// <inheritdoc />
        public string Name => "training";

        /// <inheritdoc />
        public bool KeepsOccupantsOut => false;

        /// <summary>The unit <paramref name="building"/>'s training makes, or false when it trains nobody.</summary>
        public bool TryProduced(DefinitionIndex building, out DefinitionIndex unit)
        {
            int value = building.Value < _produced.Length ? _produced[building.Value] : -1;
            unit = value >= 0 ? DefinitionIndex.FromInt(value) : default;
            return value >= 0;
        }

        /// <inheritdoc />
        public bool Turn(World world, EntityId id, ref BuildingData building, long own, SimContext context)
        {
            HutOccupancy.Prune(world, id.Index, id);
            if (!TryProduced(building.Definition, out DefinitionIndex produced))
            {
                return false;
            }

            TrainingRules rules = world.Definitions.Source.Economy.Training;
            int unitCost = Math.Max(1, world.Definitions.Unit(produced).Combat.TrainCost);
            int sum = Sum(world, id, produced);
            bool working = sum >= unitCost;
            if (working != building.TrainingWorking)
            {
                building.TrainingWorking = working;
                building.TrainingNeeded = 0;
                if (working)
                {
                    building.TrainingNeeded = Cost(world, building.Owner, produced, sum / unitCost);
                    context.Events?.Emit(CombatEvents.TrainingBegan(context.Tick, id, building.Owner, building.TrainingNeeded));
                }
            }

            if (!working)
            {
                if (BuildingTurn.Every(own, rules.EveryTurns))
                {
                    PutOutIdlers(world, id, produced, context);
                }

                return false;
            }

            bool fresh = BuildingTurn.Every(own, rules.EveryTurns) || building.TrainingNeeded == 0;
            if (fresh)
            {
                building.TrainingNeeded = Cost(world, building.Owner, produced, sum / unitCost);
            }

            if (building.TrainingProgress >= building.TrainingNeeded && !fresh)
            {
                // out only if the mana held still covers it.
                building.TrainingNeeded = Cost(world, building.Owner, produced, sum / unitCost);
            }

            if (building.TrainingProgress >= building.TrainingNeeded)
            {
                Finish(world, id, ref building, produced, sum, unitCost, context);
            }

            return false;
        }

        /// <summary>
        /// Mana that <paramref name="count"/> people of <paramref name="produced"/> cost <paramref name="tribe"/> now: band
        /// (8.8) × the type's mana × count / 256; 0 for a type without a mana row.
        /// </summary>
        public static int Cost(World world, TribeId tribe, DefinitionIndex produced, int count)
        {
            TrainingRules rules = world.Definitions.Source.Economy.Training;
            string id = world.Definitions.Unit(produced).Id;
            int mana = 0;
            IReadOnlyList<TrainingManaRow> rows = rules.Mana;
            for (int i = 0; i < rows.Count; i++) // not foreach: over the interface it boxes an enumerator every call
            {
                if (rows[i].Unit == id)
                {
                    mana = rows[i].Mana;
                    break;
                }
            }

            int band = HutGrowth.Fraction256(rules.PercentFor(world.Tribes.CountOf(tribe, produced)));
            return (int)Math.Min(int.MaxValue, (long)band * mana * Math.Max(0, count) >> 8);
        }

        // True when the occupant counts toward the training (its type is not the produced one and it can be trained).
        private static bool Counts(World world, in UnitData unit, DefinitionIndex produced) =>
            unit.Definition != produced && CanTrain(world, in unit);

        /// <summary>True when <paramref name="unit"/> can be trained at all (not an untrainable type such as the shaman, not a ghost).</summary>
        public static bool CanTrain(World world, in UnitData unit) =>
            !world.Definitions.Unit(unit.Definition).Combat.Has(CombatFlags.NotTrainable) && !unit.Statuses.Has(Statuses.StatusModifierKind.Ghost);

        private static int Sum(World world, EntityId building, DefinitionIndex produced)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
            int sum = 0;
            for (int i = 0; i < occupants.Length; i++)
            {
                ref readonly UnitData unit = ref units.ReadAtSlot(occupants[i].Index);
                if (Counts(world, in unit, produced))
                {
                    sum += world.Definitions.Unit(unit.Definition).Combat.TrainCost;
                }
            }

            return sum;
        }

        // Not working: occupants of the produced type and those that cannot train go out.
        private static void PutOutIdlers(World world, EntityId building, DefinitionIndex produced, SimContext context)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            for (int guard = 0; guard < world.Rosters.PerRun; guard++)
            {
                ReadOnlySpan<EntityId> occupants = world.Rosters.Of(building.Index, RosterKind.Occupants);
                EntityId leaving = EntityId.None;
                for (int i = 0; i < occupants.Length && leaving.IsNone; i++)
                {
                    ref readonly UnitData unit = ref units.ReadAtSlot(occupants[i].Index);
                    if (unit.Definition == produced || !CanTrain(world, in unit))
                    {
                        leaving = occupants[i];
                    }
                }

                if (leaving.IsNone)
                {
                    return;
                }

                HutOccupancy.Leave(world, leaving, context.Tick, context.Events);
            }
        }

        // The trained come out: all or none (a failed birth takes the others back; it tries again later).
        private void Finish(World world, EntityId id, ref BuildingData building, DefinitionIndex produced, int sum, int unitCost, SimContext context)
        {
            int trained = sum / unitCost;
            int braves = _brave >= 0 ? sum - (trained * unitCost) : 0;
            int total = Math.Min(_born.Length, trained + braves);
            WorldCoord spawn = Behaviours.Activities.EnterBuildingActivity.WalkInPoint(world, id);
            int altitude = new TerrainSampler(world.Map).HeightAt(spawn);
            for (int i = 0; i < total; i++)
            {
                DefinitionIndex type = i < trained ? produced : DefinitionIndex.FromInt(_brave);
                if (!world.Entities.TryCreateUnit(type, building.Owner, spawn, building.Transform.Heading, altitude, context.Tick, out _born[i]))
                {
                    for (int j = 0; j < i; j++)
                    {
                        world.Entities.RequestDestroy(_born[j]);
                    }

                    return;
                }
            }

            // Each new person: the first occupant's queued orders, the selection of the occupant it replaces.
            EntityPool<UnitData> units = world.Entities.Units;
            ReadOnlySpan<EntityId> occupants = world.Rosters.Of(id.Index, RosterKind.Occupants);
            EntityId first = EntityId.None;
            int from = 0;
            for (int i = 0; i < total; i++)
            {
                EntityId source = EntityId.None;
                while (from < occupants.Length && source.IsNone)
                {
                    EntityId candidate = occupants[from++];
                    if (Counts(world, in units.ReadAtSlot(candidate.Index), produced))
                    {
                        source = candidate;
                    }
                }

                first = first.IsNone ? source : first;
                ref UnitData born = ref units.Get(_born[i]);
                if (!source.IsNone)
                {
                    world.Selection.Inherit(in units.ReadAtSlot(source.Index), ref born);
                }

                CopyOrders(world, first, _born[i]);
                HutOccupancy.WalkOut(world, _born[i], id, context.Tick);
                context.Events?.Emit(CombatEvents.Trained(context.Tick, _born[i], id, source));
            }

            // The occupants they came from are removed (then deleted).
            for (int guard = 0; guard < world.Rosters.PerRun; guard++)
            {
                occupants = world.Rosters.Of(id.Index, RosterKind.Occupants);
                EntityId gone = EntityId.None;
                for (int i = 0; i < occupants.Length && gone.IsNone; i++)
                {
                    if (Counts(world, in units.ReadAtSlot(occupants[i].Index), produced))
                    {
                        gone = occupants[i];
                    }
                }

                if (gone.IsNone)
                {
                    break;
                }

                HutOccupancy.Leave(world, gone, context.Tick, context.Events);
                world.Entities.RequestDestroy(gone);
            }

            building.TrainingProgress = 0;
            building.TrainingNeeded = 0;
            building.TrainingWorking = false;
            context.Events?.Emit(CombatEvents.TrainingFinished(context.Tick, id, building.Owner, trained, braves));
        }

        private static void CopyOrders(World world, EntityId from, EntityId to)
        {
            if (from.IsNone)
            {
                return;
            }

            OrderQueues queues = world.OrderQueues;
            int count = queues.Count(from.Index);
            for (int i = 0; i < count; i++)
            {
                queues.Enqueue(to.Index, queues.At(from.Index, i));
            }

            queues.SetRepeating(to.Index, queues.IsRepeating(from.Index)); // a looping queue keeps looping (plan F13.8)
        }
    }
}
