using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using Populous.Simulation.Pieces;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// Follower counts per tribe × follower type × <see cref="FollowerBucket"/> (plan F13.4, D11): one pass over the people,
    /// run at most once per tick and per area, read by the side panel, Lua and the AI. Follower types are the unit
    /// definitions that add to the growth count (brave … firewarrior; mods may add more), in definition order. Souls are no
    /// people (as <see cref="TribeEconomy.Recount"/>). <see cref="Version"/> changes only when a count changed. No allocation
    /// after construction.
    /// </summary>
    public sealed class FollowerCensus
    {
        /// <summary>Radius of the local counts around the player's view point (the original: 6,144 units).</summary>
        public const int LocalRadiusUnits = 6144;

        private const int Slots = TribeId.MaxTribes + 1;

        private readonly int[] _typeOfUnit;
        private readonly DefinitionIndex[] _types;
        private readonly int _buckets;
        private int[] _counts;
        private int[] _scratch;
        private long _tick = long.MinValue;
        private IFollowerArea _area;
        private int _areaVersion;

        /// <summary>A census for the units and vehicles of <paramref name="definitions"/>.</summary>
        public FollowerCensus(MatchDefinitions definitions)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            _typeOfUnit = new int[definitions.UnitCount];
            int types = 0;
            for (int u = 0; u < _typeOfUnit.Length; u++)
            {
                _typeOfUnit[u] = definitions.Unit(DefinitionIndex.FromInt(u)).PopulationWeight > 0 ? types++ : -1;
            }

            _types = new DefinitionIndex[types];
            for (int u = 0; u < _typeOfUnit.Length; u++)
            {
                if (_typeOfUnit[u] >= 0)
                {
                    _types[_typeOfUnit[u]] = DefinitionIndex.FromInt(u);
                }
            }

            _buckets = (int)FollowerBucket.FirstVehicle + definitions.VehicleCount;
            _counts = new int[Slots * Math.Max(1, types) * _buckets];
            _scratch = new int[_counts.Length];
        }

        /// <summary>Follower types (columns of the followers page).</summary>
        public int TypeCount => _types.Length;

        /// <summary>Buckets (rows): 4 + vehicle definitions.</summary>
        public int BucketCount => _buckets;

        /// <summary>Changes when any count changed.</summary>
        public int Version { get; private set; }

        /// <summary>The unit definition of follower type <paramref name="type"/>.</summary>
        public DefinitionIndex TypeAt(int type) => _types[type];

        /// <summary>The follower type of unit definition <paramref name="unit"/>; −1 when it is none (shaman, wild, creatures).</summary>
        public int TypeOf(DefinitionIndex unit) => unit.Value < _typeOfUnit.Length ? _typeOfUnit[unit.Value] : -1;

        /// <summary>The bucket of people in vehicles of definition <paramref name="vehicle"/>.</summary>
        public static int VehicleBucket(DefinitionIndex vehicle) => (int)FollowerBucket.FirstVehicle + vehicle.Value;

        /// <summary>People of <paramref name="tribe"/> and follower type <paramref name="type"/> in <paramref name="bucket"/>.</summary>
        public int Count(TribeId tribe, int type, int bucket) =>
            (uint)type < (uint)_types.Length && (uint)bucket < (uint)_buckets ? _counts[Index(tribe.Raw, type, bucket)] : 0;

        /// <summary>People of <paramref name="tribe"/> in <paramref name="bucket"/>, every type.</summary>
        public int Count(TribeId tribe, int bucket)
        {
            int sum = 0;
            for (int type = 0; type < _types.Length; type++)
            {
                sum += Count(tribe, type, bucket);
            }

            return sum;
        }

        /// <summary>
        /// Counts again unless already counted at <paramref name="tick"/> for the same <paramref name="area"/> at the same
        /// version (null = the whole world).
        /// </summary>
        public void Update(EntityRegistry entities, OrderQueues queues, long tick, IFollowerArea area = null)
        {
            if (entities == null)
            {
                throw new ArgumentNullException(nameof(entities));
            }

            if (tick == _tick && ReferenceEquals(area, _area) && (area == null || area.Version == _areaVersion))
            {
                return;
            }

            _tick = tick;
            _area = area;
            _areaVersion = area != null ? area.Version : 0;
            Array.Clear(_scratch, 0, _scratch.Length);
            MatchDefinitions definitions = entities.Definitions;
            PieceContent content = definitions.Content;
            EntityPool<UnitData> units = entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.ReadAtSlot(slot);
                int type = TypeOf(unit.Definition);
                if (type < 0 || (content != null && content.IsSoul(in unit))
                    || (area != null && !area.Contains(unit.Transform.Position)))
                {
                    continue;
                }

                int bucket = BucketOf(entities, in unit, queues != null && queues.Count(slot) > 0);
                if ((uint)bucket >= (uint)_buckets)
                {
                    continue;
                }

                int tribe = unit.Owner.Raw;
                _scratch[Index(tribe, type, bucket)]++;
                if (unit.Selected)
                {
                    _scratch[Index(tribe, type, (int)FollowerBucket.Selected)]++;
                }
            }

            if (!_scratch.AsSpan().SequenceEqual(_counts))
            {
                (_counts, _scratch) = (_scratch, _counts);
                Version++;
            }
        }

        /// <summary>
        /// The bucket of one person, −1 when its vehicle is gone (modernised): in a vehicle → that vehicle's bucket; inside a
        /// housing building → housed, inside another → busy; a preacher preaching → idle (as the original); an order → busy;
        /// else idle.
        /// </summary>
        public static int BucketOf(EntityRegistry entities, in UnitData unit, bool hasOrder)
        {
            if (unit.InVehicle)
            {
                if (!entities.Vehicles.IsAlive(unit.Inside))
                {
                    return -1;
                }

                return VehicleBucket(entities.Vehicles.Get(unit.Inside).Definition);
            }

            if (unit.InBuilding)
            {
                if (!entities.Buildings.IsAlive(unit.Inside))
                {
                    return (int)FollowerBucket.Busy;
                }

                ref readonly BuildingStats stats = ref entities.Definitions.Building(entities.Buildings.Get(unit.Inside).Definition);
                return stats.Has(BuildingRoles.Housing) ? (int)FollowerBucket.Housed : (int)FollowerBucket.Busy;
            }

            if (unit.Activity.Kind == ActivityKinds.Preach)
            {
                return (int)FollowerBucket.Idle;
            }

            return hasOrder ? (int)FollowerBucket.Busy : (int)FollowerBucket.Idle;
        }

        private int Index(int tribe, int type, int bucket) => (((tribe * _types.Length) + type) * _buckets) + bucket;
    }
}
