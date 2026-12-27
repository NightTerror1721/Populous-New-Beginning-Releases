using System;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The training buildings' part of each mana update: a building not training gives back up to <c>refundPerUpdate</c> of
    /// what it holds; then <c>share256</c>/256 of the update is split evenly over the tribe's working buildings, each taking at
    /// most min(share, cost / <c>flowDivisor</c>, cost − held); what the spells cannot take goes again to the buildings not yet
    /// full, with the same caps. A tribe that switched its training off takes nothing and its buildings give back. The only
    /// writer of <see cref="BuildingData.TrainingProgress"/> besides the reset when the trained come out
    /// (<see cref="TrainingWork"/>).
    /// </summary>
    public sealed class TrainingMana : IManaSink
    {
        private readonly World _world;

        internal TrainingMana(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        private TrainingRules Rules => _world.Definitions.Source.Economy.Training;

        /// <inheritdoc />
        public int Release(TribeId tribe)
        {
            bool off = _world.Tribes[tribe].TrainingOff;
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            long released = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!IsTrainer(buildings, slot, tribe))
                {
                    continue;
                }

                ref BuildingData b = ref buildings.AtSlot(slot);
                if ((b.TrainingWorking && !off) || b.TrainingProgress <= 0)
                {
                    continue;
                }

                int give = Math.Min(Rules.RefundPerUpdate, b.TrainingProgress);
                b.TrainingProgress -= give;
                released += give;
            }

            return (int)Math.Min(int.MaxValue, released);
        }

        /// <inheritdoc />
        public int Share(TribeId tribe, int pool)
        {
            if (pool <= 0 || _world.Tribes[tribe].TrainingOff)
            {
                return 0;
            }

            int count = Count(tribe, false);
            return count == 0 ? 0 : Feed(tribe, (int)((long)pool * Rules.Share256 >> 8) / count, false);
        }

        /// <inheritdoc />
        public int TakeLeft(TribeId tribe, int left)
        {
            if (left <= 0 || _world.Tribes[tribe].TrainingOff)
            {
                return 0;
            }

            int count = Count(tribe, true);
            return count == 0 ? 0 : Feed(tribe, left / count, true);
        }

        /// <inheritdoc />
        public long Held(TribeId tribe)
        {
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            long held = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                held += IsTrainer(buildings, slot, tribe) ? buildings.ReadAtSlot(slot).TrainingProgress : 0;
            }

            return held;
        }

        /// <inheritdoc />
        public int Drain(TribeId tribe, int amount)
        {
            int count = Count(tribe, false);
            int share = count == 0 ? 0 : amount / count;
            if (share <= 0)
            {
                return 0;
            }

            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            int taken = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (IsTrainer(buildings, slot, tribe) && buildings.ReadAtSlot(slot).TrainingWorking)
                {
                    ref BuildingData b = ref buildings.AtSlot(slot);
                    int take = Math.Max(0, Math.Min(share, b.TrainingProgress));
                    b.TrainingProgress -= take;
                    taken += take;
                }
            }

            return taken;
        }

        // Working buildings of the tribe (only those not yet full when hungryOnly).
        private int Count(TribeId tribe, bool hungryOnly)
        {
            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            int count = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (IsTrainer(buildings, slot, tribe))
                {
                    ref readonly BuildingData b = ref buildings.ReadAtSlot(slot);
                    if (b.TrainingWorking && (!hungryOnly || b.TrainingProgress < b.TrainingNeeded))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        // Gives each counted building up to share (capped); returns the total given.
        private int Feed(TribeId tribe, int share, bool hungryOnly)
        {
            if (share <= 0)
            {
                return 0;
            }

            EntityPool<BuildingData> buildings = _world.Entities.Buildings;
            long given = 0;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!IsTrainer(buildings, slot, tribe))
                {
                    continue;
                }

                ref BuildingData b = ref buildings.AtSlot(slot);
                if (!b.TrainingWorking || (hungryOnly && b.TrainingProgress >= b.TrainingNeeded))
                {
                    continue;
                }

                int take = Math.Min(share, b.TrainingNeeded / Rules.FlowDivisor);
                take = Math.Max(0, Math.Min(take, b.TrainingNeeded - b.TrainingProgress));
                b.TrainingProgress += take;
                given += take;
            }

            return (int)Math.Min(int.MaxValue, given);
        }

        private bool IsTrainer(EntityPool<BuildingData> buildings, int slot, TribeId tribe)
        {
            if (!buildings.IsAliveSlot(slot))
            {
                return false;
            }

            ref readonly BuildingData b = ref buildings.ReadAtSlot(slot);
            return b.Owner == tribe && b.Phase == BuildingPhase.Active && _world.Definitions.Building(b.Definition).Has(BuildingRoles.Training);
        }
    }
}
