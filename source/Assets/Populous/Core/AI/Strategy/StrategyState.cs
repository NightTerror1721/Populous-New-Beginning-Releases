using System;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.AI;

namespace Populous.AI.Strategy
{
    /// <summary>
    /// What the strategist decided (design Blackboard.StrategyState and the directives): goals, posture, target tribe and the
    /// numbers managers read. Managers follow it only while <see cref="Active"/> (a strategist module ran); without one they
    /// keep their own rules. Target weights and pick mode belong to level data and scripts.
    /// </summary>
    public sealed class StrategyState : IStateHashable
    {
        /// <summary>A target weight left unset.</summary>
        public const int NeutralWeight = 50;

        private readonly int[] _scores = new int[AiCharacter.GoalCount];
        private readonly int[] _weighted = new int[AiCharacter.GoalCount];
        private readonly byte[] _targetWeights = new byte[TribeId.MaxTribes + 1];
        private readonly int[] _grudges = new int[TribeId.MaxTribes + 1]; // hundredths of a point
        private sbyte _military = -1;
        private sbyte _economic = -1;
        private sbyte _pushedMilitary = -1;
        private sbyte _pushedEconomic = -1;
        private long _pushedMilitaryUntil;
        private long _pushedEconomicUntil;

        /// <summary>A state with no goal and every target weight neutral.</summary>
        public StrategyState()
        {
            for (int i = 0; i < _targetWeights.Length; i++)
            {
                _targetWeights[i] = NeutralWeight;
            }
        }

        /// <summary>Tick the tribe surrendered (GIVE_UP_AND_SULK: no rebirth, last attack until nobody is left); −1 = never.</summary>
        public long SurrenderedAt { get; internal set; } = -1;

        /// <summary>True once the tribe surrendered (for good).</summary>
        public bool Surrendered => SurrenderedAt >= 0;

        /// <summary>True once a strategist wrote it: managers follow the directives.</summary>
        public bool Active { get; internal set; }

        /// <summary>The stance, from the military goal.</summary>
        public Posture Posture { get; internal set; }

        /// <summary>True if there is a military goal.</summary>
        public bool HasMilitaryGoal => _military >= 0;

        /// <summary>The military goal (valid if <see cref="HasMilitaryGoal"/>).</summary>
        public AiGoal MilitaryGoal => (AiGoal)Math.Max((sbyte)0, _military);

        /// <summary>True if there is an economic goal.</summary>
        public bool HasEconomicGoal => _economic >= 0;

        /// <summary>The economic goal (valid if <see cref="HasEconomicGoal"/>).</summary>
        public AiGoal EconomicGoal => (AiGoal)Math.Max((sbyte)0, _economic);

        /// <summary>AI turn the military goal started.</summary>
        public long MilitarySince { get; internal set; }

        /// <summary>AI turn the economic goal started.</summary>
        public long EconomicSince { get; internal set; }

        /// <summary>The tribe waves go to (neutral = none chosen).</summary>
        public TribeId Target { get; internal set; }

        /// <summary>How target weights become odds.</summary>
        public TargetPick TargetPick { get; set; }

        /// <summary>Directive to Military: new waves may leave.</summary>
        public bool AllowsWaves { get; internal set; }

        /// <summary>Directive to Military: waves are raids (half the wave cap).</summary>
        public bool Raiding { get; internal set; }

        /// <summary>Directive to Training: percent applied to <c>soldierShare</c>.</summary>
        public int SoldierSharePercent { get; internal set; } = 100;

        /// <summary>Directive to Defence: percent applied to <c>towerSites</c>.</summary>
        public int TowerSitesPercent { get; internal set; } = 100;

        /// <summary>The pending awakening (null = awake; see <see cref="TribeAi.SetAwakening"/>).</summary>
        public AiAwakening Awakening { get; internal set; }

        /// <summary>True while an awakening is pending: no Attack or Harass goal.</summary>
        public bool Dormant => Awakening != null;

        /// <summary>The tribe this AI serves (neutral = none): never a target; its AI's target becomes ours.</summary>
        public TribeId Partner { get; set; }

