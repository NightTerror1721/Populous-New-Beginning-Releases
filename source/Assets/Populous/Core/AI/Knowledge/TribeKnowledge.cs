using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;

namespace Populous.AI.Knowledge
{
    /// <summary>
    /// What one tribe knows (plan F15.3, design module <c>perception</c>): the facade every module asks. Its own people,
    /// buildings and vehicles always come from the shared census. Enemies follow the match's visibility rule: without fog
    /// (or with the <c>seeThroughFog</c> cheat) the tribe sees what a human sees, everything but invisible people and
    /// disguised spies; with fog only what its sight shows now plus <see cref="Memory"/>. Hashed with the AI (the memory).
    /// </summary>
    public sealed class TribeKnowledge : IStateHashable
    {
        private readonly AiShared _shared;

        /// <summary>The knowledge of <paramref name="tribe"/>.</summary>
        public TribeKnowledge(TribeId tribe, AiShared shared)
        {
            _shared = shared ?? throw new ArgumentNullException(nameof(shared));
            Tribe = tribe;
            Omniscient = !shared.Fog;
        }

        /// <summary>The tribe.</summary>
        public TribeId Tribe { get; }

        /// <summary>True when it knows every enemy entity a human could see (no fog, or the <c>seeThroughFog</c> cheat).</summary>
        public bool Omniscient { get; internal set; }

        /// <summary>Ticks a sighting is remembered under fog (Perception sets it from <c>memoryTicks</c>).</summary>
        public int MemoryTicks { get; internal set; } = 1;

        /// <summary>The tick its enemy view was last refreshed.</summary>
        public long RefreshedTick { get; internal set; } = long.MinValue;

        /// <summary>Remembered sightings (fog only).</summary>
        public EnemyMemory Memory { get; } = new EnemyMemory();

        private AiWorldCensus Census => _shared.Census;

        /// <summary>Its live people of unit definition <paramref name="unit"/>.</summary>
        public int CountOwn(int unit) => Census.Units(Tribe, unit);

        /// <summary>Its idle people of unit definition <paramref name="unit"/> (outside, no order).</summary>
        public int IdleOwn(int unit) => Census.Idle(Tribe, unit);

        /// <summary>Its buildings of <paramref name="building"/>: finished, plus plans and building sites when asked.</summary>
        public int CountOwnBuildings(int building, bool includeUnfinished = false) =>
            Census.BuildingsDone(Tribe, building) + (includeUnfinished ? Census.BuildingsUnfinished(Tribe, building) : 0);

        /// <summary>Its vehicles of <paramref name="vehicle"/>.</summary>
        public int CountOwnVehicles(int vehicle) => Census.Vehicles(Tribe, vehicle);

        /// <summary>Its totals (people, buildings, base centre, shaman).</summary>
        public ref readonly AiWorldCensus.TribeTotals Own => ref Census.Totals(Tribe);

        /// <summary>Whether it sees <paramref name="cell"/> now.</summary>
        public bool Sees(CellCoord cell) => Omniscient || (_shared.Visibility != null && _shared.Visibility.Sees(Tribe, cell));

        /// <summary>
        /// How many people <paramref name="enemy"/> has, as a human reads it off the tribes' counts whatever the fog (no
        /// invisible people, no disguised spies): a number only, never where they are.
        /// </summary>
        public int PeopleOf(TribeId enemy) => Census.Totals(enemy).PeopleShown;

        /// <summary>People of <paramref name="enemy"/> and <paramref name="unit"/> it knows of.</summary>
        public int CountKnownEnemy(TribeId enemy, int unit) =>
            Omniscient ? Census.UnitsShown(enemy, unit) : CountRemembered(enemy, EntityKind.Unit, unit);

        /// <summary>Buildings of <paramref name="enemy"/> and <paramref name="building"/> it knows of (finished or not).</summary>
        public int CountKnownEnemyBuildings(TribeId enemy, int building) =>
            Omniscient
                ? Census.BuildingsDone(enemy, building) + Census.BuildingsUnfinished(enemy, building)
                : CountRemembered(enemy, EntityKind.Building, building);

        /// <summary>The last time and place it saw <paramref name="id"/> (fog); without fog, where it is now if visible.</summary>
        public bool TryLastSeen(IWorldView view, EntityId id, out KnownEntity entity)
        {
            if (!Omniscient)
            {
                return Memory.TryGet(id, out entity);
            }

            entity = default;
            if (id.Kind == EntityKind.Unit && view.Entities.Units.TryRead(id, out int slot))
            {
                ref readonly UnitData unit = ref view.Entities.Units.Read(slot);
                if (unit.Owner != Tribe && (unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) || Disguise.IsShowing(in unit)))
                {
                    return false;
                }

                entity = new KnownEntity(id, unit.Owner, unit.Definition.Value, unit.Transform.Position, view.Tick);
                return true;
            }

