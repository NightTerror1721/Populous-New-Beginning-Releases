using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Loop;
using Populous.Simulation.Saving;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// The shamans' death and rebirth (plan F10.8): when a tribe's shaman dies her tribe loses 25 % of its spell mana and 25 %
    /// of that goes to the killer's tribe; after 467 turns she is born again at the centre of the tribe's reincarnation site
    /// (no site, no rebirth: she waits for one); <c>rebirthWaveTurns</c> 5 turns before, a tribe with people and no shaman
    /// starts the rebirth wave on its site. Lives are unlimited unless the rules say otherwise.
    /// </summary>
    public sealed class ShamanLife : IStateHashable, IShamanLifeView
    {
        /// <summary><c>shaman.died</c>: A tribe, B killer tribe, C mana lost.</summary>
        public static readonly SimEventKind Died = new SimEventKind(650);

        /// <summary><c>shaman.reborn</c>: A tribe, B unit raw id (low 32 bits), C x, D z.</summary>
        public static readonly SimEventKind Reborn = new SimEventKind(651);

        /// <summary>Id of the rebirth effect (the original's place-shaman).</summary>
        public const string RebirthEffect = "place-shaman";

        private const int Slots = TribeId.MaxTribes + 1;

        /// <summary>
        /// Its single player one is 1000, which only the local sparkles landing cut short: computer tribes had their mana over
        /// a minute late.
        /// </summary>
        public const int KillManaDelayTurns = 50;

        private readonly World _world;
        private readonly int[] _countdown = new int[Slots];
        private readonly int[] _deaths = new int[Slots];
        private readonly DefinitionIndex[] _shamanDefinition = new DefinitionIndex[Slots];
        private readonly int[] _lastCastCell = new int[Slots];
        private readonly ulong[] _dyingShaman = new ulong[Slots];
        private readonly int[] _dyingKiller = new int[Slots];

        internal ShamanLife(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            for (int i = 0; i < Slots; i++)
            {
                _countdown[i] = -1;
                _lastCastCell[i] = -1;
            }
        }

        /// <summary>
        /// The cell the tribe's shaman stood on at her last cast; the sky shot of the tribe starts above its centre. False
        /// before her first cast.
        /// </summary>
        public bool TryLastCastCell(TribeId tribe, out CellCoord cell)
        {
            int packed = _lastCastCell[tribe.Raw];
            cell = packed < 0 ? default : new CellCoord(packed & 0xFFFF, packed >> 16);
            return packed >= 0;
        }

        /// <summary>Remembers the cell the tribe's shaman casts from.</summary>
        internal void RecordCast(TribeId tribe, CellCoord cell)
        {
            if (!tribe.IsNeutral)
            {
                _lastCastCell[tribe.Raw] = (cell.X & 0xFFFF) | (cell.Z << 16);
            }
        }

        /// <summary>Turns until the tribe's shaman is born again, or −1 (alive, or never).</summary>
        public int Countdown(TribeId tribe) => _countdown[tribe.Raw];

        /// <summary>Deaths of the tribe's shaman so far.</summary>
        public int Deaths(TribeId tribe) => _deaths[tribe.Raw];

        /// <summary>Lives the tribe's shaman has in the match (the level's, else the rules'), 0 = infinite.</summary>
        public int Lives(TribeId tribe)
        {
            int levelLives = _world.Tribes.ShamanLives(tribe);
            if (levelLives > 0)
            {
                return levelLives;
            }

            return _world.Definitions.Source.SpellRules.Lives;
        }

        /// <summary>Lives left (the living shaman's included), or −1 when they are infinite (first release: shown in the HUD).</summary>
        public int LivesLeft(TribeId tribe)
        {
            int lives = Lives(tribe);
            if (lives <= 0)
            {
                return -1;
            }

            return Math.Max(0, lives - _deaths[tribe.Raw]);
        }

        /// <summary>
        /// The living shaman of a tribe, or none: the player's shaman, never a ghost copy of her (Ghost army): a ghost shaman
        /// neither casts, nor shows in the panel, nor stops the real one's rebirth.
        /// </summary>
        public EntityId ShamanOf(TribeId tribe)
        {
            EntityPool<UnitData> units = _world.Entities.Units;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref UnitData unit = ref units.AtSlot(slot);
                if (unit.Owner == tribe && unit.Life != Populous.Simulation.Units.UnitLife.Dying && !units.IsDestroyRequested(units.IdAt(slot))
                    && _world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman && !unit.Statuses.Has(Statuses.StatusModifierKind.Ghost))
                {
                    return units.IdAt(slot);
                }
            }

            return EntityId.None;
        }

        internal void OnKilled(EntityId unit, TribeId tribe, TribeId killer, DefinitionIndex definition)
        {
            if (tribe.IsNeutral)
            {
                return;
            }

            _dyingShaman[tribe.Raw] = unit.Raw;
            _dyingKiller[tribe.Raw] = killer.Raw;
            _shamanDefinition[tribe.Raw] = definition;
        }

        /// <summary>The dying body of <paramref name="unit"/> is done (its fall ended or it is removed): her death counts now.</summary>
        internal void OnBodyDone(EntityId unit, TribeId tribe)
        {
            if (tribe.IsNeutral || _dyingShaman[tribe.Raw] != unit.Raw || unit.IsNone)
            {
                return;
            }

            _dyingShaman[tribe.Raw] = 0;
            OnDied(tribe, TribeId.FromRaw(_dyingKiller[tribe.Raw]), _shamanDefinition[tribe.Raw]);
        }

        /// <summary>A shaman died (her body done, or gone at once).</summary>
        internal void OnDied(TribeId tribe, TribeId killer, DefinitionIndex definition)
        {
            if (tribe.IsNeutral)
            {
                return;
            }

            SpellRules rules = _world.Definitions.Source.SpellRules;
            long held = _world.SpellCharging.HeldMana(tribe);
            long lost = _world.SpellCharging.TakeHeld(tribe, held * rules.ManaLostPercent / 100);
            if (!killer.IsNeutral && killer != tribe)
            {
                _world.Tribes.QueueMana(killer, (int)Math.Min(int.MaxValue, held * rules.ManaToKillerPercent / 100), KillManaDelayTurns);
            }

            _deaths[tribe.Raw]++;
            _shamanDefinition[tribe.Raw] = definition;
            int lives = Lives(tribe);
            bool noLivesLeft = lives > 0 && _deaths[tribe.Raw] >= lives;
            if (noLivesLeft)
            {
                // A level's per-tribe lives (plan F19.5.2, P7): the last death defeats the tribe at the next end check.
                _world.Tribes[tribe].ShamanLost = _world.Tribes.ShamanLives(tribe) > 0;
                _world.Sites.SetEnabled(tribe, false);
                _world.Sites.Remove(tribe);
            }

            // No soul without reincarnation.
            _countdown[tribe.Raw] = noLivesLeft || !_world.Sites.IsEnabled(tribe) ? -1 : Math.Max(1, rules.RebirthTurns);
            _world.Events?.Emit(new SimEvent(_world.Tick, Died, tribe.Raw, killer.Raw, lost, 0));
        }

        /// <summary>
        /// Drops the waiting rebirth of <paramref name="tribe"/>'s shaman for good.
        /// </summary>
        internal void DropRebirth(TribeId tribe) => _countdown[tribe.Raw] = -1;

        /// <summary>
        /// Armageddon's muster: a tribe whose shaman is dead gets her back at once at <paramref name="at"/>, her rebirth
        /// countdown dropped (no soul, no wave). Her last definition, or <paramref name="fallback"/> when she never died. False
        /// when the pool is full.
        /// </summary>
        internal bool TryRecreate(TribeId tribe, DefinitionIndex fallback, WorldCoord at, out EntityId shaman)
        {
            DefinitionIndex definition = _deaths[tribe.Raw] > 0 ? _shamanDefinition[tribe.Raw] : fallback;
            int altitude = new TerrainSampler(_world.Map).HeightAt(at);
            if (!_world.Entities.TryCreateUnit(definition, tribe, at, Angle.Zero, altitude, _world.Tick, out shaman))
            {
                return false;
            }

            _countdown[tribe.Raw] = -1;
            _dyingShaman[tribe.Raw] = 0;
            return true;
        }

        /// <summary>Counts down and gives birth (the shaman life system, once per turn).</summary>
        internal void Advance()
        {
            for (int raw = 1; raw < Slots; raw++)
            {
                if (_dyingShaman[raw] != 0 && EntityId.TryFromRaw(_dyingShaman[raw], out EntityId body)
                    && !_world.Entities.Units.IsAlive(body))
                {
                    OnBodyDone(body, TribeId.FromRaw(raw)); // the body went another way (cleared, sunk): her death counts now
                }

                if (_countdown[raw] < 0)
                {
                    continue;
                }

                var tribe = TribeId.FromRaw(raw);
                if (_countdown[raw] > 0)
                {
                    _countdown[raw]--;
                    if (_countdown[raw] == _world.Sites.Rules.RebirthWaveTurns && _world.Tribes[tribe].People > 0 && ShamanOf(tribe).IsNone
                        && _world.Sites.IsEnabled(tribe))
                    {
                        // 5 turns before the birth the site is prepared again, scaring the enemies off it.
                        ref readonly Tribes.ReincarnationSite site = ref _world.Sites[tribe];
                        _world.Sites.StartWave(tribe, _world.Sites.Rules.RebirthWave, site.Centre, site.Height);
                    }

                    continue;
                }

                if (!_world.Sites.IsEnabled(tribe))
                {
                    // Switched off since she died: she waits, going round the last turns again so that the rebirth wave
                    // still comes before her birth once it is on again.
                    _countdown[raw] = _world.Sites.Rules.RebirthWaveTurns + 1;
                    continue;
                }

                if (!_world.Sites.TryGetCentre(tribe, out WorldCoord at))
                {
                    continue; // no site: she waits for one
                }

                int altitude = new TerrainSampler(_world.Map).HeightAt(at);
                if (_world.Entities.TryCreateUnit(_shamanDefinition[raw], tribe, at, Angle.Zero, altitude, _world.Tick, out EntityId shaman))
                {
                    _countdown[raw] = -1;
                    _world.Tribes.Recount(_world.Entities);
                    _world.Events?.Emit(new SimEvent(_world.Tick, Reborn, raw, (long)(shaman.Raw & 0xFFFFFFFF), at.RawX, at.RawZ));
                    if (_world.Definitions.Content.TryFindEffect(RebirthEffect, out int effect))
                    {
                        _world.EffectServices.Spawner.Spawn(effect, new EffectSpawn { Owner = tribe, Target = at, TargetEntity = shaman });
                    }

                    // 0x6b on the shaman: the effect is gone before presentation reads its tribe.
                    Units.PersonSoundCues.Emit(_world, _world.Definitions.Content.PersonSounds.ShamanReborn, shaman);
                }
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(new ReadOnlySpan<int>(_countdown));
            hasher.Add(new ReadOnlySpan<int>(_deaths));
            hasher.Add(new ReadOnlySpan<int>(_lastCastCell));
            hasher.Add(new ReadOnlySpan<int>(_dyingKiller));
            for (int i = 0; i < Slots; i++)
            {
                hasher.Add(_dyingShaman[i]);
            }

            for (int i = 0; i < Slots; i++)
            {
                hasher.Add((uint)_shamanDefinition[i].Value);
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_countdown);
            writer.AddArray(_deaths);
            writer.Add(_shamanDefinition.Length);
            for (int i = 0; i < _shamanDefinition.Length; i++)
            {
                writer.Add(_shamanDefinition[i]);
            }

            writer.AddArray(_lastCastCell);
            writer.AddArray(_dyingShaman);
            writer.AddArray(_dyingKiller);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_countdown.AsSpan());
            reader.ReadArray(_deaths.AsSpan());
            reader.ExpectCount(_shamanDefinition.Length);
            for (int i = 0; i < _shamanDefinition.Length; i++)
            {
                _shamanDefinition[i] = reader.ReadDefinitionIndex();
            }

            reader.ReadArray(_lastCastCell.AsSpan());
            reader.ReadArray(_dyingShaman.AsSpan());
            reader.ReadArray(_dyingKiller.AsSpan());
        }
    }
}
