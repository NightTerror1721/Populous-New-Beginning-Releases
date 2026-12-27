using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// One reincarnation site per tribe (plan F9.15b; index = <see cref="TribeId.Raw"/>). Its area is marked in the footprint
    /// map: owned, never built on, and counted by the near-own placement rule. A level starts with the sites only marked; a
    /// wave (an effect of content, <c>economy.reincarnation.waves</c>) levels the area when the site moves and before a
    /// rebirth. The shaman's order, scripts (F15) and the console use this API; every change raises <c>site.created</c> /
    /// <c>site.moved</c> / <c>site.removed</c>. Hashed.
    /// </summary>
    public sealed class ReincarnationSites : IStateHashable, IReincarnationSitesView
    {
        /// <summary>Pass as a height to compute it like a moved site: the average of the square around the centre plus the raise.</summary>
        public const int AutoHeight = -1;

        private const int Slots = TribeId.MaxTribes + 1;

        private readonly ReincarnationSite[] _sites = new ReincarnationSite[Slots];
        private readonly bool[] _off = new bool[Slots];
        private readonly World _world;
        private int _moveShot = -2; // the content is fixed for the match (a reload makes a new world): found once
        private int _landing = -2;

        internal ReincarnationSites(World world, ReincarnationRules rules)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Pillars = new SitePillars(world, rules);
        }

        /// <summary>The sites' pillars.</summary>
        public SitePillars Pillars { get; }

        /// <summary>The numbers of <c>economy.reincarnation</c>.</summary>
        public ReincarnationRules Rules { get; }

        /// <summary>A tribe's site.</summary>
        public ref readonly ReincarnationSite this[TribeId tribe] => ref _sites[tribe.Raw];

        /// <summary>
        /// Level start: every tribe of the level gets its site at its shaman's cell (the first shaman the level places for it),
        /// or else at its start position; height = the ground under her (her altitude, not rounded). Only the area is marked:
        /// no wave, no pillars. Needs the tribes counted (<see cref="TribeEconomy.Recount"/>): a tribe with nobody gets no
        /// site.
        /// </summary>
        public void CreateAtLevelStart(LevelDefinition level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            var ground = new TerrainSampler(_world.Map);
            foreach (LevelTribe tribe in level.Tribes)
            {
                // A tribe the level gives nobody would lose its site on the first turn (the empty-tribe rule): it gets none.
                if (_world.Tribes[tribe.Id].People == 0)
                {
                    continue;
                }

                WorldCoord at = tribe.StartPosition;
                foreach (LevelPlacement placement in level.Placements)
                {
                    if (placement.Kind == EntityKind.Unit && placement.Owner == tribe.Id && IsShaman(placement.DefinitionId))
                    {
                        at = placement.Position;
                        break;
                    }
                }

                at = _world.Map.Metrics.Wrap(at);
                Create(tribe.Id, _world.Map.Metrics.CellOf(at), ground.HeightAt(at));
            }
        }

        /// <summary>
        /// A new site for a tribe without one (level start, or a script later): marks its area, nothing more. False when the
        /// tribe already has a site or is neutral. <see cref="AutoHeight"/> = the height of a moved site.
        /// </summary>
        public bool Create(TribeId tribe, CellCoord centre, int height)
        {
            if (tribe.IsNeutral || _sites[tribe.Raw].Active)
            {
                return false;
            }

            Place(tribe, centre, height);
            Emit(SimEventKinds.SiteCreated, tribe);
            return true;
        }

        /// <summary>
        /// The site goes to <paramref name="centre"/> at once (the swap of the shaman's order): the old area is unmarked, the
        /// new one marked. A running wave goes on. False when the tribe has no site.
        /// </summary>
        public bool Move(TribeId tribe, CellCoord centre, int height = AutoHeight)
        {
            if (tribe.IsNeutral || !_sites[tribe.Raw].Active)
            {
                return false;
            }

            Unmark(tribe);
            Place(tribe, centre, height);
            Emit(SimEventKinds.SiteMoved, tribe);
            return true;
        }

        /// <summary>
        /// Improvement for scripts and the console (and the player's order until the shaman walks to it): the site moves at
        /// once, its old pillars sink and new ones rise round the new centre, and the move wave
        /// (<see cref="ReincarnationRules.MoveWave"/>) starts there, a running wave ended first. While reincarnation is off it only moves.
        /// </summary>
        public bool Relocate(TribeId tribe, CellCoord centre, int height = AutoHeight)
        {
            if (!Move(tribe, centre, height))
            {
                return false;
            }

            EndWave(tribe);
            if (_off[tribe.Raw])
            {
                return true; // reincarnation off: the site only moves (no pillars, no wave)
            }

            Pillars.RaiseAll(tribe, _sites[tribe.Raw].Centre);
            StartWave(tribe, Rules.MoveWave, _sites[tribe.Raw].Centre, _sites[tribe.Raw].Height);
            return true;
        }

        /// <summary>
        /// Starts a wave effect (<paramref name="effect"/>, e.g. <see cref="ReincarnationRules.MoveWave"/>) for the tribe at
        /// <paramref name="at"/>: the site height becomes <paramref name="height"/> (or the moved height) rounded to
        /// <c>heightRound</c> within <c>minHeight</c> … <c>maxHeight</c>, and the wave levels to it. False with no site, the
        /// tribe's reincarnation off, a wave still running (the original's bit 0) or no such effect.
        /// </summary>
        public bool StartWave(TribeId tribe, string effect, CellCoord at, int height = AutoHeight)
        {
            if (tribe.IsNeutral || !_sites[tribe.Raw].Active || _off[tribe.Raw] || IsWaveRunning(tribe)
                || !_world.Definitions.Content.TryFindEffect(effect, out int index))
            {
                return false;
            }

            CellCoord wrapped = _world.Map.Metrics.WrapCell(at.X, at.Z);
            ref ReincarnationSite site = ref _sites[tribe.Raw];
            short rounded = (short)RoundHeight(height < 0 ? MovedHeight(wrapped) : height);
            short previous = site.Height;
            site.Height = rounded; // the wave levels to it from its first turn (written back before the spawn)
            // The effect stands at the site height itself (the rounded height, even below the land), not that high above the
            // ground as a spawn's height would put it.
            site.Wave = _world.EffectServices.Spawner.Spawn(index, new EffectSpawn
            {
                Owner = tribe, Beneficiary = tribe, Target = _world.Map.Metrics.CellCenter(wrapped),
            });
            if (site.Wave.IsNone)
            {
                site.Height = previous; // refused (pool full): nothing changes
            }
            else
            {
                _world.Entities.Effects.Get(site.Wave).Transform.Altitude = rounded;
            }

            return !site.Wave.IsNone;
        }

        /// <summary>
        /// The height a site moved to <paramref name="centre"/> takes: the average of the <c>moveHeightCells</c> square plus
        /// <c>moveHeightRaise</c>, rounded as a wave rounds it.
        /// </summary>
        public int MovedHeightAt(CellCoord centre) => RoundHeight(MovedHeight(_world.Map.Metrics.WrapCell(centre.X, centre.Z)));

        /// <summary>
        /// The projectile of a move's shots and the effect where they land (<see cref="ReincarnationRules.MoveShot"/>,
        /// <see cref="ReincarnationRules.PillarLanding"/>), found once; false when the content lacks either.
        /// </summary>
        public bool TryGetMoveShot(out int projectile, out int landing)
        {
            if (_moveShot == -2)
            {
                _moveShot = -1;
                var projectiles = _world.Definitions.Source.Projectiles;
                for (int i = 0; i < projectiles.Count; i++)
                {
                    if (string.Equals(projectiles[i].Id, Rules.MoveShot, StringComparison.Ordinal))
                    {
                        _moveShot = i;
                        break;
                    }
                }

                _landing = _world.Definitions.Content.TryFindEffect(Rules.PillarLanding, out int effect) ? effect : -1;
            }

            projectile = _moveShot;
            landing = _landing;
            return projectile >= 0 && landing >= 0;
        }

        /// <summary>False while the tribe's reincarnation is off (<see cref="SetEnabled"/>).</summary>
        public bool IsEnabled(TribeId tribe) => !tribe.IsNeutral && !_off[tribe.Raw];

        /// <summary>
        /// Switches the tribe's reincarnation off or on (in the original: a shaman held in a prison, lives used up, scripts).
        /// Off: the site keeps its centre and pillars, its area is unmarked and its wave ends; a dead shaman leaves no soul, a
        /// waiting one is not born, the site cannot be moved or levelled, and a site created or moved meanwhile is not marked.
        /// On: the flag clears and the area stays unmarked until the site moves (as the original's <c>SET_REINCARNATION
        /// ON</c>). Raises <c>site.switched</c> when it changes.
        /// </summary>
        public void SetEnabled(TribeId tribe, bool enabled)
        {
            if (tribe.IsNeutral || _off[tribe.Raw] == !enabled)
            {
                return;
            }

            _off[tribe.Raw] = !enabled;
            if (!enabled && _sites[tribe.Raw].Active)
            {
                Unmark(tribe);
                EndWave(tribe);
            }

            if (_world.Events != null)
            {
                ref readonly ReincarnationSite site = ref _sites[tribe.Raw];
                _world.Events.Emit(ReincarnationSiteEvent.Create(_world.Tick, SimEventKinds.SiteSwitched, tribe, site.Centre, enabled ? 1 : 0));
            }
        }

        /// <summary>True while the tribe's wave effect lives.</summary>
        public bool IsWaveRunning(TribeId tribe)
        {
            EntityId wave = _sites[tribe.Raw].Wave;
            return !wave.IsNone && _world.Entities.Effects.IsAlive(wave) && !_world.Entities.Effects.IsDestroyRequested(wave);
        }

        /// <summary>
        /// Removes a tribe's site (nobody left, lives out, Armageddon, scripts): the area is unmarked at once, the wave ends
        /// and the pillars sink one by one (<see cref="SitePillars.SinkInTurn"/>). False when it had none.
        /// </summary>
        public bool Remove(TribeId tribe)
        {
            if (tribe.IsNeutral || !_sites[tribe.Raw].Active)
            {
                return false;
            }

            Unmark(tribe);
            EndWave(tribe);
            Pillars.SinkInTurn(tribe);
            Emit(SimEventKinds.SiteRemoved, tribe);
            _sites[tribe.Raw] = default;
            return true;
        }

        /// <summary>Where the shaman comes back and the camera key H looks: the centre of the site's cell.</summary>
        public bool TryGetCentre(TribeId tribe, out WorldCoord point)
        {
            ref readonly ReincarnationSite site = ref _sites[tribe.Raw];
            point = site.Active ? _world.Map.Metrics.CellCenter(site.Centre) : default;
            return site.Active;
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(new ReadOnlySpan<ReincarnationSite>(_sites));
            for (int i = 0; i < Slots; i++)
            {
                hasher.Add(_off[i] ? 1u : 0u);
            }

            Pillars.AppendTo(ref hasher);
        }

        /// <summary>Forgets a wave that has ended (the site system, every turn).</summary>
        internal void ForgetEndedWave(TribeId tribe)
        {
            if (!_sites[tribe.Raw].Wave.IsNone && !IsWaveRunning(tribe))
            {
                _sites[tribe.Raw].Wave = EntityId.None;
            }
        }

        private void Place(TribeId tribe, CellCoord centre, int height)
        {
            CellCoord wrapped = _world.Map.Metrics.WrapCell(centre.X, centre.Z);
            ref ReincarnationSite site = ref _sites[tribe.Raw];
            site.Active = true;
            site.Centre = wrapped;
            site.Height = (short)Math.Min(height < 0 ? MovedHeight(wrapped) : height, HeightLayer.MaxHeight);
            site.Marked = !_off[tribe.Raw];
            if (site.Marked)
            {
                _world.Footprints.MarkSite(tribe, wrapped, Rules.AreaCells);
            }
        }

        private void EndWave(TribeId tribe)
        {
            if (IsWaveRunning(tribe))
            {
                _world.EffectServices.End(_sites[tribe.Raw].Wave);
            }

            _sites[tribe.Raw].Wave = EntityId.None;
        }

        /// <summary>The nearest multiple of <c>heightRound</c> 64 (a tie goes down), within <c>minHeight</c> 64 …
        /// <c>maxHeight</c> 1,024.</summary>
        public int RoundHeight(int height)
        {
            int round = Rules.HeightRound;
            if (round > 1)
            {
                height = (height + ((round - 1) / 2)) / round * round;
            }

            return Math.Min(Math.Max(height, Rules.MinHeight), Math.Min(Rules.MaxHeight, HeightLayer.MaxHeight));
        }

        private void Unmark(TribeId tribe)
        {
            ref ReincarnationSite site = ref _sites[tribe.Raw];
            if (site.Marked)
            {
                _world.Footprints.ClearSite(tribe, site.Centre, Rules.AreaCells);
                site.Marked = false;
            }
        }

        // A moved site's height: the average of the moveHeightCells square of points from moveHeightBack before the centre,
        // plus moveHeightRaise (in the original: 10 × 10 points, cells −3 … +6, + 10; as the original).
        private int MovedHeight(CellCoord centre)
        {
            int side = Math.Max(1, Rules.MoveHeightCells);
            int half = Rules.MoveHeightBack;
            long sum = 0;
            HeightLayer heights = _world.Map.Heights;
            for (int dz = 0; dz < side; dz++)
            {
                for (int dx = 0; dx < side; dx++)
                {
                    sum += heights[centre.X - half + dx, centre.Z - half + dz];
                }
            }

            return (int)(sum / (side * side)) + Rules.MoveHeightRaise;
        }

        private bool IsShaman(string definitionId) =>
            _world.Definitions.TryFindUnit(definitionId, out DefinitionIndex unit) && _world.Definitions.Unit(unit).Role == UnitRole.Shaman;

        private void Emit(SimEventKind kind, TribeId tribe)
        {
            if (_world.Events != null)
            {
                ref readonly ReincarnationSite site = ref _sites[tribe.Raw];
                _world.Events.Emit(ReincarnationSiteEvent.Create(_world.Tick, kind, tribe, site.Centre, site.Height));
            }
        }

        /// <inheritdoc />
        ISitePillarsView IReincarnationSitesView.Pillars => Pillars;

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_sites.Length);
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i].WriteState(writer);
            }

            writer.AddArray(_off);
            writer.Add(_moveShot);
            writer.Add(_landing);
            Pillars.WriteState(writer);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_sites.Length);
            for (int i = 0; i < _sites.Length; i++)
            {
                _sites[i].ReadState(reader);
            }

            reader.ReadArray(_off.AsSpan());
            _moveShot = reader.ReadInt();
            _landing = reader.ReadInt();
            Pillars.ReadState(reader);
        }
    }
}
