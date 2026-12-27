using System;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation;
using Populous.Simulation.Combat;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;
using Populous.Simulation.Triggers;
using System.Collections.Generic;

namespace Populous.App.Matches
{
    /// <summary>
    /// What every tribe did in the match, the ten counters of the level status panel, and what it found for good. App-side: it
    /// listens to the match and never changes it; saved as the part <c>tally</c> (a save without it, from 0.1.1 or before,
    /// starts counting when loaded).
    /// </summary>
    public sealed class MatchTally : ISimEventListener, IMatchSavePart
    {
        /// <summary>Part id in the save.</summary>
        public const string Id = "tally";

        /// <summary>Counters a tribe has (<see cref="TallyRow"/>).</summary>
        public const int Rows = 10;

        private const ushort Version = 1;
        private const int Slots = TribeId.MaxTribes + 1;
        private const int MaxHarmed = 1 << 20;

        private readonly IWorldView _world;
        private readonly int[] _counts = new int[Slots * Rows];
        private readonly bool[] _foundSpells;
        private readonly bool[] _foundBuildings;
        private readonly bool[] _levelSpells;
        private readonly bool[] _levelBuildings;
        private readonly Dictionary<ulong, byte> _harmedBy = new Dictionary<ulong, byte>();
        private readonly int _spellPiece;
        private readonly int _buildingPiece;

        /// <summary>A tally of <paramref name="world"/>'s match; <paramref name="triggers"/>: the level's, for what it can give for good.</summary>
        public MatchTally(IWorldView world, IReadOnlyList<LevelTrigger> triggers)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            GameDefinitions source = world.Definitions.Source;
            _levelSpells = new bool[source.Spells.Count];
            _levelBuildings = new bool[source.Buildings.Count];
            _foundSpells = new bool[Slots * _levelSpells.Length];
            _foundBuildings = new bool[Slots * _levelBuildings.Length];
            _spellPiece = PieceOf(SpellDiscoveries.PermanentPiece);
            _buildingPiece = PieceOf(BuildingPiece);

            // the panel has a box for everything a discovery of the level gives for good.
            RewardDiscoveries.Mark(triggers, SpellDiscoveries.PermanentPiece, SpellDiscoveries.PermanentPiece, "spell", IndexOfSpell, _levelSpells);
            RewardDiscoveries.Mark(triggers, BuildingPiece, BuildingPiece, "building", IndexOfBuilding, _levelBuildings);
        }

        private const string BuildingPiece = "building-permanent";

        /// <inheritdoc/>
        public string PartId => Id;

        /// <summary>Grows with every change.</summary>
        public int Changes { get; private set; }

        /// <summary>Counter <paramref name="row"/> of <paramref name="tribe"/>.</summary>
        public int Count(TribeId tribe, TallyRow row) => _counts[(tribe.Raw * Rows) + (int)row];

        /// <summary>Spells the level gives for good (index: spell).</summary>
        public ReadOnlySpan<bool> LevelSpells => _levelSpells;

        /// <summary>Buildings the level gives for good (index: building definition).</summary>
        public ReadOnlySpan<bool> LevelBuildings => _levelBuildings;

        /// <summary>True when <paramref name="tribe"/> found <paramref name="spell"/> for good in this match.</summary>
        public bool FoundSpell(TribeId tribe, int spell) => _foundSpells[(tribe.Raw * _levelSpells.Length) + spell];

        /// <summary>True when <paramref name="tribe"/> found <paramref name="building"/> for good in this match.</summary>
        public bool FoundBuilding(TribeId tribe, int building) => _foundBuildings[(tribe.Raw * _levelBuildings.Length) + building];

