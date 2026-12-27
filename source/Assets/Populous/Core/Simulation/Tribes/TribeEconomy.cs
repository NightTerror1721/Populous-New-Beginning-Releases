using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// Every tribe's economy (plan F9.3, D12): mana, population, housing, plans in progress, buildings and which
    /// buildings it may place (index = <see cref="TribeId.Raw"/>, 0 = neutral). The counts are derived state, recounted from
    /// the entities each tick by <see cref="TribeEconomySystem"/> instead of kept as counters in many places. Hashed.
    /// </summary>
    public sealed class TribeEconomy : IStateHashable, ITribeEconomyView
    {
        private const int Slots = TribeId.MaxTribes + 1;

        private readonly TribeEconomyState[] _tribes = new TribeEconomyState[Slots];
        private readonly bool[] _available;
        private readonly bool[] _discoverable;
        private readonly int[] _uses;
        private readonly long[] _slowMana = new long[Slots];
        private readonly int[] _slowDelay = new int[Slots];
        private readonly int[] _slowRate = new int[Slots];
        private readonly int[] _startMana = new int[Slots];
        private readonly int[] _incomePercent = new int[Slots];
        private readonly int[] _shamanLives = new int[Slots];
        private readonly int[] _maxBuildings = new int[Slots];
        private readonly System.Collections.Generic.List<(long Turn, TribeId Tribe, int Amount, bool Slow)> _scheduledMana =
            new System.Collections.Generic.List<(long Turn, TribeId Tribe, int Amount, bool Slow)>();
        private readonly int _buildingCount;
        private int[] _unitCounts = Array.Empty<int>();
        private int _unitTypes;

        /// <summary>
        /// The economy for <paramref name="rules"/> and <paramref name="buildingCount"/> building definitions; every tribe has
        /// <paramref name="baseHousing"/> room on top of its huts (<c>economy.huts.baseHousing</c>, the original's 6).
        /// </summary>
        public TribeEconomy(GameRules rules, int buildingCount, int baseHousing = 0)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _buildingCount = Math.Max(0, buildingCount);
            _available = new bool[Slots * _buildingCount];
            _discoverable = new bool[_buildingCount];
            _uses = new int[Slots * _buildingCount];
            BaseHousing = Math.Max(0, baseHousing);
            for (int t = 0; t < Slots; t++)
            {
                _tribes[t].MaxPopulation = rules.PeoplePerTribeCap;
                _incomePercent[t] = 100;
            }
        }

        /// <summary>The rules (mana limits, the default people cap).</summary>
        public GameRules Rules { get; }

        /// <summary>Room every tribe has on top of its huts.</summary>
        public int BaseHousing { get; }

        /// <summary>A tribe's numbers.</summary>
        public ref TribeEconomyState this[TribeId tribe] => ref _tribes[tribe.Raw];

        /// <summary>
        /// Sets the level's tribes up: start mana, who controls them, the buildings the level grants (level-only buildings are
        /// never granted) and the income handicap; a tribe's own <see cref="LevelTribe.Rules"/> win over the level's (plan F19.5.2).
        /// </summary>
        public void Start(LevelDefinition level, MatchDefinitions definitions)
        {
            if (level == null)
            {
                throw new ArgumentNullException(nameof(level));
            }

            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            Array.Clear(_discoverable, 0, _discoverable.Length);
            Populous.Simulation.Triggers.RewardDiscoveries.Mark(level.Triggers, "building-permanent", "building-uses", "building",
                id => definitions.TryFindBuilding(id, out DefinitionIndex found) ? found.Value : -1, _discoverable);
            foreach (LevelTribe tribe in level.Tribes)
            {
                ref TribeEconomyState state = ref _tribes[tribe.Id.Raw];
                state.InPlay = true;
                LevelTribeRules own = tribe.Rules;
                state.Mana = Math.Min(own?.StartMana ?? Rules.StartMana, Rules.MaxMana);
                _startMana[tribe.Id.Raw] = state.Mana; // shared out of the pool on the first turn
                _incomePercent[tribe.Id.Raw] = own?.IncomePercent ?? 100;
                _shamanLives[tribe.Id.Raw] = own?.ShamanLives ?? 0;
                _maxBuildings[tribe.Id.Raw] = own?.MaxBuildings ?? 0;
                if (own?.MaxPopulation != null)
                {
                    SetMaxPopulation(tribe.Id, own.MaxPopulation.Value);
                }
                foreach (string id in (own?.Availability ?? level.Availability).Buildings)
                {
                    if (definitions.TryFindBuilding(id, out DefinitionIndex building)
                        && !definitions.Building(building).Has(BuildingRoles.LevelOnly))
                    {
                        SetAvailable(tribe.Id, building, true);
                    }
                }
            }
        }

        /// <summary>The level's income handicap of <paramref name="tribe"/> (100 = none; level data, so not hashed).</summary>
        public int IncomePercent(TribeId tribe) => _incomePercent[tribe.Raw];

        /// <summary>The level's shaman lives of <paramref name="tribe"/>; 0 = the game's rule (level data, so not hashed).</summary>
        public int ShamanLives(TribeId tribe) => _shamanLives[tribe.Raw];

        /// <summary>The level's cap on active buildings + plans of <paramref name="tribe"/>; 0 = none (level data, so not hashed).</summary>
        public int MaxBuildings(TribeId tribe) => _maxBuildings[tribe.Raw];

        /// <summary>How <paramref name="tribe"/>'s people take vehicles by themselves (plan F12.1.4): its own setting, else the rules' default (the same for every tribe).</summary>
        public VehicleUse VehicleUseOf(TribeId tribe, VehicleRules rules)
        {
            ref TribeEconomyState state = ref _tribes[tribe.Raw];
            if (state.VehicleUseOverride != 0)
            {
                return (VehicleUse)(state.VehicleUseOverride - 1);
            }

            return (VehicleUse)rules.DefaultVehicleUse;
        }

        /// <summary>Sets how <paramref name="tribe"/>'s people take vehicles by themselves (a script, a mod); null goes back to the default.</summary>
        public void SetVehicleUse(TribeId tribe, VehicleUse? use)
        {
            byte value = 0;
            if (use.HasValue)
            {
                value = (byte)((int)use.Value + 1);
            }

            _tribes[tribe.Raw].VehicleUseOverride = value;
        }

        /// <summary>
        /// Most people the tribe may grow to: <see cref="BaseHousing"/> + its housing, capped by its
        /// <see cref="TribeEconomyState.MaxPopulation"/> (0 = no cap; in the original: min(200, 6 + Σ huts)).
        /// </summary>
        public int PeopleCap(TribeId tribe)
        {
            ref TribeEconomyState state = ref _tribes[tribe.Raw];
            long housing = (long)BaseHousing + state.Housing;
            int cap = state.MaxPopulation;
            return cap > 0 && cap < housing ? cap : (int)Math.Min(int.MaxValue, housing);
        }

        /// <summary>
        /// True when one more person fits under the cap (in the original: growth count + 1 &lt; cap, the growth count being
        /// <see cref="TribeEconomyState.GrowthPeople"/>) and the tribe has not given up.
        /// </summary>
        public bool CanGrow(TribeId tribe) => !_tribes[tribe.Raw].GaveUp && _tribes[tribe.Raw].GrowthPeople + 1 < PeopleCap(tribe);

        /// <summary>
        /// Sets the most people <paramref name="tribe"/> may grow to (a match option or a script; the 1.5's
        /// <c>set_player_max_population</c>): 0 = no limit, otherwise at least <see cref="BaseHousing"/> (the 1.5 keeps 6).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A negative value.</exception>
        public void SetMaxPopulation(TribeId tribe, int max)
        {
            if (max < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(max), max, "0 = no limit, otherwise a positive count");
            }

            _tribes[tribe.Raw].MaxPopulation = max == 0 ? 0 : Math.Max(max, Math.Max(1, BaseHousing));
        }

        /// <summary>
        /// A preacher of <paramref name="to"/> converted one of <paramref name="from"/>'s people this tick (plan F11.9): both
        /// counts change at once, so one turn's conversions keep to the cap; the next recount agrees.
        /// </summary>
        public void NoteConverted(TribeId from, TribeId to)
        {
            _tribes[to.Raw].People++;
            if (!from.IsNeutral && _tribes[from.Raw].People > 0)
            {
                _tribes[from.Raw].People--;
            }
        }

        /// <summary>
        /// A person of <paramref name="weight"/> was born this tick (a hut's brave): counted at once, so a second hut on the
        /// same tick sees it; the next recount agrees.
        /// </summary>
        public void NoteBorn(TribeId tribe, int weight)
        {
            ref TribeEconomyState state = ref _tribes[tribe.Raw];
            state.People++;
            state.GrowthPeople += Math.Max(0, weight);
            state.HadPeople = true;
        }

        /// <summary>A plan was placed this tick: counted at once, so a second plan on the same tick meets the plan
        /// limit.</summary>
        public void NotePlanPlaced(TribeId tribe) => _tribes[tribe.Raw].PlansInProgress++;

        /// <summary>
        /// Marks <paramref name="tribe"/> defeated when it is in play, had people and has none left, or lost its shaman's last
        /// life (<see cref="TribeEconomyState.ShamanLost"/>). True only on the turn it happens.
        /// </summary>
        public bool TryDefeat(TribeId tribe)
        {
            ref TribeEconomyState state = ref _tribes[tribe.Raw];
            if (tribe.IsNeutral || !state.InPlay || state.Defeated || !state.HadPeople || (state.People > 0 && !state.ShamanLost))
            {
                return false;
            }

            state.Defeated = true;
            return true;
        }

        /// <summary>
        /// True when <paramref name="tribe"/> is still in the match: in play, had people and not defeated.
        /// </summary>
        public bool IsStanding(TribeId tribe)
        {
            ref TribeEconomyState state = ref _tribes[tribe.Raw];
            return !tribe.IsNeutral && state.InPlay && state.HadPeople && !state.Defeated;
        }

        /// <summary>
        /// Defeats a standing <paramref name="tribe"/> whatever it still has (a won match: <c>win-match</c>, plan F19.6 §9.4). True
        /// only when it was standing.
        /// </summary>
        public bool ForceDefeat(TribeId tribe)
        {
            if (!IsStanding(tribe))
            {
                return false;
            }

            _tribes[tribe.Raw].Defeated = true;
            return true;
        }

        /// <summary>Marks <paramref name="tribe"/> as won (plan F11.11). True only the first time.</summary>
        public bool TryWin(TribeId tribe)
        {
            ref TribeEconomyState state = ref _tribes[tribe.Raw];
            if (tribe.IsNeutral || state.Won)
            {
                return false;
            }

            state.Won = true;
            return true;
        }

        /// <summary>Where mana income goes (the spells' charging, plan F10.9); null = the pool.</summary>
        public IManaIncome Income { get; set; }

        /// <summary>A mana income: to <see cref="Income"/> when set, else to the pool.</summary>
        public void AddIncome(TribeId tribe, int amount)
        {
            if (Income != null)
            {
                Income.Receive(tribe, amount);
            }
            else
            {
                AddMana(tribe, amount);
            }
        }

        /// <summary>Adds (or takes, when negative) mana, kept within 0 … the rules' maximum.</summary>
        public void AddMana(TribeId tribe, int amount)
        {
            ref TribeEconomyState state = ref _tribes[tribe.Raw];
            long mana = (long)state.Mana + amount;
            state.Mana = (int)(mana < 0 ? 0 : mana > Rules.MaxMana ? Rules.MaxMana : mana);
        }

        /// <summary>True when <paramref name="tribe"/> may place <paramref name="building"/>: for good, or with uses left (plan F10.7).</summary>
        public bool IsAvailable(TribeId tribe, DefinitionIndex building) =>
            building.Value < _buildingCount && (_available[(tribe.Raw * _buildingCount) + building.Value] || _uses[(tribe.Raw * _buildingCount) + building.Value] > 0);

        /// <summary>
        /// True when a trigger of the level can give <paramref name="building"/> (a <c>building-permanent</c> or
        /// <c>building-uses</c> reward), to any tribe: the building panel shows it as "?" while the tribe cannot place it
        /// (button state 4). Fixed for the level (derived from it, not hashed).
        /// </summary>
        public bool IsDiscoverable(DefinitionIndex building) => building.Value < _buildingCount && _discoverable[building.Value];

        /// <summary>True when <paramref name="tribe"/> has <paramref name="building"/> for good.</summary>
        public bool IsPermanent(TribeId tribe, DefinitionIndex building) =>
            building.Value < _buildingCount && _available[(tribe.Raw * _buildingCount) + building.Value];

        /// <summary>Plans <paramref name="tribe"/> may still place of a building it does not have for good (a reward, plan F10.7).</summary>
        public int UsesOf(TribeId tribe, DefinitionIndex building) => building.Value < _buildingCount ? _uses[(tribe.Raw * _buildingCount) + building.Value] : 0;

        /// <summary>Adds plans the tribe may place (a reward).</summary>
        public void AddUses(TribeId tribe, DefinitionIndex building, int uses)
        {
            if (building.Value < _buildingCount && uses > 0)
            {
                int index = (tribe.Raw * _buildingCount) + building.Value;
                _uses[index] = (int)System.Math.Min(int.MaxValue, (long)_uses[index] + uses);
            }
        }

        /// <summary>A plan was placed: spends one use when the building is not the tribe's for good.</summary>
        public void SpendUse(TribeId tribe, DefinitionIndex building)
        {
            if (building.Value < _buildingCount && !_available[(tribe.Raw * _buildingCount) + building.Value] && _uses[(tribe.Raw * _buildingCount) + building.Value] > 0)
            {
                _uses[(tribe.Raw * _buildingCount) + building.Value]--;
            }
        }

        /// <summary>
        /// Slow mana for <paramref name="tribe"/>: after the wait it trickles into the spells a little every turn
        /// (<see cref="DeliverMana"/>). A shaman kill waits 50 turns (as in network games) unless the local announcement lands
        /// (<see cref="ReleaseMana"/>); a mana reward starts at once.
        /// </summary>
        public void QueueMana(TribeId tribe, int amount, int delayTurns)
        {
            if (tribe.IsNeutral || amount == 0)
            {
                return;
            }

            if (amount < 0)
            {
                AddMana(tribe, amount);
                return;
            }

            _slowMana[tribe.Raw] += amount;
            _slowDelay[tribe.Raw] = Math.Max(0, delayTurns);
        }

        /// <summary>
        /// Mana given at <paramref name="turn"/>: a trigger's own delay, kept apart from the slow-mana wait so a landing cannot
        /// release it. <paramref name="slow"/>: it then trickles as slow mana (a discovery), else it is shared out at once
        /// (<see cref="GiveMana"/>).
        /// </summary>
        public void ScheduleMana(TribeId tribe, int amount, long turn, bool slow = true) => _scheduledMana.Add((turn, tribe, amount, slow));

        /// <summary>
        /// Mana given at once (only a discovery and a shaman kill trickle; the start mana, a script's or a trigger's
        /// <c>give-mana</c>… arrive whole): shared over the charging spells now, as one income update without counting as
        /// income; a loss (negative) comes out of the pool as <see cref="QueueMana"/> does.
        /// </summary>
        public void GiveMana(TribeId tribe, int amount)
        {
            if (tribe.IsNeutral || amount == 0)
            {
                return;
            }

            if (amount < 0)
            {
                AddMana(tribe, amount);
                return;
            }

            Share(tribe, amount, true);
        }

        /// <summary>Starts the slow mana flowing now (the shaman-death sparkles landing on the local tribe).</summary>
        public void ReleaseMana(TribeId tribe)
        {
            if (!tribe.IsNeutral)
            {
                _slowDelay[tribe.Raw] = 0;
            }
        }

        /// <summary>Tribes with slow or scheduled mana left.</summary>
        public int PendingManaCount
        {
            get
            {
                int count = 0;
                for (int i = 1; i < Slots; i++)
                {
                    count += _slowMana[i] > 0 || HasScheduled(i) ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>Slow mana of <paramref name="tribe"/> not yet shared out, scheduled mana included.</summary>
        public long PendingMana(TribeId tribe)
        {
            long sum = _slowMana[tribe.Raw];
            for (int i = 0; i < _scheduledMana.Count; i++)
            {
                sum += _scheduledMana[i].Tribe.Raw == tribe.Raw ? _scheduledMana[i].Amount : 0;
            }

            return sum;
        }

        private bool HasScheduled(int raw)
        {
            for (int i = 0; i < _scheduledMana.Count; i++)
            {
                if (_scheduledMana[i].Tribe.Raw == raw)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Turns before <paramref name="tribe"/>'s slow mana flows.</summary>
        public int PendingManaDelay(TribeId tribe) => _slowDelay[tribe.Raw];

        /// <summary>The slow mana flows now (the panel's sparkles over the charge bar).</summary>
        public bool IsManaFlowing(TribeId tribe) => _slowMana[tribe.Raw] > 0 && _slowDelay[tribe.Raw] == 0;

        /// <summary>
        /// Once a turn: the start mana goes out whole on the first turn; the slow mana waits its turns, then flows at a rate
        /// set when it starts: total / 24 (at least 1) under 24 × 1500, else 1500, and total / 240 past 240 × 1500.
        /// </summary>
        public void DeliverMana(long turn)
        {
            for (int i = 0; i < _scheduledMana.Count;)
            {
                if (_scheduledMana[i].Turn <= turn)
                {
                    if (_scheduledMana[i].Slow)
                    {
                        QueueMana(_scheduledMana[i].Tribe, _scheduledMana[i].Amount, 0);
                    }
                    else
                    {
                        GiveMana(_scheduledMana[i].Tribe, _scheduledMana[i].Amount);
                    }

                    _scheduledMana.RemoveAt(i);
                    continue;
                }

                i++;
            }

            for (int raw = 1; raw < Slots; raw++)
            {
                var tribe = TribeId.FromRaw(raw);
                if (_startMana[raw] != 0)
                {
                    int start = Math.Min(_startMana[raw], _tribes[raw].Mana);
                    _startMana[raw] = 0;
                    _tribes[raw].Mana -= start;
                    Share(tribe, start, true); // whole and at once over the charging spells (the pool mode puts it back)
                }

                if (_slowDelay[raw] > 0)
                {
                    _slowDelay[raw]--;
                    continue;
                }

                long total = _slowMana[raw];
                if (total <= 0)
                {
                    continue;
                }

                if (_slowRate[raw] == 0)
                {
                    long rate = total / SlowManaStep < SlowManaSteps ? Math.Max(1, total / SlowManaSteps) : SlowManaStep;
                    if (total / SlowManaStep > SlowManaMaxSteps)
                    {
                        rate = total / SlowManaMaxSteps;
                    }

                    _slowRate[raw] = (int)Math.Min(int.MaxValue, rate);
                }

                int chunk = (int)Math.Min(_slowRate[raw], total);
                _slowMana[raw] = total - chunk;
                if (_slowMana[raw] == 0)
                {
                    _slowRate[raw] = 0;
                }

                Share(tribe, chunk, false);
            }
        }

        private void Share(TribeId tribe, int amount, bool atOnce)
        {
            if (Income != null)
            {
                Income.Distribute(tribe, amount, atOnce);
            }
            else
            {
                AddMana(tribe, amount);
            }
        }

        private const int SlowManaStep = 0x5dc;
        private const int SlowManaSteps = 0x18;
        private const int SlowManaMaxSteps = 0xf0;

        /// <summary>
        /// People of unit definition <paramref name="unit"/> the tribe has (souls left out), as of the last recount (the
        /// original's per-type counter; the training cost bands read it).
        /// </summary>
        public int CountOf(TribeId tribe, DefinitionIndex unit) =>
            unit.Value < _unitTypes ? _unitCounts[(tribe.Raw * _unitTypes) + unit.Value] : 0;

        /// <summary>Takes a building away for good: not available and no uses left (a cheat).</summary>
        public void Revoke(TribeId tribe, DefinitionIndex building)
        {
            if (building.Value < _buildingCount)
            {
                _available[(tribe.Raw * _buildingCount) + building.Value] = false;
                _uses[(tribe.Raw * _buildingCount) + building.Value] = 0;
            }
        }

        /// <summary>Grants or takes away a building (levels, discoveries, scripts).</summary>
        public void SetAvailable(TribeId tribe, DefinitionIndex building, bool available)
        {
            if (building.Value < _buildingCount)
            {
                _available[(tribe.Raw * _buildingCount) + building.Value] = available;
            }
        }

        /// <summary>
        /// Counts people, the growth count, housing, plans and buildings of every tribe again from the entities. Souls are no
        /// people, ghosts add nothing to the growth count; a burning building houses nobody (the original's state 4). No allocation.
        /// </summary>
        public void Recount(EntityRegistry entities)
        {
            for (int t = 0; t < Slots; t++)
            {
                ref TribeEconomyState state = ref _tribes[t];
                state.People = 0;
                state.GrowthPeople = 0;
                state.Housing = 0;
                state.PlansInProgress = 0;
                state.Buildings = 0;
            }

            EntityPool<UnitData> units = entities.Units;
            MatchDefinitions definitions = entities.Definitions;
            Pieces.PieceContent content = definitions.Content;
            if (_unitTypes != definitions.UnitCount)
            {
                _unitTypes = definitions.UnitCount;
                _unitCounts = new int[Slots * _unitTypes];
            }

            Array.Clear(_unitCounts, 0, _unitCounts.Length);
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                // A soul is no person (its soul thing is not counted). A ghost is one but adds nothing to the growth count.
                ref readonly UnitData unit = ref units.ReadAtSlot(slot);
                if (content != null && content.IsSoul(in unit))
                {
                    continue;
                }

                ref TribeEconomyState state = ref _tribes[unit.Owner.Raw];
                state.People++;
                if (unit.Definition.Value < _unitTypes)
                {
                    _unitCounts[(unit.Owner.Raw * _unitTypes) + unit.Definition.Value]++;
                }

                if (!unit.Statuses.Has(Statuses.StatusModifierKind.Ghost))
                {
                    state.GrowthPeople += definitions.Unit(unit.Definition).PopulationWeight;
                }
            }

            EntityPool<BuildingData> buildings = entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.ReadAtSlot(slot);
                ref TribeEconomyState state = ref _tribes[building.Owner.Raw];
                switch (building.Phase)
                {
                    case BuildingPhase.Plan:
                    case BuildingPhase.Construction:
                        state.PlansInProgress++;
                        break;
                    case BuildingPhase.Active:
                        state.Buildings++;
                        if (!building.OnFire)
                        {
                            state.Housing += definitions.Building(building.Definition).Housing;
                        }

                        break;
                }
            }

            for (int t = 0; t < Slots; t++)
            {
                _tribes[t].HadPeople |= _tribes[t].People > 0;
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(new ReadOnlySpan<TribeEconomyState>(_tribes));
            for (int i = 0; i < _available.Length; i++)
            {
                hasher.Add(_available[i]);
            }

            hasher.Add(new ReadOnlySpan<int>(_uses));
            for (int i = 0; i < Slots; i++)
            {
                hasher.Add(_slowMana[i]);
            }

            hasher.Add(new ReadOnlySpan<int>(_slowDelay));
            hasher.Add(new ReadOnlySpan<int>(_slowRate));
            hasher.Add(new ReadOnlySpan<int>(_startMana));
            hasher.Add(_scheduledMana.Count);
            foreach ((long turn, TribeId tribe, int amount, bool slow) in _scheduledMana)
            {
                hasher.Add(turn);
                hasher.Add((uint)tribe.Raw);
                hasher.Add(amount);
                hasher.Add(slow);
            }
        }

        /// <inheritdoc />
        ref readonly TribeEconomyState ITribeEconomyView.this[TribeId tribe] => ref this[tribe];

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_tribes.Length);
            for (int i = 0; i < _tribes.Length; i++)
            {
                _tribes[i].WriteState(writer);
            }

            writer.AddArray(_available);
            writer.AddArray(_discoverable);
            writer.AddArray(_uses);
            writer.AddArray(_slowMana);
            writer.AddArray(_slowDelay);
            writer.AddArray(_slowRate);
            writer.AddArray(_startMana);
            writer.AddArray(_incomePercent);
            writer.AddArray(_shamanLives);
            writer.AddArray(_maxBuildings);
            // not saved, fixed at build: _buildingCount
            writer.AddArray(_unitCounts);
            writer.Add(_unitTypes);
            // not saved, fixed at build: BaseHousing
            writer.Add(_scheduledMana.Count);
            for (int i = 0; i < _scheduledMana.Count; i++)
            {
                writer.Add(_scheduledMana[i].Turn);
                writer.Add(_scheduledMana[i].Tribe);
                writer.Add(_scheduledMana[i].Amount);
                writer.Add(_scheduledMana[i].Slow);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ExpectCount(_tribes.Length);
            for (int i = 0; i < _tribes.Length; i++)
            {
                _tribes[i].ReadState(reader);
            }

            // Per tribe × building: a save may have fewer buildings (added to the content since); the new ones keep their built values.
            reader.ReadRows(_available.AsSpan(), Slots);
            reader.ReadRows(_discoverable.AsSpan(), 1);
            reader.ReadRows(_uses.AsSpan(), Slots);
            reader.ReadArray(_slowMana.AsSpan());
            reader.ReadArray(_slowDelay.AsSpan());
            reader.ReadArray(_slowRate.AsSpan());
            reader.ReadArray(_startMana.AsSpan());
            reader.ReadArray(_incomePercent.AsSpan());
            reader.ReadArray(_shamanLives.AsSpan());
            reader.ReadArray(_maxBuildings.AsSpan());
            reader.ReadArray(ref _unitCounts, 1 << 24);
            _unitTypes = reader.ReadInt();
            _scheduledMana.Clear();
            int scheduled = reader.ReadCount(1 << 20);
            for (int i = 0; i < scheduled; i++)
            {
                long turn = reader.ReadLong();
                TribeId tribe = reader.ReadTribeId();
                int amount = reader.ReadInt();
                _scheduledMana.Add((turn, tribe, amount, Populous.Simulation.Saving.WorldLayout.Of(reader) >= Populous.Simulation.Saving.WorldLayout.ShorePoints && reader.ReadBool()));
            }
        }
    }
}