        /// <summary>
        /// Pushes <paramref name="goal"/> into its slot (military or economic) until <paramref name="untilTick"/> (0 = until
        /// cleared); it wins the slot in <see cref="StrategyMode.Guided"/>.
        /// </summary>
        public void PushGoal(AiGoal goal, long untilTick)
        {
            if (GoalScoring.IsMilitary(goal))
            {
                _pushedMilitary = (sbyte)goal;
                _pushedMilitaryUntil = untilTick;
            }
            else
            {
                _pushedEconomic = (sbyte)goal;
                _pushedEconomicUntil = untilTick;
            }
        }

        /// <summary>Clears the pushed goals of both slots.</summary>
        public void ClearPushedGoals()
        {
            _pushedMilitary = -1;
            _pushedEconomic = -1;
        }

        /// <summary>The tribe that attacked us last (neutral = none); the running reaction answers it.</summary>
        public TribeId Attacker { get; internal set; }

        /// <summary>The reaction runs until this tick (and while the attack lasts).</summary>
        public long ReactionUntil { get; internal set; }

        /// <summary>The grudge 0-100 against <paramref name="tribe"/>.</summary>
        public int Grudge(TribeId tribe)
        {
            if (tribe.IsNeutral)
            {
                return 0;
            }

            return _grudges[tribe.Raw] / 100;
        }

        /// <summary>Sets the grudge against <paramref name="tribe"/> (clamped 0-100).</summary>
        public void SetGrudge(TribeId tribe, int grudge)
        {
            if (tribe.IsNeutral)
            {
                throw new ArgumentOutOfRangeException(nameof(tribe));
            }

            _grudges[tribe.Raw] = Math.Max(0, Math.Min(100, grudge)) * 100;
        }

        /// <summary>The last score 0-100 of <paramref name="goal"/>, before the character weight.</summary>
        public int Score(AiGoal goal) => _scores[(int)goal];

        /// <summary>The last score of <paramref name="goal"/> times the character weight / 100.</summary>
        public int Weighted(AiGoal goal) => _weighted[(int)goal];

        /// <summary>The weight 0-100 of <paramref name="tribe"/> as a target (0 = never, 50 = neutral).</summary>
        public int TargetWeight(TribeId tribe)
        {
            if (tribe.IsNeutral)
            {
                return 0;
            }

            return _targetWeights[tribe.Raw];
        }

        /// <summary>Sets the target weight of <paramref name="tribe"/> (clamped 0-100); it applies at the next draw.</summary>
        public void SetTargetWeight(TribeId tribe, int weight)
        {
            if (tribe.IsNeutral)
            {
                throw new ArgumentOutOfRangeException(nameof(tribe));
            }

            _targetWeights[tribe.Raw] = (byte)Math.Max(0, Math.Min(100, weight));
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(Active);
            hasher.Add((uint)Posture);
            hasher.Add(_military);
            hasher.Add(_economic);
            hasher.Add(MilitarySince);
            hasher.Add(EconomicSince);
            hasher.Add((uint)Target.Raw);
            hasher.Add((uint)TargetPick);
            hasher.Add(AllowsWaves);
            hasher.Add(Raiding);
            hasher.Add(SoldierSharePercent);
            hasher.Add(TowerSitesPercent);
            for (int i = 0; i < _targetWeights.Length; i++)
            {
                hasher.Add((uint)_targetWeights[i]);
            }

            hasher.Add((uint)Partner.Raw);
            hasher.Add(Dormant);
            if (Awakening != null)
            {
                hasher.Add((uint)Awakening.When);
                hasher.Add(Awakening.AtTick);
            }

            hasher.Add(_pushedMilitary);
            hasher.Add(_pushedEconomic);
            hasher.Add(_pushedMilitaryUntil);
            hasher.Add(_pushedEconomicUntil);
            hasher.Add((uint)Attacker.Raw);
            hasher.Add(ReactionUntil);
            for (int i = 0; i < _grudges.Length; i++)
            {
                hasher.Add(_grudges[i]);
            }

            for (int i = 0; i < _scores.Length; i++)
            {
                hasher.Add(_scores[i]);
                hasher.Add(_weighted[i]);
            }
            if (SurrenderedAt >= 0)
            {
                hasher.Add(0x53555252u); // "SURR": only once set, so older hashes stay
                hasher.Add(SurrenderedAt);
            }
        }

        internal void SetScores(AiGoal goal, int score, int weighted)
        {
            _scores[(int)goal] = score;
            _weighted[(int)goal] = weighted;
        }