        /// <inheritdoc/>
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                SimEvent e = events[i];
                ushort kind = e.Kind.Value;
                if (kind == CombatEvents.FightEnded.Value)
                {
                    Add((int)e.B, TallyRow.FightsWon);
                }
                else if (kind == CombatEvents.FightKilled.Value)
                {
                    Add((int)e.A, TallyRow.FightsLost);
                }
                else if (kind == EffectEvents.UnitDied.Value)
                {
                    OnDied(in e);
                }
                else if (kind == ShamanLife.Died.Value)
                {
                    Add((int)e.A, TallyRow.OwnShamanDeaths);
                    AddEnemy((int)e.B, (int)e.A, TallyRow.EnemyShamanKills);
                }
                else if (kind == SimEventKinds.BuildingHarmed.Value)
                {
                    _harmedBy[unchecked((ulong)e.A)] = (byte)e.B;
                }
                else if (kind == SimEventKinds.BuildingDestroyed.Value)
                {
                    OnBuildingDestroyed(in e);
                }
                else if (kind == CombatEvents.TribeDefeated.Value)
                {
                    OnDefeated((int)e.A);
                }
                else if (kind == TriggerEvents.RewardGiven.Value)
                {
                    OnReward(in e);
                }
            }
        }

        // the owner loses a follower and the killer has one more; shamans have their own rows.
        private void OnDied(in SimEvent e)
        {
            int definition = EffectEvents.DiedDefinition(in e);
            IReadOnlyList<UnitDefinition> units = _world.Definitions.Source.Units;
            if ((uint)definition >= (uint)units.Count || units[definition].Role == UnitRole.Shaman)
            {
                return;
            }

            int owner = EffectEvents.DiedOwner(in e);
            Add(owner, TallyRow.OwnFollowersLost);
            AddEnemy((int)e.C, owner, TallyRow.EnemyFollowersKilled);
        }

        // Row 7 at the damage meter, the fire and the whirlwind, row 4 for the last tribe that harmed it; a dismantled building
        // counts for nobody.
        private void OnBuildingDestroyed(in SimEvent e)
        {
            BuildingDestroyedEvent gone = BuildingDestroyedEvent.Read(in e);
            _harmedBy.Remove(unchecked((ulong)e.A), out byte by);
            if (gone.Cause == Populous.Simulation.Entities.CollapseCause.Dismantle)
            {
                return;
            }

            Add(gone.Owner.Raw, TallyRow.OwnBuildingsDestroyed);
            AddEnemy(by, gone.Owner.Raw, TallyRow.EnemyBuildingsDestroyed);
        }

        // ours the same for each of its enemies.
        private void OnDefeated(int raw)
        {
            for (int i = 1; i < Slots; i++)
            {
                if (_world.Tribes[TribeId.FromRaw(i)].InPlay)
                {
                    AddEnemy(i, raw, TallyRow.EnemyTribesDestroyed);
                }
            }
        }

        private void OnReward(in SimEvent e)
        {
            int raw = (int)e.A;
            if (raw <= 0 || raw >= Slots)
            {
                return;
            }

            bool[] found;
            int count;
            if ((int)e.B == _spellPiece)
            {
                (found, count) = (_foundSpells, _levelSpells.Length);
            }
            else if ((int)e.B == _buildingPiece)
            {
                (found, count) = (_foundBuildings, _levelBuildings.Length);
            }
            else
            {
                return;
            }

            int definition = (int)e.C;
            if ((uint)definition < (uint)count && !found[(raw * count) + definition])
            {
                found[(raw * count) + definition] = true; // once each
                Add(raw, TallyRow.VaultsRaided);
            }
        }

        private void AddEnemy(int raw, int victim, TallyRow row)
        {
            if (raw != victim && victim > 0)
            {
                Add(raw, row);
            }
        }

        private void Add(int raw, TallyRow row)
        {
            if (raw > 0 && raw < Slots)
            {
                _counts[(raw * Rows) + (int)row]++;
                Changes++;
            }
        }

        private int PieceOf(string name) => _world.Definitions.Content.Registry.TryGet(name, out int piece) ? piece : -1;

        private int IndexOfSpell(string id)
        {
            IReadOnlyList<SpellDefinition> spells = _world.Definitions.Source.Spells;
            for (int i = 0; i < spells.Count; i++)
            {
                if (string.Equals(spells[i].Id, id, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private int IndexOfBuilding(string id)
        {
            IReadOnlyList<BuildingDefinition> buildings = _world.Definitions.Source.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (string.Equals(buildings[i].Id, id, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <inheritdoc/>
        public byte[] Save()
        {
            var writer = new StateWriter(1024);
            writer.BeginBlock(Id, Version);
            writer.AddArray(_counts);
            writer.AddArray(_foundSpells);
            writer.AddArray(_foundBuildings);
            var harmed = new List<ulong>(_harmedBy.Keys);
            harmed.Sort();
            writer.Add(harmed.Count);
            foreach (ulong building in harmed)
            {
                writer.Add(unchecked((long)building));
                writer.Add((int)_harmedBy[building]);
            }

            writer.EndBlock();
            return writer.ToArray();
        }

        /// <inheritdoc/>
        public void Load(ReadOnlySpan<byte> data)
        {
            var reader = new StateReader(data.ToArray());
            reader.EnterBlock(Id, Version);
            var counts = new int[_counts.Length];
            var spells = new bool[_foundSpells.Length];
            var buildings = new bool[_foundBuildings.Length];
            reader.ReadArray(counts.AsSpan());
            reader.ReadArray(spells.AsSpan());
            reader.ReadArray(buildings.AsSpan());
            int count = reader.ReadCount(MaxHarmed);
            var harmed = new Dictionary<ulong, byte>(count);
            for (int i = 0; i < count; i++)
            {
                ulong building = unchecked((ulong)reader.ReadLong());
                harmed[building] = (byte)reader.ReadInt();
            }

            reader.LeaveBlock();
            counts.CopyTo(_counts, 0);
            spells.CopyTo(_foundSpells, 0);
            buildings.CopyTo(_foundBuildings, 0);
            _harmedBy.Clear();
            foreach (KeyValuePair<ulong, byte> pair in harmed)
            {
                _harmedBy[pair.Key] = pair.Value;
            }

            Changes++;
        }
    }
}
