using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Resources;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The pillars of the reincarnation sites (plan F9.15b D6–D7). Each tribe has one slot per
    /// <see cref="ReincarnationRules.Pillars"/> offset, plus a leaving bank for the pillars still sinking after their slot was
    /// reused. A pillar is the scenery <c>pillarScenery</c> (variant = tribe − 1) on its cell's centre, facing away from the
    /// site centre (heading = atan2(pillar − centre)): it rises from <c>pillarDepth</c> 256 under the ground in
    /// <c>pillarRiseTurns</c> 16, stands (following the ground), and sinks back in <c>pillarSinkTurns</c> 32, then is removed.
    /// A removed site's pillars sink one every <c>pillarSinkEvery</c> 8 turns from the last slot (effect 77). Hashed.
    /// </summary>
    public sealed class SitePillars : IStateHashable, ISitePillarsView
    {
        /// <summary>Dust at a pillar's foot as it starts to rise (effect 51 <c>REIN_ROCK_DEBRIS</c>).</summary>
        public const string DustCue = "rein-rock-debris";

        /// <summary>The sound of a rising pillar, every second slot (0x9f).</summary>
        public const string RiseCue = "pillar-rise";

        /// <summary>A pillar starting to sink: sound 0xc5 and twice the dust.</summary>
        public const string SinkCue = "pillar-sink";

        private const int Tribes = TribeId.MaxTribes + 1;

        private readonly World _world;
        private readonly ReincarnationRules _rules;
        private readonly SitePillar[] _slots;
        private readonly SitePillar[] _leaving;
        private readonly int[] _sinkNext = new int[Tribes];
        private readonly int[] _sinkWait = new int[Tribes];
        private int _scenery = -2;
        private int _dust = -2;
        private int _rise = -1;
        private int _sink = -1;

        internal SitePillars(World world, ReincarnationRules rules)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            PerTribe = rules.Pillars.Count;
            _slots = new SitePillar[Tribes * PerTribe];
            _leaving = new SitePillar[Tribes * PerTribe];
            for (int i = 0; i < Tribes; i++)
            {
                _sinkNext[i] = -1;
            }
        }

        /// <summary>Pillar slots of a site.</summary>
        public int PerTribe { get; }

        /// <summary>A tribe's pillar in <paramref name="slot"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A slot outside 0 … <see cref="PerTribe"/> − 1.</exception>
        public ref readonly SitePillar this[TribeId tribe, int slot]
        {
            get
            {
                if ((uint)slot >= (uint)PerTribe)
                {
                    throw new ArgumentOutOfRangeException(nameof(slot), slot, "No such pillar slot.");
                }

                return ref _slots[(tribe.Raw * PerTribe) + slot];
            }
        }

        /// <summary>The pillars of the tribe standing or rising now.</summary>
        public int Count(TribeId tribe)
        {
            int count = 0;
            for (int slot = 0; slot < PerTribe; slot++)
            {
                count += _slots[(tribe.Raw * PerTribe) + slot].State != SitePillarState.None ? 1 : 0;
            }

            return count;
        }

        /// <summary>
        /// A pillar of <paramref name="tribe"/> rises in <paramref name="slot"/> round <paramref name="centre"/>; a pillar still
        /// there sinks first (it goes on sinking in the leaving bank). False with no pillar scenery or a full pool.
        /// </summary>
        public bool Raise(TribeId tribe, int slot, CellCoord centre)
        {
            if (tribe.IsNeutral || (uint)slot >= (uint)PerTribe || !Resolve())
            {
                return false;
            }

            Sink(tribe, slot);
            MapMetrics metrics = _world.Map.Metrics;
            CellCoord offset = _rules.Pillars[slot];
            WorldCoord at = metrics.CellCenter(metrics.WrapCell(centre.X + offset.X, centre.Z + offset.Z));
            Angle heading = Angle.Atan2(metrics.Offset(metrics.CellCenter(centre), at)); // atan2(pillar − centre)
            int ground = new TerrainSampler(_world.Map).HeightAt(at);
            int depth = _rules.PillarDepth;
            if (!_world.Entities.TryCreateScenery(DefinitionIndex.FromInt(_scenery), tribe, at, heading, ground - depth, tribe.Raw - 1,
                out EntityId id))
            {
                return false;
            }

            ref SitePillar pillar = ref _slots[(tribe.Raw * PerTribe) + slot];
            pillar.Scenery = id;
            pillar.State = SitePillarState.Rising;
            pillar.Turns = Math.Max(1, _rules.PillarRiseTurns);
            pillar.Offset = -depth;
            _world.Entities.Scenery.Get(id).Pitch = (short)_rules.PillarTilt; // it rises leaning
            Cue(_dust, at);
            if ((slot & 1) == 0)
            {
                Cue(_rise, at);
            }

            return true;
        }

        /// <summary>Raises every pillar of the site round <paramref name="centre"/> at once (scripts, the console, LSME).</summary>
        public void RaiseAll(TribeId tribe, CellCoord centre)
        {
            if (!tribe.IsNeutral)
            {
                _sinkNext[tribe.Raw] = -1; // a new site stops the old one's pillars sinking in turn: they sink as the new rise
            }

            for (int slot = 0; slot < PerTribe; slot++)
            {
                Raise(tribe, slot, centre);
            }
        }

        /// <summary>
        /// A move's shot landed: the pillar of <paramref name="slot"/> goes at once (<paramref name="removed"/> true and its
        /// place in <paramref name="removedAt"/>), and a new one rises round <paramref name="centre"/>. A sinking in turn of
        /// the tribe's old pillars stops. False when no pillar could rise.
        /// </summary>
        public bool Replace(TribeId tribe, int slot, CellCoord centre, out bool removed, out WorldCoord removedAt)
        {
            removed = false;
            removedAt = default;
            if (tribe.IsNeutral || (uint)slot >= (uint)PerTribe)
            {
                return false;
            }

            _sinkNext[tribe.Raw] = -1;
            ref SitePillar pillar = ref _slots[(tribe.Raw * PerTribe) + slot];
            if (pillar.State != SitePillarState.None)
            {
                if (_world.Entities.Scenery.IsAlive(pillar.Scenery))
                {
                    removed = true;
                    removedAt = _world.Entities.Scenery.Get(pillar.Scenery).Transform.Position;
                    RemoveScenery(pillar.Scenery);
                }

                pillar = default;
            }

            return Raise(tribe, slot, centre);
        }

        /// <summary>The pillar of <paramref name="slot"/> starts to sink; nothing when the slot is empty.</summary>
        public void Sink(TribeId tribe, int slot)
        {
            if (tribe.IsNeutral || (uint)slot >= (uint)PerTribe)
            {
                return;
            }

            int index = (tribe.Raw * PerTribe) + slot;
            ref SitePillar pillar = ref _slots[index];
            if (pillar.State == SitePillarState.None)
            {
                return;
            }

            if (_leaving[index].State != SitePillarState.None)
            {
                RemoveScenery(_leaving[index].Scenery); // a third pillar in one slot: the oldest goes at once
            }

            _leaving[index] = pillar;
            _leaving[index].State = SitePillarState.Sinking;
            _leaving[index].Turns = Math.Max(1, _rules.PillarSinkTurns);
            pillar = default;
            if (_world.Entities.Scenery.IsAlive(_leaving[index].Scenery))
            {
                Cue(_sink, _world.Entities.Scenery.Get(_leaving[index].Scenery).Transform.Position);
            }
        }

        /// <summary>Every pillar of the site sinks at once (the site moved by a script or the console).</summary>
        public void SinkAll(TribeId tribe)
        {
            for (int slot = 0; slot < PerTribe; slot++)
            {
                Sink(tribe, slot);
            }
        }

        /// <summary>The site is gone (the original effect 77): its pillars sink one every <c>pillarSinkEvery</c> turns, last
        /// slot first.</summary>
        public void SinkInTurn(TribeId tribe)
        {
            if (!tribe.IsNeutral)
            {
                _sinkNext[tribe.Raw] = PerTribe - 1;
                _sinkWait[tribe.Raw] = 0;
            }
        }

        /// <summary>One turn of every pillar (the site system).</summary>
        internal void Advance(long tick)
        {
            for (int raw = 1; raw < Tribes; raw++)
            {
                if (_sinkNext[raw] < 0)
                {
                    continue;
                }

                if (_sinkWait[raw] > 0)
                {
                    _sinkWait[raw]--;
                    continue;
                }

                Sink(TribeId.FromRaw(raw), _sinkNext[raw]);
                _sinkNext[raw]--;
                _sinkWait[raw] = Math.Max(0, _rules.PillarSinkEvery - 1);
            }

            for (int i = PerTribe; i < _slots.Length; i++)
            {
                Step(ref _slots[i], tick);
                Step(ref _leaving[i], tick);
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(new ReadOnlySpan<SitePillar>(_slots));
            hasher.Add(new ReadOnlySpan<SitePillar>(_leaving));
            hasher.Add(new ReadOnlySpan<int>(_sinkNext));
            hasher.Add(new ReadOnlySpan<int>(_sinkWait));
        }

        private void Step(ref SitePillar pillar, long tick)
        {
            if (pillar.State == SitePillarState.None)
            {
                return;
            }

            EntityPool<SceneryData> scenery = _world.Entities.Scenery;
            if (!scenery.IsAlive(pillar.Scenery) || scenery.IsDestroyRequested(pillar.Scenery))
            {
                pillar = default;
                return;
            }

            int depth = _rules.PillarDepth;
            ref SceneryData data = ref scenery.Get(pillar.Scenery);
            switch (pillar.State)
            {
                case SitePillarState.Rising:
                    data.Pitch = (short)Math.Max(0, data.Pitch - _rules.PillarRiseTiltStep); // straightens as it rises
                    pillar.Offset = Math.Min(0, pillar.Offset + (depth / Math.Max(1, _rules.PillarRiseTurns)));
                    if (--pillar.Turns <= 0)
                    {
                        pillar.Offset = 0;
                        pillar.State = SitePillarState.Standing;
                    }

                    break;
                case SitePillarState.Sinking:
                    // From the ground, linear to the depth whatever the numbers (8 a turn).
                    data.Pitch = (short)Math.Min(_rules.PillarTilt, data.Pitch + _rules.PillarSinkTiltStep); // leans as it sinks
                    int sinkTurns = Math.Max(1, _rules.PillarSinkTurns);
                    pillar.Offset = -(int)((long)depth * (sinkTurns - pillar.Turns + 1) / sinkTurns);
                    if (--pillar.Turns <= 0)
                    {
                        Wood.Remove(_world, pillar.Scenery, SceneryRemoval.Lowered, tick, _world.Events);
                        pillar = default;
                        return;
                    }

                    break;
            }

            // The pillar follows the ground (the levelling wave moves it; the original re-snaps a standing pillar when
            // flagged).
            WorldCoord at = data.Transform.Position;
            int altitude = new TerrainSampler(_world.Map).HeightAt(at) + pillar.Offset;
            if (altitude != data.Transform.Altitude)
            {
                _world.Entities.PlaceScenery(pillar.Scenery, at, altitude, data.Transform.Heading, tick);
            }
        }

        private void RemoveScenery(EntityId id) => Wood.Remove(_world, id, SceneryRemoval.Lowered, _world.Tick, _world.Events);

        private void Cue(int cue, WorldCoord at)
        {
            if (cue >= 0)
            {
                _world.EffectServices.Cue(EntityId.None, cue, at);
            }
        }

        // The pillar scenery and the cues, found once (the match's content is fixed).
        private bool Resolve()
        {
            if (_scenery == -2)
            {
                _scenery = _world.Definitions.TryFindScenery(_rules.PillarScenery, out DefinitionIndex index) ? index.Value : -1;
                Pieces.PieceContent content = _world.Definitions.Content;
                _dust = content.Tables.Cues.TryGet(DustCue, out int dust) ? dust : -1;
                _rise = content.Tables.Cues.TryGet(RiseCue, out int rise) ? rise : -1;
                _sink = content.Tables.Cues.TryGet(SinkCue, out int sink) ? sink : -1;
            }

            return _scenery >= 0;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_slots.Length);
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].WriteState(writer);
            }

            writer.Add(_leaving.Length);
            for (int i = 0; i < _leaving.Length; i++)
            {
                _leaving[i].WriteState(writer);
            }

            writer.AddArray(_sinkNext);
            writer.AddArray(_sinkWait);
            writer.Add(_scenery);
            writer.Add(_dust);
            writer.Add(_rise);
            writer.Add(_sink);
            // not saved, fixed at build: PerTribe
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_slots.Length);
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].ReadState(reader);
            }

            reader.ExpectCount(_leaving.Length);
            for (int i = 0; i < _leaving.Length; i++)
            {
                _leaving[i].ReadState(reader);
            }

            reader.ReadArray(_sinkNext.AsSpan());
            reader.ReadArray(_sinkWait.AsSpan());
            _scenery = reader.ReadInt();
            _dust = reader.ReadInt();
            _rise = reader.ReadInt();
            _sink = reader.ReadInt();
        }
    }
}
