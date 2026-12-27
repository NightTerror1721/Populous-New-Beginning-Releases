using Populous.AI.Strategy;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Data.AI;

namespace Populous.AI.Tactics
{
    /// <summary>What the tactics judge their chances by (built by <see cref="TacticsModule"/> before picking or advancing).</summary>
    public struct TacticFacts
    {
        /// <summary>The strategist's facts.</summary>
        public StrategyFacts Strategy;

        /// <summary>Current tick.</summary>
        public long Tick;

        /// <summary>The match's AI clock (tactic durations are authored at 48 ticks per second); not saved, set at every build.</summary>
        public AiClock Clock;

        /// <summary><c>raidStartAfter</c>: no raid before this tick.</summary>
        public int RaidStartAfter;

        /// <summary>The strategist's military goal, or −1.</summary>
        public int MilitaryGoal;

        /// <summary>The strategist's economic goal, or −1.</summary>
        public int EconomicGoal;

        /// <summary>The target tribe (neutral = none).</summary>
        public TribeId Target;

        /// <summary>The target is the tribe that attacked us (a running reaction).</summary>
        public bool TargetIsAttacker;

        /// <summary>Economy wants people first (early game or after losses; true without an Economy module).</summary>
        public bool NeedsPeople;

        /// <summary>Own warriors.</summary>
        public int Warriors;

        /// <summary>Own braves above <c>minBraves</c>.</summary>
        public int SpareBraves;

        /// <summary>Known towers (garrison buildings that are neither housing nor training) of the target.</summary>
        public int TargetTowers;

        /// <summary>Known soldiers (not braves, not the shaman) of the target.</summary>
        public int TargetSoldiers;

        /// <summary>Own buildings destroyed so far this match.</summary>
        public int OwnBuildingsLost;

        /// <summary>Towers (garrison buildings that are neither housing nor training) are obtainable.</summary>
        public bool CanTower;

        /// <summary>Own shaman alive with a charge of a spell whose AI role is Opener (siege magic).</summary>
        public bool OpenerCharge;

        /// <summary>A vehicle is obtainable (boathouse or balloon hut).</summary>
        public bool CanTransport;

        /// <summary>The target's known base is reachable on foot from ours.</summary>
        public bool FootRoute;

        /// <summary>Preachers are obtainable.</summary>
        public bool CanPreach;

        /// <summary>Own shaman alive with a charge of an attack spell (area damage or military role).</summary>
        public bool AttackCharge;

        /// <summary>Own idle firewarriors (outside, no order).</summary>
        public int Firewarriors;

        /// <summary>Own idle spies (outside, no order).</summary>
        public int Spies;

        /// <summary>Own shaman alive with a charge of a spell whose AI role is Release (angel of death, ghost army).</summary>
        public bool ReleaseCharge;

        /// <summary>A balloon can be had (one in service, or a balloon hut the tribe may build).</summary>
        public bool CanBalloon;

        /// <summary>The tribe can have a land bridge spell (Terrain manager).</summary>
        public bool CanBridge;

        /// <summary>Own idle preachers (outside, no order).</summary>
        public int Preachers;

        /// <summary>Own shaman alive with a charge of a spell that takes enemy people over (hypnotism).</summary>
        public bool HypnoCharge;

        /// <summary>The target's shaman is known (alive, seen).</summary>
        public bool TargetShamanKnown;

        /// <summary>The tribe can have a spell that cuts land (Terrain manager, erosion).</summary>
        public bool CanCut;

        /// <summary>The tribe can have a swamp spell (Terrain manager).</summary>
        public bool CanSwamp;

        /// <summary>True if the strategist's goal in either slot is <paramref name="goal"/>.</summary>
        public bool Serves(AiGoal goal) => MilitaryGoal == (int)goal || EconomicGoal == (int)goal;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            Strategy.WriteState(writer);
            writer.Add(Tick);
            writer.Add(RaidStartAfter);
            writer.Add(MilitaryGoal);
            writer.Add(EconomicGoal);
            writer.Add(Target);
            writer.Add(TargetIsAttacker);
            writer.Add(NeedsPeople);
            writer.Add(Warriors);
            writer.Add(SpareBraves);
            writer.Add(TargetTowers);
            writer.Add(TargetSoldiers);
            writer.Add(OwnBuildingsLost);
            writer.Add(CanTower);
            writer.Add(OpenerCharge);
            writer.Add(CanTransport);
            writer.Add(FootRoute);
            writer.Add(CanPreach);
            writer.Add(AttackCharge);
            writer.Add(Firewarriors);
            writer.Add(Spies);
            writer.Add(ReleaseCharge);
            writer.Add(CanBalloon);
            writer.Add(CanBridge);
            writer.Add(Preachers);
            writer.Add(HypnoCharge);
            writer.Add(TargetShamanKnown);
            writer.Add(CanCut);
            writer.Add(CanSwamp);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Strategy.ReadState(reader);
            Tick = reader.ReadLong();
            RaidStartAfter = reader.ReadInt();
            MilitaryGoal = reader.ReadInt();
            EconomicGoal = reader.ReadInt();
            Target = reader.ReadTribeId();
            TargetIsAttacker = reader.ReadBool();
            NeedsPeople = reader.ReadBool();
            Warriors = reader.ReadInt();
            SpareBraves = reader.ReadInt();
            TargetTowers = reader.ReadInt();
            TargetSoldiers = reader.ReadInt();
            OwnBuildingsLost = reader.ReadInt();
            CanTower = reader.ReadBool();
            OpenerCharge = reader.ReadBool();
            CanTransport = reader.ReadBool();
            FootRoute = reader.ReadBool();
            CanPreach = reader.ReadBool();
            AttackCharge = reader.ReadBool();
            Firewarriors = reader.ReadInt();
            Spies = reader.ReadInt();
            ReleaseCharge = reader.ReadBool();
            CanBalloon = reader.ReadBool();
            CanBridge = reader.ReadBool();
            Preachers = reader.ReadInt();
            HypnoCharge = reader.ReadBool();
            TargetShamanKnown = reader.ReadBool();
            CanCut = reader.ReadBool();
            CanSwamp = reader.ReadBool();
        }
    }
}
