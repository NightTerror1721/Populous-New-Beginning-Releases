using System;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Unity.Collections;

namespace Populous.Presentation.People
{
    /// <summary>
    /// The few people a frame treats apart, by raw id (plan F18.1 P6): flying hunters (their bodies are drawn elsewhere), people
    /// carried round a whirlwind (slid over its turn) and the buildings whose occupants show (garrisons). Filled before the people
    /// are drawn, read by <see cref="PersonFrame"/> on any thread.
    /// </summary>
    public sealed class PersonFrameSets : IDisposable
    {
        private NativeHashSet<ulong> _hunters = new NativeHashSet<ulong>(16, Allocator.Persistent);
        private NativeHashSet<ulong> _carried = new NativeHashSet<ulong>(16, Allocator.Persistent);
        private NativeHashSet<ulong> _shown = new NativeHashSet<ulong>(64, Allocator.Persistent);

        /// <summary>The sets for <see cref="PersonFrame"/>.</summary>
        public Data Sets => new Data { Hunters = _hunters, Carried = _carried, ShownBuildings = _shown };

        /// <summary>Fills the sets from <paramref name="world"/>'s hunters, whirlwind carries and garrisons.</summary>
        public void Fill(IWorldView world)
        {
            _hunters.Clear();
            _carried.Clear();
            _shown.Clear();
            if (world == null)
            {
                return;
            }

            if (world.Hunters != null)
            {
                for (int slot = 0; slot < world.Hunters.SlotCount; slot++)
                {
                    Populous.Core.Identity.EntityId unit = world.Hunters.Read(slot).Unit;
                    if (!unit.IsNone && world.Hunters.IsHunter(unit))
                    {
                        _hunters.Add(unit.Raw);
                    }
                }
            }

            if (world.Carries != null)
            {
                for (int i = 0; i < world.Carries.CarriedCount; i++)
                {
                    _carried.Add(world.Carries.CarriedAt(i).Raw);
                }
            }

            EntityPoolView<BuildingData> buildings = world.Entities.Buildings;
            foreach (int slot in buildings.Slots)
            {
                Populous.Core.Identity.EntityId id = buildings.IdAt(slot);
                if (Populous.Simulation.Buildings.HutOccupancy.IsShown(world, id))
                {
                    _shown.Add(id.Raw);
                }
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_hunters.IsCreated)
            {
                _hunters.Dispose();
            }

            if (_carried.IsCreated)
            {
                _carried.Dispose();
            }

            if (_shown.IsCreated)
            {
                _shown.Dispose();
            }
        }

        /// <summary>The sets as values a job copies.</summary>
        public struct Data
        {
            /// <summary>Flying hunters.</summary>
            [ReadOnly] public NativeHashSet<ulong> Hunters;

            /// <summary>People carried round a whirlwind.</summary>
            [ReadOnly] public NativeHashSet<ulong> Carried;

            /// <summary>Buildings whose occupants are drawn.</summary>
            [ReadOnly] public NativeHashSet<ulong> ShownBuildings;
        }
    }
}
