using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Definitions;
using Populous.Simulation.Buildings;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Orders;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Armageddon
{
    /// <summary>
    /// Starts Armageddon: with at least <c>minTribes</c> tribes standing and the mode off, snaps the centre to its cell, gives
    /// each tribe in its slot, clears the world, turns buildings into people, draws random armies when asked, musters every
    /// army at its tribe's reincarnation site scaled to the cap in rank order, and puts each shaman there (recreated when
    /// dead). Everyone ends in <see cref="ActivityKinds.ArmageddonReady"/>, unseen; the Armageddon system takes it from there.
    /// One-off: allocates.
    /// </summary>
    public static class ArmageddonStarter
    {
        private const int Fraction = 12; // the muster's scale, a 12-bit fraction (0x78000 / M)

        /// <summary>
        /// Starts the mode at <paramref name="at"/>; false (nothing changed) when it is on already or too few tribes stand.
        /// </summary>
        public static bool TryStart(World world, WorldCoord at, TribeId caster, bool randomArmies, long tick, ISimEventWriter events)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            ArmageddonState state = world.Armageddon;
            ArmageddonRules rules = world.Definitions.Source.Armageddon;
            if (state.IsActive || CountStanding(world) < Math.Max(2, rules.MinTribes))
            {
                return false;
            }

            MapMetrics metrics = world.Map.Metrics;
            CellCoord cell = metrics.CellOf(metrics.Wrap(at));
            state.Begin(metrics.CellCenter(cell), caster, randomArmies);
            int k = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (world.Tribes.IsStanding(tribe))
                {
                    state.AddSlot(tribe, ArenaLayout.Heading(rules, k++));
                }
            }

            var tally = new Tally(world.Definitions.UnitCount);
            ClearVehicles(world, tick, events);
            ClearBuildings(world, state, rules, tally, tick, events); // occupants out first, so the people pass counts them
            ClearPeople(world, state, randomArmies ? null : tally);
            ClearScenery(world, rules);
            ClearEffects(world, rules);
            world.Projectiles.Clear();
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                world.Selection.Clear(TribeId.FromRaw(raw));
            }

            if (randomArmies)
            {
                DrawRandomArmies(world, state, rules, tally);
            }

            Muster(world, state, rules, tally, tick, events);
            events?.Emit(ArmageddonEvents.StartedEvent(tick, metrics.CellIndex(cell), caster, state.SlotCount, randomArmies));
            return true;
        }

        /// <summary>Tribes standing (the original: tribes still in).</summary>
        public static int CountStanding(World world)
        {
            int n = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (world.Tribes.IsStanding(TribeId.FromRaw(raw)))
                {
                    n++;
                }
            }

            return n;
        }

        // Vehicles go (the original deletes every thing of another class); their riders get off first, so the people pass
        // below.
        private static void ClearVehicles(World world, long tick, ISimEventWriter events)
        {
            EntityPool<VehicleData> vehicles = world.Entities.Vehicles;
            for (int slot = 0; slot < vehicles.HighWater; slot++)
            {
                if (!vehicles.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = vehicles.IdAt(slot);
                world.Crew.LeaveAll(world, id, true, tick, events);
                world.Entities.RequestDestroy(id);
            }
        }

        // Wild people and angels are killed; every other person of a tribe with a slot is counted (by kind, the muster's types
        // 2–6; ghosts and the dying not) and deleted, shamans but for their dying or ghost bodies kept; other creatures go.
        // With random armies the people go uncounted.
        private static void ClearPeople(World world, ArmageddonState state, Tally tally)
        {
            EntityPool<UnitData> units = world.Entities.Units;
            MatchDefinitions definitions = world.Definitions;
            Pieces.PieceContent content = definitions.Content;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = units.IdAt(slot);
                ref UnitData unit = ref units.AtSlot(slot);
                if (units.IsDestroyRequested(id) || (content != null && content.IsSoul(in unit)))
                {
                    continue;
                }

                UnitRole role = definitions.Unit(unit.Definition).Role;
                if (role == UnitRole.Wild || role == UnitRole.AngelOfDeath)
                {
                    if (unit.Life == UnitLife.Alive && !world.Harm.Kill(id, new DamageSource(TribeId.Neutral, EntityId.None, -1)))
                    {
                        world.Entities.RequestDestroy(id);
                    }

                    continue;
                }

                if (role == UnitRole.Creature)
                {
                    world.Entities.RequestDestroy(id);
                    continue;
                }

                if (unit.Owner.IsNeutral || state.OrderOf(unit.Owner) < 0)
                {
                    continue; // a tribe out of the match keeps what it has left
                }

                bool counted = unit.Life == UnitLife.Alive && !unit.Statuses.Has(Statuses.StatusModifierKind.Ghost);
                if (role == UnitRole.Shaman)
                {
                    if (!counted)
                    {
                        world.Entities.RequestDestroy(id); // her shaman is recreated at the site
                    }

                    continue;
                }

                if (counted && tally != null)
                {
                    tally.Add(unit.Owner, unit.Definition.Value, 1);
                }

                world.Entities.RequestDestroy(id);
            }
        }

        // Every building goes without collapsing, its occupants put out; a building of a tribe with a slot gives its people
        // (under construction too). A plan stays when building has started (its wood), else it is erased; plans give nobody.
        private static void ClearBuildings(World world, ArmageddonState state, ArmageddonRules rules, Tally tally, long tick, ISimEventWriter events)
        {
            MatchDefinitions definitions = world.Definitions;
            int[] giveUnit = new int[definitions.BuildingCount];
            int[] giveCount = new int[definitions.BuildingCount];
            for (int i = 0; i < rules.BuildingPeople.Count; i++)
            {
                ArmageddonPeople p = rules.BuildingPeople[i];
                if (definitions.TryFindBuilding(p.Building, out DefinitionIndex b) && definitions.TryFindUnit(p.Unit, out DefinitionIndex u))
                {
                    giveUnit[b.Value] = u.Value;
                    giveCount[b.Value] = p.Count;
                }
            }

            EntityPool<BuildingData> buildings = world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                EntityId id = buildings.IdAt(slot);
                ref BuildingData building = ref buildings.AtSlot(slot);
                if (buildings.IsDestroyRequested(id))
                {
                    continue;
                }

                if (building.Phase == BuildingPhase.Plan)
                {
                    if (building.Wood <= 0)
                    {
                        BuildingSpawner.Remove(world, id, tick, events);
                    }

                    continue;
                }

                int def = building.Definition.Value;
                if (giveCount[def] > 0 && !building.Owner.IsNeutral && state.OrderOf(building.Owner) >= 0)
                {
                    tally.Add(building.Owner, giveUnit[def], giveCount[def]);
                }

                BuildingSpawner.Remove(world, id, tick, events);
            }
        }

        // Scenery goes but for the kept kinds (model 10 fire, 12 pillar).
        private static void ClearScenery(World world, ArmageddonRules rules)
        {
            MatchDefinitions definitions = world.Definitions;
            bool[] keep = new bool[definitions.SceneryCount];
            for (int i = 0; i < rules.KeepScenery.Count; i++)
            {
                if (definitions.TryFindScenery(rules.KeepScenery[i], out DefinitionIndex s))
                {
                    keep[s.Value] = true;
                }
            }

            EntityPool<SceneryData> scenery = world.Entities.Scenery;
            for (int slot = 0; slot < scenery.HighWater; slot++)
            {
                if (scenery.IsAliveSlot(slot) && !keep[scenery.AtSlot(slot).Definition.Value])
                {
                    world.Entities.RequestDestroy(scenery.IdAt(slot));
                }
            }
        }

        // Effects end but for the kept ones (the original models 5 burn-cell-obstacles and 86 the Armageddon itself).
        private static void ClearEffects(World world, ArmageddonRules rules)
        {
            Pieces.PieceContent content = world.Definitions.Content;
            int[] kept = new int[rules.KeepEffects.Count];
            for (int i = 0; i < kept.Length; i++)
            {
                kept[i] = content != null && content.TryFindEffect(rules.KeepEffects[i], out int e) ? e : -1;
            }

            EntityPool<EffectData> effects = world.Entities.Effects;
            for (int slot = 0; slot < effects.HighWater; slot++)
            {
                if (!effects.IsAliveSlot(slot) || effects.IsDestroyRequested(effects.IdAt(slot)))
                {
                    continue;
                }

                if (Array.IndexOf(kept, effects.AtSlot(slot).Definition.Value) < 0)
                {
                    world.EffectServices.End(effects.IdAt(slot));
                }
            }
        }

        // Per tribe in, each kind k of the list gets rand(k) + k people (40–79 braves, 10–19 warriors…).
        private static void DrawRandomArmies(World world, ArmageddonState state, ArmageddonRules rules, Tally tally)
        {
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (state.OrderOf(tribe) < 0)
                {
                    continue;
                }

                for (int i = 0; i < rules.RandomArmy.Count; i++)
                {
                    ArmageddonPeople p = rules.RandomArmy[i];
                    if (p.Count > 0 && world.Definitions.TryFindUnit(p.Unit, out DefinitionIndex u))
                    {
                        tally.Add(tribe, u.Value, world.Rng.NextInt(p.Count) + p.Count);
                    }
                }
            }
        }

        // M = the largest army; above the cap each count is scaled by cap / M (12-bit fraction), at least 1 when it had any.
        // The people are created at the site in rank order (the rank list, then any other kind), unseen; the batch is the army
        // / 180, at least 1. The shaman comes back there too.
        private static void Muster(World world, ArmageddonState state, ArmageddonRules rules, Tally tally, long tick, ISimEventWriter events)
        {
            MatchDefinitions definitions = world.Definitions;
            int cap = rules.MaxPerTribe;
            if (rules.MaxTotal > 0 && state.SlotCount > 0)
            {
                cap = Math.Min(cap, Math.Max(1, rules.MaxTotal / state.SlotCount));
            }

            int largest = 1;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (state.OrderOf(TribeId.FromRaw(raw)) >= 0)
                {
                    largest = Math.Max(largest, tally.Total(TribeId.FromRaw(raw)));
                }
            }

            int scale = largest > cap ? (cap << Fraction) / largest : 1 << Fraction;
            int[] order = RankKinds(definitions, rules);
            bool hasShaman = TryFindShaman(definitions, out DefinitionIndex fallbackShaman);
            var ground = new TerrainSampler(world.Map);
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (state.OrderOf(tribe) < 0)
                {
                    continue;
                }

                int heading = state.HeadingOf(tribe);
                if (world.Sites.TryGetCentre(tribe, out WorldCoord site))
                {
                    ArenaTerrain.Mound(world, rules, site); // the 1.5: effect 44 RAISE_LAND at the site before its people come
                }
                else
                {
                    site = ArenaLayout.ShamanPoint(world.Map.Metrics, state.Centre, heading, rules);
                }

                int altitude = ground.HeightAt(site);
                Angle facing = ArenaLayout.FacingCentre(heading);
                int population = 0;
                for (int i = 0; i < order.Length; i++)
                {
                    int n = tally.Count(tribe, order[i]);
                    if (n <= 0)
                    {
                        continue;
                    }

                    int scaled = Math.Max(1, (int)(((long)n * scale) >> Fraction));
                    for (int j = 0; j < scaled; j++)
                    {
                        if (!world.Entities.TryCreateUnit(DefinitionIndex.FromInt(order[i]), tribe, site, facing, altitude, tick, out EntityId id))
                        {
                            break; // the pool is full
                        }

                        Ready(world, id, tick, events);
                        state.AddPending(tribe, id);
                        population++;
                    }
                }

                state.SetArmy(tribe, population, Math.Max(1, population / Math.Max(1, rules.MovePerTurnDivisor)));
                MusterShaman(world, tribe, hasShaman, fallbackShaman, site, altitude, facing, tick, events);
            }
        }

        private static void MusterShaman(World world, TribeId tribe, bool hasFallback, DefinitionIndex fallback, WorldCoord site, int altitude, Angle facing,
            long tick, ISimEventWriter events)
        {
            EntityId shaman = world.ShamanLife.ShamanOf(tribe);
            if (shaman.IsNone)
            {
                if (!hasFallback || !world.ShamanLife.TryRecreate(tribe, fallback, site, out shaman))
                {
                    return;
                }
            }
            else
            {
                world.Entities.MoveUnit(shaman, site, altitude, facing, tick);
            }

            world.OrderQueues.Clear(shaman.Index);
            Ready(world, shaman, tick, events);
        }

        internal static void Ready(World world, EntityId id, long tick, ISimEventWriter events)
        {
            ref UnitData unit = ref world.Entities.Units.Get(id);
            unit.Selected = false;
            ActivityContext context = ActivityContext.For(world, id, tick, events);
            ActivityMachine.Change(in context, ref unit, ActivityKinds.ArmageddonReady, OrderHandle.None, ActivityExit.Replaced);
        }

        // The rank list's kinds first (in the original: warriors, braves, preachers, spies, firewarriors), then every other
        // person kind in definition order (mods), never shamans, wild people, creatures or angels.
        private static int[] RankKinds(MatchDefinitions definitions, ArmageddonRules rules)
        {
            int count = definitions.UnitCount;
            var listed = new bool[count];
            var order = new int[count];
            int n = 0;
            for (int i = 0; i < rules.RankOrder.Count; i++)
            {
                if (definitions.TryFindUnit(rules.RankOrder[i], out DefinitionIndex u) && !listed[u.Value] && IsArmyKind(definitions, u))
                {
                    listed[u.Value] = true;
                    order[n++] = u.Value;
                }
            }

            for (int u = 0; u < count; u++)
            {
                if (!listed[u] && IsArmyKind(definitions, DefinitionIndex.FromInt(u)))
                {
                    order[n++] = u;
                }
            }

            Array.Resize(ref order, n);
            return order;
        }

        private static bool IsArmyKind(MatchDefinitions definitions, DefinitionIndex unit)
        {
            UnitRole role = definitions.Unit(unit).Role;
            return role != UnitRole.Shaman && role != UnitRole.Wild && role != UnitRole.Creature && role != UnitRole.AngelOfDeath;
        }

        internal static bool TryFindShaman(MatchDefinitions definitions, out DefinitionIndex shaman)
        {
            for (int u = 0; u < definitions.UnitCount; u++)
            {
                shaman = DefinitionIndex.FromInt(u);
                if (definitions.Unit(shaman).Role == UnitRole.Shaman)
                {
                    return true;
                }
            }

            shaman = default;
            return false;
        }

        /// <summary>People per tribe and unit kind.</summary>
        private sealed class Tally
        {
            private readonly int _kinds;
            private readonly int[] _counts;

            public Tally(int kinds)
            {
                _kinds = kinds;
                _counts = new int[(TribeId.MaxTribes + 1) * Math.Max(1, kinds)];
            }

            public void Add(TribeId tribe, int kind, int n)
            {
                if ((uint)kind < (uint)_kinds)
                {
                    _counts[(tribe.Raw * _kinds) + kind] += n;
                }
            }

            public int Count(TribeId tribe, int kind) => _counts[(tribe.Raw * _kinds) + kind];

            public int Total(TribeId tribe)
            {
                int sum = 0;
                for (int k = 0; k < _kinds; k++)
                {
                    sum += _counts[(tribe.Raw * _kinds) + k];
                }

                return sum;
            }
        }
    }
}