        internal void SetMilitary(int goal, long turn)
        {
            _military = (sbyte)goal;
            MilitarySince = turn;
        }

        internal void SetEconomic(int goal, long turn)
        {
            _economic = (sbyte)goal;
            EconomicSince = turn;
        }

        internal int MilitaryRaw => _military;

        internal int EconomicRaw => _economic;

        // The pushed goal of a slot still live at `tick` (−1 = none).
        internal int Pushed(bool military, long tick)
        {
            int goal = _pushedEconomic;
            long until = _pushedEconomicUntil;
            if (military)
            {
                goal = _pushedMilitary;
                until = _pushedMilitaryUntil;
            }

            if (goal >= 0 && until != 0 && tick >= until)
            {
                return -1;
            }

            return goal;
        }

        // Adds hundredths of a point to the grudge against `raw` (negative = fade), kept within 0-100 points.
        internal void AddGrudge(int raw, int hundredths) => _grudges[raw] = Math.Max(0, Math.Min(10000, _grudges[raw] + hundredths));

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_scores);
            writer.AddArray(_weighted);
            writer.AddArray(_targetWeights);
            writer.AddArray(_grudges);
            writer.Add((byte)_military);
            writer.Add((byte)_economic);
            writer.Add((byte)_pushedMilitary);
            writer.Add((byte)_pushedEconomic);
            writer.Add(_pushedMilitaryUntil);
            writer.Add(_pushedEconomicUntil);
            writer.Add(Active);
            writer.Add((byte)Posture);
            writer.Add(MilitarySince);
            writer.Add(EconomicSince);
            writer.Add(Target);
            writer.Add((byte)TargetPick);
            writer.Add(AllowsWaves);
            writer.Add(Raiding);
            writer.Add(SoldierSharePercent);
            writer.Add(TowerSitesPercent);
            writer.Add(Awakening != null);
            if (Awakening != null)
            {
                writer.Add((byte)Awakening.When);
                writer.Add(Awakening.AtTick);
                writer.Add(Awakening.Becomes != null);
                writer.Add(Awakening.Becomes ?? string.Empty);
            }

            writer.Add(Partner);
            writer.Add(Attacker);
            writer.Add(ReactionUntil);
            writer.Add(SurrenderedAt);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote (<paramref name="version"/>: the AI save
        /// layout, <see cref="TribeAi.SaveVersion"/>; 3 added the surrender).</summary>
        internal void ReadState(StateReader reader, ushort version)
        {
            reader.ReadArray(_scores.AsSpan());
            reader.ReadArray(_weighted.AsSpan());
            reader.ReadArray(_targetWeights.AsSpan());
            reader.ReadArray(_grudges.AsSpan());
            _military = (sbyte)reader.ReadByte();
            _economic = (sbyte)reader.ReadByte();
            _pushedMilitary = (sbyte)reader.ReadByte();
            _pushedEconomic = (sbyte)reader.ReadByte();
            _pushedMilitaryUntil = reader.ReadLong();
            _pushedEconomicUntil = reader.ReadLong();
            Active = reader.ReadBool();
            Posture = (Populous.AI.Strategy.Posture)reader.ReadByte();
            MilitarySince = reader.ReadLong();
            EconomicSince = reader.ReadLong();
            Target = reader.ReadTribeId();
            TargetPick = (Populous.AI.Strategy.TargetPick)reader.ReadByte();
            AllowsWaves = reader.ReadBool();
            Raiding = reader.ReadBool();
            SoldierSharePercent = reader.ReadInt();
            TowerSitesPercent = reader.ReadInt();
            Awakening = null;
            if (reader.ReadBool())
            {
                var when = (AiAwakenTrigger)reader.ReadByte();
                long atTick = reader.ReadLong();
                if (atTick < 0)
                {
                    throw new StateFormatException("awakening tick " + atTick + " out of range");
                }

                bool becomes = reader.ReadBool();
                string character = reader.ReadString();
                Awakening = new AiAwakening(when, atTick, becomes ? character : null);
            }

            Partner = reader.ReadTribeId();
            Attacker = reader.ReadTribeId();
            ReactionUntil = reader.ReadLong();
            SurrenderedAt = version >= 3 ? reader.ReadLong() : -1;
            if (SurrenderedAt < -1)
            {
                throw new StateFormatException("surrender tick " + SurrenderedAt + " out of range");
            }
        }
    }
}
