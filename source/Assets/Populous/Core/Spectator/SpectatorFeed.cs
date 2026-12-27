using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Spectator;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;
using Populous.Simulation.Tribes;
using Populous.Simulation.Worship;

namespace Populous.Spectator
{
    /// <summary>
    /// Turns the frame's simulation events into interest events (plan F19.7 §3.2) and sums them into a
    /// <see cref="HotspotTracker"/>. Read only: it never changes the match. Places come from the event or from the entity it
    /// names; a shaman's death uses where she stood the frame before (she is gone by then); endings use the tribe's
    /// reincarnation site. Kinds the catalog lacks are skipped.
    /// </summary>
    public sealed class SpectatorFeed : ISimEventListener
    {
        private readonly IWorldView _world;
        private readonly HotspotTracker _spots;
        private readonly SpectatorCatalog _catalog;
        private readonly int _battle;
        private readonly int _battleJoined;
        private readonly int _buildingDamaged;
        private readonly int _buildingDestroyed;
        private readonly int _buildingFirst;
        private readonly int _spell;
        private readonly int _shamanDied;
        private readonly int _shamanReborn;
        private readonly int _shamanImprisoned;
        private readonly int _shamanFreed;
        private readonly int _conversion;
        private readonly int _worship;
        private readonly int _gaveUp;
        private readonly int _defeated;
        private readonly int _won;
        private readonly int _firstContact;
        private readonly int[] _spellPoints;
        private readonly int[] _buildingFactor;
        private readonly bool[] _built;
        private readonly int _buildingCount;
        private readonly WorldCoord[] _shamanAt = new WorldCoord[TribeId.MaxTribes + 1];
        private readonly bool[] _shamanKnown = new bool[TribeId.MaxTribes + 1];
        private readonly ushort[] _met = new ushort[TribeId.MaxTribes + 1]; // bit = raw of a tribe already fought (first contact)

        /// <summary>A feed reading <paramref name="world"/> into <paramref name="hotspots"/>.</summary>
        public SpectatorFeed(IWorldView world, HotspotTracker hotspots)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _spots = hotspots ?? throw new ArgumentNullException(nameof(hotspots));
            _catalog = hotspots.Catalog;
            _battle = _catalog.IndexOf(InterestKinds.Battle);
            _battleJoined = _catalog.IndexOf(InterestKinds.BattleJoined);
            _buildingDamaged = _catalog.IndexOf(InterestKinds.BuildingDamaged);
            _buildingDestroyed = _catalog.IndexOf(InterestKinds.BuildingDestroyed);
            _buildingFirst = _catalog.IndexOf(InterestKinds.BuildingFirst);
            _spell = _catalog.IndexOf(InterestKinds.Spell);
            _shamanDied = _catalog.IndexOf(InterestKinds.ShamanDied);
            _shamanReborn = _catalog.IndexOf(InterestKinds.ShamanReborn);
            _shamanImprisoned = _catalog.IndexOf(InterestKinds.ShamanImprisoned);
            _shamanFreed = _catalog.IndexOf(InterestKinds.ShamanFreed);
            _conversion = _catalog.IndexOf(InterestKinds.Conversion);
            _worship = _catalog.IndexOf(InterestKinds.WorshipStarted);
            _gaveUp = _catalog.IndexOf(InterestKinds.GaveUp);
            _defeated = _catalog.IndexOf(InterestKinds.TribeDefeated);
            _won = _catalog.IndexOf(InterestKinds.TribeWon);
            _firstContact = _catalog.IndexOf(InterestKinds.FirstContact);

            GameDefinitions source = world.Definitions?.Source;
            IReadOnlyList<SpellDefinition> spells = source?.Spells;
            int spellFallback = _spell >= 0 ? _catalog.Kinds[_spell].Weight : 0;
            _spellPoints = new int[spells?.Count ?? 0];
            for (int i = 0; i < _spellPoints.Length; i++)
            {
                _spellPoints[i] = _catalog.SpellWeight(spells[i].Id, spellFallback);
            }

            IReadOnlyList<BuildingDefinition> buildings = source?.Buildings;
            _buildingCount = buildings?.Count ?? 0;
            _buildingFactor = new int[_buildingCount];
            for (int i = 0; i < _buildingCount; i++)
            {
                _buildingFactor[i] = _catalog.BuildingFactor(buildings[i].Id);
            }

            _built = new bool[(TribeId.MaxTribes + 1) * _buildingCount];
            Log = new SpectatorLog(_catalog);
        }

        /// <summary>The lines of the spectator's event feed (plan F19.7 P8).</summary>
        public SpectatorLog Log { get; }

        /// <summary>Interest events summed so far (the debug view's counter).</summary>
        public int Produced { get; private set; }

        /// <summary>The hotspots it feeds.</summary>
        public HotspotTracker Hotspots => _spots;

