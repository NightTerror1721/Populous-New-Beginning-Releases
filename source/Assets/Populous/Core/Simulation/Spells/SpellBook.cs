using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Definitions;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// Every tribe's spells (plan F10.9): availability, normal and bonus charges. PR B uses it for the rewards and
    /// <c>fill-charges</c>; charging and casting come with F10.9–F10.10.
    /// </summary>
    public sealed class SpellBook : ISpellBookView
    {
        /// <summary>The original's cap on bonus charges (<c>MAX_NUM_ONE_SHOTS</c>, 15).</summary>
        public const int MaxBonusCharges = 15;

        private const int Slots = TribeId.MaxTribes + 1;

        private readonly MatchDefinitions _definitions;
        private readonly TribeSpellState[] _states;
        private readonly int _spells;
        private readonly List<(TribeId Tribe, string Spell)> _campaignGrants = new List<(TribeId Tribe, string Spell)>();
        private readonly bool[] _infinite = new bool[Slots];
        private readonly int[] _soloSpell = new int[Slots];
        private readonly bool[] _soloSaved;
        private readonly bool[] _discoverable;

        internal SpellBook(MatchDefinitions definitions)
        {
            _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
            _spells = definitions.Source.Spells.Count;
            _states = new TribeSpellState[Slots * Math.Max(1, _spells)];
            _soloSaved = new bool[_states.Length];
            _discoverable = new bool[Math.Max(1, _spells)];
            for (int t = 0; t < Slots; t++)
            {
                _soloSpell[t] = -1;
            }
        }

        /// <summary>Spells of the match.</summary>
        public int SpellCount => _spells;

        /// <summary>Permanent rewards of scope campaign given in this level, for the campaign state (F17).</summary>
        public IReadOnlyList<(TribeId Tribe, string Spell)> CampaignGrants => _campaignGrants;

        /// <summary>The state of <paramref name="spell"/> for <paramref name="tribe"/>.</summary>
        public ref TribeSpellState State(TribeId tribe, int spell) => ref _states[(tribe.Raw * _spells) + spell];

        /// <summary>
        /// The level's spells (or the tribe's own list, plan F19.5.2) are available to every tribe in play from the start,
        /// with charging off for those not in the list's <c>ChargingAtStart</c>, and the spells its triggers can give are
        /// marked discoverable (<see cref="IsDiscoverable"/>).
        /// </summary>
        internal void Start(LevelDefinition level)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            SpellDiscoveries.Mark(level.Triggers, this, _discoverable);
            foreach (LevelTribe tribe in level.Tribes)
            {
                LevelAvailability availability = tribe.Rules?.Availability ?? level.Availability;
                foreach (string id in availability.Spells)
                {
                    int spell = IndexOf(id);
                    if (spell >= 0)
                    {
                        ref TribeSpellState state = ref State(tribe.Id, spell);
                        state.Availability = SpellAvailability.ThisLevel;
                        state.Paused = !availability.ChargesAtStart(id);
                    }
                }
            }
        }

        /// <summary>
        /// The spell panel shows such a spell's button as "?" while the tribe has no charge of it.
        /// </summary>
        public bool IsDiscoverable(int spell) => (uint)spell < (uint)_spells && _discoverable[spell];

        /// <summary>The index of a spell id, or −1.</summary>
        public int IndexOf(string id)
        {
            IReadOnlyList<SpellDefinition> spells = _definitions.Source.Spells;
            for (int i = 0; i < spells.Count; i++)
            {
                if (string.Equals(spells[i].Id, id, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Makes the spell available (keeping the better availability) and gives one free charge, as the original's permanent discoveries.</summary>
        public void Grant(TribeId tribe, int spell, SpellAvailability availability)
        {
            if ((uint)spell >= (uint)_spells || tribe.IsNeutral)
            {
                return;
            }

            ref TribeSpellState state = ref State(tribe, spell);
            if (availability > state.Availability)
            {
                state.Availability = availability;
            }

            if (!state.IsFull(_definitions.Source.Spells[spell].MaxCharges))
            {
                state.Charges++;
            }

            if (availability == SpellAvailability.Campaign)
            {
                _campaignGrants.Add((tribe, _definitions.Source.Spells[spell].Id));
            }
        }

        /// <summary>Takes the spell away (a cheat): not available, no charges, no progress, no bonus charges.</summary>
        public void Revoke(TribeId tribe, int spell)
        {
            if ((uint)spell >= (uint)_spells || tribe.IsNeutral)
            {
                return;
            }

            ref TribeSpellState state = ref State(tribe, spell);
            state.Availability = SpellAvailability.None;
            state.Charges = 0;
            state.BonusCharges = 0;
            state.Progress = 0;
        }

        /// <summary>
        /// Adds bonus charges; castable even when the spell is not available. Normal plus bonus charges never pass the spell's
        /// MaxCharges (the rest is lost), nor <see cref="MaxBonusCharges"/>. When they fill the spell it stops charging and its
        /// progress stays frozen until a shot is spent (the original: a given shot does not touch SpellsMana).
        /// </summary>
        public void AddBonusCharges(TribeId tribe, int spell, int count)
        {
            if ((uint)spell >= (uint)_spells || tribe.IsNeutral || count <= 0)
            {
                return;
            }

            ref TribeSpellState state = ref State(tribe, spell);
            int room = _definitions.Source.Spells[spell].MaxCharges - state.Shots;
            if (room > 0)
            {
                state.BonusCharges = (byte)Math.Min(MaxBonusCharges, state.BonusCharges + Math.Min(count, room));
            }
        }

        /// <summary>
        /// Fills every available spell of the tribe to its maximum shots and resets the progress (the original's fill-one-shots):
        /// the normal charges top up what the bonus charges leave, so the total stays at MaxCharges.
        /// </summary>
        public void FillAll(TribeId tribe)
        {
            if (tribe.IsNeutral)
            {
                return;
            }

            for (int spell = 0; spell < _spells; spell++)
            {
                ref TribeSpellState state = ref State(tribe, spell);
                if (state.Availability != SpellAvailability.None)
                {
                    state.Charges = FillCharges(state, _definitions.Source.Spells[spell].MaxCharges);
                    state.Progress = 0;
                }
            }
        }

        /// <summary>
        /// True while the tribe's spell cheat is on (<c>spell.grant-all infinite</c>): every enabled spell can be cast and nothing
        /// is paid (no charge, no bonus charge, no pool mana).
        /// </summary>
        public bool IsInfinite(TribeId tribe) => _infinite[tribe.Raw];

        /// <summary>Turns the tribe's infinite-spells cheat on or off (a cheat command only).</summary>
        internal void SetInfinite(TribeId tribe, bool on)
        {
            if (!tribe.IsNeutral)
            {
                _infinite[tribe.Raw] = on;
            }
        }

        /// <summary>
        /// Every enabled spell becomes available for this level (keeping a campaign availability) with its full charges and no
        /// progress (the cheat <c>spell.grant-all</c>).
        /// </summary>
        internal void GrantAll(TribeId tribe)
        {
            if (tribe.IsNeutral)
            {
                return;
            }

            IReadOnlyList<SpellDefinition> spells = _definitions.Source.Spells;
            for (int spell = 0; spell < _spells; spell++)
            {
                if (!spells[spell].Enabled)
                {
                    continue;
                }

                ref TribeSpellState state = ref State(tribe, spell);
                if (state.Availability == SpellAvailability.None)
                {
                    state.Availability = SpellAvailability.ThisLevel;
                }

                state.Charges = FillCharges(state, spells[spell].MaxCharges);
                state.Progress = 0;
            }
        }

        /// <summary>The normal charges that fill a spell up to <paramref name="maxCharges"/> shots beside its bonus charges.</summary>
        private static byte FillCharges(in TribeSpellState state, int maxCharges) =>
            (byte)Math.Min(255, Math.Max(0, maxCharges - state.BonusCharges));

        /// <summary>The spell the tribe charges alone (the original's 0x75 toggle), or −1.</summary>
        public int ChargingOnlySpell(TribeId tribe) => _soloSpell[tribe.Raw];

        /// <summary>
        /// Sets one spell's charging on or off (the original packet 0x56); forgets a pending "charge only" toggle.
        /// </summary>
        internal void SetCharging(TribeId tribe, int spell, bool on)
        {
            if ((uint)spell >= (uint)_spells || tribe.IsNeutral)
            {
                return;
            }

            State(tribe, spell).Paused = !on;
            _soloSpell[tribe.Raw] = -1;
        }

        /// <summary>
        /// Sets the charging of every available spell on or off; forgets a pending "charge only" toggle.
        /// </summary>
        internal void SetChargingAll(TribeId tribe, bool on)
        {
            if (tribe.IsNeutral)
            {
                return;
            }

            for (int spell = 0; spell < _spells; spell++)
            {
                ref TribeSpellState state = ref State(tribe, spell);
                if (state.Availability != SpellAvailability.None)
                {
                    state.Paused = !on;
                }
            }

            _soloSpell[tribe.Raw] = -1;
        }

        /// <summary>
        /// The original's "charge only this one" toggle (the original packet 0x75). The first press remembers the available
        /// spells that were charging, stops them all and charges only <paramref name="spell"/>; pressing the same spell again
        /// gives every available spell back the charging it had (remembered → on, else off).
        /// </summary>
        internal void ToggleChargingOnly(TribeId tribe, int spell)
        {
            if ((uint)spell >= (uint)_spells || tribe.IsNeutral)
            {
                return;
            }

            int row = tribe.Raw * _spells;
            if (_soloSpell[tribe.Raw] == spell)
            {
                for (int s = 0; s < _spells; s++)
                {
                    ref TribeSpellState state = ref _states[row + s];
                    if (state.Availability != SpellAvailability.None)
                    {
                        state.Paused = !_soloSaved[row + s];
                    }
                }

                _soloSpell[tribe.Raw] = -1;
                return;
            }

            for (int s = 0; s < _spells; s++)
            {
                ref TribeSpellState state = ref _states[row + s];
                bool charging = state.Availability != SpellAvailability.None && !state.Paused;
                _soloSaved[row + s] = charging;
                if (charging)
                {
                    state.Paused = true;
                }
            }

            _states[row + spell].Paused = false;
            _soloSpell[tribe.Raw] = spell;
        }

        /// <summary>Adds every state to a hash.</summary>
        public void AppendTo(ref StateHasher hasher)
        {
            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].AppendTo(ref hasher);
            }

            for (int t = 0; t < Slots; t++)
            {
                hasher.Add(_soloSpell[t]);
                hasher.Add(_infinite[t]);
            }

            for (int i = 0; i < _soloSaved.Length; i++)
            {
                hasher.Add(_soloSaved[i]);
            }

            for (int i = 0; i < _discoverable.Length; i++)
            {
                hasher.Add(_discoverable[i]);
            }
        }

        /// <inheritdoc />
        ref readonly TribeSpellState ISpellBookView.State(TribeId tribe, int spell) => ref State(tribe, spell);

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_states.Length);
            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].WriteState(writer);
            }

            // not saved, fixed at build: _spells
            writer.AddArray(_infinite);
            writer.AddArray(_soloSpell);
            writer.AddArray(_soloSaved);
            writer.AddArray(_discoverable);
            writer.Add(_campaignGrants.Count);
            for (int i = 0; i < _campaignGrants.Count; i++)
            {
                writer.Add(_campaignGrants[i].Tribe);
                writer.Add(_campaignGrants[i].Spell);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            // Per tribe × spell: a save may have fewer spells (added to the content since); the new ones keep their built state.
            int saved = reader.ReadColumns(_states.Length, Slots);
            int columns = _states.Length / Slots;
            for (int t = 0; t < Slots; t++)
            {
                for (int s = 0; s < saved; s++)
                {
                    _states[(t * columns) + s].ReadState(reader);
                }
            }

            reader.ReadArray(_infinite.AsSpan());
            reader.ReadArray(_soloSpell.AsSpan());
            reader.ReadRows(_soloSaved.AsSpan(), Slots);
            reader.ReadRows(_discoverable.AsSpan(), 1);
            _campaignGrants.Clear();
            int grants = reader.ReadCount(1 << 16);
            for (int i = 0; i < grants; i++)
            {
                TribeId tribe = reader.ReadTribeId();
                _campaignGrants.Add((tribe, reader.ReadString(256)));
            }
        }
    }
}