            if (id.Kind == EntityKind.Building && view.Entities.Buildings.TryRead(id, out slot))
            {
                ref readonly BuildingData building = ref view.Entities.Buildings.Read(slot);
                entity = new KnownEntity(id, building.Owner, building.Definition.Value, building.Transform.Position, view.Tick);
                return true;
            }

            if (id.Kind == EntityKind.Vehicle && view.Entities.Vehicles.TryRead(id, out slot))
            {
                ref readonly VehicleData vehicle = ref view.Entities.Vehicles.Read(slot);
                entity = new KnownEntity(id, vehicle.Owner, vehicle.Definition.Value, vehicle.Transform.Position, view.Tick);
                return true;
            }

            return false;
        }

        /// <summary>Its estimate of <paramref name="enemy"/> (<paramref name="now"/> = the current tick).</summary>
        public EnemyEstimate Estimate(TribeId enemy, long now, MapMetrics metrics)
        {
            AiContentIndex content = _shared.Content;
            if (Omniscient)
            {
                ref readonly AiWorldCensus.TribeTotals totals = ref Census.Totals(enemy);
                int military = 0;
                for (int unit = 0; unit < content.UnitCount; unit++)
                {
                    if ((content.Unit(unit).Roles & AiRoles.Military) != 0 && !content.IsShaman(unit))
                    {
                        military += Census.UnitsShown(enemy, unit);
                    }
                }

                bool shaman = !totals.Shaman.IsNone && totals.ShamanShown;
                return new EnemyEstimate(enemy, totals.PeopleShown, military, totals.Buildings, totals.Buildings > 0, totals.BaseCentre,
                    shaman ? totals.Shaman : EntityId.None, shaman ? totals.ShamanPosition : default, shaman ? Census.Tick : long.MinValue, 100);
            }

            int people = 0;
            int soldiers = 0;
            int buildings = 0;
            long newest = long.MinValue;
            WorldCoord anchor = default;
            long sumX = 0;
            long sumZ = 0;
            EntityId shamanId = EntityId.None;
            WorldCoord shamanAt = default;
            long shamanTick = long.MinValue;
            for (int i = 0; i < Memory.Count; i++)
            {
                ref readonly KnownEntity entry = ref Memory.At(i);
                if (entry.Owner != enemy)
                {
                    continue;
                }

                newest = Math.Max(newest, entry.SeenTick);
                if (entry.Id.Kind == EntityKind.Unit)
                {
                    people++;
                    if (content.IsShaman(entry.Definition))
                    {
                        if (entry.SeenTick > shamanTick)
                        {
                            shamanId = entry.Id;
                            shamanAt = entry.Position;
                            shamanTick = entry.SeenTick;
                        }
                    }
                    else if (entry.Definition < content.UnitCount && (content.Unit(entry.Definition).Roles & AiRoles.Military) != 0)
                    {
                        soldiers++;
                    }
                }
                else if (entry.Id.Kind == EntityKind.Building)
                {
                    if (buildings == 0)
                    {
                        anchor = entry.Position;
                    }

                    WorldOffset offset = metrics.Offset(anchor, entry.Position);
                    sumX += offset.RawX;
                    sumZ += offset.RawZ;
                    buildings++;
                }
            }

            WorldCoord centre = buildings > 0 ? metrics.Wrap(anchor + WorldOffset.FromRaw((int)(sumX / buildings), (int)(sumZ / buildings))) : default;
            int confidence = newest == long.MinValue ? 0 : (int)Math.Max(0, 100 - ((now - newest) * 100 / Math.Max(1, MemoryTicks)));
            return new EnemyEstimate(enemy, people, soldiers, buildings, buildings > 0, centre, shamanId, shamanAt, shamanTick, confidence);
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Omniscient);
            hasher.Add(MemoryTicks);
            hasher.Add(RefreshedTick);
            Memory.AppendTo(ref hasher);
        }

        private int CountRemembered(TribeId enemy, EntityKind kind, int definition)
        {
            int count = 0;
            for (int i = 0; i < Memory.Count; i++)
            {
                ref readonly KnownEntity entry = ref Memory.At(i);
                if (entry.Owner == enemy && entry.Id.Kind == kind && entry.Definition == definition)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            // not saved, fixed at build: Tribe
            writer.Add(Omniscient);
            writer.Add(MemoryTicks);
            writer.Add(RefreshedTick);
            Memory.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Omniscient = reader.ReadBool();
            MemoryTicks = reader.ReadInt();
            RefreshedTick = reader.ReadLong();
            Memory.ReadState(reader);
        }
    }
}
