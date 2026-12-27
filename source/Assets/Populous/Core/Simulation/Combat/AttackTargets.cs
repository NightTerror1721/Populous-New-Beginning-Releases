using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Orders;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Combat
{
    /// <summary>
    /// Who can be attacked and where. Two searches over the square of cells around a point: <see cref="TryFirst"/>, the first
    /// match in scan order (rows from the low corner, as the auto-guard does: not the nearest), and <see cref="TryPick"/>, the
    /// attack order's pick: up to 64 candidates by distance in 512-unit buckets, in a bucket a fight to join before a person
    /// before a building; the first pass skips targets at their attacker limit, the second allows them.
    /// </summary>
    public sealed class AttackTargets
    {
        /// <summary>Most candidates an attack pick looks at.</summary>
        public const int MaxCandidates = 64;

        private const int KindFight = 0;
        private const int KindUnit = 1;
        private const int KindBuilding = 2;

        private readonly World _world;
        private readonly EntityId[] _ids = new EntityId[MaxCandidates];
        private readonly long[] _distances = new long[MaxCandidates];
        private readonly byte[] _kinds = new byte[MaxCandidates];
        private EntityId _seeker; // the attack pick's seeker while it collects (its disguise hides targets of the tribe it imitates)

        internal AttackTargets(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>
        /// True when <paramref name="tribe"/> can order an attack on <paramref name="target"/>: an enemy unit that can be harmed and
        /// stands outside (or rides a vehicle, for a <paramref name="seeker"/> whose type shoots at riders), or an enemy building
        /// standing or going up.
        /// </summary>
        public static bool IsOrderTarget(World world, TribeId tribe, EntityId target, EntityId seeker = default)
        {
            if (target.Kind == EntityKind.Unit)
            {
                if (!world.Harm.IsHarmable(target))
                {
                    return false;
                }

                ref UnitData u = ref world.Entities.Units.Get(target);
                return world.Relations.AreEnemies(tribe, u.Owner) && (u.Inside.IsNone || (u.InVehicle && TargetsRiders(world, seeker)))
                    && (!IsFlyingHunter(world, in u) || ShootsHunters(world, seeker));
            }

            return target.Kind == EntityKind.Building && IsBuildingTarget(world, tribe, target);
        }

        /// <summary>
        /// True when <paramref name="target"/> is an enemy of <paramref name="tribe"/> riding a vehicle that can be harmed: an
        /// attack order may name it; only the ordered units whose type shoots at riders go for it, the others end the order at
        /// once.
        /// </summary>
        public static bool IsRiderTarget(World world, TribeId tribe, EntityId target) =>
            target.Kind == EntityKind.Unit && world.Harm.IsHarmable(target) && world.Entities.Units.Get(target).InVehicle
            && world.Relations.AreEnemies(tribe, world.Entities.Units.Get(target).Owner);

        /// <summary>True when <paramref name="building"/> is an enemy building of <paramref name="tribe"/> standing or going up.</summary>
        public static bool IsBuildingTarget(World world, TribeId tribe, EntityId building)
        {
            if (building.Kind != EntityKind.Building || !world.Entities.Buildings.IsAlive(building))
            {
                return false;
            }

            ref BuildingData data = ref world.Entities.Buildings.Get(building);
            return (data.Phase == BuildingPhase.Active || data.Phase == BuildingPhase.Construction) && world.Relations.AreEnemies(tribe, data.Owner);
        }

        /// <summary>Where <paramref name="target"/> (a unit or a building) is now.</summary>
        public static WorldCoord PositionOf(World world, EntityId target) =>
            target.Kind == EntityKind.Unit ? world.Entities.Units.Get(target).Transform.Position : world.Entities.Buildings.Get(target).Transform.Position;

        /// <summary>
        /// True when the seeker (<paramref name="tribe"/>, <paramref name="role"/>) may go for <paramref name="id"/>: an enemy
        /// that is alive, outside (a shooter whose type has <c>targetsInVehicles</c> also takes riders of vehicles), on its
        /// feet and not drowning, held, running away, burning, dancing, imprisoned or listening to a preacher (in the original:
        /// not being preached; PSI_FIGHT_NON_TARGETABLE); a preacher-only seeker only takes preachers and shamans; only angels
        /// go for angels; <see cref="AttackOptions.NoShaman"/> skips shamans. While Armageddon runs preachers take anyone,
        /// firewarriors spare shamans and no one in <c>armageddon-ready</c> is a target. <paramref name="inFight"/> tells that
        /// it is in an engaged fight: then it is a target only as a fight the seeker can join (<paramref name="canJoin"/>, its
        /// tribe one of the two sides). A disguise hides it both ways (<see cref="Disguise.Hides"/>: it looks like one of
        /// <paramref name="tribe"/>, or <paramref name="seeker"/>, when given, looks like one of its tribe).
        /// </summary>
        public static bool IsUnitTarget(World world, TribeId tribe, UnitRole role, bool preacherOnly, bool canJoin, AttackOptions options,
            EntityId id, out bool inFight, EntityId seeker = default)
        {
            inFight = false;
            if (!world.Harm.IsHarmable(id))
            {
                return false;
            }

            bool shoot = (options & AttackOptions.Shoot) != 0;
            ref UnitData u = ref world.Entities.Units.Get(id);
            if (u.Life != Populous.Simulation.Units.UnitLife.Alive || (!u.Inside.IsNone && !(shoot && u.InVehicle && TargetsRiders(world, seeker)))
                || u.Movement.IsOffFeet || !world.Relations.AreEnemies(tribe, u.Owner)
                || Disguise.Hides(world, tribe, seeker, in u))
            {
                return false;
            }

            // A shooter also takes flying hunters (in the original: angels first); only angels go for angels in melee.
            ActivityKind kind = u.Activity.Kind;
            if (kind == ActivityKinds.Drowning || kind == ActivityKinds.Held || kind == ActivityKinds.Listen || kind == ActivityKinds.Imprisoned
                || kind == ActivityKinds.Flee || kind == ActivityKinds.Burning || kind == ActivityKinds.VictoryDance
                || kind == ActivityKinds.ArmageddonReady || (kind == ActivityKinds.FlyingHunter && !shoot))
            {
                return false;
            }

            UnitRole other = world.Definitions.Unit(u.Definition).Role;
            if ((!shoot && (other == UnitRole.AngelOfDeath) != (role == UnitRole.AngelOfDeath))
                || (preacherOnly && !world.Armageddon.IsActive && other != UnitRole.Preacher && other != UnitRole.Shaman)
                || ((options & AttackOptions.NoShaman) != 0 && other == UnitRole.Shaman)
                || (world.Armageddon.IsActive && role == UnitRole.Firewarrior && other == UnitRole.Shaman))
            {
                return false;
            }

            int fight = world.Fights.FightOf(id);
            if (fight < 0 || world.Fights.Get(fight).Status != FightPhase.Engaged)
            {
                return true; // a pre-fight does not count
            }

            inFight = true;
            if ((options & AttackOptions.Shoot) != 0)
            {
                return true; // a shooter fires into fights (in the original: fighters are in its sight too)
            }

            ref Fight f = ref world.Fights.Get(fight);
            return canJoin && (f.SideA == tribe || f.SideB == tribe);
        }

        // PTI_TARGETS_IN_ALLOWED_VEHICLES: the seeker's type shoots at people riding vehicles. A flying hunter (the Angel of
        // Death) is the target of shooters only (in the original: a seeker of any type but the firewarrior or the angel skips
        // type 8): an order naming one ends at once for the others, so no melee unit walks under it to fight it.
        private static bool IsFlyingHunter(World world, in UnitData unit) =>
            unit.Activity.Kind == ActivityKinds.FlyingHunter || world.Definitions.Unit(unit.Definition).Role == UnitRole.AngelOfDeath;

        // None (the order's own check): any of the ordered units may shoot.
        private static bool ShootsHunters(World world, EntityId seeker) =>
            seeker.IsNone || (seeker.Kind == EntityKind.Unit && world.Entities.Units.IsAlive(seeker)
                && world.Definitions.Unit(world.Entities.Units.Get(seeker).Definition).Combat.Has(CombatFlags.Ranged));

        private static bool TargetsRiders(World world, EntityId seeker) =>
            seeker.Kind == EntityKind.Unit && world.Entities.Units.IsAlive(seeker)
            && world.Definitions.Unit(world.Entities.Units.Get(seeker).Definition).Combat.Has(CombatFlags.TargetsInVehicles);

        /// <summary>
        /// The first target in scan order in the square of <paramref name="radiusCells"/> cells around <paramref name="centre"/>
        /// (rows from the low corner, each from its low end; on a cell its people, then the building whose body covers it when
        /// <see cref="AttackOptions.Buildings"/> is set); radius 0 is the centre cell alone. With a <paramref name="shooter"/> only
        /// what it sees counts (<see cref="RangedAttack.InSight"/>).
        /// </summary>
        public bool TryFirst(TribeId tribe, UnitRole role, bool preacherOnly, bool canJoin, AttackOptions options, CellCoord centre,
            int radiusCells, out EntityId target, EntityId shooter = default)
        {
            target = EntityId.None;
            if (radiusCells < 0)
            {
                return false;
            }

            MapMetrics metrics = _world.Map.Metrics;
            SpatialIndex units = _world.Entities.UnitIndex;
            int side = Math.Min((radiusCells * 2) + 1, metrics.CellsPerSide);
            int low = side == metrics.CellsPerSide ? 0 : -radiusCells;
            TribePresence people = _world.Entities.UnitTribes;
            byte enemies = EnemyMask(tribe);
            bool withBuildings = (options & AttackOptions.Buildings) != 0 && BuildingsNear(centre, radiusCells, enemies);
            EntityPool<UnitData> pool = _world.Entities.Units;
            for (int dz = 0; dz < side; dz++)
            {
                for (int dx = 0; dx < side; dx++)
                {
                    CellCoord at = metrics.WrapCell(centre.X + low + dx, centre.Z + low + dz);
                    int cell = metrics.CellIndex(at);

                    // Targets need an enemy owner: a block with no enemy bit holds none, so the scan jumps past it (same order).
                    bool peopleHere = (people.MaskAtCell(cell) & enemies) != 0;
                    if (!peopleHere && !withBuildings)
                    {
                        dx += TribePresence.RestOfBlock(at.X, side - 1 - dx);
                        continue;
                    }

                    int first = peopleHere ? units.First(cell) : SpatialIndex.None;
                    for (int slot = first; slot != SpatialIndex.None; slot = units.Next(slot))
                    {
                        if ((TribePresence.BitOf(pool.AtSlot(slot).Owner) & enemies) == 0)
                        {
                            continue; // not an enemy: IsUnitTarget would say no (cheap test first, dense own crowds)
                        }

                        EntityId id = pool.IdAt(slot);
                        if (IsUnitTarget(_world, tribe, role, preacherOnly, canJoin, options, id, out _, shooter) && Sees(shooter, id))
                        {
                            target = id;
                            return true;
                        }
                    }

                    if (withBuildings && TryBuildingOn(at, tribe, out EntityId building) && Sees(shooter, building))
                    {
                        target = building;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// The attack order's pick for <paramref name="seeker"/> in the square of <paramref name="radiusCells"/> around
        /// <paramref name="centre"/>: by distance from the seeker in buckets of 512 units from the nearest, in a bucket a fight
        /// to join, then a person, then a building; pass 0 skips targets with as many attackers as they take, pass 1 does not.
        /// </summary>
        public bool TryPick(EntityId seeker, bool preacherOnly, AttackOptions options, WorldCoord centre, int radiusCells, out EntityId target)
        {
            target = EntityId.None;
            ref UnitData s = ref _world.Entities.Units.Get(seeker);
            Populous.Simulation.Definitions.UnitStats definition = _world.Definitions.Unit(s.Definition);
            bool canJoin = !definition.Combat.Has(CombatFlags.JoinFightSpecial) && definition.Combat.MeleeDamage > 0;
            bool shoots = RangedAttack.IsShooter(_world, in s);
            if (shoots)
            {
                options |= AttackOptions.Shoot;
            }

            _seeker = seeker;
            int count = Collect(s.Owner, definition.Role, preacherOnly, canJoin, options, s.Transform.Position, centre, Math.Max(1, radiusCells));
            _seeker = EntityId.None;
            if (count == 0)
            {
                return false;
            }

            if (shoots)
            {
                return TryPickShot(seeker, count, out target);
            }

            long nearest = long.MaxValue;
            for (int i = 0; i < count; i++)
            {
                nearest = Math.Min(nearest, _distances[i]);
            }

            for (int pass = 0; pass < 2; pass++)
            {
                int best = -1;
                long bestBucket = long.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (pass == 0 && _world.Attackers.IsFull(_ids[i]))
                    {
                        continue;
                    }

                    long bucket = (_distances[i] - nearest) >> 9;
                    if (best < 0 || bucket < bestBucket || (bucket == bestBucket && _kinds[i] < _kinds[best]))
                    {
                        best = i;
                        bestBucket = bucket;
                    }
                }

                if (best >= 0)
                {
                    target = _ids[best];
                    return true;
                }
            }

            return false;
        }

        // Among what the shooter sees, the nearest person within rangedCloseUnits; else by kind (angels, shamans, shooters,
        // other people, buildings), the nearest of the first kind there is. Pass 0 skips targets with as many attackers as they
        // take.
        private bool TryPickShot(EntityId shooter, int count, out EntityId target)
        {
            target = EntityId.None;
            int close = _world.Definitions.Source.Behaviour.Combat.RangedCloseUnits;
            for (int pass = 0; pass < 2; pass++)
            {
                int best = -1;
                int bestRank = int.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if ((pass == 0 && _world.Attackers.IsFull(_ids[i])) || !Sees(shooter, _ids[i]))
                    {
                        continue;
                    }

                    int rank = _kinds[i] == KindBuilding ? ShotRankBuilding : _distances[i] < close ? ShotRankClose : ShotRankOf(_ids[i]);
                    if (best < 0 || rank < bestRank || (rank == bestRank && _distances[i] < _distances[best]))
                    {
                        best = i;
                        bestRank = rank;
                    }
                }

                if (best >= 0)
                {
                    target = _ids[best];
                    return true;
                }
            }

            return false;
        }

        private const int ShotRankClose = 0;
        private const int ShotRankBuilding = 6;

        private int ShotRankOf(EntityId unit)
        {
            Populous.Simulation.Definitions.UnitStats type = _world.Definitions.Unit(_world.Entities.Units.Get(unit).Definition);
            if (type.Role == UnitRole.AngelOfDeath)
            {
                return 1;
            }

            if (type.Role == UnitRole.Shaman)
            {
                return 2;
            }

            return type.Combat.Has(CombatFlags.Ranged) ? 3 : 5; // 4: people in vehicles, who are not targets here yet
        }

        // No shooter: everything counts; else only what it sees.
        private bool Sees(EntityId shooter, EntityId target) =>
            shooter.IsNone || RangedAttack.InSight(_world, in _world.Entities.Units.Get(shooter), target);

        // Candidates in scan order (as many as fit), with their distance in world units from the seeker and their kind.
        private int Collect(TribeId tribe, UnitRole role, bool preacherOnly, bool canJoin, AttackOptions options, WorldCoord from, WorldCoord centre,
            int radiusCells)
        {
            MapMetrics metrics = _world.Map.Metrics;
            SpatialIndex units = _world.Entities.UnitIndex;
            CellCoord c = metrics.CellOf(centre);
            int side = Math.Min((radiusCells * 2) + 1, metrics.CellsPerSide);
            int low = side == metrics.CellsPerSide ? 0 : -radiusCells;
            int count = 0;
            TribePresence people = _world.Entities.UnitTribes;
            byte enemies = EnemyMask(tribe);
            bool withBuildings = (options & AttackOptions.Buildings) != 0 && BuildingsNear(c, radiusCells, enemies);
            EntityPool<UnitData> pool = _world.Entities.Units;
            for (int dz = 0; dz < side && count < MaxCandidates; dz++)
            {
                for (int dx = 0; dx < side && count < MaxCandidates; dx++)
                {
                    CellCoord at = metrics.WrapCell(c.X + low + dx, c.Z + low + dz);
                    int cell = metrics.CellIndex(at);
                    bool peopleHere = (people.MaskAtCell(cell) & enemies) != 0;
                    if (!peopleHere && !withBuildings)
                    {
                        dx += TribePresence.RestOfBlock(at.X, side - 1 - dx);
                        continue;
                    }

                    int first = peopleHere ? units.First(cell) : SpatialIndex.None;
                    for (int slot = first; slot != SpatialIndex.None && count < MaxCandidates; slot = units.Next(slot))
                    {
                        if ((TribePresence.BitOf(pool.AtSlot(slot).Owner) & enemies) == 0)
                        {
                            continue;
                        }

                        EntityId id = pool.IdAt(slot);
                        if (IsUnitTarget(_world, tribe, role, preacherOnly, canJoin, options, id, out bool inFight, _seeker))
                        {
                            Add(ref count, id, metrics.DistanceUnits(from, _world.Entities.Units.Get(id).Transform.Position), inFight ? KindFight : KindUnit);
                        }
                    }

                    if (withBuildings && count < MaxCandidates && TryBuildingOn(at, tribe, out EntityId building) && !IsCollected(building, count))
                    {
                        Add(ref count, building, metrics.DistanceUnits(from, _world.Entities.Buildings.Get(building).Transform.Position), KindBuilding);
                    }
                }
            }

            return count;
        }

        // The enemy building whose body covers the cell (not where it stands).
        private bool TryBuildingOn(CellCoord cell, TribeId tribe, out EntityId building)
        {
            building = EntityId.None;
            if (!_world.Footprints.TryGetBuilding(cell, out int slot))
            {
                return false;
            }

            building = _world.Entities.Buildings.IdAt(slot);
            return IsBuildingTarget(_world, tribe, building);
        }

        private bool IsCollected(EntityId building, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_ids[i] == building)
                {
                    return true;
                }
            }

            return false;
        }

        // Cheap test before reading cells: may a building of one of the enemies cover a cell of the square? Presence blocks know
        // where a building stands, so the square grows by the largest footprint.
        private bool BuildingsNear(CellCoord centre, int radiusCells, byte enemies)
        {
            MapMetrics metrics = _world.Map.Metrics;
            TribePresence built = _world.Entities.BuildingTribes;
            int reach = Math.Min(radiusCells + _world.Definitions.LargestFootprintRadius, metrics.CellsPerSide >> 1);
            for (int dz = -reach; ; dz = Math.Min(dz + TribePresence.BlockCells, reach))
            {
                for (int dx = -reach; ; dx = Math.Min(dx + TribePresence.BlockCells, reach))
                {
                    if ((built.MaskAtCell(metrics.CellIndex(metrics.WrapCell(centre.X + dx, centre.Z + dz))) & enemies) != 0)
                    {
                        return true;
                    }

                    if (dx == reach)
                    {
                        break;
                    }
                }

                if (dz == reach)
                {
                    return false;
                }
            }
        }

        // The presence bits (TribePresence.BitOf) of the tribes that are enemies of tribe.
        private byte EnemyMask(TribeId tribe)
        {
            byte mask = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (_world.Relations.AreEnemies(tribe, TribeId.FromRaw(raw)))
                {
                    mask |= (byte)(1 << (raw - 1));
                }
            }

            return mask;
        }

        private void Add(ref int count, EntityId id, int distance, int kind)
        {
            _ids[count] = id;
            _distances[count] = distance;
            _kinds[count] = (byte)kind;
            count++;
        }
    }
}
