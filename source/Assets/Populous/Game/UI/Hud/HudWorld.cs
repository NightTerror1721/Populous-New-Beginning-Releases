using System;
using Populous.Core.Identity;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;
using Populous.Simulation.Tribes;

namespace Populous.UI.Hud
{
    /// <summary>
    /// <see cref="IHudWorld"/> over a match's <see cref="IWorldView"/> (plan F13.1). Once per new simulation tick
    /// (<see cref="Refresh"/>, called by <see cref="HudRoot"/> each frame) it takes a cheap fingerprint of each watched kind of
    /// data (a few dozen fields of the local tribe) and moves that kind's version when it differs; the terrain moves on the
    /// simulation's terrain events. The simulation is not touched: no stamps in its code, no cost to it. No allocation after
    /// <see cref="Bind"/>.
    /// </summary>
    public sealed class HudWorld : IHudWorld, ISimEventListener
    {
        private readonly HudStamps _stamps = new HudStamps();
        private readonly TribeId[] _tribes = new TribeId[TribeId.MaxTribes];
        private IWorldView _view;
        private TribeId _local;
        private int _tribeCount;
        private long _observedTick = long.MinValue;
        private bool _terrainChanged;

        /// <inheritdoc/>
        public bool HasMatch => _view != null;

        /// <inheritdoc/>
        public long Tick => _view != null ? _view.Tick : 0;

        /// <inheritdoc/>
        public TribeId LocalTribe => _local;

        /// <inheritdoc/>
        public IWorldView View => _view;

        /// <inheritdoc/>
        public ISpellBookView Spells => _view?.Spells;

        /// <inheritdoc/>
        public ReadOnlySpan<TribeId> TribesInLevel => new ReadOnlySpan<TribeId>(_tribes, 0, _tribeCount);

        /// <summary>Watches <paramref name="view"/> for the player of <paramref name="local"/>; every version moves on the next refresh.</summary>
        public void Bind(IWorldView view, TribeId local)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _local = local;
            _stamps.Reset();
            _observedTick = long.MinValue;
            _terrainChanged = true;
            TerrainChanges.Reset();
            Refresh();
        }

        /// <summary>Stops watching (the match ended).</summary>
        public void Unbind()
        {
            _view = null;
            _tribeCount = 0;
        }

        /// <inheritdoc/>
        public long Version(HudDataKind kind) => _stamps.Version(kind);

        /// <inheritdoc/>
        public HudTerrainChanges TerrainChanges { get; } = new HudTerrainChanges();

        /// <inheritdoc/>
        public Populous.Simulation.Tribes.FollowerCensus Census => _view?.Census(LocalArea);

        /// <inheritdoc/>
        public Populous.Simulation.Tribes.IFollowerArea LocalArea { get; set; }

        /// <inheritdoc/>
        public ref readonly TribeEconomyState Economy(TribeId tribe) => ref _view.Tribes[tribe];

        /// <summary>Takes the fingerprints when the simulation moved on since the last call; cheap otherwise.</summary>
        public void Refresh()
        {
            if (_view == null)
            {
                return;
            }

            if (_terrainChanged)
            {
                _terrainChanged = false;
                _stamps.Touch(HudDataKind.Terrain);
            }

            long tick = _view.Tick;
            if (tick == _observedTick)
            {
                return;
            }

            _observedTick = tick;
            Observe();
        }

        /// <summary>Takes every fingerprint now, whatever the tick (tests; <see cref="Refresh"/> calls it once per tick).</summary>
        internal void Observe()
        {
            _stamps.Observe(HudDataKind.Economy, EconomyPrint());
            _stamps.Observe(HudDataKind.Spells, SpellsPrint());
            _stamps.Observe(HudDataKind.Buildings, BuildingsPrint());
            _stamps.Observe(HudDataKind.Selection, (ulong)_view.Selection.VersionOf(_local));
            var census = default(HudFingerprint);
            census.Add(Census.Version);
            census.Add(LocalArea != null);
            _stamps.Observe(HudDataKind.Census, census.Value);
            if (_stamps.Observe(HudDataKind.Tribes, TribesPrint()))
            {
                CollectTribes();
            }
        }

        /// <inheritdoc/>
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind == SpellCharging.Given && _view != null && events[i].A == _local.Raw)
                {
                    _stamps.Touch(HudDataKind.ManaGiven);
                }
                else if (events[i].Kind == SimEventKinds.TerrainChanged)
                {
                    _terrainChanged = true;
                    if (_view != null)
                    {
                        TerrainChanges.Add(TerrainChangedEvent.ReadRegion(events[i], _view.Map.Metrics));
                    }
                }
            }
        }

        private ulong EconomyPrint()
        {
            ref readonly TribeEconomyState e = ref _view.Tribes[_local];
            var print = default(HudFingerprint);
            print.Add(e.Mana);
            print.Add(e.People);
            print.Add(e.MaxPopulation);
            print.Add(e.Housing);
            print.Add(e.PlansInProgress);
            print.Add(e.Buildings);
            print.Add(e.TrainingOff);
            return print.Value;
        }

        private ulong SpellsPrint()
        {
            ISpellBookView book = _view.Spells;
            var print = default(HudFingerprint);
            print.Add(book.IsInfinite(_local));
            print.Add(book.ChargingOnlySpell(_local));
            for (int s = 0; s < book.SpellCount; s++)
            {
                ref readonly TribeSpellState state = ref book.State(_local, s);
                print.Add((long)state.Availability);
                print.Add(state.Charges);
                print.Add(state.BonusCharges);
                print.Add(state.Progress);
                print.Add(state.Paused);
            }

            return print.Value;
        }

        private ulong BuildingsPrint()
        {
            ITribeEconomyView tribes = _view.Tribes;
            int count = _view.Definitions.BuildingCount;
            var print = default(HudFingerprint);
            for (int b = 0; b < count; b++)
            {
                DefinitionIndex index = DefinitionIndex.FromInt(b);
                print.Add(tribes.IsAvailable(_local, index));
                print.Add(tribes.UsesOf(_local, index));
            }

            return print.Value;
        }

        private ulong TribesPrint()
        {
            ITribeEconomyView tribes = _view.Tribes;
            var print = default(HudFingerprint);
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                ref readonly TribeEconomyState e = ref tribes[TribeId.FromRaw(raw)];
                print.Add(e.InPlay);
                print.Add(e.Defeated);
                print.Add(e.Won);
            }

            return print.Value;
        }

        private void CollectTribes()
        {
            ITribeEconomyView tribes = _view.Tribes;
            _tribeCount = 0;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                if (tribes[tribe].InPlay || tribe == _local)
                {
                    _tribes[_tribeCount++] = tribe;
                }
            }
        }
    }
}
