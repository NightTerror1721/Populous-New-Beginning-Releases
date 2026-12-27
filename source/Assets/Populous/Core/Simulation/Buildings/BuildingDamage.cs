using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// Damage, collapse and removal of buildings: damage raises a meter that costs one unit of wood at the definition's limit;
    /// no wood left removes it at once with <c>building.destroyed</c> and scorches its ground (<see cref="Vanish"/>); bad
    /// ground starts a collapse, at whose end it is removed. A dismantled building is removed at once with no scorch
    /// (<see cref="Dismantled"/>).
    /// </summary>
    public static class BuildingDamage
    {
        /// <summary>The effect an exploding building sets off (in the original: effect 1).</summary>
        public const string ExplodeBlastEffect = Populous.Data.Definitions.BuildingDefinition.DefaultExplodeEffect;

        /// <summary>A shape has up to this many smoke points (the original's layout).</summary>
        public const int MaxSmokePoints = 6;

        /// <summary>Adds <paramref name="points"/> of damage to a live finished or unfinished building.</summary>
        public static void Apply(World world, EntityId building, int points)
        {
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building) || points <= 0)
            {
                return;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            if (data.Phase == BuildingPhase.Active || data.Phase == BuildingPhase.Construction)
            {
                data.DamageMeter = (int)Math.Min(int.MaxValue, (long)data.DamageMeter + points);
            }
        }

        /// <summary>
        /// Sets the damage meter of a live finished or unfinished <paramref name="building"/> to its type's limit +
        /// <paramref name="over"/>, so its next meter turn costs a unit of wood (a flying hunter tearing a person out of it).
        /// Nothing for a type with no limit.
        /// </summary>
        public static void PastLimit(World world, EntityId building, int over)
        {
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building))
            {
                return;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            int limit = world.Definitions.Building(data.Definition).Definition.DamageLimit;
            if (limit > 0 && (data.Phase == BuildingPhase.Active || data.Phase == BuildingPhase.Construction))
            {
                data.DamageMeter = (int)Math.Min(int.MaxValue, (long)limit + Math.Max(0, over));
            }
        }

        /// <summary>Tells that <paramref name="by"/> harmed <paramref name="building"/> (<c>building.harmed</c>); nothing for its own tribe or none.</summary>
        public static void HarmedBy(World world, EntityId building, TribeId by)
        {
            if (!by.IsNeutral && world.Entities.Buildings.IsAlive(building) && world.Entities.Buildings.Get(building).Owner != by)
            {
                world.Events?.Emit(new SimEvent(world.Tick, SimEventKinds.BuildingHarmed, unchecked((long)building.Raw), by.Raw, 0, 0));
            }
        }

        /// <summary>
        /// A person hits <paramref name="building"/>: its damage meter takes the attacker type's <c>buildingHit</c> (the table
        /// byte already shifted), which F9's meter turns into lost wood. A ghost's blows do nothing (the building is still
        /// marked under attack).
        /// </summary>
        public static void HitByPerson(World world, EntityId building, EntityId attacker)
        {
            if (!world.Entities.Units.IsAlive(attacker) || world.Entities.Units.Get(attacker).Statuses.Has(Statuses.StatusModifierKind.Ghost))
            {
                return;
            }

            HarmedBy(world, building, world.Entities.Units.Get(attacker).Owner);
            Apply(world, building, world.Definitions.Unit(world.Entities.Units.Get(attacker).Definition).Combat.BuildingHit);
        }

        /// <summary>
        /// <paramref name="building"/> is under attack for <c>behaviour.prison.attackedTurns</c> turns; nothing while it burns.
        /// </summary>
        public static void MarkAttacked(World world, EntityId building)
        {
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building))
            {
                return;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            if (!data.OnFire)
            {
                data.AttackedTurns = (byte)Math.Max(data.AttackedTurns, Math.Min(byte.MaxValue, world.Definitions.Source.Behaviour.Prison.AttackedTurns));
            }
        }

        /// <summary>
        /// Starts the collapse of <paramref name="building"/> for <paramref name="cause"/> (nothing when it already collapses):
        /// <c>ground.collapseTurns</c> turns, then removal.
        /// </summary>
        public static void StartCollapse(World world, EntityId building, CollapseCause cause)
        {
            BuildingMachine.Collapse(world, building, cause, Math.Max(1, world.Definitions.Source.Economy.Ground.CollapseTurns));
        }

        /// <summary>
        /// Removes a collapsed building: an exploding one's faces fly (<see cref="FlyingFaces"/>), a sinking one leaves its
        /// wreck going down (<see cref="SinkingWrecks"/>), occupants out, <c>building.destroyed</c>, scorched ground when
        /// damage took its wood, then the entity is released (its footprint with it).
        /// </summary>
        public static void Destroy(World world, EntityId building, long tick, ISimEventWriter events)
        {
            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            if (data.CollapseCause == CollapseCause.Explode)
            {
                world.Faces.Explode(building, -1); // Every face flies
                data = ref world.Entities.Buildings.Get(building);

                // ... then a simple blast (effect 1) for the building's tribe at its position (in the original: 3 turns, rings
                // 2 → 5 by 2, range 0x500, strength 0x8c, lift 0x62: the simple blast's own numbers). It has no sprite: sound
                // and push.
                if (world.Definitions.Content.TryFindEffect(world.Definitions.Building(data.Definition).Definition.ExplodeEffect, out int blast))
                {
                    world.EffectServices.Spawner.Spawn(blast, new EffectSpawn { Owner = data.Owner, Target = data.Transform.Position });
                    data = ref world.Entities.Buildings.Get(building);
                }
            }
            else if (data.CollapseCause == CollapseCause.Sink)
            {
                world.Wrecks.Sink(building); // The sinking wreck (internal 19)
                data = ref world.Entities.Buildings.Get(building);
            }

            HutOccupancy.EjectAll(world, building, tick, events);
            MapMetrics metrics = world.Map.Metrics;
            CellCoord anchor = metrics.CellOf(data.Transform.Position);
            int quarter = FootprintStats.QuarterOf(data.Transform.Heading);
            events?.Emit(BuildingDestroyedEvent.Create(tick, building, data, anchor, quarter, EntityId.None));
            if (data.CollapseCause == CollapseCause.Damage)
            {
                world.ScorchedLand.Scorch(anchor, world.Definitions.Building(data.Definition).Footprint.Cells(quarter));
            }

            world.Rosters.Clear(building.Index);
            world.Entities.RequestDestroy(building);
        }

        /// <summary>
        /// The last wood of a building in dismantle mode was taken out: removed at once, with no countdown, no scorch, no
        /// damage smoke and no message: occupants out, <c>building.destroyed</c> (cause dismantle), released.
        /// </summary>
        internal static void Dismantled(World world, EntityId building, long tick, ISimEventWriter events)
        {
            BuildingMachine.Collapse(world, building, CollapseCause.Dismantle, 0);
            Destroy(world, building, tick, events);
        }

        public static void Vanish(World world, EntityId building, long salt, long tick, ISimEventWriter events)
        {
            BuildingMachine.Collapse(world, building, CollapseCause.Damage, 0);
            EmitDamageSmoke(world, building, in world.Entities.Buildings.Get(building), salt, tick, events);
            Destroy(world, building, tick, events);
        }

        /// <summary>
        /// Takes a unit of wood from <paramref name="building"/>: stage update, <c>building.damaged</c> and the repair delay
        /// (<see cref="SetRepairDelay"/>). The damage meter at its limit, when the stage changed, gives off its smoke and makes
        /// the faces of the stage lost fly slowly (<see cref="FlyingFaces"/>), and a stage lost from 3 or more first puts the
        /// occupants out; with no wood left the building vanishes at once (<see cref="Vanish"/>). The <paramref name="fire"/>
        /// at <c>fireWoodAt</c> has no faces, smokes only when the stage changed, and with no wood left destroys the building
        /// at once (no countdown).
        /// </summary>
        public static void LoseWoodUnit(World world, EntityId building, long salt, long tick, ISimEventWriter events, bool fire = false)
        {
            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            if (data.Phase == BuildingPhase.Collapsing)
            {
                return;
            }

            SetRepairDelay(world, ref data);
            BuildingWood.Take(world, building, 1, 3, SimEventKinds.BuildingDamaged, tick, events, out int stage);
            data = ref world.Entities.Buildings.Get(building);
            if (fire)
            {
                if (data.Wood <= 0)
                {
                    Vanish(world, building, salt, tick, events);
                    return;
                }

                if (data.Stage != stage)
                {
                    EmitDamageSmoke(world, building, in data, salt, tick, events);
                }

                StopWorking(world, building, tick, events);
                return;
            }

            if (data.Wood <= 0 || data.Stage != stage)
            {
                if (stage > 2)
                {
                    // a stage lost from 3 or more puts every occupant out; the hut stays active and keeps growing.
                    HutOccupancy.EjectAll(world, building, tick, events);
                    data = ref world.Entities.Buildings.Get(building);
                }

                // No stage change, no smoke.
                EmitDamageSmoke(world, building, in data, salt, tick, events);
                world.Faces.Explode(building, stage, slow: true);
                data = ref world.Entities.Buildings.Get(building);
            }

            if (data.Wood <= 0)
            {
                Vanish(world, building, salt, tick, events);
                return;
            }

            StopWorking(world, building, tick, events);
            data = ref world.Entities.Buildings.Get(building);
            if (data.Stage > 0)
            {
                // the fire and the whirlwind take wood without it.
                events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingStressed, building, in data));
            }
        }

        /// <summary>
        /// A finished building that damage just took wood from stops working when <c>economy.damage.damagedStopsWorking</c> is
        /// on (not the original, see <see cref="Populous.Data.Definitions.DamageRules.DamagedStopsWorking"/>): its occupants
        /// out and under construction again (<see cref="BuildingMachine.Reopen"/>, <c>building.stage</c>), so it grows, trains
        /// and houses nobody and is drawn at its stage until its builders bring the wood back. Nothing for a building being
        /// dismantled, one with no wood left (it is removed) or one still at its cost.
        /// </summary>
        internal static void StopWorking(World world, EntityId building, long tick, ISimEventWriter events)
        {
            if (!world.Definitions.Source.Economy.Damage.DamagedStopsWorking || !world.Entities.Buildings.IsAlive(building)
                || world.Entities.Buildings.IsDestroyRequested(building))
            {
                return;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            if (data.Phase != BuildingPhase.Active || data.DismantleMode || data.Wood <= 0
                || data.Wood >= world.Definitions.Building(data.Definition).WoodCost)
            {
                return;
            }

            HutOccupancy.EjectAll(world, building, tick, events);
            data = ref world.Entities.Buildings.Get(building);
            BuildingMachine.StopForRepair(ref data);
            events?.Emit(BuildingEvents.Create(tick, SimEventKinds.BuildingStage, building, data));
        }

        /// <summary>
        /// Starts the repair delay of a building damage took wood from (<c>economy.damage.repairDelay</c>); called by the fire,
        /// the damage meter and the whirlwind.
        /// </summary>
        internal static void SetRepairDelay(World world, ref BuildingData data) =>
            data.RepairDelay = (ushort)Math.Min(ushort.MaxValue, world.Definitions.Source.Economy.Damage.RepairDelay);

        // A damaged building's smoke: at one of its shape's smoke points, on the ground, living 6,000 + 0 … 255 turns (the
        // cue's param); the view grows and fades it. Picks come from the building and the salt, so no random stream moves.
        internal static void EmitDamageSmoke(World world, EntityId id, in BuildingData building, long salt, long tick, ISimEventWriter events)
        {
            if (events == null || !world.Definitions.Content.Tables.Cues.TryGet(BuildingDamageSystem.DamageSmokeCue, out int cue))
            {
                return;
            }

            ReadOnlySpan<WorldOffset> points = world.Definitions.Building(building.Definition).Footprint
                .SmokePoints(FootprintStats.QuarterOf(building.Transform.Heading));
            if (points.Length == 0)
            {
                return;
            }

            ulong mix = unchecked(((ulong)salt * 0x24a1UL) + ((ulong)id.Raw * 0x9e3779b1UL) + 0x24dfUL);
            mix ^= mix >> 13;
            WorldCoord at = building.Transform.Position + points[(int)(mix % (ulong)Math.Min(MaxSmokePoints, points.Length))];
            Populous.Data.Definitions.ScorchRules scorch = world.Definitions.Source.Economy.Scorch;
            int life = scorch.SmokeTurns + (int)((mix >> 17) % (ulong)Math.Max(1, scorch.SmokeExtraTurns));
            events.Emit(EffectEvents.CueEvent(tick, id, cue, 0, life, at));
        }
    }
}