        /// <summary>Feeds an interest event that does not come from a <see cref="SimEvent"/> (AI intent, PR D): hotspot + log line.</summary>
        public void Add(in InterestEvent e)
        {
            if (e.Kind < 0 || e.Points <= 0)
            {
                return;
            }

            int spot = _spots.Add(in e);
            if (spot != 0)
            {
                Produced++;
                Log.Note(in e, spot, _spots.LastBorn, _spots.NowMs);
            }
        }

        /// <inheritdoc/>
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                Read(in events[i]);
            }

            SampleShamans();
        }

        /// <summary>
        /// Notes where every shaman stands, for a death reported after she is gone. Call once per frame (frames without
        /// events do not reach <see cref="OnEvents"/>); <see cref="OnEvents"/> also notes them after reading its events.
        /// </summary>
        public void SampleShamans()
        {
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                if (WorldLookup.TryShaman(_world, TribeId.FromRaw(raw), out WorldCoord at))
                {
                    _shamanAt[raw] = at;
                    _shamanKnown[raw] = true;
                }
            }
        }

        private void Read(in SimEvent e)
        {
            ushort kind = e.Kind.Value;
            if (kind == CombatEvents.FightStarted.Value)
            {
                OnFight(_battle, e.B, e.C); // B attacker, C target
            }
            else if (kind == CombatEvents.FightJoined.Value)
            {
                OnFight(_battleJoined, e.B, 0); // B the unit
            }
            else if (kind == SimEventKinds.BuildingDamaged.Value)
            {
                OnBuilding(_buildingDamaged, in e);
            }
            else if (kind == SimEventKinds.BuildingDestroyed.Value)
            {
                OnDestroyed(in e);
            }
            else if (kind == SimEventKinds.BuildingCompleted.Value)
            {
                OnCompleted(in e);
            }
            else if (kind == Casting.Cast.Value)
            {
                OnCast(in e); // A tribe, B spell, C x, D z (raw)
            }
            else if (kind == ShamanLife.Died.Value)
            {
                OnShamanDied(in e); // A tribe, B killer
            }
            else if (kind == ShamanLife.Reborn.Value)
            {
                // A tribe, B unit (low bits), C x, D z (raw)
                Post(_shamanReborn, WorldCoord.FromRaw((int)e.C, (int)e.D), Points(_shamanReborn), WorldLookup.Tribe(e.A),
                    TribeId.Neutral, EntityId.None);
            }
            else if (kind == CombatEvents.ShamanImprisoned.Value)
            {
                OnUnit(_shamanImprisoned, e.A);
            }
            else if (kind == CombatEvents.ShamanFreed.Value)
            {
                OnUnit(_shamanFreed, e.A);
            }
            else if (kind == CombatEvents.UnitConverted.Value)
            {
                OnUnit(_conversion, e.A); // A the new unit
            }
            else if (kind == SiteEvents.WorshipStarted.Value)
            {
                OnWorship(in e); // A trigger, B tribe
            }
            else if (kind == GiveUpHandler.GaveUp.Value)
            {
                OnEnding(_gaveUp, WorldLookup.Tribe(e.A), false, default);
            }
            else if (kind == CombatEvents.TribeDefeated.Value)
            {
                // B/C its site's centre in units, D 1 when it had one
                OnEnding(_defeated, WorldLookup.Tribe(e.A), e.D == 1, WorldCoord.FromUnits((int)e.B, (int)e.C));
            }
            else if (kind == CombatEvents.TribeWon.Value)
            {
                OnEnding(_won, WorldLookup.Tribe(e.A), false, default);
            }
        }

        private int Points(int kind) => kind >= 0 ? _catalog.Kinds[kind].Weight : 0;

        private void Post(int kind, WorldCoord at, int points, TribeId tribe, TribeId other, EntityId subject,
            int detail = InterestEvent.NoDetail)
        {
            if (kind < 0 || points <= 0)
            {
                return;
            }

            var e = new InterestEvent(kind, at, points, tribe, other, subject, detail);
            Add(in e);
        }

        private void OnFight(int kind, long unit, long target)
        {
            if (kind < 0 || !WorldLookup.TryEntity(_world, unit, out WorldCoord at, out TribeId tribe))
            {
                return;
            }

            TribeId other = TribeId.Neutral;
            if (target != 0 && WorldLookup.TryEntity(_world, target, out _, out TribeId t))
            {
                other = t;
            }

            EntityId.TryFromRaw((ulong)unit, out EntityId subject);
            if (kind == _battle)
            {
                FirstContact(at, tribe, other, subject);
            }

            Post(kind, at, Points(kind), tribe, other, subject);
        }

        // The first fight between two tribes (either side started it): one event, before the battle's.
        private void FirstContact(WorldCoord at, TribeId tribe, TribeId other, EntityId subject)
        {
            if (_firstContact < 0 || tribe.IsNeutral || other.IsNeutral || tribe == other || (_met[tribe.Raw] & (1 << other.Raw)) != 0)
            {
                return;
            }

            _met[tribe.Raw] |= (ushort)(1 << other.Raw);
            _met[other.Raw] |= (ushort)(1 << tribe.Raw);
            Post(_firstContact, at, Points(_firstContact), tribe, other, subject);
        }

        private void OnUnit(int kind, long unit)
        {
            if (kind < 0 || !WorldLookup.TryEntity(_world, unit, out WorldCoord at, out TribeId tribe))
            {
                return;
            }

            EntityId.TryFromRaw((ulong)unit, out EntityId subject);
            Post(kind, at, Points(kind), tribe, TribeId.Neutral, subject);
        }

        private int Scaled(int kind, int definition)
        {
            int points = Points(kind);
            return (uint)definition < (uint)_buildingCount ? (int)((long)points * _buildingFactor[definition] / 1000) : points;
        }

        private bool OnBuilding(int kind, in SimEvent e)
        {
            EntityId building = BuildingEvents.ReadBuilding(in e);
            if (kind < 0 || !WorldLookup.TryEntity(_world, building, out WorldCoord at, out TribeId owner))
            {
                return false;
            }

            Post(kind, at, Scaled(kind, (int)e.B), owner, TribeId.Neutral, building, (int)e.B);
            return true;
        }

        private void OnDestroyed(in SimEvent e)
        {
            if (_buildingDestroyed < 0)
            {
                return;
            }

            BuildingDestroyedEvent d = BuildingDestroyedEvent.Read(in e);
            WorldCoord at = _spots.Metrics.CellCenter(d.Anchor);
            TribeId by = TribeId.Neutral;
            if (WorldLookup.TryEntity(_world, d.By, out _, out TribeId t))
            {
                by = t;
            }

            Post(_buildingDestroyed, at, Scaled(_buildingDestroyed, d.Definition.Value), d.Owner, by, EntityId.None, d.Definition.Value);
        }

        private void OnCompleted(in SimEvent e)
        {
            int definition = (int)e.B;
            TribeId owner = WorldLookup.Tribe(e.C);
            if (_buildingFirst < 0 || owner.IsNeutral || (uint)definition >= (uint)_buildingCount)
            {
                return;
            }

            int slot = owner.Raw * _buildingCount + definition;
            if (_built[slot])
            {
                return;
            }

            _built[slot] = OnBuilding(_buildingFirst, in e); // not found: the next completion is still the first
        }

        private void OnCast(in SimEvent e)
        {
            int spell = (int)e.B;
            if (_spell < 0 || (uint)spell >= (uint)_spellPoints.Length)
            {
                return;
            }

            Post(_spell, WorldCoord.FromRaw((int)e.C, (int)e.D), _spellPoints[spell], WorldLookup.Tribe(e.A), TribeId.Neutral, EntityId.None,
                spell);
        }

        private void OnShamanDied(in SimEvent e)
        {
            TribeId tribe = WorldLookup.Tribe(e.A);
            if (_shamanDied < 0 || tribe.IsNeutral)
            {
                return;
            }

            WorldCoord at;
            if (!WorldLookup.TryShaman(_world, tribe, out at))
            {
                if (!_shamanKnown[tribe.Raw])
                {
                    return;
                }

                at = _shamanAt[tribe.Raw];
            }

            Post(_shamanDied, at, Points(_shamanDied), tribe, WorldLookup.Tribe(e.B), EntityId.None);
        }

        private void OnWorship(in SimEvent e)
        {
            EntityId site = _world.SiteBindings != null ? _world.SiteBindings.SiteOf((int)e.A) : EntityId.None;
            if (_worship < 0 || site.IsNone || !TryScenery(site, out WorldCoord at))
            {
                return;
            }

            Post(_worship, at, Points(_worship), WorldLookup.Tribe(e.B), TribeId.Neutral, site);
        }

        private bool TryScenery(EntityId id, out WorldCoord at)
        {
            at = default;
            if (WorldLookup.TryEntity(_world, id, out at, out _))
            {
                return true;
            }

            if (_world.Entities != null && _world.Entities.Scenery.TryRead(id, out int slot))
            {
                at = _world.Entities.Scenery.Read(slot).Transform.Position;
                return true;
            }

            return false;
        }

        private void OnEnding(int kind, TribeId tribe, bool hasPlace, WorldCoord place)
        {
            if (kind < 0 || tribe.IsNeutral)
            {
                return;
            }

            WorldCoord at = place;
            if (!hasPlace && !(_world.Sites != null && _world.Sites.TryGetCentre(tribe, out at))
                && !WorldLookup.TryShaman(_world, tribe, out at))
            {
                if (!_shamanKnown[tribe.Raw])
                {
                    return;
                }

                at = _shamanAt[tribe.Raw];
            }

            Post(kind, at, Points(kind), tribe, TribeId.Neutral, EntityId.None);
        }
    }
}
