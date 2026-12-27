using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Buildings;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Pieces;
using Populous.Simulation.Resources;
using Populous.Simulation.Spatial;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Fire
{
    /// <summary>
    /// Things on fire (plan F10.12). A tree burns for its time, then is removed as burnt. A building burns as the original
    /// building state 4 for <c>economy.damage.fireTurns</c>: a fire scenery at each of its shape's (up to 6) points, sized by
    /// the point, living <c>fireLookTurns</c> on its own (not tied to the building), the first with the light; the owner's
    /// people standing there run off smoking; while the counter is above <c>fireWoodAt</c> the building roars (0x53); at
    /// <c>fireEjectAt</c> the occupants are put out, run off and smoke; at <c>fireWoodAt</c> it loses a unit of wood (none
    /// left: destroyed at once); at 0 it is under construction again (state 1). A burning or fireproof building (vault) is not
    /// lit.
    /// </summary>
    public sealed class Ignition : IStateHashable
    {
        private const int FirePoints = 6;

        /// <summary>Size of a fire of the default size at its full height, in 1/256 (the fire scenery's <c>Growth</c>; the view scales it by this).</summary>
        public const int FullFireSize = 256;

        /// <summary>
        /// A fire's size parameter at scale 1, in 1/16 of the fire object (in the original: max size = object size × size /
        /// 16): the level's and lightning's ground fires; the firestorm's and burnt obstacles' are 0x20 (twice), a building's
        /// the shape point's middle byte + 1.
        /// </summary>
        public const int DefaultFireSize = 16;

        /// <summary>Turns over which a long fire shrinks at its end (in the original: life below 0x1d, −max / 0x1c a
        /// turn).</summary>
        public const int FireShrinkTurns = 0x1c;

        /// <summary>Turns a long fire takes to grow to full size (in the original: start 1, + max / 10 a turn).</summary>
        public const int FireGrowTurns = 10;

        /// <summary>Turns left when a fire with the end smoke leaves it (effect 76).</summary>
        public const int FireEndSmokeAt = 4;

        /// <summary>Bit of a fire scenery's <c>Growth</c> set while a kindled fire burns: the low 16 bits are then its size (1/256); a fire
        /// placed by the level has none and shows at full size.</summary>
        public const int KindledFire = 1 << 16;

        /// <summary>How high above a burning fire its smoke puffs start.</summary>
        public const int FireSmokeHeight = 0x6e;

        private readonly World _world;
        private readonly List<Burning> _burning = new List<Burning>(32);
        private readonly List<EntityId> _evicted = new List<EntityId>(BuildingRosters.DefaultPerRun);
        private int _fireScenery = -2;

        internal Ignition(World world)
        {
            _world = world;
        }

        /// <summary>Things burning.</summary>
        public int Count => _burning.Count;

        /// <summary>True when <paramref name="thing"/> burns.</summary>
        public bool IsBurning(EntityId thing) => IndexOf(thing) >= 0;

        /// <summary>Turns <paramref name="thing"/> still burns (0 when it does not).</summary>
        public int TurnsLeft(EntityId thing)
        {
            int index = IndexOf(thing);
            return index < 0 ? 0 : _burning[index].Left;
        }

        /// <summary>
        /// Sets a tree (for <paramref name="turns"/>, with the <paramref name="look"/> effect; one already burning keeps the longer
        /// time) or a building (for <c>economy.damage.fireTurns</c>, read now, with its fires; <paramref name="look"/> unused) on
        /// fire; false when nothing new burns (a burning, collapsing or fireproof building).
        /// </summary>
        public bool Ignite(EntityId thing, int turns, int look, TribeId owner)
        {
            int index = IndexOf(thing);
            if (thing.Kind == EntityKind.Building)
            {
                if (index >= 0 || !_world.Entities.Buildings.IsAlive(thing) || _world.Entities.Buildings.IsDestroyRequested(thing))
                {
                    return false;
                }

                BuildingData data = _world.Entities.Buildings.Get(thing);
                if (data.Phase == BuildingPhase.Collapsing || _world.Definitions.Building(data.Definition).Has(BuildingRoles.Fireproof))
                {
                    return false;
                }

                _burning.Add(new Burning { Thing = thing, Left = Math.Max(1, _world.Definitions.Source.Economy.Damage.FireTurns) });
                BuildingMachine.Ignite(_world, thing);
                BuildingDamage.HarmedBy(_world, thing, owner);
                LightBuilding(thing);
                return true;
            }

            if (index >= 0)
            {
                Burning burning = _burning[index];
                burning.Left = Math.Max(turns, burning.Left);
                _burning[index] = burning;
                return false;
            }

            _burning.Add(new Burning { Thing = thing, Left = turns });
            if (look >= 0)
            {
                WorldCoord at = _world.EffectServices.PositionOf(thing, default);
                _world.EffectServices.Spawner.Spawn(look, new EffectSpawn { Owner = owner, Target = at, TargetEntity = thing });
            }

            return true;
        }

        /// <summary>
        /// A fire scenery of definition <paramref name="scenery"/> at <paramref name="target"/> (land only) kindled for
        /// <paramref name="turns"/> at <paramref name="size"/> (see <see cref="Kindle"/>); false when none could be placed.
        /// </summary>
        internal bool LightFire(WorldCoord target, int scenery, int turns, int size, bool puffs, bool endSmoke, out EntityId fire)
        {
            WorldCoord at = _world.Map.Metrics.Wrap(target);
            fire = EntityId.None;
            if (scenery < 0 || !ShoreLand.IsLandAt(_world.Map, at))
            {
                return false;
            }

            int height = new TerrainSampler(_world.Map).HeightAt(at);
            if (!_world.Entities.TryCreateScenery(DefinitionIndex.FromInt(scenery), TribeId.Neutral, at, Angle.Zero, height, 0, out fire))
            {
                return false;
            }

            return Kindle(fire, turns, size, puffs, endSmoke);
        }

        /// <summary>
        /// Lights a fire scenery (type 5 model 10) for <paramref name="turns"/> turns at <paramref name="size"/> (in 1/16 of
        /// the object, <see cref="DefaultFireSize"/> = scale 1; max <c>Growth</c> = 256 × size / 16): below 0x1c turns it
        /// starts at full size and shrinks to nothing (lightning 24, firestorm 22); longer it starts at 1, grows a tenth of its
        /// size a turn and shrinks 1/0x1c of it a turn over its last 0x1c (a burnt tree's 76, a building's 135). Every turn it
        /// crackles (sound 6, <see cref="FireCues.CrackleCue"/>); with <paramref name="puffs"/> it puffs smoke 0x6e above
        /// itself; with <paramref name="endSmoke"/> it leaves a damaged-building smoke (effect 76) at 4 turns left. False if it
        /// burns already.
        /// </summary>
        internal bool Kindle(EntityId fire, int turns, int size, bool puffs, bool endSmoke)
        {
            if (fire.Kind != EntityKind.Scenery || IndexOf(fire) >= 0 || !_world.Entities.Scenery.IsAlive(fire))
            {
                return false;
            }

            int total = Math.Max(1, turns);
            int max = Math.Min(0xffff, Math.Max(1, FullFireSize * Math.Max(1, size) / DefaultFireSize));
            _burning.Add(new Burning { Thing = fire, Left = total, Total = total, Max = max, Puffs = puffs, EndSmoke = endSmoke, IsFire = true });
            _world.Entities.Scenery.Get(fire).Growth = (total < FireShrinkTurns ? max : 1) | KindledFire;
            return true;
        }

        /// <summary>
        /// The size (1/256) of a fire of <paramref name="total"/> turns and full size <paramref name="max"/> with
        /// <paramref name="left"/> left, from <paramref name="size"/> the turn before: a short fire max × left / total; a long
        /// one + max / 10 a turn up to max, then from 0x1c left − max / 0x1c a turn (at least 1).
        /// </summary>
        public static int FireSize(int left, int total, int size, int max)
        {
            if (total < FireShrinkTurns)
            {
                return max * Math.Max(0, left) / Math.Max(1, total);
            }

            if (left <= FireShrinkTurns)
            {
                return left <= 0 ? size : Math.Max(1, size - (max / FireShrinkTurns));
            }

            return size >= max ? max : Math.Min(max, size + Math.Max(1, max / FireGrowTurns));
        }

        /// <summary>Wood a burning tree or pile loses each turn, in wood points.</summary>
        public const int BurnWoodPerTurn = 4;

        // A burning wood source shrinks; below one unit it is removed as depleted, so a tree leaves a dormant tree. True when
        // it went.
        private bool BurnWood(EntityId thing)
        {
            EntityPool<SceneryData> pool = _world.Entities.Scenery;
            if (thing.Kind != EntityKind.Scenery || !pool.IsAlive(thing) || pool.IsDestroyRequested(thing))
            {
                return false;
            }

            ref SceneryData item = ref pool.Get(thing);
            if ((_world.Definitions.Scenery(item.Definition).Roles & (SceneryRoles.Tree | SceneryRoles.Pile)) == 0)
            {
                return false;
            }

            int perUnit = Math.Max(1, _world.Definitions.Source.Behaviour.Wood.PointsPerUnit);
            int points = (item.Wood * perUnit) + item.Growth;
            if (points <= 7)
            {
                return false;
            }

            points -= BurnWoodPerTurn;
            item.Wood = points / perUnit;
            item.Growth = points % perUnit;
            if (item.Wood > 0)
            {
                return false;
            }

            Wood.Remove(_world, thing, SceneryRemoval.Depleted, _world.Tick, _world.Events);
            return true;
        }

        /// <summary>One turn of fire.</summary>
        internal void Advance()
        {
            DamageRules rules = _world.Definitions.Source.Economy.Damage;
            for (int i = 0; i < _burning.Count;)
            {
                Burning burning = _burning[i];
                EntityId thing = burning.Thing;
                if (!_world.Entities.IsAlive(thing))
                {
                    _burning.RemoveAt(i);
                    continue;
                }

                int left = --burning.Left;
                if (burning.IsFire)
                {
                    BurnFire(in burning);
                }

                if (thing.Kind == EntityKind.Building)
                {
                    BurnBuilding(thing, left, rules);
                }
                else if (!burning.IsFire && BurnWood(thing))
                {
                    _burning.RemoveAt(i); // burnt down to its last wood: gone, a dormant tree in its place
                    continue;
                }

                if (left <= 0)
                {
                    _burning.RemoveAt(i);
                    if (thing.Kind == EntityKind.Scenery)
                    {
                        Wood.Remove(_world, thing, SceneryRemoval.Burnt, _world.Tick, _world.Events);
                    }
                    else if (thing.Kind == EntityKind.Building)
                    {
                        BuildingMachine.BurnOut(ref _world.Entities.Buildings.Get(thing));
                        BurntOut(thing);
                    }

                    continue;
                }

                _burning[i] = burning;
                i++;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_burning.Count);
            foreach (Burning burning in _burning)
            {
                hasher.Add(burning.Thing.Raw);
                hasher.Add(burning.Left);
                if (burning.IsFire)
                {
                    hasher.Add(burning.Total | (IntMath.Bit(burning.Puffs) << 30) | (IntMath.Bit(burning.EndSmoke) << 29));
                    hasher.Add(burning.Max);
                }
            }
        }

        // at fireEjectAt the occupants out; at fireWoodAt a wood unit.
        private void BurnBuilding(EntityId building, int left, DamageRules rules)
        {
            if (_world.Entities.Buildings.IsDestroyRequested(building))
            {
                return;
            }

            if (left > rules.FireWoodAt && _world.Events != null)
            {
                BuildingData data = _world.Entities.Buildings.Get(building);
                _world.Events.Emit(EffectEvents.CueEvent(_world.Tick, building, _world.Definitions.Content.FireCues.Roar, 0, 0, data.Transform.Position));
            }

            if (left == rules.FireEjectAt)
            {
                EvictOccupants(building, rules.FireEjectSmoke);
            }

            if (left == rules.FireWoodAt)
            {
                BuildingDamage.LoseWoodUnit(_world, building, _world.Tick + (long)building.Raw, _world.Tick, _world.Events, fire: true);
            }
        }

        private void BurntOut(EntityId building)
        {
            if (!_world.Entities.Buildings.IsAlive(building) || _world.Entities.Buildings.IsDestroyRequested(building))
            {
                return;
            }

            ref BuildingData data = ref _world.Entities.Buildings.Get(building);
            if (data.Phase != BuildingPhase.Active || data.Wood >= _world.Definitions.Building(data.Definition).WoodCost)
            {
                return;
            }

            HutOccupancy.EjectAll(_world, building, _world.Tick, _world.Events);
            data = ref _world.Entities.Buildings.Get(building);
            BuildingMachine.Reopen(ref data);
            _world.Events?.Emit(BuildingEvents.Create(_world.Tick, SimEventKinds.BuildingStage, building, data));
        }

        // A fire scenery's turn: its size, the crackle, while it puffs a puff 0x6e up within 32 of it, the end smoke at 4 left.
        private void BurnFire(in Burning fire)
        {
            ref SceneryData data = ref _world.Entities.Scenery.Get(fire.Thing);
            data.Growth = FireSize(fire.Left, fire.Total, data.Growth & ~KindledFire, fire.Max) | KindledFire;
            if (_world.Events == null)
            {
                return;
            }

            PieceContent content = _world.Definitions.Content;
            WorldCoord position = data.Transform.Position;
            _world.Events.Emit(EffectEvents.CueEvent(_world.Tick, fire.Thing, content.FireCues.Crackle, 0, 0, position));
            if (fire.Puffs)
            {
                WorldCoord at = _world.Map.Metrics.Wrap(WorldCoord.FromUnits(position.UnitsX + _world.Rng.NextInt(65) - 32,
                    position.UnitsZ + _world.Rng.NextInt(65) - 32));
                _world.Events.Emit(EffectEvents.CueEvent(_world.Tick, EntityId.None, content.TrailSmokeCue, FireSmokeHeight, 0, at));
            }

            if (fire.EndSmoke && fire.Left == FireEndSmokeAt && content.Tables.Cues.TryGet(BuildingDamageSystem.DamageSmokeCue, out int endSmoke))
            {
                // Effect 76 at the fire, living 0x60 + rand 0x3f turns.
                _world.Events.Emit(EffectEvents.CueEvent(_world.Tick, fire.Thing, endSmoke, 0, 0x60 + _world.Rng.NextInt(0x40), position));
            }
        }

        // One burning thing: turns left; a fire scenery also its total turns, full size and smoke flags.
        private struct Burning
        {
            public EntityId Thing;
            public int Left;
            public int Total;
            public int Max;
            public bool Puffs;
            public bool EndSmoke;
            public bool IsFire;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(Thing);
                writer.Add(Left);
                writer.Add(Total);
                writer.Add(Max);
                writer.Add(Puffs);
                writer.Add(EndSmoke);
                writer.Add(IsFire);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                Thing = reader.ReadEntityId();
                Left = reader.ReadInt();
                Total = reader.ReadInt();
                Max = reader.ReadInt();
                Puffs = reader.ReadBool();
                EndSmoke = reader.ReadBool();
                IsFire = reader.ReadBool();
            }
        }

        private int IndexOf(EntityId thing)
        {
            for (int i = 0; i < _burning.Count; i++)
            {
                if (_burning[i].Thing == thing)
                {
                    return i;
                }
            }

            return -1;
        }

        // The fire scenery (role fire, model 10): the first such definition, found once.
        private int FireScenery()
        {
            if (_fireScenery == -2)
            {
                _fireScenery = -1;
                for (int i = 0; i < _world.Definitions.SceneryCount; i++)
                {
                    if ((_world.Definitions.Scenery(DefinitionIndex.FromInt(i)).Roles & SceneryRoles.Fire) != 0)
                    {
                        _fireScenery = i;
                        break;
                    }
                }
            }

            return _fireScenery;
        }

        // a fire scenery at each shape point (light only on point 0, size = the point's middle byte + 1, no puffs, end smoke,
        // fireLookTurns); the owner's people on those cells run off smoking 8 … 15 turns. A shape without points has none.
        private void LightBuilding(EntityId building)
        {
            BuildingData data = _world.Entities.Buildings.Get(building);
            DamageRules rules = _world.Definitions.Source.Economy.Damage;
            Definitions.FootprintStats footprint = _world.Definitions.Building(data.Definition).Footprint;
            int quarter = Definitions.FootprintStats.QuarterOf(data.Transform.Heading);
            ReadOnlySpan<WorldOffset> points = footprint.SmokePoints(quarter);
            ReadOnlySpan<int> sizes = footprint.FireSizes(quarter);
            int count = Math.Min(FirePoints, points.Length);
            int scenery = FireScenery();
            for (int p = 0; p < count; p++)
            {
                WorldCoord at = _world.Map.Metrics.Wrap(data.Transform.Position + points[p]);
                int size = p < sizes.Length && sizes[p] > 0 ? sizes[p] : DefaultFireSize;
                if (LightFire(at, scenery, rules.FireLookTurns, size, false, true, out EntityId fire) && p == 0 && _world.Events != null)
                {
                    _world.Events.Emit(EffectEvents.CueEvent(_world.Tick, fire, _world.Definitions.Content.FireCues.Light, 0, 0, at));
                }

                int cell = _world.Map.Metrics.CellIndex(_world.Map.Metrics.CellOf(at));
                EntityPool<UnitData> units = _world.Entities.Units;
                _evicted.Clear();
                for (int slot = _world.Entities.UnitIndex.First(cell); slot != SpatialIndex.None; slot = _world.Entities.UnitIndex.Next(slot))
                {
                    if (units.AtSlot(slot).Owner == data.Owner)
                    {
                        _evicted.Add(units.IdAt(slot));
                    }
                }

                RunOff(rules.FireNearSmoke, rules.FireNearSmokeRange);
            }
        }

        private void EvictOccupants(EntityId building, int smoke)
        {
            _evicted.Clear();
            foreach (EntityId unit in _world.Rosters.Of(building.Index, RosterKind.Occupants))
            {
                _evicted.Add(unit);
            }

            HutOccupancy.EjectAll(_world, building, _world.Tick, _world.Events);
            RunOff(smoke, 0);
        }

        private void RunOff(int smoke, int smokeRange)
        {
            EntityPool<UnitData> units = _world.Entities.Units;
            foreach (EntityId unit in _evicted)
            {
                if (!units.IsAlive(unit) || !_world.Harm.IsHarmable(unit) || !units.Get(unit).Inside.IsNone)
                {
                    continue;
                }

                SmokeTrails.Start(ref units.Get(unit), smoke + (smokeRange > 0 ? _world.Rng.NextInt(smokeRange) : 0));
                FleeActivity.Begin(_world, unit);
            }

            _evicted.Clear();
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_fireScenery);
            writer.Add(_burning.Count);
            for (int i = 0; i < _burning.Count; i++)
            {
                _burning[i].WriteState(writer);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _fireScenery = reader.ReadInt();
            _burning.Clear();
            int burningCount = reader.ReadCount(1 << 20);
            for (int i = 0; i < burningCount; i++)
            {
                var item = default(Burning);
                item.ReadState(reader);
                _burning.Add(item);
            }
        }
    }
}
