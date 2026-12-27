using Populous.AI.Saving;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Serialization;

namespace Populous.AI.Tactics
{
    /// <summary>One running tactic (its plan is in the runner's matching <see cref="TacticPlan"/>).</summary>
    public struct TacticRun
    {
        /// <summary>The tactic.</summary>
        public TacticId Tactic;

        /// <summary>The tribe it is against (the target when it started, the wave's enemy once launched).</summary>
        public TribeId Enemy;

        /// <summary>The step it is on.</summary>
        public int Step;

        /// <summary>Tick the step began.</summary>
        public long StepSince;

        /// <summary>Tick the run began.</summary>
        public long Started;

        /// <summary>The task of the current step: its wave or mission (none while not launched).</summary>
        public AiTaskId Wave;

        /// <summary>People of the tribe when it started.</summary>
        public int StartPeople;

        /// <summary><see cref="TacticFacts.OwnBuildingsLost"/> when it started.</summary>
        public int StartLost;

        /// <summary>It acted (a wave or mission of it left, or it has neither): its result counts in the statistics.</summary>
        public bool Launched;

        /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
        internal readonly void WriteState(StateWriter writer)
        {
            writer.Add((byte)Tactic);
            writer.Add(Enemy);
            writer.Add(Step);
            writer.Add(StepSince);
            writer.Add(Started);
            writer.Add(Wave);
            writer.Add(StartPeople);
            writer.Add(StartLost);
            writer.Add(Launched);
        }

        /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            Tactic = (Populous.AI.Tactics.TacticId)reader.ReadByte();
            Enemy = reader.ReadTribeId();
            Step = reader.ReadInt();
            StepSince = reader.ReadLong();
            Started = reader.ReadLong();
            Wave = reader.ReadAiTaskId();
            StartPeople = reader.ReadInt();
            StartLost = reader.ReadInt();
            Launched = reader.ReadBool();
        }
    }
}
